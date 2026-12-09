using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Item groups in a virtualized select, and controls in a select's or an autocomplete's header or footer.
public class ListExtrasTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Combobox(IPage page, string name) =>
        page.GetByRole(AriaRole.Combobox, new() { Name = name, Exact = true });

    private static ILocator Readout(IPage page, string name) => page.GetByRole(AriaRole.Status, new() { Name = name });

    private async Task<IPage> OpenExtrasAsync(string browser)
    {
        var page = await OpenAsync(browser, "/list-extras");
        await Expect(Combobox(page, "Camp")).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    // What is wrong with the drawn rows: a heading not right above its group's first option, or an option in the wrong
    // group. Groups hold ten trails each, such as "Trails 11-20".
    private static Task<string[]> MisplacedRowsAsync(IPage page) =>
        page.GetByRole(AriaRole.Listbox).EvaluateAsync<string[]>("""
        list => {
            const wrong = [];
            const groupOf = number => {
                const start = Math.floor((number - 1) / 10) * 10;
                return `Trails ${start + 1}-${start + 10}`;
            };
            for (const option of list.querySelectorAll('[role=option]')) {
                const number = Number(option.dataset.text.split(' ')[1]);
                if (option.closest('[role=group]').getAttribute('aria-label') !== groupOf(number)) {
                    wrong.push(`${option.dataset.text} is in the wrong group`);
                }
            }

            const headings = list.querySelectorAll('[data-part=group-label]');
            for (const heading of headings) {
                const option = heading.nextElementSibling?.querySelector('[role=option]');
                const number = Number(option?.dataset.text.split(' ')[1]);
                if (!option || groupOf(number) !== heading.textContent || (number - 1) % 10 !== 0
                    || heading.getBoundingClientRect().bottom > option.getBoundingClientRect().top + 1) {
                    wrong.push(`${heading.textContent} isn't right above its first option`);
                }
            }

            return headings.length === 0 ? ['no heading is drawn'] : wrong;
        }
        """);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Select_ShouldKeepEachHeadingAboveItsGroup_WhenItsGroupedVirtualizedListScrolls(string browser)
    {
        var page = await OpenExtrasAsync(browser);
        var trail = Combobox(page, "Grouped trail");
        var listbox = page.GetByRole(AriaRole.Listbox, new() { Name = "Grouped trail" });

        await trail.FocusAsync();
        await trail.PressAsync("ArrowDown");
        await SelectTests.ExpectActiveAsync(page, trail, "Trail 1");
        Assert.Empty(await MisplacedRowsAsync(page));
        await listbox.EvaluateAsync("list => list.scrollTop = list.scrollHeight / 2");
        await Expect(listbox.Locator("[data-text='Trail 1']")).ToHaveCountAsync(0);
        Assert.Empty(await MisplacedRowsAsync(page));
        await page.Keyboard.PressAsync("End");
        await SelectTests.ExpectActiveAsync(page, trail, "Trail 1000");
        Assert.Empty(await MisplacedRowsAsync(page));

        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("grouped-trail")).ToHaveTextAsync("Trail 1000");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReadAnOptionsGroup_WhenItsItemsAreGrouped(string browser)
    {
        var page = await OpenExtrasAsync(browser);
        var select = page.Tb().Select("Short trail");

        Assert.Equal(new OptionInfo("Lake shore", Disabled: false, Chosen: false) { Group = "Water" },
            await select.OptionAsync("Lake shore"));
        Assert.Equal("Land", (await select.OptionAsync("Ridge loop")).Group);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Select_ShouldMoveToItsFooterAndKeepTheListOpen_WhenTabIsPressedWithTheListOpen(string browser)
    {
        var page = await OpenExtrasAsync(browser);
        var shelter = Combobox(page, "Shelter");
        var add = page.GetByRole(AriaRole.Button, new() { Name = "Add a shelter" });

        await shelter.FocusAsync();
        await shelter.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Tab");
        await Expect(add).ToBeFocusedAsync();
        await Expect(shelter).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Readout(page, "Shelters added")).ToHaveTextAsync("1");

        // Shift+Tab goes back to the list's keys, and Escape from the footer closes the list.
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(shelter).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await SelectTests.ExpectActiveAsync(page, shelter, "Fern lodge");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Escape");
        await Expect(shelter).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(shelter).ToBeFocusedAsync();

        // Tab past the footer moves on and closes the list, and moving into the footer chose nothing.
        await shelter.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await Expect(shelter).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Combobox(page, "Camp")).ToBeFocusedAsync();
        await Expect(Readout(page, "Shelter chosen")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Autocomplete_ShouldKeepTheTypedTextUntilFocusLeaves_WhenTabMovesToItsFooter(string browser)
    {
        var page = await OpenExtrasAsync(browser);
        var camp = Combobox(page, "Camp");
        var add = page.GetByRole(AriaRole.Button, new() { Name = "Add \"Dune camp\"" });

        await page.Tb().Autocomplete("Camp").TypeAsync("Dune camp");
        await camp.PressAsync("Tab");
        await Expect(add).ToBeFocusedAsync();
        await Expect(camp).ToHaveValueAsync("Dune camp");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Readout(page, "New camp")).ToHaveTextAsync("Dune camp");

        // Back in the input, Enter settles the text as it would have before: without FreeText, it goes.
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(camp).ToBeFocusedAsync();
        await Expect(camp).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("Enter");
        await Expect(camp).ToHaveValueAsync("");
        await Expect(camp).ToHaveAttributeAsync("aria-expanded", "false");

        // Leaving the field from the footer settles it as leaving the input does.
        await page.Tb().Autocomplete("Camp").TypeAsync("Elm camp");
        await camp.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Add \"Elm camp\"" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(camp).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(camp).ToHaveValueAsync("");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "After the fields" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Select_ShouldLetATextBoxInItsFooterTakeFocus_WhenItIsClicked(string browser)
    {
        var page = await OpenExtrasAsync(browser);
        var permit = Combobox(page, "Permit");
        var note = page.GetByRole(AriaRole.Textbox, new() { Name = "Permit note" });
        await Expect(permit).ToHaveAttributeAsync("data-ready", "");

        await permit.ClickAsync();
        await note.ClickAsync();
        await page.Keyboard.TypeAsync("Late");

        await Expect(note).ToBeFocusedAsync();
        await Expect(Readout(page, "Permit note shown")).ToHaveTextAsync("Late");
        await Expect(permit).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Autocomplete_ShouldHideItsFooter_WhenItIsEmpty(string browser)
    {
        var page = await OpenExtrasAsync(browser);
        var lookout = page.Tb().Autocomplete("Lookout");
        var footer = page.Locator("[data-part=popup]").Filter(new() { Has = page.GetByRole(AriaRole.Listbox,
            new() { Name = "Lookout" }) }).Locator("[data-part=footer]");

        await lookout.TypeAsync("camp");
        await Expect(footer).ToHaveTextAsync("3 lookouts match");
        await lookout.TypeAsync("alder");

        await Expect(page.GetByRole(AriaRole.Option, new() { Name = "Alder camp" })).ToBeVisibleAsync();
        await Expect(footer).ToHaveCSSAsync("display", "none");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Autocomplete_ShouldKeepTheTypedText_WhenATextBoxInItsFooterIsClicked(string browser)
    {
        var page = await OpenExtrasAsync(browser);
        var ranger = Combobox(page, "Ranger");
        var note = page.GetByRole(AriaRole.Textbox, new() { Name = "Ranger note" });

        await page.Tb().Autocomplete("Ranger").TypeAsync("Zed");
        await note.ClickAsync();
        await page.Keyboard.TypeAsync("New");

        await Expect(note).ToBeFocusedAsync();
        await Expect(Readout(page, "Ranger note shown")).ToHaveTextAsync("New");
        await Expect(ranger).ToHaveValueAsync("Zed");
        await Expect(ranger).ToHaveAttributeAsync("aria-expanded", "true");
    }
}
