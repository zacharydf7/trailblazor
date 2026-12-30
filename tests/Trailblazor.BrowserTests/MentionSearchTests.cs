using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// A mention input's search: when it runs, and what shows while it's slow or once it fails. Also the limits that the
// mention input and the markdown editor share with the text field.
public class MentionSearchTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Listbox(IPage page, string name) =>
        page.GetByRole(AriaRole.Listbox, new() { Name = name, Exact = true, IncludeHidden = true });

    private async Task<(IPage Page, ILocator Input)> OpenFieldAsync(string browser, string label)
    {
        var page = await OpenAsync(browser, "/mention-search");
        var input = page.Tb().MentionInput(label).Input;
        await Expect(input).ToHaveAttributeAsync("data-ready", "");
        await input.FocusAsync();
        return (page, input);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MentionInput_ShouldSearchOnce_WhenANameIsTypedQuickly(string browser)
    {
        var (page, _) = await OpenFieldAsync(browser, "Comment");

        await page.Keyboard.TypeAsync("@ana");

        await Expect(Listbox(page, "Comment")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("queries")).ToHaveTextAsync("ana");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MentionInput_ShouldSearchAtOnce_WhenEnterIsPressedBeforeTypingPauses(string browser)
    {
        var (page, input) = await OpenFieldAsync(browser, "Comment");
        await page.Keyboard.TypeAsync("@");
        await Expect(Listbox(page, "Comment")).ToBeVisibleAsync();
        // Only Enter can end a pause this long.
        await Listbox(page, "Comment").EvaluateAsync("list => { list.dataset.searchDelay = '60000'; }");

        await page.Keyboard.TypeAsync("an");
        await page.Keyboard.PressAsync("Enter");

        await Expect(input).ToHaveValueAsync("@Ana Lopez ");
        await Expect(page.GetByTestId("queries")).ToHaveTextAsync(", an");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MentionInput_ShouldOpenToSayItSearchesAndThatItFailed_WhenTheSearchIsSlowOrFails(string browser)
    {
        var (page, input) = await OpenFieldAsync(browser, "Held note");
        var listbox = Listbox(page, "Held note");
        await page.Keyboard.TypeAsync("@an");
        await Expect(listbox).ToBeVisibleAsync();
        await Expect(listbox.Locator("[data-part=status]")).ToHaveTextAsync("Searching…");

        // A click event that moves no focus, which would close the list.
        await page.GetByRole(AriaRole.Button, new() { Name = "Fail" }).DispatchEventAsync("click");

        await Expect(listbox.Locator("[data-part=status]")).ToHaveTextAsync("Couldn't load suggestions.");
        await Expect(listbox).ToBeVisibleAsync();
        // The list has nothing to choose, so Enter still starts a line, which ends the mention.
        await page.Keyboard.PressAsync("Enter");
        await Expect(input).ToHaveValueAsync("@an\n");
        await Expect(listbox).ToBeHiddenAsync();
        await page.Keyboard.TypeAsync("@a");
        await Expect(listbox.Locator("[data-part=status]")).ToHaveTextAsync("Searching…");
        await page.GetByRole(AriaRole.Button, new() { Name = "Answer" }).DispatchEventAsync("click");
        await Expect(listbox.GetByRole(AriaRole.Option)).ToHaveTextAsync(["Ana Lopez"]);
        await Expect(listbox.Locator("[data-part=status]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MentionInput_ShouldNotShowEarlierSuggestions_WhenALaterSearchIsSlow(string browser)
    {
        var (page, _) = await OpenFieldAsync(browser, "Held note");
        var listbox = Listbox(page, "Held note");
        await page.Keyboard.TypeAsync("@a");
        await Expect(listbox.Locator("[data-part=status]")).ToHaveTextAsync("Searching…");
        await page.GetByRole(AriaRole.Button, new() { Name = "Answer" }).DispatchEventAsync("click");
        await Expect(listbox.GetByRole(AriaRole.Option)).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");
        await Expect(listbox).ToBeHiddenAsync();

        await page.Keyboard.TypeAsync(" @d");

        await Expect(listbox).ToBeVisibleAsync();
        Assert.Equal((1, 0), (await listbox.Locator("[data-part=status]").CountAsync(),
            await listbox.GetByRole(AriaRole.Option).CountAsync()));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RichTextEditor_ShouldListSlashCommandsAtOnce_WhenItsMentionSearchWaits(string browser)
    {
        var page = await OpenAsync(browser, "/mention-search");
        var editor = page.Tb().RichTextEditor("Shift notes");
        await Expect(Listbox(page, "Shift notes")).ToHaveAttributeAsync("data-ready", "");
        await editor.Input.ClickAsync();

        await page.Keyboard.TypeAsync("@a");
        await page.Keyboard.PressAsync("Backspace");
        await page.Keyboard.PressAsync("Backspace");
        await page.Keyboard.TypeAsync("/");

        await Expect(Listbox(page, "Shift notes")).ToBeVisibleAsync();
        // The server hears in order, so a mention searched for without the pause would be here by now.
        await Expect(page.GetByTestId("queries")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MentionInput_ShouldLeaveOutAMentionThatDoesNotFit_WhenItHasAMaxLength(string browser)
    {
        // It shows no count, and still says why the mention stays out.
        var (page, input) = await OpenFieldAsync(browser, "Reply");
        var reply = page.Tb().MentionInput("Reply");
        await reply.TypeAsync("Thank you @an");

        await Listbox(page, "Reply").GetByRole(AriaRole.Option).ClickAsync();

        await Expect(page.Locator("[data-part=announcer]")).ToContainTextAsync("7 characters left.");
        await Expect(input).ToHaveValueAsync("Thank you @an");
        // One character less leaves room for the mention and the space after it.
        await reply.TypeAsync("Thank yo @an");
        await reply.ChooseAsync("Ana Lopez");
        await Expect(input).ToHaveValueAsync("Thank yo @Ana Lopez ");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MarkdownEditor_ShouldLeaveTheTextAlone_WhenAFormatWouldPassItsMaxLength(string browser)
    {
        var page = await OpenAsync(browser, "/mention-search");
        var editor = page.Tb().MarkdownEditor("Trail notes");
        await Expect(editor.Input.Locator("xpath=ancestor::*[@data-part='editor'][1]"))
            .ToHaveAttributeAsync("data-ready", "");

        foreach (var (text, bold) in new[]
        {
            ("Steep after the ford", "Steep after the ford"), ("Steep at the ford", "Steep at the ford"),
            ("Steep at a ford!", "**Steep at a ford!**"),
        })
        {
            await editor.Input.FillAsync(text);
            await editor.Input.SelectTextAsync();
            await page.Keyboard.PressAsync("ControlOrMeta+b");
            await page.Keyboard.PressAsync("ControlOrMeta+ArrowRight");
            await Expect(editor.Input).ToHaveValueAsync(bold);
        }

        await Expect(page.Locator("[data-part=announcer]")).ToContainTextAsync("3 characters left.");
        // A value set from code can be over the limit, and taking the bold off would still leave it there.
        await page.GetByRole(AriaRole.Button, new() { Name = "Load a long note" }).ClickAsync();
        await Expect(editor.Input).ToHaveValueAsync("Go **past the wide old ford**");
        await editor.Input.EvaluateAsync("area => { area.focus(); area.setSelectionRange(5, area.value.length - 2); }");
        await page.Keyboard.PressAsync("ControlOrMeta+b");
        await Expect(page.Locator("[data-part=announcer]")).ToContainTextAsync("0 characters left.");
        await Expect(editor.Input).ToHaveValueAsync("Go **past the wide old ford**");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TextArea_ShouldCountTypingAndGrowUpToMaxLinesThenScroll_WhenGivenShowCountAndMaxLines(string browser)
    {
        var page = await OpenAsync(browser, "/mention-search");
        await Expect(page.Tb().MentionInput("Comment").Input).ToHaveAttributeAsync("data-ready", "");
        foreach (var label in new[] { "Comment", "Trail notes" })
        {
            var area = page.GetByRole(AriaRole.Textbox, new() { Name = label, Exact = true });
            var count = page.Locator($"[id='{await area.GetAttributeAsync("data-count")}'] [data-part=count-shown]");
            var start = (await area.BoundingBoxAsync())!.Height;

            await area.FocusAsync();
            await page.Keyboard.TypeAsync("Hut");
            await Expect(count).ToHaveTextAsync("3 / 20");
            await area.FillAsync("1\n2\n3\n4\n5\n6\n7\n8\n9");
            await Expect(count).ToHaveTextAsync("17 / 20");
            await page.WaitForFunctionAsync("area => area.scrollHeight > area.clientHeight", await area.ElementHandleAsync());

            var full = (await area.BoundingBoxAsync())!.Height;
            Assert.InRange(full, start * 1.5, start * 2.5);
        }
    }
}
