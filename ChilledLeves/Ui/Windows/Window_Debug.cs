using ChilledLeves.Ui.DebugTabs;
using Dalamud.Interface.Utility.Raii;
using System.Collections.Generic;

namespace ChilledLeves.Ui.Windows
{
    internal class Window_Debug : Window
    {
        public Window_Debug() : base($"Chilled Leves: Debug [{P.GetType().Assembly.GetName().Version}]###ChilledLeves_Debug")
        {
            Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
            SizeConstraints = new()
            {
                MinimumSize = new(200, 200)
            };
            P.windowSystem.AddWindow(this);
        }

        public void Dispose()
        {
            P.windowSystem.RemoveWindow(this);
        }

        private static string SelectedTab = "Table: Leve Details";

        private static readonly Dictionary<string, Action> DebugTabs = new()
        {
            ["Table: Logs"] = () => Table_Logs.Draw(),
            ["Table: Npc Info"] = () => Table_NpcInfo.Draw(),
            ["Table: Aethernet"] = () => Table_Aethernet.Draw(),
            ["Table: Gathering Info"] = () => Table_GatherInfo.Draw(),
            ["Table: Raw Info"] = () => Table_RawInfo.Draw(),

            ["Ui: Player Info"] = () => Ui_PlayerInfo.Draw(),
            ["Ui: Gathering Route"] = () => Ui_GatherEditor.Draw(),
            ["UI: Gathering Actions"] = () => Ui_GatheringActions.Draw(),
            ["Ui: Deep Dungeon?"] = () => Ui_DeepDungeonTeset.Draw(),
            ["Ui: Select String"] = () => Ui_SelectString.Draw(),

            ["Game: Gathering Items"] = () => Game_GatheringItems.Draw(),
            ["Game: Leve Window"] = () => Game_GuildLeves.Draw(),
            ["Game: Journal Leve"] = () => Game_JournalDetail.Draw(),
            ["Game: Leve Difficulty"] = () => Game_GuildLeveDifficulty.Draw(),
            ["Game: Active Leve Info"] = () => Game_LeveInfo.Draw(),
            ["Game: Map Info"] = () => Game_MapInfo.Draw(),

            ["Debug: Artisan Details"] = () => Debug_ArtisanItems.CraftingDebug(),
            ["Debug: Task Check"] = () => Debug_TaskTest.Draw(),
            ["Debug: Callbacks"] = () => AddonDebugTab.Draw(),
            ["Debug: Teleport"] = () => Debug_Teleport.Draw(),
            ["Debug: Curated List"] = () => Ui_CuratedList.Draw(),
            ["Debug: Export Leves"] = () => Debug_LeveExport.Draw(),
        };

        public override void Draw()
        {
            DrawDebugInfo();
        }

        public static void DrawDebugInfo()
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
            }

            using var style = C.UseIceTheme ? ImRaii.PushStyle(ImGuiStyleVar.FrameRounding, 4.0f) : default;

            float spacing = 10f;
            float leftPanelWidth = 200f;
            float rightPanelWidth = ImGui.GetContentRegionAvail().X - leftPanelWidth - spacing;
            float childHeight = ImGui.GetContentRegionAvail().Y;

            if (ImGui.BeginTable("Debug Window: Table Details", 2, ImGuiTableFlags.None, ImGui.GetContentRegionAvail()))
            {
                ImGui.TableSetupColumn("Selector", ImGuiTableColumnFlags.WidthFixed, 200);
                ImGui.TableSetupColumn("Details", ImGuiTableColumnFlags.WidthStretch);

                ImGui.TableNextRow();
                ImGui.TableSetColumnIndex(0);
                using var childColors = C.UseIceTheme ? ImRaii.PushColor(ImGuiCol.ChildBg, Theme_Colors.ChildBg) : default;
                if (ImGui.BeginChild("Debug Selector##DebugSelector_ChilledLeves", ImGui.GetContentRegionAvail(), true))
                {
                    foreach (var viewName in DebugTabs.Keys)
                    {
                        bool isSelected = (SelectedTab == viewName);
                        string label = isSelected ? $"→ {viewName}" : $"{viewName}";

                        if (ImGui.Selectable(label, isSelected))
                        {
                            SelectedTab = viewName;
                        }
                    }
                }
                ImGui.EndChild();

                ImGui.TableNextColumn();
                if (ImGui.BeginChild("Debug Viewer Tab##DebugViewTabDetails", ImGui.GetContentRegionAvail(), true))
                {
                    if (DebugTabs.TryGetValue(SelectedTab, out var drawAction))
                        drawAction();
                    else
                        ImGui.Text("Unknown debugger tab");
                }
                ImGui.EndChild();

                ImGui.EndTable();
            }
        }
    }
}
