using System.Text;
using System.Text.RegularExpressions;

namespace Trailblazor.Docs.Examples;

// The catalog's markup. Inline, text between backticks is code, and [text](path) links to another page, such as
// [text field](components/text-field). By line, a blank line ends a block, lines that start with "- " are a bullet
// list, lines that start with "|" are a table whose first row heads it, and other lines are a paragraph.
public static partial class CatalogMarkup
{
    [GeneratedRegex(@"`(?<code>[^`]*)`|\[(?<link>[^\]]+)\]\((?<path>[^)\s]+)\)")]
    public static partial Regex Pattern();

    public static IReadOnlyList<CatalogBlock> Blocks(string text)
    {
        var blocks = new List<CatalogBlock>();
        var lines = new List<string>();
        var kind = LineKind.Blank;
        foreach (var line in text.Split('\n'))
        {
            var next = KindOf(line);
            if (next != kind)
            {
                AddBlock(blocks, kind, lines);
                (kind, lines) = (next, []);
            }

            lines.Add(line);
        }

        AddBlock(blocks, kind, lines);
        return blocks;
    }

    // The blocks a reader needs before a demo: the first one, and the list or table it leads into.
    public static int LeadCount(IReadOnlyList<CatalogBlock> blocks) =>
        blocks is [CatalogParagraph paragraph, _, ..] && paragraph.Text.EndsWith(':') ? 2 : 1;

    private enum LineKind
    {
        Blank,
        Text,
        Item,
        Row,
    }

    private static LineKind KindOf(string line) => string.IsNullOrWhiteSpace(line) ? LineKind.Blank
        : line.StartsWith("- ", StringComparison.Ordinal) ? LineKind.Item
        : line.StartsWith('|') ? LineKind.Row
        : LineKind.Text;

    private static void AddBlock(List<CatalogBlock> blocks, LineKind kind, List<string> lines)
    {
        switch (kind)
        {
            case LineKind.Text:
                blocks.Add(new CatalogParagraph(string.Join(' ', lines)));
                break;
            case LineKind.Item:
                blocks.Add(new CatalogList([.. lines.Select(line => line[2..])]));
                break;
            case LineKind.Row:
                blocks.Add(new CatalogTable([.. lines.Select(Cells)]));
                break;
        }
    }

    // A pipe inside backticks is code, not a cell's edge.
    private static IReadOnlyList<string> Cells(string row)
    {
        row = row.Trim()[1..];
        row = row.EndsWith('|') ? row[..^1] : row;
        var cells = new List<string>();
        var cell = new StringBuilder();
        var inCode = false;
        foreach (var character in row)
        {
            inCode ^= character == '`';
            if (character == '|' && !inCode)
            {
                cells.Add(cell.ToString().Trim());
                cell.Clear();
            }
            else
            {
                cell.Append(character);
            }
        }

        cells.Add(cell.ToString().Trim());
        return cells;
    }
}

// A block of catalog text. Texts are its paragraph, its list's items or its table's cells, each read as a unit.
public abstract record CatalogBlock
{
    public abstract IReadOnlyList<string> Texts { get; }
}

public sealed record CatalogParagraph(string Text) : CatalogBlock
{
    public override IReadOnlyList<string> Texts => [Text];
}

public sealed record CatalogList(IReadOnlyList<string> Items) : CatalogBlock
{
    public override IReadOnlyList<string> Texts => Items;
}

// The first row heads the table.
public sealed record CatalogTable(IReadOnlyList<IReadOnlyList<string>> Rows) : CatalogBlock
{
    public override IReadOnlyList<string> Texts => [.. Rows.SelectMany(row => row)];
}
