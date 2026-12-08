using ChilledLeves.Enums;
using ChilledLeves.Gui;
using ChilledLeves.Ui.DebugTabs;
using ChilledLeves.Ui.MainWindow_Tabs;
using ChilledLeves.Ui.MainWindow_Tabs.Settings_Info;
using ChilledLeves.Utilities;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using System.Collections.Generic;
using System.Reflection;

namespace ChilledLeves.Ui.Windows.MainWindow
{
    internal partial class Window_Main : Window
    {
        public Window_Main() : base($"Chilled Leves [{P.GetType().Assembly.GetName().Version}] ###ChilledLeves_MainWindow")
        {
            Flags = ImGuiWindowFlags.None;
            SizeConstraints = new()
            {
                MinimumSize = new(200, 200)
            };
            P.windowSystem.AddWindow(this);
            TitleBarButtons.Add(new() { ShowTooltip = () => ImGui.SetTooltip("♥ Ko-fi (Buy me an ice coffee)"), Icon = FontAwesomeIcon.Heart, IconOffset = new(1, 1), Click = _ => GenericHelpers.ShellStart("https://ko-fi.com/ice643269") });
        }

        public void Dispose()
        {
            P.windowSystem.RemoveWindow(this);
        }

        public override void Draw()
        {
            using var colors = C.UseIceTheme ? ImRaii.PushColor(ImGuiCol.Header, Theme_Colors.HeaderBg) : default;
            if (C.UseIceTheme)
            {
                colors.Push(ImGuiCol.HeaderHovered, Theme_Colors.HeaderHovered);
                colors.Push(ImGuiCol.HeaderActive, Theme_Colors.HeaderActive);
                colors.Push(ImGuiCol.Button, Theme_Colors.ButtonBg);
                colors.Push(ImGuiCol.ButtonHovered, Theme_Colors.ButtonHovered);
                colors.Push(ImGuiCol.ButtonActive, Theme_Colors.ButtonActive);
                colors.Push(ImGuiCol.WindowBg, Theme_Colors.DarkSlate);
                colors.Push(ImGuiCol.FrameBg, Theme_Colors.FrameBg);
                colors.Push(ImGuiCol.FrameBgHovered, Theme_Colors.FrameBgHovered);
                colors.Push(ImGuiCol.FrameBgActive, Theme_Colors.FrameBgActive);
                colors.Push(ImGuiCol.CheckMark, Theme_Colors.IceBlue);
                colors.Push(ImGuiCol.Text, Theme_Colors.FrostWhite);
            }

            using var style = C.UseIceTheme ? ImRaii.PushStyle(ImGuiStyleVar.FrameRounding, 4.0f) : default;

            SelectableSidebar();
            ImGui.SameLine();
            DetailsInfo();
        }

        private void SelectableSidebar()
        {
            var scale = ImGuiHelpers.GlobalScale;
            bool compact = C.Compact_Icons;

            float scaledWidth = (compact ? (C.Compact_Ui ? 52 : 62) : 200) * scale;
            var height = ImGui.GetContentRegionAvail().Y;

            using var childColors = C.UseIceTheme ? ImRaii.PushColor(ImGuiCol.ChildBg, Theme_Colors.ChildBg) : default;

            using var sidebarSelection = ImRaii.Child("CL_SidebarSelection", new(scaledWidth, height), true);
            if (!sidebarSelection.Success)
                return;

            PluginIcon(compact);

            // Everything left over after the footer goes to the scrollable tab list
            float footerHeight = GetFooterHeight(compact);
            float listHeight = MathF.Max(0f, ImGui.GetContentRegionAvail().Y - footerHeight);

            DrawTabList(compact, listHeight);
            DrawSidebarFooter(compact);
        }

        private void DrawTabList(bool compact, float height)
        {
            using var list = ImRaii.Child("CL_TabList", new Vector2(0, height), false, ImGuiWindowFlags.NoScrollbar);
            if (!list.Success)
                return;

            // Content-space origin (already accounts for scroll) so recorded rects survive scrolling
            var origin = ImGui.GetCursorScreenPos();
            float width = ImGui.GetContentRegionAvail().X;

            // Drawn first so it sits behind the icons and labels
            UpdateAndDrawIndicator(origin, compact);

            if (compact)
            {
                foreach (var item in TabItems)
                {
                    if (IconTabButton(item.Value.Icon, item.Value.Label, item.Value.HoverHint, item.Key == C.SelectedTab))
                        SelectTab(item.Key);

                    RecordTabRect(item.Key, origin, false, width, 0f);
                }

                return;
            }

            using var table = ImRaii.Table("##tabList", 3, ImGuiTableFlags.None);
            if (!table)
                return;

            var scale = ImGuiHelpers.GlobalScale;
            ImGui.TableSetupColumn("accent", ImGuiTableColumnFlags.WidthFixed, 4 * scale);
            ImGui.TableSetupColumn("icon", ImGuiTableColumnFlags.WidthFixed, 24 * scale);
            ImGui.TableSetupColumn("label", ImGuiTableColumnFlags.WidthStretch);

            // Selectable is one row tall; pad by the cell padding so the indicator covers the full row
            float padY = ImGui.GetStyle().CellPadding.Y;

            foreach (var item in TabItems)
            {
                if (C.Compact_Ui)
                    DrawSelectable_Icon_Small(item.Value, item.Key, false);
                else
                    DrawSelectable_Icon(item.Value, item.Key, false);

                RecordTabRect(item.Key, origin, true, width, padY);
            }
        }

        private static void SelectTab(WindowSelection tab)
        {
            C.SelectedTab = tab;
            C.SaveDebounced();
        }

        private static void ToggleCompact()
        {
            C.Compact_Icons = !C.Compact_Icons;
            C.SaveDebounced();
        }

        private static float GetIconButtonSide(FontAwesomeIcon icon)
        {
            float scale = ImGuiHelpers.GlobalScale;

            ImGui.PushFont(UiBuilder.IconFont);
            var iconSize = ImGui.CalcTextSize(icon.ToIconString());
            ImGui.PopFont();

            // Same formula as IconTabButton so the footer matches the tab buttons
            float padding = (C.Compact_Ui ? 4f : 9f) * scale;
            return MathF.Max(iconSize.X, iconSize.Y) + padding * 2f;
        }

        private static float GetFooterHeight(bool compact)
        {
            float scale = ImGuiHelpers.GlobalScale;
            var style = ImGui.GetStyle();

            float side = GetIconButtonSide(FontAwesomeIcon.AngleDoubleLeft);
            float gap = (C.Compact_Ui ? 2f : 4f) * scale;
            float separator = style.ItemSpacing.Y * 2f + 1f;
            float slack = 6f * scale;

            // Compact: toggle stacked above settings. Expanded: one shared row.
            float buttons = compact ? side * 2f + gap : side;

            return separator + buttons + style.ItemSpacing.Y + slack;
        }

        private static void DrawSidebarFooter(bool compact)
        {
            _indicatorOwnsSelection = false;

            ImGui.Separator();

            bool settingsSelected = C.SelectedTab == WindowSelection.Settings;

            if (compact)
            {
                if (IconTabButton(FontAwesomeIcon.AngleDoubleRight, "Expand sidebar", string.Empty, false))
                    ToggleCompact();

                if (IconTabButton(SettingsTab.Icon, SettingsTab.Label, SettingsTab.HoverHint, settingsSelected))
                    SelectTab(WindowSelection.Settings);

                return;
            }

            float side = GetIconButtonSide(FontAwesomeIcon.AngleDoubleLeft);
            float rowWidth = ImGui.GetContentRegionAvail().X - side - ImGui.GetStyle().ItemSpacing.X;

            if (SettingsRow(rowWidth, side, settingsSelected))
                SelectTab(WindowSelection.Settings);

            ImGui.SameLine();

            if (IconTabButton(FontAwesomeIcon.AngleDoubleLeft, "Collapse sidebar", string.Empty, false))
                ToggleCompact();
        }

        private static bool SettingsRow(float width, float height, bool isSelected)
        {
            float scale = ImGuiHelpers.GlobalScale;

            var pos = ImGui.GetCursorScreenPos();
            bool clicked = ImGui.InvisibleButton("##tab_Settings", new Vector2(width, height));

            bool hovered = ImGui.IsItemHovered();
            var drawList = ImGui.GetWindowDrawList();
            var rounding = ImGui.GetStyle().FrameRounding;

            // --- Background (same colors the table rows use) ---
            if (isSelected)
                drawList.AddRectFilled(pos, pos + new Vector2(width, height), ImGui.GetColorU32(ImGuiCol.HeaderActive), rounding);
            else if (hovered)
                drawList.AddRectFilled(pos, pos + new Vector2(width, height), ImGui.GetColorU32(ImGuiCol.HeaderHovered), rounding);

            // --- Accent bar (selected only) ---
            float accentWidth = 4f * scale;
            if (isSelected)
            {
                var accent = C.UseIceTheme ? Theme_Colors.SidebarAccent : ImGuiColors.ParsedGold;
                drawList.AddRectFilled(pos, pos + new Vector2(accentWidth, height), ImGui.GetColorU32(accent));
            }

            // --- Icon, centered in a 24px slot after the accent bar ---
            float iconSlot = 24f * scale;

            ImGui.PushFont(UiBuilder.IconFont);
            var iconSize = ImGui.CalcTextSize(SettingsTab.Icon.ToIconString());
            var iconPos = new Vector2(
                pos.X + accentWidth + (iconSlot - iconSize.X) * 0.5f,
                pos.Y + (height - iconSize.Y) * 0.5f);
            drawList.AddText(iconPos, ImGui.GetColorU32(ImGuiCol.Text), SettingsTab.Icon.ToIconString());
            ImGui.PopFont();

            // --- Label ---
            var labelPos = new Vector2(
                pos.X + accentWidth + iconSlot + 4f * scale,
                pos.Y + (height - ImGui.GetTextLineHeight()) * 0.5f);
            drawList.AddText(labelPos, ImGui.GetColorU32(ImGuiCol.Text), SettingsTab.Label);

            if (hovered && SettingsTab.HoverHint != string.Empty)
                ImGui.SetTooltip(SettingsTab.HoverHint);

            return clicked;
        }

        private void DetailsInfo()
        {
            var selectedTab = C.SelectedTab;

            Action? draw;
            if (selectedTab == WindowSelection.Settings)
            {
                draw = SettingsTab.Draw;
            }
            else if (TabItems.TryGetValue(selectedTab, out var tabInfo))
            {
                draw = tabInfo.Draw;
            }
            else
            {
                ImGui.Text($"Can't find the tab: {selectedTab}");
                return;
            }

            float progress = GetTransitionProgress(selectedTab);
            bool animating = progress < 1f;

            ImGui.SameLine();

            // Only push the style while animating so the steady state is untouched
            using var alpha = animating ? ImRaii.PushStyle(ImGuiStyleVar.Alpha, progress) : default;

            if (animating)
            {
                float slide = (1f - progress) * TransitionSlidePx * ImGuiHelpers.GlobalScale;

                if (TransitionStyle == TabTransitionStyle.FadeSlideX)
                    ImGui.SetCursorPosX(ImGui.GetCursorPosX() + slide);
                else if (TransitionStyle == TabTransitionStyle.FadeSlideY)
                    ImGui.SetCursorPosY(ImGui.GetCursorPosY() + slide);
            }

            draw();
        }
    }
}