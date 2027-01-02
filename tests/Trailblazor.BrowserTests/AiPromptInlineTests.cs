using Trailblazor.Testing.Playwright;
using static Trailblazor.BrowserTests.RichTextEditorTests;

namespace Trailblazor.BrowserTests;

public class AiPromptInlineTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Report = "<p>The trail was <strong>muddy</strong> after the rain.</p>";

    private static ILocator Trigger(IPage page, string label) =>
        page.GetByRole(AriaRole.Button, new() { Name = label, Exact = true });

    private static ILocator Panel(IPage page, string label) =>
        page.GetByRole(AriaRole.Dialog, new() { Name = label, Exact = true });

    private static ILocator Box(IPage page, string label) => Panel(page, label).GetByRole(AriaRole.Textbox);

    private async Task<IPage> OpenPageAsync(string browser)
    {
        var page = await OpenAsync(browser, "/ai-prompt-inline");
        await Expect(page.Locator("section.tb-ai-prompt[data-ready]")).ToHaveCountAsync(2);
        return page;
    }

    // Selects "muddy" in the report, and returns the selected text's box in the window.
    private static async Task<double[]> SelectMuddyAsync(IPage page)
    {
        await SelectAsync(Editor(page, "Report"), 0, 14, 0, 19);
        return await page.EvaluateAsync<double[]>("""
            () => {
                const box = getSelection().getRangeAt(0).getBoundingClientRect();
                return [box.left, box.bottom];
            }
            """);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Open_ShouldShowThePromptUnderTheFieldWithTheFocusInIt_WhenItsButtonIsPressed(string browser)
    {
        var page = await OpenPageAsync(browser);

        await Trigger(page, "Rewrite the title").ClickAsync();

        await Expect(Box(page, "Rewrite the title")).ToBeFocusedAsync();
        await Expect(Trigger(page, "Rewrite the title")).ToHaveAttributeAsync("aria-expanded", "true");
        var field = (await page.Locator("[data-part=control]").First.BoundingBoxAsync())!;
        var panel = (await Panel(page, "Rewrite the title").BoundingBoxAsync())!;
        Assert.True(panel.Y >= field.Y + field.Height, $"The prompt starts at {panel.Y}, above the field's end.");
        Assert.Equal(field.X, panel.X, 1);

        await page.Keyboard.PressAsync("Escape");
        await Expect(Panel(page, "Rewrite the title")).ToBeHiddenAsync();
        await Expect(Trigger(page, "Rewrite the title")).ToBeFocusedAsync();
        await Expect(Trigger(page, "Rewrite the title")).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Open_ShouldShowThePromptUnderTheSelectedText_WhenInARichTextEditor(string browser)
    {
        var page = await OpenPageAsync(browser);
        var selection = await SelectMuddyAsync(page);

        await Trigger(page, "Rewrite the selection").ClickAsync();

        await Expect(Box(page, "Rewrite the selection")).ToBeFocusedAsync();
        var panel = (await Panel(page, "Rewrite the selection").BoundingBoxAsync())!;
        Assert.True(panel.Y >= selection[1], $"The prompt starts at {panel.Y}, above the selection's end.");
        Assert.Equal(selection[0], panel.X, 1);
        // It follows the text as the page scrolls.
        await page.EvaluateAsync("""
            () => new Promise(done => {
                scrollBy(0, 40);
                requestAnimationFrame(() => requestAnimationFrame(done));
            })
            """);
        Assert.Equal(panel.Y - 40, (await Panel(page, "Rewrite the selection").BoundingBoxAsync())!.Y, 1);
    }

    public static TheoryData<string, string, string, string> EditorsWithEnd => new(
        from browser in AllBrowsers.Names
        from editor in new[]
        {
            ("/ai-prompt-inline", "Report", "Rewrite the selection"),
            ("/examples/markdown-editor", "Trip report", "Rewrite the report with AI"),
        }
        select (browser, editor.Item1, editor.Item2, editor.Item3));

    [Theory, MemberData(nameof(EditorsWithEnd))]
    public async Task End_ShouldSitInTheToolbarsRowWithTheTextUnderBoth_WhenInAnEditor(string browser, string path,
        string label, string prompt)
    {
        var page = await OpenAsync(browser, path);
        var text = page.GetByRole(AriaRole.Textbox, new() { Name = label, Exact = true });
        await Expect(page.Locator("section.tb-ai-prompt[data-ready]").First).ToBeAttachedAsync();

        // The text and the toolbar's line go as wide as the box, and the button is over the text, at the end.
        var gaps = await text.EvaluateAsync<double[]>("""
            text => {
                const box = text.closest('[data-part=control]').getBoundingClientRect();
                const row = text.closest('[data-part=editor]').querySelector('[data-part=toolbar]').parentElement;
                const button = row.querySelector('[data-part=end] button').getBoundingClientRect();
                const line = row.getBoundingClientRect();
                return [box.width - text.getBoundingClientRect().width, box.width - line.width,
                    box.right - button.right, text.getBoundingClientRect().top - button.bottom];
            }
            """);
        Assert.InRange(gaps[0], 0, 3);
        Assert.InRange(gaps[1], 0, 3);
        Assert.InRange(gaps[2], 0, 12);
        Assert.InRange(gaps[3], 0, 12);
        // Tab follows the same order.
        await Trigger(page, prompt).FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(text).ToBeFocusedAsync();
    }

    // The host keeps Blazor Server's default limit of 32 KB for a message, and a longer one ends the connection.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Prompt_ShouldGetTheWholeSelection_WhenItTakesSeveralMessages(string browser)
    {
        var page = await OpenPageAsync(browser);
        var text = string.Concat(Enumerable.Repeat("長いridge", 10_000));
        await Editor(page, "Report").ClickAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.InsertTextAsync(text);
        await Expect(Editor(page, "Report")).ToHaveTextAsync(text);
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        var prompt = page.Tb().AiPrompt("Rewrite the selection");

        await prompt.OpenAsync();
        await prompt.PromptAsync("Shout");

        Assert.Equal(text, await prompt.OriginalAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Accept_ShouldPutTheTextAtTheCaret_WhenNothingIsSelectedInTheEditor(string browser)
    {
        var page = await OpenPageAsync(browser);
        await SelectAsync(Editor(page, "Report"), 0, 0, 0, 0);
        var prompt = page.Tb().AiPrompt("Rewrite the selection");

        await prompt.OpenAsync();
        await prompt.PromptAsync("Note:");
        await prompt.AcceptAsync();

        await Expect(Editor(page, "Report")).ToHaveTextAsync("Note:The trail was muddy after the rain.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Accept_ShouldReplaceTheSelectionAsOneStepToUndo_WhenInARichTextEditor(string browser)
    {
        var page = await OpenPageAsync(browser);
        await SelectMuddyAsync(page);
        var prompt = page.Tb().AiPrompt("Rewrite the selection");

        await prompt.OpenAsync();
        await prompt.ChooseSuggestionAsync("Shout");
        await prompt.PromptAsync("Shout");
        Assert.Equal("muddy", await prompt.OriginalAsync());
        await Expect(prompt.Element.Locator("ins")).ToHaveTextAsync("MUDDY");
        await prompt.AcceptAsync();

        // The new text keeps the selection's style, and the focus goes back to the text.
        await Expect(page.GetByTestId("report")).ToHaveTextAsync(
            "<p>The trail was <strong>MUDDY</strong> after the rain.</p>");
        await Expect(Editor(page, "Report")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(Editor(page, "Report")).ToHaveTextAsync("The trail was muddy after the rain.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldStopTheSuggestionAndThenClose_WhenPressedTwice(string browser)
    {
        var page = await OpenPageAsync(browser);
        // The suggestion repeats the title, which is long enough that a slow machine still presses Escape while its
        // words arrive.
        var title = string.Join(' ', Enumerable.Repeat("ridge", 200));
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Title", Exact = true }).FillAsync(title);
        var prompt = page.Tb().AiPrompt("Rewrite the title");
        await prompt.OpenAsync();
        await Expect(page.GetByTestId("title")).ToHaveTextAsync(title);
        var box = Box(page, "Rewrite the title");

        await box.FillAsync("Shout");
        await box.PressAsync("Enter");
        await Expect(prompt.Element).ToHaveAttributeAsync("data-generating", "");
        await box.PressAsync("Escape");

        await Expect(prompt.Element.Locator("[data-part=output]")).ToHaveAttributeAsync("data-status", "stopped");
        await Expect(Panel(page, "Rewrite the title")).ToBeVisibleAsync();
        await box.PressAsync("Escape");
        await Expect(Panel(page, "Rewrite the title")).ToBeHiddenAsync();
        await Expect(page.GetByTestId("title")).ToHaveTextAsync(title);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Prompt_ShouldClose_WhenShiftTabMovesTheFocusPastItsButton(string browser)
    {
        var page = await OpenPageAsync(browser);
        await page.Tb().AiPrompt("Rewrite the title").OpenAsync();

        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Trigger(page, "Rewrite the title")).ToBeFocusedAsync();
        await Expect(Panel(page, "Rewrite the title")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Shift+Tab");

        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Title", Exact = true })).ToBeFocusedAsync();
        await Expect(Panel(page, "Rewrite the title")).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldCloseThePromptAndKeepTheFocus_WhenPressedOnItsButton(string browser)
    {
        var page = await OpenPageAsync(browser);
        await page.Tb().AiPrompt("Rewrite the title").OpenAsync();
        await Trigger(page, "Rewrite the title").FocusAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(Panel(page, "Rewrite the title")).ToBeHiddenAsync();
        await Expect(Trigger(page, "Rewrite the title")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Prompt_ShouldKeepItsBorderAndItsMarkedWords_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/ai-prompt-inline", new() { ForcedColors = ForcedColors.Active });
        await Expect(page.Locator("section.tb-ai-prompt[data-ready]")).ToHaveCountAsync(2);
        var prompt = page.Tb().AiPrompt("Rewrite the title");

        await prompt.OpenAsync();
        await prompt.PromptAsync("Shout");

        await Expect(prompt.Element).ToHaveCSSAsync("border-top-style", "solid");
        await Expect(prompt.Element).ToHaveCSSAsync("border-top-width", "1px");
        await Expect(prompt.Element.Locator("del").First).ToHaveCSSAsync("text-decoration-line", "line-through");
        await Expect(prompt.Element.Locator("ins").First).ToHaveCSSAsync("text-decoration-line", "underline");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Prompt_ShouldClose_WhenPressedOutside(string browser)
    {
        var page = await OpenPageAsync(browser);
        await page.Tb().AiPrompt("Rewrite the title").OpenAsync();

        await page.GetByTestId("report").ClickAsync();

        await Expect(Panel(page, "Rewrite the title")).ToBeHiddenAsync();
        Assert.False(await page.Tb().AiPrompt("Rewrite the title").IsOpenAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Prompt_ShouldStayOpenAndKeepItsKeys_WhenAPressInItLandsOnNoControl(string browser)
    {
        var page = await OpenPageAsync(browser);
        await MakePressesFocusAroundButtonsAsync(page);
        var prompt = page.Tb().AiPrompt("Rewrite the title");
        await prompt.OpenAsync();
        await prompt.PromptAsync("Shout");

        await Panel(page, "Rewrite the title").Locator("[data-part=original]").ClickAsync();
        await prompt.PromptAsync("Shout again");
        await Panel(page, "Rewrite the title").Locator("[data-part=original]").ClickAsync();
        await page.Keyboard.PressAsync("Escape");

        await Expect(Panel(page, "Rewrite the title")).ToBeHiddenAsync();
        await Expect(Trigger(page, "Rewrite the title")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Prompt_ShouldClose_WhenAPressOnItsButtonFocusesAnElementAroundIt(string browser)
    {
        var page = await OpenPageAsync(browser);
        await MakePressesFocusAroundButtonsAsync(page);
        await page.Tb().AiPrompt("Rewrite the title").OpenAsync();
        var trigger = Trigger(page, "Rewrite the title");

        await trigger.ClickAsync();

        // The button counts the click once it has been answered.
        await Expect(trigger).ToHaveAttributeAsync("data-clicks", "2");
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Panel(page, "Rewrite the title")).ToBeHiddenAsync();
        await Expect(trigger).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldOpenPromptAcceptAndReject_WhenUsedOnATextField(string browser)
    {
        var page = await OpenPageAsync(browser);
        var prompt = page.Tb().AiPrompt("Rewrite the title");

        await prompt.OpenAsync();
        await prompt.PromptAsync("Shout");
        Assert.Equal(["RIDGE LOOP"], await prompt.ResponsesAsync());
        // The prompt's own box isn't another text field.
        Assert.Single(await page.Tb().AllAsync<TbTextFieldLocator>());
        await prompt.RejectAsync();
        await Expect(Trigger(page, "Rewrite the title")).ToBeFocusedAsync();
        await prompt.OpenAsync();
        await prompt.PromptAsync("Shout");
        await prompt.AcceptAsync();

        await Expect(page.GetByTestId("title")).ToHaveTextAsync("RIDGE LOOP");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Title", Exact = true })).ToBeFocusedAsync();
        Assert.False(await prompt.IsOpenAsync());
    }
}
