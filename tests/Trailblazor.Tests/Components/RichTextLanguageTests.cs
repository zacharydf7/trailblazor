namespace Trailblazor.Tests.Components;

public class RichTextLanguageTests
{
    private static readonly string Corpus = Path.Combine(AppContext.BaseDirectory, "RichTextCorpus");

    private static readonly RichTextSchema Spoken = new() { Language = true };

    public static TheoryData<string> LanguageSamples => new(Directory.GetFiles(Corpus, "*.language.expected.html")
        .Select(path => Path.GetFileName(path)[..^".language.expected.html".Length])
        .Order());

    [Theory, MemberData(nameof(LanguageSamples))]
    public void Parse_ShouldReadTheExpectedLanguages_WhenGivenACorpusSampleWithLanguageKept(string sample)
    {
        var html = File.ReadAllText(Path.Combine(Corpus, $"{sample}.html"));
        var expected = File.ReadAllText(Path.Combine(Corpus, $"{sample}.language.expected.html"))
            .TrimEnd('\r', '\n');

        Assert.Equal(expected, RichTextDocument.Parse(html, Spoken).ToHtml());
    }

    [Theory]
    [InlineData("<p lang=AR>a</p>", "<p lang=\"ar\">a</p>")]
    // xml:lang counts only where lang is missing.
    [InlineData("<p xml:lang=fr>a</p><p XML:LANG=fr lang=de>b</p>", "<p lang=\"fr\">a</p><p lang=\"de\">b</p>")]
    // A block takes the language of a block around it, but not the body's, which is the source document's own.
    [InlineData("<body lang=en><div lang=he><h1>a</h1><blockquote><p>b</p></blockquote></div><p>c</p><p></p></body>",
        "<h1 lang=\"he\">a</h1><blockquote><p lang=\"he\">b</p></blockquote><p>c</p><p><br></p>")]
    // An empty or malformed lang hides the language around it.
    [InlineData("<div lang=he><p lang=\"\">a</p><p lang=en_US>b</p><p lang=\"en-\">c</p></div>",
        "<p>a</p><p>b</p><p>c</p>")]
    // A paragraph takes the language all its letters are in, else its block's.
    [InlineData("<p><i lang=ja>a</i> 2 <b lang=ja>b</b></p>", "<p lang=\"ja\"><em>a</em> 2 <strong>b</strong></p>")]
    [InlineData("<p lang=en>a <span lang=fr>b</span></p>", "<p lang=\"en\">a b</p>")]
    [InlineData("<p>a <span lang=fr>b</span></p>", "<p>a b</p>")]
    [InlineData("<div lang=fr><p><span lang=en>a</span></p></div>", "<p lang=\"en\">a</p>")]
    // An empty paragraph takes its block's.
    [InlineData("<p lang=fr><br></p><p lang=de></p><p>a</p>",
        "<p lang=\"fr\"><br></p><p lang=\"de\"><br></p><p>a</p>")]
    // A language around the paragraph, inside the body, counts as one around its letters.
    [InlineData("<span lang=nl><p>a</p></span>", "<p lang=\"nl\">a</p>")]
    // Formatting a browser opens again in the next paragraph keeps its language there.
    [InlineData("<p><b lang=nl>a</p><p>b</p>",
        "<p lang=\"nl\"><strong>a</strong></p><p lang=\"nl\"><strong>b</strong></p>")]
    // What a browser moves out of a table takes the language of the table's parent, not the table's.
    [InlineData("<div lang=it><table lang=fr>Avant<p>x</p><b>Gras</b><tr><td>c</td></tr></table></div>",
        "<p lang=\"it\">Avant</p><p lang=\"it\">x</p><p lang=\"it\"><strong>Gras</strong></p><p lang=\"fr\">c</p>")]
    [InlineData("<table lang=fr><tbody lang=de>Avant<tr lang=nl><td>c</td></tr></tbody></table>",
        "<p>Avant</p><p lang=\"nl\">c</p>")]
    // A list item doesn't keep a language of its own.
    [InlineData("<ul lang=fr><li>a</li></ul><ol><li lang=fr>b</li></ol>", "<ul><li>a</li></ul><ol><li>b</li></ol>")]
    [InlineData("<p data-tb-block=\"callout\" lang=\"fr\">a</p>", "<p data-tb-block=\"callout\" lang=\"fr\">a</p>")]
    public void Parse_ShouldReadEachParagraphsLanguage_WhenTheSchemaKeepsLanguage(string html, string expected)
    {
        Assert.Equal(expected, RichTextDocument.Parse(html, Spoken with { CustomBlocks = ["callout"] }).ToHtml());
    }

    [Fact]
    public void Parse_ShouldLeaveEveryParagraphWithoutALanguage_WhenTheSchemaDoesNotKeepLanguage()
    {
        var document = RichTextDocument.Parse("<h1 lang=fr>a</h1><p><span lang=ar>b</span></p>");

        Assert.All(document.Paragraphs, paragraph => Assert.Null(paragraph.Language));
        Assert.Equal("<h1>a</h1><p>b</p>", document.ToHtml());
    }

    [Fact]
    public void Parse_ShouldNotGiveACellALanguage_WhenTheSchemaAllowsTables()
    {
        var html = RichTextDocument.Parse("<table lang=fr><tr><td lang=fr><p lang=fr>a</p></td></tr></table>",
            Spoken with { Blocks = RichTextBlocks.Tables }).ToHtml();

        Assert.Equal("<table><tbody><tr><td>a</td></tr></tbody></table>", html);
    }

    [Fact]
    public void Language_ShouldRoundTrip_WhenWrittenAndReadAgain()
    {
        var document = new RichTextDocument([
            new([new("Lettre")], RichTextParagraphKind.Heading1) { Language = "fr" },
            new([new("عنوان")], RichTextParagraphKind.Quote)
            {
                Direction = RichTextDirection.RightToLeft, Language = "ar",
            },
            new([new("Body")]),
            new([new("Hinweis")], "callout") { Language = "de-CH" },
        ]);

        var html = document.ToHtml();
        var read = RichTextDocument.Parse(html, Spoken with { Direction = true, CustomBlocks = ["callout"] });

        Assert.Equal("<h1 lang=\"fr\">Lettre</h1><blockquote><p dir=\"rtl\" lang=\"ar\">عنوان</p></blockquote>"
            + "<p>Body</p><p data-tb-block=\"callout\" lang=\"de-CH\">Hinweis</p>", html);
        Assert.Equal(document.Paragraphs.Select(each => (each.Kind, each.Direction, each.Language)),
            read.Paragraphs.Select(each => (each.Kind, each.Direction, each.Language)));
    }

    [Theory]
    [InlineData("ar", "ar")]
    [InlineData(" AR-sa ", "ar-SA")]
    [InlineData("ZH-HANT-TW", "zh-Hant-TW")]
    [InlineData("sr-latn", "sr-Latn")]
    [InlineData("es-419", "es-419")]
    [InlineData("de-CH-1996", "de-CH-1996")]
    [InlineData("en-US-x-Twain", "en-US-x-twain")]
    [InlineData("X-Klingon", "x-klingon")]
    [InlineData("haw", "haw")]
    public void Language_ShouldKeepTheTagInItsUsualCase_WhenGivenAWellFormedTag(string tag, string expected)
    {
        Assert.Equal(expected, new RichTextParagraph([]) { Language = tag }.Language);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("e")]
    [InlineData("x")]
    [InlineData("en_US")]
    [InlineData("en-")]
    [InlineData("-en")]
    [InlineData("en--US")]
    [InlineData("toolonglanguage")]
    [InlineData("en-toolongpart")]
    [InlineData("12")]
    [InlineData("é")]
    [InlineData("Ka")]
    public void Language_ShouldThrow_WhenGivenAMalformedTag(string tag)
    {
        Assert.Throws<ArgumentException>(() => new RichTextParagraph([]) { Language = tag });
    }

    [Fact]
    public void Language_ShouldThrow_WhenGivenToAKindThatCannotHaveOne()
    {
        Assert.Throws<ArgumentException>(() =>
            new RichTextParagraph([new("a")], RichTextParagraphKind.BulletedItem) { Language = "fr" });
        Assert.Throws<ArgumentException>(() =>
            new RichTextParagraph([new("a")], new RichTextTableCell(0, 0)) { Language = "fr" });
        // No language is every paragraph's, so any kind takes it.
        Assert.Null(new RichTextParagraph([], RichTextParagraphKind.Rule) { Language = null }.Language);
    }

    [Fact]
    public void WithRuns_ShouldKeepTheLanguage_WhenGivenOtherRuns()
    {
        var heading = new RichTextParagraph([new("Old")], RichTextParagraphKind.Heading2) { Language = "fr" };
        var block = new RichTextParagraph([new("Old")], "callout") { Language = "de" };

        Assert.Equal("fr", heading.WithRuns([new("New")]).Language);
        Assert.Equal("de", block.WithRuns([new("New")]).Language);
    }

    [Fact]
    public void IsEmpty_ShouldBeFalse_WhenTheOnlyParagraphIsEmptyButHasALanguage()
    {
        var spoken = new RichTextDocument([new([]) { Language = "ar" }]);

        Assert.False(spoken.IsEmpty);
        Assert.Equal("<p lang=\"ar\"><br></p>", spoken.ToHtml());
    }

    [Fact]
    public void ToMarkdown_ShouldLeaveOutTheLanguage_WhenCalled() =>
        Assert.Equal("# Titre\n\nنص", RichTextDocument.Parse("<h1 lang=fr>Titre</h1><p lang=ar>نص</p>", Spoken)
            .ToMarkdown());

    [Fact]
    public void RichTextSchema_ShouldDifferByLanguage_WhenComparedByValue()
    {
        Assert.NotEqual(new RichTextSchema(), new RichTextSchema { Language = true });
        Assert.NotEqual(new RichTextSchema { Direction = true }, new RichTextSchema { Language = true });
        Assert.Equal(new RichTextSchema { Language = true }, new RichTextSchema { Language = true });
        Assert.Equal(new RichTextSchema { Language = true }.GetHashCode(),
            new RichTextSchema { Language = true }.GetHashCode());
    }
}
