namespace Trailblazor.Tests.Components;

public class RichTextCanonicalTests
{
    private static readonly RichTextSchema Schema = new()
    {
        Blocks = RichTextSchema.Default.Blocks | RichTextBlocks.Tables | RichTextBlocks.Images
            | RichTextBlocks.PageBreaks | RichTextBlocks.CodeBlocks,
        ImageSchemes = ["https"], Mentions = true, Alignment = true,
    };

    // Canonical already, with a link whose address holds what looks like the ends of its paragraph and the paragraph
    // around it, then the start of the next one.
    private static readonly RichTextCanonical Before = RichTextCanonical.Read("<h1>Title</h1>"
        + "<p>One <strong>bold</strong> <a href=\"https://example.com/</p></p></p><p>\">link</a></p><p><br></p>"
        + "<ul><li>a<ul><li>b</li></ul></li><li>c</li></ul><p>Two</p><blockquote><p>q1</p><p>q2</p></blockquote>"
        + "<p>Three</p><table><thead><tr><th>h</th></tr></thead><tbody><tr><td>cell</td></tr></tbody></table>"
        + "<p>Four</p><hr><p>Five</p><ol><li>n</li></ol><p data-tb-align=\"center\">Six</p>"
        + "<p>Ask <span data-mention=\"ada\" data-trigger=\"@\">@Ada</span></p><img src=\"https://example.com/a.png\" "
        + "alt=\"A\"><hr data-tb-break=\"page\"><p>Seven</p><pre><code>a\n  b</code></pre><h2>End</h2>", Schema);

    [Theory]
    [InlineData("<p>Two</p>", "<p>Twoo</p>")]
    [InlineData("<p>Two</p>", "<p>T</p><p>wo</p>")]
    [InlineData("<p>Two</p>", "")]
    [InlineData("<p>Two</p>", " ")]
    [InlineData("<p>Two</p>", "<p><br></p>")]
    [InlineData("<p>Two</p>", "<p><b>Tw</b>o</p>")]
    [InlineData("<p>Two</p>", "<ul><li>Two</li></ul>")]
    [InlineData("<p>Three</p>", "<blockquote><p>Three</p></blockquote>")]
    [InlineData("<p>Four</p><hr><p>Five</p>", "<p>FourFive</p>")]
    [InlineData("<p>Five</p>", "<p>Five</p><p><br></p>")]
    [InlineData("<h1>Title</h1>", "<h1>Titles</h1>")]
    [InlineData("<h2>End</h2>", "<h2>Ends</h2>")]
    [InlineData("<h2>End</h2>", "<p><br></p>")]
    [InlineData(">link</a>", ">links</a>")]
    [InlineData("<td>cell</td>", "<td>cells</td>")]
    [InlineData("<td>cell</td>", "<td>cell</td><td>more</td>")]
    [InlineData("<li>c</li>", "<li>c</li><li>d</li>")]
    [InlineData("<p data-tb-align=\"center\">Six</p>", "<p>Six</p>")]
    [InlineData("<p>Two</p>", "<p><b>Two</p>")]
    [InlineData("<p>Two</p>", "<p>Two</b></p>")]
    [InlineData("<p>Two</p>", "<p><b>Two</i></p>")]
    [InlineData("<p>Two</p>", "<p title='</p><p>'>Two</p>")]
    [InlineData("<p>Two</p>", "<p>Two<plaintext></plaintext></p>")]
    [InlineData("<p>Two</p>", "<p x\"></p><b>\">Two</p>")]
    [InlineData("<p>Two</p>", "<p =\"><b>\">Two</p>")]
    [InlineData("<p>Two</p>", "<p a=\"x\"=\"y><b>\">Two</p>")]
    [InlineData("<p>Two</p>", "<p>Two<!--x></!--x></p>")]
    [InlineData("<p>Two</p>", "<p>Two <span data-mention=\"bo\" data-trigger=\"@\">@Bo</span></p>")]
    [InlineData("<p>Ask <span data-mention=\"ada\" data-trigger=\"@\">@Ada</span></p>", "<p>Ask</p>")]
    [InlineData("<p>Seven</p>", "<p>Seven</p><img src=\"https://example.com/b.png\" alt=\"B\">")]
    [InlineData("<hr data-tb-break=\"page\">", "")]
    [InlineData("<pre><code>a\n  b</code></pre>", "<pre><code>a\n  b\n\n</code></pre>")]
    [InlineData("<pre><code>a\n  b</code></pre>", "<p>a</p><p>b</p>")]
    public void Of_ShouldGiveWhatParsingTheWholeValueGives_WhenPartOfACanonicalValueIsEdited(string part,
        string replacement)
    {
        var edited = Before.Html.Replace(part, replacement, StringComparison.Ordinal);
        Assert.NotEqual(Before.Html, edited);

        AssertReadWhole(edited, RichTextCanonical.Of(edited, Before, Schema));
    }

    // The only text is between two empty paragraphs, so the edited value has none.
    [Theory]
    [InlineData("<p>Two</p>", "<p> </p>")]
    [InlineData("<p>Two</p>", "<p><br></p>")]
    public void Of_ShouldReadWhetherTheValueIsEmptyAsParsingDoes_WhenOnlyBlankParagraphsAreLeft(string part,
        string replacement)
    {
        var before = RichTextCanonical.Read($"<p><br></p>{part}<p><br></p>", Schema);
        var edited = before.Html.Replace(part, replacement, StringComparison.Ordinal);

        AssertReadWhole(edited, RichTextCanonical.Of(edited, before, Schema));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<p>Something else</p>")]
    public void Of_ShouldParseTheWholeValue_WhenItSharesNoParagraphWithTheValueBefore(string? before)
    {
        const string Html = "<p><b>New</b></p><p>value</p>";

        var canonical = RichTextCanonical.Of(Html, before is null ? null : RichTextCanonical.Read(before, Schema),
            Schema);

        Assert.Equal("<p><strong>New</strong></p><p>value</p>", canonical.Html);
    }

    // A bold that isn't closed in its paragraph runs on into the next one, so the whole value is read.
    [Fact]
    public void Of_ShouldParseTheWholeValue_WhenTheChangedPartLeavesAnElementOpen()
    {
        const string Html = "<p>A</p><p><b>B</p><p>C</p>";

        AssertReadWhole(Html, RichTextCanonical.Of(Html, RichTextCanonical.Read("<p>A</p><p>B</p><p>C</p>", Schema),
            Schema));
    }

    [Fact]
    public void Of_ShouldGiveAnEmptyValue_WhenOnlyAnEmptyParagraphIsLeft()
    {
        var canonical = RichTextCanonical.Of("<p><br></p>", RichTextCanonical.Read("<p><br></p><p>A</p>", Schema),
            Schema);

        Assert.Equal("", canonical.Html);
        Assert.True(canonical.Document.IsEmpty);
    }

    [Fact]
    public void Of_ShouldGiveTheValueBefore_WhenNothingChanged()
    {
        Assert.Equal(Before.Html, RichTextCanonical.Of(Before.Html, Before, Schema).Html);
    }

    // The value before is taken as canonical, so the paragraphs it shares with the new one aren't read again.
    [Fact]
    public void Of_ShouldReadOnlyTheParagraphsBetweenTheUnchangedOnes_WhenItSharesParagraphsWithTheValueBefore()
    {
        const string Kept = "<p><b>kept as it is</b></p>";
        var before = new RichTextCanonical($"{Kept}<p>middle</p>{Kept}",
            RichTextDocument.Parse($"{Kept}<p>middle</p>{Kept}", Schema));

        var canonical = RichTextCanonical.Of($"{Kept}<p><i>middle</i></p>{Kept}", before, Schema);

        Assert.Equal($"{Kept}<p><em>middle</em></p>{Kept}", canonical.Html);
    }

    // A paragraph that isn't canonical is kept as it is only where the read stays partial, so a canonical value with
    // every kind of block, and a link address that holds "<" and ">", must keep it.
    [Fact]
    public void Of_ShouldReadOnlyTheChangedPart_WhenTheValueBeforeHasEveryKindOfBlock()
    {
        const string Kept = "<p><b>kept as it is</b></p>";
        var before = new RichTextCanonical(Kept + Before.Html, RichTextDocument.Parse(Kept + Before.Html, Schema));
        var edited = before.Html.Replace("<p>Seven</p>", "<p>Sevens</p>", StringComparison.Ordinal);

        Assert.StartsWith(Kept, RichTextCanonical.Of(edited, before, Schema).Html, StringComparison.Ordinal);
    }

    // The editor's count, its check for an empty value and its mentions come from the document, as they did from
    // parsing the value again with the editor's schema.
    private static void AssertReadWhole(string html, RichTextCanonical canonical)
    {
        var parsed = RichTextDocument.Parse(canonical.Html, Schema);
        Assert.Equal(RichTextDocument.Parse(html, Schema).ToHtml(), canonical.Html);
        Assert.Equal(canonical.Html, canonical.Document.ToHtml());
        Assert.Equal(Count(parsed), Count(canonical.Document));
        Assert.Equal(parsed.Mentions, canonical.Document.Mentions);
        Assert.Equal(string.IsNullOrWhiteSpace(parsed.ToPlainText()),
            string.IsNullOrWhiteSpace(canonical.Document.ToPlainText()));
        Assert.Equal(parsed.Paragraphs.Count, canonical.Document.Paragraphs.Count);
    }

    private static int Count(RichTextDocument document) =>
        document.Paragraphs.Sum(paragraph => paragraph.Text.Count(c => c != '\n'));
}
