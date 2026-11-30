using ChilledLeves.Utilities;
using ChilledLeves.Utilities.Integrations;
using Dalamud.Interface.Utility.Raii;
using System;
using System.Collections.Generic;
using System.Text;

namespace ChilledLeves.Ui.MainWindow_Tabs
{
    internal class PluginDetails
    {
        public static void Draw()
        {
            using var childColors = C.UseIceTheme ? ImRaii.PushColor(ImGuiCol.ChildBg, Theme_Colors.ChildBg) : default;
            using (var child = ImRaii.Child("Plugin Info Dependency", default, true))
            {
                if (!child.Success)
                    return;

                IntegrationsPanel.Draw(PluginRequirements.All);
            }
        }
    }
}
