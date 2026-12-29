using ChillCore.Gui.Settings;
using System.Collections.Generic;

namespace ChilledLeves.Ui.MainWindow_Tabs.Settings_Info;

public static partial class SettingsUi
{
    // One entry per SettingEntry field across all partials. Add a line here whenever
    // a new partial file defines a new entry — this is the single place that ties them together.
    private static List<SettingEntry> BuildRegistry() =>
    [
        UseMount,
        OptionalFly,
        MountMinDistance,
        MountDismountDistance,
        FlyMinDistance,
        MountSelection,
        FanSelection,

        // Sound Options
        EnableSound,
        SelectedSound,
        GetChatNotification,
        ShowAlertWindow,
        LeveAlertAmount,
        Leve_AutoAlert,

        // Ui
        // (all of the theme / sidebar / animation ones come from ChillCore)
        .. IceUiSettings.All(UiOptions),
        ShowActiveOverlay,

        // Player Options
        SelfRepair,
        DarkMatter,
        RepairAmount,
        Spiritbond_Extract,
        StylistEquip,

        // Safety
        SafetyGrabLeveDelay,
        Safety_InteractingDelay,

        // Route Editor
        Route_SaveLoc,
        Node_SaveLoc,
        Node_Recording,
        Route_LoadExport,
        Route_PictoColors,
    ];

    // Only need to make this once, the search + drawing is all handled by ChillCore
    private static SettingsPanel? _panel;

    public static void Draw() => (_panel ??= new SettingsPanel(BuildRegistry(), "Settings Ui: Window")).Draw();
}
