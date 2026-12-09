using Trailblazor.Testing.Playwright;
using static Trailblazor.BrowserTests.RichTextEditorTests;

namespace Trailblazor.BrowserTests;

public class RichTextEditorLanguageTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // What the editor keeps: the default blocks and tables, alignment, direction and language.
    private static readonly RichTextSchema Spoken = new()
    {
        Blocks = RichTextSchema.Default.Blocks | RichTextBlocks.Tables, Alignment = true, Direction = true,
        Language = true,
    };

    private static ILocator Tool(ILocator notes, string name) =>
        notes.Locator("xpath=ancestor::*[@data-part='editor']").Locator("[data-part=toolbar]")
            .GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    // Opens the page and collects the commands the script reports for telemetry.
    private async Task<IPage> OpenLanguageAsync(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-language");
        await Expect(Editor(page, "Notes")).ToHaveAttributeAsync("data-ready", "");
        await page.EvaluateAsync("""
            () => {
                window.used = [];
                document.addEventListener('tb-rich-text-used', event => window.used.push(event.detail.action));
            }
            """);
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

        // The first pasted paragraph joins the caret's and keeps its language as its text's; the others keep their
        // own, or take the caret's when they have none.
        await CaretAsync(notes, 1, 1);
        await PasteAsync(notes, "<p lang=\"de\">x</p><p lang=\"de\">y</p><p>z</p>", "ignored");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p lang=\"fr\">Bona</p>"
            + "<p lang=\"fr\">b<span lang=\"de\">x</span></p><p lang=\"de\">y</p><p lang=\"fr\">zjour</p>");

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
    public async Task LanguageMenu_ShouldPutTheSelectedTextInTheLanguageAndTakeItOff_WhenOneIsChosen(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p>Hello bonjour</p>", "Hello bonjour");
        ILocator Choice(string name) => page.GetByRole(AriaRole.Menuitemradio, new() { Name = name, Exact = true });

        await SelectAsync(notes, 0, 6, 0, 13);
        await Tool(notes, "Language").ClickAsync();
        await Expect(Choice("Default")).ToHaveAttributeAsync("aria-checked", "true");
        await Choice("French").ClickAsync();

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>Hello <span lang=\"fr\">bonjour</span></p>");
        await Expect(notes.Locator("span[lang=fr]")).ToHaveTextAsync("bonjour");
        // Focus returns to the editor. Over letters in two languages the menu has none chosen, and otherwise the
        // language of the selection's letters.
        await FocusedAsync(notes);
        await SelectAsync(notes, 0, 4, 0, 13);
        await Tool(notes, "Language").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menuitemradio, new() { Checked = true })).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("Escape");
        await SelectAsync(notes, 0, 5, 0, 13);
        await Tool(notes, "Language").ClickAsync();
        await Expect(Choice("French")).ToHaveAttributeAsync("aria-checked", "true");
        await page.Keyboard.PressAsync("Escape");

        // Default takes the text's own language off.
        await SelectAsync(notes, 0, 4, 0, 13);
        await Tool(notes, "Language").ClickAsync();
        await Choice("Default").ClickAsync();

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>Hello bonjour</p>");
        Assert.Equal(["language", "language"], await page.EvaluateAsync<string[]>("() => window.used"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LanguageMenu_ShouldMarkEachParagraphTheSelectionCovers_WhenItSpansParagraphs(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p>Hello bonjour</p><p>Merci</p><p></p>", "Merci");

        // From inside the first paragraph to the start of the empty last one: the first's selected text takes the
        // language, the middle paragraph takes it whole, and the last, where the selection only ends, doesn't.
        await SelectAsync(notes, 0, 6, 2, 0);
        await Tool(notes, "Language").ClickAsync();
        await page.GetByRole(AriaRole.Menuitemradio, new() { Name = "French", Exact = true }).ClickAsync();

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p>Hello <span lang=\"fr\">bonjour</span></p><p lang=\"fr\">Merci</p><p><br></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LanguageMenu_ShouldSetTheParagraphsLanguage_WhenNothingOrAllOfItsTextIsSelected(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page,
            "<p>Hello <span lang=\"de\">Welt</span></p><p>Two <span lang=\"de\">drei</span></p>", "Two drei");
        ILocator Choice(string name) => page.GetByRole(AriaRole.Menuitemradio, new() { Name = name, Exact = true });

        // From the keyboard the menu opens on Default, and the next item down is the first language. The caret goes in
        // the last paragraph, where the editor's caret already is, since WebKit can report a script's caret after focus
        // has left the editor.
        await CaretAsync(notes, 1, 2);
        await Tool(notes, "Language").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await FocusedAsync(Choice("Default"));
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");

        // The paragraph at the caret takes it, and its word in another language keeps its own.
        await FocusedAsync(notes);
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p>Hello <span lang=\"de\">Welt</span></p><p lang=\"fr\">Two <span lang=\"de\">drei</span></p>");
        await Expect(notes.Locator("p").Nth(1)).ToHaveAttributeAsync("lang", "fr");

        // All of a paragraph's text selected gives the paragraph the language, and its words lose theirs.
        await SelectAsync(notes, 1, 0, 1, 8);
        await Tool(notes, "Language").ClickAsync();
        await Choice("Arabic").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p>Hello <span lang=\"de\">Welt</span></p><p lang=\"ar\">Two drei</p>");

        // At the caret the menu shows the paragraph's language, not that of a word in another.
        await SelectAsync(notes, 1, 4, 1, 8);
        await Tool(notes, "Language").ClickAsync();
        await Choice("German").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p>Hello <span lang=\"de\">Welt</span></p><p lang=\"ar\">Two <span lang=\"de\">drei</span></p>");
        await CaretAsync(notes, 1, 2);
        await Tool(notes, "Language").ClickAsync();
        await Expect(Choice("Arabic")).ToHaveAttributeAsync("aria-checked", "true");
        await page.Keyboard.PressAsync("Escape");

        // A word put back in its paragraph's language has none of its own.
        await SelectAsync(notes, 1, 4, 1, 8);
        await Tool(notes, "Language").ClickAsync();
        await Choice("Arabic").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p>Hello <span lang=\"de\">Welt</span></p><p lang=\"ar\">Two drei</p>");

        // Default at the caret takes the paragraph's language off.
        await CaretAsync(notes, 1, 2);
        await Tool(notes, "Language").ClickAsync();
        await Choice("Default").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p>Hello <span lang=\"de\">Welt</span></p><p>Two drei</p>");
        Assert.False(await notes.Locator("p").Nth(1).EvaluateAsync<bool>("p => p.hasAttribute('lang')"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Locator_ShouldSetTheLanguage_WhenSetLanguageAsyncIsCalled(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        await SetAsync(page, "<p>Hello bonjour</p><p>Eins<br>zwei drei</p><p>Ende<br><br></p>", "Hello bonjour");
        var notes = page.Tb().RichTextEditor("Notes");

        await notes.SetLanguageAsync("Hello bonjour", "bonjour", "fr");
        await notes.SetLanguageAsync("Eins\nzwei drei", "zwei", "de");
        // Text that ends at the paragraph's last line break.
        await notes.SetLanguageAsync("Ende\n", "de\n", "de");
        await notes.SetLanguageAsync("Hello bonjour", "ar");

        Assert.Equal("ar", await notes.LanguageOfAsync("Hello bonjour"));
        Assert.Equal("fr", await notes.LanguageOfAsync("Hello bonjour", "bonjour"));
        Assert.Equal("de", await notes.LanguageOfAsync("Eins\nzwei drei", "zwei"));
        Assert.Null(await notes.LanguageOfAsync("Eins\nzwei drei", " drei"));
        Assert.Equal("de", await notes.LanguageOfAsync("Ende\n", "de\n"));

        await notes.SetLanguageAsync("Hello bonjour", null);
        Assert.Null(await notes.LanguageOfAsync("Hello bonjour"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => notes.SetLanguageAsync("Hello bonjour", "o", "fr"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => notes.SetLanguageAsync("Hello bonjour", "es"));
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

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldKeepARunsLanguageInTheEditorAndTheValue_WhenWordWritesAWordInAnotherLanguage(
        string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = Editor(page, "Notes");

        await CaretAsync(notes, 0, 0);
        await PasteAsync(notes, "<p class=MsoNormal>The name <span lang=AR-SA style='font-family:\"Arial\"'>محمد</span>"
            + " is Arabic.</p>", "ignored");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p>The name <span lang=\"ar-SA\">محمد</span> is Arabic.</p>");
        await Expect(notes.Locator("p span[lang]")).ToHaveTextAsync("محمد");
        await Expect(notes.Locator("p span[lang]")).ToHaveAttributeAsync("lang", "ar-SA");
        Assert.Equal("ar-SA", await page.Tb().RichTextEditor("Notes").LanguageOfAsync(
            "The name محمد is Arabic.", "محمد"));

        // Text typed inside the word joins it, and a paragraph pasted into the middle of the sentence keeps its own
        // language as its text's.
        await CaretAsync(notes, 0, 11);
        await page.Keyboard.TypeAsync("د");
        await CaretAsync(notes, 0, 4);
        await PasteAsync(notes, "<p lang=\"fr\">vrai&nbsp;</p>", "ignored");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p>The <span lang=\"fr\">vrai </span>name <span lang=\"ar-SA\">محدمد</span> is Arabic.</p>");
        await Expect(notes.Locator("p span[lang='fr']")).ToHaveTextAsync("vrai ");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Language_ShouldStayOnListItemsCellsAndRuns_WhenTheValueHasThemAndTheTextIsEdited(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<ul lang=\"fr\"><li>Un<ul><li>Deux</li><li lang=\"de\">Drei</li></ul></li>"
            + "</ul><table><tbody><tr><td lang=\"AR\">خلية</td><td>Hi <b><span lang=\"es\">hola</span></b></td></tr>"
            + "</tbody></table><p>End</p>", "End");

        await Expect(notes.Locator("li").First).ToHaveAttributeAsync("lang", "fr");
        // A nested item in its parent item's language is drawn without a lang of its own, as the value writes it.
        Assert.False(await notes.Locator("li").Nth(1).EvaluateAsync<bool>("li => li.hasAttribute('lang')"));
        await Expect(notes.Locator("li").Nth(2)).ToHaveAttributeAsync("lang", "de");
        await Expect(notes.Locator("td").First).ToHaveAttributeAsync("lang", "ar");
        await Expect(notes.Locator("td span[lang]")).ToHaveAttributeAsync("lang", "es");

        await CaretAsync(notes, 1, 4);
        await page.Keyboard.TypeAsync("x");
        await SelectAsync(notes, 4, 3, 4, 7);
        await page.Keyboard.PressAsync("ControlOrMeta+b");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li lang=\"fr\">Un<ul><li>Deuxx</li>"
            + "<li lang=\"de\">Drei</li></ul></li></ul><table><tbody><tr><td lang=\"ar\">خلية</td><td>Hi "
            + "<span lang=\"es\">hola</span></td></tr></tbody></table><p>End</p>");
        await Expect(notes.Locator("li").Nth(1)).ToHaveTextAsync("Deuxx");
        Assert.False(await notes.Locator("li").Nth(1).EvaluateAsync<bool>("li => li.hasAttribute('lang')"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ClearFormatting_ShouldKeepARunsLanguage_WhenUsedOnASelectionOrAtACaret(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p>Hi <b>big <span lang=\"es\">hola</span></b></p>", "hola");

        await SelectAsync(notes, 0, 0, 0, 11);
        await Tool(notes, "Clear formatting").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>Hi big <span lang=\"es\">hola</span></p>");

        // At a caret, the text typed next drops the formats but stays in the run's language.
        notes = await SetAsync(page, "<p>Hi <b><span lang=\"es\">adios</span></b></p>", "adios");
        await CaretAsync(notes, 0, 4);
        await page.Keyboard.PressAsync("ControlOrMeta+\\");
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p>Hi <span lang=\"es\"><strong>a</strong>x<strong>dios</strong></span></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Backspace_ShouldKeepTheJoinedTextsLanguage_WhenAParagraphJoinsOneInAnotherLanguage(
        string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p lang=\"de\">Hallo</p><p lang=\"fr\">monde</p>", "monde");

        await CaretAsync(notes, 1, 0);
        await page.Keyboard.PressAsync("Backspace");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p lang=\"de\">Hallo<span lang=\"fr\">monde</span></p>");
        await Expect(notes.Locator("p span[lang]")).ToHaveAttributeAsync("lang", "fr");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Backspace_ShouldKeepTheParagraphsLanguageAndItsUndo_WhenAllTheJoinedLettersAreInAnother(
        string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p lang=\"en\">42</p><p lang=\"fr\">monde</p>", "monde");

        await CaretAsync(notes, 1, 0);
        await page.Keyboard.PressAsync("Backspace");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p lang=\"en\">42<span lang=\"fr\">monde</span></p>");

        // .NET reads the value as the editor wrote it, so the editor isn't loaded again and keeps its history.
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p lang=\"en\">42</p><p lang=\"fr\">monde</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldKeepThePastedTextsLanguage_WhenAParagraphInAnotherLanguageIsPastedIntoACell(
        string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p>Start</p><table><tbody><tr><td lang=\"ar\">خلية</td></tr></tbody></table>"
            + "<p>End</p>", "End");

        await CaretAsync(notes, 1, 4);
        await PasteAsync(notes, "<p lang=\"fr\">oui</p>", "ignored");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>Start</p><table><tbody><tr><td lang=\"ar\">خلية"
            + "<span lang=\"fr\">oui</span></td></tr></tbody></table><p>End</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Backspace_ShouldGiveTheJoinedParagraphTheLanguageItsLettersAreIn_WhenItHasNone(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p>42</p><p lang=\"es\">hola</p>", "hola");

        await CaretAsync(notes, 1, 0);
        await page.Keyboard.PressAsync("Backspace");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p lang=\"es\">42hola</p>");
        await Expect(notes.Locator("p")).ToHaveAttributeAsync("lang", "es");

        // The editor wrote the paragraph as .NET reads it, so it isn't loaded again and keeps its history.
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>42</p><p lang=\"es\">hola</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Delete_ShouldKeepTheJoinedTextsLanguage_WhenASelectionAcrossParagraphsInTwoLanguagesIsDeleted(
        string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p lang=\"de\">Hallo</p><p lang=\"fr\">monde</p>", "monde");

        await SelectAsync(notes, 0, 3, 1, 2);
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p lang=\"de\">Hal<span lang=\"fr\">nde</span></p>");
        await Expect(notes.Locator("p span[lang]")).ToHaveAttributeAsync("lang", "fr");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Delete_ShouldKeepARunsLanguage_WhenTheBrowserDeletesTextAcrossItsFormats(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p lang=\"fr\"><span lang=\"de\">Hallo <b>Welt</b></span></p>", "Welt");

        await SelectAsync(notes, 0, 3, 0, 8);
        await page.Keyboard.PressAsync("Delete");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p lang=\"fr\"><span lang=\"de\">Hal<strong>lt</strong></span></p>");

        // A nested item in its parent item's language is drawn without a lang of its own, and keeps it too.
        notes = await SetAsync(page, "<ul lang=\"fr\"><li>Un<ul><li><span lang=\"de\">Hallo <b>Welt</b></span></li>"
            + "</ul></li></ul>", "Un");
        await SelectAsync(notes, 1, 3, 1, 8);
        await page.Keyboard.PressAsync("Delete");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<ul><li lang=\"fr\">Un<ul><li><span lang=\"de\">Hal<strong>lt</strong></span></li></ul></li></ul>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldLeaveANestedItemWithoutALanguage_WhenItsParentItemHasOne(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = Editor(page, "Notes");

        await CaretAsync(notes, 0, 0);
        await PasteAsync(notes, "<ul><li><span lang=fr>Bonjour</span><ul><li>Hello</li></ul></li></ul>", "ignored");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<ul><li lang=\"fr\">Bonjour<ul><li lang=\"\">Hello</li></ul></li></ul>");
        await Expect(notes.Locator("li").First).ToHaveAttributeAsync("lang", "fr");
        await Expect(notes.Locator("li").Nth(1)).ToHaveAttributeAsync("lang", "");
        Assert.Null(await page.Tb().RichTextEditor("Notes").LanguageOfAsync("Hello"));

        // A nested item with an empty lang in the value keeps no language through typing, drawn with an empty lang.
        notes = await SetAsync(page, "<ul><li lang=\"fr\">Un<ul><li lang=\"\">Two</li></ul></li></ul>", "Two");
        await Expect(notes.Locator("li").Nth(1)).ToHaveAttributeAsync("lang", "");
        await CaretAsync(notes, 1, 3);
        await page.Keyboard.TypeAsync("s");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<ul><li lang=\"fr\">Un<ul><li lang=\"\">Twos</li></ul></li></ul>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldLeaveAnItemWithoutALanguage_WhenItIsIndentedUnderAnItemWithOneAndOutdentedAgain(
        string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<ul><li lang=\"fr\">Bonjour</li><li>Hello</li></ul>", "Hello");

        await CaretAsync(notes, 1, 0);
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<ul><li lang=\"fr\">Bonjour<ul><li lang=\"\">Hello</li></ul></li></ul>");
        await Expect(notes.Locator("li").Nth(1)).ToHaveAttributeAsync("lang", "");

        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li lang=\"fr\">Bonjour</li><li>Hello</li></ul>");
        Assert.False(await notes.Locator("li").Nth(1).EvaluateAsync<bool>("li => li.hasAttribute('lang')"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldStayOutsideARunInAnotherLanguage_WhenTypedAtEitherEnd(string browser)
    {
        var page = await OpenLanguageAsync(browser);
        var notes = await SetAsync(page, "<p>The name <span lang=\"ar\">محمد</span></p>", "محمد");

        await CaretAsync(notes, 0, 13);
        await page.Keyboard.TypeAsync(" is Arabic.");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p>The name <span lang=\"ar\">محمد</span> is Arabic.</p>");

        // At a paragraph's start too, while text typed inside the run still joins it.
        notes = await SetAsync(page, "<p><span lang=\"es\">Hola</span> means hi</p>", "Hola");
        await CaretAsync(notes, 0, 0);
        await page.Keyboard.TypeAsync("Oh, ");
        await CaretAsync(notes, 0, 6);
        await page.Keyboard.TypeAsync("o");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p>Oh, <span lang=\"es\">Hoola</span> means hi</p>");
    }
}
