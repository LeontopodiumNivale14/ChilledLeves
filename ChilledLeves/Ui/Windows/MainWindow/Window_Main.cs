using ChilledLeves.Enums;
using ChilledLeves.Ui.DebugTabs;
using ChilledLeves.Ui.MainWindow_Tabs;
using ChilledLeves.Ui.MainWindow_Tabs.Settings_Info;
using ChilledLeves.Utilities;
using ChillCore.Gui.Windows;

namespace ChilledLeves.Ui.Windows.MainWindow
{
    // The sidebar, theme, and animations all come from ChillCore. This is just the tabs + what goes on top of the sidebar
    internal class Window_Main : IceTabWindow<WindowSelection>
    {
        protected override WindowSelection SelectedTab { get => C.SelectedTab; set => C.SelectedTab = value; }

        public Window_Main() : base($"Chilled Leves [{P.GetType().Assembly.GetName().Version}] ###ChilledLeves_MainWindow")
        {
            SizeConstraints = new()
            {
                MinimumSize = new(200, 200)
            };
            P.windowSystem.AddWindow(this);
            AddTitleBarLink(FontAwesomeIcon.Heart, "♥ Ko-fi (Buy me an ice coffee)", "https://ko-fi.com/ice643269");

            Tabs[WindowSelection.LeveInfo] = new()
            {
                Icon = FontAwesomeIcon.BookBookmark,
                Label = "Leve Info",
                Draw = () => Leve_Details.Draw(),
                HoverHint = "See what all leves you have / what you need to complete",
            };
            Tabs[WindowSelection.LeveManifest] = new()
            {
                Icon = FontAwesomeIcon.PersonChalkboard,
                Label = "Leve Playlist",
                Draw = () => Leve_Playlist.Draw(),
                HoverHint = "Formally named worklist\n" +
                            "Run all the leves you have queue'd up in a row",
            };
            Tabs[WindowSelection.SavedList] = new()
            {
                Icon = FontAwesomeIcon.Save,
                Label = "Saved Playlist",
                Draw = () => Leve_List.Draw(),
                HoverHint = "View all your saved playlist, and also curated ones as well",
            };
            Tabs[WindowSelection.ARR_Grind] = new()
            {
                Icon = FontAwesomeIcon.PersonThroughWindow,
                Label = "Gathering Grind",
                Draw = () => Leve_GatherGrind.Draw(),
                HoverHint = "Also known as ARR/HW Grind\n" +
                            "Used to grind gatherer's up since you need to reroll\n" +
                            "everything from ARR->HW for BTN/MIN/FSH",
            };
            Tabs[WindowSelection.UserInfo] = new()
            {
                Icon = FontAwesomeIcon.Users,
                Label = "User Info",
                Draw = () => User_Info.Draw(),
                HoverHint = "Keep track of your characters and how many leves they have",
            };
            Tabs[WindowSelection.GatherProfiles] = new()
            {
                Icon = FontAwesomeIcon.Leaf,
                Label = "Gather Profiles",
                Draw = () => Gathering_Profiles.Draw(),
                HoverHint = "Set what gathering buffs you want to use on BTN/MIN mission kinds",
            };
            Tabs[WindowSelection.NpcInfo] = new()
            {
                Icon = FontAwesomeIcon.PersonWalkingLuggage,
                Label = "Levemetes",
                Draw = () => Levemetes_Info.Draw(),
                HoverHint = "See what levemete has what leve",
            };
            Tabs[WindowSelection.PluginInfo] = new()
            {
                Icon = FontAwesomeIcon.Wrench,
                Label = "Integrations",
                Draw = () => PluginDetails.Draw(),
                HoverHint = "What plugins are required/recommended",
            };
            Tabs[WindowSelection.Logs] = new()
            {
                Icon = FontAwesomeIcon.Clipboard,
                Label = "Logs",
                Draw = () => User_Logs.Draw(),
                HoverHint = "You know how I ask you to see logs if you have a bug report?\n" +
                            "Yeah, it's this tab",
            };
            Tabs[WindowSelection.RouteEditor] = new()
            {
                Icon = FontAwesomeIcon.Route,
                Label = "Route Editor",
                Draw = () => Route_Editor.Draw(),
            };
            Tabs[WindowSelection.Debug] = new()
            {
                Icon = FontAwesomeIcon.Qrcode,
                Label = "Debug",
                Draw = () => Ui_LeveInfo.Draw(),
            };

            SetFooterTab(WindowSelection.Settings, new()
            {
                Icon = FontAwesomeIcon.Cogs,
                Label = "Settings",
                Draw = () => SettingsUi.Draw(),
                HoverHint = "Plugin settings... nothing else here",
            });
        }

        public void Dispose()
        {
            P.windowSystem.RemoveWindow(this);
        }

        protected override void DrawSidebarHeader(bool compact)
        {
            DrawPluginIcon("ChilledLeves.images.icon.png", 0.35f, compact);

            // Compact has no room for the allowance bar, so it moves into the icon tooltip
            if (compact)
            {
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip($"Allowances: {Utils.Allowances}/100\nNext in: {Utils.NextAllowances:hh':'mm':'ss}");

                SidebarSeparator();
                return;
            }

            SidebarSeparator();

            ImGui_Ice.Draw_XPBar(Utils.Allowances, 100, $"Allowances: {Utils.Allowances}/100");
            ImGui.Text($"Next in: {Utils.NextAllowances:hh':'mm':'ss}");

            SidebarSeparator();
        }
    }
}
