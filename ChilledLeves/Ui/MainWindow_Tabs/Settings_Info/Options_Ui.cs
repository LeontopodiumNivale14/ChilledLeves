using System;
using System.Collections.Generic;
using System.Text;

namespace ChilledLeves.Ui.MainWindow_Tabs.Settings_Info;

public static partial class SettingsUi
{
    private static readonly string UiOptions = "Ui Options";

    private static SettingEntry ColorTheme = new()
    {
        Label = "Use Custom Theme",
        Category = UiOptions,
        Keywords = new[] { "Theme", "Color", "Ice Theme" },
        Draw = () =>
        {
            var v = C.UseIceTheme;
            if (ImGui.Checkbox("Use Ice Theme", ref v))
            {
                C.UseIceTheme = v;
                C.SaveDebounced();
            }
        }
    };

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

    private static SettingEntry CompactOverlay = new()
    {
        Label = "Compact Sidebar",
        Category = UiOptions,
        Keywords = new[] { "Main Window", "Main", "Window", "Compact" },
        Draw = () =>
        {
            var v = C.Compact_Ui;
            if (ImGui.Checkbox("Compact Tabs on Sidebar", ref v))
            {
                C.Compact_Ui = v;
                C.SaveDebounced();
            }
        }
    };

    private static SettingEntry UiAnimation = new()
    {
        Label = "Ui Animations",
        Category = UiOptions,
        Keywords = new[] {"Ui", "Animations", "Sliding"},
        Draw = () =>
        {
            var v = C.Animations_Enabled;
            if (ImGui.Checkbox("Enable Ui Animations", ref v))
            {
                C.Animations_Enabled = v;
                C.SaveDebounced();
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Sliding sidebar highlight and tab fade-in.\nTurn off if you get motion sickness or just don't like them.");
        }
    };

    private static SettingEntry SubWindowSlide = new()
    {
        Label = "Tab Window Slide",
        Category = UiOptions,
        Keywords = new[] { "Ui", "Animations", "Sliding" },
        Draw = () =>
        {
            var v = C.Animations_Slide;
            if (ImGui.Checkbox("Slide tab content in", ref v))
            {
                C.Animations_Slide = v;
                C.SaveDebounced();
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Content also slides in when switching tabs.\nOff = fade only (gentler on the eyes).");
        }
    };
}
