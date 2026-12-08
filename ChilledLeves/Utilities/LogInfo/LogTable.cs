using System.Collections.Generic;
using Dalamud.Interface.Utility;
using ChilledLeves.Gui.ImGuiTable;
using static ChilledLeves.Utilities.LogInfo.IceLogging;

namespace ChilledLeves.Utilities.LogInfo;

internal class LogTableInfo
{
    public class LogTable : Table<LogEntry>, IDisposable
    {
        private readonly TimeColumn _time = new();
        private readonly CountColumn _count = new();
        private readonly LevelColumn _level = new();
        private readonly CategoryColumn _category = new();
        private readonly MessageColumn _message = new();

        private int _lastSeenVersion = -1;

        public LogTable()
        {
            List<Column<LogEntry>> headers = [_time, _count, _level, _category, _message];

            Id = "LogTable_V2";
            Columns = headers;
            Sortable = true;
            Flags |= ImGuiTableFlags.Resizable | ImGuiTableFlags.SizingStretchProp;
        }

        public override void LoadRows()
        {
            Rows.Clear();
            Rows.AddRange(LogSystem.Snapshot());
        }

        /// <summary>
        /// Rebuilds the rows only when a log was added or cleared. (This used to copy, filter and re-sort up to 1000 rows every frame.)
        /// Repeat counts still update live, since the rows are the same LogEntry objects.
        /// </summary>
        public void Reload()
        {
            if (_lastSeenVersion == LogSystem.Version)
                return;

            _lastSeenVersion = LogSystem.Version;
            Rows.Clear();
            LoadRows();
            RowsLoaded = true;
            IsFilterDirty = true;
            IsSortDirty = true;
        }
    }

    /// <summary>
    /// Fixed column width that fits both the header (label/filter box + sort arrow) and the widest cell. <br></br>
    /// Table.cs multiplies widths by GlobalScale, and CalcTextSize is already scaled, so divide it back out
    /// (otherwise the columns end up the wrong size at any UI scale other than 100%).
    /// </summary>
    internal static float FitWidth(string header, float contentWidth)
    {
        var style = ImGui.GetStyle();
        var headerWidth = ImGui.CalcTextSize(header).X + style.FramePadding.X * 2 + Table.ArrowWidth * ImGuiHelpers.GlobalScale + style.ItemInnerSpacing.X;
        return MathF.Max(headerWidth, contentWidth) / ImGuiHelpers.GlobalScale;
    }

    public sealed class TimeColumn : Column<LogEntry>
    {
        public TimeColumn()
        {
            Label = "Time";
            // Repeated logs draw "time - time" as three items with SameLine, so the gaps are ItemSpacing, not a space character.
            // Measuring the plain string was ~10px too narrow and cut off the second timestamp.
            var content = ImGui.CalcTextSize("00:00:00").X * 2 + ImGui.CalcTextSize("-").X + ImGui.GetStyle().ItemSpacing.X * 2;
            Width = FitWidth(Label, content);
            Flags = ImGuiTableColumnFlags.WidthFixed;
        }

        public override int Compare(LogEntry lhs, LogEntry rhs)
        {
            var lhsTime = lhs.Count > 1 ? lhs.LastOccurrence : lhs.Timestamp;
            var rhsTime = rhs.Count > 1 ? rhs.LastOccurrence : rhs.Timestamp;
            return lhsTime.CompareTo(rhsTime);
        }

        public override void DrawColumn(LogEntry row)
        {
            if (row.Count > 1)
            {
                ImGui.Text($"{row.Timestamp:HH:mm:ss}");
                ImGui.SameLine();
                ImGui.TextDisabled("-");
                ImGui.SameLine();
                ImGui.Text($"{row.LastOccurrence:HH:mm:ss}");
            }
            else
            {
                ImGui.Text(row.Timestamp.ToString("HH:mm:ss"));
            }
        }
    }

    public sealed class CountColumn : ColumnNumber<LogEntry>
    {
        public CountColumn()
        {
            LabelKey = "Count";
            // "x000" alone was narrower than the "Count" header, so the header got clipped
            SetFixedWidth(FitWidth(LabelKey, ImGui.CalcTextSize("x0000").X));
            Flags = ImGuiTableColumnFlags.WidthFixed;
        }

        public override int ToValue(LogEntry row) => row.Count;

        public override void DrawColumn(LogEntry row)
        {
            if (row.Count > 1)
                ImGui.TextColored(new Vector4(1, 0.5f, 0, 1), $"x{row.Count}");
            else
                ImGui.TextDisabled("1");
        }
    }

    public sealed class LevelColumn : ColumnFlags<LogLevel, LogEntry>
    {
        private LogLevel _filterValue;

        public LevelColumn()
        {
            Label = "Level";
            SetFixedWidth(FitWidth(Label, Enum.GetNames<LogLevel>().Max(x => ImGui.CalcTextSize(x).X)));
            AllFlags = Enum.GetValues<LogLevel>().Aggregate((a, b) => a | b);
            _filterValue = AllFlags;
            Flags = ImGuiTableColumnFlags.WidthFixed;
        }

        public override string NameKeySpace => "ImGuiTable.ColumnLogLevel";
        public override LogLevel FilterValue => _filterValue;

        public override void SetValue(LogLevel value, bool enable)
        {
            if (enable)
                _filterValue |= value;
            else
                _filterValue &= ~value;
        }

        public override bool ShouldShow(LogEntry row) => FilterValue.HasFlag(row.Level);

        public override int Compare(LogEntry lhs, LogEntry rhs)
            => ((int)lhs.Level).CompareTo((int)rhs.Level);

        public override void DrawColumn(LogEntry row)
        {
            var color = row.Level switch
            {
                LogLevel.Error => new Vector4(1, 0, 0, 1),
                LogLevel.Warning => new Vector4(1, 1, 0, 1),
                LogLevel.Info => new Vector4(0, 1, 1, 1),
                _ => new Vector4(0.7f, 0.7f, 0.7f, 1)
            };
            ImGui.TextColored(color, row.Level.ToString());
        }
    }

    public sealed class CategoryColumn : ColumnString<LogEntry>
    {
        public CategoryColumn()
        {
            Label = "Category";
            Flags = ImGuiTableColumnFlags.WidthFixed;
        }

        public override string ToName(LogEntry row) => row.Category ?? "";

        public override void DrawColumn(LogEntry row)
        {
            ImGui.Text(row.Category ?? "");
        }
    }

    public sealed class MessageColumn : ColumnString<LogEntry>
    {
        public MessageColumn()
        {
            Label = "Message";
            Flags = ImGuiTableColumnFlags.WidthStretch;
        }

        public override string ToName(LogEntry row) => row.Message;

        public override void DrawColumn(LogEntry row)
        {
            ImGui.Text(row.Message);
        }
    }
}
