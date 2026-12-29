using ChilledLeves.Enums;
using ChilledLeves.Utilities;
using ChilledLeves.Utilities.GatheringHelper;
using ChilledLeves.Utilities.LeveSheets;
using ECommons.ExcelServices;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace ChilledLeves.Resources
{
    public class RouteLoader
    {
        private const string Tag = "Route Loader";

        public static Dictionary<uint, GatheringRoute> Leve_Routes { get; set; } = new();
        public static Dictionary<uint, TerritoryNodes> Territories { get; private set; } = new();

        // Territories modified at runtime (recorder adding locations, fan edits) that still need saving
        private static readonly HashSet<uint> _dirtyTerritories = new();

        // Routes that came from an old file with the nodes still inside of it. Saving one of those drops the nodes from the file,
        // so the territory has to be saved first.
        private static readonly HashSet<uint> _legacyRoutes = new();

        private const float SamePositionTolerance = 0.1f;

        private static readonly JsonSerializerOptions _readOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new Vector3Converter() }
        };

        private static readonly JsonSerializerOptions _writeOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new Vector3Converter() }
        };

        private static readonly Dictionary<ExpansionIds, string> ExpansionNames = new()
        {
            { ExpansionIds.ARR, "2.x - A Realm Reborn" },
            { ExpansionIds.HW, "3.x - Heavensward" },
            { ExpansionIds.StB, "4.x - Stormblood" },
            { ExpansionIds.ShB, "5.x - Shadowbringers" },
            { ExpansionIds.EW, "6.x - Endwalker" },
            { ExpansionIds.DT, "7.x - Dawntrail" }
        };

        #region Loading

        /// <summary>
        /// Built in routes + nodes, then whatever the user has saved over them.<br></br>
        /// Takes the folders as parameters so startup can call this off the game thread without reading the config there.
        /// Needs the leve sheets to be loaded already.
        /// </summary>
        public static void LoadEverything(string routeSaveLocation, string nodeSaveLocation, bool loadSavedNodes)
        {
            LoadAllRoutes();
            LoadAllNodes();
            LoadExternalRoutes(routeSaveLocation);
            // After the routes: an old route file carries a copy of its nodes, and anything saved from the editor is newer than that
            if (loadSavedNodes)
                LoadSavedNodes(nodeSaveLocation);
        }

        /// <summary>
        /// Reads the saved routes/nodes again while the plugin is running. Game thread only.
        /// </summary>
        public static void ReloadExternal()
        {
            // Otherwise anything not saved yet gets replaced by what's in the files
            SaveDirtyTerritories(C.NodeSaveLocation);
            LoadExternalRoutes(C.RouteSaveLocation);
            LoadSavedNodes(C.NodeSaveLocation);
            NodeRecorder.ResetZoneCache();
        }

        private static IEnumerable<(string Name, string Json)> ReadEmbedded(string folder)
        {
            var assembly = Assembly.GetExecutingAssembly();
            foreach (var resourceName in assembly.GetManifestResourceNames().Where(n => n.Contains(folder) && n.EndsWith(".json")))
            {
                using var stream = assembly.GetManifestResourceStream(resourceName);
                if (stream == null) continue;

                using var reader = new StreamReader(stream);
                yield return (resourceName, reader.ReadToEnd());
            }
        }

        private static void LoadAllRoutes()
        {
            Leve_Routes.Clear();
            _legacyRoutes.Clear();

            foreach (var (resourceName, json) in ReadEmbedded("Gather_Routes"))
            {
                try
                {
                    var route = JsonSerializer.Deserialize<GatheringRoute>(json, _readOptions);
                    if (route == null || !ValidateRoute(route, resourceName)) continue;

                    if (Leve_Routes.ContainsKey(route.LeveId))
                    {
                        IceLogging.Warning($"Duplicate LeveId {route.LeveId} in {resourceName}, skipping", Tag);
                        continue;
                    }

                    AddSheetNodes(route);
                    Leve_Routes[route.LeveId] = route;
                }
                catch (Exception ex)
                {
                    IceLogging.Error($"Failed to load {resourceName}: {ex.Message}", Tag);
                }
            }

            IceLogging.Info($"Loaded {Leve_Routes.Count} leve gathering routes", Tag);
        }

        private static void LoadAllNodes()
        {
            Territories.Clear();
            _dirtyTerritories.Clear();

            foreach (var (resourceName, json) in ReadEmbedded("Gather_Nodes"))
            {
                try
                {
                    var territory = JsonSerializer.Deserialize<TerritoryNodes>(json, _readOptions);
                    if (territory == null || !ValidateTerritory(territory, resourceName)) continue;

                    if (!Territories.TryAdd(territory.TerritoryId, territory))
                        IceLogging.Warning($"Duplicate territory {territory.TerritoryId} in {resourceName}, skipping", Tag);
                }
                catch (Exception ex)
                {
                    IceLogging.Error($"Failed to load {resourceName}: {ex.Message}", Tag);
                }
            }

            IceLogging.Info($"Loaded node data for {Territories.Count} territories", Tag);
        }

        private static void LoadExternalRoutes(string routeSaveLocation)
        {
            if (string.IsNullOrEmpty(routeSaveLocation) || !Directory.Exists(routeSaveLocation))
                return;

            int overwritten = 0, added = 0;
            var legacy = new List<GatheringRoute>();

            foreach (var path in Directory.EnumerateFiles(routeSaveLocation, "*.json", SearchOption.AllDirectories))
            {
                try
                {
                    var route = JsonSerializer.Deserialize<GatheringRoute>(File.ReadAllText(path), _readOptions);

                    // Node files and the plugin's own config can be in the same folder, neither has a leve
                    if (route == null || route.LeveId == 0 || !ValidateRoute(route, path)) continue;

                    if (route.NodeInfo != null)
                    {
                        route.NodeIds = route.NodeInfo.Select(x => x.BaseId).Distinct().ToList();
                        legacy.Add(route);
                        _legacyRoutes.Add(route.LeveId);
                    }
                    else
                    {
                        _legacyRoutes.Remove(route.LeveId);
                    }

                    if (Leve_Routes.ContainsKey(route.LeveId))
                        overwritten++;
                    else
                        added++;

                    AddSheetNodes(route);
                    Leve_Routes[route.LeveId] = route;
                }
                catch (Exception ex)
                {
                    IceLogging.Error($"Failed to load external route {path}: {ex.Message}", Tag);
                }
            }

            MoveLegacyNodes(legacy);

            if (overwritten > 0 || added > 0)
                IceLogging.Verbose($"External routes: {overwritten} overwritten, {added} added from {routeSaveLocation}", Tag);
        }

        /// <summary>
        /// Moves the nodes out of old route files and into their territory, over the built in ones (same as those files always did).<br></br>
        /// If several leves have the same node, the lowest leve id is used.
        /// </summary>
        private static void MoveLegacyNodes(List<GatheringRoute> routes)
        {
            var moved = new HashSet<(uint Territory, uint Node)>();

            foreach (var route in routes.OrderBy(x => x.LeveId))
            {
                foreach (var old in route.NodeInfo!)
                {
                    if (!moved.Add((route.TerritoryId, old.BaseId)))
                        continue;

                    var node = GetOrCreateTerritory(route.TerritoryId, ExcelHelper.GetTerritoryName(route.TerritoryId), route.ExpansionId).GetOrAdd(old.BaseId);
                    node.Locations.Clear();
                    node.Locations.Add(new()
                    {
                        Position = old.Position,
                        RequiresFlying = old.RequiresFlying,
                        Flight_FanInfo = old.Flight_FanInfo ?? new(),
                        Gathering_FanInfo = old.Gathering_FanInfo ?? new(),
                    });
                }

                route.NodeInfo = null;
            }

            if (routes.Count > 0)
                IceLogging.Info($"{routes.Count} saved route(s) are in the old format, using {moved.Count} nodes from them", Tag);
        }

        /// <summary>
        /// Loads node files saved from the editor (Expansion/{TerritoryId} - {Zone}.json) back over the built in ones.<br></br>
        /// Only looks directly inside the expansion folders, so route files (saved one level deeper) are never read as node files,
        /// and a file with no nodes never replaces the built in data.
        /// </summary>
        private static void LoadSavedNodes(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return;

            int loaded = 0;

            foreach (var expansionFolder in ExpansionNames.Values)
            {
                var dir = Path.Combine(directory, expansionFolder);
                if (!Directory.Exists(dir))
                    continue;

                foreach (var filePath in Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        var territory = JsonSerializer.Deserialize<TerritoryNodes>(File.ReadAllText(filePath), _readOptions);
                        if (territory == null || !ValidateTerritory(territory, filePath) || territory.Nodes.Count == 0)
                            continue;

                        Territories[territory.TerritoryId] = territory;
                        loaded++;
                    }
                    catch (Exception ex)
                    {
                        IceLogging.Error($"Failed to load saved node file {filePath}: {ex.Message}", Tag);
                    }
                }
            }

            IceLogging.Info($"Loaded {loaded} saved territories from {directory}", Tag);
        }

        /// <summary>
        /// Adds the node ids the game has for this leve that the route is missing, at the end so the order doesn't change.<br></br>
        /// Ones with no recorded position show up as empty in the editor, and get skipped everywhere else.
        /// </summary>
        private static void AddSheetNodes(GatheringRoute route)
        {
            if (!SheetInfo.LeveInfo.TryGetValue(route.LeveId, out var leve))
                return;

            foreach (var nodeId in leve.GatheringRequirement.NodeIds)
            {
                if (!route.NodeIds.Contains(nodeId))
                    route.NodeIds.Add(nodeId);
            }
        }

        private static bool ValidateRoute(GatheringRoute route, string source)
        {
            route.NodeIds ??= new();

            if (route.NodeIds.Contains(0) || route.NodeInfo?.Any(x => x.BaseId == 0) == true)
            {
                IceLogging.Warning($"{source}: has a node with id 0, skipping route", Tag);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Bad nodes get dropped (with a warning) instead of rejecting the whole territory
        /// </summary>
        private static bool ValidateTerritory(TerritoryNodes territory, string source)
        {
            if (territory.TerritoryId == 0)
            {
                IceLogging.Warning($"{source}: no territoryId", Tag);
                return false;
            }

            territory.Nodes ??= new();
            foreach (var node in territory.Nodes)
            {
                node.Locations ??= new();
                node.BlacklistNode ??= new();
            }

            // A node with everything blacklisted has to stay, or those spots would get recorded again
            var removed = territory.Nodes.RemoveAll(n => n.NodeId == 0 || (n.Locations.Count == 0 && n.BlacklistNode.Count == 0));
            if (removed > 0)
                IceLogging.Warning($"{source}: dropped {removed} node(s) with no locations", Tag);

            var duplicates = territory.Nodes.GroupBy(n => n.NodeId).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (duplicates.Count > 0)
                IceLogging.Warning($"{source}: duplicate nodeIds {string.Join(", ", duplicates)}, first entry wins", Tag);

            return true;
        }

        #endregion

        #region Saving

        /// <summary>
        /// Expansion/Zone/{LeveId}.json. Returns true if the file was written.
        /// </summary>
        public static bool SaveRoute(GatheringRoute route, string outputDirectory)
        {
            if (!ExpansionNames.TryGetValue(route.ExpansionId, out var expansionFolder))
            {
                IceLogging.Error($"Route {route.LeveId} has unknown ExpansionId {route.ExpansionId}, NOT saved", Tag);
                return false;
            }

            // The file we're about to replace is the only place these nodes are saved
            if (_legacyRoutes.Contains(route.LeveId) && Territories.TryGetValue(route.TerritoryId, out var territory)
                && !SaveTerritory(territory, C.NodeSaveLocation))
            {
                IceLogging.Error($"Route {route.LeveId} NOT saved, its nodes couldn't be saved first", Tag);
                return false;
            }

            try
            {
                SnapshotGroups(route);

                var dir = Path.Combine(outputDirectory, expansionFolder, SanitizeName(route.ZoneName ?? "Unknown"));
                Directory.CreateDirectory(dir);

                var filePath = Path.Combine(dir, $"{route.LeveId}.json");
                File.WriteAllText(filePath, JsonSerializer.Serialize(route, _writeOptions));

                Leve_Routes[route.LeveId] = route;
                _legacyRoutes.Remove(route.LeveId);
                IceLogging.Verbose($"Saved leve route {route.LeveId} -> {Path.GetRelativePath(outputDirectory, filePath)}", Tag);
                return true;
            }
            catch (Exception ex)
            {
                IceLogging.Error($"Failed to save route {route.LeveId}: {ex.Message}", Tag);
                return false;
            }
        }

        /// <summary>
        /// The route the way it would be written to file, for checking if anything on it changed.
        /// </summary>
        public static string Snapshot(GatheringRoute route)
        {
            SnapshotGroups(route);
            return JsonSerializer.Serialize(route, _writeOptions);
        }

        /// <summary>
        /// Expansion/{TerritoryId} - {Zone}.json. Returns true if the file was written.
        /// </summary>
        public static bool SaveTerritory(TerritoryNodes territory, string outputDirectory)
        {
            if (!ExpansionNames.TryGetValue(territory.ExpansionId, out var expansionFolder))
            {
                IceLogging.Error($"Territory {territory.TerritoryId} has unknown expansionId {territory.ExpansionId}, NOT saved", Tag);
                return false;
            }

            try
            {
                var dir = Path.Combine(outputDirectory, expansionFolder);
                Directory.CreateDirectory(dir);

                var filePath = Path.Combine(dir, $"{territory.TerritoryId} - {SanitizeName(territory.ZoneName ?? "Unknown")}.json");
                File.WriteAllText(filePath, JsonSerializer.Serialize(territory, _writeOptions));

                _dirtyTerritories.Remove(territory.TerritoryId);
                IceLogging.Info($"Saved territory {territory.TerritoryId} ({territory.Nodes.Count} nodes) -> {filePath}", Tag);
                return true;
            }
            catch (Exception ex)
            {
                IceLogging.Error($"Failed to save territory {territory.TerritoryId}: {ex.Message}", Tag);
                return false;
            }
        }

        /// <summary>
        /// Saves only territories that changed at runtime. Returns false if any of them couldn't be written.
        /// </summary>
        public static bool SaveDirtyTerritories(string outputDirectory)
        {
            bool allSaved = true;
            foreach (var id in _dirtyTerritories.ToList())
            {
                if (Territories.TryGetValue(id, out var territory))
                    allSaved &= SaveTerritory(territory, outputDirectory);
            }
            return allSaved;
        }

        /// <summary>
        /// Makes a route file for every gathering leve that doesn't have a route yet
        /// </summary>
        public static int CreateMissingRoutes(string outputDirectory, bool dryRun)
        {
            var missing = SheetInfo.LeveInfo.Where(x => IsGatheringLeve(x.Value) && !Leve_Routes.ContainsKey(x.Key)).Select(x => x.Key).ToList();
            IceLogging.Info($"Found {missing.Count} missing route(s){(dryRun ? " (test export, nothing written)" : "")}: {string.Join(", ", missing)}", Tag);

            if (!dryRun)
            {
                foreach (var leveId in missing)
                    SaveRoute(CreateRoute(leveId)!, outputDirectory);

                NodeRecorder.ResetZoneCache();
            }

            return missing.Count;
        }

        private static string SanitizeName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            return string.Join("_", name.Split(invalid, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.');
        }

        #endregion

        #region Routes

        public static bool IsGatheringLeve(SheetInfo.LeveEntry leve) => leve.Job is Job.MIN or Job.BTN && leve.GatherArea.TerritoryId != 0;

        public static GatheringRoute GetRoute(uint leveId)
            => Leve_Routes.TryGetValue(leveId, out var route) ? route : new();

        /// <summary>
        /// Starts a route from what the game has on the leve. In memory only until it's saved.
        /// </summary>
        public static GatheringRoute? CreateRoute(uint leveId)
        {
            if (Leve_Routes.TryGetValue(leveId, out var existing))
                return existing;

            if (!SheetInfo.LeveInfo.TryGetValue(leveId, out var leve) || !IsGatheringLeve(leve))
                return null;

            var territoryId = leve.GatherArea.TerritoryId;
            var route = new GatheringRoute
            {
                LeveId = leveId,
                TerritoryId = territoryId,
                ZoneName = ExcelHelper.Sheet_TerritoryType.GetRow(territoryId).PlaceNameZone.Value.Name.ToString(),
                GatheringJob = leve.Job,
                ExpansionId = leve.Expansion,
                NodeIds = leve.GatheringRequirement.NodeIds.Distinct().ToList(),
            };

            Leve_Routes[leveId] = route;
            return route;
        }

        #endregion

        #region Nodes

        public static GatheringNode? GetNode(uint territoryId, uint nodeId)
            => Territories.TryGetValue(territoryId, out var territory) && territory.Index.TryGetValue(nodeId, out var node) ? node : null;

        /// <summary>
        /// Everywhere this route can gather, in the order it visits them (by group, then by the order in the route).<br></br>
        /// Ids with no recorded position are skipped.
        /// </summary>
        public static List<RouteNode> GetNodes(GatheringRoute route)
        {
            var result = new List<RouteNode>(route.NodeIds.Count);

            foreach (var id in route.NodeIds.OrderBy(x => GetGroup(route, x)))
            {
                if (GetNode(route.TerritoryId, id) is { } node)
                    result.AddRange(node.Locations.Select(x => new RouteNode(id, x)));
            }

            return result;
        }

        /// <summary>True if we know where at least one of the route's nodes is</summary>
        public static bool HasNodes(GatheringRoute route)
        {
            foreach (var id in route.NodeIds)
            {
                if (GetNode(route.TerritoryId, id)?.Locations.Count > 0)
                    return true;
            }
            return false;
        }

        // Node groups (per route)

        public static int GetGroup(GatheringRoute route, uint nodeId)
            => route.NodeGroups != null && route.NodeGroups.TryGetValue(nodeId, out var group) ? group : 0;

        public static void SetGroup(GatheringRoute route, uint nodeId, int group)
        {
            route.NodeGroups ??= new();
            route.NodeGroups[nodeId] = group;
        }

        // Every node gets its group written down, and nodes that aren't in the route anymore get dropped
        private static void SnapshotGroups(GatheringRoute route)
            => route.NodeGroups = route.NodeIds.Distinct().ToDictionary(x => x, x => GetGroup(route, x));

        // Zone level node editing (Node Editor / background recorder)

        public static bool IsDirty(uint territoryId) => _dirtyTerritories.Contains(territoryId);

        public static int DirtyCount => _dirtyTerritories.Count;

        public static void MarkDirty(uint territoryId) => _dirtyTerritories.Add(territoryId);

        public static bool SamePosition(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= SamePositionTolerance;

        private static bool IsBlacklisted(GatheringNode node, Vector3 position) => node.BlacklistNode.Any(l => SamePosition(l.Position, position));

        private static bool HasLocation(GatheringNode node, Vector3 position) => node.Locations.Any(l => SamePosition(l.Position, position));

        private static TerritoryNodes GetOrCreateTerritory(uint territoryId, string zoneName, ExpansionIds expansionId)
        {
            if (!Territories.TryGetValue(territoryId, out var territory))
            {
                territory = new TerritoryNodes
                {
                    TerritoryId = territoryId,
                    ZoneName = zoneName,
                    ExpansionId = expansionId
                };
                Territories[territoryId] = territory;
            }
            return territory;
        }

        /// <summary>
        /// Returns true if a new location was recorded.<br></br>
        /// Game thread only (the editor draws from the same lists).
        /// </summary>
        public static bool AddLocationIfMissing(uint territoryId, string zoneName, ExpansionIds expansionId, uint nodeId, Vector3 position)
        {
            if (GetNode(territoryId, nodeId) is { } existing && (HasLocation(existing, position) || IsBlacklisted(existing, position)))
                return false;

            GetOrCreateTerritory(territoryId, zoneName, expansionId).GetOrAdd(nodeId).Locations.Add(new NodeLocation { Position = position });
            MarkDirty(territoryId);
            return true;
        }

        public static void BlacklistLocation(uint territoryId, GatheringNode node, NodeLocation location)
        {
            node.Locations.Remove(location);
            if (!IsBlacklisted(node, location.Position))
                node.BlacklistNode.Add(location);
            MarkDirty(territoryId);
        }

        public static void RestoreLocation(uint territoryId, GatheringNode node, NodeLocation location)
        {
            node.BlacklistNode.Remove(location);
            if (!HasLocation(node, location.Position))
                node.Locations.Add(location);
            MarkDirty(territoryId);
        }

        public static void DeleteLocation(uint territoryId, GatheringNode node, NodeLocation location)
        {
            node.Locations.Remove(location);
            MarkDirty(territoryId);
        }

        #endregion
    }
}
