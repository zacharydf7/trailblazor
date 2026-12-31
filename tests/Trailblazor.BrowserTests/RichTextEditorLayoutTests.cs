using Trailblazor.Testing.Playwright;
using static Trailblazor.BrowserTests.RichTextEditorTests;

namespace Trailblazor.BrowserTests;

public class RichTextEditorLayoutTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Break = "<hr data-tb-break=\"page\">";

    private static readonly RichTextSchema Layout =
        new() { Blocks = RichTextSchema.Default.Blocks | RichTextBlocks.PageBreaks, Alignment = true };

    private static ILocator Tool(ILocator notes, string name) =>
        notes.Locator("xpath=ancestor::*[@data-part='editor']").Locator("[data-part=toolbar]")
            .GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    // Opens the page and collects the commands the script reports for telemetry.
    private async Task<IPage> OpenLayoutAsync(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-layout");
        await Expect(Editor(page, "Notes")).ToHaveAttributeAsync("data-ready", "");
        await page.EvaluateAsync("""
            () => {
                window.used = [];
                document.addEventListener('tb-rich-text-used', event => window.used.push(event.detail.action));
            }
            """);
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Align_ShouldAlignTheSelectedParagraphsAndPressItsButton_WhenAnAlignmentButtonIsClicked(
        string browser)
    {
        var page = await OpenLayoutAsync(browser);
        var notes = await SetAsync(page, "<h1>Title</h1><p>Body</p><ul><li>Item</li></ul>", "Item");

        // A list item can't be aligned, so only the heading and the paragraph take it.
        await SelectAsync(notes, 0, 0, 2, 4);
        await Tool(notes, "Align center").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<h1 data-tb-align=\"center\">Title</h1><p data-tb-align=\"center\">Body</p><ul><li>Item</li></ul>");
        await Expect(Tool(notes, "Align center")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Tool(notes, "Align start")).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(notes.Locator("h1")).ToHaveCSSAsync("text-align", "center");

        // Enter goes on with the alignment, as in a word processor, and Align start takes it off.
        await CaretAsync(notes, 1, 4);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("More");
        await Tool(notes, "Align start").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h1 data-tb-align=\"center\">Title</h1>"
            + "<p data-tb-align=\"center\">Body</p><p>More</p><ul><li>Item</li></ul>");
        await Expect(Tool(notes, "Align start")).ToHaveAttributeAsync("aria-pressed", "true");

        // In a list item no alignment button is pressed, and undo brings the alignment back.
        await CaretAsync(notes, 3, 2);
        await Expect(Tool(notes, "Align start")).ToHaveAttributeAsync("aria-pressed", "false");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h1 data-tb-align=\"center\">Title</h1>"
            + "<p data-tb-align=\"center\">Body</p><p data-tb-align=\"center\">More</p><ul><li>Item</li></ul>");
        Assert.Equal(["align", "align"], await page.EvaluateAsync<string[]>("() => window.used"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageBreak_ShouldGoInAsANamedSeparator_WhenCtrlEnterOrItsButtonIsPressed(string browser)
    {
        var page = await OpenLayoutAsync(browser);
        var notes = await SetAsync(page, "<p>ab</p>", "ab");

        await CaretAsync(notes, 0, 1);
        await page.Keyboard.PressAsync("ControlOrMeta+Enter");
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>a</p>{Break}<p>xb</p>");
        await CaretAsync(notes, 2, 2);
        await Tool(notes, "Page break").ClickAsync();
        await page.Keyboard.TypeAsync("y");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>a</p>{Break}<p>xb</p>{Break}<p>y</p>");
        // Screen readers tell it from a horizontal line by its name.
        await Expect(notes.GetByRole(AriaRole.Separator, new() { Name = "Page break", Exact = true }))
            .ToHaveCountAsync(2);
        Assert.Equal(["page_break", "page_break"], await page.EvaluateAsync<string[]>("() => window.used"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageBreak_ShouldBeCrossedAndRemovedAsARuleIs_WhenTheArrowKeysBackspaceOrDeleteMeetIt(
        string browser)
    {
        var page = await OpenLayoutAsync(browser);
        var notes = await SetAsync(page, $"<p>a</p>{Break}<p>b</p>", "b");

        // From the line's start, since Firefox keeps the caret's column as it passes the break.
        await CaretAsync(notes, 0, 0);
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>a</p>{Break}<p>xb</p>");
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.TypeAsync("y");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>ay</p>{Break}<p>xb</p>");
        await CaretAsync(notes, 0, 2);
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.TypeAsync("1");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>ay</p>{Break}<p>1xb</p>");
        await CaretAsync(notes, 2, 0);
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.TypeAsync("2");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>ay2</p>{Break}<p>1xb</p>");

        await CaretAsync(notes, 2, 0);
        await page.Keyboard.PressAsync("Backspace");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>ay2</p><p>1xb</p>");
        await SetAsync(page, $"<p>c</p>{Break}<p>d</p>", "d");
        await CaretAsync(notes, 0, 1);
        await page.Keyboard.PressAsync("Delete");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>c</p><p>d</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageBreak_ShouldBeOneOfTheSlashCommands_WhenTheEditorAllowsThem(string browser)
    {
        var page = await OpenLayoutAsync(browser);
        var notes = await SetAsync(page, "<p>ab</p>", "ab");
        var list = page.GetByRole(AriaRole.Listbox, new() { Name = "Notes" });

        await CaretAsync(notes, 0, 2);
        await page.Keyboard.TypeAsync(" /page");
        await Expect(list.GetByRole(AriaRole.Option)).ToHaveTextAsync(["Page break"]);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("c");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>ab&nbsp;</p>{Break}<p>c</p>");
        Assert.Equal(["page_break"], await page.EvaluateAsync<string[]>("() => window.used"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageBreak_ShouldStartAParagraphOnItsSide_WhenEnterIsPressedNextToIt(string browser)
    {
        var page = await OpenLayoutAsync(browser);
        var notes = await SetAsync(page, $"<p>a</p>{Break}<p>b</p>", "b");

        await CaretAsync(notes, 2, 0);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>a</p>{Break}<p><br></p><p>xb</p>");
        await CaretAsync(notes, 0, 1);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("y");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>a</p><p>y</p>{Break}<p><br></p><p>xb</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageBreak_ShouldComeOutAndGoBackIn_WhenItsInsertionIsUndoneAndRedone(string browser)
    {
        var page = await OpenLayoutAsync(browser);
        var notes = await SetAsync(page, "<p>ab</p>", "ab");

        await CaretAsync(notes, 0, 1);
        await page.Keyboard.PressAsync("ControlOrMeta+Enter");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>a</p>{Break}<p>b</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>ab</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+z");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>a</p>{Break}<p>b</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageBreak_ShouldKeepTextOutOfIt_WhenOneIsPastedSelectedAndDeletedOrDroppedOn(string browser)
    {
        var page = await OpenLayoutAsync(browser);
        var notes = await SetAsync(page, "<p>ab</p>", "ab");

        // A pasted break leaves the text around it in paragraphs of their own.
        await CaretAsync(notes, 0, 1);
        await PasteAsync(notes, $"<p>x</p>{Break}<p>y</p>", "ignored");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>ax</p>{Break}<p>yb</p>");

        // A deletion that starts on the break takes it, and one that only reaches it leaves it.
        await SelectAsync(notes, 0, 1, 1, 0);
        await page.Keyboard.PressAsync("Delete");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>a</p>{Break}<p>yb</p>");
        await SelectAsync(notes, 1, 0, 2, 1);
        await page.Keyboard.PressAsync("Delete");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>a</p><p>b</p>");

        // Text dropped on a break goes in after it.
        await SetAsync(page, $"<p>c</p>{Break}<p>d</p>", "d");
        await notes.EvaluateAsync("""
            editor => {
                const box = editor.querySelector('hr').getBoundingClientRect();
                const data = new DataTransfer();
                data.setData('text/html', '<b>x</b>');
                const event = new DragEvent('drop', { bubbles: true, cancelable: true, clientX: box.left + 10,
                    clientY: box.top + box.height / 2 });
                Object.defineProperty(event, 'dataTransfer', { value: data });
                editor.dispatchEvent(event);
            }
            """);
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>c</p>{Break}<p><strong>x</strong>d</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageBreak_ShouldTakeTheNewName_WhenTheLabelsChange(string browser)
    {
        var page = await OpenLayoutAsync(browser);
        var notes = await SetAsync(page, $"<p>a</p>{Break}<p>b</p>", "b");
        await Expect(notes.GetByRole(AriaRole.Separator, new() { Name = "Page break", Exact = true }))
            .ToHaveCountAsync(1);

        await page.GetByRole(AriaRole.Button, new() { Name = "Rename page breaks" }).ClickAsync();

        await Expect(notes.GetByRole(AriaRole.Separator, new() { Name = "New page", Exact = true }))
            .ToHaveCountAsync(1);
        await Expect(Tool(notes, "New page")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Align_ShouldBeReachedAndPressedFromTheToolbar_WhenNavigatingByKeyboard(string browser)
    {
        var page = await OpenLayoutAsync(browser);
        var notes = await SetAsync(page, "<p>Body</p>", "Body");
        var center = Tool(notes, "Align center");

        await CaretAsync(notes, 0, 2);
        await page.Keyboard.PressAsync("Shift+Tab");
        for (var step = 0; step < 40 && !await center.EvaluateAsync<bool>("tool => tool === document.activeElement");
            step++)
        {
            await page.Keyboard.PressAsync("ArrowRight");
        }

        await Expect(center).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p data-tb-align=\"center\">Body</p>");
        await Expect(center).ToHaveAttributeAsync("aria-pressed", "true");
        // The button gives the focus back to the text, and the toolbar's Tab stop stays on it.
        await Expect(notes).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(center).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Tool(notes, "Align end")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Space");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p data-tb-align=\"end\">Body</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Align_ShouldGoOnInsideAHeadingButNotPastItsEnd_WhenEnterIsPressed(string browser)
    {
        var page = await OpenLayoutAsync(browser);
        var notes = await SetAsync(page, "<h2 data-tb-align=\"center\">Title</h2>", "Title");

        await CaretAsync(notes, 0, 2);
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<h2 data-tb-align=\"center\">Ti</h2><h2 data-tb-align=\"center\">tle</h2>");
        await CaretAsync(notes, 1, 3);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("x");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<h2 data-tb-align=\"center\">Ti</h2><h2 data-tb-align=\"center\">tle</h2><p>x</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CtrlEnter_ShouldChangeNothing_WhenTheEditorAllowsNoPageBreaks(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>ab</p>", "ab");
        await page.EvaluateAsync("""
            () => document.addEventListener('keydown', event => {
                if (event.key === 'Enter') window.prevented = event.defaultPrevented;
            })
            """);

        await CaretAsync(notes, 0, 1);
        await page.Keyboard.PressAsync("ControlOrMeta+Enter");
        await page.Keyboard.TypeAsync("x");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>axb</p>");
        // Not every browser starts a paragraph on the key, so the editor stops any that would.
        Assert.True(await page.EvaluateAsync<bool>("() => window.prevented"));
    }

    public static TheoryData<string, string> LayoutCorpusSamples => new(AllBrowsers.Names.SelectMany(browser =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus"), "*.layout.expected.html")
            .Select(path => (browser, Path.GetFileName(path)[..^".layout.expected.html".Length]))));

    // Where alignment and page breaks are allowed, the engine keeps them as the .NET reader does.
    [Theory, MemberData(nameof(LayoutCorpusSamples))]
    public async Task Paste_ShouldReadAlignmentAndPageBreaksAsDotNetDoes_WhenALayoutCorpusSampleIsPasted(
        string browser, string sample)
    {
        var page = await OpenLayoutAsync(browser);
        var notes = Editor(page, "Notes");
        var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus", $"{sample}.html"));
        var expected = RichTextDocument.Parse(html, Layout).ToHtml();
        Assert.Contains(Break, expected);

        await CaretAsync(notes, 0, 0);
        await notes.EvaluateAsync(
            "editor => editor.addEventListener('tb-rich-text-change', event => window.sent = event.detail.html)");
        await PasteAsync(notes, html, "ignored");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(expected);
        Assert.Equal(expected, await page.EvaluateAsync<string>("() => window.sent"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Locator_ShouldAlignReadAndBreakTheParagraph_WhenItsLayoutHelpersAreCalled(string browser)
    {
        var page = await OpenLayoutAsync(browser);
        await SetAsync(page, "<h2>Title</h2><p>Line<br>two</p>", "two");
        var notes = page.Tb().RichTextEditor("Notes");

        await notes.AlignAsync("Title", RichTextAlignment.Center);
        await notes.AlignAsync("Line\ntwo", RichTextAlignment.Justify);
        await notes.InsertPageBreakAsync("Title");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            $"<h2 data-tb-align=\"center\">Title</h2>{Break}<p><br></p><p data-tb-align=\"justify\">Line<br>two</p>");
        Assert.Equal(RichTextAlignment.Center, await notes.AlignmentOfAsync("Title"));
        Assert.Equal(RichTextAlignment.Justify, await notes.AlignmentOfAsync("Line\ntwo"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => notes.AlignmentOfAsync("Missing"));

        await SetAsync(page, "<ul><li>Item</li></ul>", "Item");
        await Assert.ThrowsAsync<InvalidOperationException>(() => notes.AlignAsync("Item", RichTextAlignment.Center));
    }
}
