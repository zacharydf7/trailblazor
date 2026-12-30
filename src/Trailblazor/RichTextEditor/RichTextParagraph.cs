using System.Text;

namespace Trailblazor;

/// <summary>A paragraph of a <see cref="RichTextDocument"/>: what kind of block it is, and either its text as runs,
/// each with one set of formats, or the image it shows. A table cell is a paragraph too.</summary>
public sealed class RichTextParagraph
{
    /// <summary>Creates a paragraph from its runs. Empty runs are dropped, and neighbors with the same formats, link,
    /// color, marks and language are joined, so the paragraph keeps the fewest runs that say the same thing. A mention
    /// stays a run of its own. A block of code keeps only its runs' text, as one run.</summary>
    /// <param name="runs">The runs, in order. A rule has none.</param>
    /// <param name="kind">What kind of block the paragraph is. An image needs
    /// <see cref="RichTextParagraph(RichTextImage)"/> instead, a table cell
    /// <see cref="RichTextParagraph(IEnumerable{RichTextRun}, RichTextTableCell)"/>, and a block of the app's own
    /// <see cref="RichTextParagraph(IEnumerable{RichTextRun}, string)"/>.</param>
    /// <param name="level">How far a list item is nested, from 0 for the outermost list. Other kinds have level 0.
    /// </param>
    /// <exception cref="ArgumentException">A rule or page break is given runs with text, or the kind is
    /// <see cref="RichTextParagraphKind.Image"/>, <see cref="RichTextParagraphKind.TableCell"/> or
    /// <see cref="RichTextParagraphKind.Block"/>, which need an image, a cell or a name.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The level is negative, or not 0 for a paragraph that isn't a
    /// list item.</exception>
    public RichTextParagraph(IEnumerable<RichTextRun> runs,
        RichTextParagraphKind kind = RichTextParagraphKind.Paragraph, int level = 0)
    {
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        if (kind == RichTextParagraphKind.Image)
        {
            throw new ArgumentException("An image paragraph needs an image.", nameof(kind));
        }

        if (kind == RichTextParagraphKind.TableCell)
        {
            throw new ArgumentException("A table cell needs its place in the table.", nameof(kind));
        }

        if (kind == RichTextParagraphKind.Block)
        {
            throw new ArgumentException("A block of the app's own needs its name.", nameof(kind));
        }

        if (level > 0 && !IsListItem(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "Only a list item can be nested.");
        }

        var joined = Join(kind == RichTextParagraphKind.CodeBlock
            ? [new RichTextRun(string.Concat(runs.Select(run => run.Text)))] : runs, language: null);
        if (kind is RichTextParagraphKind.Rule or RichTextParagraphKind.PageBreak && joined.Count > 0)
        {
            throw new ArgumentException("A rule or a page break has no text.", nameof(runs));
        }

        Runs = joined;
        Text = string.Concat(joined.Select(run => run.Text));
        Kind = kind;
        Level = level;
    }

    // Drops empty runs and a language equal to the paragraph's, and joins neighbors that differ in nothing else.
    private static List<RichTextRun> Join(IEnumerable<RichTextRun> runs, string? language)
    {
        var joined = new List<RichTextRun>();
        var text = new StringBuilder();
        RichTextRun? style = null;
        foreach (var each in runs.Where(run => run.Text.Length > 0))
        {
            var run = each.Language is not null && each.Language == language ? each with { Language = null } : each;
            if (run.Mention is not null)
            {
                Flush();
                joined.Add(run);
                style = null;
                continue;
            }

            if (run.Formats != style?.Formats || run.Link != style?.Link || run.Color != style?.Color
                || run.MarkNames != style?.MarkNames || run.Language != style?.Language)
            {
                Flush();
                style = run;
            }

            text.Append(run.Text);
        }

        Flush();
        return joined;

        void Flush()
        {
            if (style is not null)
            {
                joined.Add(new RichTextRun(text.ToString(), style.Formats, style.Link, style.Color, vetted: true,
                    style.MarkNames) { Language = style.Language });
                text.Clear();
            }
        }
    }

    /// <summary>Creates an image paragraph, of kind <see cref="RichTextParagraphKind.Image"/> with no runs.</summary>
    /// <param name="image">The image it shows.</param>
    public RichTextParagraph(RichTextImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        Runs = [];
        Text = "";
        Kind = RichTextParagraphKind.Image;
        Image = image;
    }

    /// <summary>Creates a table cell, of kind <see cref="RichTextParagraphKind.TableCell"/>. Its runs are joined as in
    /// <see cref="RichTextParagraph(IEnumerable{RichTextRun}, RichTextParagraphKind, int)"/>.</summary>
    /// <param name="runs">The cell's runs, in order. An empty cell has none.</param>
    /// <param name="cell">Where the cell sits in its table.</param>
    public RichTextParagraph(IEnumerable<RichTextRun> runs, RichTextTableCell cell) : this(runs)
    {
        ArgumentNullException.ThrowIfNull(cell);
        Kind = RichTextParagraphKind.TableCell;
        Cell = cell;
    }

    /// <summary>Creates a block of the app's own, of kind <see cref="RichTextParagraphKind.Block"/>. Its runs are
    /// joined as in <see cref="RichTextParagraph(IEnumerable{RichTextRun}, RichTextParagraphKind, int)"/>.</summary>
    /// <param name="runs">The block's runs, in order.</param>
    /// <param name="block">The name of the block's kind, a <see cref="RichTextBlock"/>'s name.</param>
    /// <exception cref="ArgumentException">The name isn't one a <see cref="RichTextBlock"/> can have.</exception>
    public RichTextParagraph(IEnumerable<RichTextRun> runs, string block) : this(runs)
    {
        Block = RichTextBlock.IsName(block) ? block
            : throw new ArgumentException("The name must be one a RichTextBlock can have.", nameof(block));
        Kind = RichTextParagraphKind.Block;
    }

    /// <summary>Creates a paragraph like this one with other runs: the same kind, level, cell, block, alignment,
    /// direction, language and list start. Use it to change a paragraph's text or formats without knowing each kind's
    /// constructor, as in a <see cref="TbRichTextEditor.TransformPaste"/>. An image, which has no runs, is returned as
    /// it is.</summary>
    /// <param name="runs">The new runs, in order.</param>
    /// <exception cref="ArgumentException">The paragraph is a rule, a page break or an image and the runs have text.
    /// </exception>
    public RichTextParagraph WithRuns(IEnumerable<RichTextRun> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        if (Image is not null)
        {
            return runs.All(run => run.Text.Length == 0) ? this
                : throw new ArgumentException("An image has no text.", nameof(runs));
        }

        return Copy(runs, Language);
    }

    internal RichTextParagraph Copy(IEnumerable<RichTextRun> runs, string? language) =>
        Cell is not null ? new(runs, Cell) { Language = language }
        : Block is not null ? new(runs, Block) { Alignment = Alignment, Direction = Direction, Language = language }
        : new(runs, Kind, Level)
        {
            Alignment = Alignment, Direction = Direction, Language = language, ListStart = ListStart,
        };

    /// <summary>The runs, in order. An empty paragraph has none.</summary>
    public IReadOnlyList<RichTextRun> Runs { get; private set; }

    /// <summary>The paragraph's text without formats. A <c>'\n'</c> in it is a line break.</summary>
    public string Text { get; }

    /// <summary>What kind of block the paragraph is.</summary>
    public RichTextParagraphKind Kind { get; }

    /// <summary>How far a list item is nested, from 0 for the outermost list; 0 for every other kind.</summary>
    public int Level { get; }

    /// <summary>The image an image paragraph shows; null for every other kind.</summary>
    public RichTextImage? Image { get; }

    /// <summary>Where a table cell sits in its table; null for every other kind.</summary>
    public RichTextTableCell? Cell { get; }

    /// <summary>The name of the kind of a block of the app's own, a <see cref="RichTextBlock"/>'s name; null for
    /// every other kind.</summary>
    public string? Block { get; }

    /// <summary>How the paragraph's lines line up. Only a plain paragraph, a heading, a quote paragraph and a block of
    /// the app's own can be aligned; every other kind is <see cref="RichTextAlignment.Start"/>.</summary>
    /// <exception cref="ArgumentException">An alignment other than <see cref="RichTextAlignment.Start"/> is given to a
    /// paragraph of another kind.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The alignment isn't one of <see cref="RichTextAlignment"/>'s.
    /// </exception>
    public RichTextAlignment Alignment
    {
        get;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "There is no such alignment.");
            }

            field = value == RichTextAlignment.Start || CanAlign(Kind) ? value
                : throw new ArgumentException("Only a paragraph, a heading, a quote or a block of the app's own can "
                    + "be aligned.", nameof(value));
        }
    }

    /// <summary>Which way the paragraph's text runs. The kinds that can be aligned can have a direction too; every
    /// other kind is <see cref="RichTextDirection.Auto"/>, following the element it's shown in.</summary>
    /// <exception cref="ArgumentException">A direction other than <see cref="RichTextDirection.Auto"/> is given to a
    /// paragraph that can't be aligned.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The direction isn't one of <see cref="RichTextDirection"/>'s.
    /// </exception>
    public RichTextDirection Direction
    {
        get;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "There is no such direction.");
            }

            field = value == RichTextDirection.Auto || CanAlign(Kind) ? value
                : throw new ArgumentException("Only a paragraph, a heading, a quote or a block of the app's own can "
                    + "have a direction.", nameof(value));
        }
    }

    /// <summary>The language the paragraph's text is in, as a BCP 47 tag such as <c>ar</c> or <c>fr-CA</c>, so a
    /// screen reader reads it in that language; null when it has none of its own and follows the page. Every kind that
    /// holds text can have a language, list items and table cells too; a rule, a page break and an image have none.
    /// A run in another language has its own <see cref="RichTextRun.Language"/>, and a run's language that equals
    /// this one is dropped. The tag's form is checked, not its parts against the registry, and spaces around it are
    /// trimmed. The tag is put in its usual case, with the language in lowercase, a script in title case and a region
    /// in capitals, so <c>AR-SA</c> becomes <c>ar-SA</c>.</summary>
    /// <exception cref="ArgumentException">The tag isn't a well-formed language tag, or a language is given to a
    /// rule, a page break or an image.</exception>
    public string? Language
    {
        get;
        init
        {
            if (value is null)
            {
                field = null;
                return;
            }

            var tag = LanguageTag(value) ?? throw new ArgumentException(
                $"\"{value}\" isn't a well-formed language tag, such as \"ar\" or \"fr-CA\".", nameof(value));
            field = HoldsText(Kind) ? tag
                : throw new ArgumentException("A rule, a page break or an image can't have a language.", nameof(value));
            if (Runs.Any(run => run.Language == tag))
            {
                Runs = Join(Runs, tag);
            }
        }
    }

    /// <summary>The number a numbered list starts at, on the item that starts it, such as 2 for the second step after a
    /// block of code. Null, the default, goes on from the item before it, or starts a list at 1. On an item right after
    /// another one in its list, a number starts a new list, unless it's the number the item would have anyway, which a
    /// <see cref="RichTextDocument"/> leaves out.</summary>
    /// <exception cref="ArgumentException">A number is given to a paragraph that isn't a
    /// <see cref="RichTextParagraphKind.NumberedItem"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The number is negative or over 999,999,999, the most Markdown
    /// can hold.</exception>
    public int? ListStart
    {
        get;
        init
        {
            if (value is < 0 or > MaxListStart)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value,
                    "A list starts at a number from 0 to 999,999,999.");
            }

            field = value is null || Kind == RichTextParagraphKind.NumberedItem ? value
                : throw new ArgumentException("Only a numbered item can start a list at a number.", nameof(value));
        }
    }

    internal const int MaxListStart = 999_999_999;

    // A tag shaped as BCP 47 says, without checking its parts against the registry: a language of two to eight letters,
    // or x for a private-use tag, then parts of one to eight letters or digits, joined by hyphens. It comes back in the
    // usual case, or null when it isn't one. The editor's script reads tags the same way.
    internal static string? LanguageTag(string value)
    {
        var parts = value.Trim().Split('-');
        var first = parts[0];
        var wellFormed = (first.Length is >= 2 and <= 8 && first.All(char.IsAsciiLetter)
                || (first is "x" or "X" && parts.Length > 1))
            && parts.Skip(1).All(part => part.Length is >= 1 and <= 8 && part.All(char.IsAsciiLetterOrDigit));
        if (!wellFormed)
        {
            return null;
        }

        // Everything after a single-letter part, such as x, is lowercase.
        var single = first.Length == 1;
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i].ToLowerInvariant();
            single |= i > 0 && part.Length == 1;
            parts[i] = i == 0 || single ? part
                : part.Length == 2 ? part.ToUpperInvariant()
                : part.Length == 4 && part.All(char.IsAsciiLetter) ? char.ToUpperInvariant(part[0]) + part[1..]
                : part;
        }

        return string.Join('-', parts);
    }

    internal static bool IsListItem(RichTextParagraphKind kind) =>
        kind is RichTextParagraphKind.BulletedItem or RichTextParagraphKind.NumberedItem;

    internal static bool HoldsText(RichTextParagraphKind kind) =>
        kind is not (RichTextParagraphKind.Rule or RichTextParagraphKind.PageBreak or RichTextParagraphKind.Image);

    // A list's markers stay at its start edge, and a table's cells line up by column, so neither is aligned.
    internal static bool CanAlign(RichTextParagraphKind kind) => kind is RichTextParagraphKind.Paragraph
        or RichTextParagraphKind.Heading1 or RichTextParagraphKind.Heading2 or RichTextParagraphKind.Heading3
        or RichTextParagraphKind.Quote or RichTextParagraphKind.Block;
}
