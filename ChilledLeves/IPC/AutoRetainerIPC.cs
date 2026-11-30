using ChilledLeves.Utilities;
using ECommons.DalamudServices;
using ECommons.EzIpcManager;
using ECommons.Logging;

namespace ChilledLeves.IPC;

public class AutoRetainerIPC
{
    private const string Name = "AutoRetainer";
    public AutoRetainerIPC() => EzIPC.Init(this, Name);
    public bool Installed => Utils.HasPlugin(Name);

    // Bound as "AutoRetainer.PluginState.IsBusy" / "AutoRetainer.PluginState.GetMultiModeStatus".
    [EzIPC("PluginState.IsBusy")]
    private readonly Func<bool>? _isBusy = null;

    [EzIPC("PluginState.GetMultiModeStatus")]
    private readonly Func<bool>? _multiModeStatus = null;

    // True when AutoRetainer is mid-task or multi mode is running, i.e. a manual relog could collide.
    public bool IsBusy()
    {
        if (!Installed)
            return false;

        try
        {
            var busy = _isBusy?.Invoke() ?? false;
            var multiMode = _multiModeStatus?.Invoke() ?? false;
            return busy || multiMode;
        }
        catch (Exception e)
        {
            PluginLog.Warning($"AutoRetainer IPC: busy check failed: {e.Message}");
            return false;
        }
    }

    // AutoRetainer's command takes Name@World, e.g. "/autoretainer relog Some Name@Balmung".
    public bool TryRelog(string name, string world)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(world))
            return false;

        if (!Installed)
        {
            PluginLog.Warning("AutoRetainer isn't installed, can't relog.");
            return false;
        }

        var command = $"/autoretainer relog {name}@{world}";

        try
        {
            PluginLog.Information($"AutoRetainer: running '{command}'");
            var handled = Svc.Commands.ProcessCommand(command);
            if (!handled)
                PluginLog.Warning($"'{command}' wasn't handled. Is AutoRetainer loaded?");

            return handled;
        }
        catch (Exception e)
        {
            PluginLog.Error($"AutoRetainer relog command failed: {e}");
            return false;
        }
    }
}