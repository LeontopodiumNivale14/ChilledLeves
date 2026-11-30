using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using ECommons.Reflection;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace ChilledLeves.Utilities.Integrations;

public enum DependencyState
{
    NotInstalled,
    Disabled,
    NeedsUpdate,
    Ready,
}

public sealed record PluginDependency(
    string Name,
    string InternalName,
    string RepoUrl,
    string UsedFor,
    bool Optional = false,
    string? Setup = null,
    Func<DependencyState>? Probe = null,
    Func<string?>? BusyLabel = null)
{
    public DependencyState GetState()
    {
        if (Probe is not null)
        {
            return Probe();
        }

        return Utils.HasPlugin(InternalName) ? DependencyState.Ready : DependencyState.NotInstalled;
    }
}

public static class PluginInstaller
{
    private static readonly ConcurrentDictionary<string, byte> Installing = new();
    private static readonly ConcurrentDictionary<string, string> Errors = new();

    public static bool IsInstalling(PluginDependency dep) => Installing.ContainsKey(dep.InternalName);

    public static string? GetError(PluginDependency dep) => Errors.GetValueOrDefault(dep.InternalName);

    public static void Install(PluginDependency dep)
    {
        if (!Installing.TryAdd(dep.InternalName, 0))
        {
            return;
        }

        Errors.TryRemove(dep.InternalName, out _);
        _ = InstallAsync(dep);
    }

    private static async Task InstallAsync(PluginDependency dep)
    {
        try
        {
            if (!DalamudReflector.HasRepo(dep.RepoUrl))
            {
                DalamudReflector.AddRepo(dep.RepoUrl, true);
                DalamudReflector.SaveDalamudConfig();
            }

            await DalamudReflector.AddPlugin(dep.RepoUrl, dep.InternalName);
            DalamudReflector.SaveDalamudConfig();
        }
        catch (Exception ex)
        {
            Svc.Log.Error(ex, $"Failed to install {dep.Name}");
            Errors[dep.InternalName] = ex.Message;
        }
        finally
        {
            Installing.TryRemove(dep.InternalName, out _);
        }
    }
}

public static class IntegrationsPanel
{
    private enum ChipKind { Ok, Warn, Muted }

    private static readonly Vector4 OkColor = new(0.35f, 0.80f, 0.40f, 1f);
    private static readonly Vector4 WarnColor = new(0.95f, 0.70f, 0.25f, 1f);
    private static readonly Vector4 MutedChipColor = new(0.60f, 0.60f, 0.65f, 1f);
    private static readonly Vector4 HeaderColor = new(0.75f, 0.75f, 0.85f, 1f);
    private static readonly Vector4 ErrorColor = new(0.90f, 0.35f, 0.35f, 1f);

    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMilliseconds(500);
    private static readonly Stopwatch CacheTimer = Stopwatch.StartNew();
    private static readonly Dictionary<string, DependencyState> StateCache = [];

    public static void Draw(IReadOnlyList<PluginDependency> dependencies)
    {
        // Elapsed > CacheLifetime means "more than 500ms have passed", so refresh.
        if (CacheTimer.Elapsed > CacheLifetime)
        {
            CacheTimer.Restart();
            StateCache.Clear();
        }

        DrawSection("Required", dependencies.Where(d => !d.Optional).ToList(), showInstallAll: true);
        DrawSection("Optional helpers", dependencies.Where(d => d.Optional).ToList(), showInstallAll: false);
    }

    private static void DrawSection(string title, List<PluginDependency> items, bool showInstallAll)
    {
        if (items.Count == 0)
        {
            return;
        }

        ImGui.TextColored(HeaderColor, title);

        if (showInstallAll)
        {
            var missing = items.Where(d => GetState(d) == DependencyState.NotInstalled).ToList();
            if (missing.Count > 0)
            {
                ImGui.SameLine();
                if (ImGui.SmallButton($"Install all missing ({missing.Count})##{title}"))
                {
                    missing.ForEach(PluginInstaller.Install);
                }
            }
        }

        ImGui.Spacing();
        DrawTable(title, items);
        ImGui.Spacing();
    }

    private static void DrawTable(string id, List<PluginDependency> items)
    {
        using var table = ImRaii.Table($"Integrations##{id}", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV);
        if (!table)
        {
            return;
        }

        var scale = ImGuiHelpers.GlobalScale;
        ImGui.TableSetupColumn("Plugin", ImGuiTableColumnFlags.WidthFixed, 120 * scale);
        ImGui.TableSetupColumn("Status", ImGuiTableColumnFlags.WidthFixed, 140 * scale);
        ImGui.TableSetupColumn("Used for", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("Action", ImGuiTableColumnFlags.WidthFixed, 90 * scale);

        foreach (var dep in items)
        {
            ImGui.TableNextRow();

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(dep.Name);

            ImGui.TableNextColumn();
            DrawStatus(dep);

            ImGui.TableNextColumn();
            DrawDescription(dep);

            ImGui.TableNextColumn();
            DrawAction(dep);
        }
    }

    private static void DrawStatus(PluginDependency dep)
    {
        var (label, kind, tooltip) = GetState(dep) switch
        {
            DependencyState.NotInstalled => ("Not installed", dep.Optional ? ChipKind.Muted : ChipKind.Warn,
                $"{dep.Name} is not installed."),
            DependencyState.Disabled => ("Disabled", ChipKind.Warn,
                $"{dep.Name} is installed but not enabled."),
            DependencyState.NeedsUpdate => ("Needs update", ChipKind.Warn,
                $"{dep.Name} is loaded, but this build doesn't have the IPC we use yet."),
            _ => (dep.BusyLabel?.Invoke() is { } busy ? $"Connected · {busy}" : "Connected", ChipKind.Ok,
                $"{dep.Name} connected."),
        };

        DrawChip(label, kind);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(tooltip);
        }
    }

    private static void DrawDescription(PluginDependency dep)
    {
        using var color = ImRaii.PushColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled));
        ImGui.TextWrapped(dep.UsedFor);

        if (dep.Setup is { } setup)
        {
            ImGui.TextWrapped(setup);
        }

        if (PluginInstaller.GetError(dep) is { } error)
        {
            ImGui.TextColored(ErrorColor, $"Install failed: {error}");
        }
    }

    private static void DrawAction(PluginDependency dep)
    {
        if (GetState(dep) != DependencyState.NotInstalled)
        {
            return;
        }

        var installing = PluginInstaller.IsInstalling(dep);
        using (ImRaii.Disabled(installing))
        {
            if (ImGui.Button($"{(installing ? "Installing…" : "Install")}##{dep.InternalName}"))
            {
                PluginInstaller.Install(dep);
            }
        }
    }

    private static DependencyState GetState(PluginDependency dep)
    {
        if (StateCache.TryGetValue(dep.InternalName, out var cached))
        {
            return cached;
        }

        return StateCache[dep.InternalName] = dep.GetState();
    }

    private static void DrawChip(string label, ChipKind kind)
    {
        var color = kind switch
        {
            ChipKind.Ok => OkColor,
            ChipKind.Warn => WarnColor,
            _ => MutedChipColor,
        };

        var drawList = ImGui.GetWindowDrawList();
        var padding = new Vector2(8, 2) * ImGuiHelpers.GlobalScale;
        var size = ImGui.CalcTextSize(label) + padding * 2;
        var pos = ImGui.GetCursorScreenPos();
        var rounding = size.Y / 2;

        drawList.AddRectFilled(pos, pos + size, ImGui.GetColorU32(color with { W = 0.20f }), rounding);
        drawList.AddRect(pos, pos + size, ImGui.GetColorU32(color with { W = 0.70f }), rounding);
        drawList.AddText(pos + padding, ImGui.GetColorU32(color), label);

        // Dummy reserves the space and gives IsItemHovered something to hit-test.
        ImGui.Dummy(size);
    }
}
