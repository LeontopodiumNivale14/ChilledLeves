using ChilledLeves.Utilities.Integrations;
using ChillCore.Gui.Panels;
using Dalamud.Interface.Utility.Raii;

namespace ChilledLeves.Ui.MainWindow_Tabs
{
    internal class PluginDetails
    {
        public static void Draw()
        {
            using var childColors = Theme_Colors.PushChildBg();
            using (var child = ImRaii.Child("Plugin Info Dependency", default, true))
            {
                if (!child.Success)
                    return;

                IntegrationsPanel.Draw(PluginRequirements.All);
            }
        }
    }
}
