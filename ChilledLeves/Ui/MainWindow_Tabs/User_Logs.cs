using ChillCore.Gui.Panels;
using Dalamud.Interface.Utility.Raii;

namespace ChilledLeves.Ui.MainWindow_Tabs
{
    internal class User_Logs
    {
        public static void Draw()
        {
            using var childColors = Theme_Colors.PushChildBg();

            using (var child = ImRaii.Child("Main Window: User Logs", new(-1, -1), true))
            {
                if (!child.Success)
                    return;

                LogPanel.Draw();
            }
        }
    }
}
