using System.Text;

namespace Trailblazor;

/// <summary>A paragraph of a <see cref="RichTextDocument"/>: what kind of block it is, and either its text as runs,
/// each with one set of formats, or the image it shows. A table cell is a paragraph too.</summary>
public sealed class RichTextParagraph
{
    /// <summary>Creates a paragraph from its runs. Empty runs are dropped, and neighbors with the same formats and
    /// link are joined, so the paragraph keeps the fewest runs that say the same thing. A mention stays a run of its
    /// own.</summary>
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

        var joined = new List<RichTextRun>();
        var text = new StringBuilder();
        RichTextRun? style = null;
        foreach (var run in runs.Where(run => run.Text.Length > 0))
        {
            if (run.Mention is not null)
            {
                Flush();
                joined.Add(run);
                style = null;
                continue;
            }

            if (run.Formats != style?.Formats || run.Link != style?.Link || run.Color != style?.Color
                || run.MarkNames != style?.MarkNames)
            {
                Flush();
                style = run;
            }

            text.Append(run.Text);
        }

        Flush();
        if (kind is RichTextParagraphKind.Rule or RichTextParagraphKind.PageBreak && joined.Count > 0)
        {
            throw new ArgumentException("A rule or a page break has no text.", nameof(runs));
        }

        Runs = joined;
        Text = string.Concat(joined.Select(run => run.Text));
        Kind = kind;
        Level = level;

        void Flush()
        {
            if (style is not null)
            {
                joined.Add(new RichTextRun(text.ToString(), style.Formats, style.Link, style.Color, vetted: true,
                style.MarkNames));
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

    /// <summary>Creates a paragraph like this one with other runs: the same kind, level, cell, block, alignment and
    /// direction. Use it to change a paragraph's text or formats without knowing each kind's constructor, as in a
    /// <see cref="TbRichTextEditor.TransformPaste"/>. An image, which has no runs, is returned as it is.</summary>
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

        return Cell is not null ? new(runs, Cell)
            : Block is not null ? new(runs, Block) { Alignment = Alignment, Direction = Direction }
            : new(runs, Kind, Level) { Alignment = Alignment, Direction = Direction };
    }

    /// <summary>The runs, in order. An empty paragraph has none.</summary>
    public IReadOnlyList<RichTextRun> Runs { get; }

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

    internal static bool IsListItem(RichTextParagraphKind kind) =>
        kind is RichTextParagraphKind.BulletedItem or RichTextParagraphKind.NumberedItem;

    // A list's markers stay at its start edge, and a table's cells line up by column, so neither is aligned.
    internal static bool CanAlign(RichTextParagraphKind kind) => kind is RichTextParagraphKind.Paragraph
        or RichTextParagraphKind.Heading1 or RichTextParagraphKind.Heading2 or RichTextParagraphKind.Heading3
        or RichTextParagraphKind.Quote or RichTextParagraphKind.Block;
}
