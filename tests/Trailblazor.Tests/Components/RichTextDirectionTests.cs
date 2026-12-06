namespace Trailblazor.Tests.Components;

public class RichTextDirectionTests
{
    private static readonly string Corpus = Path.Combine(AppContext.BaseDirectory, "RichTextCorpus");

    private static readonly RichTextSchema Directed = new()
    {
        Blocks = RichTextSchema.Default.Blocks | RichTextBlocks.PageBreaks, Alignment = true, Direction = true,
    };

    public static TheoryData<string> DirectionSamples => new(Directory.GetFiles(Corpus, "*.direction.expected.html")
        .Select(path => Path.GetFileName(path)[..^".direction.expected.html".Length])
        .Order());

    [Theory, MemberData(nameof(DirectionSamples))]
    public void Parse_ShouldReadTheExpectedDirections_WhenGivenACorpusSampleWithDirectionKept(string sample)
    {
        var html = File.ReadAllText(Path.Combine(Corpus, $"{sample}.html"));
        var expected = File.ReadAllText(Path.Combine(Corpus, $"{sample}.direction.expected.html"))
            .TrimEnd('\r', '\n');

        Assert.Equal(expected, RichTextDocument.Parse(html, Directed).ToHtml());
    }

    [Theory]
    // Each paragraph is the Arabic one aligned right in its source, the one aligned left, and the English date
    // aligned right.
    [InlineData("word-layout")]
    [InlineData("google-docs-layout")]
    public void Parse_ShouldKeepEachRightToLeftParagraphOnItsSourceSide_WhenShownInALeftToRightPage(string sample)
    {
        var html = File.ReadAllText(Path.Combine(Corpus, $"{sample}.html"));

        var paragraphs = RichTextDocument.Parse(html, Directed).Paragraphs;

        Assert.Equal(["right", "left", "right"],
            new[] { "ملاحظات", "نهاية", "June 2026" }.Select(text => SideInALeftToRightPage(
                paragraphs.Single(paragraph => paragraph.Text == text))));
    }

    [Theory]
    [InlineData("<p dir=rtl>a</p><p dir=LTR>b</p>", "<p dir=\"rtl\">a</p><p dir=\"ltr\">b</p>")]
    [InlineData("<p style=\"direction: RTL !important\">a</p>", "<p dir=\"rtl\">a</p>")]
    // The direction style comes before dir, as in a browser.
    [InlineData("<p dir=rtl style=\"direction:ltr\">a</p>", "<p dir=\"ltr\">a</p>")]
    // A block takes the direction of the block it's in, and dir="auto" leaves the paragraph to its first letter.
    [InlineData("<div dir=rtl><h2>a</h2><blockquote><p>b</p></blockquote><p dir=auto>c</p></div>",
        "<h2 dir=\"rtl\">a</h2><blockquote><p dir=\"rtl\">b</p></blockquote><p>c</p>")]
    // A value that isn't a direction leaves the one around it.
    [InlineData("<div dir=rtl><p dir=sideways>a</p></div><p dir=up>b</p>", "<p dir=\"rtl\">a</p><p>b</p>")]
    // Left and right are read by the paragraph's own direction, which is now kept, so each stays on its side.
    [InlineData("<p dir=rtl style=\"text-align:left\">a</p><p dir=rtl align=right>b</p>",
        "<p data-tb-align=\"end\" dir=\"rtl\">a</p><p dir=\"rtl\">b</p>")]
    // A left or right from the block around it stays on its side in a paragraph that runs the other way.
    [InlineData("<div style=\"text-align:right\"><p dir=rtl>a</p></div>", "<p dir=\"rtl\">a</p>")]
    [InlineData("<div dir=rtl style=\"text-align:left\"><p dir=ltr>a</p></div>", "<p dir=\"ltr\">a</p>")]
    [InlineData("<div style=\"text-align:end\"><p dir=rtl>a</p></div>", "<p data-tb-align=\"end\" dir=\"rtl\">a</p>")]
    // A list item doesn't keep a direction of its own.
    [InlineData("<ul><li dir=rtl>a</li></ul>", "<ul><li>a</li></ul>")]
    [InlineData("<p data-tb-block=\"callout\" dir=\"rtl\">a</p>", "<p data-tb-block=\"callout\" dir=\"rtl\">a</p>")]
    public void Parse_ShouldReadEachParagraphsDirection_WhenTheSchemaKeepsDirection(string html, string expected)
    {
        var schema = Directed with { CustomBlocks = ["callout"] };

        Assert.Equal(expected, RichTextDocument.Parse(html, schema).ToHtml());
    }

    [Theory]
    // A paragraph without a direction is shown with dir="auto", so left and right follow its first letter.
    [InlineData("<div dir=rtl><p dir=auto style=\"text-align:right\">مرحبا</p></div>", "<p>مرحبا</p>")]
    [InlineData("<div dir=rtl><p dir=auto style=\"text-align:right\">Hello</p></div>",
        "<p data-tb-align=\"end\">Hello</p>")]
    [InlineData("<div dir=ltr><p dir=auto style=\"text-align:left\">مرحبا</p></div>",
        "<p data-tb-align=\"end\">مرحبا</p>")]
    [InlineData("<div dir=ltr><p dir=auto align=right>Hello</p></div>", "<p data-tb-align=\"end\">Hello</p>")]
    [InlineData("<p style=\"text-align:right\">٢ مرحبا</p><p align=left>Hello</p>",
        "<p>٢ مرحبا</p><p>Hello</p>")]
    // With no letter, the direction around it decides, as the editor draws it; a right-to-left or left-to-right mark
    // counts as a letter.
    [InlineData("<div dir=rtl><p dir=auto style=\"text-align:left\">2026</p></div>",
        "<p data-tb-align=\"end\">2026</p>")]
    [InlineData("<div dir=ltr><p dir=auto style=\"text-align:left\">&#x200F;2026</p></div>",
        "<p data-tb-align=\"end\">\u200F2026</p>")]
    [InlineData("<div dir=rtl><p dir=auto style=\"text-align:left\">&#x200E;١٢</p></div>", "<p>\u200E١٢</p>")]
    // An alignment that isn't a side stays as it is.
    [InlineData("<div dir=ltr><p dir=auto style=\"text-align:end\">مرحبا</p></div>",
        "<p data-tb-align=\"end\">مرحبا</p>")]
    public void Parse_ShouldReadLeftAndRightByTheFirstLetter_WhenAParagraphHasNoDirectionAndDirectionIsKept(
        string html, string expected)
    {
        var document = RichTextDocument.Parse(html, Directed);

        Assert.Equal(expected, document.ToHtml());
        Assert.All(document.Paragraphs, paragraph => Assert.Equal(RichTextDirection.Auto, paragraph.Direction));
    }

    [Theory]
    // Without directions kept, no paragraph is shown with dir="auto", so left and right follow the direction around it.
    [InlineData("<div dir=rtl><p dir=auto style=\"text-align:right\">مرحبا</p></div>", "<p>مرحبا</p>")]
    [InlineData("<div dir=rtl><p dir=auto style=\"text-align:right\">Hello</p></div>", "<p>Hello</p>")]
    [InlineData("<div dir=ltr><p dir=auto style=\"text-align:left\">مرحبا</p></div>", "<p>مرحبا</p>")]
    [InlineData("<div dir=ltr><p dir=auto align=right>Hello</p></div>", "<p data-tb-align=\"end\">Hello</p>")]
    [InlineData("<p style=\"text-align:right\">مرحبا</p>", "<p data-tb-align=\"end\">مرحبا</p>")]
    public void Parse_ShouldReadLeftAndRightByTheDirectionAroundIt_WhenDirectionIsNotKept(string html, string expected)
    {
        Assert.Equal(expected, RichTextDocument.Parse(html, Directed with { Direction = false }).ToHtml());
    }

    [Fact]
    public void Parse_ShouldNotGiveACellADirection_WhenTheSchemaAllowsTables()
    {
        var schema = Directed with { Blocks = RichTextBlocks.Tables };

        var html = RichTextDocument.Parse("<table dir=rtl><tr><td dir=rtl><p dir=rtl>a</p></td></tr></table>", schema)
            .ToHtml();

        Assert.Equal("<table><tbody><tr><td>a</td></tr></tbody></table>", html);
    }

    [Fact]
    public void Parse_ShouldLeaveEveryParagraphAuto_WhenTheSchemaDoesNotKeepDirection()
    {
        var document = RichTextDocument.Parse("<h1 dir=rtl>a</h1><p style=\"direction:ltr\">b</p>",
            Directed with { Direction = false });

        Assert.All(document.Paragraphs, paragraph => Assert.Equal(RichTextDirection.Auto, paragraph.Direction));
        Assert.Equal("<h1>a</h1><p>b</p>", document.ToHtml());
    }

    [Fact]
    public void Direction_ShouldRoundTrip_WhenWrittenAndReadAgain()
    {
        var document = new RichTextDocument([
            new([new("Letter")], RichTextParagraphKind.Heading1) { Direction = RichTextDirection.LeftToRight },
            new([new("عنوان")], RichTextParagraphKind.Quote)
            {
                Alignment = RichTextAlignment.End, Direction = RichTextDirection.RightToLeft,
            },
            new([new("Body")]),
            new([new("ملاحظة")], "callout") { Direction = RichTextDirection.RightToLeft },
        ]);

        var html = document.ToHtml();
        var read = RichTextDocument.Parse(html, Directed with { CustomBlocks = ["callout"] });

        Assert.Equal("<h1 dir=\"ltr\">Letter</h1><blockquote><p data-tb-align=\"end\" dir=\"rtl\">عنوان</p>"
            + "</blockquote><p>Body</p><p data-tb-block=\"callout\" dir=\"rtl\">ملاحظة</p>", html);
        Assert.Equal(document.Paragraphs.Select(each => (each.Kind, each.Alignment, each.Direction)),
            read.Paragraphs.Select(each => (each.Kind, each.Alignment, each.Direction)));
    }

    [Fact]
    public void Direction_ShouldThrow_WhenGivenToAKindThatCannotHaveOne()
    {
        Assert.Throws<ArgumentException>(() => new RichTextParagraph([new("a")], RichTextParagraphKind.NumberedItem)
        {
            Direction = RichTextDirection.RightToLeft,
        });
        Assert.Throws<ArgumentException>(() =>
            new RichTextParagraph([new("a")], new RichTextTableCell(0, 0))
            {
                Direction = RichTextDirection.LeftToRight,
            });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new RichTextParagraph([]) { Direction = (RichTextDirection)7 });
        // Auto is every paragraph's direction, so any kind takes it.
        Assert.Equal(RichTextDirection.Auto,
            new RichTextParagraph([], RichTextParagraphKind.Rule) { Direction = RichTextDirection.Auto }.Direction);
    }

    [Fact]
    public void WithRuns_ShouldKeepTheDirection_WhenGivenOtherRuns()
    {
        var heading = new RichTextParagraph([new("Old")], RichTextParagraphKind.Heading2)
        {
            Direction = RichTextDirection.RightToLeft,
        };
        var block = new RichTextParagraph([new("Old")], "callout") { Direction = RichTextDirection.LeftToRight };

        Assert.Equal(RichTextDirection.RightToLeft, heading.WithRuns([new("New")]).Direction);
        Assert.Equal(RichTextDirection.LeftToRight, block.WithRuns([new("New")]).Direction);
    }

    [Fact]
    public void IsEmpty_ShouldBeFalse_WhenTheOnlyParagraphIsEmptyButHasADirection()
    {
        var directed = new RichTextDocument([new([]) { Direction = RichTextDirection.RightToLeft }]);

        Assert.False(directed.IsEmpty);
        Assert.Equal("<p dir=\"rtl\"><br></p>", directed.ToHtml());
    }

    [Fact]
    public void ToMarkdown_ShouldLeaveOutTheDirection_WhenCalled() =>
        Assert.Equal("# Title\n\nنص", RichTextDocument.Parse("<h1 dir=ltr>Title</h1><p dir=rtl>نص</p>", Directed)
            .ToMarkdown());

    [Fact]
    public void RichTextSchema_ShouldDifferByDirection_WhenComparedByValue()
    {
        Assert.NotEqual(new RichTextSchema(), new RichTextSchema { Direction = true });
        Assert.NotEqual(new RichTextSchema { Alignment = true }, new RichTextSchema { Direction = true });
        Assert.Equal(new RichTextSchema { Direction = true }, new RichTextSchema { Direction = true });
        Assert.Equal(new RichTextSchema { Direction = true }.GetHashCode(),
            new RichTextSchema { Direction = true }.GetHashCode());
    }

    // Start is the right edge in right-to-left text, and a paragraph without a direction follows the page.
    private static string SideInALeftToRightPage(RichTextParagraph paragraph) =>
        (paragraph.Alignment, paragraph.Direction == RichTextDirection.RightToLeft) switch
        {
            (RichTextAlignment.Start, false) or (RichTextAlignment.End, true) => "left",
            (RichTextAlignment.End, false) or (RichTextAlignment.Start, true) => "right",
            _ => "center",
        };
}
