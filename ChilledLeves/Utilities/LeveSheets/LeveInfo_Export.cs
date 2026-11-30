using ChilledLeves.Enums;
using ECommons.DalamudServices;
using ECommons.ExcelServices;
using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ChilledLeves.Utilities.LeveSheets;

public static partial class SheetInfo
{
    public record LeveItemRow(uint LeveId, string LeveName,  Job Job, uint Level, uint ItemId, string ItemName, int Amount, int Repeats)
    {
        public int Total => Amount * Repeats;
    }

    public record ItemTotalRow(uint ItemId, string ItemName, int Total);

    private static List<Job>? _exportableJobs;

    /// <summary>
    /// Jobs that have at least one leve that actually requires items (crafters/gatherers).
    /// </summary>
    public static List<Job> GetExportableJobs()
    {
        if (_exportableJobs != null)
            return _exportableJobs;

        _exportableJobs = LeveInfo.Values
            .Where(x => x.MaterialTurnin.ItemId != 0 || x.GatheringRequirement.Items.Count > 0)
            .Select(x => x.Job)
            .Distinct()
            .OrderBy(x => (int)x)
            .ToList();

        return _exportableJobs;
    }

    /// <summary>
    /// Returns one row per required item per leve for the given job and (inclusive) level range.
    /// </summary>
    public static List<LeveItemRow> GetRequiredItems(Job job, uint minLevel, uint maxLevel)
    {
        var rows = new List<LeveItemRow>();
        var itemSheet = Svc.Data.GetExcelSheet<Item>();

        foreach (var (id, leve) in LeveInfo.OrderBy(x => x.Value.Level).ThenBy(x => x.Key))
        {
            if (leve.Job != job)
                continue;

            // Out of range = level is SMALLER than the min, or BIGGER than the max
            if (leve.Level < minLevel || leve.Level > maxLevel)
                continue;

            // Crafting leves
            var material = leve.MaterialTurnin;
            if (material.ItemId != 0)
            {
                rows.Add(new LeveItemRow(
                    id, leve.Name, leve.Job, leve.Level,
                    material.ItemId, material.ItemName,
                    material.TurninAmount, material.RepeatAmount));
            }

            // Gathering leves
            foreach (var gather in leve.GatheringRequirement.Items)
            {
                if (gather.ItemId == 0)
                    continue;

                var itemName = itemSheet.TryGetRow(gather.ItemId, out var item)
                    ? item.Name.ToString()
                    : "???";

                rows.Add(new LeveItemRow(
                    id, leve.Name, leve.Job, leve.Level,
                    gather.ItemId, itemName,
                    gather.Amount, 1));
            }
        }

        return rows;
    }

    /// <summary>
    /// Collapses the per-leve rows into one row per item with summed totals.
    /// </summary>
    public static List<ItemTotalRow> GetItemTotals(List<LeveItemRow> rows)
    {
        return rows
            .GroupBy(x => x.ItemId)
            .Select(g => new ItemTotalRow(g.Key, g.First().ItemName, g.Sum(x => x.Total)))
            .OrderBy(x => x.ItemName)
            .ToList();
    }

    public static string BuildCsv(List<LeveItemRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("LeveId,LeveName,Job,Level,ItemId,ItemName,Amount,Repeats,Total");

        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                r.LeveId,
                CsvEscape(r.LeveName),
                r.Job,
                r.Level,
                r.ItemId,
                CsvEscape(r.ItemName),
                r.Amount,
                r.Repeats,
                r.Total));
        }

        return sb.ToString();
    }

    public static string BuildTotalsCsv(List<ItemTotalRow> totals)
    {
        var sb = new StringBuilder();
        sb.AppendLine("ItemId,ItemName,Total");

        foreach (var t in totals)
            sb.AppendLine($"{t.ItemId},{CsvEscape(t.ItemName)},{t.Total}");

        return sb.ToString();
    }

    private static string CsvEscape(string value)
    {
        if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\n'))
            return value;

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}