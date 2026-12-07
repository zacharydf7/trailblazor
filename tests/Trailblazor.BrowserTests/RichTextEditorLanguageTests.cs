using Trailblazor.Testing.Playwright;
using static Trailblazor.BrowserTests.RichTextEditorTests;

namespace Trailblazor.BrowserTests;

public class RichTextEditorLanguageTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // What the editor keeps: the default blocks, alignment, direction and language.
    private static readonly RichTextSchema Spoken = new() { Alignment = true, Direction = true, Language = true };

    private static ILocator Tool(ILocator notes, string name) =>
        notes.Locator("xpath=ancestor::*[@data-part='editor']").Locator("[data-part=toolbar]")
            .GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private async Task<IPage> OpenLanguageAsync(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-language");
        await Expect(Editor(page, "Notes")).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    public static TheoryData<string, string> LanguageCorpusSamples => new(AllBrowsers.Names.SelectMany(browser =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus"), "*.language.expected.html")
            .Select(path => (browser, Path.GetFileName(path)[..^".language.expected.html".Length]))));

    // Where languages are kept, the engine reads them as the .NET reader does.
    [Theory, MemberData(nameof(LanguageCorpusSamples))]
    public async Task Paste_ShouldReadLanguagesAsDotNetDoes_WhenALanguageCorpusSampleIsPasted(string browser,
        string sample)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = Editor(page, "Notes");
        var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus", $"{sample}.html"));
        var expected = RichTextDocument.Parse(html, Spoken).ToHtml();
        Assert.Contains(" lang=\"", expected);

        await CaretAsync(notes, 0, 0);
        await PasteAsync(notes, html, "ignored");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(expected);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldShowThePastedParagraphsLanguageOnItsElement_WhenWordWritesItOnASpan(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = Editor(page, "Notes");

        await CaretAsync(notes, 0, 0);
        await PasteAsync(notes, "<p class=MsoNormal dir=RTL><span lang=AR-SA>مرحبا</span></p>"
            + "<p class=MsoNormal>Hello</p>", "ignored");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p dir=\"rtl\" lang=\"ar-SA\">مرحبا</p><p>Hello</p>");
        await Expect(notes.Locator("p").First).ToHaveAttributeAsync("lang", "ar-SA");
        Assert.False(await notes.Locator("p").Nth(1).EvaluateAsync<bool>("p => p.hasAttribute('lang')"));
        // Typed text keeps the paragraph's language.
        await CaretAsync(notes, 0, 5);
        await page.Keyboard.TypeAsync(" بكم");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p dir=\"rtl\" lang=\"ar-SA\">مرحبا بكم</p><p>Hello</p>");
        await Expect(notes.Locator("p").First).ToHaveAttributeAsync("lang", "ar-SA");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldStartTheNextParagraphInTheSameLanguage_WhenPressedInAParagraphWithOne(
        string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<h2 lang=\"fr\">Titre</h2><p lang=\"fr\">Ligne</p>", "Ligne");

        await CaretAsync(notes, 1, 5);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("Deux");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<h2 lang=\"fr\">Titre</h2><p lang=\"fr\">Ligne</p><p lang=\"fr\">Deux</p>");
        await Expect(notes.Locator("p").Nth(1)).ToHaveAttributeAsync("lang", "fr");

        // A heading split at its end goes on as a plain paragraph in the heading's language.
        await CaretAsync(notes, 0, 5);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("Un");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h2 lang=\"fr\">Titre</h2><p lang=\"fr\">Un</p>"
            + "<p lang=\"fr\">Ligne</p><p lang=\"fr\">Deux</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldGiveEachParagraphTheCaretsLanguageOrItsOwn_WhenPastedIntoAParagraphWithOne(
        string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p lang=\"fr\">Bonjour</p>", "Bonjour");

        // Plain lines take the caret paragraph's language.
        await CaretAsync(notes, 0, 3);
        await PasteAsync(notes, null, "a\nb");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p lang=\"fr\">Bona</p><p lang=\"fr\">bjour</p>");

        // The first pasted paragraph joins the caret's and takes its language; the others keep their own, or take the
        // caret's when they have none.
        await CaretAsync(notes, 1, 1);
        await PasteAsync(notes, "<p lang=\"de\">x</p><p lang=\"de\">y</p><p>z</p>", "ignored");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p lang=\"fr\">Bona</p><p lang=\"fr\">bx</p>"
            + "<p lang=\"de\">y</p><p lang=\"fr\">zjour</p>");

        // A rule pasted at a heading's end leaves a plain paragraph after it, in the heading's language.
        notes = await SetAsync(page, "<h2 lang=\"fr\">Titre</h2>", "Titre");
        await CaretAsync(notes, 0, 5);
        await PasteAsync(notes, "<hr>", "ignored");
        await page.Keyboard.TypeAsync("Deux");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<h2 lang=\"fr\">Titre</h2><hr><p lang=\"fr\">Deux</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Language_ShouldStay_WhenTheParagraphIsAlignedGivenADirectionOrMadeAHeading(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p lang=\"ar\">نص</p><p lang=\"fr\">x</p>", "نص");

        await CaretAsync(notes, 0, 1);
        await Tool(notes, "Align center").ClickAsync();
        await Tool(notes, "Right-to-left").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p data-tb-align=\"center\" dir=\"rtl\" lang=\"ar\">نص</p><p lang=\"fr\">x</p>");

        // A Markdown start turns the paragraph into a heading in its language.
        await SelectAsync(notes, 1, 0, 1, 1);
        await page.Keyboard.TypeAsync("# Titre");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p data-tb-align=\"center\" dir=\"rtl\" lang=\"ar\">نص</p><h1 lang=\"fr\">Titre</h1>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Locator_ShouldReadTheLanguage_WhenLanguageOfAsyncIsCalled(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        await SetAsync(page, "<h2 lang=\"FR\">Titre</h2><p lang=\"ar-sa\">سطر<br>ثان</p><p>Body</p>", "Body");
        var notes = page.Tb().RichTextEditor("Notes");

        Assert.Equal("fr", await notes.LanguageOfAsync("Titre"));
        Assert.Equal("ar-SA", await notes.LanguageOfAsync("سطر\nثان"));
        Assert.Null(await notes.LanguageOfAsync("Body"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => notes.LanguageOfAsync("Missing"));
    }
}
