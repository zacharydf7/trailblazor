namespace Trailblazor.Tests.Components;

public class RichTextLanguageTests
{
    private static readonly string Corpus = Path.Combine(AppContext.BaseDirectory, "RichTextCorpus");

    private static readonly RichTextSchema Spoken = new() { Language = true };

    // What the corpus samples are read with, as the browser tests' editor keeps them.
    private static readonly RichTextSchema SpokenWithTables =
        Spoken with { Blocks = RichTextSchema.Default.Blocks | RichTextBlocks.Tables };

    public static TheoryData<string> LanguageSamples => new(Directory.GetFiles(Corpus, "*.language.expected.html")
        .Select(path => Path.GetFileName(path)[..^".language.expected.html".Length])
        .Order());

    [Fact]
    public void RichTextLanguage_ShouldKeepTheTagInItsUsualCase_WhenCreated() =>
        Assert.Equal("ar-SA", new RichTextLanguage(" AR-sa ", "Arabic").Tag);

    [Fact]
    public void RichTextLanguage_ShouldThrow_WhenGivenATagThatIsNotWellFormed() =>
        Assert.Throws<ArgumentException>(() => new RichTextLanguage("fr_CA", "French"));

    [Theory, MemberData(nameof(LanguageSamples))]
    public void Parse_ShouldReadTheExpectedLanguages_WhenGivenACorpusSampleWithLanguageKept(string sample)
    {
        var html = File.ReadAllText(Path.Combine(Corpus, $"{sample}.html"));
        var expected = File.ReadAllText(Path.Combine(Corpus, $"{sample}.language.expected.html"))
            .TrimEnd('\r', '\n');

        Assert.Equal(expected, RichTextDocument.Parse(html, SpokenWithTables).ToHtml());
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
    // A paragraph takes its own language or a block's around it, else the one all its letters are in, and text in
    // another keeps its own.
    [InlineData("<p><i lang=ja>a</i> 2 <b lang=ja>b</b></p>", "<p lang=\"ja\"><em>a</em> 2 <strong>b</strong></p>")]
    [InlineData("<p lang=en>a <span lang=fr>b</span></p>", "<p lang=\"en\">a <span lang=\"fr\">b</span></p>")]
    [InlineData("<p>a <span lang=fr>b</span></p>", "<p>a <span lang=\"fr\">b</span></p>")]
    [InlineData("<div lang=fr><p><span lang=en>a</span></p></div>", "<p lang=\"fr\"><span lang=\"en\">a</span></p>")]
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
    // A list item takes its language from the list or item around it, as a paragraph does.
    [InlineData("<ul lang=fr><li>a</li></ul><ol><li lang=fr>b</li></ol>",
        "<ul><li lang=\"fr\">a</li></ul><ol><li lang=\"fr\">b</li></ol>")]
    [InlineData("<p data-tb-block=\"callout\" lang=\"fr\">a</p>", "<p data-tb-block=\"callout\" lang=\"fr\">a</p>")]
    public void Parse_ShouldReadEachParagraphsLanguage_WhenTheSchemaKeepsLanguage(string html, string expected)
    {
        Assert.Equal(expected, RichTextDocument.Parse(html, Spoken with { CustomBlocks = ["callout"] }).ToHtml());
    }

    [Fact]
    public void Parse_ShouldLeaveEveryParagraphAndRunWithoutALanguage_WhenTheSchemaDoesNotKeepLanguage()
    {
        var document = RichTextDocument.Parse("<h1 lang=fr>a</h1><p><span lang=ar>b</span></p><p lang=en>c "
            + "<span lang=ar>d</span></p><ul lang=fr><li>e</li></ul><table><tr><td lang=fr>f</td></tr></table>",
            RichTextSchema.Default with { Blocks = RichTextSchema.Default.Blocks | RichTextBlocks.Tables });

        Assert.All(document.Paragraphs, paragraph => Assert.Null(paragraph.Language));
        Assert.All(document.Paragraphs.SelectMany(paragraph => paragraph.Runs), run => Assert.Null(run.Language));
        Assert.Equal("<h1>a</h1><p>b</p><p>c d</p><ul><li>e</li></ul><table><tbody><tr><td>f</td></tr></tbody></table>",
            document.ToHtml());
    }

    [Theory]
    // A cell takes its own language or the table's, else the one its text is in, and its text in another keeps its own.
    [InlineData("<table lang=fr><tr><td>a</td><td lang=de>b</td><td><p lang=it>c</p></td><td lang=\"\">d</td>"
        + "</tr></table>",
        "<table><tbody><tr><td lang=\"fr\">a</td><td lang=\"de\">b</td><td lang=\"fr\"><span lang=\"it\">c</span></td>"
        + "<td>d</td></tr></tbody></table>")]
    [InlineData("<table><thead><tr><th lang=en>Name <span lang=ar>اسم</span></th></tr></thead></table>",
        "<table><thead><tr><th scope=\"col\" lang=\"en\">Name <span lang=\"ar\">اسم</span></th></tr></thead>"
        + "</table>")]
    [InlineData("<div lang=nl><table><tr lang=fr><td>a</td></tr><tr><td>b</td></tr></table></div>",
        "<table><tbody><tr><td lang=\"fr\">a</td></tr><tr><td lang=\"nl\">b</td></tr></tbody></table>")]
    public void Parse_ShouldReadEachCellsLanguage_WhenTheSchemaKeepsLanguageAndTables(string html, string expected)
    {
        Assert.Equal(expected, RichTextDocument.Parse(html, SpokenWithTables).ToHtml());
    }

    [Theory]
    // A nested item takes the language of the item it's nested in, so it's written only where it differs.
    [InlineData("<ul lang=fr><li>a<ul><li>b</li><li lang=de>c<ol><li>d</li></ol></li></ul></li><li lang=es>e</li></ul>",
        "<ul><li lang=\"fr\">a<ul><li>b</li><li lang=\"de\">c<ol><li>d</li></ol></li></ul></li><li lang=\"es\">e</li>"
        + "</ul>")]
    // A nested item with an empty lang, or none inside an item without one, has no language, and is written with an
    // empty lang inside an item with one.
    [InlineData("<ul><li lang=fr>a<ul><li lang=\"\">b</li></ul></li></ul>",
        "<ul><li lang=\"fr\">a<ul><li lang=\"\">b</li></ul></li></ul>")]
    [InlineData("<ul><li><span lang=fr>Bonjour</span><ul><li>Hello</li></ul></li></ul>",
        "<ul><li lang=\"fr\">Bonjour<ul><li lang=\"\">Hello</li></ul></li></ul>")]
    [InlineData("<ol><li>a <span lang=ar>ب</span><ul><li lang=ar>ج</li></ul></li></ol>",
        "<ol><li>a <span lang=\"ar\">ب</span><ul><li lang=\"ar\">ج</li></ul></li></ol>")]
    public void Parse_ShouldReadEachListItemsLanguage_WhenTheSchemaKeepsLanguage(string html, string expected)
    {
        Assert.Equal(expected, RichTextDocument.Parse(html, Spoken).ToHtml());
        Assert.Equal(expected, RichTextDocument.Parse(expected, Spoken).ToHtml());
    }

    [Theory]
    // Where a paragraph's letters are in several languages and it has none of its own, each run keeps its own.
    [InlineData("<p class=MsoNormal><span lang=EN-US>The name </span><span lang=AR-SA dir=RTL>محمد</span>"
        + "<span lang=EN-US> is Arabic.</span></p>",
        "<p><span lang=\"en-US\">The name </span><span lang=\"ar-SA\">محمد</span><span lang=\"en-US\"> is Arabic."
        + "</span></p>")]
    // A paragraph with a language of its own keeps it, even when all its letters are in another.
    [InlineData("<p lang=en><span lang=fr>monde</span></p>", "<p lang=\"en\"><span lang=\"fr\">monde</span></p>")]
    // A run in its paragraph's language has none of its own.
    [InlineData("<p lang=en><span lang=en>x</span></p>", "<p lang=\"en\">x</p>")]
    [InlineData("<div lang=EN><p>a <span lang=en>b</span> <span lang=fr>c</span></p></div>",
        "<p lang=\"en\">a b <span lang=\"fr\">c</span></p>")]
    // Runs that differ only in language stay apart, and those that match join.
    [InlineData("<p><span lang=fr>a</span><span lang=fr>b</span><span lang=de>c</span>d</p>",
        "<p><span lang=\"fr\">ab</span><span lang=\"de\">c</span>d</p>")]
    // A language stays one span across formats and colors, inside a link, and a mention keeps its own.
    [InlineData("<p>a <a href=\"https://x.test\"><span lang=fr>b <b>c</b> <span data-tb-color=danger>d</span></span>"
        + " e</a></p>",
        "<p>a <a href=\"https://x.test\"><span lang=\"fr\">b <strong>c</strong> <span data-tb-color=\"danger\">d"
        + "</span></span> e</a></p>")]
    [InlineData("<p lang=en>Hi <span lang=fr data-mention=7 data-trigger=@>@Zoé</span></p>",
        "<p lang=\"en\">Hi <span lang=\"fr\"><span data-mention=\"7\" data-trigger=\"@\">@Zoé</span></span></p>")]
    // A line break in a run in another language is part of it.
    [InlineData("<p lang=en>a <span lang=fr>b<br>c</span></p>", "<p lang=\"en\">a <span lang=\"fr\">b<br>c</span></p>")]
    // An empty or malformed lang on part of a paragraph's text leaves it in the paragraph's language.
    [InlineData("<p lang=ar>نص <span lang=\"\">x</span> <span lang=en_US>y</span></p>", "<p lang=\"ar\">نص x y</p>")]
    public void Parse_ShouldKeepARunsLanguage_WhenItDiffersFromItsParagraphs(string html, string expected)
    {
        Assert.Equal(expected, RichTextDocument.Parse(html, Spoken with { Mentions = true }).ToHtml());
    }

    [Fact]
    public void RunLanguage_ShouldRoundTrip_WhenWrittenAndReadAgain()
    {
        var document = new RichTextDocument([
            new([new("Say "), new("مرحبا") { Language = "AR" }, new(" twice", RichTextFormats.Bold)])
            {
                Language = "en",
            },
            new([new("Un")], RichTextParagraphKind.BulletedItem) { Language = "fr" },
            new([new("Deux"), new(" two") { Language = "en" }], RichTextParagraphKind.BulletedItem, 1),
            new([new("Drei")], RichTextParagraphKind.BulletedItem, 1) { Language = "de" },
            new([new("Cell")], new RichTextTableCell(0, 0)) { Language = "en-GB" },
            new([new("خلية") { Language = "ar" }], new RichTextTableCell(0, 1)),
        ]);

        var html = document.ToHtml();
        var read = RichTextDocument.Parse(html, SpokenWithTables);

        Assert.Equal("<p lang=\"en\">Say <span lang=\"ar\">مرحبا</span><strong> twice</strong></p>"
            + "<ul><li lang=\"fr\">Un<ul><li lang=\"\">Deux<span lang=\"en\"> two</span></li>"
            + "<li lang=\"de\">Drei</li></ul></li></ul>"
            + "<table><tbody><tr><td lang=\"en-GB\">Cell</td><td lang=\"ar\">خلية</td></tr></tbody></table>", html);
        Assert.Equal(Languages(document), Languages(read));
        Assert.Equal(html, read.ToHtml());

        static IEnumerable<string> Languages(RichTextDocument document) => document.Paragraphs.Select(paragraph =>
            $"{paragraph.Language}:{string.Join('|', paragraph.Runs.Select(run => $"{run.Text}={run.Language}"))}");
    }

    public static TheoryData<RichTextParagraph> AllLettersInAnotherLanguage => new()
    {
        new RichTextParagraph([new("monde") { Language = "fr" }]) { Language = "en" },
        new RichTextParagraph([new("mot") { Language = "fr" }, new(" 42")]) { Language = "en" },
        new RichTextParagraph([new("mot") { Language = "fr" }], new RichTextTableCell(0, 0)) { Language = "en" },
    };

    [Theory, MemberData(nameof(AllLettersInAnotherLanguage))]
    public void Parse_ShouldKeepABlocksLanguage_WhenAllItsLettersAreInARunOfAnother(RichTextParagraph paragraph)
    {
        var html = new RichTextDocument([paragraph]).ToHtml();

        var read = Assert.Single(RichTextDocument.Parse(html, SpokenWithTables).Paragraphs);

        Assert.Equal("en", read.Language);
        Assert.Equal(paragraph.Runs, read.Runs);
    }

    [Fact]
    public void Paragraph_ShouldDropARunsLanguageAndJoinTheRun_WhenItIsTheParagraphsLanguage()
    {
        var paragraph = new RichTextParagraph([new("a"), new("b") { Language = "FR" }, new("c") { Language = "de" }])
        {
            Language = "fr",
        };

        Assert.Equal([("ab", null), ("c", "de")], paragraph.Runs.Select(run => (run.Text, run.Language)));
        Assert.Equal(paragraph.Runs, paragraph.WithRuns(paragraph.Runs).Runs);
    }

    [Fact]
    public void Document_ShouldLeaveANestedItemWithoutALanguage_WhenItsParentItemHasOne()
    {
        var document = new RichTextDocument([
            new([new("a")], RichTextParagraphKind.NumberedItem) { Language = "fr" },
            new([new("b")], RichTextParagraphKind.BulletedItem, 1),
            new([new("c") { Language = "fr" }], RichTextParagraphKind.BulletedItem, 3),
            new([new("d")], RichTextParagraphKind.BulletedItem, 3),
            new([new("e")], RichTextParagraphKind.NumberedItem),
        ]);

        var html = document.ToHtml();
        var read = RichTextDocument.Parse(html, Spoken);

        // An item without a language whose letters are all in runs of one language still takes it.
        Assert.Equal([("fr", 0, "a"), (null, 1, "b"), ("fr", 2, "c"), (null, 3, "d"), (null, 0, "e")],
            document.Paragraphs.Select(paragraph => (paragraph.Language, paragraph.Level, paragraph.Text)));
        Assert.Equal("<ol><li lang=\"fr\">a<ul><li lang=\"\">b<ul><li lang=\"fr\">c<ul><li lang=\"\">d</li></ul></li>"
            + "</ul></li></ul></li><li>e</li></ol>", html);
        Assert.Equal(document.Paragraphs.Select(Shape), read.Paragraphs.Select(Shape));
        Assert.Equal(html, read.ToHtml());

        static string Shape(RichTextParagraph paragraph) => $"{paragraph.Kind}:{paragraph.Level}:{paragraph.Language}:"
            + string.Join('|', paragraph.Runs.Select(run => $"{run.Text}={run.Language}"));
    }

    [Theory]
    [InlineData("AR-sa", "ar-SA")]
    [InlineData(" x-Klingon ", "x-klingon")]
    public void RunLanguage_ShouldKeepTheTagInItsUsualCase_WhenGivenAWellFormedTag(string tag, string expected)
    {
        Assert.Equal(expected, new RichTextRun("a") { Language = tag }.Language);
        Assert.Equal(new RichTextRun("a") { Language = expected }, new RichTextRun("a") { Language = tag });
        Assert.NotEqual(new RichTextRun("a"), new RichTextRun("a") { Language = tag });
    }

    [Theory]
    [InlineData("")]
    [InlineData("en_US")]
    [InlineData("x")]
    public void RunLanguage_ShouldThrow_WhenGivenAMalformedTag(string tag)
    {
        Assert.Throws<ArgumentException>(() => new RichTextRun("a") { Language = tag });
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
    public void Language_ShouldThrow_WhenGivenToAKindWithoutText()
    {
        Assert.Throws<ArgumentException>(() =>
            new RichTextParagraph([], RichTextParagraphKind.Rule) { Language = "fr" });
        Assert.Throws<ArgumentException>(() =>
            new RichTextParagraph([], RichTextParagraphKind.PageBreak) { Language = "fr" });
        Assert.Throws<ArgumentException>(() =>
            new RichTextParagraph(new RichTextImage("https://x.test/a.png", null)) { Language = "fr" });
        // No language is every paragraph's, so any kind takes it.
        Assert.Null(new RichTextParagraph([], RichTextParagraphKind.Rule) { Language = null }.Language);
    }

    [Fact]
    public void Language_ShouldBeKept_WhenGivenToAListItemOrACell()
    {
        Assert.Equal("fr", new RichTextParagraph([new("a")], RichTextParagraphKind.BulletedItem) { Language = "FR" }
            .Language);
        Assert.Equal("fr", new RichTextParagraph([new("a")], new RichTextTableCell(0, 0)) { Language = "fr" }.Language);
    }

    [Fact]
    public void WithRuns_ShouldKeepTheLanguage_WhenGivenOtherRuns()
    {
        var heading = new RichTextParagraph([new("Old")], RichTextParagraphKind.Heading2) { Language = "fr" };
        var block = new RichTextParagraph([new("Old")], "callout") { Language = "de" };
        var item = new RichTextParagraph([new("Old")], RichTextParagraphKind.NumberedItem, 1) { Language = "it" };
        var cell = new RichTextParagraph([new("Old")], new RichTextTableCell(1, 2)) { Language = "nl" };

        Assert.Equal("fr", heading.WithRuns([new("New")]).Language);
        Assert.Equal("de", block.WithRuns([new("New")]).Language);
        Assert.Equal("it", item.WithRuns([new("New")]).Language);
        Assert.Equal("nl", cell.WithRuns([new("New")]).Language);
    }

    [Fact]
    public void Document_ShouldGiveAParagraphTheLanguageAllItsLettersAreIn_WhenItHasNone()
    {
        var document = new RichTextDocument([
            new([new("x") { Language = "ar" }, new(" 1")]),
            new([new("a") { Language = "fr" }, new("b")]),
            new([new("c") { Language = "fr" }], new RichTextTableCell(0, 0)),
        ]);

        Assert.Equal([("ar", "x 1"), (null, "a|b"), ("fr", "c")], document.Paragraphs.Select(paragraph =>
            (paragraph.Language, string.Join('|', paragraph.Runs.Select(run => run.Text)))));
        Assert.Equal("<p lang=\"ar\">x 1</p><p><span lang=\"fr\">a</span>b</p>"
            + "<table><tbody><tr><td lang=\"fr\">c</td></tr></tbody></table>", document.ToHtml());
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
