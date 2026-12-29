using ChilledLeves.Resources;
using ChilledLeves.Utilities.GatheringHelper;
using Dalamud.Interface.ImGuiFileDialog;

namespace ChilledLeves.Ui.MainWindow_Tabs.Route_Info
{
    /// <summary>
    /// Where routes and nodes get saved, and loading them back in. Used by the Route Editor tab and the settings.
    /// </summary>
    internal static class Route_SaveLocation
    {
        // One each, since the settings can show both folders at the same time
        private static readonly FileDialogManager routeFolderDialog = new();
        private static readonly FileDialogManager nodeFolderDialog = new();
        private static bool _testExport = false;
        private static string _status = string.Empty;

        public static void Draw()
        {
            DrawRouteFolder();
            DrawNodeFolder();
            ImGui.Separator();
            DrawLoadExport();
        }

        public static void DrawRouteFolder()
        {
            ImGui.Text($"Current Route: {C.RouteSaveLocation}");
            if (ImGui.Button("Browse for Export Folder"))
            {
                routeFolderDialog.OpenFolderDialog("Select Export Folder", (success, path) =>
                {
                    if (success && !string.IsNullOrEmpty(path))
                    {
                        C.RouteSaveLocation = path;
                        C.SaveDebounced();
                        IceLogging.Info($"Export path set to: {path}");
                    }
                });
            }
            routeFolderDialog.Draw();
        }

        public static void DrawNodeFolder()
        {
            ImGui.Text($"Current Nodes: {C.NodeSaveLocation}");
            if (ImGui.Button("Browse for Node Folder"))
            {
                nodeFolderDialog.OpenFolderDialog("Select Node Folder", (success, path) =>
                {
                    if (success && !string.IsNullOrEmpty(path))
                    {
                        C.NodeSaveLocation = path;
                        C.SaveDebounced();
                        IceLogging.Info($"Node path set to: {path}");
                    }
                });
            }
            nodeFolderDialog.Draw();

            var loadSaved = C.LoadSavedNodes;
            if (ImGui.Checkbox("Load saved node files on startup", ref loadSaved))
            {
                C.LoadSavedNodes = loadSaved;
                C.SaveDebounced();
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Node files in this folder (Expansion/{TerritoryId} - Zone.json) replace the built-in ones for that zone.");
        }

        public static void DrawLoadExport()
        {
            if (ImGui.Button("Load External Routes"))
            {
                RouteLoader.ReloadExternal();
                _status = $"Loaded at {DateTime.Now:HH:mm:ss}";
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Reads the route and node files from the folders above again.");

            ImGui.Checkbox("Test Export", ref _testExport);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Only counts the missing routes (and lists them in the log), without writing any files.");
            if (ImGui.Button("Export Missing Routes"))
            {
                var missing = RouteLoader.CreateMissingRoutes(C.RouteSaveLocation, _testExport);
                _status = _testExport ? $"{missing} missing route(s)" : $"Exported {missing} missing route(s)";
            }

            if (_status.Length > 0)
                ImGui.TextDisabled(_status);
        }
    }
}
