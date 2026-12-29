using ChilledLeves.Resources;
using ChilledLeves.Scheduler;
using ChilledLeves.Scheduler.Handlers;
using ChilledLeves.Scheduler.Tasks;
using ChilledLeves.Utilities.GatheringHelper;
using ChilledLeves.Utilities.LeveSheets;
using Dalamud.Interface.Utility.Raii;
using ECommons.ExcelServices;
using ECommons.GameHelpers;
using System.Collections.Generic;

namespace ChilledLeves.Ui.MainWindow_Tabs.Route_Info
{
    /// <summary>
    /// The one route/node editor: pick a zone, pick a leve in it, arrange its node groups,
    /// then pick a node to record/blacklist positions and edit fans.<br></br>
    /// Same editor as Gather & Chill, just with leves as the routes (so no custom routes, a leve only ever has its own nodes).
    /// </summary>
    internal static class Node_Editor
    {
        public static uint SelectedTerritory = 0;
        private static uint selectedNodeId = 0;
        private static int selectedLocationIndex = 0;
        private static bool showWholeZone = false;
        private static string zoneFilter = string.Empty;
        private static string routeFilter = string.Empty;
        private static NodeLocation? pendingLocation = null;
        public static string? LastSavedAt = null;

        // Drag and drop of node ids on the group board
        private const string DragPayload = "GATHERING_NODE";
        private static uint _draggedNodeId = 0;

        // Catches fan edits (including the async "Generate Fan") so the zone gets flagged for saving
        private static NodeLocation? fingerprintLocation = null;
        private static string fingerprint = string.Empty;

        private static readonly Vector4 BlacklistColor = new(0.5f, 0.5f, 0.5f, 1f);
        private static readonly Vector4 MissingColor = new(1f, 0.4f, 0.4f, 1f);
        private static readonly Vector4 GoodColor = new(0.5f, 1f, 0.5f, 1f);

        /// <summary>Most groups shown side by side on the node group board; more wrap onto a new row</summary>
        private const int GroupsPerRow = 3;

        private static readonly Job[] JobOrder = { Job.MIN, Job.BTN };

        public static void Draw()
        {
            NodeRecorder.MarkEditorOpen();

            try
            {
                DrawEditor();
            }
            finally
            {
                // Drag finished (cancelled, or dropped somewhere that didn't take it) -> forget the node.
                // Done after drawing: the drop itself is delivered on the frame the mouse is released.
                if (_draggedNodeId != 0 && ImGui.GetDragDropPayload().IsNull)
                    _draggedNodeId = 0;
            }
        }

        private static void DrawEditor()
        {
            var zones = NodeRecorder.Zones;
            var currentTerritory = Player.Available ? Player.Territory.RowId : 0;

            if (SelectedTerritory == 0 && zones.ContainsKey(currentTerritory))
                SelectedTerritory = currentTerritory;

            DrawRecordingOptions(currentTerritory, zones);
            ImGui.Separator();
            DrawZonePicker(zones, currentTerritory);

            if (!zones.TryGetValue(SelectedTerritory, out var zone))
            {
                ImGui.TextDisabled("Pick a zone with gathering leves.");
                return;
            }

            ImGui.Separator();
            using var id = ImRaii.PushId("Node Editor");
            DrawZoneBody(zone, currentTerritory);
        }

        #region Top bar

        private static void DrawRecordingOptions(uint currentTerritory, Dictionary<uint, NodeRecorder.ZoneInfo> zones)
        {
            var background = C.RecordNodesInBackground;
            if (ImGui.Checkbox("Record nodes in the background", ref background))
            {
                C.RecordNodesInBackground = background;
                C.SaveDebounced();
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Adds new leve node positions wherever you go, even with this window closed.");

            ImGui.SameLine();
            var whileOpen = C.RecordNodesWhileEditorOpen;
            if (ImGui.Checkbox("Record while this tab is open", ref whileOpen))
            {
                C.RecordNodesWhileEditorOpen = whileOpen;
                C.SaveDebounced();
            }

            ImGui.SameLine();
            var autoSave = C.AutoSaveRecordedNodes;
            if (ImGui.Checkbox("Auto-save", ref autoSave))
            {
                C.AutoSaveRecordedNodes = autoSave;
                C.SaveDebounced();
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"Writes changed zones to your node save folder when you leave the zone and about once a minute.\n{C.NodeSaveLocation}");

            ImGui.SameLine();
            if (ImGui.Button("Stop Current"))
                SchedulerMain.DisablePlugin();
            ImGui.SameLine();
            if (ImGui.Button("Stop Moving"))
            {
                P.navTask.Abort();
                Task_MappingTheRealm.StopMoving();
            }

            if (NodeRecorder.IsRecording)
            {
                var where = zones.TryGetValue(currentTerritory, out var here) ? here.ZoneName : "this zone has no gathering leves";
                ImGui.TextColored(GoodColor, $"Recording ({where})");
            }
            else
            {
                ImGui.TextDisabled("Not recording");
            }

            ImGui.SameLine();
            ImGui.TextDisabled($"| New this session: {NodeRecorder.RecordedThisSession}");
            if (NodeRecorder.LastRecorded != null)
            {
                ImGui.SameLine();
                ImGui.TextDisabled($"| Last: {NodeRecorder.LastRecorded}");
            }
            if (NodeRecorder.LastAutoSave != null)
            {
                ImGui.SameLine();
                ImGui.TextDisabled($"| Saved: {NodeRecorder.LastAutoSave}");
            }
            if (Route_Details.LastSavedAt != null)
            {
                ImGui.SameLine();
                ImGui.TextDisabled($"| Route saved: {Route_Details.LastSavedAt}");
            }
        }

        private static string ZoneLabel(NodeRecorder.ZoneInfo zone) => $"[{zone.TerritoryId}] {zone.ZoneName} ({zone.ExpansionId})";

        private static void DrawZonePicker(Dictionary<uint, NodeRecorder.ZoneInfo> zones, uint currentTerritory)
        {
            ImGui.AlignTextToFramePadding();
            ImGui.Text("Zone:");
            ImGui.SameLine();

            var preview = zones.TryGetValue(SelectedTerritory, out var selected) ? ZoneLabel(selected) : "Select a zone";
            ImGui.SetNextItemWidth(300);
            using (var combo = ImRaii.Combo("##NodeEditorZone", preview, ImGuiComboFlags.HeightLarge))
            {
                if (combo.Success)
                {
                    ImGui.SetNextItemWidth(-1);
                    ImGui.InputTextWithHint("##ZoneFilter", "Search...", ref zoneFilter, 64);

                    foreach (var zone in zones.Values.OrderBy(z => z.ExpansionId).ThenBy(z => z.ZoneName))
                    {
                        var label = ZoneLabel(zone);
                        if (zoneFilter.Length > 0 && !label.Contains(zoneFilter, StringComparison.OrdinalIgnoreCase))
                            continue;

                        if (RouteLoader.IsDirty(zone.TerritoryId))
                            label += " *";

                        if (ImGui.Selectable($"{label}##{zone.TerritoryId}", zone.TerritoryId == SelectedTerritory))
                            SelectZone(zone.TerritoryId);
                    }
                }
            }

            ImGui.SameLine();
            using (ImRaii.Disabled(!zones.ContainsKey(currentTerritory) || currentTerritory == SelectedTerritory))
            {
                if (ImGui.Button("Current Zone"))
                    SelectZone(currentTerritory);
            }

            ImGui.SameLine();
            var dirty = RouteLoader.IsDirty(SelectedTerritory);
            using (ImRaii.PushColor(ImGuiCol.Text, new Vector4(1f, 0.8f, 0.3f, 1f), dirty))
            {
                if (ImGui.Button(dirty ? "Save Zone*" : "Save Zone"))
                {
                    if (NodeRecorder.SaveZone(SelectedTerritory))
                        LastSavedAt = DateTime.Now.ToString("HH:mm:ss");
                }
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Saves this zone's node file (positions, fans, blacklist).\nRoutes (order, groups) save with Save Route.");

            var dirtyCount = RouteLoader.DirtyCount;
            if (dirtyCount > 0)
            {
                ImGui.SameLine();
                if (ImGui.Button($"Save All Changed ({dirtyCount})"))
                {
                    if (NodeRecorder.SaveAllDirty())
                        LastSavedAt = DateTime.Now.ToString("HH:mm:ss");
                }
            }

            if (LastSavedAt != null)
            {
                ImGui.SameLine();
                ImGui.TextColored(GoodColor, $"Saved {LastSavedAt}");
            }
        }

        private static void SelectZone(uint territoryId)
        {
            if (SelectedTerritory == territoryId)
                return;

            SelectedTerritory = territoryId;
            selectedNodeId = 0;
            selectedLocationIndex = 0;

            // Leaving the route's zone: let the route go (saves it if "save on route change" is on)
            if (RouteLoader.Leve_Routes.TryGetValue(Route_Details.SelectedRoute, out var route) && route.TerritoryId != territoryId)
                Route_Details.UpdateRoute(0);
        }

        private static void SelectRoute(uint routeId)
        {
            if (Route_Details.SelectedRoute == routeId)
                return;

            // Leves nobody made a route for yet start one from the sheets
            RouteLoader.CreateRoute(routeId);
            Route_Details.UpdateRoute(routeId);
            selectedNodeId = 0;
            selectedLocationIndex = 0;
        }

        #endregion

        #region Route helpers

        private static IEnumerable<uint> RouteNodeIds(uint routeId)
        {
            // Loaded route first: it's what gets edited and saved
            if (RouteLoader.Leve_Routes.TryGetValue(routeId, out var route))
                return route.NodeIds;
            if (SheetInfo.LeveInfo.TryGetValue(routeId, out var info))
                return info.GatheringRequirement.NodeIds;
            return Array.Empty<uint>();
        }

        private static string RouteLabel(uint routeId)
            => SheetInfo.LeveInfo.TryGetValue(routeId, out var info) ? $"Lv.{info.Level} {info.Name} [{routeId}]" : $"[{routeId}]";

        private static Job RouteJob(uint routeId)
        {
            if (SheetInfo.LeveInfo.TryGetValue(routeId, out var info))
                return info.Job;
            return RouteLoader.GetRoute(routeId).GatheringJob;
        }

        private static uint RouteLevel(uint routeId) => SheetInfo.LeveInfo.TryGetValue(routeId, out var info) ? info.Level : 0;

        /// <summary>The group a node is drawn in. Groups past GroupCount (e.g. after -Group on an old file) show in the last one.</summary>
        private static int EffectiveGroup(GatheringRoute route, uint nodeId)
            => Math.Clamp(RouteLoader.GetGroup(route, nodeId), 0, Math.Max(1, route.GroupCount) - 1);

        #endregion

        #region Zone body (3 columns)

        private static void DrawZoneBody(NodeRecorder.ZoneInfo zone, uint currentTerritory)
        {
            RouteLoader.Territories.TryGetValue(zone.TerritoryId, out var territory);
            var inZone = zone.TerritoryId == currentTerritory;

            GatheringNode? GetNode(uint nodeId) => territory != null && territory.Index.TryGetValue(nodeId, out var n) ? n : null;

            var known = zone.NodeIds.Count;
            var withData = zone.NodeIds.Count(id => GetNode(id)?.Locations.Count > 0);
            ImGui.Text($"Nodes with positions: {withData}/{known}");
            ImGui.SameLine();
            ImGui.Checkbox("Show whole zone", ref showWholeZone);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Draw every recorded position in the zone, not just the selected leve/node.");

            if (inZone)
            {
                ImGui.SameLine();
                if (ImGui.Button("Scan Now"))
                    NodeRecorder.Scan(zone.TerritoryId);
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("Add any nodes you can see right now, even if recording is off.");
            }

            RouteLoader.Leve_Routes.TryGetValue(Route_Details.SelectedRoute, out var route);
            if (route != null && route.TerritoryId != zone.TerritoryId)
                route = null;

            using (var table = ImRaii.Table("Node Editor Layout", 3, ImGuiTableFlags.BordersInner | ImGuiTableFlags.Resizable))
            {
                if (!table.Success)
                    return;

                ImGui.TableSetupColumn("Routes", ImGuiTableColumnFlags.WidthFixed, 280);
                ImGui.TableSetupColumn("Route", ImGuiTableColumnFlags.WidthFixed, 400);
                ImGui.TableSetupColumn("Node", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableNextRow();

                // Left: routes in the zone + nodes no route uses
                ImGui.TableSetColumnIndex(0);
                using (var child = ImRaii.Child("Node Editor: Route List", PanelSize(), true))
                {
                    if (child.Success)
                        DrawRouteList(zone, territory, GetNode);
                }

                // Middle: the selected route
                ImGui.TableSetColumnIndex(1);
                using (var child = ImRaii.Child("Node Editor: Route", PanelSize(), true))
                {
                    if (child.Success)
                    {
                        if (route == null)
                            ImGui.TextDisabled("Pick a leve on the left.");
                        else
                            DrawRoutePanel(route, GetNode);
                    }
                }

                // Right: the selected node's positions + fan editor
                ImGui.TableSetColumnIndex(2);
                using (var child = ImRaii.Child("Node Editor: Location Editor", PanelSize(), true))
                {
                    if (child.Success)
                        DrawSelectedNode(zone, GetNode(selectedNodeId), inZone);
                }
            }

            if (inZone && territory != null)
                DrawPictos(territory, route);
        }

        /// <summary>
        /// Fills the rest of the table cell. The cell's bottom padding isn't part of GetContentRegionAvail,
        /// so filling it exactly pushes the window a few pixels past its bottom and shows a scrollbar.
        /// </summary>
        private static Vector2 PanelSize()
        {
            var avail = ImGui.GetContentRegionAvail();
            return new Vector2(avail.X, Math.Max(50f, avail.Y - ImGui.GetStyle().CellPadding.Y * 2));
        }

        private static void DrawRouteList(NodeRecorder.ZoneInfo zone, TerritoryNodes? territory, Func<uint, GatheringNode?> getNode)
        {
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##RouteFilter", "Filter leves or node IDs...", ref routeFilter, 64);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Matches leve names/IDs, and any leve that uses a matching node ID.\nAlso filters \"Nodes not on any leve\".");
            var filter = routeFilter.Trim();

            var routeIds = zone.LeveIds.ToList();
            // Every route's nodes, filtered or not, so "not on any route" stays right
            var listed = new HashSet<uint>(routeIds.SelectMany(RouteNodeIds));

            bool RouteMatches(uint routeId)
                => filter.Length == 0
                || RouteLabel(routeId).Contains(filter, StringComparison.OrdinalIgnoreCase)
                || RouteNodeIds(routeId).Any(n => n.ToString().Contains(filter));

            if (filter.Length > 0)
                routeIds = routeIds.Where(RouteMatches).ToList();

            var jobs = JobOrder.Concat(routeIds.Select(RouteJob).Where(j => !JobOrder.Contains(j)).Distinct());
            foreach (var job in jobs)
            {
                var jobRoutes = routeIds.Where(r => RouteJob(r) == job)
                    .OrderBy(RouteLevel)
                    .ThenBy(r => r)
                    .ToList();
                if (jobRoutes.Count == 0)
                    continue;

                ImGui.Spacing();
                ImGui.TextDisabled(job switch { Job.MIN => "Miner", Job.BTN => "Botanist", _ => $"{job}" });
                ImGui.Separator();

                foreach (var routeId in jobRoutes)
                {
                    var ids = RouteNodeIds(routeId).ToList();
                    DrawRouteRow(routeId, ids, getNode);
                }
            }

            // Anything in the file no route knows about (old ids, recorded strays)
            var extra = territory?.Nodes
                .Where(n => !listed.Contains(n.NodeId))
                .Where(n => filter.Length == 0 || n.NodeId.ToString().Contains(filter))
                .ToList();

            if (filter.Length > 0 && routeIds.Count == 0 && (extra == null || extra.Count == 0))
                ImGui.TextDisabled("Nothing in this zone matches.");
            if (extra != null && extra.Count > 0)
            {
                ImGui.Spacing();
                using var tree = ImRaii.TreeNode($"Nodes not on any leve ({extra.Count})##extra");
                if (tree.Success)
                {
                    foreach (var node in extra)
                        DrawNodeRow(node.NodeId, node, "extra");
                }
            }
        }

        private static void DrawRouteRow(uint routeId, List<uint> nodeIds, Func<uint, GatheringNode?> getNode)
        {
            var missing = nodeIds.Count(id => (getNode(id)?.Locations.Count ?? 0) == 0);
            var noAetheryte = RouteLoader.GetRoute(routeId).AetheryteId == 0;

            var label = RouteLabel(routeId);
            if (missing > 0)
                label += $"  ({missing} empty)";
            if (noAetheryte)
                label += "  (no aetheryte)";

            using (ImRaii.PushColor(ImGuiCol.Text, MissingColor, missing > 0 || noAetheryte))
            {
                if (ImGui.Selectable($"{label}##route{routeId}", Route_Details.SelectedRoute == routeId))
                    SelectRoute(routeId);
            }
        }

        private static void DrawNodeRow(uint nodeId, GatheringNode? node, string scope)
        {
            var count = node?.Locations.Count ?? 0;
            var blacklisted = node?.BlacklistNode.Count ?? 0;

            var text = $"{nodeId}  ({count})";
            if (blacklisted > 0)
                text += $"  [{blacklisted} bl]";

            using (ImRaii.PushColor(ImGuiCol.Text, MissingColor, count == 0))
            {
                if (ImGui.Selectable($"{text}##{scope}_{nodeId}", selectedNodeId == nodeId))
                    SelectNode(nodeId);
            }
            NodeDragSource(nodeId);
        }

        private static void SelectNode(uint nodeId)
        {
            if (selectedNodeId == nodeId)
                return;
            selectedNodeId = nodeId;
            selectedLocationIndex = 0;
        }

        #endregion

        #region Drag and drop

        private static void NodeDragSource(uint nodeId)
        {
            if (!ImGui.BeginDragDropSource())
                return;

            _draggedNodeId = nodeId;
            ImGui.SetDragDropPayload(DragPayload, BitConverter.GetBytes(nodeId));
            ImGui.TextUnformatted($"Node {nodeId}");
            ImGui.EndDragDropSource();
        }

        /// <summary>Call right after the item to drop on. Returns the dropped node id, or 0.</summary>
        private static uint AcceptNodeDrop()
        {
            if (!ImGui.BeginDragDropTarget())
                return 0;

            uint dropped = 0;
            // Same pattern as the buff/list tabs: without AcceptBeforeDelivery a non-null payload means "dropped this frame"
            var payload = ImGui.AcceptDragDropPayload(DragPayload);
            if (!payload.IsNull && _draggedNodeId != 0)
                dropped = _draggedNodeId;

            ImGui.EndDragDropTarget();
            return dropped;
        }

        #endregion

        #region Route panel (middle)

        private static void DrawRoutePanel(GatheringRoute route, Func<uint, GatheringNode?> getNode)
        {
            // Title
            ImGui.Text($"{RouteJob(route.LeveId)} {RouteLabel(route.LeveId)}");
            Route_Details.DrawLeveButtons(route);

            // Save / aetheryte / flying
            if (ImGui.Button("Save Route"))
                Route_Details.SaveRouteAndNodes(route);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Saves the route (order, groups, aetheryte) and this zone's node file.");
            ImGui.SameLine();
            Route_Details.DrawAetheryteButton(route);
            ImGui.SameLine();
            var flyingRequired = route.FlyingNeeded;
            if (ImGui.Checkbox("Flying Req?", ref flyingRequired))
                route.FlyingNeeded = flyingRequired;

            if (ImGui.CollapsingHeader("Details"))
                Route_Details.RouteDetails(route);

            if (ImGui.CollapsingHeader("Items"))
                Route_Details.ItemDetails(route);

            ImGui.Separator();
            DrawGroupBoard(route, getNode);

        }

        private static void DrawGroupBoard(GatheringRoute route, Func<uint, GatheringNode?> getNode)
        {
            if (route.GroupCount < 1)
                route.GroupCount = 1;

            ImGui.AlignTextToFramePadding();
            ImGui.Text("Node groups");
            ImGui.SameLine();
            if (ImGui.Button("+Group"))
                route.GroupCount++;
            ImGui.SameLine();
            using (ImRaii.Disabled(route.GroupCount <= 1))
            {
                if (ImGui.Button("-Group"))
                {
                    // Nodes in the removed group move into the one before it
                    var last = route.GroupCount - 1;
                    foreach (var nodeId in route.NodeIds.Where(n => EffectiveGroup(route, n) == last).ToList())
                        RouteLoader.SetGroup(route, nodeId, last - 1);
                    route.GroupCount--;
                }
            }
            ImGui.SameLine();
            if (ImGui.Button("Add missing nodes"))
            {
                NodeRecorder.Scan(Player.Territory.RowId, route);
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Record positions for this leve's nodes you can see right now (skips blacklisted spots).");
            ImGui.SameLine();
            using (ImRaii.Disabled(!Player.Available || Player.Territory.RowId != route.TerritoryId))
            {
                if (ImGui.Button("Sort by distance"))
                    Route_Details.SortNodesByDistance(route, Player.Position);
            }
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip("Puts the nodes closest to you first, inside of their groups.");

            ImGui.TextDisabled("Drag nodes between groups. Arrows set the order inside a group.\nThe first node of the lowest group is where the leve gets started.");

            var groups = Math.Min(route.GroupCount, 32);

            // Columns are sized so a node row ("123456  (12)" + its buttons) always fits.
            // Up to 3 groups per row; group 4+ starts a new row below. Fewer per row if the panel is too narrow.
            var style = ImGui.GetStyle();
            const int buttons = 2;
            var buttonsWidth = buttons * (ImGui.GetFrameHeight() + style.ItemSpacing.X);
            var minColumn = ImGui.CalcTextSize("000000  (00)").X + style.FramePadding.X * 2 + buttonsWidth + style.CellPadding.X * 2 + 4;
            var perRow = Math.Clamp((int)(ImGui.GetContentRegionAvail().X / minColumn), 1, Math.Min(GroupsPerRow, groups));

            // Drops are applied after the table is drawn so a node doesn't jump columns mid-frame
            (uint node, int group) drop = (0, -1);
            void TakeDrop(int group)
            {
                var dropped = AcceptNodeDrop();
                if (dropped != 0)
                    drop = (dropped, group);
            }

            (uint a, uint b) swap = (0, 0);

            using (var table = ImRaii.Table("Node Editor: Groups", perRow, ImGuiTableFlags.Borders | ImGuiTableFlags.SizingStretchSame))
            {
                if (table.Success)
                {
                    for (var rowStart = 0; rowStart < groups; rowStart += perRow)
                    {
                        // Header row: group name (drop target)
                        ImGui.TableNextRow(ImGuiTableRowFlags.Headers);
                        for (var col = 0; col < perRow && rowStart + col < groups; col++)
                        {
                            var g = rowStart + col;
                            ImGui.TableSetColumnIndex(col);
                            var colors = C.Picto_GroupColors.TryGetValue(g, out var c) ? c : C.Picto_GroupColors[0];
                            var count = route.NodeIds.Count(n => EffectiveGroup(route, n) == g);
                            ImGui.TextColored(colors.Primary, $"Group {g}");
                            ImGui.SameLine();
                            ImGui.TextDisabled($"({count})");
                            TakeDrop(g);
                        }

                        // Node rows for these groups
                        ImGui.TableNextRow();
                        for (var col = 0; col < perRow && rowStart + col < groups; col++)
                        {
                            var g = rowStart + col;
                            ImGui.TableSetColumnIndex(col);
                            var inGroup = route.NodeIds.Where(n => EffectiveGroup(route, n) == g).ToList();

                            for (var i = 0; i < inGroup.Count; i++)
                            {
                                var nodeId = inGroup[i];
                                var node = getNode(nodeId);
                                var locations = node?.Locations.Count ?? 0;

                                using var id = ImRaii.PushId($"g{g}_{nodeId}");

                                var width = Math.Max(60f, ImGui.GetContentRegionAvail().X - buttonsWidth);
                                using (ImRaii.PushColor(ImGuiCol.Text, MissingColor, locations == 0))
                                {
                                    if (ImGui.Selectable($"{nodeId}  ({locations})", selectedNodeId == nodeId, ImGuiSelectableFlags.None, new Vector2(width, 0)))
                                        SelectNode(nodeId);
                                }
                                if (ImGui.IsItemHovered())
                                    ImGui.SetTooltip(locations == 0 ? "No positions recorded yet" : $"{locations} recorded position(s)");
                                NodeDragSource(nodeId);
                                TakeDrop(g);

                                ImGui.SameLine();
                                using (ImRaii.Disabled(i == 0))
                                {
                                    if (ImGui.ArrowButton("##up", ImGuiDir.Up))
                                        swap = (inGroup[i - 1], nodeId);
                                }
                                ImGui.SameLine();
                                using (ImRaii.Disabled(i == inGroup.Count - 1))
                                {
                                    if (ImGui.ArrowButton("##down", ImGuiDir.Down))
                                        swap = (inGroup[i + 1], nodeId);
                                }

                            }

                            // Empty space at the bottom of each group also takes drops
                            var dropHeight = _draggedNodeId != 0 ? ImGui.GetFrameHeight() * 1.5f : ImGui.GetFrameHeight() * 0.5f;
                            ImGui.Selectable(_draggedNodeId != 0 ? $"drop here##drop{g}" : $"##drop{g}", false, ImGuiSelectableFlags.None, new Vector2(0, dropHeight));
                            TakeDrop(g);
                        }
                    }
                }
            }

            // Applied after the loop so the list isn't changed mid-draw
            if (drop.node != 0)
            {
                // Leves keep the game's node list, so only nodes that are already on it
                if (route.NodeIds.Contains(drop.node))
                    RouteLoader.SetGroup(route, drop.node, drop.group);
                _draggedNodeId = 0;
            }

            if (swap.a != 0)
                Route_Details.SwapNodeOrder(route, swap.a, swap.b);
        }

        #endregion

        #region Node panel (right)

        private static void DrawSelectedNode(NodeRecorder.ZoneInfo zone, GatheringNode? node, bool inZone)
        {
            if (selectedNodeId == 0)
            {
                ImGui.TextDisabled("Select a node in a leve's groups\n(or under \"Nodes not on any leve\").");
                return;
            }

            ImGui.Text($"Node {selectedNodeId}");

            var usedBy = zone.LeveIds.Where(r => RouteNodeIds(r).Contains(selectedNodeId)).Select(RouteLabel).ToList();
            ImGui.TextDisabled(usedBy.Count == 0 ? "Used by: no leve" : "Used by:");
            foreach (var label in usedBy)
                ImGui.TextDisabled($"  {label}");

            if (node == null || (node.Locations.Count == 0 && node.BlacklistNode.Count == 0))
            {
                ImGui.TextDisabled(inZone
                    ? "No positions yet. Walk or fly near it with recording on (or press Scan Now)."
                    : "No positions yet. Go to this zone with recording on to pick them up.");
                return;
            }

            // Locations
            if (selectedLocationIndex >= node.Locations.Count)
                selectedLocationIndex = Math.Max(0, node.Locations.Count - 1);

            ImGui.TextDisabled("Positions (right-click to blacklist or delete)");
            using (var list = ImRaii.Child("Node Editor: Locations", new Vector2(0, Math.Min(160, 26 + node.Locations.Count * ImGui.GetTextLineHeightWithSpacing())), true))
            {
                if (list.Success)
                {
                    for (int i = 0; i < node.Locations.Count; i++)
                    {
                        var loc = node.Locations[i];
                        var label = $"{loc.Position.X:N2} {loc.Position.Y:N2} {loc.Position.Z:N2}";
                        if (inZone)
                            label += $"   ({Player.DistanceTo(loc.Position):N1}y)";

                        if (ImGui.Selectable($"{label}##loc{i}", selectedLocationIndex == i))
                            selectedLocationIndex = i;

                        if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
                        {
                            pendingLocation = loc;
                            ImGui.OpenPopup("Node Editor: Location Menu");
                        }
                    }

                    using (var popup = ImRaii.Popup("Node Editor: Location Menu"))
                    {
                        if (popup.Success && pendingLocation != null)
                        {
                            if (ImGui.Selectable("Blacklist (never re-add this spot)"))
                            {
                                RouteLoader.BlacklistLocation(zone.TerritoryId, node, pendingLocation);
                                pendingLocation = null;
                            }
                            if (ImGui.Selectable("Delete (can be recorded again)"))
                            {
                                RouteLoader.DeleteLocation(zone.TerritoryId, node, pendingLocation);
                                pendingLocation = null;
                            }
                        }
                    }
                }
            }

            // Blacklist
            if (node.BlacklistNode.Count > 0 && ImGui.CollapsingHeader($"Blacklisted ({node.BlacklistNode.Count})"))
            {
                NodeLocation? restore = null;
                foreach (var bl in node.BlacklistNode)
                {
                    using var blId = ImRaii.PushId($"bl{bl.Position}");
                    if (ImGui.SmallButton("Restore"))
                        restore = bl;
                    ImGui.SameLine();
                    ImGui.TextDisabled($"{bl.Position.X:N2} {bl.Position.Y:N2} {bl.Position.Z:N2}");
                }
                if (restore != null)
                    RouteLoader.RestoreLocation(zone.TerritoryId, node, restore);
            }

            if (node.Locations.Count == 0)
            {
                ImGui.TextDisabled("Every position for this node is blacklisted.");
                return;
            }

            // Fan / flying editor
            ImGui.Separator();
            var editorNode = node.Locations[selectedLocationIndex];
            Route_Details.DrawLocationEditor(editorNode);
            Fan_Compare.Draw(editorNode, zone.TerritoryId);
            TrackEdits(zone.TerritoryId, editorNode);
        }

        private static string Fingerprint(NodeLocation l)
        {
            static string F(FanInfo f) => $"{f.Fan_StartAngle},{f.Fan_EndAngle},{f.Fan_DistanceMin},{f.Fan_DistanceMax},{f.Fan_Height}";
            return $"{l.RequiresFlying}|{F(l.Gathering_FanInfo)}|{F(l.Flight_FanInfo)}|{l.UseSpecificWalkingSpots}|{l.WalkablePositions.Count}";
        }

        private static void TrackEdits(uint territoryId, NodeLocation location)
        {
            var current = Fingerprint(location);
            if (ReferenceEquals(location, fingerprintLocation) && current != fingerprint)
                RouteLoader.MarkDirty(territoryId);

            fingerprintLocation = location;
            fingerprint = current;
        }

        #endregion

        #region Pictos

        private static void DrawPictos(TerritoryNodes territory, GatheringRoute? route)
        {
            var zoneColors = C.Picto_GroupColors.TryGetValue(0, out var c) ? c : null;
            var primary = zoneColors?.Primary ?? new Vector4(1f, 0f, 0f, 1f);
            var secondary = zoneColors?.Secondary ?? new Vector4(0.8f, 0f, 0f, 1f);

            territory.Index.TryGetValue(selectedNodeId, out var selected);
            var selectedPos = selected != null && selectedLocationIndex < selected.Locations.Count
                ? selected.Locations[selectedLocationIndex].Position
                : Vector3.Zero;

            var drawn = new HashSet<GatheringNode>();

            // Route picked: its nodes in their group colours (first node of a group = primary)
            if (route != null)
            {
                var firstInGroup = new HashSet<int>();
                foreach (var nodeId in route.NodeIds)
                {
                    if (!territory.Index.TryGetValue(nodeId, out var node) || node == selected)
                        continue;

                    var g = EffectiveGroup(route, nodeId);
                    var colors = C.Picto_GroupColors.TryGetValue(g, out var gc) ? gc : C.Picto_GroupColors[0];
                    var color = firstInGroup.Add(g) ? colors.Primary : colors.Secondary;

                    foreach (var loc in node.Locations)
                        PictoManager.DrawVfxCircle($"NodeEditor {loc.Position}", loc.Position, color);
                    drawn.Add(node);
                }
            }

            if (showWholeZone)
            {
                foreach (var node in territory.Nodes)
                {
                    if (node == selected || drawn.Contains(node))
                        continue;
                    foreach (var loc in node.Locations)
                        PictoManager.DrawVfxCircle($"NodeEditor {loc.Position}", loc.Position, secondary);
                }
            }

            if (selected == null)
                return;

            foreach (var loc in selected.Locations)
            {
                PictoManager.DrawVfxCircle($"NodeEditor {loc.Position}", loc.Position, primary);
                PictoManager.DrawGatheringFan(loc, selectedPos);
                PictoManager.DrawSphere(loc, selectedPos);
            }

            foreach (var bl in selected.BlacklistNode)
                PictoManager.DrawVfxCircle($"NodeEditor BL {bl.Position}", bl.Position, BlacklistColor);
        }

        #endregion
    }
}
