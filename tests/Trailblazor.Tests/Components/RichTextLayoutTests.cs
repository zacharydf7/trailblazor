namespace Trailblazor.Tests.Components;

public class RichTextLayoutTests
{
    private static readonly string Corpus = Path.Combine(AppContext.BaseDirectory, "RichTextCorpus");

    private static readonly RichTextSchema Layout =
        new() { Blocks = RichTextSchema.Default.Blocks | RichTextBlocks.PageBreaks, Alignment = true };

    public static TheoryData<string> LayoutSamples => new(Directory.GetFiles(Corpus, "*.layout.expected.html")
        .Select(path => Path.GetFileName(path)[..^".layout.expected.html".Length])
        .Order());

    [Theory, MemberData(nameof(LayoutSamples))]
    public void Parse_ShouldReadTheExpectedLayout_WhenGivenALayoutCorpusSampleWithAlignmentAndPageBreaks(string sample)
    {
        var html = File.ReadAllText(Path.Combine(Corpus, $"{sample}.html"));
        var expected = File.ReadAllText(Path.Combine(Corpus, $"{sample}.layout.expected.html")).TrimEnd('\r', '\n');

        Assert.Equal(expected, RichTextDocument.Parse(html, Layout).ToHtml());
    }

    [Theory]
    [InlineData("<p data-tb-align=\"center\">a</p>", "<p data-tb-align=\"center\">a</p>")]
    [InlineData("<p DATA-TB-ALIGN=' JUSTIFY '>a</p>", "<p data-tb-align=\"justify\">a</p>")]
    [InlineData("<p style=\"text-align: right !important\">a</p>", "<p data-tb-align=\"end\">a</p>")]
    [InlineData("<p align=center>a</p>", "<p data-tb-align=\"center\">a</p>")]
    [InlineData("<center>a</center>", "<p data-tb-align=\"center\">a</p>")]
    [InlineData("<p style=\"text-align:-webkit-center\">a</p>", "<p data-tb-align=\"center\">a</p>")]
    // Start and left in left-to-right text are the default, written as nothing.
    [InlineData("<p style=\"text-align:start\">a</p><p align=left>b</p>", "<p>a</p><p>b</p>")]
    // data-tb-align comes first, then the style, then the align attribute; the last value a style gives counts.
    [InlineData("<p data-tb-align=\"end\" style=\"text-align:center\" align=justify>a</p>",
        "<p data-tb-align=\"end\">a</p>")]
    [InlineData("<p style=\"text-align:center\" align=justify>a</p>", "<p data-tb-align=\"center\">a</p>")]
    [InlineData("<p style=\"text-align:center;text-align:justify\">a</p>", "<p data-tb-align=\"justify\">a</p>")]
    // A value no browser takes leaves the next way, and an inline element's alignment shows nothing.
    [InlineData("<p style=\"text-align:middle\" align=center>a</p>", "<p data-tb-align=\"center\">a</p>")]
    [InlineData("<p><span style=\"text-align:center\">a</span></p>", "<p>a</p>")]
    // A block takes the alignment of the block it's in, but a table's align attribute places the table instead.
    [InlineData("<div style=\"text-align:center\"><h2>a</h2><blockquote><p>b</p></blockquote></div>",
        "<h2 data-tb-align=\"center\">a</h2><blockquote><p data-tb-align=\"center\">b</p></blockquote>")]
    [InlineData("<div align=center><p style=\"text-align:left\">a</p><p>b</p></div>",
        "<p>a</p><p data-tb-align=\"center\">b</p>")]
    [InlineData("<table align=center><tr><td>a</td></tr></table>", "<p>a</p>")]
    // Left and right follow the text's direction, from dir or the direction style, here or around it.
    [InlineData("<p dir=rtl style=\"text-align:right\">a</p><p dir=RTL align=left>b</p>",
        "<p>a</p><p data-tb-align=\"end\">b</p>")]
    [InlineData("<div style=\"direction:rtl\"><p style=\"text-align:left\">a</p><p dir=ltr align=left>b</p></div>",
        "<p data-tb-align=\"end\">a</p><p>b</p>")]
    [InlineData("<p dir=rtl style=\"direction:ltr;text-align:right\">a</p>", "<p data-tb-align=\"end\">a</p>")]
    // A list item and a table cell aren't aligned, nor is anything in a cell.
    [InlineData("<ul><li style=\"text-align:center\">a</li></ul>", "<ul><li>a</li></ul>")]
    [InlineData("<p data-tb-block=\"callout\" data-tb-align=\"center\">a</p>",
        "<p data-tb-block=\"callout\" data-tb-align=\"center\">a</p>")]
    public void Parse_ShouldReadEachParagraphsAlignment_WhenTheSchemaKeepsAlignment(string html, string expected)
    {
        var schema = Layout with { CustomBlocks = ["callout"] };

        Assert.Equal(expected, RichTextDocument.Parse(html, schema).ToHtml());
    }

    [Fact]
    public void Parse_ShouldNotAlignACell_WhenTheSchemaAllowsTables()
    {
        var schema = Layout with { Blocks = RichTextBlocks.Tables };

        var html = RichTextDocument.Parse("<table><tr><td align=center><p style=\"text-align:end\">a</p></td></tr>"
            + "</table>", schema).ToHtml();

        Assert.Equal("<table><tbody><tr><td>a</td></tr></tbody></table>", html);
    }

    [Fact]
    public void Parse_ShouldLeaveEveryParagraphAtTheStart_WhenTheSchemaDoesNotKeepAlignment() =>
        Assert.Equal("<h1>a</h1><p>b</p>",
            RichTextDocument.Parse("<h1 align=center>a</h1><p data-tb-align=\"end\">b</p>").ToHtml());

    [Theory]
    [InlineData("<p>a</p><hr data-tb-break=\"page\"><p>b</p>")]
    [InlineData("<p>a</p><hr style=\"page-break-before:always;display:none\"><p>b</p>")]
    [InlineData("<p>a</p><hr style=\"break-after: PAGE\"><p>b</p>")]
    [InlineData("<p>a<br clear=all style='mso-special-character:line-break;page-break-before:always'>b</p>")]
    [InlineData("<p>a</p><span><br style=\"break-before:page\"></span><p>b</p>")]
    public void Parse_ShouldReadAPageBreak_WhenTheSchemaAllowsPageBreaks(string html)
    {
        var document = RichTextDocument.Parse(html, Layout);

        Assert.Equal(
            [RichTextParagraphKind.Paragraph, RichTextParagraphKind.PageBreak, RichTextParagraphKind.Paragraph],
            document.Paragraphs.Select(paragraph => paragraph.Kind));
        Assert.Equal("<p>a</p><hr data-tb-break=\"page\"><p>b</p>", document.ToHtml());
    }

    [Theory]
    // Without page breaks, an hr page break is dropped rather than read as a rule, and a br one is a line break.
    [InlineData("<p>a</p><hr data-tb-break=\"page\"><p>b</p>", "<p>a</p><p>b</p>")]
    [InlineData("<p>a<br style=\"page-break-before:always\">b</p>", "<p>a<br>b</p>")]
    // A page-break style that doesn't break the page leaves a rule a rule.
    [InlineData("<p>a</p><hr style=\"page-break-before:auto\"><p>b</p>", "<p>a</p><hr><p>b</p>")]
    public void Parse_ShouldDropAPageBreak_WhenTheSchemaDoesNotAllowPageBreaks(string html, string expected) =>
        Assert.Equal(expected, RichTextDocument.Parse(html).ToHtml());

    [Fact]
    public void Parse_ShouldDropAPageBreakInACell_WhenTheSchemaAllowsTablesAndPageBreaks()
    {
        var schema = new RichTextSchema { Blocks = RichTextBlocks.Tables | RichTextBlocks.PageBreaks };

        var html = RichTextDocument.Parse("<table><tr><td>a<hr data-tb-break=\"page\">b"
            + "<br style=\"break-before:page\">c</td></tr></table>", schema).ToHtml();

        Assert.Equal("<table><tbody><tr><td>a<br>b<br>c</td></tr></tbody></table>", html);
    }

    [Fact]
    public void Alignment_ShouldRoundTrip_WhenWrittenAndReadAgain()
    {
        var document = new RichTextDocument([
            new([new("Title")], RichTextParagraphKind.Heading1) { Alignment = RichTextAlignment.Center },
            new([new("Quote")], RichTextParagraphKind.Quote) { Alignment = RichTextAlignment.End },
            new([], RichTextParagraphKind.PageBreak),
            new([new("Body")]) { Alignment = RichTextAlignment.Justify },
            new([new("Note")], "callout") { Alignment = RichTextAlignment.Center },
        ]);

        var html = document.ToHtml();
        var read = RichTextDocument.Parse(html, Layout with { CustomBlocks = ["callout"] });

        Assert.Equal("<h1 data-tb-align=\"center\">Title</h1>"
            + "<blockquote><p data-tb-align=\"end\">Quote</p></blockquote><hr data-tb-break=\"page\">"
            + "<p data-tb-align=\"justify\">Body</p>"
            + "<p data-tb-block=\"callout\" data-tb-align=\"center\">Note</p>", html);
        Assert.Equal(document.Paragraphs.Select(paragraph => (paragraph.Kind, paragraph.Alignment)),
            read.Paragraphs.Select(paragraph => (paragraph.Kind, paragraph.Alignment)));
    }

    [Fact]
    public void Alignment_ShouldThrow_WhenGivenToAKindThatCannotBeAligned()
    {
        var image = new RichTextImage("https://example.com/a.png", "A");

        Assert.Throws<ArgumentException>(() => new RichTextParagraph([new("a")], RichTextParagraphKind.BulletedItem)
        {
            Alignment = RichTextAlignment.End,
        });
        Assert.Throws<ArgumentException>(() =>
            new RichTextParagraph([], RichTextParagraphKind.PageBreak) { Alignment = RichTextAlignment.Center });
        Assert.Throws<ArgumentException>(() =>
            new RichTextParagraph([new("a")], new RichTextTableCell(0, 0)) { Alignment = RichTextAlignment.Center });
        Assert.Throws<ArgumentException>(() => new RichTextParagraph(image) { Alignment = RichTextAlignment.Center });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new RichTextParagraph([]) { Alignment = (RichTextAlignment)9 });
        // Start is every paragraph's alignment, so any kind takes it.
        Assert.Equal(RichTextAlignment.Start,
            new RichTextParagraph([], RichTextParagraphKind.Rule) { Alignment = RichTextAlignment.Start }.Alignment);
    }

    [Fact]
    public void PageBreak_ShouldThrow_WhenGivenText() =>
        Assert.Throws<ArgumentException>(() => new RichTextParagraph([new("a")], RichTextParagraphKind.PageBreak));

    [Fact]
    public void WithRuns_ShouldKeepTheAlignment_WhenGivenOtherRuns()
    {
        var heading = new RichTextParagraph([new("Old")], RichTextParagraphKind.Heading2)
        {
            Alignment = RichTextAlignment.Center,
        };
        var block = new RichTextParagraph([new("Old")], "callout") { Alignment = RichTextAlignment.End };

        var newHeading = heading.WithRuns([new("New")]);
        var newBlock = block.WithRuns([new("New")]);

        Assert.Equal((RichTextParagraphKind.Heading2, RichTextAlignment.Center, "New"),
            (newHeading.Kind, newHeading.Alignment, newHeading.Text));
        Assert.Equal(("callout", RichTextAlignment.End), (newBlock.Block, newBlock.Alignment));
        Assert.Throws<ArgumentException>(() => new RichTextParagraph([], RichTextParagraphKind.PageBreak)
            .WithRuns([new("x")]));
    }

    [Fact]
    public void IsEmpty_ShouldBeFalse_WhenTheOnlyParagraphIsEmptyButAligned()
    {
        var aligned = new RichTextDocument([new([]) { Alignment = RichTextAlignment.Center }]);

        Assert.False(aligned.IsEmpty);
        Assert.Equal("<p data-tb-align=\"center\"><br></p>", aligned.ToHtml());
    }

    [Fact]
    public void ToMarkdown_ShouldLeaveOutPageBreaksAndAlignment_WhenCalled()
    {
        var document = RichTextDocument.Parse("<h1 data-tb-align=\"center\">Title</h1><hr data-tb-break=\"page\">"
            + "<p data-tb-align=\"end\">Body</p>", Layout);

        Assert.Equal("# Title\n\nBody", document.ToMarkdown());
    }

    [Fact]
    public void RichTextSchema_ShouldDifferByAlignment_WhenComparedByValue()
    {
        Assert.NotEqual(new RichTextSchema(), new RichTextSchema { Alignment = true });
        Assert.Equal(new RichTextSchema { Alignment = true }, new RichTextSchema { Alignment = true });
        Assert.Equal(new RichTextSchema { Alignment = true }.GetHashCode(),
            new RichTextSchema { Alignment = true }.GetHashCode());
    }

    [Fact]
    public void Block_ShouldThrow_WhenNamedLikeAPageBreak() =>
        Assert.Throws<ArgumentException>(() => new RichTextBlock("pagebreak"));
}
