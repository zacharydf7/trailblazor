using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TagInputTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Features = "Trail features";

    private static ILocator Remove(IPage page, string tag) =>
        page.GetByRole(AriaRole.Button, new() { Name = $"Remove {tag}", Exact = true });

    // A synthetic paste carries its own clipboard, so the test doesn't need clipboard permission. Firefox ignores
    // clipboardData given to the constructor, so it's defined on the event instead.
    private static Task PasteAsync(ILocator input, string text) => input.EvaluateAsync("""
        (input, text) => {
            const data = new DataTransfer();
            data.setData('text/plain', text);
            const paste = new ClipboardEvent('paste', { bubbles: true, cancelable: true });
            Object.defineProperty(paste, 'clipboardData', { value: data });
            input.dispatchEvent(paste);
        }
        """, text);

    private async Task<IPage> OpenFeaturesAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tag-input");
        await Expect(page.Tb().TagInput(Features).Input).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldAddTheTypedText_WhenEnterOrACommaIsPressed(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var features = page.Tb().TagInput(Features);

        await features.AddAsync("Views");
        // AddAsync waits for the app, so the tags can be read at once.
        var added = await features.TagsAsync();
        await features.Input.PressSequentiallyAsync("Bench,");

        Assert.Equal(["Shade", "Water", "Views"], added);
        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Water", "Views", "Bench"]);
        await Expect(features.Input).ToHaveValueAsync("");
        await Expect(page.GetByText("Features: Shade, Water, Views, Bench")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldAddTheTypedText_WhenOneOfItsOwnSeparatorsIsTyped(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var packing = page.Tb().TagInput("Packing list");

        await packing.Input.PressSequentiallyAsync("Stove;");

        await Expect(packing.Tags).ToHaveTextAsync(["Tent", "Stove"]);
        await Expect(packing.Input).ToHaveValueAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldRemoveEveryTagAndKeepTheTypedText_WhenTheClearButtonIsClicked(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var packing = page.Tb().TagInput("Packing list");
        await packing.Input.PressSequentiallyAsync("Stove;Map");

        await packing.ClearAsync();

        await Expect(packing.Tags).ToHaveCountAsync(0);
        await Expect(packing.Input).ToHaveValueAsync("Map");
        await Expect(packing.Input).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldAddTheTypedText_WhenFocusLeavesTheField(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var features = page.Tb().TagInput(Features);

        await features.Input.FillAsync("Campsite");
        await features.Input.BlurAsync();

        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Water", "Campsite"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldKeepTheTypedText_WhenTheWholeWindowLosesFocus(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var features = page.Tb().TagInput(Features);
        await features.Input.FillAsync("Wat");

        // Switching windows blurs the input but leaves it the active element, which a test can only imitate.
        await features.Input.EvaluateAsync("input => input.dispatchEvent(new FocusEvent('blur'))");

        await Expect(features.Input).ToHaveValueAsync("Wat");
        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Water"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldRemoveTheLastTag_WhenBackspaceIsPressedInTheEmptyInput(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var features = page.Tb().TagInput(Features);
        await features.Input.FocusAsync();

        await page.Keyboard.PressAsync("Backspace");

        await Expect(features.Tags).ToHaveTextAsync(["Shade"]);
        await Expect(features.Input).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldMoveAlongTheTagsAndRemoveThem_WhenArrowAndDeleteKeysArePressed(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var features = page.Tb().TagInput(Features);
        await features.Input.FocusAsync();

        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Remove(page, "Water")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");
        await Expect(features.Input).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("Home");
        await Expect(Remove(page, "Shade")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Delete");

        await Expect(features.Tags).ToHaveTextAsync(["Water"]);
        await Expect(Remove(page, "Water")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(features.Input).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldRemoveTheTagAndMoveBack_WhenBackspaceIsPressedOnATag(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var features = page.Tb().TagInput(Features);
        await features.Input.FocusAsync();
        await page.Keyboard.PressAsync("ArrowLeft");

        await page.Keyboard.PressAsync("Backspace");

        await Expect(features.Tags).ToHaveTextAsync(["Shade"]);
        await Expect(Remove(page, "Shade")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldRemoveTheTagAndGoBackToTyping_WhenItsButtonIsClicked(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var features = page.Tb().TagInput(Features);

        await features.RemoveAsync("Shade");

        await Expect(features.Tags).ToHaveTextAsync(["Water"]);
        await Expect(features.Input).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldKeepARefusedTagInTheInputWithItsMessage_WhenItIsAlreadyThere(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var features = page.Tb().TagInput(Features);

        await features.AddAsync("shade");

        await Expect(features.Input).ToHaveValueAsync("shade");
        await Expect(features.Input).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(page.Locator("[data-part=error]")).ToHaveTextAsync("shade is already added.");
        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Water"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldAddEachPart_WhenAListIsPasted(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var features = page.Tb().TagInput(Features);

        await PasteAsync(features.Input, "Views, Bench\nCampsite");

        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Water", "Views", "Bench", "Campsite"]);
        await Expect(features.Input).ToHaveValueAsync("");
    }

    // The host keeps Blazor Server's default limit of 32 KB for a message, and a longer one ends the connection.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldAddEachTag_WhenTheTextPastedTakesSeveralMessages(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var features = page.Tb().TagInput(Features);
        var tag = string.Concat(Enumerable.Repeat("Loop \U0001F97E 長い ", 5_000)).Trim();

        await PasteAsync(features.Input, $"{tag}, Views");

        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Water", tag, "Views"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldCheckEachPutBackPartAgain_WhenTheyAreAddedAgain(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var features = page.Tb().TagInput(Features);
        await PasteAsync(features.Input, "water, shade, Views");
        await Expect(features.Input).ToHaveValueAsync("water, shade");

        await features.Input.PressAsync("Enter");

        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Water", "Views"]);
        await Expect(features.Input).ToHaveValueAsync("water, shade");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldSubmitTheForm_WhenEnterIsPressedInTheEmptyInput(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        var wildlife = page.Tb().TagInput("Wildlife seen");
        await wildlife.AddAsync("Elk");

        await wildlife.Input.PressAsync("Enter");

        await Expect(page.GetByText("Sent: Elk.")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldMoveToTheLastTagWithRight_WhenThePageIsRightToLeft(string browser)
    {
        var page = await OpenFeaturesAsync(browser);
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        await page.Tb().TagInput(Features).Input.FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(Remove(page, "Water")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldPostItsTags_WhenUsedInAStaticForm(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-tag-input");

        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("Shade, Water");
        await Expect(page.Tb().TagInput("Features").Tags).ToHaveTextAsync(["Shade", "Water"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldSearchOnceForTheTextTypedBeforeAPause_WhenGivenASearch(string browser)
    {
        var page = await OpenAsync(browser, "/tag-input-suggestions");
        var rangers = page.GetByRole(AriaRole.Combobox, new() { Name = "Rangers" });
        await Expect(rangers).ToHaveAttributeAsync("data-ready", "");

        await rangers.PressSequentiallyAsync("ada");

        var options = page.GetByRole(AriaRole.Listbox, new() { Name = "Rangers" }).GetByRole(AriaRole.Option);
        await Expect(options).ToHaveTextAsync(["Ada Brooks", "Adam Reyes"]);
        await Expect(page.GetByTestId("searches")).ToHaveTextAsync("1");
        await Expect(page.GetByTestId("inputs")).ToHaveTextAsync("1");
        // No suggestion is active until the arrows move to one, so Enter would add the typed text.
        Assert.Null(await rangers.GetAttributeAsync("aria-activedescendant"));
        await rangers.PressAsync("ArrowDown");
        await Expect(rangers).ToHaveAttributeAsync("aria-activedescendant",
            (await options.First.GetAttributeAsync("id"))!);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldAddTheActiveSuggestionOrElseTheTypedText_WhenEnterIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/tag-input-suggestions");
        var features = page.Tb().TagInput("Features");
        await Expect(features.Input).ToHaveAttributeAsync("data-ready", "");
        var list = page.GetByRole(AriaRole.Listbox, new() { Name = "Features" });
        await features.Input.FocusAsync();

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(list.GetByRole(AriaRole.Option)).ToHaveTextAsync(["Shade", "Shelter", "Water"]);
        await page.Keyboard.TypeAsync("sh");
        await Expect(list.GetByRole(AriaRole.Option)).ToHaveTextAsync(["Shade", "Shelter"]);
        await page.Keyboard.PressAsync("ArrowDown");
        // Up from the first suggestion wraps to the last.
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(features.Input).ToHaveAttributeAsync("aria-activedescendant",
            (await list.GetByRole(AriaRole.Option, new() { Name = "Shelter" }).GetAttributeAsync("id"))!);
        await page.Keyboard.PressAsync("Enter");

        await Expect(features.Tags).ToHaveTextAsync(["Shelter"]);
        await Expect(features.Input).ToHaveValueAsync("");
        await Expect(features.Input).ToHaveAttributeAsync("aria-expanded", "false");
        await page.Keyboard.TypeAsync("wat");
        await Expect(list.GetByRole(AriaRole.Option)).ToHaveTextAsync(["Water"]);
        await page.Keyboard.PressAsync("Escape");
        await Expect(list).ToBeHiddenAsync();
        await Expect(features.Input).ToHaveValueAsync("wat");
        // The closed list still holds "Water", which Down would move to.
        await page.Keyboard.PressAsync("Alt+ArrowDown");
        await Expect(list).ToBeVisibleAsync();
        Assert.Null(await features.Input.GetAttributeAsync("aria-activedescendant"));
        await page.Keyboard.TypeAsync("er hole");
        await page.Keyboard.PressAsync("Enter");
        await Expect(features.Tags).ToHaveTextAsync(["Shelter", "water hole"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldAddTheWaitingTextWithoutSearchingForIt_WhenTabLeavesTheField(string browser)
    {
        var page = await OpenAsync(browser, "/tag-input-suggestions");
        var rangers = page.Tb().TagInput("Rangers");
        await Expect(rangers.Input).ToHaveAttributeAsync("data-ready", "");

        await rangers.Input.PressSequentiallyAsync("ada");
        await rangers.Input.PressAsync("Tab");

        await Expect(rangers.Tags).ToHaveTextAsync(["ada"]);
        // A search the leave flushed would have reached the server before the tag did.
        await Expect(page.GetByTestId("searches")).ToHaveTextAsync("0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldLeaveEscapeToThePage_WhenItsOpenListIsTakenAway(string browser)
    {
        var page = await OpenAsync(browser, "/tag-input-suggestions");
        var features = page.Tb().TagInput("Features");
        await Expect(features.Input).ToHaveAttributeAsync("data-ready", "");
        await features.Input.PressAsync("ArrowDown");
        var list = page.GetByRole(AriaRole.Listbox, new() { Name = "Features" });
        await Expect(list.GetByRole(AriaRole.Option)).ToHaveCountAsync(3);
        await features.Input.PressAsync("ArrowDown");
        await Expect(features.Input).ToHaveAttributeAsync("aria-activedescendant", new Regex(".+"));

        // The render takes the list away before the script that showed it is replaced.
        await page.GetByTestId("stop-suggesting").EvaluateAsync("button => button.click()");
        await Expect(list).ToHaveCountAsync(0);

        // The old script is let go a moment after the render, with no mark of its own, so Escape is tried until the
        // page keeps it. A listener the old script left behind would take every one.
        await page.WaitForFunctionAsync("""
            () => {
                const escape = new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true });
                document.body.dispatchEvent(escape);
                return !escape.defaultPrevented;
            }
            """);
        Assert.Null(await features.Input.GetAttributeAsync("aria-activedescendant"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldChooseSuggestionsWithoutTheAddedTags_WhenTheTestingHelperSearches(string browser)
    {
        var page = await OpenAsync(browser, "/tag-input-suggestions");
        var rangers = page.Tb().TagInput("Rangers");
        var features = page.Tb().TagInput("Features");

        await features.SearchAsync("");
        var offered = await features.SuggestionsAsync();
        await rangers.SearchAsync("ben");
        await rangers.ChooseAsync("Ben Okafor");
        await rangers.SearchAsync("a");

        Assert.Equal(["Shade", "Shelter", "Water"], offered);
        await Expect(page.GetByTestId("rangers")).ToHaveTextAsync("Ben Okafor");
        Assert.Equal(["Ben Okafor"], await rangers.TagsAsync());
        Assert.Equal(["Ada Brooks", "Adam Reyes"], await rangers.SuggestionsAsync());
    }
}

// The page's messages are held back, as on a slow link, so a key pressed after a removal comes before its render.
public class TagInputLateRenderTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(400);

    // Keys come before a render only when the circuit is slow; in WebAssembly each key's render comes at once.
    protected override bool NeedsTheServer => true;

    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(Delay);

    // The removal moves focus a round trip after its render, so the test waits a few round trips past it.
    private static Task AfterTheRemovalAsync(IPage page) =>
        page.WaitForTimeoutAsync((float)(4 * Delay).TotalMilliseconds);

    // Shade, Water and Views, with focus in the box.
    private async Task<TbTagInputLocator> OpenWithThreeTagsAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tag-input");
        var features = page.Tb().TagInput("Trail features");
        await Expect(features.Input).ToHaveAttributeAsync("data-ready", "");
        await features.AddAsync("Views");
        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Water", "Views"]);
        await features.Input.FocusAsync();
        return features;
    }

    private async Task<TbTagInputLocator> OpenOnShadeAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tag-input");
        var features = page.Tb().TagInput("Trail features");
        await Expect(features.Input).ToHaveAttributeAsync("data-ready", "");
        await features.Input.FocusAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("Home");
        return features;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldKeepFocusWhereAKeyMovedIt_WhenTheRemovalRendersAfterTheKey(string browser)
    {
        var features = await OpenOnShadeAsync(browser);
        var page = features.Input.Page;

        await page.Keyboard.PressAsync("Delete");
        await page.Keyboard.PressAsync("End");

        await Expect(features.Tags).ToHaveTextAsync(["Water"]);
        await AfterTheRemovalAsync(page);
        await Expect(features.Input).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldFocusTheNextTag_WhenAKeyLeftFocusOnTheRemovedTagsButton(string browser)
    {
        var features = await OpenOnShadeAsync(browser);
        var page = features.Input.Page;

        await page.Keyboard.PressAsync("Delete");
        await page.Keyboard.PressAsync("Home");

        await Expect(features.Tags).ToHaveTextAsync(["Water"]);
        await AfterTheRemovalAsync(page);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Water", Exact = true })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldFocusTheTagAfterTheRemovedOne_WhenAKeyMovedToATagBeforeTheRender(string browser)
    {
        var features = await OpenWithThreeTagsAsync(browser);
        var page = features.Input.Page;
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("Home");

        await page.Keyboard.PressAsync("Delete");
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(features.Tags).ToHaveTextAsync(["Water", "Views"]);
        await AfterTheRemovalAsync(page);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Water", Exact = true })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldKeepFocusOnTheTagBefore_WhenAKeyMovedBackToItBeforeTheRender(string browser)
    {
        var features = await OpenWithThreeTagsAsync(browser);
        var page = features.Input.Page;
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowLeft");

        await page.Keyboard.PressAsync("Delete");
        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Views"]);
        await AfterTheRemovalAsync(page);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Shade", Exact = true })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldKeepFocusOnTheFirstTag_WhenHomeIsPressedAfterRemovingAMiddleOne(string browser)
    {
        var features = await OpenWithThreeTagsAsync(browser);
        var page = features.Input.Page;
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowLeft");

        await page.Keyboard.PressAsync("Delete");
        await page.Keyboard.PressAsync("Home");

        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Views"]);
        await AfterTheRemovalAsync(page);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Shade", Exact = true })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldKeepFocusOnTheLastTag_WhenTwoArrowsReachItBeforeTheRender(string browser)
    {
        var features = await OpenWithThreeTagsAsync(browser);
        var page = features.Input.Page;
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("Home");

        await page.Keyboard.PressAsync("Delete");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(features.Tags).ToHaveTextAsync(["Water", "Views"]);
        await AfterTheRemovalAsync(page);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Views", Exact = true })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldLeaveFocusOutOfTheField_WhenAKeyMovedItOutBeforeTheRender(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tag-input");
        var features = page.Tb().TagInput("Trail features");
        await Expect(features.Input).ToHaveAttributeAsync("data-ready", "");
        await features.Input.FocusAsync();

        await page.Keyboard.PressAsync("Backspace");
        await page.Keyboard.PressAsync("Tab");

        await Expect(features.Tags).ToHaveTextAsync(["Shade"]);
        await AfterTheRemovalAsync(page);
        Assert.False(await features.Input.EvaluateAsync<bool>(
            "input => input.closest('[data-part=control]').contains(document.activeElement)"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldRemoveOnlyTheFocusedTag_WhenDeleteIsPressedTwiceBeforeTheRender(string browser)
    {
        var features = await OpenWithThreeTagsAsync(browser);
        var page = features.Input.Page;
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Water", Exact = true })).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Delete");
        await page.Keyboard.PressAsync("Delete");

        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Views"]);
        await AfterTheRemovalAsync(page);
        await Expect(features.Tags).ToHaveTextAsync(["Shade", "Views"]);
    }
}
