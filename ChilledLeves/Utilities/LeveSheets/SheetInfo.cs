using ChilledLeves.Enums;
using Dalamud.Interface.Textures;
using ECommons.ExcelServices;
using System.Collections.Generic;

namespace ChilledLeves.Utilities.LeveSheets;

public static partial class SheetInfo
{
    public class LeveEntry
    {
        public string Name { get; set; } = "???";
        public AssignmentType JobAssignmentType { get; set; } = AssignmentType.None;
        public ExpansionIds Expansion { get; set; } = ExpansionIds.ARR;
        public Job Job { get; set; } = Job.ADV;
        public uint Level { get; set; } = 0;
        public uint QuestId { get; set; } = 0;
        public LeveKind LeveType { get; set; } = LeveKind.Battlecraft;

        public List<uint> VendorNpcIds { get; set; } = new();
        public uint TurninNpcId { get; set; } = 0;

        public int ExpReward { get; set; } = -1;
        public int GilReward { get; set; } = -1;
        public int AllowanceCost { get; set; } = -1;

        public GatheringRule GatheringRule { get; set; } = GatheringRule.None;
        public MapArea GatherArea { get; set; } = new();
        public MaterialTurnin MaterialTurnin { get; set; } = new();
        public GatheringRequirement GatheringRequirement { get; set; } = new();
    }

    public class MaterialTurnin
    {
        public uint ItemId { get; set; } = 0;
        public string ItemName { get; set; } = "???";
        public uint IconId { get; set; } = 0;
        public ISharedImmediateTexture? ItemIcon { get; set; } = null;
        public int TurninAmount { get; set; } = -1;
        public int RepeatAmount { get; set; } = -1;
    }

    public class GatheringRequirement
    {
        public List<uint> NodeIds { get; set; } = new();
        public List<GatherItem> Items { get; set; } = new();
    }

    public class GatherItem
    {
        public uint ItemId { get; set; } = 0;
        public int Amount { get; set; } = 0;
    }

    public class MapArea
    {
        public Vector3 Location { get; set; } = Vector3.Zero;
        public uint TerritoryId { get; set; } = 0;
        public int Radius { get; set; } = 0;
    }

    /// <summary>
    /// Builds everything that only comes from the game sheets. Doesn't touch the config, so it's safe to run off the game thread.
    /// </summary>
    public static void GenerateSheetData()
    {
        GenerateLeveInfo();
        GenerateAssignmentIcons();
        GatherGrindSetup();
        UpdateSelectString();
    }

    /// <summary>
    /// Syncs the config with the sheet data (new leves, levemete priority lists). Run on the game thread after <see cref="GenerateSheetData"/>.
    /// </summary>
    public static void ApplySheetDataToConfig()
    {
        Ensure_LeveConfig();
        GatherGrindPriorityConfig();
    }
}
