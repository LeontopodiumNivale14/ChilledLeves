using ChilledLeves.Enums;
using ChilledLeves.Utilities.LogInfo;
using ECommons.ExcelServices;
using ECommons.Logging;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace ChilledLeves.Resources
{
    public class RouteLoader
    {
        public static Dictionary<uint, GatheringRoute> Leve_Routes { get; set; } = new();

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

        public static void LoadAllRoutes()
        {
            Leve_Routes.Clear();

            var assembly = Assembly.GetExecutingAssembly();
            var resources = assembly.GetManifestResourceNames()
                .Where(n => n.Contains("Gather_Routes") && n.EndsWith(".json"));

            foreach (var resourceName in resources)
            {
                try
                {
                    using var stream = assembly.GetManifestResourceStream(resourceName);
                    if (stream == null) continue;

                    using var reader = new StreamReader(stream);
                    var route = JsonSerializer.Deserialize<GatheringRoute>(reader.ReadToEnd(), _readOptions);

                    if (route == null || !ValidateRoute(route, resourceName)) continue;

                    if (Leve_Routes.ContainsKey(route.LeveId))
                    {
                        PluginLog.Warning($"Duplicate LeveId {route.LeveId} in {resourceName}, skipping");
                        continue;
                    }

                    Leve_Routes[route.LeveId] = route;
                }
                catch (Exception ex)
                {
                    PluginLog.Error($"Failed to load {resourceName}: {ex.Message}");
                }
            }

            PluginLog.Information($"Loaded {Leve_Routes.Count} leve gathering routes");
        }

        public static void LoadExternalRoutes() => LoadExternalRoutes(C.RouteSaveLocation);

        /// <summary>
        /// Takes the folder as a parameter so startup can call this off the game thread without reading the config there.
        /// </summary>
        public static void LoadExternalRoutes(string routeSaveLocation)
        {
            string tag = "Route Loader: Loading External";

            if (string.IsNullOrEmpty(routeSaveLocation) || !Directory.Exists(routeSaveLocation))
                return;

            var files = Directory.EnumerateFiles(routeSaveLocation, "*.json", SearchOption.AllDirectories);

            int overwritten = 0, added = 0;

            foreach (var path in files)
            {
                try
                {
                    var route = JsonSerializer.Deserialize<GatheringRoute>(File.ReadAllText(path), _readOptions);

                    if (route == null || !ValidateRoute(route, path)) continue;

                    if (Leve_Routes.ContainsKey(route.LeveId))
                        overwritten++;
                    else
                        added++;

                    Leve_Routes[route.LeveId] = route;
                }
                catch (Exception ex)
                {
                    IceLogging.Error($"Failed to load external route {path}: {ex.Message}", tag);
                }
            }

            if (overwritten > 0 || added > 0)
                IceLogging.Verbose($"External routes: {overwritten} overwritten, {added} added from {routeSaveLocation}", tag);
        }

        public static void SaveRoute(GatheringRoute route, string outputDirectory)
        {
            if (!ExpansionNames.TryGetValue(route.ExpansionId, out var expansionFolder))
            {
                PluginLog.Error($"Route {route.LeveId} has unknown ExpansionId {route.ExpansionId}");
                return;
            }

            var dir = Path.Combine(outputDirectory, expansionFolder, SanitizeName(route.ZoneName));
            Directory.CreateDirectory(dir);

            var filePath = Path.Combine(dir, $"{route.LeveId}.json");
            File.WriteAllText(filePath, JsonSerializer.Serialize(route, _writeOptions));

            Leve_Routes[route.LeveId] = route;
            PluginLog.Verbose($"Saved leve route {route.LeveId} -> {Path.GetRelativePath(outputDirectory, filePath)}");
        }

        private static string SanitizeName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            return string.Join("_", name.Split(invalid, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.');
        }

        public static void SaveAllRoutes(string outputDirectory)
        {
            foreach (var route in Leve_Routes.Values)
                SaveRoute(route, outputDirectory);
        }

        public static GatheringRoute GetRoute(uint leveId)
            => Leve_Routes.TryGetValue(leveId, out var route) ? route : new();

        public static List<GatheringRoute> GetRoutesForTerritory(uint territoryId)
            => Leve_Routes.Values.Where(r => r.TerritoryId == territoryId).ToList();

        public static List<GatheringRoute> GetRoutesForJob(Job jobId)
            => Leve_Routes.Values.Where(r => r.GatheringJob == jobId).ToList();

        public static List<GatheringRoute> GetRoutesForExpansion(ExpansionIds expansion)
            => Leve_Routes.Values.Where(r => r.ExpansionId == expansion).ToList();

        public static string GetExpansionDisplayName(ExpansionIds expansionId)
            => ExpansionNames.TryGetValue(expansionId, out var name) ? name : $"Unknown ({expansionId})";

        private static bool ValidateRoute(GatheringRoute route, string source)
        {
            if (route.NodeInfo is null or { Count: 0 })
            {
                PluginLog.Warning($"{source}: no nodes");
            }

            foreach (var node in route.NodeInfo)
            {
                if (node.BaseId == 0)
                {
                    PluginLog.Warning($"{source}: node has BaseId 0, skipping route");
                    return false;
                }
            }

            return true;
        }
    }
}