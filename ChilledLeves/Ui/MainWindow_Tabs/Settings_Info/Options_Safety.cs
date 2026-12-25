using ChillCore.Gui.Settings;
using Dalamud.Interface.Utility;

namespace ChilledLeves.Ui.MainWindow_Tabs.Settings_Info;

public static partial class SettingsUi
{
    private static readonly string SafetyOptions = "Safety Options";

    private static SettingEntry SafetyGrabLeveDelay = new()
    {
        Label = "Safety Delay [Gather]",
        Category = SafetyOptions,
        Keywords = new[] { "Safety", "Delay", "Leve", "Grab" },
        Draw = () =>
        {
            var v = C.SafetyDelay_LeveGrab;
            if (ImGui.Checkbox("Add a delay between grabbing leves", ref v))
            {
                C.SafetyDelay_LeveGrab = v;
                C.SaveDebounced();
            }

            if (v)
            {
                var d = C.LeveGrab_DelayTimer;
                ImGui.SetNextItemWidth(150 * ImGuiHelpers.GlobalScale);
                if (ImGui.SliderInt("Leve Grab Delay", ref d, 250, 2500))
                {
                    C.LeveGrab_DelayTimer = d;
                    C.SaveDebounced();
                }
            }
        }
    };

    private static SettingEntry Safety_InteractingDelay = new()
    {
        Label = "Safety Delay [Gather]",
        Category = SafetyOptions,
        Keywords = new[] { "Safety", "Delay", "Leve", "Grab" },
        Draw = () =>
        {
            var v = C.Delay_Interaction;
            if (ImGui.Checkbox("Add a delay between interactions", ref v))
            {
                C.Delay_Interaction = v;
                C.SaveDebounced();
            }

            if (v)
            {
                var d = C.Interaction_DelayTimer;
                ImGui.SetNextItemWidth(150 * ImGuiHelpers.GlobalScale);
                if (ImGui.SliderInt("Interaction Delay", ref d, 250, 2500))
                {
                    C.Interaction_DelayTimer = d;
                    C.SaveDebounced();
                }
            }
        }
    };
}
