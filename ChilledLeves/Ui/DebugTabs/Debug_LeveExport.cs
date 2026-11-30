using ChilledLeves.Utilities.LeveSheets;
using ECommons.ExcelServices;
using System.Collections.Generic;
using System.IO;

namespace ChilledLeves.Ui.DebugTabs;

public static class Debug_LeveExport
{
    private static Job _selectedJob = Job.CRP;
    private static int _minLevel = 1;
    private static int _maxLevel = 100;
    private static string _status = string.Empty;

    private static List<SheetInfo.LeveItemRow> _rows = new();
    private static List<SheetInfo.ItemTotalRow> _totals = new();

    public static void Draw()
    {
        var jobs = SheetInfo.GetExportableJobs();
        if (jobs.Count == 0)
        {
            ImGui.TextUnformatted("No leve data loaded yet.");
            return;
        }

        if (!jobs.Contains(_selectedJob))
            _selectedJob = jobs[0];

        DrawFilters(jobs);

        ImGui.Spacing();

        if (ImGui.Button("Build Preview"))
            BuildPreview();

        if (_rows.Count == 0)
        {
            if (!string.IsNullOrEmpty(_status))
                ImGui.TextUnformatted(_status);
            return;
        }

        ImGui.SameLine();
        if (ImGui.Button("Copy Totals CSV"))
        {
            ImGui.SetClipboardText(SheetInfo.BuildTotalsCsv(_totals));
            _status = "Copied item totals to clipboard.";
        }

        ImGui.SameLine();
        if (ImGui.Button("Copy Per-Leve CSV"))
        {
            ImGui.SetClipboardText(SheetInfo.BuildCsv(_rows));
            _status = "Copied per-leve rows to clipboard.";
        }

        ImGui.SameLine();
        if (ImGui.Button("Save CSVs"))
            SaveCsvs();

        if (!string.IsNullOrEmpty(_status))
            ImGui.TextUnformatted(_status);

        ImGui.Spacing();
        DrawTotalsTable();
    }

    private static void DrawFilters(List<Job> jobs)
    {
        ImGui.SetNextItemWidth(150);
        if (ImGui.BeginCombo("Job", _selectedJob.ToString()))
        {
            foreach (var job in jobs)
            {
                if (ImGui.Selectable(job.ToString(), job == _selectedJob))
                    _selectedJob = job;
            }
            ImGui.EndCombo();
        }

        ImGui.SetNextItemWidth(100);
        ImGui.InputInt("Min Level", ref _minLevel);

        ImGui.SetNextItemWidth(100);
        ImGui.InputInt("Max Level", ref _maxLevel);

        // Keep the range sane: min can't go below 1, and max can't be SMALLER than min
        _minLevel = Math.Max(1, _minLevel);
        _maxLevel = Math.Max(_minLevel, _maxLevel);
    }

    private static void BuildPreview()
    {
        _rows = SheetInfo.GetRequiredItems(_selectedJob, (uint)_minLevel, (uint)_maxLevel);
        _totals = SheetInfo.GetItemTotals(_rows);

        _status = _rows.Count == 0
            ? "No leves with required items found for that job/range."
            : $"{_rows.Count} rows across {_totals.Count} unique items.";
    }

    private static void SaveCsvs()
    {
        try
        {
            var dir = Path.Combine(Svc.PluginInterface.ConfigDirectory.FullName, "LeveExport");
            Directory.CreateDirectory(dir);

            var baseName = $"{_selectedJob}_{_minLevel}-{_maxLevel}";
            File.WriteAllText(Path.Combine(dir, $"{baseName}_perLeve.csv"), SheetInfo.BuildCsv(_rows));
            File.WriteAllText(Path.Combine(dir, $"{baseName}_totals.csv"), SheetInfo.BuildTotalsCsv(_totals));

            _status = $"Saved to {dir}";
        }
        catch (Exception ex)
        {
            _status = $"Save failed: {ex.Message}";
        }
    }

    private static void DrawTotalsTable()
    {
        var flags = ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY;
        if (!ImGui.BeginTable("LeveExportTotals", 3, flags, new System.Numerics.Vector2(0, 300)))
            return;

        ImGui.TableSetupColumn("Item Id");
        ImGui.TableSetupColumn("Item");
        ImGui.TableSetupColumn("Total");
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableHeadersRow();

        foreach (var t in _totals)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(t.ItemId.ToString());
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(t.ItemName);
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(t.Total.ToString());
        }

        ImGui.EndTable();
    }
}