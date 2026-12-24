using Dalamud.Game;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility.Raii;
using ECommons.Logging;
using Lumina.Data.Files;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Processing.Processors.Transforms;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ChilledLeves.Gui;

public static class GameIcons
{
    private static readonly ConcurrentDictionary<CacheKey, IDalamudTextureWrap?> Cache = [];

    // Icons being decoded/resized on a background thread. Draw leaves an empty space for them until they're ready.
    private static readonly ConcurrentDictionary<CacheKey, byte> Pending = [];

    // Bumped by Invalidate/ClearAll so a resize that finishes afterwards doesn't put a stale texture back
    private static int _generation;
    private static readonly Configuration DecodeConfig = CreateDecodeConfig();
    private static readonly SemaphoreSlim DecodeSlots = new(Math.Clamp(Environment.ProcessorCount / 4, 1, 3));

    private static Configuration CreateDecodeConfig()
    {
        var config = Configuration.Default.Clone();
        config.MaxDegreeOfParallelism = 1;
        return config;
    }

    public static IResampler Resampler { get; set; } = KnownResamplers.Lanczos3;
    public static int MaximumSize { get; set; } = 512;

    // Applied on top of grayscale so "disabled" icons don't just look black-and-white.
    public static float GreyBrightness { get; set; } = 0.85f;
    public static float GreyOpacity { get; set; } = 0.5f;

    public static bool DrawInline(uint iconId, bool sameLine = true, bool grey = false) => DrawInline(new GameIconLookup(iconId), sameLine, grey);

    public static bool DrawInline(GameIconLookup lookup, bool sameLine = true, bool grey = false)
    {
        var size = MathF.Round(ImGui.GetTextLineHeightWithSpacing());
        if (!Draw(lookup, new Vector2(size), grey)) return false;
        if (sameLine) ImGui.SameLine();
        return true;
    }

    public static void DrawInlineOrIcon(uint? iconId, FontAwesomeIcon fallback, Vector4? fallbackColor = null, bool grey = false)
    {
        if (iconId is { } id && DrawInline(id, grey: grey)) return;
        ImGui_Ice.Icon(fallback, fallbackColor ?? ImGui.GetStyle().Colors[(int)ImGuiCol.Text]);
    }

    public static bool Draw(uint iconId, float size, bool grey = false) => Draw(new GameIconLookup(iconId), new Vector2(size), grey);
    public static bool Draw(uint iconId, Vector2 size, bool grey = false) => Draw(new GameIconLookup(iconId), size, grey);

    public static bool Draw(GameIconLookup lookup, Vector2 size, bool grey = false)
    {
        var width = (int)MathF.Round(size.X);
        var height = (int)MathF.Round(size.Y);
        if (Get(lookup, width, height, grey, out var pending) is not { } texture)
        {
            if (!pending) return false;

            // Still loading: reserve the space so the layout doesn't jump when it appears
            ImGui.Dummy(new Vector2(width, height));
            return true;
        }
        var position = ImGui.GetCursorScreenPos();
        ImGui.SetCursorScreenPos(new Vector2(MathF.Round(position.X), MathF.Round(position.Y)));
        ImGui.Image(texture.Handle, new Vector2(width, height));
        return true;
    }

    public static bool DrawButton(uint iconId, string id, Vector2 buttonSize, Vector2? iconSize = null, Vector4? hoveredColor = null, Vector4? activeColor = null, bool grey = false)
    => DrawButton(new GameIconLookup(iconId), id, buttonSize, iconSize, hoveredColor, activeColor, grey);

    public static bool DrawButton(GameIconLookup lookup, string id, Vector2 buttonSize, Vector2? iconSize = null, Vector4? hoveredColor = null, Vector4? activeColor = null, bool grey = false)
    {
        var cursorStart = ImGui.GetCursorScreenPos();

        bool clicked;
        using (ImRaii.PushColor(ImGuiCol.Button, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.ButtonHovered, hoveredColor ?? new Vector4(1, 1, 1, 0.1f)))
        using (ImRaii.PushColor(ImGuiCol.ButtonActive, activeColor ?? new Vector4(1, 1, 1, 0.2f)))
        {
            clicked = ImGui.Button($"##{id}", buttonSize);
        }

        var size = iconSize ?? buttonSize;
        var iconPos = cursorStart + (buttonSize - size) * 0.5f;
        var afterButton = ImGui.GetCursorScreenPos();

        ImGui.SetCursorScreenPos(iconPos);
        Draw(lookup, size, grey);

        // restore cursor to where the button itself left it, so SameLine()/layout behaves normally
        ImGui.SetCursorScreenPos(afterButton);

        return clicked;
    }

    public static bool TryGetScaledIcon(uint iconId, int size, out IDalamudTextureWrap? texture, bool grey = false) => TryGetScaledIcon(new GameIconLookup(iconId), size, size, out texture, grey);

    public static bool TryGetScaledIcon(GameIconLookup lookup, int width, int height, out IDalamudTextureWrap? texture, bool grey = false)
    {
        texture = Get(lookup, width, height, grey, out _);
        return texture != null;
    }

    public static void Invalidate(uint iconId)
    {
        Interlocked.Increment(ref _generation);
        foreach (var x in Cache)
        {
            if (x.Key.IconId != iconId) continue;
            if (Cache.TryRemove(x.Key, out var texture)) GenericHelpers.Safe(() => texture?.Dispose());
        }
    }

    public static void ClearAll()
    {
        Interlocked.Increment(ref _generation);
        foreach (var x in Cache)
        {
            GenericHelpers.Safe(() => x.Value?.Dispose());
        }
        GenericHelpers.Safe(Cache.Clear);
    }

    /// <summary>
    /// Returns the cached texture, or null. The first request for an icon/size starts the decode + resize on a
    /// background thread (pending = true) instead of doing it inside the frame.
    /// </summary>
    private static IDalamudTextureWrap? Get(GameIconLookup lookup, int width, int height, bool grey, out bool pending)
    {
        pending = false;
        if (width <= 0 || height <= 0 || width > MaximumSize || height > MaximumSize) return null;
        var key = new CacheKey(lookup.IconId, lookup.ItemHq, lookup.HiRes, lookup.Language, width, height, grey);
        if (Cache.TryGetValue(key, out var cached)) return cached;

        pending = true;
        if (!Pending.TryAdd(key, 0))
            return null;

        var generation = Volatile.Read(ref _generation);
        Task.Run(async () =>
        {
            await DecodeSlots.WaitAsync().ConfigureAwait(false);
            try
            {
                var texture = Load(lookup, width, height, grey);

                if (generation == Volatile.Read(ref _generation))
                    Cache[key] = texture;
                else
                    GenericHelpers.Safe(() => texture?.Dispose());
            }
            finally
            {
                DecodeSlots.Release();
                Pending.TryRemove(key, out _);
            }
        });

        return null;
    }

    private static IDalamudTextureWrap? Load(GameIconLookup lookup, int width, int height, bool grey)
    {
        try
        {
            if (TryGetTexFile(lookup, out var file) && file.Header.Width > 0 && file.Header.Height > 0)
                return Resample(file, lookup.IconId, width, height, grey);

            PluginLog.Warning($"[GameIcons] Could not find icon {lookup.IconId}");
        }
        catch (Exception e)
        {
            PluginLog.Warning($"[GameIcons] Could not resample icon {lookup.IconId} to {width}x{height}:\n{e}");
        }

        return null;
    }

    private static IDalamudTextureWrap Resample(TexFile file, uint iconId, int width, int height, bool grey)
    {
        //these are bgra, not rgba
        using var image = Image.LoadPixelData<Bgra32>(DecodeConfig, file.ImageData, file.Header.Width, file.Header.Height);
        image.Mutate(x =>
        {
            x.Resize(width, height, Resampler);
            if (grey)
            {
                x.Grayscale(GrayscaleMode.Bt709);
                x.Brightness(GreyBrightness);
                x.Opacity(GreyOpacity);
            }
        });

        var bitmap = new byte[width * height * 4];
        image.CopyPixelDataTo(bitmap);

        var suffix = grey ? " (grey)" : "";
        return Svc.Texture.CreateFromRaw(RawImageSpecification.Bgra32(width, height), bitmap, $"ECommons.GameIcons {iconId}@{width}x{height}{suffix}");
    }

    /// <summary>
    /// Trying to just mitigate that first initial hitch that can happen whenever loading up the window for the first time
    /// </summary>
    public static void Prewarm()
    {
        try
        {
            var pixels = new byte[8 * 8 * 4];
            using var image = Image.LoadPixelData<Bgra32>(DecodeConfig, pixels, 8, 8);
            image.Mutate(x =>
            {
                x.Resize(4, 4, Resampler);
                x.Grayscale(GrayscaleMode.Bt709);
                x.Brightness(GreyBrightness);
                x.Opacity(GreyOpacity);
            });

            var bitmap = new byte[4 * 4 * 4];
            image.CopyPixelDataTo(bitmap);
            using var texture = Svc.Texture.CreateFromRaw(RawImageSpecification.Bgra32(4, 4), bitmap, "ChilledLeves.GameIcons prewarm");
        }
        catch (Exception e)
        {
            PluginLog.Warning($"[GameIcons] Prewarm failed (icons still work, the first one just costs more):\n{e}");
        }
    }

    private static bool TryGetTexFile(GameIconLookup lookup, out TexFile? file)
    {
        file = null;
        if (!Svc.Texture.TryGetIconPath(lookup, out var path)) return false;

        var substituted = Svc.TextureSubstitution.GetSubstitutedPath(path);
        if (substituted != path && Path.IsPathRooted(substituted))
        {
            if (substituted.EndsWith(".tex", StringComparison.OrdinalIgnoreCase) && File.Exists(substituted))
                file = Svc.Data.GameData.GetFileFromDisk<TexFile>(substituted, path);
        }
        else
        {
            file = Svc.Data.GetFile<TexFile>(substituted);
        }

        file ??= Svc.Data.GetFile<TexFile>(path);
        return file != null;
    }

    private readonly record struct CacheKey(uint IconId, bool ItemHq, bool HiRes, ClientLanguage? Language, int Width, int Height, bool Grey);
}
