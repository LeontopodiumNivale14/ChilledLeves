using ChilledLeves.Utilities;
using ChilledLeves.Utilities.LogInfo;
using ECommons.EzIpcManager;
using ECommons.Reflection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

#nullable disable
namespace ChilledLeves.IPC
{
    public class ArtisanIPC
    {
        public const string Name = "Artisan";
        public ArtisanIPC() => EzIPC.Init(this, Name, SafeWrapper.AnyException);
        public bool Installed => Utils.HasPlugin(Name);

        [EzIPC] public Func<bool> IsBusy;
        [EzIPC] public Func<bool> GetEnduranceStatus;
        [EzIPC] public Action<bool> SetEnduranceStatus;
        [EzIPC] public Func<bool> IsListRunning;
        [EzIPC] public Func<bool> IsListPaused;
        [EzIPC] public Action<bool> SetListPause;
        [EzIPC] public Func<bool> GetStopRequest;
        [EzIPC] public Action<bool> SetStopRequest;
        [EzIPC] public Action<ushort, int> CraftItem;
        [EzIPC] public Action<ushort, uint, uint, uint, uint> AssignRecipie;

        [EzIPC] public Action<uint, string, bool> ChangeSolver;
        [EzIPC] public Action<uint> SetTempSolverBackToNormal;

        [EzIPC] public Action<uint, uint, bool, bool> ChangeFood;
        [EzIPC] public Action<uint> SetTempFoodBackToNormal;

        [EzIPC] public Action<uint, uint, bool, bool> ChangePotion;
        [EzIPC] public Action<uint> SetTempPotionBackToNormal;

        [EzIPC] public Action<uint, uint, bool> ChangeManual;
        [EzIPC] public Action<uint> SetTempManualBackToNormal;

        [EzIPC] public Action<uint, uint, bool> ChangeSquadronManual;
        [EzIPC] public Action<uint> SetTempSquadronManualBackToNormal;

        [EzIPC] public Action<uint, uint, bool> ChangeExpertProfileID;
        [EzIPC] public Action<uint> SetTempExpertProfileIDBackToNormal;

        [EzIPC] public Action<uint, uint, bool> ChangeExpertMaxSteadyUses;
        [EzIPC] public Action<uint> SetTempExpertMaxSteadyUsesBackToNormal;

        [EzIPC] public Action<uint, uint, bool> ChangeExpertMaxMaterialMiracleUses;
        [EzIPC] public Action<uint> SetTempExpertMaxMaterialMiracleUsesBackToNormal;

        [EzIPC] public Action<uint, uint, bool> ChangeExpertMinimumStepsBeforeMiracle;
        [EzIPC] public Action<uint> SetTempExpertMinimumStepsBeforeMiracleBackToNormal;

        [EzIPC] public Action<uint, bool> ChangeStandardMaxMaterialMiracleUses;
        [EzIPC] public Action SetTempStandardMaxMaterialMiracleUsesBackToNormal;

        [EzIPC] public Action<uint, bool> ChangeStandardMinimumStepsBeforeMiracle;
        [EzIPC] public Action SetTempStandardMinimumStepsBeforeMiracleBackToNormal;

        [EzIPC] public Func<List<(string, int)>> ReturnMacroInfo;

        public class MacroInfo
        {
            public string Name;
            public int Id;
        }

        public List<MacroInfo> MacroList()
        {
            List<MacroInfo> artisanMacros = new();

            if (DalamudReflector.TryGetDalamudPlugin(Name, out var pluginObj, false, false))
            {
                var config = pluginObj.GetFoP("Config");
                var macroSolverConfig = config.GetFoP("MacroSolverConfig");
                var macrosObj = macroSolverConfig.GetFoP("Macros"); // object, boxed List<Macro>

                if (macrosObj is System.Collections.IList macroList)
                {
                    var result = new List<MacroInfo>();
                    foreach (var macro in macroList)
                    {
                        var id = (int)macro.GetFoP("ID");
                        var name = (string)macro.GetFoP("Name");
                        result.Add(new()
                        {
                            Name = name,
                            Id = id,
                        });
                    }

                    artisanMacros = result;
                }
            }

            return artisanMacros;
        }
    }
}
