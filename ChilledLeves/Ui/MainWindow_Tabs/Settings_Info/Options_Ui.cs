using ChillCore.Gui.Settings;
using System;
using System.Collections.Generic;
using System.Text;

namespace ChilledLeves.Ui.MainWindow_Tabs.Settings_Info;

public static partial class SettingsUi
{
    private static readonly string UiOptions = "Ui Options";

    private static SettingEntry ShowActiveOverlay = new()
    {
        Label = "Show Active Overlay",
        Category = UiOptions,
        Keywords = new[] { "Overlay", "Active Overlay", "Progress" },
        Draw = () =>
        {
            var v = C.ShowActiveOverlay;
            if (ImGui.Checkbox("Show progress overlay while running", ref v))
            {
                C.ShowActiveOverlay = v;
                C.SaveDebounced();
            }
        }
    };
}
