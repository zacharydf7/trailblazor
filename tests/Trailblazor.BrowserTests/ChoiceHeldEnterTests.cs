namespace Trailblazor.BrowserTests;

public class ChoiceHeldEnterTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private async Task<(IPage Page, ILocator Field)> OpenFieldAsync(string browser, string example, string name)
    {
        var page = await OpenAsync(browser, "/examples/" + example);
        var field = page.GetByRole(AriaRole.Combobox, new() { Name = name, Exact = true });
        await Expect(field).ToHaveAttributeAsync("data-ready", "");
        await field.FocusAsync();
        return (page, field);
    }

    public static TheoryData<string, string> Keys => new(
        from browser in AllBrowsers.Names
        from key in new[] { "Enter", "Space" }
        select (browser, key));

    public static TheoryData<string, string> MentionKeys => new(
        from browser in AllBrowsers.Names
        from key in new[] { "Enter", "Tab" }
        select (browser, key));

    [Theory, MemberData(nameof(Keys))]
    public async Task Select_ShouldOpenOrChooseOnce_WhenTheKeyIsHeld(string browser, string key)
    {
        var (page, shipping) = await OpenFieldAsync(browser, "select/options-and-value", "Shipping");
        var value = page.Locator("output");

        await HoldKeyAsync(page, key);
        await Expect(shipping).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(value).ToHaveTextAsync("Shipping value: null");
        await HoldKeyAsync(page, key);

        await Expect(shipping).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(value).ToHaveTextAsync("Shipping value: Standard");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Cascader_ShouldOpenOneLevel_WhenEnterIsHeld(string browser)
    {
        var (page, trailhead) = await OpenFieldAsync(browser, "cascader/basic", "Trailhead");
        await page.Keyboard.PressAsync("ArrowDown");

        await HoldEnterAsync(page);

        await Expect(page.Locator("[data-part=popup] [data-part=option][data-active]"))
            .ToHaveAccessibleNameAsync("Pine Hollow, more choices");
        await Expect(trailhead).ToHaveValueAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Cascader_ShouldChooseWithoutSubmittingItsForm_WhenEnterIsHeldAtTheEndOfAPath(string browser)
    {
        var page = await OpenAsync(browser, "/held-enter");
        var trailhead = page.GetByRole(AriaRole.Combobox, new() { Name = "Trailhead" });
        await Expect(trailhead).ToHaveAttributeAsync("data-ready", "");
        await trailhead.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(trailhead).ToHaveAttributeAsync("aria-expanded", "true");

        await HoldEnterAsync(page);

        await Expect(trailhead).ToHaveValueAsync("Pine Hollow");
        await Expect(page.GetByLabel("Submits")).ToHaveTextAsync("0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldAddATagWithoutSubmittingItsForm_WhenEnterIsHeld(string browser)
    {
        var page = await OpenAsync(browser, "/held-enter");
        var features = page.GetByRole(AriaRole.Combobox, new() { Name = "Features" });
        await Expect(features).ToHaveAttributeAsync("data-ready", "");

        await features.PressSequentiallyAsync("Bench");
        await HoldEnterAsync(page);
        await Expect(page.GetByLabel("Features added")).ToHaveTextAsync("Bench");
        await features.PressSequentiallyAsync("Sha");
        await Expect(page.GetByRole(AriaRole.Option)).ToHaveTextAsync(["Shade"]);
        await page.Keyboard.PressAsync("ArrowDown");
        await HoldEnterAsync(page);

        await Expect(page.GetByLabel("Features added")).ToHaveTextAsync("Bench, Shade");
        await Expect(page.GetByLabel("Submits")).ToHaveTextAsync("0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Autocomplete_ShouldChooseWithoutSubmittingItsForm_WhenEnterIsHeld(string browser)
    {
        var (page, river) = await OpenFieldAsync(browser, "autocomplete/validation", "River");
        await page.EvaluateAsync(
            "() => { window.submits = 0; document.addEventListener('submit', () => window.submits++, true); }");
        await river.FillAsync("Wil");
        await Expect(page.GetByRole(AriaRole.Option)).ToHaveTextAsync(["Willow"]);
        await page.Keyboard.PressAsync("ArrowDown");

        await HoldEnterAsync(page);

        await Expect(river).ToHaveValueAsync("Willow");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.submits"));
    }

    [Theory, MemberData(nameof(MentionKeys))]
    public async Task MentionInput_ShouldChooseOnceAndKeepFocus_WhenTheKeyIsHeld(string browser, string key)
    {
        var page = await OpenAsync(browser, "/examples/mention-input/basic");
        var comment = page.GetByRole(AriaRole.Textbox, new() { Name = "Comment" });
        await Expect(comment).ToHaveAttributeAsync("data-ready", "");
        await comment.PressSequentiallyAsync("Hi @an");
        await Expect(page.GetByRole(AriaRole.Option, new() { Name = "Ana Lopez" })).ToBeVisibleAsync();

        await HoldKeyAsync(page, key);

        await Expect(comment).ToHaveValueAsync("Hi @Ana Lopez ");
        await Expect(comment).ToBeFocusedAsync();
    }
}
