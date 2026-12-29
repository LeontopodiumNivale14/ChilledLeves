using ChillCore.Gui.Settings;
using ChilledLeves.Ui.MainWindow_Tabs.Route_Info;

namespace ChilledLeves.Ui.MainWindow_Tabs.Settings_Info;

public static partial class SettingsUi
{
    private static readonly string RouteOptions = "Route Editor Options";

    private static SettingEntry Route_SaveLoc = new()
    {
        Label = "Route Save Location",
        Category = RouteOptions,
        Keywords = new[] { "Route Editor", "Route", "Editor", "Save Location", "Save", "Location" },
        Draw = () => Route_SaveLocation.DrawRouteFolder()
    };

    private static SettingEntry Node_SaveLoc = new()
    {
        Label = "Node Save Location",
        Category = RouteOptions,
        Keywords = new[] { "Node", "Nodes", "Editor", "Save Location", "Save", "Location", "Load" },
        Draw = () => Route_SaveLocation.DrawNodeFolder()
    };

    private static SettingEntry Node_Recording = new()
    {
        Label = "Node Recording",
        Category = RouteOptions,
        Keywords = new[] { "Node", "Nodes", "Record", "Recording", "Background", "Passive", "Auto" },
        Draw = () =>
        {
            var background = C.RecordNodesInBackground;
            if (ImGui.Checkbox("Record leve nodes in the background", ref background))
            {
                C.RecordNodesInBackground = background;
                C.SaveDebounced();
            }

            var autoSave = C.AutoSaveRecordedNodes;
            if (ImGui.Checkbox("Auto-save recorded nodes", ref autoSave))
            {
                C.AutoSaveRecordedNodes = autoSave;
                C.SaveDebounced();
            }

            var saveOnChange = C.SaveOnRouteChange;
            if (ImGui.Checkbox("Save a changed route when switching to another one", ref saveOnChange))
            {
                C.SaveOnRouteChange = saveOnChange;
                C.SaveDebounced();
            }
        }
    };

    private static SettingEntry Route_LoadExport = new()
    {
        Label = "Load External Routes",
        Category = RouteOptions,
        Keywords = new[] { "Load", "Export", "External", "Missing", "Routes" },
        Draw = () => Route_SaveLocation.DrawLoadExport()
    };

    private static SettingEntry Route_PictoColors = new()
    {
        Label = "Route Editor: Picto Colors",
        Category = RouteOptions,
        Keywords = new[] { "Picto", "Color", "Colour", "Group", "Fan", "Sphere", "Route Editor", "Node Editor" },
        Draw = () => Route_Details.DrawPictoColorEditors()
    };
}
