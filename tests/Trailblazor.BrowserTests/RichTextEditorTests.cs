using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class RichTextEditorTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Value_ShouldStayAsItWasStoredUntilTheFirstEdit_WhenItIsWrittenAnotherWay(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = page.GetByRole(AriaRole.Textbox, new() { Name = "Notes" });
        await Expect(notes).ToHaveAttributeAsync("data-ready", "");
        var source = page.GetByRole(AriaRole.Textbox, new() { Name = "Source" });
        await source.FillAsync("<div>Ridge <b>loop</b></div>");
        await page.GetByRole(AriaRole.Button, new() { Name = "Set notes" }).ClickAsync();
        await Expect(notes).ToHaveTextAsync("Ridge loop");

        // Moving the caret and leaving the editor change nothing.
        await notes.ClickAsync();
        await page.Keyboard.PressAsync("Control+End");
        await source.FocusAsync();
        await page.WaitForTimeoutAsync(300);
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<div>Ridge <b>loop</b></div>");
        await notes.ClickAsync();
        await page.Keyboard.PressAsync("Control+End");
        await page.Keyboard.TypeAsync("s");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>Ridge <strong>loops</strong></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Count_ShouldFollowTypingAndAnnounceTheCharactersLeft_WhenTheEditorShowsACount(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-count");
        var report = page.GetByRole(AriaRole.Textbox, new() { Name = "Trail report" });
        await Expect(report).ToHaveAttributeAsync("data-ready", "");
        var shown = page.Locator("[data-part=count-shown]");
        await Expect(shown).ToHaveTextAsync("4 / 25");

        await report.ClickAsync();
        await page.Keyboard.PressAsync("Control+End");
        await page.Keyboard.TypeAsync("s");
        // Wait for this count: keys that land together cross the threshold in one update and would announce a later count.
        await Expect(shown).ToHaveTextAsync("5 / 25");
        // A new paragraph's break isn't counted, as it isn't in .NET.
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("Ridge");

        await Expect(shown).ToHaveTextAsync("10 / 25");
        await Expect(page.Locator("[data-part=polite]").GetByText("20 characters left.", new() { Exact = true }))
            .ToHaveCountAsync(1);
        await Expect(page.GetByTestId("report")).ToHaveTextAsync("<p>Pine</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Count_ShouldFollowAPasteAndAnnounceTheCharactersLeft_WhenTheEditorShowsACount(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-count");
        var report = page.GetByRole(AriaRole.Textbox, new() { Name = "Trail report" });
        await Expect(report).ToHaveAttributeAsync("data-ready", "");
        await report.ClickAsync();
        await page.Keyboard.PressAsync("Control+End");

        // The editor puts pasted text in itself, so the browser sends no input event for it.
        await report.EvaluateAsync("""
            area => {
                const data = new DataTransfer();
                data.setData('text/plain', ' Hollow loop');
                const paste = new ClipboardEvent('paste', { bubbles: true, cancelable: true });
                Object.defineProperty(paste, 'clipboardData', { value: data });
                area.dispatchEvent(paste);
            }
            """);

        await Expect(page.Locator("[data-part=count-shown]")).ToHaveTextAsync("16 / 25");
        await Expect(page.Locator("[data-part=polite]").GetByText("9 characters left.", new() { Exact = true }))
            .ToHaveCountAsync(1);
        // Undo goes through the editor too.
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.Locator("[data-part=count-shown]")).ToHaveTextAsync("4 / 25");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Source_ShouldShowWhatWasTypedAndPutItsEditsBack_WhenTheSourceButtonIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-source");
        var notes = page.GetByRole(AriaRole.Textbox, new() { Name = "Trail notes" });
        await Expect(notes).ToHaveAttributeAsync("data-ready", "");
        var toggle = page.GetByRole(AriaRole.Button, new() { Name = "HTML source" });
        await notes.ClickAsync();
        await page.Keyboard.PressAsync("Control+End");
        await page.Keyboard.TypeAsync(" Hollow");

        // The text hasn't left the editor yet, so the button has it sent first.
        await toggle.ClickAsync();
        var source = page.Locator("[data-part=source]");
        await Expect(source).ToHaveValueAsync("<p>Pine Hollow</p>");
        await source.FillAsync("<p><em>Ridge</em> <span style=\"color: red\">loop</span></p>");
        await toggle.ClickAsync();

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><em>Ridge</em> loop</p>");
        await Expect(notes).ToBeVisibleAsync();
        await Expect(notes.Locator("em")).ToHaveTextAsync("Ridge");
        await Expect(toggle).ToHaveAttributeAsync("aria-pressed", "false");
        // The buttons come back on, except those that do nothing in a paragraph.
        await Expect(Tool(notes, "Quote")).Not.ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(Tool(notes, "Indent")).ToHaveAttributeAsync("aria-disabled", "true");
    }

    // The host keeps Blazor Server's default limit of 32 KB for a message, and a longer one ends the connection.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Source_ShouldReachTheApp_WhenItsTextTakesSeveralMessages(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-source");
        var notes = page.GetByRole(AriaRole.Textbox, new() { Name = "Trail notes" });
        await Expect(notes).ToHaveAttributeAsync("data-ready", "");
        var toggle = page.GetByRole(AriaRole.Button, new() { Name = "HTML source" });
        await toggle.ClickAsync();
        var html = $"<p>{string.Concat(Enumerable.Repeat("Loop \U0001F97E 長い ", 5_000))}end</p>";

        await page.Locator("[data-part=source]").FillAsync(html);
        await toggle.ClickAsync();

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(html);
        await Expect(notes).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Source_ShouldShowWhatWasKept_WhenItsHtmlReadsBackAsTheValueItHad(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-source");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Trail notes" }))
            .ToHaveAttributeAsync("data-ready", "");
        await page.GetByRole(AriaRole.Button, new() { Name = "HTML source" }).ClickAsync();
        var source = page.Locator("[data-part=source]");
        await Expect(source).ToHaveValueAsync("<p>Pine</p>");

        // Clicking the label goes to the source while it shows.
        await page.GetByText("Trail notes", new() { Exact = true }).ClickAsync();
        await Expect(source).ToBeFocusedAsync();
        await source.FillAsync("<p><span style=\"color: red\">Pine</span><script>x()</script></p>");
        await source.BlurAsync();

        await Expect(page.Locator("[data-part=source]")).ToHaveValueAsync("<p>Pine</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldLandAsShownAndTakeTheMarksBefore_WhenTypingInsideAndAfterAMarkedRun(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p><strong>bold</strong> plain</p>", "bold plain");

        await CaretAsync(notes, 0, 2);
        await page.Keyboard.TypeAsync("x");
        await CaretAsync(notes, 0, 5);
        await page.Keyboard.TypeAsync("er");
        await CaretAsync(notes, 0, 8);
        await page.Keyboard.TypeAsync("<&");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><strong>boxlder</strong> &lt;&amp;plain</p>");
        await Expect(notes).ToHaveTextAsync("boxlder <&plain");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldPlaceTheTextAtTheCaret_WhenTheSameCharacterRepeatsAcrossAMarkBoundary(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p><strong>a</strong>a</p>", "aa");

        await CaretAsync(notes, 0, 1);
        await page.Keyboard.TypeAsync("a");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><strong>aa</strong>a</p>");
        await page.Keyboard.PressAsync("Backspace");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><strong>a</strong>a</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Formats_ShouldApplyAndRemove_WhenEachButtonIsPressedOverARange(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>one two</p>", "one two");

        foreach (var (name, tag) in new[]
        {
            ("Bold", "strong"), ("Italic", "em"), ("Underline", "u"), ("Strikethrough", "s"), ("Subscript", "sub"),
            ("Superscript", "sup"), ("Highlight", "mark"),
        })
        {
            await SelectAsync(notes, 0, 4, 0, 7);
            await Tool(notes, name).ClickAsync();
            await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>one <{tag}>two</{tag}></p>");
            await Expect(Tool(notes, name)).ToHaveAttributeAsync("aria-pressed", "true");
            await Tool(notes, name).ClickAsync();
            await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one two</p>");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Formats_ShouldShowMixedAndApplyToAll_WhenAPartlyFormattedSelectionIsMadeWithTheKeyboard(
        string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p><strong>one</strong> two</p>", "one two");

        await CaretAsync(notes, 0, 0);
        await page.Keyboard.PressAsync("Shift+End");
        await Expect(Tool(notes, "Bold")).ToHaveAttributeAsync("aria-pressed", "mixed");
        await Tool(notes, "Bold").ClickAsync();

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><strong>one two</strong></p>");
        await Expect(Tool(notes, "Bold")).ToHaveAttributeAsync("aria-pressed", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Shortcuts_ShouldToggleEachFormat_WhenPressedOverARangeOrBeforeTyping(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>word</p>", "word");

        await SelectAsync(notes, 0, 0, 0, 4);
        foreach (var key in new[] { "b", "i", "u", "Shift+X" })
        {
            await page.Keyboard.PressAsync($"ControlOrMeta+{key}");
        }

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><strong><em><u><s>word</s></u></em></strong></p>");
        await CaretAsync(notes, 0, 4);
        await page.Keyboard.PressAsync("ControlOrMeta+b");
        await page.Keyboard.PressAsync("ControlOrMeta+.");
        await page.Keyboard.TypeAsync("2");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p><strong><em><u><s>word</s></u></em></strong><em><u><s><sup>2</sup></s></u></em></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Formats_ShouldBeSaid_WhenAKeyOrAButtonSetsThem(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>word</p>", "word");
        await SelectAsync(notes, 0, 0, 0, 4);

        // A button gives the focus back to the text before it acts, so its own pressed state isn't heard.
        await page.GetByRole(AriaRole.Toolbar).First.GetByRole(AriaRole.Button, new() { Name = "Italic" }).ClickAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+i");
        await page.Keyboard.PressAsync("ControlOrMeta+b");
        await page.Keyboard.PressAsync("ControlOrMeta+\\");
        await page.Keyboard.PressAsync("ControlOrMeta+Alt+1");

        await Expect(page.Tb().Announcements.Polite).ToHaveTextAsync(
            ["Italic on", "Italic off", "Bold on", "Formatting cleared", "Heading 1"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Blocks_ShouldBeSaid_WhenTypingOrAKeyStartsOrEndsThem(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        await SelectAsync(await SetAsync(page, "<p>word</p>", "word"), 0, 0, 0, 4);

        // A quote that Backspace ends, and a list whose empty item Enter ends.
        await page.Keyboard.TypeAsync("> ");
        await page.Keyboard.PressAsync("Backspace");
        await page.Keyboard.TypeAsync("- one");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Enter");

        // A panel in a window of its own has already said that it opened.
        await Expect(page.Tb().Announcements.Polite.Filter(new() { HasNotText = "opened in a new window" }))
            .ToHaveTextAsync(["Quote", "Paragraph", "Bulleted list", "Paragraph"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Shortcuts_ShouldTakeCommand_WhenChromiumOnAMacReportsItsPlatformAsMacOS(string browser)
    {
        Assert.SkipWhen(Popped, LeavesThePage);
        var page = await OpenAsync(browser, "/rich-text-editor");
        await page.AddInitScriptAsync("""
            Object.defineProperty(navigator, 'userAgentData', { get: () => ({ platform: 'macOS' }) });
            """);
        await page.ReloadAsync();
        await page.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        var notes = await SetAsync(page, "<p>word</p>", "word");

        await SelectAsync(notes, 0, 0, 0, 4);
        await page.Keyboard.PressAsync("Meta+b");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><strong>word</strong></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Formats_ShouldOfferOnlyThoseAllowed_WhenTheEditorAllowsSome(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var formula = Editor(page, "Formula");

        await CaretAsync(formula, 0, 0);
        await page.Keyboard.PressAsync("ControlOrMeta+b");
        await page.Keyboard.TypeAsync("H");
        await page.Keyboard.PressAsync("ControlOrMeta+,");
        await page.Keyboard.TypeAsync("2");
        await PasteAsync(formula, "<b>O</b>", "O");

        await Expect(page.GetByTestId("formula")).ToHaveTextAsync("<p>H<sub>2</sub>O</p>");
        // Undo, Redo, Subscript, Superscript and Clear formatting.
        await Expect(formula.Locator("xpath=ancestor::*[@data-part='editor']").GetByRole(AriaRole.Button))
            .ToHaveCountAsync(5);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paragraphs_ShouldSplitBreakAndJoin_WhenEnterShiftEnterBackspaceAndDeleteArePressed(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>onetwo</p>", "onetwo");

        await CaretAsync(notes, 0, 3);
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one</p><p>two</p>");
        await page.Keyboard.PressAsync("Backspace");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>onetwo</p>");
        await page.Keyboard.PressAsync("Shift+Enter");
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one<br>xtwo</p>");
        await page.Keyboard.PressAsync("Enter");
        await CaretAsync(notes, 0, 5);
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one<br>xtwo</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Deleting_ShouldMergeParagraphsAndLeaveAnEmptyValue_WhenRangesAndEverythingAreDeleted(
        string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>one</p><p>two</p><p><strong>three</strong></p>", "one");

        await SelectAsync(notes, 0, 1, 2, 2);
        await page.Keyboard.TypeAsync("X");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>oX<strong>ree</strong></p>");
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("Backspace");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("");
        await page.Keyboard.TypeAsync("y");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>y</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Undo_ShouldUndoAndRedoInWordSizedStepsAndRestoreTheSelection_WhenItsShortcutsArePressed(
        string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = Editor(page, "Notes");

        await CaretAsync(notes, 0, 0);
        await page.Keyboard.TypeAsync("one two");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one&nbsp;</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one two</p>");
        await SelectAsync(notes, 0, 0, 0, 3);
        await page.Keyboard.PressAsync("ControlOrMeta+b");
        await CaretAsync(notes, 0, 7);
        await page.Keyboard.PressAsync("ControlOrMeta+z");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one two</p>");
        Assert.Equal("one", await page.EvaluateAsync<string>("() => getSelection().toString()"));
        await page.Keyboard.PressAsync("ControlOrMeta+y");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><strong>one</strong> two</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Undo_ShouldKeepWhatWasTypedElsewhere_WhenTheCaretMovedBetweenTheTwo(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>one</p><p>two</p>", "one");
        await CaretAsync(notes, 0, 3);
        await page.Keyboard.TypeAsync("ab");

        await CaretAsync(notes, 1, 3);
        await page.Keyboard.TypeAsync("cd");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>oneab</p><p>twocd</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>oneab</p><p>two</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Undo_ShouldBringBackEveryParagraphInOneStep_WhenTypingReplacedThem(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>one</p><p>two</p>", "one");
        await SelectAsync(notes, 0, 1, 1, 1);
        await page.Keyboard.TypeAsync("xyz");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>oxyzwo</p>");

        await page.Keyboard.PressAsync("ControlOrMeta+z");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one</p><p>two</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldKeepOnlyTheFormats_WhenPastingFromWordAndHostileHtml(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = Editor(page, "Notes");

        await CaretAsync(notes, 0, 0);
        await PasteAsync(notes, "<p class=MsoNormal><b>Bold</b> <span style=\"font-style:italic\">it</span></p>"
            + "<img src=x onerror=\"window.pwned = 1\"><script>window.pwned = 1</script><h2>Next</h2>", "ignored");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p><strong>Bold</strong> <em>it</em></p><h2>Next</h2>");
        Assert.Equal(0, await notes.Locator("img, script").CountAsync());
        Assert.True(await page.EvaluateAsync<bool>("() => window.pwned === undefined"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldPastePlainText_WhenTheClipboardHasOnlyTextOrShiftIsHeld(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p><strong>ab</strong></p>", "ab");

        await CaretAsync(notes, 0, 1);
        await PasteAsync(notes, null, "one\ntwo");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p><strong>aone</strong></p><p><strong>twob</strong></p>");
        await CaretAsync(notes, 0, 0);
        await notes.DispatchEventAsync("keydown",
            new { key = "V", ctrlKey = true, metaKey = true, shiftKey = true, bubbles = true });
        await PasteAsync(notes, "<em>x</em>", "x");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p><strong>xaone</strong></p><p><strong>twob</strong></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drop_ShouldMoveDraggedTextAndCleanDroppedHtml_WhenTextIsDropped(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>alpha beta</p>", "alpha beta");

        await SelectAsync(notes, 0, 6, 0, 10);
        await notes.DispatchEventAsync("dragstart", new { bubbles = true });
        await DropAtStartAsync(notes, null);
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>betaalpha&nbsp;</p>");
        await DropAtStartAsync(notes, "<b>x</b><script>window.pwned = 1</script>");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><strong>x</strong>betaalpha&nbsp;</p>");
        Assert.True(await page.EvaluateAsync<bool>("() => window.pwned === undefined"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keyboard_ShouldLeaveTheEditorOnTabAndMoveAlongTheToolbarOnArrows_WhenNavigating(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = Editor(page, "Notes");

        await CaretAsync(notes, 0, 0);
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Source" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(notes).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Tool(notes, "Undo")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Tool(notes, "Redo")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");

        await Expect(Tool(notes, "Clear formatting")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Label_ShouldFocusTheEditor_WhenClicked(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var summary = Editor(page, "Summary");
        await Expect(summary).ToHaveAttributeAsync("data-ready", "");

        await page.Locator("label", new() { HasText = "Summary" }).ClickAsync();

        await Expect(summary).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Summary_ShouldSendTheValue_WhenFocusLeavesTheEditor(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var summary = Editor(page, "Summary");

        await CaretAsync(summary, 0, 0);
        await page.Keyboard.TypeAsync("Short");
        await Expect(page.GetByTestId("summary")).ToBeEmptyAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByTestId("summary")).ToHaveTextAsync("<p>Short</p>");
    }

    // A drop needs no focus, so it reaches an editor that nobody can type in.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Disabled_ShouldKeepItsText_WhenSomethingIsDroppedOnIt(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var archived = Editor(page, "Archived");
        await Expect(archived).ToHaveAttributeAsync("data-ready", "");

        // The editor finds where a drop goes only on the visible part of the page.
        await archived.ScrollIntoViewIfNeededAsync();
        await DropAtStartAsync(archived, "<p>Dropped</p>");

        // Longer than an editor takes to draw a drop it accepts.
        await page.WaitForTimeoutAsync(300);
        await Expect(archived).ToHaveTextAsync("Old");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ReadOnly_ShouldKeepItsTextButLetItBeSelected_WhenTheUserTriesToEditIt(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var approved = Editor(page, "Approved");

        await CaretAsync(approved, 0, 4);
        await page.Keyboard.TypeAsync("x");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Backspace");
        await PasteAsync(approved, null, "pasted");
        await page.Keyboard.PressAsync("ControlOrMeta+a");

        await Expect(approved).ToHaveTextAsync("Read only");
        Assert.Equal("Read only", await page.EvaluateAsync<string>("() => getSelection().toString()"));
        await Expect(approved.Locator("xpath=ancestor::*[@data-part='editor']").GetByRole(AriaRole.Button).First)
            .ToBeDisabledAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ReadBack_ShouldKeepEachWordsMarks_WhenTheBrowserRewritesSeveralTextNodesAtOnce(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>teh <strong>bgi</strong> cat</p>", "teh bgi cat");

        await notes.EvaluateAsync("""
            editor => {
                editor.querySelector('p').firstChild.data = 'the ';
                editor.querySelector('strong').firstChild.data = 'big';
            }
            """);

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>the <strong>big</strong> cat</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ReadBack_ShouldPutBackTheParagraphAsShownBefore_WhenTheBrowserWrapsItsTextWithoutChangingIt(
        string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>Ridge</p><p>Creek <strong>trail</strong></p>", "trail");

        await notes.EvaluateAsync("""
            editor => {
                const text = editor.querySelectorAll('p')[1].firstChild;
                const span = document.createElement('span');
                span.style.color = 'red';
                text.replaceWith(span);
                span.append(text);
            }
            """);

        await Expect(notes.Locator("span")).ToHaveCountAsync(0);
        Assert.Equal("Creek <strong>trail</strong>", await notes.Locator("p").Nth(1).InnerHTMLAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Edit_ShouldKeepTheElementsOfTheBlocksItLeavesAlone_WhenALaterParagraphIsTypedInAndSplit(
        string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>Ridge</p><ul><li>one</li></ul><p>Creek</p><p>Pine</p>", "Pine");
        await notes.EvaluateAsync("""
            editor => {
                editor.querySelector('p').tbTag = 'ridge';
                editor.querySelector('ul').tbTag = 'list';
            }
            """);

        await CaretAsync(notes, 3, 4);
        await page.Keyboard.TypeAsync("s");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(
            "<p>Ridge</p><ul><li>one</li></ul><p>Creek</p><p>Pines</p><p><br></p>");
        Assert.Equal(["ridge", "list"], await notes.EvaluateAsync<string[]>(
            "editor => [editor.querySelector('p').tbTag, editor.querySelector('ul').tbTag]"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldKeepEveryCharacterAndTheCaret_WhenEachChangeIsSlowToComeBack(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var live = Editor(page, "Live");
        const string text = "The quick brown fox jumps over the lazy dog";

        await CaretAsync(live, 0, 0);
        await page.Keyboard.TypeAsync(text[..1]);
        // An older value sent back to the script would render the paragraphs again, replacing this one.
        await live.EvaluateAsync("editor => window.paragraph = editor.firstElementChild");
        await page.Keyboard.TypeAsync(text[1..]);

        await Expect(page.GetByTestId("live")).ToHaveTextAsync($"<p>{text}</p>", new() { Timeout = 15_000 });
        await Expect(live).ToHaveTextAsync(text);
        Assert.Equal(text.Length, await CaretOffsetAsync(live));
        Assert.True(await page.EvaluateAsync<bool>("() => window.paragraph.isConnected"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Value_ShouldRenderAndLeaveTheCaretAlone_WhenSetFromDotNetOrEchoedBack(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>Set <b>from</b> code</p>", "Set from code");

        await Expect(notes.Locator("strong")).ToHaveTextAsync("from");
        await CaretAsync(notes, 0, 13);
        await page.Keyboard.TypeAsync("!");
        await page.Keyboard.PressAsync("ArrowLeft");
        await notes.EvaluateAsync("editor => window.node = editor.querySelector('p').lastChild");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>Set <strong>from</strong> code!</p>");
        await page.WaitForTimeoutAsync(200);

        Assert.True(await page.EvaluateAsync<bool>("() => window.node.isConnected"));
        Assert.Equal(13, await CaretOffsetAsync(notes));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Save_ShouldGetTheWholeValue_WhenClickedStraightFromAnEditorHoldingTooMuchForOneMessage(
        string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var summary = Editor(page, "Summary");
        // Over 32 KB as UTF-8, with a character that takes two UTF-16 units, so it goes in several parts.
        var text = string.Concat(Enumerable.Repeat("Ünïcode 😀 text ", 3_000));

        await CaretAsync(summary, 0, 0);
        await PasteAsync(summary, null, text);
        await page.GetByRole(AriaRole.Button, new() { Name = "Save summary" }).ClickAsync();

        await Expect(page.GetByTestId("saved")).ToHaveTextAsync($"<p>{text.TrimEnd()}&nbsp;</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Save_ShouldSendPartsUnderTheMessageLimit_WhenTheValueIsFullOfCharactersJsonEscapes(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor?mode=server");
        var summary = Editor(page, "Summary");
        // Quote marks, backslashes and control characters take more bytes in JSON than they have characters.
        var text = string.Concat(Enumerable.Repeat("\"a\",\"b\",\\\u0001", 4_000));
        await summary.EvaluateAsync("""
            editor => {
                window.largestPart = 0;
                editor.addEventListener('tb-rich-text-change', event => {
                    const json = new TextEncoder().encode(JSON.stringify(event.detail));
                    window.largestPart = Math.max(window.largestPart, json.length);
                });
            }
            """);

        await CaretAsync(summary, 0, 0);
        await PasteAsync(summary, null, text);
        await page.GetByRole(AriaRole.Button, new() { Name = "Save summary" }).ClickAsync();

        await Expect(page.GetByTestId("saved")).ToHaveTextAsync(
            await summary.EvaluateAsync<string>("editor => editor.tbHtml()"));
        Assert.InRange(await page.EvaluateAsync<int>("() => window.largestPart"), 20_000, 32_000);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldTurnTabsIntoSpacesAndKeepUndo_WhenPlainTextHasTabs(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>start</p>", "start");

        await CaretAsync(notes, 0, 5);
        await PasteAsync(notes, null, "\ta\tb");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>start a b</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>start</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EnterAsync_ShouldReplaceTheTextAndCommitIt_WhenTheTestingHelperEntersHtml(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var summary = page.Tb().RichTextEditor("Summary");

        await summary.EnterAsync("<p>Old</p>");
        await summary.EnterAsync("<p><b>Hi</b> <span style=\"color:red\">there</span></p>");
        await Expect(page.GetByTestId("summary")).ToHaveTextAsync("<p><strong>Hi</strong> there</p>");
        await Expect(summary.Input).ToHaveTextAsync("Hi there");
        await summary.EnterAsync("");

        await Expect(page.GetByTestId("summary")).ToBeEmptyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Label_ShouldLeaveFocusAlone_WhenTheEditorIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var archived = Editor(page, "Archived");
        await Expect(archived).ToHaveAttributeAsync("data-ready", "");

        await page.Locator("label", new() { HasText = "Archived" }).ClickAsync();

        await Expect(archived).Not.ToBeFocusedAsync();
    }

    public static TheoryData<string, string> CorpusSamples => new(AllBrowsers.Names.SelectMany(browser =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus"), "*.html")
            .Where(path => !path.EndsWith(".expected.html", StringComparison.Ordinal))
            .Select(path => (browser, Path.GetFileNameWithoutExtension(path)))));

    // The engine reads pasted HTML itself, so it must read each sample as the .NET reader does.
    [Theory, MemberData(nameof(CorpusSamples))]
    public async Task Paste_ShouldReadTheSampleAsDotNetDoes_WhenACorpusSampleIsPasted(string browser, string sample)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = Editor(page, "Notes");
        var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus", $"{sample}.html"));
        var expected = RichTextDocument.Parse(html).ToHtml();

        await CaretAsync(notes, 0, 0);
        await notes.EvaluateAsync(
            "editor => editor.addEventListener('tb-rich-text-change', event => window.sent = event.detail.html)");
        await PasteAsync(notes, html, "ignored");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(expected);
        Assert.Equal(expected, await page.EvaluateAsync<string>("() => window.sent"));
    }

    public static TheoryData<string, string> ImageCorpusSamples => new(AllBrowsers.Names.SelectMany(browser =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus"), "*.html")
            .Where(path => !path.EndsWith(".expected.html", StringComparison.Ordinal)
                && File.ReadAllText(path).Contains("<img", StringComparison.OrdinalIgnoreCase))
            .Select(path => (browser, Path.GetFileNameWithoutExtension(path)))));

    // Where images are allowed, the engine keeps and drops each one as the .NET reader does.
    [Theory, MemberData(nameof(ImageCorpusSamples))]
    public async Task Paste_ShouldReadImagesAsDotNetDoes_WhenACorpusSampleIsPastedWhereImagesAreAllowed(string browser,
        string sample)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = Editor(page, "Gallery");
        var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus", $"{sample}.html"));
        var expected = RichTextDocument.Parse(html, new RichTextSchema
        {
            Blocks = RichTextBlocks.BulletedLists | RichTextBlocks.Rules | RichTextBlocks.Images,
            ImageSchemes = ["https"],
        }).ToHtml();
        // The editor keeps an empty paragraph before an image that starts the document, for the caret.
        expected = expected.StartsWith("<img", StringComparison.Ordinal) ? $"<p><br></p>{expected}" : expected;

        await CaretAsync(gallery, 0, 0);
        await gallery.EvaluateAsync(
            "editor => editor.addEventListener('tb-rich-text-change', event => window.sent = event.detail.html)");
        await PasteAsync(gallery, html, "ignored");

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync(expected);
        Assert.Equal(expected, await page.EvaluateAsync<string>("() => window.sent"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Blocks_ShouldApplyAndRemoveEachKind_WhenEachBlockButtonIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>one</p>", "one");

        foreach (var (name, html) in new[]
        {
            ("Heading 1", "<h1>one</h1>"), ("Heading 2", "<h2>one</h2>"), ("Heading 3", "<h3>one</h3>"),
            ("Quote", "<blockquote><p>one</p></blockquote>"), ("Bulleted list", "<ul><li>one</li></ul>"),
            ("Numbered list", "<ol><li>one</li></ol>"),
        })
        {
            await CaretAsync(notes, 0, 1);
            await Tool(notes, name).ClickAsync();
            await Expect(page.GetByTestId("notes")).ToHaveTextAsync(html);
            await Expect(Tool(notes, name)).ToHaveAttributeAsync("aria-pressed", "true");
            await Tool(notes, name).ClickAsync();
            await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one</p>");
        }

        await Tool(notes, "Heading 2").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h2>one</h2>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Lists_ShouldIndentOutdentAndLeave_WhenTheButtonsEnterAndBackspaceAreUsed(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<ul><li>a</li><li>b</li></ul>", "ab");

        await CaretAsync(notes, 1, 1);
        await Tool(notes, "Indent").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a<ul><li>b</li></ul></li></ul>");
        await Tool(notes, "Outdent").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a</li><li>b</li></ul>");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a</li><li>b</li><li><br></li></ul>");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("c");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a</li><li>b</li></ul><p>c</p>");
        await CaretAsync(notes, 1, 0);
        await page.Keyboard.PressAsync("Backspace");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a</li></ul><p>b</p><p>c</p>");
        await CaretAsync(notes, 0, 0);
        await page.Keyboard.PressAsync("Backspace");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>a</p><p>b</p><p>c</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldGoOnAsAParagraph_WhenPressedAtAHeadingsEndOrInAnEmptyQuoteParagraph(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<h2>Title</h2><blockquote><p>q</p></blockquote>", "Title");

        await CaretAsync(notes, 0, 5);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<h2>Title</h2><p>x</p><blockquote><p>q</p></blockquote>");
        await CaretAsync(notes, 2, 1);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("y");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<h2>Title</h2><p>x</p><blockquote><p>q</p></blockquote><p>y</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Caret_ShouldStayInView_WhenEnterPasteOrUndoPutsItOutsideTheEditorItsBoxOrTheWindow(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-floating");
        foreach (var label in new[] { "Log", "Boxed", "Notes" })
        {
            var editor = Editor(page, label);
            await CaretAsync(editor, 0, 0);

            for (var line = 0; line < 40; line++)
            {
                await page.Keyboard.PressAsync("Enter");
            }

            // The caret's box is a little shorter than its line.
            await Expect(editor.Locator("p").Nth(40)).ToBeInViewportAsync(new() { Ratio = 0.6f });
            for (var line = 0; line < 39; line++)
            {
                await page.Keyboard.PressAsync("ControlOrMeta+z");
            }

            await Expect(editor.Locator("p").Nth(1)).ToBeInViewportAsync(new() { Ratio = 0.6f });
            await CaretAsync(editor, 0, 0);
            await page.Keyboard.TypeAsync("First");
            await SelectAsync(editor, 0, 0, 0, 5);
            await PasteAsync(editor, string.Concat(Enumerable.Repeat("<p>line</p>", 40)), "ignored");
            await Expect(editor.Locator("p").Nth(39)).ToBeInViewportAsync(new() { Ratio = 0.6f });
            await page.Keyboard.PressAsync("ControlOrMeta+z");
            await Expect(editor.Locator("p").First).ToBeInViewportAsync(new() { Ratio = 0.6f });
        }
    }

    // Playwright drives input methods only in Chromium, so this sends the event that Firefox does as one starts.
    [Theory, InlineData("firefox")]
    public async Task Composition_ShouldKeepTheBlocksKind_WhenItStartsOverAllOfItsText(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<h2>Title</h2>", "Title");
        await CaretAsync(notes, 0, 5);
        await page.Keyboard.PressAsync("ControlOrMeta+a");

        await notes.DispatchEventAsync("compositionstart");

        await Expect(notes.Locator("h2")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldKeepTheBlocksKind_WhenAllOfItsTextIsSelected(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<h2>Title</h2>", "Title");
        await CaretAsync(notes, 0, 5);

        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.TypeAsync("New");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h2>New</h2>");
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("Backspace");
        await page.Keyboard.TypeAsync("x");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h2>x</h2>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldLandInTheRightItem_WhenTypingInANestedListAndTheItemAroundIt(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<ul><li>a<ul><li>b</li></ul></li><li>c</li></ul>", "abc");

        await CaretAsync(notes, 1, 1);
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a<ul><li>bx</li></ul></li><li>c</li></ul>");
        await CaretAsync(notes, 0, 1);
        await page.Keyboard.TypeAsync("y");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>ay<ul><li>bx</li></ul></li><li>c</li></ul>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldKeepTheBlock_WhenPlainParagraphsArePastedIntoAListItemOrHeading(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<ul><li>ab</li></ul><h2>Title</h2>", "abTitle");

        await CaretAsync(notes, 0, 1);
        await PasteAsync(notes, "<p>x</p><p>y</p>", "x\ny");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>ax</li><li>yb</li></ul><h2>Title</h2>");
        await CaretAsync(notes, 1, 2);
        await page.Keyboard.PressAsync("Enter");
        await PasteAsync(notes, "<span>z</span>", "z");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<ul><li>ax</li><li>yb</li><li>z</li></ul><h2>Title</h2>");
        await CaretAsync(notes, 3, 0);
        await PasteAsync(notes, "<span>A</span>", "A");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<ul><li>ax</li><li>yb</li><li>z</li></ul><h2>ATitle</h2>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Code_ShouldToggle_WhenItsButtonOrShortcutIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>run it</p>", "run it");

        await SelectAsync(notes, 0, 4, 0, 6);
        await Tool(notes, "Code").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>run <code>it</code></p>");
        await page.Keyboard.PressAsync("ControlOrMeta+e");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>run it</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Highlight_ShouldToggleAndNestInsideTheOtherFormats_WhenItsShortcutIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>mark <strong>this</strong></p>", "mark this");

        await SelectAsync(notes, 0, 0, 0, 9);
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+H");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p><mark>mark </mark><strong><mark>this</mark></strong></p>");
        await Expect(Tool(notes, "Highlight")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(notes.Locator("mark")).ToHaveCountAsync(2);

        // Typed text keeps the highlight, and the shortcut takes it off the next text typed.
        await CaretAsync(notes, 0, 9);
        await page.Keyboard.TypeAsync("!");
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+H");
        await page.Keyboard.TypeAsync("?");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p><mark>mark </mark><strong><mark>this!</mark></strong><strong>?</strong></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Color_ShouldStayOnItsTextThroughTypingAndFormats_WhenAValueHasColoredText(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>plain <span data-tb-color=\"danger\">red</span></p>", "plain red");

        // The style sheet colors the text by its tone.
        Assert.True(await notes.Locator("[data-tb-color=danger]").EvaluateAsync<bool>(
            "span => getComputedStyle(span).color !== getComputedStyle(span.parentElement).color"));

        // Text typed inside it takes the color, and a format goes inside the color.
        await CaretAsync(notes, 0, 8);
        await page.Keyboard.TypeAsync("!");
        await SelectAsync(notes, 0, 6, 0, 8);
        await page.Keyboard.PressAsync("ControlOrMeta+b");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p>plain <span data-tb-color=\"danger\"><strong>re</strong>!d</span></p>");

        // Clearing the formats takes the color off too.
        await SelectAsync(notes, 0, 0, 0, 10);
        await page.Keyboard.PressAsync("ControlOrMeta+\\");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>plain re!d</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Color_ShouldApplyAndShowAsChosenAndComeOff_WhenPickedFromTheTextColorMenu(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>one two</p>", "one two");
        ILocator Choice(string name) => page.GetByRole(AriaRole.Menuitemradio, new() { Name = name, Exact = true });

        await SelectAsync(notes, 0, 4, 0, 7);
        await Tool(notes, "Text color").ClickAsync();
        await Expect(Choice("Default")).ToHaveAttributeAsync("aria-checked", "true");
        await Choice("Red").ClickAsync();

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one <span data-tb-color=\"danger\">two</span></p>");
        // Focus returns to the editor, and the menu shows the color where the caret is.
        await FocusedAsync(notes);
        await Tool(notes, "Text color").ClickAsync();
        await Expect(Choice("Red")).ToHaveAttributeAsync("aria-checked", "true");

        // Another color replaces the one the text has.
        await Choice("Blue").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one <span data-tb-color=\"info\">two</span></p>");

        // Over text of two colors none is chosen, and Default takes the color off all of it.
        await SelectAsync(notes, 0, 0, 0, 7);
        await Tool(notes, "Text color").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menuitemradio, new() { Checked = true })).ToHaveCountAsync(0);
        await Choice("Default").ClickAsync();

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one two</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Color_ShouldGoOnTheNextTextTyped_WhenChosenWithTheKeyboardAndNothingSelected(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>one</p>", "one");

        // The menu opens on its chosen item, Default, and the next one down is the first tone.
        await CaretAsync(notes, 0, 3);
        await Tool(notes, "Text color").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await FocusedAsync(page.GetByRole(AriaRole.Menuitemradio, new() { Name = "Default", Exact = true }));
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await FocusedAsync(notes);
        await page.Keyboard.TypeAsync("!");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one<span data-tb-color=\"primary\">!</span></p>");
    }

    [Theory]
    [InlineData("chromium")]
    [InlineData("firefox")]
    public async Task Color_ShouldGiveWayToTheSystemsTextColor_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor", new() { ForcedColors = ForcedColors.Active });
        var notes = await SetAsync(page, "<p>plain <span data-tb-color=\"danger\">red</span></p>", "plain red");

        Assert.True(await notes.Locator("[data-tb-color=danger]").EvaluateAsync<bool>(
            "span => getComputedStyle(span).color === getComputedStyle(span.parentElement).color"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Color_ShouldGoInsideTheLink_WhenColoredTextRunsAcrossALinksEdges(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page,
            "<p><span data-tb-color=\"info\">a <a href=\"https://a.example\">b</a> c</span></p>", "a b c");

        // The editor draws the text as the value holds it: the link around its part of the color.
        await Expect(notes.Locator("a > span[data-tb-color=info]")).ToHaveTextAsync("b");
        await Expect(notes.Locator("span[data-tb-color=info]")).ToHaveCountAsync(3);

        // And writes it so once the text changes.
        await CaretAsync(notes, 0, 5);
        await page.Keyboard.TypeAsync("!");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><span data-tb-color=\"info\">a </span>"
            + "<a href=\"https://a.example\"><span data-tb-color=\"info\">b</span></a>"
            + "<span data-tb-color=\"info\"> c!</span></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Color_ShouldBeLeftOut_WhenColoredTextIsPastedWhereTheFormatsLeaveColorOut(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var formula = Editor(page, "Formula");

        await CaretAsync(formula, 0, 0);
        await PasteAsync(formula, "<span data-tb-color=\"danger\">H<sub>2</sub>O</span>", "H2O");

        await Expect(page.GetByTestId("formula")).ToHaveTextAsync("<p>H<sub>2</sub>O</p>");
        await Expect(formula.Locator("[data-tb-color]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Highlight_ShouldStandOutFromTheTextAroundIt_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor", new() { ForcedColors = ForcedColors.Active });
        var notes = await SetAsync(page, "<p>plain <mark>marked</mark></p>", "plain marked");

        var colors = await notes.Locator("mark").EvaluateAsync<string[]>("""
            mark => [getComputedStyle(mark).backgroundColor, getComputedStyle(mark).color,
                getComputedStyle(mark.parentElement).backgroundColor]
            """);

        // The browser's marker colors are system colors, which forced colors leave in place.
        Assert.NotEqual(colors[2], colors[0]);
        Assert.NotEqual(colors[1], colors[0]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Links_ShouldAddUndoEditAndRemoveALink_WhenTheLinkDialogIsUsed(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>see the map</p>", "see the map");
        var dialog = page.GetByRole(AriaRole.Dialog);
        var address = dialog.GetByRole(AriaRole.Textbox, new() { Name = "Link", Exact = true });

        await SelectAsync(notes, 0, 4, 0, 11);
        await page.Keyboard.PressAsync("ControlOrMeta+k");
        await Expect(dialog).ToHaveAccessibleNameAsync("Add link");
        await Expect(address).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("example.com/map");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p>see <a href=\"https://example.com/map\">the map</a></p>");
        await Expect(notes).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>see the map</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+y");
        await CaretAsync(notes, 0, 6);
        await Tool(notes, "Link").ClickAsync();
        await Expect(dialog).ToHaveAccessibleNameAsync("Edit link");
        await Expect(address).ToHaveValueAsync("https://example.com/map");
        await address.FillAsync("https://example.com/trails");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Apply" }).ClickAsync();
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p>see <a href=\"https://example.com/trails\">the map</a></p>");
        await CaretAsync(notes, 0, 11);
        await page.Keyboard.PressAsync("ControlOrMeta+k");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Remove link" }).ClickAsync();

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>see the map</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Links_ShouldInsertLinkedTextThatTypingJoinsOnlyInside_WhenNothingIsSelected(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>Go to now</p>", "Go to now");
        var dialog = page.GetByRole(AriaRole.Dialog);

        await CaretAsync(notes, 0, 6);
        await page.Keyboard.PressAsync("ControlOrMeta+k");
        await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Text" }).FillAsync("the map");
        await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Link", Exact = true })
            .FillAsync("https://example.com");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p>Go to <a href=\"https://example.com\">the map</a>now</p>");
        await page.Keyboard.TypeAsync(" ");
        await CaretAsync(notes, 0, 9);
        await page.Keyboard.TypeAsync("x");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<p>Go to <a href=\"https://example.com\">thex map</a> now</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Links_ShouldPutTheCaretBack_WhenTheLinkDialogIsCanceled(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>see the map</p>", "see the map");

        await CaretAsync(notes, 0, 3);
        await page.Keyboard.PressAsync("ControlOrMeta+k");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeHiddenAsync();
        await Expect(notes).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("s");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>sees the map</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldKeepOnlyTheAllowedLinks_WhenTheEditorLimitsSchemesOrHasNoLinks(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        const string html = "<a href=\"http://a.example\">a</a> <a href=\"https://b.example\">b</a> "
            + "<a href=\"javascript:alert(1)\">c</a> <a href=\"/d\">d</a>";
        // What the script sends, before .NET reads it again.
        await page.EvaluateAsync("() => document.addEventListener('tb-rich-text-change', event => "
            + "(window.sent ??= {})[event.target.getAttribute('aria-labelledby')] = event.detail.html)");

        foreach (var (label, expected) in new[]
        {
            ("Citations", "<p>a <a href=\"https://b.example\">b</a> c <a href=\"/d\">d</a></p>"),
            ("Formula", "<p>a b c d</p>"),
        })
        {
            var editor = Editor(page, label);
            await CaretAsync(editor, 0, 0);
            await PasteAsync(editor, html, "ignored");
            var sent = await page.WaitForFunctionAsync("label => window.sent?.[label]",
                await editor.GetAttributeAsync("aria-labelledby"));
            Assert.Equal(expected, await sent.JsonValueAsync<string>());
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldPutInWhatTheAppTransformReturns_WhenTheEditorHasATransform(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var shouting = Editor(page, "Shouting");
        var x = new string('x', 6000);

        await CaretAsync(shouting, 0, 0);
        await PasteAsync(shouting, "<p><b>ab</b></p><p>c</p>", "ignored");
        await Expect(page.GetByTestId("shouting")).ToHaveTextAsync("<p>AB</p><p>C</p>");
        await PasteAsync(shouting, null, x);
        await Expect(page.GetByTestId("shouting")).ToHaveTextAsync($"<p>AB</p><p>C{x.ToUpperInvariant()}</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("shouting")).ToHaveTextAsync("<p>AB</p><p>C</p>");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Source" }).FocusAsync();
        // Dropped between "A" and "B" while focus is in Source, so the editor's own caret isn't at the drop point.
        await shouting.EvaluateAsync("""
            editor => {
                const text = editor.querySelector('p').firstChild;
                const range = document.createRange();
                range.setStart(text, 1);
                range.setEnd(text, 2);
                const box = range.getBoundingClientRect();
                const data = new DataTransfer();
                data.setData('text/html', '<b>x</b>');
                const event = new DragEvent('drop', { bubbles: true, cancelable: true, clientX: box.left + 1,
                    clientY: box.top + box.height / 2 });
                Object.defineProperty(event, 'dataTransfer', { value: data });
                editor.dispatchEvent(event);
            }
            """);

        await Expect(page.GetByTestId("shouting")).ToHaveTextAsync("<p>AXB</p><p>C</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Links_ShouldOpenInANewTab_WhenCtrlClickedButNotWhenClicked(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p><a href=\"/rich-text-editor?opened\">site</a></p>", "site");
        var url = page.Url;

        await notes.GetByText("site").ClickAsync();
        Task CtrlClick() => notes.GetByText("site").ClickAsync(new() { Modifiers = [KeyboardModifier.ControlOrMeta] });
        // Waiting on the page checks which window opened the tab, which Firefox doesn't say for a dock panel's window.
        var popup = Popped && browser == "firefox" ? await page.Context.RunAndWaitForPageAsync(CtrlClick)
            : await page.RunAndWaitForPopupAsync(CtrlClick);

        await popup.WaitForURLAsync("**/rich-text-editor?opened");
        Assert.Equal(url, page.Url);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Rules_ShouldGoInFromTheButtonOrDashesAndComeOut_WhenBackspaceOrDeleteMeetsThem(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>ab</p>", "ab");

        await CaretAsync(notes, 0, 1);
        await Tool(notes, "Horizontal line").ClickAsync();
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>a</p><hr><p>xb</p>");
        await CaretAsync(notes, 2, 0);
        await page.Keyboard.PressAsync("Backspace");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>a</p><p>xb</p>");
        await CaretAsync(notes, 1, 2);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("---");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("y");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>a</p><p>xb</p><hr><p>y</p>");
        await CaretAsync(notes, 1, 2);
        await page.Keyboard.PressAsync("Delete");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>a</p><p>xb</p><p>y</p>");
        await CaretAsync(notes, 0, 0);
        await Tool(notes, "Horizontal line").ClickAsync();
        await page.Keyboard.TypeAsync("w");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><br></p><hr><p>wa</p><p>xb</p><p>y</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Rules_ShouldKeepTheCaretOffTheRule_WhenTheArrowKeysCrossIt(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>a</p><hr><p>b</p>", "b");

        await CaretAsync(notes, 0, 1);
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>a</p><hr><p>xb</p>");
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.TypeAsync("y");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>ay</p><hr><p>xb</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Rules_ShouldLeaveRoomAboveAndAPlainParagraphBelow_WhenStartedFirstOrAtAHeadingsEnd(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = Editor(page, "Notes");

        await CaretAsync(notes, 0, 0);
        await page.Keyboard.TypeAsync("---");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("b");
        await CaretAsync(notes, 0, 0);
        await page.Keyboard.TypeAsync("y");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>y</p><hr><p>b</p>");
        await SetAsync(page, "<h1>Title</h1>", "Title");
        await CaretAsync(notes, 0, 5);
        await Tool(notes, "Horizontal line").ClickAsync();
        await page.Keyboard.TypeAsync("body");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<h1>Title</h1><hr><p>body</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Rules_ShouldCrossBack_WhenLeftOrUpIsPressedAtTheStartAfterARule(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>a</p><hr><p>b</p>", "b");

        await CaretAsync(notes, 2, 0);
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>ax</p><hr><p>b</p>");
        await CaretAsync(notes, 2, 0);
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.TypeAsync("y");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>axy</p><hr><p>b</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Rules_ShouldLeaveRoomToTypeBeforeAndAfter_WhenTheValueStartsOrEndsWithARule(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<hr><p>a</p><hr>", "a");

        await Expect(Tool(notes, "Heading 1")).ToHaveAttributeAsync("aria-pressed", "false");
        await CaretAsync(notes, 4, 0);
        await page.Keyboard.TypeAsync("z");
        await CaretAsync(notes, 0, 0);
        await page.Keyboard.TypeAsync("y");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>y</p><hr><p>a</p><hr><p>z</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Rules_ShouldStayRules_WhenABlockIsSetOrADeletionStartsOrEndsAtOne(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>a</p><hr><p>b</p>", "b");

        await SelectAsync(notes, 0, 0, 2, 1);
        await Tool(notes, "Bulleted list").ClickAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a</li></ul><hr><ul><li>b</li></ul>");
        await SelectAsync(notes, 1, 0, 2, 1);
        await page.Keyboard.PressAsync("Delete");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a</li><li><br></li></ul>");
        // A selection that only reaches a rule leaves it.
        await SetAsync(page, "<p>ab</p><hr><p>c</p>", "ab");
        await SelectAsync(notes, 0, 1, 1, 0);
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>a</p><hr><p>c</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Rules_ShouldTakeDroppedTextAfterThem_WhenTextIsDroppedOnOne(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>a</p><hr><p>b</p>", "b");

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

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>a</p><hr><p><strong>x</strong>b</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldKeepTextOutOfARule_WhenARuleIsPastedOrSelectedAndDeleted(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>ab</p>", "ab");

        await CaretAsync(notes, 0, 1);
        await PasteAsync(notes, "<p>x</p><hr><p>y</p>", "ignored");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>ax</p><hr><p>yb</p>");
        await CaretAsync(notes, 2, 2);
        await PasteAsync(notes, "<hr>", "ignored");
        await page.Keyboard.TypeAsync("z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>ax</p><hr><p>yb</p><hr><p>z</p>");
        await SetAsync(page, "<hr><p>q</p><hr>", "q");
        await notes.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ClearFormatting_ShouldTakeOffTheFormatsButKeepLinksAndBlocks_WhenPressedOrTyped(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page,
            "<h2><strong>a</strong><em><a href=\"/x\">b</a></em>c</h2><p><strong>de</strong></p>", "abc");

        await SelectAsync(notes, 0, 0, 0, 3);
        await Tool(notes, "Clear formatting").ClickAsync();
        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<h2>a<a href=\"/x\">b</a>c</h2><p><strong>de</strong></p>");
        await CaretAsync(notes, 1, 1);
        await page.Keyboard.PressAsync("ControlOrMeta+Backslash");
        await page.Keyboard.TypeAsync("x");

        await Expect(page.GetByTestId("notes"))
            .ToHaveTextAsync("<h2>a<a href=\"/x\">b</a>c</h2><p><strong>d</strong>x<strong>e</strong></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Blocks_ShouldApplyEachKind_WhenEachBlockShortcutIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>one</p>", "one");

        foreach (var (keys, html) in new[]
        {
            ("Alt+Digit1", "<h1>one</h1>"), ("Alt+Digit2", "<h2>one</h2>"), ("Alt+Digit3", "<h3>one</h3>"),
            ("Shift+Digit9", "<blockquote><p>one</p></blockquote>"), ("Shift+Digit8", "<ul><li>one</li></ul>"),
            ("Shift+Digit7", "<ol><li>one</li></ol>"),
        })
        {
            await CaretAsync(notes, 0, 1);
            await page.Keyboard.PressAsync($"ControlOrMeta+{keys}");
            await Expect(page.GetByTestId("notes")).ToHaveTextAsync(html);
            await page.Keyboard.PressAsync("ControlOrMeta+Alt+Digit0");
            await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one</p>");
        }

        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>oxne</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+Alt+Digit0");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Markdown_ShouldStartEachBlockAndUndoToTheText_WhenAStartIsTypedAtAParagraphsStart(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>a</p><p>b</p><p>c</p><p>d</p><p>e</p><p>f</p><p>g</p>", "abcdefg");
        string[] starts = ["# ", "## ", "### ", "> ", "- ", "* ", "1. "];

        for (var i = 0; i < starts.Length; i++)
        {
            await CaretAsync(notes, i, 0);
            await page.Keyboard.TypeAsync(starts[i]);
        }
        const string started = "<h1>a</h1><h2>b</h2><h3>c</h3><blockquote><p>d</p></blockquote><ul><li>e</li><li>f</li></ul>";
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(started + "<ol><li>g</li></ol>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(started + "<p>1. g</p>");
        await CaretAsync(notes, 4, 0);
        await page.Keyboard.TypeAsync("# ");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync(started.Replace("<li>e", "<li># e") + "<p>1. g</p>");
        await Editor(page, "Formula").ClickAsync();
        await page.Keyboard.TypeAsync("# x");

        await Expect(page.GetByTestId("formula")).ToHaveTextAsync("<p># x</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MarkdownShortcuts_ShouldFormatTheTextAndUndoToItsMarks_WhenAClosingMarkIsTyped(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-markdown");
        var notes = page.GetByTestId("notes");
        await Expect(Editor(page, "Notes")).ToHaveAttributeAsync("data-ready", "");
        await Editor(page, "Notes").ClickAsync();

        await page.Keyboard.TypeAsync("**a b** __c__ (*d*) _e_ **_f_** ~~g~~ `__h__`, ***i***");

        const string formatted = "<p><strong>a b</strong> <strong>c</strong> (<em>d</em>) <em>e</em> "
            + "<strong><em>f</em></strong> <s>g</s> <code>__h__</code>, ";
        // The page keeps the last five announcements.
        await Expect(page.Tb().Announcements.Polite).ToHaveTextAsync(
            ["Bold on", "Strikethrough on", "Code on", "Bold on", "Italic on"]);
        await Expect(notes).ToHaveTextAsync(formatted + "<strong><em>i</em></strong></p>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(notes).ToHaveTextAsync(formatted + "<strong>*i</strong>*</p>");
        await page.Keyboard.TypeAsync(" j");
        await Expect(notes).ToHaveTextAsync(formatted + "<strong>*i</strong>* j</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MarkdownShortcuts_ShouldLeaveTheText_WhenTheMarksAreNotAFormats(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-markdown");
        const string mention = "<span data-mention=\"1\" data-trigger=\"@\">@_sam</span>";
        var notes = await SetAsync(page,
            $"<p>a</p><p><code>b</code></p><pre><code>c</code></pre><p>_userid</p><p>{mention}</p>", "@_sam");
        const string typed = @" 2 * 3 * 4, 2*3*4, snake_case_name_, \*d*, *d\*, ** e**, ~f~, `def __init__";

        await CaretAsync(notes, 0, 1);
        await page.Keyboard.TypeAsync(typed);
        await CaretAsync(notes, 1, 1);
        await page.Keyboard.TypeAsync(" *d*");
        await CaretAsync(notes, 2, 1);
        await page.Keyboard.TypeAsync(" *d*");
        await CaretAsync(notes, 3, 5);
        await page.Keyboard.TypeAsync("_");
        await CaretAsync(notes, 4, 5);
        await page.Keyboard.TypeAsync("_");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync($"<p>a{typed}</p><p><code>b *d*</code></p>"
            + $"<pre><code>c *d*</code></pre><p>_user_id</p><p>{mention}_</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MarkdownShortcuts_ShouldLeaveTheText_WhenTheEditorDoesntAllowThem(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-markdown");
        await Expect(Editor(page, "Title")).ToHaveAttributeAsync("data-ready", "");
        await Editor(page, "Title").ClickAsync();
        await page.Keyboard.TypeAsync("*a* **b**");
        await Expect(page.GetByTestId("title")).ToHaveTextAsync("<p>*a* <strong>b</strong></p>");

        page = await OpenAsync(browser, "/rich-text-editor");
        await Expect(Editor(page, "Notes")).ToHaveAttributeAsync("data-ready", "");
        await Editor(page, "Notes").ClickAsync();
        await page.Keyboard.TypeAsync("**b**");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>**b**</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldIndentAndOutdentAListItemAndLeaveAfterEscape_WhenPressedInAList(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<ul><li>a</li><li>b</li></ul>", "ab");

        await CaretAsync(notes, 1, 1);
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a<ul><li>b</li></ul></li></ul>");
        await Expect(notes).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a</li><li>b</li></ul>");
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a<ul><li>b</li></ul></li></ul>");
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Source" })).ToBeFocusedAsync();
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<ul><li>a</li><li>b</li></ul>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldLetTabLeaveAndPassTheNextEscapeToTheDialog_WhenPressedInAListItemInADialog(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        await page.GetByRole(AriaRole.Button, new() { Name = "Open draft" }).ClickAsync();
        var draft = Editor(page, "Draft");
        await CaretAsync(draft, 1, 1);
        // The dialog closes on any Escape not marked defaultPrevented, so record that flag for each Escape on its way up.
        await draft.EvaluateAsync("""
            editor => editor.parentElement.addEventListener('keydown', event => {
                if (event.key === 'Escape') (window.escapes ??= []).push(event.defaultPrevented);
            })
            """);

        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToBeFocusedAsync();
        await CaretAsync(draft, 1, 1);
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Escape");

        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeHiddenAsync();
        var escapes = await page.EvaluateAsync<bool[]>("() => window.escapes");
        Assert.Equal([true, true, false], escapes);
    }

    [Theory, InlineData("chromium")]
    public async Task Composition_ShouldCommitTheTextInsideTheMark_WhenAnInputMethodComposesInABoldRun(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p><strong>ab</strong></p>", "ab");
        await CaretAsync(notes, 0, 1);
        var session = await page.Context.NewCDPSessionAsync(page);

        await session.SendAsync("Input.imeSetComposition",
            new() { ["text"] = "に", ["selectionStart"] = 1, ["selectionEnd"] = 1 });
        await page.EvaluateAsync("() => window.composing = getSelection().anchorNode");
        await session.SendAsync("Input.imeSetComposition",
            new() { ["text"] = "にほ", ["selectionStart"] = 2, ["selectionEnd"] = 2 });
        Assert.True(await page.EvaluateAsync<bool>("() => window.composing.isConnected"));
        await session.SendAsync("Input.insertText", new() { ["text"] = "日本" });

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p><strong>a日本b</strong></p>");
    }

    [Theory, InlineData("chromium")]
    public async Task Composition_ShouldMergeTheParagraphsFirst_WhenItStartsOverASelectionAcrossThem(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var notes = await SetAsync(page, "<p>one</p><p>two</p>", "one");
        await SelectAsync(notes, 0, 2, 1, 1);
        var session = await page.Context.NewCDPSessionAsync(page);

        await session.SendAsync("Input.imeSetComposition",
            new() { ["text"] = "に", ["selectionStart"] = 1, ["selectionEnd"] = 1 });
        // Composing often takes longer than the pause that ends a step of typing.
        await page.EvaluateAsync("() => { const now = Date.now; Date.now = () => now() + 5000; }");
        await session.SendAsync("Input.insertText", new() { ["text"] = "日" });

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>on日wo</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>one</p><p>two</p>");
    }

    public static TheoryData<string, string> TableCorpusSamples => new(AllBrowsers.Names.SelectMany(browser =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus"), "*.html")
            .Where(path => !path.EndsWith(".expected.html", StringComparison.Ordinal)
                && File.ReadAllText(path).Contains("<table", StringComparison.OrdinalIgnoreCase))
            .Select(path => (browser, Path.GetFileNameWithoutExtension(path)))));

    // Where tables are allowed, the engine reads each table's cells as the .NET reader does.
    [Theory, MemberData(nameof(TableCorpusSamples))]
    public async Task Paste_ShouldReadTablesAsDotNetDoes_WhenACorpusSampleIsPastedWhereTablesAreAllowed(string browser,
        string sample)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = Editor(page, "Trail table");
        var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RichTextCorpus", $"{sample}.html"));
        var expected = RichTextDocument.Parse(html, new RichTextSchema
        {
            Blocks = RichTextBlocks.Headings | RichTextBlocks.BulletedLists | RichTextBlocks.Rules
                | RichTextBlocks.Images | RichTextBlocks.Tables,
            ImageSchemes = ["https"],
        }).ToHtml();
        // The editor keeps an empty paragraph before a table that starts the document, after one that ends it, and
        // between a table and another table, a rule or an image.
        expected = expected.StartsWith("<table", StringComparison.Ordinal) ? $"<p><br></p>{expected}" : expected;
        expected = expected.EndsWith("</table>", StringComparison.Ordinal) ? $"{expected}<p><br></p>" : expected;
        expected = Regex.Replace(expected, "</table>(?=<table|<img|<hr)|(?:<hr>|<img[^>]*>)(?=<table)",
            "$0<p><br></p>");

        await CaretAsync(table, 0, 0);
        await table.EvaluateAsync(
            "editor => editor.addEventListener('tb-rich-text-change', event => window.sent = event.detail.html)");
        await PasteAsync(table, html, "ignored");

        await Expect(page.GetByTestId("table")).ToHaveTextAsync(expected);
        Assert.Equal(expected, await page.EvaluateAsync<string>("() => window.sent"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldNotDragASelection_WhenItStartsOrEndsInACell(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, Trails(), 4);
        const string DragStart = "editor => editor.querySelector('p').dispatchEvent("
            + "new DragEvent('dragstart', { bubbles: true, cancelable: true }))";

        await SelectAsync(table, 2, 2, 3, 2);
        Assert.False(await table.EvaluateAsync<bool>(DragStart));
        await SelectAsync(table, 0, 0, 1, 2);
        Assert.False(await table.EvaluateAsync<bool>(DragStart));
        await SelectAsync(table, 0, 0, 1, 0);
        Assert.True(await table.EvaluateAsync<bool>(DragStart));
        await SelectAsync(table, 0, 0, 5, 1);

        Assert.True(await table.EvaluateAsync<bool>(DragStart));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldKeepAParagraphBetweenTablesImagesAndRules_WhenTheValueOrAPasteHasThemSideBySide(
        string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page,
            "<table><tr><td>a</td></tr></table><table><tr><td>b</td></tr></table>", 2);

        await CaretAsync(table, 2, 0);
        await page.Keyboard.TypeAsync("x");
        await CaretAsync(table, 4, 0);
        await PasteAsync(table, $"<table><tr><td>c</td></tr></table>{Pine}<hr><table><tr><td>d</td></tr></table>",
            "ignored");

        static string Cell(string text) => $"<table><tbody><tr><td>{text}</td></tr></tbody></table>";
        await Expect(page.GetByTestId("table")).ToHaveTextAsync($"<p><br></p>{Cell("a")}<p>x</p>{Cell("b")}<p><br></p>"
            + $"{Cell("c")}<p><br></p>{Pine}<hr><p><br></p>{Cell("d")}<p><br></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldKeepAParagraphBeforeARule_WhenOneGoesInRightAfterATable(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, Trails(), 4);

        await CaretAsync(table, 5, 0);
        await Tool(table, "Horizontal line").ClickAsync();

        await Expect(page.GetByTestId("table"))
            .ToHaveTextAsync(Trails().Replace("<p>b</p>", "<p><br></p><hr><p>b</p>"));
    }

    private static string EmptyTable(string first = "<br>") =>
        $"<table><thead><tr><th scope=\"col\">{first}</th><th scope=\"col\"><br></th><th scope=\"col\"><br></th></tr>"
        + "</thead><tbody><tr><td><br></td><td><br></td><td><br></td></tr><tr><td><br></td><td><br></td><td><br></td>"
        + "</tr></tbody></table>";

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldGoInFromTheTableButton_WhenPressedInAParagraphOrAfterTheTableTheCaretIsIn(
        string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, "<p>ab</p>", 0);
        await Expect(table).ToHaveTextAsync("ab");

        await CaretAsync(table, 0, 1);
        await Tool(table, "Table").ClickAsync();
        await page.Keyboard.TypeAsync("Trail");
        await Expect(page.GetByTestId("table")).ToHaveTextAsync($"<p>a</p>{EmptyTable("Trail")}<p>b</p>");
        await Tool(table, "Table").ClickAsync();
        await page.Keyboard.TypeAsync("x");
        await Tool(table, "Horizontal line").ClickAsync();
        await Expect(page.GetByTestId("table"))
            .ToHaveTextAsync($"<p>a</p>{EmptyTable("Trail")}<p><br></p>{EmptyTable("x")}<p><br></p><hr><p>b</p>");
        await CaretAsync(table, 1, 5);
        await Tool(table, "Image").ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert image" });
        await dialog.Locator("input[type=file]").SetInputFilesAsync(new FilePayload
        {
            Name = "pine.png", MimeType = "image/png", Buffer = [137, 80, 78, 71],
        });
        await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Alt text" }).FillAsync("Pine");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();

        await Expect(page.GetByTestId("table")).ToHaveTextAsync($"<p>a</p>{EmptyTable("Trail")}<p><br></p>{Pine}"
            + $"<p><br></p>{EmptyTable("x")}<p><br></p><hr><p>b</p>");
    }

    private static ILocator TableMenu(ILocator editor) =>
        editor.Locator("xpath=ancestor::*[@data-part='editor']").Locator("[data-part=table-menu] [role=menu]");

    // Waits for the table menu to close after the last command, then opens it and chooses a command for the table the
    // caret is in.
    private static async Task TableMenuAsync(IPage page, ILocator editor, string command)
    {
        await Expect(TableMenu(editor)).ToBeHiddenAsync();
        await Tool(editor, "Table options").ClickAsync();
        await page.GetByRole(AriaRole.Menuitem, new() { Name = command, Exact = true })
            .Or(page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = command, Exact = true })).ClickAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldChangeTheTable_WhenACommandIsChosenFromTheTableMenu(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, Trails(), 4);
        const string Lake = "<tr><td>Lake</td><td><br></td></tr>";

        await CaretAsync(table, 3, 4);
        await TableMenuAsync(page, table, "Add row below");
        await page.Keyboard.TypeAsync("Lake");
        await Expect(page.GetByTestId("table")).ToHaveTextAsync(Trails(rows: Lake));
        await TableMenuAsync(page, table, "Add column right");
        await page.Keyboard.TypeAsync("km");
        await Expect(page.GetByTestId("table")).ToHaveTextAsync("<p>a</p><table><thead><tr><th scope=\"col\">Trail</th>"
            + "<th scope=\"col\"><br></th><th scope=\"col\">Miles</th></tr></thead><tbody><tr><td>Pine</td>"
            + "<td><br></td><td>3</td></tr><tr><td>Lake</td><td>km</td><td><br></td></tr></tbody></table><p>b</p>");
        await TableMenuAsync(page, table, "Delete column");
        await Expect(page.GetByTestId("table")).ToHaveTextAsync(Trails(rows: Lake));

        await CaretAsync(table, 1, 0);
        await Tool(table, "Table options").ClickAsync();
        var above = page.GetByRole(AriaRole.Menuitem, new() { Name = "Add row above" });
        await Expect(above).ToBeDisabledAsync();
        // The menu's states can lag behind the caret, so the command itself refuses a row above the header row, even
        // when the item isn't marked disabled.
        await above.EvaluateAsync("item => item.removeAttribute('aria-disabled')");
        await above.ClickAsync();
        await TableMenuAsync(page, table, "Header row");
        await Expect(page.GetByTestId("table")).ToHaveTextAsync("<p>a</p><table><tbody><tr><td>Trail</td><td>Miles</td>"
            + $"</tr><tr><td>Pine</td><td>3</td></tr>{Lake}</tbody></table><p>b</p>");
        await TableMenuAsync(page, table, "Add row above");
        await page.Keyboard.TypeAsync("Top");
        await Expect(page.GetByTestId("table")).ToHaveTextAsync("<p>a</p><table><tbody><tr><td>Top</td><td><br></td>"
            + $"</tr><tr><td>Trail</td><td>Miles</td></tr><tr><td>Pine</td><td>3</td></tr>{Lake}</tbody></table>"
            + "<p>b</p>");
        await TableMenuAsync(page, table, "Delete row");
        await Expect(page.GetByTestId("table")).ToHaveTextAsync("<p>a</p><table><tbody><tr><td>Trail</td><td>Miles</td>"
            + $"</tr><tr><td>Pine</td><td>3</td></tr>{Lake}</tbody></table><p>b</p>");
        await TableMenuAsync(page, table, "Header row");
        await TableMenuAsync(page, table, "Add column left");
        await page.Keyboard.TypeAsync("#");
        const string Numbered = "<p>a</p><table><thead><tr><th scope=\"col\">#</th><th scope=\"col\">Trail</th>"
            + "<th scope=\"col\">Miles</th></tr></thead><tbody><tr><td><br></td><td>Pine</td><td>3</td></tr><tr>"
            + "<td><br></td><td>Lake</td><td><br></td></tr></tbody></table><p>b</p>";
        await Expect(page.GetByTestId("table")).ToHaveTextAsync(Numbered);
        // An item the menu shows as disabled does nothing, even when its state lags behind the caret.
        await Tool(table, "Table options").ClickAsync();
        var delete = page.GetByRole(AriaRole.Menuitem, new() { Name = "Delete table" });
        await delete.EvaluateAsync("item => item.setAttribute('aria-disabled', 'true')");
        await delete.DispatchEventAsync("click");
        await delete.EvaluateAsync("item => item.removeAttribute('aria-disabled')");
        await page.Keyboard.PressAsync("Escape");
        // The menu gives focus back to its button a moment after it closes.
        await Expect(Tool(table, "Table options")).ToBeFocusedAsync();
        await CaretAsync(table, 1, 1);
        await page.Keyboard.TypeAsync("!");
        await Expect(page.GetByTestId("table")).ToHaveTextAsync(Numbered.Replace(">#<", ">#!<"));
        await TableMenuAsync(page, table, "Delete table");

        await Expect(page.GetByTestId("table")).ToHaveTextAsync("<p>a</p><p>b</p>");
        await Expect(table).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldGoAway_WhenTheirLastColumnOrRowIsDeleted(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page,
            "<p>a</p><table><tr><td>x</td></tr><tr><td>y</td></tr></table><p>b</p>", 2);

        await CaretAsync(table, 1, 0);
        await TableMenuAsync(page, table, "Delete column");
        await page.Keyboard.TypeAsync("z");
        await Expect(page.GetByTestId("table")).ToHaveTextAsync("<p>a</p><p>zb</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await CaretAsync(table, 1, 0);
        await TableMenuAsync(page, table, "Delete row");
        await TableMenuAsync(page, table, "Delete row");

        await Expect(page.GetByTestId("table")).ToHaveTextAsync("<p>a</p><p>b</p>");
    }

    // Blocks: 0 "a", 1 "Trail", 2 "Miles", 3 "Pine", 4 "3", 5 "b".
    private static string Trails(string trail = "Trail", string miles = "Miles", string pine = "Pine",
        string three = "3", string rows = "") =>
        $"<p>a</p><table><thead><tr><th scope=\"col\">{trail}</th><th scope=\"col\">{miles}</th></tr></thead>"
        + $"<tbody><tr><td>{pine}</td><td>{three}</td></tr>{rows}</tbody></table><p>b</p>";

    private const string ThreeItems = "<ul><li>one</li><li>two</li><li>three</li></ul>";
    private const string NestedItems = "<ul><li>one<ul><li>two</li><li>three</li></ul></li><li>four</li></ul>";
    private const string TrailTable = "<p>a</p><table><thead><tr><th scope=\"col\">Trail</th>"
        + "<th scope=\"col\">Miles</th></tr></thead><tbody><tr><td>Pine</td><td>3</td></tr><tr><td>Lake</td><td>5</td>"
        + "</tr></tbody></table><p>b</p>";

    // Each edit starts from a value and puts the caret in a block, by index, before it.
    private static readonly Dictionary<string, (string Start, Func<IPage, ILocator, Task> Edit)> RedrawnEdits = new()
    {
        ["joining two lists"] = ("<ul><li>one</li></ul><p>two</p><ul><li>three</li></ul>", async (page, draft) =>
        {
            await SelectAsync(draft, 0, 3, 1, 3);
            await page.Keyboard.PressAsync("Backspace");
        }),
        ["splitting a list"] = (ThreeItems, (_, draft) => ToolAtAsync(draft, 1, "Bulleted list")),
        ["changing a list item's kind"] = (ThreeItems, (_, draft) => ToolAtAsync(draft, 1, "Numbered list")),
        ["indenting a nested item"] = (NestedItems, (_, draft) => ToolAtAsync(draft, 3, "Indent")),
        ["outdenting a nested item"] = (NestedItems, (_, draft) => ToolAtAsync(draft, 2, "Outdent")),
        ["joining two quotes"] = ("<blockquote><p>one</p></blockquote><p>two</p><blockquote><p>three</p></blockquote>",
            (_, draft) => ToolAtAsync(draft, 1, "Quote")),
        ["splitting a quote"] = ("<blockquote><p>one</p><p>two</p><p>three</p></blockquote>",
            (_, draft) => ToolAtAsync(draft, 1, "Quote")),
        ["adding a row"] = (TrailTable, (page, draft) => TableMenuAtAsync(page, draft, "Add row below")),
        ["deleting a row"] = (TrailTable, (page, draft) => TableMenuAtAsync(page, draft, "Delete row")),
        ["adding a column"] = (TrailTable, (page, draft) => TableMenuAtAsync(page, draft, "Add column right")),
        ["deleting a column"] = (TrailTable, (page, draft) => TableMenuAtAsync(page, draft, "Delete column")),
        ["turning the header row off"] = (TrailTable, (page, draft) => TableMenuAtAsync(page, draft, "Header row")),
        ["putting in a page break"] = ("<p>one</p><p>two</p>", (_, draft) => ToolAtAsync(draft, 0, "Page break")),
        ["removing a page break"] = ("<p>one</p><hr data-tb-break=\"page\"><p>two</p>", async (page, draft) =>
        {
            await CaretAsync(draft, 2, 0);
            await page.Keyboard.PressAsync("Backspace");
        }),
        ["putting in an image"] = ("<p>one</p><p>two</p>", async (_, draft) =>
        {
            await CaretAsync(draft, 0, 1);
            await PasteAsync(draft, "<img src=\"https://example.invalid/pine.png\" alt=\"Pine\">", "ignored");
        }),
        ["removing an image"] = ("<p>one</p><img src=\"https://example.invalid/pine.png\" alt=\"Pine\"><p>two</p>",
            async (page, draft) =>
            {
                await CaretAsync(draft, 2, 0);
                await page.Keyboard.PressAsync("Backspace");
            }),
        ["turning paragraphs into code"] = ("<p>one</p><h1>two</h1><p>three</p>", async (_, draft) =>
        {
            await SelectAsync(draft, 0, 1, 1, 2);
            await Tool(draft, "Code block").ClickAsync();
        }),
        ["turning code into a list"] = ("<ul><li>one</li></ul><pre><code>two\nthree</code></pre><p>four</p>",
            (_, draft) => ToolAtAsync(draft, 1, "Bulleted list")),
        ["aligning a paragraph"] = ("<p>one</p><p>two</p><p>three</p>",
            (_, draft) => ToolAtAsync(draft, 1, "Align center")),
    };

    public static TheoryData<string, string> RedrawnEditCases => new(AllBrowsers.Names.SelectMany(browser =>
        RedrawnEdits.Keys.Select(edit => (browser, edit))));

    // An edit draws again only the blocks it changed, so the editor must then show what the mirror, which draws each
    // value the editor sends whole, shows.
    [Theory, MemberData(nameof(RedrawnEditCases))]
    public async Task Edit_ShouldShowWhatDrawingTheWholeValueShows_WhenDoneUndoneAndRedone(string browser, string edit)
    {
        var (start, change) = RedrawnEdits[edit];
        var page = await OpenAsync(browser, $"/rich-text-mirror?start={Uri.EscapeDataString(start)}");
        var draft = Editor(page, "Draft");
        var mirror = Editor(page, "Mirror");
        await Expect(draft).ToHaveAttributeAsync("data-ready", "");
        await Expect(mirror).ToHaveAttributeAsync("data-ready", "");
        var started = await draft.EvaluateAsync<string>("editor => editor.tbHtml()");

        await change(page, draft);
        Assert.NotEqual(started, await ExpectMirroredAsync(page, draft, mirror));
        await draft.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        Assert.Equal(started, await ExpectMirroredAsync(page, draft, mirror));
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+z");

        Assert.NotEqual(started, await ExpectMirroredAsync(page, draft, mirror));
    }

    private static async Task ToolAtAsync(ILocator editor, int block, string tool)
    {
        await CaretAsync(editor, block, 1);
        await Tool(editor, tool).ClickAsync();
    }

    private static async Task TableMenuAtAsync(IPage page, ILocator editor, string command)
    {
        await CaretAsync(editor, 3, 2);
        await TableMenuAsync(page, editor, command);
    }

    // Waits for the mirror to hold the editor's value, then compares what the two show, and returns the value.
    private static async Task<string> ExpectMirroredAsync(IPage page, ILocator draft, ILocator mirror)
    {
        await page.WaitForFunctionAsync("([draft, mirror]) => draft.tbHtml() === mirror.tbHtml()",
            new[] { await draft.ElementHandleAsync(), await mirror.ElementHandleAsync() });
        Assert.Equal(await mirror.InnerHTMLAsync(), await draft.InnerHTMLAsync());
        return await draft.EvaluateAsync<string>("editor => editor.tbHtml()");
    }

    // Sets the trail table, which allows tables, from .NET and waits for the editor to show its cells.
    private static async Task<ILocator> SetTableAsync(IPage page, string html, int cells)
    {
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Source" }).FillAsync(html);
        await page.GetByRole(AriaRole.Button, new() { Name = "Set table" }).ClickAsync();
        var table = Editor(page, "Trail table");
        await Expect(table.Locator("td, th")).ToHaveCountAsync(cells);
        return table;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldShowAFullGrid_WhenTheValueHasAShortRow(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, "<table><tr><td>a</td><td>b</td></tr><tr><td>c</td></tr></table>", 4);

        await CaretAsync(table, 4, 0);
        await page.Keyboard.TypeAsync("d");

        await Expect(page.GetByTestId("table")).ToHaveTextAsync("<p><br></p><table><tbody><tr><td>a</td><td>b</td></tr>"
            + "<tr><td>c</td><td>d</td></tr></tbody></table><p><br></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldBreakTheLineInACell_WhenEnterOrShiftEnterIsPressedThere(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, Trails(), 4);

        await CaretAsync(table, 3, 4);
        await page.Keyboard.TypeAsync(" ridge");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("loop");
        await page.Keyboard.PressAsync("Shift+Enter");
        await page.Keyboard.TypeAsync("trail");

        await Expect(page.GetByTestId("table")).ToHaveTextAsync(Trails(pine: "Pine ridge<br>loop<br>trail"));
        await Expect(table.Locator("td, th")).ToHaveCountAsync(4);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldSelectTheNextCellAndAddARowAfterTheLast_WhenTabIsPressedInACell(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, Trails(), 4);

        await CaretAsync(table, 1, 0);
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("Km");
        await CaretAsync(table, 4, 1);
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("Lake");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("2");
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.TypeAsync("Loop");

        await Expect(page.GetByTestId("table"))
            .ToHaveTextAsync(Trails(miles: "Km", rows: "<tr><td>Loop</td><td>2</td></tr>"));
        await CaretAsync(table, 1, 0);
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("table"))
            .ToHaveTextAsync(Trails(trail: "xTrail", miles: "Km", rows: "<tr><td>Loop</td><td>2</td></tr>"));
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Tab");
        await Expect(table).Not.ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldNeverMergeCells_WhenBackspaceOrDeleteIsPressedAtTheirEdges(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, Trails(), 4);

        await CaretAsync(table, 1, 0);
        await page.Keyboard.PressAsync("Backspace");
        await CaretAsync(table, 2, 0);
        await page.Keyboard.PressAsync("Backspace");
        await CaretAsync(table, 1, 5);
        await page.Keyboard.PressAsync("Delete");
        await CaretAsync(table, 0, 1);
        await page.Keyboard.PressAsync("Delete");
        await CaretAsync(table, 4, 1);
        await page.Keyboard.PressAsync("Delete");
        await CaretAsync(table, 5, 0);
        await page.Keyboard.PressAsync("Backspace");
        await page.Keyboard.TypeAsync("!");

        await Expect(page.GetByTestId("table")).ToHaveTextAsync(Trails(three: "3!"));
        await Expect(table.Locator("td, th")).ToHaveCountAsync(4);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldEmptyTheCellsAndKeepTheTable_WhenASelectionInsideItIsDeleted(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, Trails(), 4);

        await SelectAsync(table, 1, 2, 3, 2);
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("table")).ToHaveTextAsync(Trails(trail: "Tr", miles: "<br>", pine: "ne"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldTakeTheWholeTable_WhenASelectionThatReachesOutsideItIsDeleted(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, Trails(), 4);

        await SelectAsync(table, 0, 1, 2, 1);
        await page.Keyboard.PressAsync("Delete");
        await Expect(page.GetByTestId("table")).ToHaveTextAsync("<p>a</p><p>b</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(page.GetByTestId("table")).ToHaveTextAsync(Trails());
        await SelectAsync(table, 4, 0, 5, 1);
        await page.Keyboard.TypeAsync("c");

        await Expect(page.GetByTestId("table")).ToHaveTextAsync("<p>a</p><p>c</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldLeaveTheTable_WhenASelectionOnlyTouchesItsEdge(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, Trails(), 4);

        await SelectAsync(table, 0, 0, 1, 0);
        await page.Keyboard.TypeAsync("A");
        await SelectAsync(table, 4, 1, 5, 1);
        await page.Keyboard.TypeAsync("B");

        await Expect(page.GetByTestId("table")).ToHaveTextAsync(Trails().Replace("<p>a</p>", "<p>A</p>")
            .Replace("<p>b</p>", "<p>B</p>"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldPasteBlocksAsLinesOfTheCell_WhenPastedIntoACell(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, Trails(), 4);

        await CaretAsync(table, 3, 4);
        await PasteAsync(table, "<p>x</p><hr><ul><li>y</li></ul><table><tr><td>z</td></tr></table>", "ignored");
        await CaretAsync(table, 0, 1);
        await Tool(table, "Heading 1").ClickAsync();
        await CaretAsync(table, 4, 0);
        await Expect(Tool(table, "Heading 1")).ToHaveAttributeAsync("aria-disabled", "true");
        await Tool(table, "Heading 1").ClickAsync(new() { Force = true });

        await Expect(page.GetByTestId("table"))
            .ToHaveTextAsync(Trails(pine: "Pinex<br>y<br>z").Replace("<p>a</p>", "<h1>a</h1>"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tables_ShouldGoInAsATableOfTheirOwn_WhenATableIsPastedIntoAParagraph(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var table = await SetTableAsync(page, Trails(), 4);

        await CaretAsync(table, 5, 0);
        await PasteAsync(table, "<table><tr><th>x</th><th>w</th></tr><tr><td><b>y</b></td></tr></table>", "ignored");

        await Expect(page.GetByTestId("table")).ToHaveTextAsync(Trails().Replace("<p>b</p>", "<p><br></p>")
            + "<table><thead><tr><th scope=\"col\">x</th><th scope=\"col\">w</th></tr></thead><tbody><tr><td>"
            + "<strong>y</strong></td><td><br></td></tr></tbody></table><p>b</p>");
        await Expect(table.Locator("table")).ToHaveCountAsync(2);
        await Expect(table.Locator("td, th")).ToHaveCountAsync(8);
    }

    private const string Pine = "<img src=\"/avatar-photo.svg\" alt=\"Pine\">";

    // Sets the gallery, which allows images, from .NET and waits for the editor to show them.
    private static async Task<ILocator> SetGalleryAsync(IPage page, string html, int images)
    {
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Source" }).FillAsync(html);
        await page.GetByRole(AriaRole.Button, new() { Name = "Set gallery" }).ClickAsync();
        var gallery = Editor(page, "Gallery");
        await Expect(gallery.Locator("img")).ToHaveCountAsync(images);
        return gallery;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldLeaveRoomToTypeBeforeAndAfter_WhenTheValueStartsOrEndsWithAnImage(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await SetGalleryAsync(page, $"{Pine}<p>a</p>{Pine}", 2);

        await CaretAsync(gallery, 4, 0);
        await page.Keyboard.TypeAsync("z");
        await CaretAsync(gallery, 0, 0);
        await page.Keyboard.TypeAsync("y");
        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>y</p>{Pine}<p>a</p>{Pine}<p>z</p>");
        await gallery.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldStayImages_WhenABlockIsSetOrADeletionStartsOnOne(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await SetGalleryAsync(page, $"<p>a</p>{Pine}<p>b</p>", 1);

        await SelectAsync(gallery, 0, 0, 2, 1);
        await Tool(gallery, "Bulleted list").ClickAsync();
        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<ul><li>a</li></ul>{Pine}<ul><li>b</li></ul>");
        await SelectAsync(gallery, 1, 0, 2, 1);
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync("<ul><li>a</li><li><br></li></ul>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldTakeDroppedTextAfterThem_WhenTextIsDroppedOnOne(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await SetGalleryAsync(page, $"<p>a</p>{Pine}<p>b</p>", 1);
        await gallery.EvaluateAsync("""
            editor => {
                // Near the image's top, since an image without a size of its own fills the editor's width.
                editor.querySelector('img').scrollIntoView();
                const box = editor.querySelector('img').getBoundingClientRect();
                const data = new DataTransfer();
                data.setData('text/html', '<b>x</b>');
                const event = new DragEvent('drop', { bubbles: true, cancelable: true, clientX: box.left + 10,
                    clientY: box.top + 10 });
                Object.defineProperty(event, 'dataTransfer', { value: data });
                editor.dispatchEvent(event);
            }
            """);

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>a</p>{Pine}<p><strong>x</strong>b</p>");
    }

    // Fills the empty gallery editor, which allows images, through a paste.
    private static async Task<ILocator> GalleryAsync(IPage page, string html)
    {
        var gallery = Editor(page, "Gallery");
        await CaretAsync(gallery, 0, 0);
        await PasteAsync(gallery, html, "ignored");
        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync(html);
        return gallery;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldKeepTheCaretOffTheImage_WhenTheArrowKeysCrossIt(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await GalleryAsync(page, $"<p>a</p>{Pine}<p>b</p>");

        await CaretAsync(gallery, 0, 1);
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>a</p>{Pine}<p>xb</p>");
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.TypeAsync("y");
        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>ay</p>{Pine}<p>xb</p>");
        await CaretAsync(gallery, 2, 0);
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.TypeAsync("z");
        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>ayz</p>{Pine}<p>xb</p>");
        await CaretAsync(gallery, 1, 0);
        await page.Keyboard.TypeAsync("w");

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>ayzw</p>{Pine}<p>xb</p>");
    }

    // The browser writes a < or no-break space in alt text its own way, which mustn't make every edit redraw.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldStayAsTheyAre_WhenTextBesideThemIsTyped(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await SetGalleryAsync(page, "<p>a</p><img src=\"/avatar-photo.svg\" alt=\"a &lt; b&nbsp;c\">", 1);
        await gallery.EvaluateAsync("editor => window.image = editor.querySelector('img')");

        await CaretAsync(gallery, 0, 1);
        await page.Keyboard.TypeAsync("x");

        await Expect(page.GetByTestId("gallery")).ToContainTextAsync("<p>ax</p>");
        Assert.True(await page.EvaluateAsync<bool>("() => window.image.isConnected"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldComeOutAndNotBeDragged_WhenClickedAndDeleted(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await SetGalleryAsync(page, $"<p>a</p>{Pine}<p>b</p>", 1);

        // Dragging the image alone would drop a copy of it.
        Assert.False(await gallery.EvaluateAsync<bool>("editor => editor.querySelector('img')"
            + ".dispatchEvent(new DragEvent('dragstart', { bubbles: true, cancelable: true }))"));
        await gallery.Locator("img").ClickAsync(new() { Position = new() { X = 10, Y = 10 } });
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync("<p>a</p><p>b</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldGoInAtTheCaret_WhenChosenWithTheImageButton(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await GalleryAsync(page, "<p>ab</p>");

        await CaretAsync(gallery, 0, 1);
        await Tool(gallery, "Image").ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert image" });
        await dialog.Locator("input[type=file]").SetInputFilesAsync(new FilePayload
        {
            Name = "pine.png", MimeType = "image/png", Buffer = [137, 80, 78, 71],
        });
        await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Alt text" }).FillAsync("Pine");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>a</p>{Pine}<p>b</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldJoinTheSelection_WhenShiftClicked(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await SetGalleryAsync(page, $"<p>ab</p>{Pine}<p>c</p>", 1);

        await CaretAsync(gallery, 0, 1);
        await gallery.Locator("img")
            .ClickAsync(new() { Position = new() { X = 10, Y = 10 }, Modifiers = [KeyboardModifier.Shift] });
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync("<p>ac</p>");
        await SetGalleryAsync(page, $"<p>ab</p>{Pine}<p>cd</p>", 1);
        await CaretAsync(gallery, 2, 1);
        await gallery.Locator("img")
            .ClickAsync(new() { Position = new() { X = 10, Y = 10 }, Modifiers = [KeyboardModifier.Shift] });
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync("<p>ab</p><p>d</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldMoveOnlyTheSelectedBlocks_WhenASelectionEndingBeforeAnImageIsDragged(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await SetGalleryAsync(page, $"<p>ab</p>{Pine}{Pine}<p>ef</p>", 2);
        await CaretAsync(gallery, 0, 1);
        await gallery.Locator("img").First
            .ClickAsync(new() { Position = new() { X = 10, Y = 10 }, Modifiers = [KeyboardModifier.Shift] });

        // The selection "b" and the first image, dragged from "b" and dropped between "e" and "f".
        await gallery.EvaluateAsync("""
            editor => {
                editor.querySelector('p').dispatchEvent(new DragEvent('dragstart', { bubbles: true }));
                const last = editor.querySelectorAll('p')[1];
                last.scrollIntoView();
                const range = document.createRange();
                range.setStart(last.firstChild, 1);
                range.setEnd(last.firstChild, 2);
                const box = range.getBoundingClientRect();
                const event = new DragEvent('drop', { bubbles: true, cancelable: true, clientX: box.left + 1,
                    clientY: box.top + box.height / 2 });
                Object.defineProperty(event, 'dataTransfer', { value: new DataTransfer() });
                editor.dispatchEvent(event);
            }
            """);

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>a</p>{Pine}<p>eb</p>{Pine}<p>f</p>");
    }

    // A click selects up to the start of the next block, which mustn't take a following image or rule with it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldRemoveOnlyTheClickedImage_WhenAnotherFollowsIt(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await SetGalleryAsync(page, $"<p>a</p>{Pine}{Pine}<p>b</p>", 2);

        await gallery.Locator("img").First.ClickAsync(new() { Position = new() { X = 10, Y = 10 } });
        await page.Keyboard.TypeAsync("x");
        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>a</p><p>x</p>{Pine}<p>b</p>");
        // Delete leaves the empty paragraph the image stood in, as for a picture on its own line in a word processor.
        await SetGalleryAsync(page, $"<p>a</p>{Pine}{Pine}<p>b</p>", 2);
        await gallery.Locator("img").First.ClickAsync(new() { Position = new() { X = 10, Y = 10 } });
        await page.Keyboard.PressAsync("Delete");

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>a</p><p><br></p>{Pine}<p>b</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldGiveWayToTheTypedText_WhenAParagraphFollowsTheClickedImage(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await SetGalleryAsync(page, $"<p>a</p>{Pine}<p>b</p>", 1);

        await gallery.Locator("img").ClickAsync(new() { Position = new() { X = 10, Y = 10 } });
        await page.Keyboard.TypeAsync("x");

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync("<p>a</p><p>x</p><p>b</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Images_ShouldComeOut_WhenBackspaceOrDeleteMeetsThem(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await GalleryAsync(page, $"<p>a</p>{Pine}<p>b</p>{Pine}<p>c</p>");

        await CaretAsync(gallery, 2, 0);
        await page.Keyboard.PressAsync("Backspace");
        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>a</p><p>b</p>{Pine}<p>c</p>");
        await CaretAsync(gallery, 1, 1);
        await page.Keyboard.PressAsync("Delete");
        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync("<p>a</p><p>b</p><p>c</p>");
        await page.Keyboard.PressAsync("ControlOrMeta+z");

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync($"<p>a</p><p>b</p>{Pine}<p>c</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldSplitTheParagraphAroundAnImage_WhenItsSourceIsAllowed(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await GalleryAsync(page, "<p>ab</p>");

        await CaretAsync(gallery, 0, 1);
        await PasteAsync(gallery, "<p>x<img src=\"https://example.invalid/lake.png\" alt=\"Lake\nshore\"><br>y</p>",
            "ignored");
        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync(
            "<p>ax</p><img src=\"https://example.invalid/lake.png\" alt=\"Lake shore\"><p>yb</p>");
        await CaretAsync(gallery, 2, 2);
        await PasteAsync(gallery, "<img src=\"/avatar-photo.svg\">", "ignored");
        await page.Keyboard.TypeAsync("z");

        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync("<p>ax</p><img "
            + "src=\"https://example.invalid/lake.png\" alt=\"Lake shore\"><p>yb</p><img src=\"/avatar-photo.svg\">"
            + "<p>z</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Paste_ShouldDropAnImage_WhenItsSourceOrTheEditorDoesntAllowIt(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-editor");
        var gallery = await GalleryAsync(page, "<p>ab</p>");

        await CaretAsync(gallery, 0, 1);
        await PasteAsync(gallery, "x<img src=\"http://example.invalid/a.png\"><img src=\"javascript:alert(1)\">y",
            "ignored");
        await Expect(page.GetByTestId("gallery")).ToHaveTextAsync("<p>axyb</p>");
        var notes = await SetAsync(page, "<p>cd</p>", "cd");
        await CaretAsync(notes, 0, 1);
        // .NET drops the image from the value too, so what the script sends shows whether it kept it.
        await notes.EvaluateAsync(
            "editor => editor.addEventListener('tb-rich-text-change', event => window.sent = event.detail.html)");
        await PasteAsync(notes, $"<p>x</p>{Pine}<p>y</p>", "ignored");

        await Expect(page.GetByTestId("notes")).ToHaveTextAsync("<p>cx</p><p>yd</p>");
        Assert.Equal("<p>cx</p><p>yd</p>", await page.EvaluateAsync<string>("() => window.sent"));
    }

    internal static ILocator Editor(IPage page, string label) =>
        page.GetByRole(AriaRole.Textbox, new() { Name = label, Exact = true });

    internal static ILocator Tool(ILocator editor, string name) =>
        editor.Locator("xpath=ancestor::*[@data-part='editor']")
            .GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    // Sets the notes from .NET and waits for the editor to show their text.
    internal static async Task<ILocator> SetAsync(IPage page, string html, string text)
    {
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Source" }).FillAsync(html);
        await page.GetByRole(AriaRole.Button, new() { Name = "Set notes" }).ClickAsync();
        var notes = Editor(page, "Notes");
        await Expect(notes).ToContainTextAsync(text);
        return notes;
    }

    internal static Task CaretAsync(ILocator editor, int block, int offset) =>
        SelectAsync(editor, block, offset, block, offset);

    // Selects by paragraph and offset in its text, counting a line break as one character.
    internal static async Task SelectAsync(ILocator editor, int anchorBlock, int anchorOffset, int headBlock,
        int headOffset)
    {
        await Expect(editor).ToHaveAttributeAsync("data-ready", "");
        await editor.EvaluateAsync("""
            (editor, [anchorBlock, anchorOffset, headBlock, headOffset]) => {
                const point = (block, offset) => {
                    // A list item's own text leaves out the lists nested in it, and a rule or image counts as a block.
                    const paragraph = editor.querySelectorAll('p, h1, h2, h3, li, pre, hr, img, td, th')[block];
                    const walker = document.createTreeWalker(paragraph, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_ELEMENT,
                        { acceptNode: node => node !== paragraph && /^[uo]l$/.test(node.localName) ? 2
                            : node.nodeType === 3 || node.localName === 'br' ? 1 : 3 });
                    let count = 0;
                    for (let node = walker.nextNode(); node; node = walker.nextNode()) {
                        if (node.nodeType === 3) {
                            if (offset <= count + node.data.length) return [node, offset - count];
                            count += node.data.length;
                        } else if (offset === count) {
                            return [node.parentNode, [...node.parentNode.childNodes].indexOf(node)];
                        } else {
                            count++;
                        }
                    }
                    return [paragraph, 0];
                };
                editor.focus();
                getSelection().setBaseAndExtent(...point(anchorBlock, anchorOffset), ...point(headBlock, headOffset));
            }
            """, new[] { anchorBlock, anchorOffset, headBlock, headOffset });
    }

    private static Task<int> CaretOffsetAsync(ILocator editor) => editor.EvaluateAsync<int>("""
        editor => {
            const selection = getSelection();
            const range = document.createRange();
            range.setStart(editor.firstChild, 0);
            range.setEnd(selection.focusNode, selection.focusOffset);
            return range.toString().length;
        }
        """);

    // Playwright can't write to the system clipboard in every browser, so the paste event carries its own data.
    internal static Task PasteAsync(ILocator editor, string? html, string text) => editor.EvaluateAsync("""
        (editor, [html, text]) => {
            const data = new DataTransfer();
            if (html) data.setData('text/html', html);
            data.setData('text/plain', text);
            const event = new ClipboardEvent('paste', { bubbles: true, cancelable: true });
            Object.defineProperty(event, 'clipboardData', { value: data });
            editor.dispatchEvent(event);
        }
        """, new[] { html, text });

    // Drops at the left edge of the first character, with HTML from elsewhere, or none for text dragged inside.
    internal static Task DropAtStartAsync(ILocator editor, string? html) => editor.EvaluateAsync("""
        (editor, html) => {
            const text = editor.querySelector('p').firstChild;
            const range = document.createRange();
            range.setStart(text, 0);
            range.setEnd(text, 1);
            const box = range.getBoundingClientRect();
            const data = new DataTransfer();
            if (html) data.setData('text/html', html);
            const event = new DragEvent('drop', { bubbles: true, cancelable: true, clientX: box.left + 1,
                clientY: box.top + box.height / 2 });
            Object.defineProperty(event, 'dataTransfer', { value: data });
            editor.dispatchEvent(event);
        }
        """, html);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InlineCode_ShouldStandOut_WhenTheEditorIsReadOnly(string browser)
    {
        var page = await OpenAsync(browser, "/examples/rich-text-editor");
        var content = page.Locator(".tb-rich-text-editor__content[aria-readonly=true]").First;

        // The code's fill, and the fill of the nearest element behind it that has one.
        var colors = await content.EvaluateAsync<string[]>("""
            content => {
                const code = content.appendChild(document.createElement('code'));
                code.textContent = 'trail_id';
                let field = content;
                while (getComputedStyle(field).backgroundColor === 'rgba(0, 0, 0, 0)') {
                    field = field.parentElement;
                }

                return [getComputedStyle(code).backgroundColor, getComputedStyle(field).backgroundColor];
            }
            """);

        Assert.NotEqual("rgba(0, 0, 0, 0)", colors[0]);
        Assert.NotEqual(colors[1], colors[0]);
    }
}
