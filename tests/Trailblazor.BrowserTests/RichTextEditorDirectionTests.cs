using Trailblazor.Testing.Playwright;
using static Trailblazor.BrowserTests.RichTextEditorTests;

namespace Trailblazor.BrowserTests;

public class RichTextEditorDirectionTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Letter = "<p>Dear Layla,</p><p dir=\"rtl\">عنوان</p>"
        + "<p data-tb-align=\"end\" dir=\"rtl\">نهاية</p><p data-tb-align=\"end\">June 2026</p>";

    // What the editor keeps: the default blocks, alignment and direction.
    private static readonly RichTextSchema Directed = new() { Alignment = true, Direction = true };

    private static ILocator Tool(ILocator notes, string name) =>
        notes.Locator("xpath=ancestor::*[@data-part='editor']").Locator("[data-part=toolbar]")
            .GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    // Which side of its box a paragraph's text sits on.
    private static Task<string> SideAsync(ILocator paragraph) => paragraph.EvaluateAsync<string>("""
        paragraph => {
            const range = document.createRange();
            range.selectNodeContents(paragraph);
            const text = range.getBoundingClientRect();
            const box = paragraph.getBoundingClientRect();
            return text.left - box.left < box.right - text.right ? 'left' : 'right';
        }
        """);

    private static async Task<string[]> SidesAsync(ILocator paragraphs)
    {
        var sides = new List<string>();
        for (var i = 0; i < await paragraphs.CountAsync(); i++)
        {
            sides.Add(await SideAsync(paragraphs.Nth(i)));
        }

        return [.. sides];
    }

    // Opens the page and collects the commands the script reports for telemetry.
    private async Task<IPage> OpenDirectionAsync(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-direction");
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
    public async Task MixedDocument_ShouldKeepEachParagraphOnItsSide_WhenShownInTheEditorAndOutsideIt(string browser)
    {
        var page = await OpenDirectionAsync(browser);
        var notes = await SetAsync(page, Letter, "June 2026");

        // The Arabic paragraph aligned to its start is on the right, and the one aligned to its end on the left, in
        // the left-to-right page as in the editor.
        string[] sides = ["left", "right", "left", "right"];
        await Expect(page.GetByTestId("shown").Locator("p")).ToHaveCountAsync(4);
        Assert.Equal(sides, await SidesAsync(notes.Locator("p")));
        Assert.Equal(sides, await SidesAsync(page.GetByTestId("shown").Locator("p")));
        await Expect(notes.Locator("p").Nth(1)).ToHaveCSSAsync("direction", "rtl");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Auto_ShouldRunTheWayItsFirstLetterDoes_WhenArabicIsTypedIntoAParagraphWithoutADirection(
        string browser)
    {
        var page = await OpenDirectionAsync(browser);
        var notes = await SetAsync(page, "<p>Dear Layla,</p><p>x</p>", "Dear Layla,");

        await SelectAsync(notes, 1, 0, 1, 1);
        await page.Keyboard.TypeAsync("عنوان");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>Dear Layla,</p><p>عنوان</p>");
        await Expect(notes.Locator("p").Nth(1)).ToHaveAttributeAsync("dir", "auto");
        Assert.Equal(["left", "right"], await SidesAsync(notes.Locator("p")));
        // Written without a direction, it follows the page it's shown in.
        Assert.Equal(["left", "left"], await SidesAsync(page.GetByTestId("shown").Locator("p")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Auto_ShouldFollowTheEditor_WhenAParagraphWithoutADirectionHasNoLetter(string browser)
    {
        var page = await OpenDirectionAsync(browser);
        var notes = Editor(page, "Arabic notes");

        // dir="auto" would run digits or an empty line left to right, so in a right-to-left editor they stay on the
        // right, with the caret where the next Arabic letter goes.
        await Expect(notes).ToHaveAttributeAsync("data-ready", "");
        Assert.False(await notes.Locator("p").EvaluateAsync<bool>("p => p.hasAttribute('dir')"));
        await Expect(notes.Locator("p")).ToHaveCSSAsync("direction", "rtl");
        Assert.Equal("right", await SideAsync(notes.Locator("p")));
        await CaretAsync(notes, 0, 4);
        await page.Keyboard.PressAsync("Enter");
        await Expect(notes.Locator("p")).ToHaveCountAsync(2);
        await Expect(notes.Locator("p").Nth(1)).ToHaveCSSAsync("direction", "rtl");

        // A letter brings dir="auto" back, so English typed there runs left to right.
        await page.Keyboard.TypeAsync("Hello");
        await Expect(page.GetByTestId("arabic")).ToHaveTextAsync("<p>2026</p><p>Hello</p>");
        await Expect(notes.Locator("p").Nth(1)).ToHaveAttributeAsync("dir", "auto");
        Assert.Equal(["right", "left"], await SidesAsync(notes.Locator("p")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Auto_ShouldKeepTheParagraphsText_WhenTypingItsFirstLetterGivesItDirAuto(string browser)
    {
        var page = await OpenDirectionAsync(browser);
        var notes = Editor(page, "Arabic notes");

        // Only the attribute changes, so the text node the browser typed into, and the caret in it, stay.
        await CaretAsync(notes, 0, 4);
        await notes.Locator("p").EvaluateAsync("p => window.kept = p.firstChild");
        await page.Keyboard.TypeAsync("a");

        await Expect(page.GetByTestId("arabic")).ToHaveTextAsync("<p>2026a</p>");
        await Expect(notes.Locator("p")).ToHaveAttributeAsync("dir", "auto");
        Assert.True(await notes.Locator("p").EvaluateAsync<bool>("p => p.firstChild === window.kept"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Direction_ShouldSetAndToggleTheSelectedParagraphs_WhenADirectionButtonIsClicked(string browser)
    {
        var page = await OpenDirectionAsync(browser);
        var notes = await SetAsync(page, "<h2>عنوان</h2><p data-tb-align=\"end\">نص</p><ul><li>Item</li></ul>",
            "Item");

        // A list item can't have a direction, so only the heading and the paragraph take it, keeping the alignment.
        await SelectAsync(notes, 0, 0, 2, 4);
        await Tool(notes, "Right-to-left").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h2 dir=\"rtl\">عنوان</h2>"
            + "<p data-tb-align=\"end\" dir=\"rtl\">نص</p><ul><li>Item</li></ul>");
        await Expect(Tool(notes, "Right-to-left")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(Tool(notes, "Left-to-right")).ToHaveAttributeAsync("aria-pressed", "false");

        // Left-to-right replaces it, and pressing it again takes the direction off.
        await CaretAsync(notes, 0, 2);
        await Tool(notes, "Left-to-right").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h2 dir=\"ltr\">عنوان</h2>"
            + "<p data-tb-align=\"end\" dir=\"rtl\">نص</p><ul><li>Item</li></ul>");
        await Tool(notes, "Left-to-right").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h2>عنوان</h2>"
            + "<p data-tb-align=\"end\" dir=\"rtl\">نص</p><ul><li>Item</li></ul>");
        await Expect(Tool(notes, "Left-to-right")).ToHaveAttributeAsync("aria-pressed", "false");

        // In a list item both buttons are off and do nothing, and undo brings the direction back.
        await CaretAsync(notes, 2, 2);
        await Expect(Tool(notes, "Right-to-left")).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(Tool(notes, "Left-to-right")).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(Tool(notes, "Right-to-left")).ToHaveAttributeAsync("aria-disabled", "true");
        await Tool(notes, "Right-to-left").ClickAsync(new() { Force = true });
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h2>عنوان</h2>"
            + "<p data-tb-align=\"end\" dir=\"rtl\">نص</p><ul><li>Item</li></ul>");
        Assert.Equal(3, await page.EvaluateAsync<int>("() => window.used.length"));
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h2 dir=\"ltr\">عنوان</h2>"
            + "<p data-tb-align=\"end\" dir=\"rtl\">نص</p><ul><li>Item</li></ul>");
        Assert.Equal(["direction", "direction", "direction"], await page.EvaluateAsync<string[]>("() => window.used"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldStartTheNextParagraphWithTheSameDirection_WhenPressedInAParagraphWithOne(
        string browser)
    {
        var page = await OpenDirectionAsync(browser);
        var notes = await SetAsync(page, "<h2 dir=\"rtl\">عنوان</h2><p dir=\"rtl\">سطر</p>", "سطر");

        await CaretAsync(notes, 1, 3);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("ثان");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<h2 dir=\"rtl\">عنوان</h2><p dir=\"rtl\">سطر</p><p dir=\"rtl\">ثان</p>");

        // A heading split at its end goes on as a plain paragraph, in the heading's direction.
        await CaretAsync(notes, 0, 5);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("أول");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<h2 dir=\"rtl\">عنوان</h2><p dir=\"rtl\">أول</p><p dir=\"rtl\">سطر</p><p dir=\"rtl\">ثان</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldGiveEachParagraphTheCaretsDirectionOrItsOwn_WhenPastedIntoAParagraphWithOne(
        string browser)
    {
        var page = await OpenDirectionAsync(browser);
        var notes = await SetAsync(page, "<p dir=\"rtl\">سطرين</p>", "سطرين");

        // Plain lines take the caret paragraph's direction.
        await CaretAsync(notes, 0, 2);
        await PasteAsync(notes, null, "a\nb");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p dir=\"rtl\">سطa</p><p dir=\"rtl\">bرين</p>");

        // The first pasted paragraph joins the caret's and takes its direction; the others keep their own, or take
        // the caret's when they have none.
        await CaretAsync(notes, 1, 1);
        await PasteAsync(notes, "<p dir=\"ltr\">x</p><p dir=\"ltr\">y</p><p>z</p>", "ignored");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p dir=\"rtl\">سطa</p><p dir=\"rtl\">bx</p>"
            + "<p dir=\"ltr\">y</p><p dir=\"rtl\">zرين</p>");

        // A rule pasted at a heading's end leaves a plain paragraph after it, in the heading's direction.
        notes = await SetAsync(page, "<h2 dir=\"rtl\">عنوان</h2>", "عنوان");
        await CaretAsync(notes, 0, 5);
        await PasteAsync(notes, "<hr>", "ignored");
        await page.Keyboard.TypeAsync("ثان");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<h2 dir=\"rtl\">عنوان</h2><hr><p dir=\"rtl\">ثان</p>");
    }

    public static TheoryData<string, string> DirectionCorpusSamples => new(AllBrowsers.Names.SelectMany(browser =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus"), "*.direction.expected.html")
            .Select(path => (browser, Path.GetFileName(path)[..^".direction.expected.html".Length]))));

    // Where directions are allowed, the engine keeps them as the .NET reader does.
    [Theory, MemberData(nameof(DirectionCorpusSamples))]
    public async Task Paste_ShouldReadDirectionsAsDotNetDoes_WhenADirectionCorpusSampleIsPasted(string browser,
        string sample)
    {
        var page = await OpenDirectionAsync(browser);
        var notes = Editor(page, "Notes");
        var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus", $"{sample}.html"));
        var expected = RichTextDocument.Parse(html, Directed).ToHtml();
        Assert.Contains("dir=\"rtl\"", expected);

        await CaretAsync(notes, 0, 0);
        await PasteAsync(notes, html, "ignored");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(expected);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Locator_ShouldSetAndReadTheDirection_WhenItsDirectionHelpersAreCalled(string browser)
    {
        var page = await OpenDirectionAsync(browser);
        await SetAsync(page, "<h2>Title</h2><p>Line<br>two</p><p dir=\"ltr\">Last</p>", "Last");
        var notes = page.Tb().RichTextEditor("Notes");

        await notes.SetDirectionAsync("Title", RichTextDirection.RightToLeft);
        await notes.SetDirectionAsync("Line\ntwo", RichTextDirection.LeftToRight);
        await notes.SetDirectionAsync("Last", RichTextDirection.Auto);

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<h2 dir=\"rtl\">Title</h2><p dir=\"ltr\">Line<br>two</p><p>Last</p>");
        Assert.Equal(RichTextDirection.RightToLeft, await notes.DirectionOfAsync("Title"));
        Assert.Equal(RichTextDirection.LeftToRight, await notes.DirectionOfAsync("Line\ntwo"));
        Assert.Equal(RichTextDirection.Auto, await notes.DirectionOfAsync("Last"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => notes.DirectionOfAsync("Missing"));

        await SetAsync(page, "<ul><li>Item</li></ul>", "Item");
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => notes.SetDirectionAsync("Item", RichTextDirection.RightToLeft));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ArrowKey_ShouldFollowTheParagraphsDirection_WhenItStepsOverARule(string browser)
    {
        var page = await OpenDirectionAsync(browser);
        var notes = await SetAsync(page, "<p dir=\"rtl\">سطر</p><hr><p>b</p>", "b");

        // At the end of right-to-left text, Left moves on, past the rule, to the next paragraph.
        await CaretAsync(notes, 0, 3);
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.TypeAsync("x");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p dir=\"rtl\">سطر</p><hr><p>xb</p>");
    }
}
