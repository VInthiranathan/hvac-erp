using System.Text;

namespace HvacErp.Infrastructure.Persistence.Import;

/// <summary>
/// A CSV file read whole: a header row and data rows, each with the line it starts on. Reads what
/// spreadsheets and older systems export: comma, semicolon or tab separated (the most frequent of the
/// three in the header line wins), fields in double quotes with <c>""</c> for a quote and line breaks
/// inside quotes, a UTF-8 byte-order mark, CRLF or LF line ends. Blank lines are skipped.
/// </summary>
public sealed class CsvTable
{
    private CsvTable(IReadOnlyList<string> header, IReadOnlyList<CsvRow> rows, char delimiter)
    {
        Header = header;
        Rows = rows;
        Delimiter = delimiter;
    }

    /// <summary>The header row's cells, trimmed.</summary>
    public IReadOnlyList<string> Header { get; }

    /// <summary>The data rows, in file order.</summary>
    public IReadOnlyList<CsvRow> Rows { get; }

    /// <summary>The separator the file was read with.</summary>
    public char Delimiter { get; }

    /// <summary>Parses <paramref name="text"/>; an empty text has no header and no rows.</summary>
    /// <exception cref="FormatException">A quoted field is not closed.</exception>
    public static CsvTable Parse(string text)
    {
        text = text.TrimStart('\uFEFF');
        var firstLine = text.Split('\n', 2)[0];
        var delimiter = new[] { ';', ',', '\t' }.MaxBy(d => firstLine.Count(c => c == d));

        var records = new List<CsvRow>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var line = 1;
        var recordLine = 1;
        var quoted = false;
        var cellWasQuoted = false;

        void EndCell()
        {
            cells.Add(cellWasQuoted ? cell.ToString() : cell.ToString().Trim());
            cell.Clear();
            cellWasQuoted = false;
        }

        void EndRecord()
        {
            EndCell();
            if (cells.Any(c => c.Length > 0))
            {
                records.Add(new CsvRow(recordLine, [.. cells]));
            }
            cells.Clear();
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    if (c == '\n') line++;
                    cell.Append(c);
                }
            }
            else if (c == '"' && cell.ToString().Trim().Length == 0)
            {
                quoted = true;
                cellWasQuoted = true;
                cell.Clear();
            }
            else if (c == delimiter)
            {
                EndCell();
            }
            else if (c == '\n')
            {
                EndRecord();
                line++;
                recordLine = line;
            }
            else if (c != '\r')
            {
                cell.Append(c);
            }
        }

        if (quoted)
        {
            throw new FormatException($"Line {recordLine}: a quoted field is not closed.");
        }
        EndRecord();

        if (records.Count == 0)
        {
            return new CsvTable([], [], delimiter);
        }

        var header = records[0].Cells.Select(h => h.Trim()).ToList();
        return new CsvTable(header, records.Skip(1).ToList(), delimiter);
    }
}

/// <summary>One data row: the line it starts on (1-based, the header is line 1) and its cells.</summary>
public sealed record CsvRow(int Line, IReadOnlyList<string> Cells)
{
    /// <summary>The cell at <paramref name="index"/>, or empty when the row is shorter.</summary>
    public string this[int index] => index < Cells.Count ? Cells[index] : string.Empty;
}
