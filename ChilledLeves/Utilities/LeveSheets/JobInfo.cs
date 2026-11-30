using ChilledLeves.Enums;
using ECommons.ExcelServices;
using System.Collections.Generic;

namespace ChilledLeves.Utilities.LeveSheets;

public static partial class SheetInfo
{
    /// <summary>
    /// Assignment types that are just turn in the item. Don't need to do anything else with them, very direct and simple.
    /// </summary>
    private static readonly HashSet<AssignmentType> Assignment_Crafters = new()
    {
        AssignmentType.Carpenter, AssignmentType.Blacksmith,
        AssignmentType.Armorer, AssignmentType.Goldsmith,
        AssignmentType.Leatherworker, AssignmentType.Weaver,
        AssignmentType.Alchemist, AssignmentType.Culinarian,
        AssignmentType.Fisher
    };

    /// <summary>
    /// These types require you to do the actual mission (usually go gather x amount of things or nodes... ect)
    /// </summary>
    private static readonly HashSet<AssignmentType> Assignment_Gathering = new() { AssignmentType.Miner, AssignmentType.Botanist };

    /// <summary>
    /// Battle assignment types. I don't really know how to support them (or if I want to) but for completion purposes they're there rn
    /// </summary>
    private static readonly HashSet<AssignmentType> Assignment_Battle = new() { AssignmentType.Battlecraft, AssignmentType.Maelstorm, AssignmentType.TwinAdder, AssignmentType.ImmortalFlames };

    public static readonly List<Job> LeveJobs_Material = new() { Job.CRP, Job.BSM, Job.ARM, Job.GSM, Job.WVR, Job.LTW, Job.ALC, Job.CUL, Job.FSH };
    public static readonly List<Job> LeveJobs_Gathering = new() { Job.MIN, Job.BTN };
}
