using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// What goes into a rich text editor from outside its text: an app's HTML, image files, and undoing either from the
// toolbar.
public class RichTextEditorInsertTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Pine = "<img src=\"/avatar-photo.svg?pine.png\" alt=\"Pine\">";

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UndoAndRedo_ShouldTakeBackAndRepeatAChange_WhenTheirButtonsArePressed(string browser)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        var reply = page.Tb().RichTextEditor("Reply");
        Assert.Equal((false, false), (await reply.IsUndoAvailableAsync(), await reply.IsRedoAvailableAsync()));

        await reply.EnterAsync("<p>Muddy</p>");
        Assert.Equal((true, false), (await reply.IsUndoAvailableAsync(), await reply.IsRedoAvailableAsync()));
        await reply.UndoAsync();
        await Expect(page.GetByTestId("reply")).ToHaveTextAsync("<p>Dear hiker</p>");
        Assert.Equal((false, true), (await reply.IsUndoAvailableAsync(), await reply.IsRedoAvailableAsync()));
        await Assert.ThrowsAsync<InvalidOperationException>(reply.UndoAsync);
        await reply.RedoAsync();
        await Expect(page.GetByTestId("reply")).ToHaveTextAsync("<p>Muddy</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UndoAndRedo_ShouldBeOff_WhenTheyAppearWithNothingToUndo(string browser)
    {
        var (page, _) = await OpenReplyAsync(browser);
        var show = page.GetByRole(AriaRole.Switch, new() { Name = "Show undo" });
        await show.PressAsync("Space");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Undo" })).ToHaveCountAsync(0);

        await show.PressAsync("Space");

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Undo" })).ToBeDisabledAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Redo" })).ToBeDisabledAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toolbar_ShouldFormatTheTextAndShowItsState_WhenItShowsAgain(string browser)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        var show = page.GetByRole(AriaRole.Switch, new() { Name = "Show toolbar" });
        await show.PressAsync("Space");
        await Expect(page.GetByRole(AriaRole.Toolbar)).ToHaveCountAsync(0);
        await editor.PressAsync("ControlOrMeta+f");
        await show.PressAsync("Space");
        var bold = page.GetByRole(AriaRole.Button, new() { Name = "Bold" });
        await Expect(bold).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(page.Locator("[data-part=find-toggle]")).ToHaveAttributeAsync("aria-pressed", "true");

        await editor.PressAsync("ControlOrMeta+a");
        await bold.ClickAsync();

        await Expect(bold).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(editor).ToBeFocusedAsync();
        await editor.BlurAsync();
        await Expect(page.GetByTestId("reply")).ToHaveTextAsync("<p><strong>Dear hiker</strong></p>");
        // A button the toolbar gets later still learns its state.
        await page.GetByRole(AriaRole.Switch, new() { Name = "Show undo" }).PressAsync("Space");
        await page.GetByRole(AriaRole.Switch, new() { Name = "Show undo" }).PressAsync("Space");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Redo" })).ToBeDisabledAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
        await Expect(editor).ToHaveTextAsync("Dear hiker");
        await Expect(editor.Locator("strong")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InsertHtmlAsync_ShouldGoInWhereTheCaretWasAsOneStep_WhenTheFocusIsOnAnotherButton(string browser)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        await editor.PressAsync("Home");
        await page.Keyboard.TypeAsync("My");
        var button = page.GetByRole(AriaRole.Button, new() { Name = "Add field" });
        await button.FocusAsync();

        await button.PressAsync("Enter");

        await Expect(page.GetByTestId("reply")).ToHaveTextAsync("<p>My <strong>name</strong>Dear hiker</p>");
        await Expect(editor).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("!");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(editor).ToHaveTextAsync("MyDear hiker");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InsertHtmlAsync_ShouldGoBetweenTheTextAroundTheSelection_WhenItIsAHeading(string browser)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        await editor.PressAsync("Home");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Shift+ArrowRight");
        await page.Keyboard.PressAsync("Shift+ArrowRight");

        await page.GetByRole(AriaRole.Button, new() { Name = "Sign" }).ClickAsync();
        await Expect(page.GetByTestId("reply")).ToHaveTextAsync("<p>D</p><h2>Ada</h2><p>r hiker</p>");
        // The caret is after what went in.
        await page.Keyboard.TypeAsync("!");
        await editor.BlurAsync();

        await Expect(page.GetByTestId("reply")).ToHaveTextAsync("<p>D</p><h2>Ada!</h2><p>r hiker</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InsertHtmlAsync_ShouldGoInAtTheEnd_WhenTheUserHasNotBeenInTheEditor(string browser)
    {
        var (page, _) = await OpenReplyAsync(browser);

        await page.GetByRole(AriaRole.Button, new() { Name = "Add field" }).ClickAsync();

        await Expect(page.GetByTestId("reply")).ToHaveTextAsync("<p>Dear hiker <strong>name</strong></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToolbarContent_ShouldBeReachedByKeyboardAndFindTheValueSent_WhenTextWasJustTyped(string browser)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        await editor.PressAsync("End");
        await page.Keyboard.TypeAsync("s");

        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("End");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Sign" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByTestId("seen")).ToHaveTextAsync("<p>Dear hikers</p>");
        await Expect(page.GetByTestId("reply")).ToHaveTextAsync("<p>Dear hikers</p><h2>Ada</h2>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Value_ShouldBeSent_WhenTheFocusLeavesTheEditorFromItsToolbar(string browser)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        await editor.PressAsync("End");
        await page.Keyboard.TypeAsync("s");
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Undo" })).ToBeFocusedAsync();
        await Expect(page.GetByTestId("reply")).ToHaveTextAsync("<p>Dear hiker</p>");

        await page.GetByRole(AriaRole.Button, new() { Name = "Add field" }).FocusAsync();

        await Expect(page.GetByTestId("reply")).ToHaveTextAsync("<p>Dear hikers</p>");
    }

    [Theory]
    [MemberData(nameof(FileEvents))]
    public async Task ImageFile_ShouldAskForItsAltTextThenGoIn_WhenPastedOrDropped(string browser, string type)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        await editor.PressAsync("End");

        await GiveFileAsync(editor, type);
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert image" });
        await Expect(dialog.GetByText("pine.png")).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Alt text" }).FillAsync("Pine");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
        await Expect(editor.Locator("img")).ToHaveAttributeAsync("alt", "Pine");
        await Expect(editor).ToBeFocusedAsync();
        await editor.BlurAsync();

        // An image that goes in last gets a paragraph after it to type in.
        await Expect(page.GetByTestId("reply")).ToHaveTextAsync($"<p>Dear hiker</p>{Pine}<p><br></p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ImageFile_ShouldPutBackTheSelection_WhenItsDialogIsCanceled(string browser)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        await editor.PressAsync("Home");
        await GiveFileAsync(editor, "paste");
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert image" });
        await Expect(dialog.GetByText("pine.png")).ToBeVisibleAsync();

        await dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Expect(editor).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("My ");

        await Expect(editor).ToHaveTextAsync("My Dear hiker");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ImageFile_ShouldBeRefused_WhenTheEditorIsDisabled(string browser)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        await page.GetByRole(AriaRole.Switch, new() { Name = "Disabled" }).PressAsync("Space");
        await Expect(editor).ToHaveAttributeAsync("aria-disabled", "true");

        var error = await Assert.ThrowsAsync<PlaywrightException>(() => GiveFileAsync(editor, "drop"));

        Assert.Contains("The editor refused the file.", error.Message);
    }

    public static TheoryData<string, string> FileEvents => new(
        from browser in AllBrowsers.Names
        from type in new[] { "paste", "drop" }
        select (browser, type));

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Image_ShouldChangeInPlaceAsOneStep_WhenItsAltTextIsEdited(string browser)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        await page.Tb().RichTextEditor("Reply").EnterAsync($"<p>a</p>{Pine}<p>b</p>");
        await editor.Locator("img").ClickAsync(new() { Position = new() { X = 10, Y = 10 } });

        await page.GetByRole(AriaRole.Button, new() { Name = "Image", Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Edit image" });
        await Expect(dialog.GetByRole(AriaRole.Textbox, new() { Name = "Alt text" })).ToHaveValueAsync("Pine");
        await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Alt text" }).FillAsync("Lake");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Apply" }).ClickAsync();
        await Expect(editor.Locator("img")).ToHaveAttributeAsync("alt", "Lake");
        await Expect(editor).ToBeFocusedAsync();
        await editor.BlurAsync();

        await Expect(page.GetByTestId("reply")).ToHaveTextAsync(
            $"<p>a</p>{Pine.Replace("Pine", "Lake", StringComparison.Ordinal)}<p>b</p>");
        await page.Tb().RichTextEditor("Reply").UndoAsync();
        await Expect(page.GetByTestId("reply")).ToHaveTextAsync($"<p>a</p>{Pine}<p>b</p>");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Image_ShouldKeepTheAltTextTheAppLoaded_WhenAnotherImageTookItsPlaceWhileItsDialogWasOpen(
        string browser)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        await page.Tb().RichTextEditor("Reply").EnterAsync($"<p>a</p>{Pine}");
        await editor.Locator("img").ClickAsync(new() { Position = new() { X = 10, Y = 10 } });
        await page.GetByRole(AriaRole.Button, new() { Name = "Image", Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Edit image" });
        await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Alt text" }).FillAsync("Lake");

        // The dialog keeps a click away from the page behind it, but not a value that arrives by itself.
        await page.GetByText("Load oak").DispatchEventAsync("click");
        await Expect(editor.Locator("img")).ToHaveAttributeAsync("alt", "Oak");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Apply" }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
        await editor.PressSequentiallyAsync("b");
        await editor.BlurAsync();

        await Expect(page.GetByTestId("reply")).ToContainTextAsync("b");
        await Expect(page.GetByTestId("reply")).ToContainTextAsync("alt=\"Oak\"");
    }

    // Past what a message to a server may hold, so the address has to stay in the browser.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Image_ShouldBeEditable_WhenItsAddressIsLongAndItIsSelectedWithTheKeyboard(string browser)
    {
        var (page, editor) = await OpenReplyAsync(browser);
        var address = $"data:image/svg+xml,<svg xmlns='http://www.w3.org/2000/svg'><!--{new string('x', 40_000)}--></svg>";
        await page.Tb().RichTextEditor("Reply").EnterAsync($"<p>a</p><img src=\"{address}\" alt=\"Pine\"><p>b</p>");
        await editor.GetByText("a", new() { Exact = true }).ClickAsync();
        await page.Keyboard.PressAsync("End");
        // One press leaves the paragraph, and the next takes in the image.
        await page.Keyboard.PressAsync("Shift+ArrowRight");
        await page.Keyboard.PressAsync("Shift+ArrowRight");

        await page.GetByRole(AriaRole.Button, new() { Name = "Image", Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Edit image" });
        await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Alt text" }).FillAsync("Lake");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Apply" }).ClickAsync();

        await Expect(editor.Locator("img")).ToHaveAttributeAsync("alt", "Lake");
        Assert.Equal(address, await editor.Locator("img").GetAttributeAsync("src"));
    }

    private async Task<(IPage Page, ILocator Editor)> OpenReplyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/rich-text-insert");
        var editor = page.GetByRole(AriaRole.Textbox, new() { Name = "Reply" });
        await Expect(editor).ToHaveAttributeAsync("data-ready", "");
        return (page, editor);
    }

    // Only Chromium's debugging protocol sends a real file drop, so each event is made in the page.
    private static Task GiveFileAsync(ILocator editor, string type) => editor.EvaluateAsync("""
        (editor, type) => {
            const data = new DataTransfer();
            data.items.add(new File(['pine'], 'pine.png', { type: 'image/png' }));
            const box = editor.querySelector('p').getBoundingClientRect();
            const place = { bubbles: true, cancelable: true, clientX: box.right - 1, clientY: box.top + box.height / 2 };
            const send = type => {
                const event = new (type === 'paste' ? ClipboardEvent : DragEvent)(type, place);
                Object.defineProperty(event, type === 'paste' ? 'clipboardData' : 'dataTransfer', { value: data });
                return editor.dispatchEvent(event);
            };
            // A browser drops a file only where the page canceled the dragover before it.
            if (type === 'drop' && send('dragover')) throw new Error('The editor refused the file.');
            send(type);
        }
        """, type);
}
