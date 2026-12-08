using ChilledLeves.Enums;
using ChilledLeves.Utilities.LogInfo;
using ECommons.ExcelServices;
using System.Collections.Generic;
using System.Data;

namespace ChilledLeves.Utilities.LeveSheets;

public static partial class SheetInfo
{
    /// <summary>
    /// Key = LeveId associated with the leve <br></br>
    /// Value = All the information about the leve itself
    /// </summary>
    public static Dictionary<uint, LeveEntry> LeveInfo = new();

    public static List<uint> GatherGrind_Levemetes = new();

    /// <summary>
    /// Leves that are just garbage data... these shouldn't exist but do? But they also don't have any actual leve info. Might be relics of a time...
    /// </summary>
    private static readonly List<uint> IgnoreLeves = new() { 508, 514, 525, 531, 552, 554, 562, 564, 582, 597, 822, 827, 832 };

    public static Dictionary<LeveKind, string> Leve_SelectText = new();

    private static void GenerateLeveInfo()
    {
        string tag = "Leve Sheets: Generating Leve Info";

        var leveSheet = ExcelHelper.Sheet_Leve;
        if (leveSheet == null)
        {
            IceLogging.Error($"Leve Sheets were null (not good). Failure to initialize them perhaps? Or just borke", tag);
            return;
        }

        foreach (var row in leveSheet)
        {
            // Invalid client, or leves we're intentionally ignoring here
            if (row.LeveClient.RowId == 0 || IgnoreLeves.Contains(row.RowId))
                continue;

            var leveId = row.RowId;

            // Leve names are kinda wonky in other languages... so this is the best way to make sure they're normalized
            string leveName = row.Name.ToString();
            leveName = leveName.Replace("<nbsp>", " ");
            leveName = leveName.Replace("<->", "");

            var assignmentType = (AssignmentType)row.LeveAssignmentType.RowId;
            Job job = Job.GLA;
            if (!Assignment_Battle.Contains(assignmentType))
            {
                // Job isn't a battle job woo! Which means we can properly assign it one
                job = (Job)row.ClassJobCategory.RowId - 1;
            }
            uint level = row.ClassJobLevel;

            // Potentional clients (ARR can have multiple of these)
            var potentionalClients = Levemetes.Where(x => x.Value.Leves.Contains(leveId));
            List<uint> levemetes = new();
            foreach (var client in potentionalClients)
            {
                levemetes.Add(client.Key);
            }

            // Turnin client (there is only one)
            uint levemete_Turnin = 0;
            var levelRow = row.LevelLevemete.ValueNullable;
            if (levelRow == null)
                IceLogging.Verbose($"LeveID: {leveId} doesn't have any valid level info attached to this", tag);
            else
                levemete_Turnin = levelRow.Value.Object.RowId;

            var questId = row.DataId.RowId;
            var exp = row.ExpReward.ToInt();
            if (exp == 0 && job is Job.MIN or Job.BTN)
            {
                // Gathering Exp is weird in the sense that it isn't baked in? For one reason or another...
                // So we're going to calculate the base exp you get from the leve here

                var gatheringExp = ExcelHelper.Sheet_GatheringExp.GetRow((uint)level).Exp;
                var multiplier = row.ExpFactor;

                exp = (int)(multiplier * gatheringExp);
            }

            var gilReward = row.GilReward.ToInt();
            var allowanceCost = row.AllowanceCost.ToInt();

            ExpansionIds expansion = level switch
            {
                < 50 => ExpansionIds.ARR,
                < 60 => ExpansionIds.HW,
                < 70 => ExpansionIds.StB,
                < 80 => ExpansionIds.ShB,
                < 90 => ExpansionIds.EW,
                < 100 => ExpansionIds.DT,
                _ => ExpansionIds.Unk  // fallback for 100+
            };

            // This is mostly used to make sure we even enter the right tab to begin with...
            var type = LeveKind.Battlecraft;
            if (allowanceCost == 1)
            {
                type = (int)job switch
                {
                    < 16 => LeveKind.Tradecraft,
                    < 19 => LeveKind.Fieldcraft,
                    _ => LeveKind.Battlecraft,
                };
            }
            else if (allowanceCost == 10)
            {
                type = (int)job switch
                {
                    < 16 => LeveKind.LS_Tradecraft,
                    < 19 => LeveKind.LS_Fieldcraft,
                    _ => LeveKind.LS_Battlecraft,
                };
            }

            MaterialTurnin materialList = new();
            GatheringRequirement gatheringRequirement = new();
            MapArea mapInfo = new();
            GatheringRule rule = GatheringRule.None;

            if (Assignment_Crafters.Contains(assignmentType))
            {
                if (ExcelHelper.Sheet_CraftLeve.TryGetRow(questId, out var materialInfo))
                {
                    // setting up all the material info here
                    var itemInfo = materialInfo.Item[0];

                    var itemId = itemInfo.RowId;
                    string itemName = itemInfo.Value.Name.ToString();
                    uint iconId = (uint)ExcelHelper.Sheet_Item.GetRow(itemId).Icon;
                    int repeatAmount = materialInfo.Repeats.ToInt() + 1;
                    int turninAmount = 0;
                    for (int i = 0; i < 3; i++)
                    {
                        turninAmount += materialInfo.ItemCount[i].ToInt();
                    }

                    // Actually throwing it into the info here
                    materialList.ItemId = itemId;
                    materialList.ItemName = itemName;
                    materialList.IconId = iconId;
                    materialList.RepeatAmount = repeatAmount;
                    materialList.TurninAmount = turninAmount;
                }
                else
                {
                    IceLogging.Error($"LeveID {leveId} was missing the material info? QuestID given: {questId}", tag);
                }
            }
            else if (Assignment_Gathering.Contains(assignmentType))
            {
                List<uint> gatherPoints = new();
                List<GatherItem> gatherItems = new();

                var gatherLeveId = row.DataId.RowId;
                var levelData = row.LevelStart.Value;

                if (ExcelHelper.Sheet_GatheringLeve.TryGetRow(gatherLeveId, out var gatheringLeve))
                {
                    // Setup for all the gathering leve info stuff here (since we found it)
                    rule = gatheringLeve.Rule.RowId switch
                    {
                        1 => GatheringRule.Search,
                        2 => GatheringRule.Procurance,
                        3 => GatheringRule.Search_Procurance,
                        4 => GatheringRule.Execution,
                        _ => GatheringRule.None,
                    };

                    for (int i = 0; i < 4; i++)
                    {
                        if (gatheringLeve.Route[i].RowId == 0)
                            continue;

                        var route = gatheringLeve.Route[i].Value;
                        for (int x = 0; x < 12; x++)
                        {
                            var gatherPointId = route.GatheringPoint[x].RowId;
                            if (gatherPointId != 0 && !gatherPoints.Contains(gatherPointId))
                                gatherPoints.Add(gatherPointId);
                        }

                        if (gatheringLeve.RequiredItem[i].RowId != 0)
                        {
                            var itemId = gatheringLeve.RequiredItem[i].RowId;
                            var amount = gatheringLeve.RequiredItemQuantity[i];

                            GatherItem reqItems = new()
                            {
                                ItemId = itemId,
                                Amount = amount,
                            };
                            gatherItems.Add(reqItems);
                        }
                    }
                }

                mapInfo.Location = new(levelData.X, levelData.Y, levelData.Z);
                mapInfo.TerritoryId = levelData.Territory.RowId;
                mapInfo.Radius = (int)levelData.Radius;

                gatheringRequirement.Items = gatherItems;
                gatheringRequirement.NodeIds = gatherPoints;
            }
            else
            {
                // Kinda just a placeholder for now until I actually wanna add battle craft information
            }

            LeveInfo.TryAdd(leveId, new()
            {
                Name = leveName,
                JobAssignmentType = assignmentType,
                Job = job,
                Expansion = expansion,
                Level = level,
                VendorNpcIds = levemetes,
                TurninNpcId = levemete_Turnin,
                QuestId = questId,
                ExpReward = exp,
                GilReward = gilReward,
                AllowanceCost = allowanceCost,
                MaterialTurnin = materialList,
                LeveType = type,
                GatheringRequirement = gatheringRequirement,
                GatherArea = mapInfo,
                GatheringRule = rule,
            });
        }
    }
    private static void Ensure_LeveConfig()
    {
        // Only save once at the end, this used to queue a save per leve (~1800 of them) on every load
        bool changed = false;
        foreach (var leve in LeveInfo)
        {
            if (C.LeveList.TryAdd(leve.Key, 0))
                changed = true;
        }

        if (changed)
            C.SaveDebounced();
    }
    private static void GatherGrindSetup()
    {
        var gatherGrindNpcs = Levemetes
            .Where(x => x.Value.Leves.Count > 0)
            .Where(x => x.Value.Leves.Any(y => LeveInfo[y].Job is Job.MIN or Job.BTN or Job.FSH))
            .ToList();

        foreach (var levemete in gatherGrindNpcs)
        {
            GatherGrind_Levemetes.Add(levemete.Key);   
        }
    }
    private static void GatherGrindPriorityConfig()
    {
        var arrList = C.ARR_LevemetPriority;

        foreach (var (id, list) in arrList)
        {
            if (list == null) continue;
            if (!Levemetes.TryGetValue(id, out var npcInfo)) continue;

            var levesToRemove = list.Where(leve => !npcInfo.Leves.Contains(leve)).ToList();
            if (levesToRemove.Count == 0) continue;

            foreach (var leve in levesToRemove)
                list.Remove(leve);

            C.SaveDebounced();
        }

        foreach (var (npcId, npcInfo) in Levemetes)
        {
            if (npcInfo.Leves.Count == 0) continue;

            if (!arrList.TryGetValue(npcId, out var priorityList))
            {
                priorityList = new List<uint>();
                arrList[npcId] = priorityList;
            }

            var changed = false;
            foreach (var leve in npcInfo.Leves)
            {
                if (!LeveInfo.TryGetValue(leve, out var sheetInfo)) continue;
                if (sheetInfo.JobAssignmentType is not (AssignmentType.Miner or AssignmentType.Botanist or AssignmentType.Fisher)) continue;
                if (priorityList.Contains(leve)) continue;

                priorityList.Add(leve);
                changed = true;
            }

            if (changed)
                C.SaveDebounced();
        }
    }
    private static void UpdateSelectString()
    {
        List<(LeveKind type, uint value)> leveList = new()
        {
            new() {type = LeveKind.Battlecraft, value = 1},
            new() {type = LeveKind.Fieldcraft, value = 2},
            new() {type = LeveKind.Tradecraft, value = 3},
            new() {type = LeveKind.LS_Battlecraft, value = 14},
            new() {type = LeveKind.LS_Fieldcraft, value = 15},
            new() {type = LeveKind.LS_Tradecraft, value = 16},
            new() {type = LeveKind.TurninLeve, value = 13},
        };

        foreach (var kind in leveList)
        {
            Leve_SelectText[kind.type] = ExcelHelper.Sheet_leveText.GetRow(kind.value).Text1.ExtractText();
        }
    }
}
