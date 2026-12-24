using ECommons.Automation;
using ECommons.Throttlers;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Callback = ECommons.Automation.Callback;

namespace ChilledLeves.Scheduler.Handlers
{
    internal class Ecom_Handler
    {
        internal static bool? Throttle(string name, int ms)
        {
            return EzThrottler.Throttle(name, ms);
        }

        internal static bool? WaitFor(string name)
        {
            return EzThrottler.Check(name);
        }

        internal static unsafe bool? FireCallback(string AddonName, bool visibilty, params int[] callback_fires)
        {
            if (TryGetAddonByName<AtkUnitBase>(AddonName, out var addon) && IsAddonReady(addon))
            {
                Callback.Fire(addon, visibilty, callback_fires.Cast<object>().ToArray());
                return true;
            }
            return false;
        }

        internal static unsafe bool AddonReady(string addonName)
        {
            if (TryGetAddonByName<AtkUnitBase>(addonName, out var addon) && IsAddonReady(addon))
                return true;
            else
                return false;
        }

        internal static unsafe void CloseWindow(AtkUnitBase* addon)
        {
            if (EzThrottler.Throttle("Close Window"))
                Callback.Fire(addon, true, -1);
        }
    }
}

