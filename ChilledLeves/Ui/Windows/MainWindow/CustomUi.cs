using ChilledLeves.Enums;
using ChilledLeves.Gui;
using ChilledLeves.Utilities;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace ChilledLeves.Ui.Windows.MainWindow
{
    internal partial class Window_Main
    {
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
            {
                if (!_indicatorOwnsSelection)
                    ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(ImGuiCol.HeaderActive));
            }
            else if (ImGui.IsItemHovered())
            {
                ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(ImGuiCol.HeaderHovered));
            }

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

            // --- Column 0: accent bar (the indicator draws it while animating) ---
            ImGui.TableNextColumn();
            if (isSelected && !_indicatorOwnsSelection)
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
                {
                    if (!_indicatorOwnsSelection)
                        ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(ImGuiCol.HeaderActive));
                }
                else if (ImGui.IsItemHovered())
                {
                    ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(ImGuiCol.HeaderHovered));
                }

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

            // --- Column 0: accent bar (the indicator draws it while animating) ---
            ImGui.TableNextColumn();
            if (isSelected && !_indicatorOwnsSelection)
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

            // The sliding indicator paints the selected fill/border while it owns the selection
            bool paintSelected = isSelected && !_indicatorOwnsSelection;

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
            else if (paintSelected)
                drawList.AddRectFilled(pos, pos + buttonSize, ImGui.GetColorU32(selectedFill), rounding);

            // --- Border (selected only) ---
            if (paintSelected)
                drawList.AddRect(pos, pos + buttonSize, ImGui.GetColorU32(accent), rounding, ImDrawFlags.None, 1.5f);

            // --- Icon ---
            Vector4 baseIconColor = hovered ? hoverIcon : ImGuiColors.DalamudGrey;
            Vector4 iconColor;

            if (_indicatorOwnsSelection)
            {
                // Follow the sliding box: 0 = indicator nowhere near, 1 = box sits exactly on this button
                float top = MathF.Max(pos.Y, _indScreenMin.Y);
                float bottom = MathF.Min(pos.Y + side, _indScreenMax.Y);
                float overlap = Math.Clamp((bottom - top) / side, 0f, 1f) * _indScreenAlpha;

                iconColor = Vector4.Lerp(baseIconColor, accent, overlap);
            }
            else
            {
                iconColor = isSelected ? accent : baseIconColor;
            }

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
