using ChilledLeves.Enums;
using ChilledLeves.Resources;
using ChilledLeves.Utilities.LeveSheets;
using Dalamud.Game.ClientState.Objects.Enums;
using ECommons.GameHelpers;
using ECommons.Throttlers;
using System.Collections.Generic;

namespace ChilledLeves.Utilities.GatheringHelper;

/// <summary>
/// Records leve node positions as you pass them.<br></br>
/// Runs from the framework Tick (game thread), since it reads the object table and edits the same lists the editors draw.
/// </summary>
internal static class NodeRecorder
{
    public class ZoneInfo
    {
        public uint TerritoryId;
        public string ZoneName = string.Empty;
        public ExpansionIds ExpansionId = ExpansionIds.Unk;
        /// <summary>Every node id the sheets/routes put in this zone</summary>
        public HashSet<uint> NodeIds = new();
        /// <summary>Gathering leves in this zone, for grouping in the editor</summary>
        public List<uint> LeveIds = new();
    }

    private static Dictionary<uint, ZoneInfo>? _zones;

    /// <summary>
    /// Zones that have gathering leves, keyed by territory id. Built once from the leve sheets + loaded routes.
    /// </summary>
    public static Dictionary<uint, ZoneInfo> Zones => _zones ??= BuildZones();

    public static void ResetZoneCache() => _zones = null;

    private static Dictionary<uint, ZoneInfo> BuildZones()
    {
        var zones = new Dictionary<uint, ZoneInfo>();

        void Add(uint leveId, uint territoryId, ExpansionIds expansionId, List<uint> nodeIds)
        {
            if (territoryId == 0)
                return;

            if (!zones.TryGetValue(territoryId, out var zone))
            {
                zone = new ZoneInfo { TerritoryId = territoryId, ZoneName = ExcelHelper.GetTerritoryName(territoryId), ExpansionId = expansionId };
                zones[territoryId] = zone;
            }
            zone.NodeIds.UnionWith(nodeIds);
            zone.LeveIds.Add(leveId);
        }

        // Loaded routes already have the sheet's nodes in them, plus any that were added by hand
        foreach (var route in RouteLoader.Leve_Routes.Values)
            Add(route.LeveId, route.TerritoryId, route.ExpansionId, route.NodeIds);

        foreach (var (leveId, leve) in SheetInfo.LeveInfo)
        {
            if (RouteLoader.IsGatheringLeve(leve) && !RouteLoader.Leve_Routes.ContainsKey(leveId))
                Add(leveId, leve.GatherArea.TerritoryId, leve.Expansion, leve.GatheringRequirement.NodeIds);
        }

        return zones;
    }

    /// <summary>Set by the Node Editor tab each frame it's drawn</summary>
    private static long _editorLastDrawn = 0;
    public static void MarkEditorOpen() => _editorLastDrawn = Environment.TickCount64;
    private static bool EditorOpen => Environment.TickCount64 - _editorLastDrawn < 1000;

    public static bool IsRecording => C.RecordNodesInBackground || (C.RecordNodesWhileEditorOpen && EditorOpen);

    /// <summary>Positions recorded this session, for the editor's status line</summary>
    public static int RecordedThisSession { get; private set; } = 0;
    public static string? LastRecorded { get; private set; } = null;
    public static string? LastAutoSave { get; private set; } = null;

    private static uint _lastTerritory = 0;

    public static void Tick()
    {
        var territoryId = Player.Territory.RowId;

        // Zone change: write out whatever the last zone picked up
        if (territoryId != _lastTerritory)
        {
            if (_lastTerritory != 0 && C.AutoSaveRecordedNodes && RouteLoader.IsDirty(_lastTerritory))
                SaveZone(_lastTerritory);
            _lastTerritory = territoryId;
        }

        if (IsRecording && EzThrottler.Throttle("NodeRecorder.Scan", 500))
            Scan(territoryId);

        if (C.AutoSaveRecordedNodes && RouteLoader.DirtyCount > 0 && EzThrottler.Throttle("NodeRecorder.AutoSave", 60_000))
            SaveAllDirty();
    }

    /// <summary>
    /// One scan of the object table, whatever the recording toggles say. Returns how many positions were new.<br></br>
    /// Give it a route to only look for that route's nodes.
    /// </summary>
    public static int Scan(uint territoryId, GatheringRoute? onlyRoute = null)
    {
        int added = 0;
        if (!Zones.TryGetValue(territoryId, out var zone))
            return added;

        foreach (var obj in Svc.Objects)
        {
            if (obj.ObjectKind != ObjectKind.GatheringPoint)
                continue;

            var nodeId = obj.BaseId;
            if (!zone.NodeIds.Contains(nodeId) || (onlyRoute != null && !onlyRoute.NodeIds.Contains(nodeId)))
                continue;

            if (RouteLoader.AddLocationIfMissing(territoryId, zone.ZoneName, zone.ExpansionId, nodeId, obj.Position))
            {
                added++;
                RecordedThisSession++;
                LastRecorded = $"{nodeId} @ {obj.Position.X:N1}, {obj.Position.Y:N1}, {obj.Position.Z:N1} ({DateTime.Now:HH:mm:ss})";
                IceLogging.Verbose($"Recorded node {nodeId} at {obj.Position:N2} in {zone.ZoneName}", "Node Recorder");
            }
        }
        return added;
    }

    public static bool SaveZone(uint territoryId)
    {
        if (!RouteLoader.Territories.TryGetValue(territoryId, out var territory) || !RouteLoader.SaveTerritory(territory, C.NodeSaveLocation))
            return false;

        LastAutoSave = DateTime.Now.ToString("HH:mm:ss");
        return true;
    }

    public static bool SaveAllDirty()
    {
        if (!RouteLoader.SaveDirtyTerritories(C.NodeSaveLocation))
            return false;

        LastAutoSave = DateTime.Now.ToString("HH:mm:ss");
        return true;
    }
}
