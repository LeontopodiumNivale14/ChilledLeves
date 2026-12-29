using ChilledLeves.Enums;
using ChilledLeves.Resources;
using ChilledLeves.Scheduler.Handlers;
using ChilledLeves.Scheduler.Tasks;
using ChilledLeves.Utilities;
using ChilledLeves.Utilities.GatheringHelper;
using ChilledLeves.Utilities.LeveSheets;
using Dalamud.Interface.Utility.Raii;
using ECommons.GameHelpers;
using Lumina.Excel.Sheets;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ChilledLeves.Ui.MainWindow_Tabs.Route_Info
{
    /// <summary>
    /// Everything the Node Editor shows for the route and node that are open.
    /// </summary>
    internal static class Route_Details
    {
        public static uint SelectedRoute = 0;
        public static string? LastSavedAt = null;

        private static List<uint> ValidShards = new();

        // What the open route looked like when it was picked/last saved, so just looking at routes doesn't write any files
        private static string _savedSnapshot = string.Empty;

        public static void UpdateRoute(uint selectedRoute)
        {
            if (selectedRoute == SelectedRoute)
                return;

            if (C.SaveOnRouteChange)
                SaveOpenRoute();

            SelectedRoute = selectedRoute;
            _savedSnapshot = RouteLoader.Leve_Routes.TryGetValue(selectedRoute, out var route) ? RouteLoader.Snapshot(route) : string.Empty;
        }

        /// <summary>Saves the open route and its zone, if there's anything new on them</summary>
        public static void SaveOpenRoute()
        {
            if (!RouteLoader.Leve_Routes.TryGetValue(SelectedRoute, out var route))
                return;

            if (RouteLoader.Snapshot(route) != _savedSnapshot)
                SaveRouteAndNodes(route);
            else if (RouteLoader.IsDirty(route.TerritoryId))
                NodeRecorder.SaveZone(route.TerritoryId);
        }

        /// <summary>Last chance to write things out, for when the plugin gets turned off</summary>
        public static void SaveOnUnload()
        {
            if (C.SaveOnRouteChange)
                SaveOpenRoute();
            if (C.AutoSaveRecordedNodes)
                NodeRecorder.SaveAllDirty();
        }

        internal static void SaveRouteAndNodes(GatheringRoute route)
        {
            if (!RouteLoader.SaveRoute(route, C.RouteSaveLocation))
                return;

            if (route.LeveId == SelectedRoute)
                _savedSnapshot = RouteLoader.Snapshot(route);

            if (!RouteLoader.IsDirty(route.TerritoryId) || NodeRecorder.SaveZone(route.TerritoryId))
                LastSavedAt = DateTime.Now.ToString("HH:mm:ss");
        }

        /// <summary>
        /// Leve map flag and travel buttons
        /// </summary>
        internal static void DrawLeveButtons(GatheringRoute route)
        {
            if (SheetInfo.LeveInfo.TryGetValue(route.LeveId, out var leve))
            {
                if (ImGuiEx.IconButton(FontAwesomeIcon.Flag, "Leve Flag"))
                    Utils.SetGatheringRingFromWorld(leve.GatherArea.TerritoryId, leve.GatherArea.Location, leve.GatherArea.Radius, leve.Name);
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("Leve Flag");
                ImGui.SameLine();
            }

            if (ImGuiEx.IconButton(FontAwesomeIcon.TrainTram, "Flag Fly To"))
            {
                if (!Task_MappingTheRealm.UseMappingTheRealm)
                    Svc.Commands.ProcessCommand("/vnav flyflag");
                else if (P.mappingTheRealm.GetMapFlagPosition() is { } flag)
                    Task_MappingTheRealm.MoveOnce(flag, true);
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Flag Fly To");

            ImGui.SameLine();
            using (ImRaii.Disabled(!RouteLoader.HasNodes(route)))
            {
                if (ImGuiEx.IconButtonWithText(FontAwesomeIcon.Leaf, "Move to 1st node"))
                    Task_Travel.Aethernet_GatheringTravel(route);
            }
        }

        /// <summary>
        /// Aetheryte button + shard picker popup for a route.
        /// </summary>
        internal static void DrawAetheryteButton(GatheringRoute routeInfo)
        {
            ImGui.AlignTextToFramePadding();
            ImGui.Text("Aetheryte:");
            ImGui.SameLine();

            var name = ExcelHelper.Sheet_Aetheryte.GetRow(routeInfo.AetheryteId).PlaceName.Value.Name.ToString();

            if (ImGui.Button($"[{routeInfo.AetheryteId}] {name}"))
            {
                ValidShards.Clear();
                var territory = routeInfo.TerritoryId;
                if (territory == 399)
                    territory = 478;

                foreach (var shard in Utils.Aethernet.Where(x => x.Value.TerritoryId == territory))
                {
                    ValidShards.Add(shard.Key);
                }

                ImGui.OpenPopup("Select Shard");
            }

            using (var shardPopup = ImRaii.Popup("Select Shard"))
            {
                if (shardPopup.Success)
                {
                    if (ValidShards.Count > 0)
                    {
                        foreach (var shard in ValidShards)
                        {
                            bool isSelected = routeInfo.AetheryteId == shard;
                            var position = Utils.Aethernet[shard].Position;
                            var territory = Utils.Aethernet[shard].TerritoryId;

                            var aetheryteName = ExcelHelper.Sheet_Aetheryte.GetRow(shard).PlaceName.Value.Name.ToString();
                            if (Player.Territory.RowId == territory)
                            {
                                aetheryteName += $" {Player.DistanceTo(position):N2}";
                            }

                            if (ImGui.Selectable($"[{shard}] {aetheryteName}##{shard}_ID", isSelected))
                            {
                                routeInfo.AetheryteId = shard;
                                ImGui.CloseCurrentPopup();
                            }
                        }
                    }
                    else
                    {
                        ImGui.Text("Hey! You don't have any shards here");
                        if (ImGui.Button("Close Popup"))
                        {
                            ImGui.CloseCurrentPopup();
                        }
                    }
                }
            }
        }

        internal static void RouteDetails(GatheringRoute route)
        {
            using var table = ImRaii.Table($"Route Details: {route.LeveId}", 2, ImGuiTableFlags.RowBg | ImGuiTableFlags.Borders | ImGuiTableFlags.SizingFixedFit);
            if (!table.Success)
                return;

            void Row(string label, string value)
            {
                ImGui.TableNextRow();
                ImGui.TableSetColumnIndex(0);
                ImGui.Text(label);
                ImGui.TableNextColumn();
                ImGui.Text(value);
            }

            SheetInfo.LeveInfo.TryGetValue(route.LeveId, out var leve);

            Row("ID", $"{route.LeveId}");
            Row("Leve", leve?.Name ?? "???");
            Row("Territory", $"[{route.TerritoryId}] {ExcelHelper.GetTerritoryName(route.TerritoryId)}");
            Row("Expansion", RouteExpansion(route.ExpansionId));
            Row("Job", $"{route.GatheringJob}");
            Row("Lv.", $"{leve?.Level ?? 0}");
            Row("Rule", $"{leve?.GatheringRule}");

            Row("Node[s]", $"{route.NodeIds.Count}");
            ImGui.SameLine();
            ImGui.TextDisabled("?");
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(string.Join("\n", route.NodeIds));

            var author = route.Author ?? string.Empty;
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            ImGui_Ice.Table_VertCenterText("Author(s)");
            ImGui.TableNextColumn();
            ImGui.SetNextItemWidth(200);
            if (ImGui.InputText("##authors", ref author, 128))
                route.Author = author.Length > 0 ? author : null;
        }

        private static string RouteExpansion(ExpansionIds expansion) => expansion switch
        {
            ExpansionIds.ARR => "ARR",
            ExpansionIds.HW => "Heavensward",
            ExpansionIds.StB => "Stormblood",
            ExpansionIds.ShB => "Shadowbringers",
            ExpansionIds.EW => "Endwalker",
            ExpansionIds.DT => "Dawntrail",
            _ => "New/???"
        };

        internal static void ItemDetails(GatheringRoute route)
        {
            if (!SheetInfo.LeveInfo.TryGetValue(route.LeveId, out var leve) || leve.GatheringRequirement.Items.Count == 0)
            {
                ImGui.TextDisabled("No items listed for this leve.");
                return;
            }

            foreach (var item in leve.GatheringRequirement.Items)
            {
                var name = Svc.Data.GetExcelSheet<EventItem>().TryGetRow(item.ItemId, out var eventItem) ? eventItem.Name.ToString()
                         : Svc.Data.GetExcelSheet<Item>().TryGetRow(item.ItemId, out var normalItem) ? normalItem.Name.ToString()
                         : $"[{item.ItemId}]";
                ImGui.Text($"{item.Amount}x {name}");
            }
        }

        private static bool _isGeneratingFan = false;
        private static string _fanGenStatus = string.Empty;

        /// <summary>
        /// Picto colour editors (group colours, fans, spheres). Shown in Settings > Route Editor Options.
        /// </summary>
        internal static void DrawPictoColorEditors()
        {
            if (ImGui.CollapsingHeader("Gather Point Color Editor"))
            {
                foreach (var group in C.Picto_GroupColors)
                {
                    ImGui.Text($"Group {group.Key}");
                    var primary = group.Value.Primary;
                    var secondary = group.Value.Secondary;

                    ImGui.PushID($"Picto Group Colors {group.Key}");

                    if (ImGui.ColorEdit4("Primary Color", ref primary))
                    {
                        C.Picto_GroupColors[group.Key].Primary = primary;
                        C.SaveDebounced();
                    }

                    if (ImGui.ColorEdit4("Secondary Color", ref secondary))
                    {
                        C.Picto_GroupColors[group.Key].Secondary = secondary;
                        C.SaveDebounced();
                    }

                    ImGui.PopID();
                }
            }

            if (ImGui.CollapsingHeader("Fan & Sphere Colors"))
            {
                var color_GatherFan = C.Picto_GatherFanColor;
                if (ImGui.ColorEdit4("Gathering Fan", ref color_GatherFan))
                {
                    C.Picto_GatherFanColor = color_GatherFan;
                    C.SaveDebounced();
                }

                var color_FlightFan = C.Picto_FlightFanColor;
                if (ImGui.ColorEdit4("Landing Fan", ref color_FlightFan))
                {
                    C.Picto_FlightFanColor = color_FlightFan;
                    C.SaveDebounced();
                }

                var color_SelectedFan = C.Picto_SelectedFan;
                if (ImGui.ColorEdit4("Selected Fan", ref color_SelectedFan))
                {
                    C.Picto_SelectedFan = color_SelectedFan;
                    C.SaveDebounced();
                }

                var color_GeneralSphere = C.Picto_GeneralSphere;
                if (ImGui.ColorEdit4("General Sphere", ref color_GeneralSphere))
                {
                    C.Picto_GeneralSphere = color_GeneralSphere;
                    C.SaveDebounced();
                }

                var color_SelectedSphere = C.Picto_SelectedSphere;
                if (ImGui.ColorEdit4("Selected Sphere", ref color_SelectedSphere))
                {
                    C.Picto_SelectedSphere = color_SelectedSphere;
                    C.SaveDebounced();
                }
            }
        }

        /// <summary>
        /// Position/flying/fan editor for one node location.
        /// </summary>
        internal static void DrawLocationEditor(NodeLocation editorNode)
        {
            PictoManager.DrawArrowToward(editorNode.Position, 0.606f, 0.05f, 2.952f, 0.7f, 0.33f, Utils.ToUintABGR(C.Picto_SelectedFan), 3.5f);

            ImGui.Text($"Node Position: {editorNode.Position.X:N2}, {editorNode.Position.Y:N2}, {editorNode.Position.Z:N2}");
            bool fly = editorNode.RequiresFlying;
            if (ImGui.Checkbox("Flying Required", ref fly))
            {
                editorNode.RequiresFlying = fly;
            }

            Fan_Compare.DrawOptions();
            // Otherwise a failed generate looks like the button did nothing
            if (_fanGenStatus.Length > 0)
                ImGui.TextWrapped(_fanGenStatus);

            #region Gathering Fan Info

            ImGui.Separator();
            ImGui.Text($"Gathering Location");
            var gatherInfo = editorNode.Gathering_FanInfo;

            var gather_FanStart = gatherInfo.Fan_StartAngle;
            var gather_FanEnd = gatherInfo.Fan_EndAngle;
            var gather_FanMin = gatherInfo.Fan_DistanceMin;
            var gather_FanMax = gatherInfo.Fan_DistanceMax;
            var gather_Height = gatherInfo.Fan_Height;

            ImGui.PushID("Fan: Gathering");

            ImGui.SetNextItemWidth(100);
            if (ImGui.DragFloat("Start", ref gather_FanStart, 1, 0, 360))
            {
                gatherInfo.Fan_StartAngle = gather_FanStart;
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(100);
            if (ImGui.DragFloat("End", ref gather_FanEnd, 1, 0, 360))
            {
                gatherInfo.Fan_EndAngle = gather_FanEnd;
            }

            ImGui.SetNextItemWidth(100);
            if (ImGui.DragFloat("Min Distance", ref gather_FanMin, 0.2f, 0, 4))
            {
                gatherInfo.Fan_DistanceMin = gather_FanMin;
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(100);
            if (ImGui.DragFloat("Max Distance", ref gather_FanMax, 0.2f, 0, 4))
            {
                gatherInfo.Fan_DistanceMax = gather_FanMax;
            }

            ImGui.SetNextItemWidth(100);
            if (ImGui.DragFloat("Height", ref gather_Height, 0.1f, 0, 5))
            {
                gatherInfo.Fan_Height = gather_Height;
            }

            using (var disabled = ImRaii.Disabled(_isGeneratingFan || !ImGui.IsKeyDown(ImGuiKey.LeftShift)))
            {
                if (ImGui.Button("Generate Fan"))
                {
                    _ = GenerateFanForNode(editorNode);
                }
            }

            ImGui.SameLine();
            if (ImGuiEx.IconButton(FontAwesomeIcon.Feather, "Pathfind Fly: Fly"))
            {
                var randomPos = editorNode.GetRandomGatherPosition(Player.Position);
                IceLogging.Verbose($"Node Position: {randomPos:N2}", "Route Editor");

                Task_MappingTheRealm.MoveOnce(randomPos, true);
            }
            ImGui.SameLine();
            if (ImGuiEx.IconButton(FontAwesomeIcon.Running, "Pathfind Fly: Ground"))
            {
                var randomPos = editorNode.GetRandomGatherPosition(Player.Position);
                IceLogging.Verbose($"Node Position: {randomPos:N2}", "Route Editor");

                Task_MappingTheRealm.MoveOnce(randomPos, false);
            }

            ImGui.SameLine();
            using (ImRaii.Disabled(!ImGui.IsKeyDown(ImGuiKey.LeftShift)))
            {
                if (ImGui.Button("Basic Fan"))
                {
                    gatherInfo.Fan_StartAngle = 0;
                    gatherInfo.Fan_EndAngle = 359;
                    gatherInfo.Fan_DistanceMin = 1;
                    gatherInfo.Fan_DistanceMax = 2;
                    gatherInfo.Fan_Height = 0;
                }
            }
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            {
                ImGui.SetTooltip("Hold Shift to Allow");
            }

            ImGui.PopID();

            #endregion

            #region Flight Fan Info

            ImGui.Separator();
            ImGui.Text("Landing Location");
            var flightInfo = editorNode.Flight_FanInfo;

            var flight_FanStart = flightInfo.Fan_StartAngle;
            var flight_FanEnd = flightInfo.Fan_EndAngle;
            var flight_FanMin = flightInfo.Fan_DistanceMin;
            var flight_FanMax = flightInfo.Fan_DistanceMax;
            var flight_Height = flightInfo.Fan_Height;

            ImGui.PushID($"Fan: Flight");

            ImGui.SetNextItemWidth(100);
            if (ImGui.DragFloat("Start", ref flight_FanStart, 1, 0, 360))
            {
                flightInfo.Fan_StartAngle = flight_FanStart;
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(100);
            if (ImGui.DragFloat("End", ref flight_FanEnd, 1, 0, 360))
            {
                flightInfo.Fan_EndAngle = flight_FanEnd;
            }

            ImGui.SetNextItemWidth(100);
            if (ImGui.DragFloat("Min Distance", ref flight_FanMin, 0.2f, 0, 4))
            {
                flightInfo.Fan_DistanceMin = flight_FanMin;
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(100);
            if (ImGui.DragFloat("Max Distance", ref flight_FanMax, 0.2f, 0, 4))
            {
                flightInfo.Fan_DistanceMax = flight_FanMax;
            }

            ImGui.SetNextItemWidth(100);
            if (ImGui.DragFloat("Height", ref flight_Height, 0.1f, 0, 5))
            {
                flightInfo.Fan_Height = flight_Height;
            }

            using (var disabled = ImRaii.Disabled(_isGeneratingFan || !ImGui.IsKeyDown(ImGuiKey.LeftShift)))
            {
                if (ImGui.Button("Generate Fan"))
                {
                    _ = GenerateFlightFanForNode(editorNode);
                }
            }

            ImGui.SameLine();
            if (ImGuiEx.IconButton(FontAwesomeIcon.Feather, "Pathfind Ground: Fly"))
            {
                var randomPos = editorNode.GetRandomFlightPosition(Player.Position);
                Task_MappingTheRealm.MoveOnce(randomPos, true);
            }
            ImGui.SameLine();
            if (ImGuiEx.IconButton(FontAwesomeIcon.Running, "Pathfind Ground: Ground"))
            {
                var randomPos = editorNode.GetRandomFlightPosition(Player.Position);
                Task_MappingTheRealm.MoveOnce(randomPos, false);
            }

            ImGui.SameLine();
            if (ImGui.Button("Match to Gathering Fan"))
            {
                flightInfo.Fan_StartAngle = gather_FanStart;
                flightInfo.Fan_EndAngle = gather_FanEnd;
                flightInfo.Fan_DistanceMin = gather_FanMin;
                flightInfo.Fan_DistanceMax = gather_FanMax;
                flightInfo.Fan_Height = gather_Height;
            }

            ImGui.SameLine();
            if (ImGui.Button("Move to behind Gathering Fan"))
            {
                flightInfo.Fan_StartAngle = gather_FanStart;
                flightInfo.Fan_EndAngle = gather_FanEnd;
                flightInfo.Fan_DistanceMin = gather_FanMax + 0.2f;
                flightInfo.Fan_DistanceMax = 4;
                flightInfo.Fan_Height = gather_Height;
            }

            ImGui.PopID();


            #endregion
        }

        /// <summary>Closest nodes first. Groups still go in their own order, this is just the order inside of them.</summary>
        internal static void SortNodesByDistance(GatheringRoute route, Vector3 from)
        {
            float Distance(uint nodeId) => RouteLoader.GetNode(route.TerritoryId, nodeId) is { Locations.Count: > 0 } node
                ? node.Locations.Min(x => Vector3.DistanceSquared(x.Position, from))
                : float.MaxValue;

            route.NodeIds = route.NodeIds.OrderBy(Distance).ToList();
        }

        internal static void SwapNodeOrder(GatheringRoute route, uint nodeA, uint nodeB)
        {
            var idxA = route.NodeIds.IndexOf(nodeA);
            var idxB = route.NodeIds.IndexOf(nodeB);
            if (idxA < 0 || idxB < 0)
                return;

            (route.NodeIds[idxA], route.NodeIds[idxB]) = (route.NodeIds[idxB], route.NodeIds[idxA]);
        }

        private static Task GenerateFanForNode(NodeLocation route) =>
            GenerateFan("Gathering", route, route.Gathering_FanInfo, () => FanSource.GenerateGatheringAsync(route));

        private static Task GenerateFlightFanForNode(NodeLocation route) =>
            GenerateFan("Flight", route, route.Flight_FanInfo, () => FanSource.GenerateLandingAsync(route));

        private static async Task GenerateFan(string name, NodeLocation route, FanInfo target, Func<Task<FanResult?>> find)
        {
            _isGeneratingFan = true;
            _fanGenStatus = string.Empty;

            try
            {
                var result = await find();
                if (result == null)
                {
                    _fanGenStatus = $"{name}: no usable ground found around this node.";
                    if (C.FanGen_StayLevel)
                        _fanGenStatus += " Unticking \"Keep fans at node height or below\" may help.";
                    return;
                }

                // Everything after the await above runs on a thread-pool thread; the editor draws and saves
                // this fan on the game thread, so the result is written there.
                var fan = result.Fan;
                await Svc.Framework.RunOnFrameworkThread(() =>
                {
                    target.Fan_StartAngle = fan.Fan_StartAngle;
                    target.Fan_EndAngle = fan.Fan_EndAngle;
                    target.Fan_DistanceMin = fan.Fan_DistanceMin;
                    target.Fan_DistanceMax = fan.Fan_DistanceMax;
                    target.Fan_Height = fan.Fan_Height;
                });

                var summary = $"{fan.Fan_StartAngle}→{fan.Fan_EndAngle} (arc {result.Arc}°), dist {fan.Fan_DistanceMin:F1}→{fan.Fan_DistanceMax:F1}, height {fan.Fan_Height:F2}";
                if (!result.Reachable)
                    summary += ". No path found to it, check it before using it";
                _fanGenStatus = $"{name} fan generated! {summary}";
                IceLogging.Info($"[FanGen] {name} {route.Position}: FFXIV {summary}");
            }
            catch (Exception ex)
            {
                _fanGenStatus = $"Error: {ex.Message}";
                IceLogging.Error($"[FanGen] {name} failed: {ex.Message}");
            }
            finally
            {
                _isGeneratingFan = false;
            }
        }
    }
}
