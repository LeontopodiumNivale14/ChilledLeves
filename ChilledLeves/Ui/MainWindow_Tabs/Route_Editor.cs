using ChilledLeves.Ui.MainWindow_Tabs.Route_Info;
using Dalamud.Interface.Utility.Raii;

namespace ChilledLeves.Ui.MainWindow_Tabs
{
    internal class Route_Editor
    {
        private static bool _editorWasOpen = false;

        public static void Draw()
        {
            using var childColors = C.UseIceTheme ? ImRaii.PushColor(ImGuiCol.ChildBg, Theme_Colors.ChildBg) : default;
            using var child = ImRaii.Child("Ui: Route Editor", default, true);
            if (!child.Success)
                return;

            using var tabBar = ImRaii.TabBar("Route Editor: Tab Bar");
            if (!tabBar.Success)
                return;

            bool editorOpen = false;
            using (var tab = ImRaii.TabItem("Editor"))
            {
                if (tab.Success)
                {
                    editorOpen = true;
                    Node_Editor.Draw();
                }
            }

            using (var tab = ImRaii.TabItem("Save Location"))
            {
                if (tab.Success)
                    Route_SaveLocation.Draw();
            }

            // Leaving the editor tab saves the open route
            if (_editorWasOpen && !editorOpen)
                Route_Details.SaveOpenRoute();
            _editorWasOpen = editorOpen;
        }
    }
}
