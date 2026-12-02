using ChilledLeves.Utilities;
using System;
using System.Collections.Generic;
using System.Text;
using static ECommons.UIHelpers.AddonMasterImplementations.AddonMaster;

namespace ChilledLeves.Ui.DebugTabs
{
    internal class Game_JournalDetail
    {
        public static void Draw()
        {
            if (GenericHelpers.TryGetAddonMaster<JournalDetail>(out var journalDetail) && journalDetail.IsAddonReady)
            {
                ImGui.Text("Journal Addon is ready!");

                if (Utils.TryGetSelectedLeveId(out var leveId))
                {
                    ImGui.Text($"LeveID is currently: {leveId}");
                }
                else
                {
                    ImGui.Text($"No leveId is visible");
                }
            }
            else
            {
                ImGui.Text($"Journal Addon isn't ready, so we ignoring it rn");
            }
        }
    }
}
