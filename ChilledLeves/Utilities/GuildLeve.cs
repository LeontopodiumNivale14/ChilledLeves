using ChilledLeves.Ui.MainWindow_Tabs.Leve_Info;
using ChilledLeves.Utilities.LogInfo;
using Dalamud.Memory;
using ECommons.ExcelServices;
using ECommons.Logging;
using ECommons.Throttlers;
using ECommons.UIHelpers.AddonMasterImplementations;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;
using System.Collections.Generic;
using Callback = ECommons.Automation.Callback;
using ValueType = FFXIVClientStructs.FFXIV.Component.GUI.AtkValueType;

namespace ChilledLeves.Utilities;

// Grabbed from Lim's Battlevest here:
// https://github.com/NightmareXIV/Battlevest/blob/main/Battlevest/GuildLeve.cs#L28
// (Thank you lim for this, this saves a lot of headache)

public unsafe class GuildLeve : AddonMasterBase<AddonGuildLeve>
{
    public GuildLeve(nint addon) : base(addon)
    {
    }

    public GuildLeve(void* addon) : base(addon)
    {
    }

    public uint NumEntries => Addon->AtkValues[25].UInt;
    public string SelectedLeve => MemoryHelper.ReadSeStringNullTerminated((nint)Addon->AtkValues[1233].String.Value).GetText();
    public uint SelectedLeveId => Addon->AtkValues[1489].UInt;
    public uint JobAmount => Addon->AtkValues[6].UInt;
    public AtkComponentRadioButton* Carpenter_MinerButton => Addon->GetComponentNodeById(15)->GetAsAtkComponentRadioButton();
    public AtkComponentRadioButton* Blacksmith_BotanistButton => Addon->GetComponentNodeById(16)->GetAsAtkComponentRadioButton();
    public AtkComponentRadioButton* Armourer_FisherButton => Addon->GetComponentNodeById(17)->GetAsAtkComponentRadioButton();
    public AtkComponentRadioButton* GoldsmithButton => Addon->GetComponentNodeById(18)->GetAsAtkComponentRadioButton();
    public AtkComponentRadioButton* LeatherworkerButton => Addon->GetComponentNodeById(19)->GetAsAtkComponentRadioButton();
    public AtkComponentRadioButton* WeaverButton => Addon->GetComponentNodeById(20)->GetAsAtkComponentRadioButton();
    public AtkComponentRadioButton* AlchemistButton => Addon->GetComponentNodeById(21)->GetAsAtkComponentRadioButton();
    public AtkComponentRadioButton* CulinarianButton => Addon->GetComponentNodeById(22)->GetAsAtkComponentRadioButton();

    // Stb+ Buttons. They stopped making battle leves here
    public AtkComponentRadioButton* FieldCraftButton => Addon->GetComponentNodeById(12)->GetAsAtkComponentRadioButton();
    public AtkComponentRadioButton* TradeCraftButton => Addon->GetComponentNodeById(13)->GetAsAtkComponentRadioButton();

    // These 3 only exist IF it's a battle craft one. Otherwise it uses the above 2
    public AtkComponentRadioButton* TradeCraft_Button => Addon->GetComponentNodeById(11)->GetAsAtkComponentRadioButton();
    public AtkComponentRadioButton* FieldCraft_Button => Addon->GetComponentNodeById(10)->GetAsAtkComponentRadioButton();
    public AtkComponentRadioButton* Battlecraft_Button => Addon->GetComponentNodeById(9)->GetAsAtkComponentRadioButton();

    public bool SelectJob(Job job, uint level)
    {
        string tag = "GuildLeve Addon: Correct Tab";

        if ((uint)job >= 19)
        {
            if (EzThrottler.Throttle("GuildLeve Error"))
                IceLogging.Error("Somehow we're outside the range of the job we're expecting??? Gonna exit here", tag);
            return false;
        }

        IceLogging.Verbose($"Report: Job: {job} | Level: {level}", tag);

        if (level < 60)
        {
            // Battle / Fieldcraft / Tradecraft Buttons (ARR->HW Stuff)
            if (job is Job.FSH or Job.BTN or Job.MIN)
            {
                IceLogging.Verbose("Gather job below 60", tag);
                if (!FieldCraft_Button->IsSelected)
                {
                    if (EzThrottler.Throttle("Selecting Fieldcraft"))
                    {
                        ClickButtonIfEnabled(FieldCraft_Button);
                        FieldCraft_Button->IsSelected = true;
                        FieldCraft_Button->SetActive();
                    }
                    return false;
                }

                IceLogging.Verbose($"Fieldcraft Button is selected", tag);
                var radioId = (uint)job - 1;
                var radioButton = Addon->GetComponentNodeById(radioId)->GetAsAtkComponentRadioButton();

                if (!radioButton->IsSelected)
                {
                    if (EzThrottler.Throttle("Selecting job button"))
                    {
                        IceLogging.Verbose($"Selecting the proper job button... hopefully. Job: {job}", tag);
                        ClickButtonIfEnabled(radioButton);
                        radioButton->IsSelected = true;
                        radioButton->SetActive();
                    }
                    return false;
                }
                IceLogging.Verbose($"Fieldcraft job button is selected, continuing", tag);

                return true;
            }
            else
            {
                IceLogging.Verbose("Crafter job below 60", tag);
                if (!TradeCraft_Button->IsSelected)
                {
                    if (EzThrottler.Throttle("Selecting Fieldcraft"))
                    {
                        ClickButtonIfEnabled(TradeCraft_Button);
                        TradeCraft_Button->IsSelected = true;
                        TradeCraft_Button->SetActive();
                    }
                    return false;
                }

                var radioId = (uint)job + 7;
                var radioButton = Addon->GetComponentNodeById(radioId)->GetAsAtkComponentRadioButton();

                IceLogging.Verbose("Tradecraft button selected", tag);
                if (!radioButton->IsSelected)
                {
                    if (EzThrottler.Throttle("Selecting job button"))
                    {
                        IceLogging.Verbose($"Selecting the proper job button... hopefully. Job: {job}", tag);
                        ClickButtonIfEnabled(radioButton);
                        radioButton->IsSelected = true;
                        radioButton->SetActive();
                    }
                    return false;
                }

                IceLogging.Verbose("Tradecraft job button is selected, continuing", tag);
                return true;
            }
        }
        else if (level >= 60)
        {
            // Fieldcraft / Tradecraft Buttons (Stb+ Stuff)
            if (job is Job.FSH or Job.BTN or Job.MIN)
            {
                IceLogging.Verbose("Gather job is Stb+", tag);
                if (!FieldCraftButton->IsSelected)
                {
                    if (EzThrottler.Throttle("Selecting Fieldcraft"))
                    {
                        ClickButtonIfEnabled(FieldCraftButton);
                        FieldCraftButton->IsSelected = true;
                        FieldCraftButton->SetActive();
                    }
                    return false;
                }

                var radioId = (uint)job - 1;
                var radioButton = Addon->GetComponentNodeById(radioId)->GetAsAtkComponentRadioButton();

                IceLogging.Verbose($"Fieldcraft Button is selected", tag);
                if (!radioButton->IsSelected)
                {
                    if (EzThrottler.Throttle("Selecting job button"))
                    {
                        IceLogging.Verbose($"Selecting the proper job button... hopefully. Job: {job}", tag);
                        ClickButtonIfEnabled(radioButton);
                        radioButton->IsSelected = true;
                        radioButton->SetActive();
                    }
                    return false;
                }

                IceLogging.Verbose("Fieldcraft job button is selected, continuing", tag);
                return true;
            }
            else
            {
                IceLogging.Verbose("Crafter job is Stb+", tag);
                if (!TradeCraftButton->IsSelected)
                {
                    if (EzThrottler.Throttle("Selecting Fieldcraft"))
                    {
                        ClickButtonIfEnabled(TradeCraftButton);
                        TradeCraftButton->IsSelected = true;
                        TradeCraftButton->SetActive();
                    }
                    return false;
                }

                var radioId = (uint)job + 7;
                var radioButton = Addon->GetComponentNodeById(radioId)->GetAsAtkComponentRadioButton();

                IceLogging.Verbose($"Tradecraft Button is selected", tag);
                if (!radioButton->IsSelected)
                {
                    if (EzThrottler.Throttle("Selecting job button"))
                    {
                        IceLogging.Verbose($"Selecting the proper job button... hopefully. Job: {job}", tag);
                        ClickButtonIfEnabled(radioButton);
                        radioButton->IsSelected = true;
                        radioButton->SetActive();
                    }
                    return false;
                }

                IceLogging.Verbose("Tradecraft job button is selected, continuing", tag);

                return true;
            }
        }
        else
        {
            if (EzThrottler.Throttle("No range???"))
                IceLogging.Error("We should theoretically never be here... unless there's an addon race happening", tag);
        }

        return false;
    }

    /*
    public bool SelectJob(Job job, uint level)
    {
        if ((uint)job >= 19)
            throw new ArgumentOutOfRangeException(nameof(job));

        var isCrafter = (uint)job < 16;
        AtkComponentRadioButton* targetCategoryButton;

        if (level < 70)
            targetCategoryButton = isCrafter ? TradeCraft_Button : FieldCraft_Button;
        else
            targetCategoryButton = isCrafter ? TradeCraftButton : FieldCraftButton;

        var jobButtonNodeId = isCrafter ? (uint)job + 7 : (uint)job - 1;
        var jobButton = Addon->GetComponentNodeById(jobButtonNodeId)->GetAsAtkComponentRadioButton();
        bool isActive = IsCategoryActive(jobButton);

        if (!isActive)
        {
            if (IsCategoryActive(targetCategoryButton))
            {
                if (EzThrottler.Throttle("Correct category", 2000))
                    IceLogging.Verbose($"We're in the right category for: {job}, setting the button now", "Select job");

                ClickButtonIfEnabled(jobButton);
                jobButton->SetActive();

                if (EzThrottler.Throttle("Correct Job Log", 2000))
                    IceLogging.Verbose($"State of the job button: {isActive}", "Select job");
            }
            else
            {
                if (EzThrottler.Throttle("Setting Correct Category", 2000))
                    IceLogging.Verbose($"Category button still needs to be selected for: {job}", "Select job");
                ClickButtonIfEnabled(targetCategoryButton);
                targetCategoryButton->SetActive();
            }

            return false;
        }
        else
        {
            return true;
        }
    }
    */
    private static bool IsCategoryActive(AtkComponentRadioButton* button)
    {
        if (button == null) return false;
        return button->IsSelected;
    }
    public Levequest[] Levequests
    {
        get
        {
            var ret = new List<Levequest>();
            for (var i = 0; i < NumEntries; i++)
            {
                var leveName = Addon->AtkValues[626 + i * 2];
                var leveLevel = Addon->AtkValues[627 + i * 2];
                if (leveName.Type.EqualsAny(ValueType.String, ValueType.ManagedString, ValueType.ConstString))
                {
                    var leve = new Levequest(this, i)
                    {
                        Name = MemoryHelper.ReadSeStringNullTerminated((nint)leveName.String.Value).GetText()
                    };
                    if (leveLevel.Type.EqualsAny(ValueType.String, ValueType.ManagedString, ValueType.ConstString))
                    {
                        leve.Level = MemoryHelper.ReadSeStringNullTerminated((nint)leveLevel.String.Value).GetText();
                    }
                    ret.Add(leve);
                }
                else
                {
                    break;
                }
            }
            return [.. ret];
        }
    }

    public override string AddonDescription { get; }

    public class Levequest(GuildLeve master, int index)
    {
        public string Name;
        public string? Level;

        public void Select()
        {
            var quest = Svc.Data.GetExcelSheet<Leve>().FirstOrNull(x => x.Name.GetText() == Name);
            if (quest == null)
            {
                PluginLog.Error($"Failed to select levequest, requested name not found: {Name}");
            }
            else
            {
                Callback.Fire(master.Base, true, 13, index, (int)quest?.RowId);
            }
        }
    }
    public void Close(GuildLeve master)
    {
        Callback.Fire(master.Base, true, -1);
    }
    public void SelectProperLeve(GuildLeve master, uint leveId)
    {
        var handler = LeveSheets.SheetInfo.GetHandler();
        if (handler == null || handler->SheetWaiter != null)
            return;

        Callback.Fire(master.Base, true, 13, 0, leveId);
    }
}
