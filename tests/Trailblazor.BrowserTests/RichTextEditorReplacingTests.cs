using static Trailblazor.BrowserTests.RichTextEditorTests;

namespace Trailblazor.BrowserTests;

// Chromium and WebKit select a triple-clicked line up to the start of the next block, and Firefox selects the elements
// around it.
public class RichTextEditorReplacingTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string HeadingAndNext = "<p>top</p><h2>one</h2><p>next</p>";

    private async Task<(IPage Page, ILocator Notes)> StartAsync(string browser, string html, string text)
    {
        var page = await OpenAsync(browser, "/rich-text-code");
        return (page, await SetAsync(page, html, text));
    }

    // Compares the value whole, since a text assertion reads a line break as a space.
    private static Task HoldsAsync(IPage page, string html) =>
        Expect(page.GetByTestId("notes")).ToHaveJSPropertyAsync("textContent", html);

    // A triple-click on the block's last line, or its first.
    private static async Task TripleClickAsync(ILocator block, bool firstLine = false)
    {
        await Expect(block.Locator("xpath=ancestor::*[@data-part='input']")).ToHaveAttributeAsync("data-ready", "");
        var box = (await block.BoundingBoxAsync())!;
        var y = firstLine ? 12 : box.Height - 12;
        await block.ClickAsync(new() { ClickCount = 3, Position = new() { X = 14, Y = y } });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldKeepTheLettersInOrder_WhenAllOfAnEmptyEditorIsSelected(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-code");
        await CaretAsync(Editor(page, "Notes"), 0, 0);

        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.TypeAsync("Ridge");

        await HoldsAsync(page, "<p>Ridge</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldLeaveNothingOfTheOldText_WhenAllOfItEndsInAnEmptyParagraph(string browser)
    {
        var (page, notes) = await StartAsync(browser, "<h2>one</h2><p>two</p>", "two");
        await CaretAsync(notes, 1, 3);
        await page.Keyboard.PressAsync("Enter");

        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.TypeAsync("Ridge");

        await HoldsAsync(page, "<h2>Ridge</h2>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldTakeThePlaceOfAllTheText_WhenItEndsWithARuleOrAnEmptyLine(string browser)
    {
        var (page, notes) = await StartAsync(browser, "<h2>one</h2><hr>", "one");
        await CaretAsync(notes, 0, 0);
        await ReplaceAllAsync("x");
        await HoldsAsync(page, "<h2>x</h2>");

        await SetAsync(page, "<p>two</p><pre><code>four</code></pre>", "twofour");
        await CaretAsync(notes, 1, 4);
        await page.Keyboard.PressAsync("Enter");
        await ReplaceAllAsync("y");
        await HoldsAsync(page, "<p>y</p>");

        async Task ReplaceAllAsync(string typed)
        {
            await page.Keyboard.PressAsync("ControlOrMeta+a");
            await page.Keyboard.TypeAsync(typed);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Replacing_ShouldLeaveTheNextBlockAlone_WhenALineIsTripleClicked(string browser)
    {
        var (page, notes) = await StartAsync(browser,
            "<h2>one</h2><p>two<br>three</p><pre><code>four\nfive</code></pre><p>next</p>", "next");

        await TripleClickAsync(notes.Locator("h2"));
        await page.Keyboard.TypeAsync("Title");
        await TripleClickAsync(notes.Locator("p").First);
        await page.Keyboard.TypeAsync("typed");
        await TripleClickAsync(notes.Locator("pre"));
        await PasteAsync(notes, null, "pasted");

        await HoldsAsync(page,
            "<h2>Title</h2><p>two<br>typed</p><pre><code>four\npasted</code></pre><p>next</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Replacing_ShouldKeepTheLineBreakBelow_WhenALineAboveOneIsTripleClicked(string browser)
    {
        var (page, notes) = await StartAsync(browser, "<p>two<br>three</p><pre><code>four\nfive</code></pre>", "five");

        await TripleClickAsync(notes.Locator("p"), firstLine: true);
        await page.Keyboard.TypeAsync("typed");
        await TripleClickAsync(notes.Locator("pre"), firstLine: true);
        await PasteAsync(notes, null, "pasted");

        await HoldsAsync(page, "<p>typed<br>three</p><pre><code>pasted\nfive</code></pre>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldLeaveTheNextBlockAlone_WhenTheSelectedBlocksEndWithARule(string browser)
    {
        var (page, notes) = await StartAsync(browser, "<p>top</p><h2>one</h2><hr><p>next</p>", "next");

        await SelectAsync(notes, 1, 0, 3, 0);
        await page.Keyboard.TypeAsync("xy");
        await HoldsAsync(page, "<p>top</p><h2>xy</h2><p>next</p>");

        await SetAsync(page, "<p>top</p><h2>two</h2><hr><p>last</p>", "last");
        await SelectAsync(notes, 1, 1, 3, 0);
        await page.Keyboard.TypeAsync("xy");
        await HoldsAsync(page, "<p>top</p><h2>txy</h2><p>last</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Deleting_ShouldLeaveTheNextBlockAlone_WhenTheTripleClickedLineIsBelowALineBreak(string browser)
    {
        var (page, notes) = await StartAsync(browser,
            "<h2>one<br>two</h2><pre><code>four\nfive</code></pre><p>next</p>", "next");

        await TripleClickAsync(notes.Locator("h2"));
        await page.Keyboard.PressAsync("Delete");
        await page.Keyboard.TypeAsync("x");
        await TripleClickAsync(notes.Locator("pre"));
        await page.Keyboard.PressAsync("Delete");
        await page.Keyboard.TypeAsync("y");

        await HoldsAsync(page, "<h2>one<br>x</h2><pre><code>four\ny</code></pre><p>next</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Table_ShouldStay_WhenItsLastCellIsTripleClickedAndDeleted(string browser)
    {
        const string table = "<table><tbody><tr><td>a</td><td>{0}</td></tr></tbody></table><p>next</p>";
        var (page, notes) = await StartAsync(browser, "<p>top</p>" + string.Format(table, "b"), "next");

        await TripleClickAsync(notes.Locator("td").Last);
        await page.Keyboard.PressAsync("Delete");
        await HoldsAsync(page, "<p>top</p>" + string.Format(table, "<br>"));
        await page.Keyboard.TypeAsync("x");

        await HoldsAsync(page, "<p>top</p>" + string.Format(table, "x"));
    }

    // The rest select a block up to the start of the next one, as that triple-click does.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Pasting_ShouldAddNoEmptyParagraph_WhenTheTextEndsInALineBreak(string browser)
    {
        var (page, notes) = await StartAsync(browser, HeadingAndNext, "next");
        await SelectAsync(notes, 1, 0, 2, 0);

        await PasteAsync(notes, null, "pasted\n");

        await HoldsAsync(page, "<p>top</p><h2>pasted</h2><p>next</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Rule_ShouldTakeTheHeadingsPlaceAndLeaveTheCaretInTheNextBlock_WhenItsButtonIsPressed(
        string browser)
    {
        var (page, notes) = await StartAsync(browser, HeadingAndNext, "next");
        await SelectAsync(notes, 1, 0, 2, 0);

        await Tool(notes, "Horizontal line").ClickAsync();
        await page.Keyboard.TypeAsync("x");

        await HoldsAsync(page, "<p>top</p><hr><p>xnext</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InsertHtml_ShouldTakeTheParagraphsPlace_WhenTheAppPutsBlocksIn(string browser)
    {
        var (page, notes) = await StartAsync(browser, "<p>top</p><p>one</p><h2>next</h2>", "next");
        await SelectAsync(notes, 1, 0, 2, 0);

        await page.GetByRole(AriaRole.Button, new() { Name = "Insert steps" }).ClickAsync();

        await HoldsAsync(page, "<p>top</p><h2>Steps</h2><p>one <strong>two</strong></p><h2>next</h2>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NextBlock_ShouldKeepItsKind_WhenEnterOrDeleteTakesTheHeading(string browser)
    {
        var (page, notes) = await StartAsync(browser, HeadingAndNext, "next");
        await SelectAsync(notes, 1, 0, 2, 0);

        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("x");
        await HoldsAsync(page, "<p>top</p><h2><br></h2><p>x</p><p>next</p>");
        await SelectAsync(notes, 1, 0, 3, 0);
        await page.Keyboard.PressAsync("Delete");

        await HoldsAsync(page, "<p>top</p><p>next</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EmptyParagraph_ShouldKeepItsKind_WhenTheHeadingAboveItIsDeleted(string browser)
    {
        var (page, notes) = await StartAsync(browser, "<h2>one</h2><p><br></p><p>next</p>", "next");
        await SelectAsync(notes, 0, 0, 1, 0);

        await page.Keyboard.PressAsync("Delete");
        await page.Keyboard.TypeAsync("x");

        await HoldsAsync(page, "<p>x</p><p>next</p>");
    }

    // Playwright drives input methods only in Chromium, so this sends the event that starts one.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Composition_ShouldLeaveTheNextBlockAlone_WhenItStartsOverAWholeHeading(string browser)
    {
        var (page, notes) = await StartAsync(browser, HeadingAndNext, "next");
        await SelectAsync(notes, 1, 0, 2, 0);

        await notes.DispatchEventAsync("compositionstart");

        await Expect(notes.Locator("h2")).ToHaveTextAsync("");
        await Expect(notes.Locator("p").Last).ToHaveTextAsync("next");
    }
}
