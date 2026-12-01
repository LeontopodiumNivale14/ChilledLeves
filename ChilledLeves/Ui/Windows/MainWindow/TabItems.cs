using ChilledLeves.Enums;
using ChilledLeves.Ui.DebugTabs;
using ChilledLeves.Ui.MainWindow_Tabs;
using ChilledLeves.Ui.MainWindow_Tabs.Settings_Info;
using System;
using System.Collections.Generic;
using System.Text;

namespace ChilledLeves.Ui.Windows.MainWindow
{
    internal partial class Window_Main
    {
        public class WindowInfo
        {
            public FontAwesomeIcon Icon { get; set; }
            public string Label { get; set; }
            public Action Draw { get; set; }
            public string HoverHint { get; set; } = string.Empty;
        }

        // Settings lives in the sidebar footer now, so it is not part of TabItems
        private static readonly WindowInfo SettingsTab = new()
        {
            Icon = FontAwesomeIcon.Cogs,
            Label = "Settings",
            Draw = () => SettingsUi.Draw(),
            HoverHint = "Plugin settings... nothing else here"
        };

        public Dictionary<WindowSelection, WindowInfo> TabItems = new()
        {
            [WindowSelection.LeveInfo] = new()
            {
                Icon = FontAwesomeIcon.BookBookmark,
                Label = "Leve Info",
                Draw = () => Leve_Details.Draw(),
                HoverHint = "See what all leves you have / what you need to complete"
            },
            [WindowSelection.LeveManifest] = new()
            {
                Icon = FontAwesomeIcon.PersonChalkboard,
                Label = "Leve Playlist",
                Draw = () => Leve_Playlist.Draw(),
                HoverHint = "Formally named worklist\n" +
                            "Run all the leves you have queue'd up in a row"
            },
            [WindowSelection.SavedList] = new()
            {
                Icon = FontAwesomeIcon.Save,
                Label = "Saved Playlist",
                Draw = () => Leve_List.Draw(),
                HoverHint = "View all your saved playlist, and also curated ones as well"
            },
            [WindowSelection.ARR_Grind] = new()
            {
                Icon = FontAwesomeIcon.PersonThroughWindow,
                Label = "Gathering Grind",
                Draw = () => Leve_GatherGrind.Draw(),
                HoverHint = "Also known as ARR/HW Grind\n" +
                            "Used to grind gatherer's up since you need to reroll\n" +
                            "everything from ARR->HW for BTN/MIN/FSH"
            },
            [WindowSelection.UserInfo] = new()
            {
                Icon = FontAwesomeIcon.Users,
                Label = "User Info",
                Draw = () => User_Info.Draw(),
                HoverHint = "Keep track of your characters and how many leves they have"
            },
            [WindowSelection.GatherProfiles] = new()
            {
                Icon = FontAwesomeIcon.Leaf,
                Label = "Gather Profiles",
                Draw = () => Gathering_Profiles.Draw(),
                HoverHint = "Set what gathering buffs you want to use on BTN/MIN mission kinds"
            },
            [WindowSelection.NpcInfo] = new()
            {
                Icon = FontAwesomeIcon.PersonWalkingLuggage,
                Label = "Levemetes",
                Draw = () => Levemetes_Info.Draw(),
                HoverHint = "See what levemete has what leve",
            },
            [WindowSelection.PluginInfo] = new()
            {
                Icon = FontAwesomeIcon.Wrench,
                Label = "Integrations",
                Draw = () => PluginDetails.Draw(),
                HoverHint = "What plugins are required/recommended",
            },
            [WindowSelection.Logs] = new()
            {
                Icon = FontAwesomeIcon.Clipboard,
                Label = "Logs",
                Draw = () => User_Logs.Draw(),
                HoverHint = "You know how I ask you to see logs if you have a bug report?\n" +
                            "Yeah, it's this tab"
            },
            [WindowSelection.RouteEditor] = new()
            {
                Icon = FontAwesomeIcon.Route,
                Label = "Route Editor",
                Draw = () => Route_Editor.Draw(),
            },
            [WindowSelection.Debug] = new()
            {
                Icon = FontAwesomeIcon.Qrcode,
                Label = "Debug",
                Draw = () => Ui_LeveInfo.Draw()
            },
        };
    }
}
