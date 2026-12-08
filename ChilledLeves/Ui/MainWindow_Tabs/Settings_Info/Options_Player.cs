using System;
using System.Collections.Generic;
using System.Text;

namespace ChilledLeves.Ui.MainWindow_Tabs.Settings_Info;

public static partial class SettingsUi
{
    private static readonly string RepairOption = "Repair & Spiritbond Options";

    private static SettingEntry Spiritbond_Extract = new()
    {
        Label = "Extract Materia",
        Category = RepairOption,
        Keywords = new[] { "Extract", "Materia", "Spiritbond" },
        Draw = () =>
        {
            var v = C.Extract_Spiritbond;
            if (ImGui.Checkbox("Extract Spiritbonded Gear", ref v))
            {
                C.Extract_Spiritbond = v;
                C.SaveDebounced();
            }
        }
    };
}
