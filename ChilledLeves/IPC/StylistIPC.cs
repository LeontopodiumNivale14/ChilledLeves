using ChilledLeves.Utilities;
using ECommons.EzIpcManager;
using System;
using System.Collections.Generic;
using System.Text;

namespace ChilledLeves.IPC;

internal class StylistIPC
{
    public const string Name = "Stylist";
    public bool Installed => Utils.HasPlugin(Name);

    public StylistIPC() => EzIPC.Init(this, Name, SafeWrapper.AnyException);

    /// <summary>
    /// Updates the gearset if anything needs updating, then optionally equips it.
    /// </summary>
    /// <remarks>
    /// gearsetIndex: the gearset to update.
    /// moveItemsFromInventory: null uses Stylist's own setting.
    /// shouldEquip: true always equips, false never equips, null uses the player's preference.
    /// </remarks>
    [EzIPC] public readonly Action<int, bool?, bool?> UpdateGearsetIfNeededEx;

    /// <summary>
    /// Updates the current gearset, if there is a valid one.
    /// </summary>
    /// <remarks>
    /// moveItemsFromInventory: null uses Stylist's own setting.
    /// shouldEquip: true always equips, false never equips, null uses the player's preference.
    /// </remarks>
    [EzIPC] public readonly Action<bool?, bool?> UpdateCurrentGearsetEx;

    /// <summary>True while Stylist's task manager is still working.</summary>
    [EzIPC] public readonly Func<bool> IsBusy;
}
