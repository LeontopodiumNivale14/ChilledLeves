using ChilledLeves.Utilities;

namespace ChilledLeves.Ui.Windows
{
    internal class Window_Alert : Window
    {
        public Window_Alert() : base("Notification Alert | Chilled Leves ###ChilledLevesNotifPopup", ImGuiWindowFlags.AlwaysAutoResize)
        {
            P.windowSystem.AddWindow(this);
        }

        public void Dispose()
        {
            P.windowSystem.RemoveWindow(this);
        }

        public override void Draw()
        {
            ImGui.Text($"HEY! You've hit the threshold for the alert on this character for leves! \n" +
                       $"This is just a nice little pop-up saying \" Hey, you should really turn these in before you cap out\"");
            ImGui.Dummy(new Vector2(0, 5));
            ImGui.Text($"Current Leve Amount: {Utils.Allowances} / 100");
            if (ImGui.Button($"Hide Popup"))
            {
                SoundAlert.refreshOverlay = false;
                P.alertUi.IsOpen = false;
            }
        }
    }
}
