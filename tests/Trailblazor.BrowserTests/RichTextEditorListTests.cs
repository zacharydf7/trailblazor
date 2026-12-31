using static Trailblazor.BrowserTests.RichTextEditorTests;

namespace Trailblazor.BrowserTests;

public class RichTextEditorListTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Steps = "<ol><li>a</li></ol><p>x</p><ol start=\"2\"><li>b</li><li>c</li></ol>";

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Start_ShouldPassToTheNextItem_WhenTheListsFirstItemLeavesIt(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var value = page.GetByTestId("notes");
        const string list = "<p>x</p><ol start=\"5\"><li>b</li><li>c</li></ol>";

        foreach (var (key, first) in new[]
        {
            ("Backspace", "<p>b</p>"), ("Shift+Tab", "<p>b</p>"), ("ControlOrMeta+Shift+Digit7", "<p>b</p>"),
            ("ControlOrMeta+Alt+Digit2", "<h2>b</h2>"),
        })
        {
            var notes = await SetAsync(page, list, "xbc");
            await CaretAsync(notes, 1, 0);
            await page.Keyboard.PressAsync(key);
            await Expect(value).ToHaveTextAsync($"<p>x</p>{first}<ol start=\"5\"><li>c</li></ol>");
            await page.Keyboard.PressAsync("ControlOrMeta+z");
            await Expect(value).ToHaveTextAsync(list);
        }

        await CaretAsync(Editor(page, "Notes"), 0, 1);
        await page.Keyboard.PressAsync("Delete");
        await Expect(value).ToHaveTextAsync("<p>xb</p><ol start=\"5\"><li>c</li></ol>");

        // The items nested in the first one leave with it.
        var nested = await SetAsync(page, "<ol start=\"5\"><li>b<ul><li>n</li></ul></li><li>c</li></ol>", "bnc");
        await CaretAsync(nested, 0, 0);
        await page.Keyboard.PressAsync("Backspace");
        await Expect(value).ToHaveTextAsync("<p>b</p><ul><li>n</li></ul><ol start=\"5\"><li>c</li></ol>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Start_ShouldPassToTheNextItem_WhenABlockOrAnotherListIsAroundTheFirst(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var value = page.GetByTestId("notes");
        const string other = "<ol><li>x</li><li>y</li></ol><p>p</p>";

        foreach (var (list, text, block, offset, key, expected) in new[]
        {
            (other + "<ol><li>a</li></ol><p>q</p><ol start=\"2\"><li>b</li><li>c</li></ol>", "xypaqbc", 3, 0, "Backspace",
                other + "<p>a</p><p>q</p><ol><li>b</li><li>c</li></ol>"),
            ("<ol start=\"5\"><li>a</li></ol><h2>T</h2><ol start=\"6\"><li>b</li></ol>", "aTb", 0, 0, "Backspace",
                "<p>a</p><h2>T</h2><ol start=\"5\"><li>b</li></ol>"),
            ("<ul><li>m<ol><li>n</li></ol></li></ul><ol start=\"5\"><li>a</li><li>b</li></ol>", "mnab", 1, 1, "Delete",
                "<ul><li>m<ol><li>na</li></ol></li></ul><ol start=\"5\"><li>b</li></ol>"),
        })
        {
            var notes = await SetAsync(page, list, text);
            await CaretAsync(notes, block, offset);
            await page.Keyboard.PressAsync(key);
            await Expect(value).ToHaveTextAsync(expected);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Number_ShouldComeBack_WhenAnItemLeavesTheFrontOfItsListAndReturns(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var value = page.GetByTestId("notes");
        const string started = "<p>p</p><ol start=\"5\"><li>b</li><li>c</li></ol>";
        const string toggle = "ControlOrMeta+Shift+Digit7";

        foreach (var (list, text, block, leave, left, back) in new[]
        {
            (started, "pbc", 1, toggle, "<p>p</p><p>b</p><ol start=\"5\"><li>c</li></ol>", toggle),
            ("<ol><li>a</li></ol><hr><ol start=\"2\"><li>b</li><li>c</li></ol>", "abc", 2, toggle,
                "<ol><li>a</li></ol><hr><p>b</p><ol start=\"2\"><li>c</li></ol>", toggle),
            ("<ol><li>a</li></ol><ul><li>x</li></ul><ol start=\"2\"><li>b</li><li>c</li></ol>", "axbc", 2, "Tab",
                "<ol><li>a</li></ol><ul><li>x<ol><li>b</li></ol></li></ul><ol start=\"2\"><li>c</li></ol>", "Shift+Tab"),
        })
        {
            var notes = await SetAsync(page, list, text);
            await CaretAsync(notes, block, 0);
            await page.Keyboard.PressAsync(leave);
            await Expect(value).ToHaveTextAsync(left);
            await page.Keyboard.PressAsync(back);
            await Expect(value).ToHaveTextAsync(list);
        }

        // A number typed there instead is the one the list goes on from.
        var typed = await SetAsync(page, "<p>p</p><p>b</p><ol start=\"5\"><li>c</li></ol>", "pbc");
        await CaretAsync(typed, 1, 0);
        await page.Keyboard.TypeAsync("7. ");
        await Expect(value).ToHaveTextAsync("<p>p</p><ol start=\"7\"><li>b</li><li>c</li></ol>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Start_ShouldStayOnTheFirstItem_WhenTheItemsAfterItAreIndentedOrARuleGoesInBeforeIt(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var value = page.GetByTestId("notes");
        var notes = await SetAsync(page, "<p>x</p><ol start=\"5\"><li>b</li><li>c</li><li>d</li></ol>", "xbcd");

        await SelectAsync(notes, 1, 0, 2, 1);
        await page.Keyboard.PressAsync("Tab");
        await Expect(value).ToHaveTextAsync(
            "<p>x</p><ol start=\"5\"><li>b<ol><li>c</li></ol></li><li>d</li></ol>");
        await CaretAsync(notes, 1, 0);
        await Tool(notes, "Horizontal line").ClickAsync();

        await Expect(value).ToHaveTextAsync(
            "<p>x</p><hr><ol start=\"5\"><li>b<ol><li>c</li></ol></li><li>d</li></ol>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Numbers_ShouldGoOn_WhenABlockComesBetweenTwoItems(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var value = page.GetByTestId("notes");
        var notes = await SetAsync(page, "<ol><li>a</li><li>b</li><li>c</li></ol>", "abc");

        await CaretAsync(notes, 1, 1);
        await page.Keyboard.PressAsync("ControlOrMeta+Alt+Digit2");
        await Expect(value).ToHaveTextAsync("<ol><li>a</li></ol><h2>b</h2><ol start=\"2\"><li>c</li></ol>");
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+Digit7");
        await Expect(value).ToHaveTextAsync("<ol><li>a</li><li>b</li><li>c</li></ol>");
        await CaretAsync(notes, 1, 1);
        await Tool(notes, "Horizontal line").ClickAsync();
        await page.Keyboard.TypeAsync("n");

        await Expect(value).ToHaveTextAsync(
            "<ol><li>a</li><li>b</li></ol><hr><ol start=\"3\"><li>n</li><li>c</li></ol>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Numbers_ShouldFollow_WhenItemsComeAndGoInTheListAbove(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var value = page.GetByTestId("notes");
        var notes = await SetAsync(page, Steps + "<p>y</p><ol start=\"9\"><li>d</li></ol>", "axbcyd");

        await CaretAsync(notes, 0, 1);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("n");
        await Expect(value).ToHaveTextAsync("<ol><li>a</li><li>n</li></ol><p>x</p><ol start=\"3\"><li>b</li>"
            + "<li>c</li></ol><p>y</p><ol start=\"9\"><li>d</li></ol>");
        await Expect(notes.Locator("ol").Nth(1)).ToHaveAttributeAsync("start", "3");

        // With the text between them gone, the two lists are one.
        await SelectAsync(notes, 1, 1, 2, 1);
        await page.Keyboard.PressAsync("Delete");
        await Expect(value).ToHaveTextAsync("<ol><li>a</li><li>n</li><li>b</li><li>c</li></ol><p>y</p>"
            + "<ol start=\"9\"><li>d</li></ol>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Numbers_ShouldStay_WhenAnotherListStartsAmongTheItems(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<ol><li>a</li></ol><p>q</p><p>r</p><ol start=\"2\"><li>b</li></ol>", "aqrb");

        await CaretAsync(notes, 1, 1);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("1. s");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("t");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ol><li>a</li></ol><p>q</p><ol><li>s</li><li>t</li></ol>"
            + "<p>r</p><ol start=\"2\"><li>b</li></ol>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Numbers_ShouldGoOnWithTheFirstList_WhenAnItemOfTheNextJoinsItsLast(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<ol><li>a</li><li>b</li></ol><p>x</p><ol start=\"5\"><li>c</li><li>d</li></ol>",
            "abxcd");

        await SelectAsync(notes, 1, 1, 3, 0);
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ol><li>a</li><li>bc</li><li>d</li></ol>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Numbers_ShouldStartAgain_WhenAListCannotGoOnAtTheNextNumber(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<ol start=\"999999999\"><li>a</li><li>b</li></ol>", "ab");

        await CaretAsync(notes, 1, 0);
        await Tool(notes, "Horizontal line").ClickAsync();

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<ol start=\"999999999\"><li>a</li></ol><hr><ol><li>b</li></ol>");

        // An item that would only go on with the list below it does the same.
        await SetAsync(page, "<ol start=\"999999998\"><li>a</li><li>b</li><li>c<ol><li>k</li></ol></li><li>d</li></ol>",
            "abckd");
        await CaretAsync(notes, 2, 0);
        await page.Keyboard.PressAsync("ControlOrMeta+Alt+Digit2");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<ol start=\"999999998\"><li>a</li><li>b</li></ol><h2>c</h2><ol><li>k</li><li>d</li></ol>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NestedNumbers_ShouldStartAt1_WhenTheItemAboveThemMovesOutOfAListThatGoesOnBelow(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var value = page.GetByTestId("notes");
        var notes = await SetAsync(page,
            "<ol><li>a<ol><li>n</li><li>m<ol><li>k</li></ol></li><li>o</li></ol></li><li>b</li></ol>", "anmkob");

        await CaretAsync(notes, 2, 0);
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(value).ToHaveTextAsync(
            "<ol><li>a<ol><li>n</li></ol></li><li>m<ol><li>k</li><li>o</li></ol></li><li>b</li></ol>");
        await CaretAsync(notes, 4, 1);
        await page.Keyboard.TypeAsync("x");

        await Expect(value).ToHaveTextAsync(
            "<ol><li>a<ol><li>n</li></ol></li><li>m<ol><li>k</li><li>ox</li></ol></li><li>b</li></ol>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Numbers_ShouldStay_WhenAWordOfAnItemIsDraggedOutOfTheList(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>x</p><p>y</p><ol><li>a b</li><li>c</li></ol>", "xya bc");

        await SelectAsync(notes, 2, 2, 2, 3);
        await notes.DispatchEventAsync("dragstart", new { bubbles = true });
        await DropAtStartAsync(notes, null);

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<ol><li>bx</li></ol><p>y</p><ol><li>a&nbsp;</li><li>c</li></ol>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Start_ShouldBeTheNumberTyped_WhenANumberAndAPeriodStartAParagraph(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>a</p><p>b</p><p>c</p><p>d</p>", "abcd");
        var value = page.GetByTestId("notes");
        const string started = "<ol start=\"5\"><li>a</li><li>b</li><li>c</li></ol>";

        // "1." and the list's next number both go on with the list above.
        foreach (var (block, start) in new[] { (0, "5. "), (1, "1. "), (2, "7. "), (3, "3. ") })
        {
            await CaretAsync(notes, block, 0);
            await page.Keyboard.TypeAsync(start);
        }

        await Expect(value).ToHaveTextAsync(started + "<ol start=\"3\"><li>d</li></ol>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(value).ToHaveTextAsync(started + "<p>3. d</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldGoOnWithTheItemsListOrKeepItsStart_WhenAListIsPastedIntoALine(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var value = page.GetByTestId("notes");

        var notes = await SetAsync(page, "<ol start=\"5\"><li>x</li><li>y</li></ol>", "xy");
        await CaretAsync(notes, 0, 1);
        await PasteAsync(notes, "<ol><li>a<h2>T</h2></li><li>b</li></ol>", "");
        await Expect(value).ToHaveTextAsync("<ol start=\"5\"><li>xa</li></ol><h2>T</h2><ol start=\"6\"><li>b</li>"
            + "<li>y</li></ol>");

        // A list above it doesn't change its numbers.
        const string other = "<ol><li>1</li><li>2</li></ol><p>x";
        foreach (var (pasted, start) in new[] { ("<ol start=\"4\">", "<ol start=\"4\">"), ("<ol>", "<ol>") })
        {
            await SetAsync(page, other + "</p>", "12x");
            await CaretAsync(notes, 2, 1);
            await PasteAsync(notes, pasted + "<li>a</li><li>b</li></ol>", "");
            await Expect(value).ToHaveTextAsync($"{other}a</p>{start}<li>b</li></ol>");
        }

        // An item nested where it lands doesn't count in the list of the item after it.
        await SetAsync(page, "<ul><li>x</li><li>y</li></ul>", "xy");
        await CaretAsync(notes, 1, 0);
        await PasteAsync(notes, "<ol><li><ol><li>a</li></ol></li><li>b</li></ol>", "");
        await Expect(value).ToHaveTextAsync("<ul><li>x<ol><li>a</li></ol></li></ul><ol><li>by</li></ol>");
        await SetAsync(page, "<ol><li>x</li><li>y</li><li>z</li><li>w</li></ol>", "xyzw");
        await CaretAsync(notes, 1, 0);
        await PasteAsync(notes, "<ol><li><ol><li>a</li></ol></li></ol>", "");
        await Expect(value).ToHaveTextAsync("<ol><li>x<ol><li>ay</li></ol></li><li>z</li><li>w</li></ol>");

        // One that starts at the next number of the list above goes on with it.
        await SetAsync(page, other + "</p><p><br></p>", "12x");
        await CaretAsync(notes, 3, 0);
        await PasteAsync(notes, "<ol start=\"3\"><li>a</li></ol>", "");
        await CaretAsync(notes, 1, 0);
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+Digit7");
        await Expect(value).ToHaveTextAsync(
            "<ol><li>1</li></ol><p>2</p><p>x</p><ol start=\"2\"><li>a</li></ol>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldLeaveAnItemWhereItIs_WhenTheSelectionEndsAtItsStart(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<ul><li>a</li><li>b</li><li>c</li></ul>", "c");
        await SelectAsync(notes, 1, 0, 2, 0);

        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a<ul><li>b</li></ul></li><li>c</li></ul>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Backspace_ShouldMakeTheFirstHeadingAParagraph_WhenPressedAtItsStart(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<h2>one</h2><p>next</p>", "next");
        await CaretAsync(notes, 0, 0);

        await page.Keyboard.PressAsync("Backspace");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one</p><p>next</p>");
    }
}
