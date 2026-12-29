using ChilledLeves.Utilities.LeveSheets;
using System.IO;

namespace ChilledLeves.Config_Files
{
    internal class Config_Migrate
    {
        /// <summary>
        /// Routes being saved straight into the repo (Resources/Gather_Routes) means the nodes belong in the folder next to it.
        /// </summary>
        public static void FindNodeFolder()
        {
            if (C.NodeSaveLocation != Svc.PluginInterface.GetPluginConfigDirectory() || string.IsNullOrWhiteSpace(C.RouteSaveLocation))
                return;

            var routes = Path.TrimEndingDirectorySeparator(C.RouteSaveLocation);
            if (Path.GetFileName(routes) != "Gather_Routes")
                return;

            var nodes = Path.Combine(Path.GetDirectoryName(routes)!, "Gather_Nodes");
            if (!Directory.Exists(nodes))
                return;

            C.NodeSaveLocation = nodes;
            C.SaveDebounced();
        }

        public static void UpdateConfig()
        {
            if (C.ConfigVersion == 1)
            {
                foreach (var leve in C.workList)
                {
                    C.LeveList[leve.LeveID] = leve.InputValue;
                }

                C.ConfigVersion = 2;
                C.SaveDebounced();
            }
        }
    }
}
