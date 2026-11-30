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

namespace ChilledLeves.Ui
{
    internal class Window_Main : Window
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

        public class WindowInfo
        {
            public FontAwesomeIcon Icon { get; set; }
            public string Label { get; set; }
            public Action Draw { get; set; }
            public string HoverHint { get; set; } = string.Empty;
        }

        // Settings lives in the sidebar footer now, so it is not part of TabItems
        private static readonly WindowInfo SettingsTab = new()
        {
            Icon = FontAwesomeIcon.Cogs,
            Label = "Settings",
            Draw = () => SettingsUi.Draw(),
            HoverHint = "Plugin settings... nothing else here"
        };

        public Dictionary<WindowSelection, WindowInfo> TabItems = new()
        {
            [WindowSelection.LeveInfo] = new()
            {
                Icon = FontAwesomeIcon.BookBookmark,
                Label = "Leve Info",
                Draw = () => Leve_Details.Draw(),
                HoverHint = "See what all leves you have / what you need to complete"
            },
            [WindowSelection.LeveManifest] = new()
            {
                Icon = FontAwesomeIcon.PersonChalkboard,
                Label = "Leve Playlist",
                Draw = () => Leve_Playlist.Draw(),
                HoverHint = "Formally named worklist\n" +
                            "Run all the leves you have queue'd up in a row"
            },
            [WindowSelection.SavedList] = new()
            {
                Icon = FontAwesomeIcon.Save,
                Label = "Saved Playlist",
                Draw = () => Leve_List.Draw(),
                HoverHint = "View all your saved playlist, and also curated ones as well"
            },
            [WindowSelection.ARR_Grind] = new()
            {
                Icon = FontAwesomeIcon.PersonThroughWindow,
                Label = "Gathering Grind",
                Draw = () => Leve_GatherGrind.Draw(),
                HoverHint = "Also known as ARR/HW Grind\n" +
                            "Used to grind gatherer's up since you need to reroll\n" +
                            "everything from ARR->HW for BTN/MIN/FSH"
            },
            [WindowSelection.UserInfo] = new()
            {
                Icon = FontAwesomeIcon.Users,
                Label = "User Info",
                Draw = () => User_Info.Draw(),
                HoverHint = "Keep track of your characters and how many leves they have"
            },
            [WindowSelection.GatherProfiles] = new()
            {
                Icon = FontAwesomeIcon.Leaf,
                Label = "Gather Profiles",
                Draw = () => Gathering_Profiles.Draw(),
                HoverHint = "Set what gathering buffs you want to use on BTN/MIN mission kinds"
            },
            [WindowSelection.NpcInfo] = new()
            {
                Icon = FontAwesomeIcon.PersonWalkingLuggage,
                Label = "Levemetes",
                Draw = () => Levemetes_Info.Draw(),
                HoverHint = "See what levemete has what leve",
            },
            [WindowSelection.PluginInfo] = new()
            {
                Icon = FontAwesomeIcon.Wrench,
                Label = "Integrations",
                Draw = () => PluginDetails.Draw(),
                HoverHint = "What plugins are required/recommended",
            },
            [WindowSelection.Logs] = new()
            {
                Icon = FontAwesomeIcon.Clipboard,
                Label = "Logs",
                Draw = () => User_Logs.Draw(),
                HoverHint = "You know how I ask you to see logs if you have a bug report?\n" +
                            "Yeah, it's this tab"
            },
            [WindowSelection.RouteEditor] = new()
            {
                Icon = FontAwesomeIcon.Route,
                Label = "Route Editor",
                Draw = () => Route_Editor.Draw(),
            },
            [WindowSelection.Debug] = new()
            {
                Icon = FontAwesomeIcon.Qrcode,
                Label = "Debug",
                Draw = () => Ui_LeveInfo.Draw()
            },
        };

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
            using var list = ImRaii.Child("CL_TabList", new Vector2(0, height), false);
            if (!list.Success)
                return;

            if (compact)
            {
                foreach (var item in TabItems)
                {
                    if (IconTabButton(item.Value.Icon, item.Value.Label, item.Value.HoverHint, item.Key == C.SelectedTab))
                        SelectTab(item.Key);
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

            foreach (var item in TabItems)
            {
                if (C.Compact_Ui)
                    DrawSelectable_Icon_Small(item.Value, item.Key, false);
                else
                    DrawSelectable_Icon(item.Value, item.Key, false);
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

            if (selectedTab == WindowSelection.Settings)
            {
                ImGui.SameLine();
                SettingsTab.Draw();
                return;
            }

            if (!TabItems.TryGetValue(selectedTab, out var tabInfo))
            {
                ImGui.Text($"Can't find the tab: {selectedTab}");
                return;
            }

            ImGui.SameLine();
            tabInfo.Draw();
        }

        private static void PluginIcon(bool compact)
        {
            const string iconPath = "ChilledLeves.images.icon.png";

            var pluginIcon = Svc.Texture.GetFromManifestResource(Assembly.GetExecutingAssembly(), iconPath).GetWrapOrEmpty();
            if (pluginIcon == null) return;

            var sidebarWidth = ImGui.GetContentRegionAvail().X;

            // Compact: shrink the icon to fit the narrow sidebar (with a little padding).
            // Normal: keep the existing 0.35x size (she big).
            float imageScale = 0.35f;
            if (compact)
                imageScale = MathF.Min(0.35f, (sidebarWidth - 8 * ImGuiHelpers.GlobalScale) / pluginIcon.Width);

            var imageSize = new Vector2(pluginIcon.Width, pluginIcon.Height) * imageScale;

            // Center and draw the image
            var offsetX = (sidebarWidth - imageSize.X) / 2.0f;
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + offsetX);
            ImGui.Image(pluginIcon.Handle, imageSize);

            // Compact has no room for the allowance bar, so it moves into the icon tooltip
            if (compact)
            {
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip($"Allowances: {Utils.Allowances}/100\nNext in: {Utils.NextAllowances:hh':'mm':'ss}");

                ImGui.Dummy(new Vector2(0, 5));
                ImGui.Separator();
                ImGui.Dummy(new Vector2(0, 5));
                return;
            }

            ImGui.Dummy(new(0, 5));
            ImGui.Separator();
            ImGui.Dummy(new(0, 5));

            ImGui_Ice.Draw_XPBar(Utils.Allowances, 100, $"Allowances: {Utils.Allowances}/100");
            ImGui.Text($"Next in: {Utils.NextAllowances:hh':'mm':'ss}");

            ImGui.Dummy(new Vector2(0, 5));
            ImGui.Separator();
            ImGui.Dummy(new Vector2(0, 5));
        }

        public static bool RowSelectable(string id, bool isSelected, float height = 0f)
        {
            ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(0, 0, 0, 0));
            ImGui.PushStyleColor(ImGuiCol.HeaderHovered, new Vector4(0, 0, 0, 0));
            ImGui.PushStyleColor(ImGuiCol.HeaderActive, new Vector4(0, 0, 0, 0));

            bool clicked = ImGui.Selectable(id, isSelected,
                ImGuiSelectableFlags.SpanAllColumns, new Vector2(0, height));

            ImGui.PopStyleColor(3);

            if (isSelected)
                ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(ImGuiCol.HeaderActive));
            else if (ImGui.IsItemHovered())
                ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(ImGuiCol.HeaderHovered));

            return clicked;
        }

        public static void DrawSelectable_Icon(WindowInfo info, WindowSelection selection, bool compact)
        {
            FontAwesomeIcon icon = info.Icon;
            string label = info.Label;
            WindowSelection tab = selection;

            bool isSelected = C.SelectedTab == tab;
            float scale = ImGuiHelpers.GlobalScale;
            float rowHeight = 25 * scale;

            ImGui.TableNextRow();

            // --- Column 0: accent bar (paints just this cell when selected) ---
            ImGui.TableNextColumn();
            if (isSelected)
            {
                var color = C.UseIceTheme ? Theme_Colors.SidebarAccent : ImGuiColors.ParsedGold;

                ImGui.TableSetBgColor(ImGuiTableBgTarget.CellBg, ImGui.GetColorU32(color));
            }

            // --- Column 1: icon ---
            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.Dummy(new(0.1f));
            ImGui.SameLine();
            ImGui_Ice.Icon(icon);

            // --- Column 2: label + row-spanning selectable ---
            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();

            string selectableLabel = compact ? $"##{tab}" : $"{label}##{tab}";
            bool clicked = RowSelectable(selectableLabel, isSelected, rowHeight);
            if (ImGui.IsItemHovered() && info.HoverHint != string.Empty)
                ImGui.SetTooltip(info.HoverHint);

            if (clicked)
                SelectTab(tab);

            if (compact && ImGui.IsItemHovered())
                ImGui.SetTooltip(label);
        }

        public static void DrawSelectable_Icon_Small(WindowInfo info, WindowSelection selection, bool compact)
        {
            FontAwesomeIcon icon = info.Icon;
            string label = info.Label;
            WindowSelection tab = selection;

            bool SmallRowSelectable(string id, bool isSelected, float height = 0f)
            {
                ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(0, 0, 0, 0));
                ImGui.PushStyleColor(ImGuiCol.HeaderHovered, new Vector4(0, 0, 0, 0));
                ImGui.PushStyleColor(ImGuiCol.HeaderActive, new Vector4(0, 0, 0, 0));

                // Center the label vertically within the given height
                ImGui.PushStyleVar(ImGuiStyleVar.SelectableTextAlign, new Vector2(0f, 0.5f));

                bool clicked = ImGui.Selectable(id, isSelected,
                    ImGuiSelectableFlags.SpanAllColumns, new Vector2(0, height));

                ImGui.PopStyleVar();
                ImGui.PopStyleColor(3);

                if (isSelected)
                    ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(ImGuiCol.HeaderActive));
                else if (ImGui.IsItemHovered())
                    ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(ImGuiCol.HeaderHovered));

                return clicked;
            }

            bool isSelected = C.SelectedTab == tab;
            float scale = ImGuiHelpers.GlobalScale;

            float textHeight = ImGui.GetTextLineHeight();
            float rowHeight = textHeight + 4 * scale;

            // Measure the icon with the icon font so centering is accurate
            ImGui.PushFont(UiBuilder.IconFont);
            float iconHeight = ImGui.GetTextLineHeight();
            ImGui.PopFont();
            float iconOffsetY = (rowHeight - iconHeight) * 0.5f;

            ImGui.TableNextRow(ImGuiTableRowFlags.None, rowHeight);

            // --- Column 0: accent bar (paints just this cell when selected) ---
            ImGui.TableNextColumn();
            if (isSelected)
            {
                var color = C.UseIceTheme ? Theme_Colors.SidebarAccent : ImGuiColors.ParsedGold;
                ImGui.TableSetBgColor(ImGuiTableBgTarget.CellBg, ImGui.GetColorU32(color));
            }

            // --- Column 1: icon, centered within the row ---
            ImGui.TableNextColumn();
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + iconOffsetY);
            ImGui.Dummy(new(0.1f));
            ImGui.SameLine();
            ImGui_Ice.Icon(icon);

            // --- Column 2: label + row-spanning selectable (label is centered) ---
            ImGui.TableNextColumn();

            string selectableLabel = compact ? $"##{tab}" : $"{label}##{tab}";
            bool clicked = SmallRowSelectable(selectableLabel, isSelected, rowHeight);

            if (ImGui.IsItemHovered() && info.HoverHint != string.Empty)
                ImGui.SetTooltip(info.HoverHint);

            if (clicked)
                SelectTab(tab);

            if (compact && ImGui.IsItemHovered())
                ImGui.SetTooltip(label);
        }

        private static bool IconTabButton(FontAwesomeIcon icon, string label, string hint, bool isSelected)
        {
            float scale = ImGuiHelpers.GlobalScale;
            float availX = ImGui.GetContentRegionAvail().X;
            bool ice = C.UseIceTheme;
            bool small = C.Compact_Ui;

            string iconStr = icon.ToIconString();

            // Measure the icon first so the button size follows the font size
            ImGui.PushFont(UiBuilder.IconFont);
            var iconSize = ImGui.CalcTextSize(iconStr);
            ImGui.PopFont();

            // Compact_Ui = tighter padding around the icon + tighter spacing between buttons
            float padding = (small ? 4f : 9f) * scale;

            // Size must NOT depend on availX, otherwise the scrollbar appearing shrinks the buttons,
            // which removes the scrollbar, which grows them again (flicker loop).
            float side = MathF.Max(iconSize.X, iconSize.Y) + padding * 2f;
            var buttonSize = new Vector2(side, side);

            using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing,
                new Vector2(ImGui.GetStyle().ItemSpacing.X, (small ? 2f : 4f) * scale));

            // Center the button horizontally in the sidebar (never go left of the content edge)
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (availX - side) * 0.5f));

            var pos = ImGui.GetCursorScreenPos();
            bool clicked = ImGui.InvisibleButton($"##tab_{label}", buttonSize);

            bool hovered = ImGui.IsItemHovered();
            bool active = ImGui.IsItemActive();

            var drawList = ImGui.GetWindowDrawList();
            var rounding = ImGui.GetStyle().FrameRounding;

            // --- Colors per theme ---
            Vector4 selectedFill = ice ? Theme_Colors.DeepIceBlue : ImGui.GetStyle().Colors[(int)ImGuiCol.Button];
            Vector4 hoverFill = ice ? Theme_Colors.HeaderBg : ImGui.GetStyle().Colors[(int)ImGuiCol.ButtonHovered];
            Vector4 activeFill = ice ? Theme_Colors.ButtonActive : ImGui.GetStyle().Colors[(int)ImGuiCol.ButtonActive];
            Vector4 accent = ice ? Theme_Colors.IceBlue : ImGuiColors.ParsedGold;
            Vector4 hoverIcon = ice ? Theme_Colors.FrostWhite : ImGui.GetStyle().Colors[(int)ImGuiCol.Text];

            // --- Background ---
            if (active)
                drawList.AddRectFilled(pos, pos + buttonSize, ImGui.GetColorU32(activeFill), rounding);
            else if (hovered)
                drawList.AddRectFilled(pos, pos + buttonSize, ImGui.GetColorU32(hoverFill), rounding);
            else if (isSelected)
                drawList.AddRectFilled(pos, pos + buttonSize, ImGui.GetColorU32(selectedFill), rounding);

            // --- Border (selected only) ---
            if (isSelected)
                drawList.AddRect(pos, pos + buttonSize, ImGui.GetColorU32(accent), rounding, ImDrawFlags.None, 1.5f);

            // --- Icon ---
            var iconColor = isSelected ? accent
                          : hovered ? hoverIcon
                          : ImGuiColors.DalamudGrey;

            ImGui.PushFont(UiBuilder.IconFont);
            var iconPos = pos + (buttonSize - iconSize) * 0.5f;
            drawList.AddText(iconPos, ImGui.GetColorU32(iconColor), iconStr);
            ImGui.PopFont();

            // Label first, then the hover hint underneath it (if the tab has one)
            if (hovered)
                ImGui.SetTooltip(hint == string.Empty ? label : $"{label}\n{hint}");

            return clicked;
        }
    }
}