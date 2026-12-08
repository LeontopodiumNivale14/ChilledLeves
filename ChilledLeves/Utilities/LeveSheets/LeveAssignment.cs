using ChilledLeves.Enums;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using System;
using System.Collections.Generic;
using System.Text;

namespace ChilledLeves.Utilities.LeveSheets;

public static partial class SheetInfo
{
    public class AssignmentInfo
    {
        public uint IconId { get; set; } = 0;
        public string Name { get; set; } = "???";
    }

    public static Dictionary<Leve_Status, uint> LeveIcons = new()
    {
        [Leve_Status.NotGrabbed] = 71041,
        [Leve_Status.NotComplete] = 71045,
        [Leve_Status.Complete] = 71055,
    };

    public static Dictionary<AssignmentType, AssignmentInfo> AssignmentIcons = new();

    private static void GenerateAssignmentIcons()
    {
        var leveAssignmentSheet = ExcelHelper.Sheet_LeveAssignmentType;
        for (uint i = 1; i < 16; i++)
        {
            AssignmentType type = (AssignmentType)i;
            var row = leveAssignmentSheet.GetRow(i);
            var iconId = row.Icon;
            var name = row.Name.ToString();

            AssignmentIcons[type] = new()
            {
                Name = name,
                IconId = (uint)iconId
            };
        }
        AssignmentIcons[AssignmentType.None] = new()
        {
            Name = "All",
            IconId = 60071,
        };
    }
}
