using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DubbingActors.Voices;

/// <summary>
/// Reads one wikitext table, line by line. A merged cell is repeated in every row and column it covers.
/// </summary>
internal sealed partial class WikitextTable
{
    private const int WidestCell = 50;

    private readonly List<IReadOnlyList<string>> _rows = [];
    private readonly List<Cell> _cells = [];

    // By column: the text of a cell that continues in the next rows, and how many of them.
    private readonly Dictionary<int, (string Text, int Rows)> _continued = [];

    /// <summary>
    /// Adds a line found between the start and the end of the table.
    /// </summary>
    /// <param name="line">The line, without surrounding spaces.</param>
    public void Add(string line)
    {
        if (line.StartsWith("|-", StringComparison.Ordinal))
        {
            EndRow();
        }
        else if (line.StartsWith("|+", StringComparison.Ordinal))
        {
            _cells.Clear(); // The caption comes before the first row.
        }
        else if (line.StartsWith('|') || line.StartsWith('!'))
        {
            var separators = line[0] == '!' ? new[] { "!!", "||" } : ["||"];
            _cells.AddRange(line[1..].Split(separators, StringSplitOptions.None).Select(ReadCell));
        }
        else if (line.Length > 0 && _cells.Count > 0)
        {
            _cells[^1] = _cells[^1] with { Text = $"{_cells[^1].Text}, {line.TrimStart('*', ' ')}".TrimStart(',', ' ') };
        }
    }

    /// <summary>
    /// Ends the table.
    /// </summary>
    /// <returns>Its rows.</returns>
    public IReadOnlyList<IReadOnlyList<string>> End()
    {
        EndRow();
        return _rows;
    }

    private static Cell ReadCell(string source)
    {
        var cell = CellRegex().Match(source);
        var attributes = cell.Groups["attributes"].Value;
        return new Cell(cell.Groups["text"].Value.Trim(), Span(RowSpanRegex().Match(attributes)), Span(ColumnSpanRegex().Match(attributes)));
    }

    private static int Span(Match match)
        => match.Success && int.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out var span) ? Math.Max(span, 1) : 1;

    private void EndRow()
    {
        if (_cells.Count == 0)
        {
            return; // Wikipedia ignores empty rows too.
        }

        var row = new List<string>();
        foreach (var cell in _cells)
        {
            AddContinued(row);
            for (var column = 0; column < Math.Min(cell.Columns, WidestCell); column++)
            {
                if (cell.Rows > 1)
                {
                    _continued[row.Count] = (cell.Text, cell.Rows - 1);
                }

                row.Add(cell.Text);
            }
        }

        AddContinued(row);
        _rows.Add(row);
        _cells.Clear();
    }

    private void AddContinued(List<string> row)
    {
        while (_continued.Remove(row.Count, out var cell))
        {
            if (cell.Rows > 1)
            {
                _continued[row.Count] = cell with { Rows = cell.Rows - 1 };
            }

            row.Add(cell.Text);
        }
    }

    [GeneratedRegex(@"^(?:(?<attributes>[^|]*=[^|]*)\|)?(?<text>.*)$", RegexOptions.None, 1000)]
    private static partial Regex CellRegex();

    [GeneratedRegex(@"\browspan\s*=\s*""?\s*(\d+)", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex RowSpanRegex();

    [GeneratedRegex(@"\bcolspan\s*=\s*""?\s*(\d+)", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex ColumnSpanRegex();

    private sealed record Cell(string Text, int Rows, int Columns);
}
