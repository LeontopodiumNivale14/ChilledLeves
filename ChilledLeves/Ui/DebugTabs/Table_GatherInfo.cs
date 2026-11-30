using ChilledLeves.Gui;
using ChilledLeves.Utilities;
using ChilledLeves.Utilities.LeveSheets;
using ECommons.ExcelServices;
using System.Collections.Generic;

namespace ChilledLeves.Ui.DebugTabs
{
    internal class Table_GatherInfo
    {
        private static readonly List<Job> gatherClasses = new() { Job.MIN, Job.BTN };

        public static void Draw()
        {
            if (ImGui.BeginTable("ChilledLeves: Debug Gathering Table", 4, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg))
            {
                ImGui.TableSetupColumn("LeveId");
                ImGui.TableSetupColumn("Job");
                ImGui.TableSetupColumn("Name");
                ImGui.TableSetupColumn("Map Info");

                foreach (var leve in SheetInfo.LeveInfo.Where(x => gatherClasses.Contains(x.Value.Job)))
                {
                    ImGui.TableNextRow();
                    ImGui.TableSetColumnIndex(0);
                    ImGui.Text($"{leve.Key}");

                    ImGui.TableNextColumn();
                    var iconInfo = SheetInfo.AssignmentIcons[leve.Value.JobAssignmentType];
                    GameIcons.DrawInline(iconInfo.IconId, false);

                    ImGui.TableNextColumn();
                    ImGui.Text($"{leve.Value.Name}");

                    var mapInfo = leve.Value.GatherArea;

                    ImGui.TableNextColumn();
                    if (ImGuiEx.IconButton(FontAwesomeIcon.Flag, $"{leve.Value.Name}_Location"))
                    {
                        // Utils.SetFlagForNPC(mapInfo.TerritoryId, mapInfo.Location.X, mapInfo.Location.Z);
                        Utils.SetGatheringRingFromWorld(mapInfo.TerritoryId, mapInfo.Location, mapInfo.Radius, $"{leve.Value.Name}");
                    }
                    if (ImGui.IsItemHovered())
                    {
                        ImGui.BeginTooltip();
                        ImGui.Text($"{mapInfo.Location.X}, {mapInfo.Location.Y}, {mapInfo.Location.Z}");
                        ImGui.EndTooltip();
                    }
                }

                ImGui.EndTable();
            }
        }
    }
}
