using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class ListBoxTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator ListBox(IPage page, string name) =>
        page.GetByRole(AriaRole.Listbox, new() { Name = name, Exact = true });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SelectedOption_ShouldTakeTheHighlight_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/listbox", new() { ForcedColors = ForcedColors.Active });
        var creek = ListBox(page, "Trail").GetByRole(AriaRole.Option, new() { Name = "Creek path" });

        await Expect(creek).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(creek).ToHaveCSSAsync("background-color", await SystemColorAsync(page, "Highlight"));
        await Expect(creek).ToHaveCSSAsync("color", await SystemColorAsync(page, "HighlightText"));
        await Expect(ListBox(page, "Trail").GetByRole(AriaRole.Option, new() { Name = "Ridge loop" }))
            .Not.ToHaveCSSAsync("background-color", await SystemColorAsync(page, "Highlight"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldWrapALongOption_WhenItIsWiderThanTheList(string browser)
    {
        var page = await OpenAsync(browser, "/examples/listbox");
        var list = ListBox(page, "Permit number");

        var longOption = await list.GetByRole(AriaRole.Option, new() { Name = "A permit for groups" }).BoundingBoxAsync();
        var shortOption = await list.GetByRole(AriaRole.Option, new() { Name = "Permit 1", Exact = true }).BoundingBoxAsync();

        Assert.True(longOption!.Height > shortOption!.Height, $"The option is {longOption.Height}px tall.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldBeAsTallAsRowsWholeOptions_WhenShownWithOrWithoutABoxSizingReset(string browser)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, "/examples/listbox");
        // Trail has six options in four rows; each size's list has three options in three rows.
        var lists = new[] { ("Trail", 4), ("Small start time", 3), ("Medium start time", 3), ("Large start time", 3) };

        foreach (var reset in new[] { false, true })
        {
            if (reset)
            {
                await page.AddStyleTagAsync(new() { Content = "*, *::before, *::after { box-sizing: border-box; }" });
            }

            foreach (var (name, rows) in lists)
            {
                // The list's height, and the height of its first option times the rows.
                var heights = await ListBox(page, name).EvaluateAsync<double[]>(
                    "(list, rows) => [list.clientHeight, rows * list.querySelector('[role=option]').offsetHeight]",
                    rows);
                Assert.True(Math.Abs(heights[0] - heights[1]) <= 1,
                    $"{name} is {heights[0]}px tall for {heights[1]}px of rows, with a reset: {reset}.");
            }
        }
    }

    private async Task<IPage> OpenListBoxAsync(string browser, string name)
    {
        var page = await OpenAsync(browser, "/examples/listbox");
        await Expect(ListBox(page, name)).ToHaveAttributeAsync("data-ready", "");
        await ListBox(page, name).FocusAsync();
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldChooseTheOptionItMovesTo_WhenTheArrowKeysAreUsed(string browser)
    {
        var page = await OpenListBoxAsync(browser, "Trail");
        var trail = page.GetByText("Trail: ");

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(trail).ToHaveTextAsync("Trail: Summit spur");
        // Lakeshore is disabled, so it is skipped.
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(trail).ToHaveTextAsync("Trail: Old mill");
        await page.Keyboard.PressAsync("Home");
        await Expect(trail).ToHaveTextAsync("Trail: Ridge loop");
        await page.Keyboard.PressAsync("End");
        await Expect(trail).ToHaveTextAsync("Trail: Fern gully");
        await page.Keyboard.PressAsync("ArrowUp");

        await Expect(trail).ToHaveTextAsync("Trail: Old mill");
        await Expect(ListBox(page, "Trail")).ToHaveAttributeAsync("aria-activedescendant",
            (await page.GetByRole(AriaRole.Option, new() { Name = "Old mill" }).GetAttributeAsync("id"))!);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldJumpToTheOptionTyped_WhenLettersAreTyped(string browser)
    {
        var page = await OpenListBoxAsync(browser, "Trail");

        await page.Keyboard.TypeAsync("fe");

        await Expect(page.GetByText("Trail: ")).ToHaveTextAsync("Trail: Fern gully");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldScrollTheActiveOptionIntoView_WhenItIsBelowTheRowsShown(string browser)
    {
        var page = await OpenListBoxAsync(browser, "Trail");
        var fern = ListBox(page, "Trail").GetByRole(AriaRole.Option, new() { Name = "Fern gully" });

        Assert.True(await ListBox(page, "Trail").EvaluateAsync<bool>("list => list.scrollHeight > list.clientHeight"));
        await page.Keyboard.PressAsync("End");

        await Expect(fern).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiListBox_ShouldToggleWithSpaceAndExtendWithShift_WhenTheKeysAreUsed(string browser)
    {
        var page = await OpenListBoxAsync(browser, "Gear to pack");
        var packing = page.GetByText("Packing: ");

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(packing).ToHaveTextAsync("Packing: Tent");
        await page.Keyboard.PressAsync("Space");
        await Expect(packing).ToHaveTextAsync("Packing: Tent, Stove");
        await page.Keyboard.PressAsync("Shift+ArrowDown");
        await Expect(packing).ToHaveTextAsync("Packing: Tent, Stove, Water filter");
        await page.Keyboard.PressAsync("Home");
        await page.Keyboard.PressAsync("Space");

        await Expect(packing).ToHaveTextAsync("Packing: Stove, Water filter");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldDropTheActiveOptionsRing_WhenFocusLeaves(string browser)
    {
        var page = await OpenListBoxAsync(browser, "Trail");
        var active = page.GetByRole(AriaRole.Option, new() { Name = "Creek path" });
        await Expect(active).ToHaveAttributeAsync("data-active", "");

        await page.Keyboard.PressAsync("Tab");

        await Expect(ListBox(page, "Gear to pack")).ToBeFocusedAsync();
        await Expect(active).ToHaveCSSAsync("outline-style", "none");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldTakeFocus_WhenItsLabelIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/listbox");
        await Expect(ListBox(page, "Trail")).ToHaveAttributeAsync("data-ready", "");

        await page.GetByText("Trail", new() { Exact = true }).ClickAsync();

        await Expect(ListBox(page, "Trail")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldChooseTheOption_WhenItIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/listbox");

        await page.GetByRole(AriaRole.Option, new() { Name = "Ridge loop" }).ClickAsync();

        await Expect(page.GetByText("Trail: ")).ToHaveTextAsync("Trail: Ridge loop");
        await Expect(ListBox(page, "Trail")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldPostTheChosenOptions_WhenUsedInAStaticForm(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-listbox");

        await page.GetByLabel("Trail").SelectOptionAsync("Creek path");
        await page.GetByLabel("Gear").SelectOptionAsync(["Tent", "Headlamp"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("Creek path | Tent, Headlamp");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldShowItsEmptyMessageInMutedText_WhenRenderedStaticallyWithNoOptions(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-listbox");
        var status = page.GetByLabel("Saved trips").Locator("option[data-part=status]");

        await Expect(status).ToHaveTextAsync("Nothing to choose from");
        Assert.Equal(await MutedColorAsync(page),
            await status.EvaluateAsync<string>("status => getComputedStyle(status).color"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldTreatItsItemsAsOptions_WhenTheyComeFromItems(string browser)
    {
        var page = await OpenAsync(browser, "/examples/listbox/items");
        var (stop, camps) = (page.Tb().ListBox("Overnight stop"), page.Tb().ListBox("Camps to book"));
        var stopList = page.GetByRole(AriaRole.Listbox, new() { Name = "Overnight stop" });
        var campList = page.GetByRole(AriaRole.Listbox, new() { Name = "Camps to book" });

        await stop.ChooseAsync("Eagle ridge, 2 free");
        await stopList.PressAsync("Home");
        await Expect(stopList.GetByRole(AriaRole.Option, new() { Selected = true })).ToHaveAttributeAsync("data-text",
            "Cedar flats, 4 free");
        await stopList.PressAsync("p");
        await camps.ChooseAsync("Pine hollow, 7 free");
        await campList.PressAsync("ControlOrMeta+a");

        await Expect(stopList.GetByRole(AriaRole.Option, new() { Selected = true })).ToHaveAttributeAsync("data-text",
            "Pine hollow, 7 free");
        await Expect(campList.GetByRole(AriaRole.Option, new() { Selected = true })).ToHaveCountAsync(3);
        Assert.Equal(["Pine hollow, 7 free"], await stop.SelectedAsync());
        Assert.Equal(["Cedar flats, 4 free", "Eagle ridge, 2 free", "Pine hollow, 7 free"],
            await camps.SelectedAsync());
        Assert.Equal("High country", (await camps.OptionAsync("Eagle ridge, 2 free")).Group);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldChooseOptionsByName_WhenGivenAnInteractiveListboxsLabel(string browser)
    {
        var page = await OpenAsync(browser, "/examples/listbox");

        await page.Tb().ListBox("Trail").ChooseAsync("Old mill");
        await page.Tb().ListBox("Gear to pack").ChooseAsync("Stove", "Headlamp");
        await page.Tb().ListBox("Gear to pack").ChooseAsync("Tent");

        await Expect(page.GetByText("Trail: ")).ToHaveTextAsync("Trail: Old mill");
        await Expect(page.GetByText("Packing: ")).ToHaveTextAsync("Packing: Tent, Stove, Headlamp");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldReadUnchooseAndClearTheChosenOptions_WhenTheListboxIsMultiple(string browser)
    {
        var page = await OpenAsync(browser, "/examples/listbox");
        var gear = page.Tb().ListBox("Gear to pack");
        await gear.ChooseAsync("Tent", "Stove", "Headlamp");

        await gear.UnchooseAsync("Stove");
        Assert.Equal(["Tent", "Headlamp"], await gear.SelectedAsync());
        await gear.ClearAsync();

        await Expect(page.GetByText("Packing: ")).ToHaveTextAsync("Packing: nothing");
        await Assert.ThrowsAsync<InvalidOperationException>(() => page.Tb().ListBox("Trail").UnchooseAsync("Old mill"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldChooseTheNativeWay_WhenTheListboxIsRenderedStatically(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-listbox");

        await page.Tb().ListBox("Trail").ChooseAsync("Ridge loop");
        await page.Tb().ListBox("Gear").ChooseAsync("Stove");
        await page.Tb().ListBox("Gear").ChooseAsync("Tent");
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("Ridge loop | Tent, Stove");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldThrow_WhenGivenSeveralOptionsForASingleListbox(string browser)
    {
        var page = await OpenAsync(browser, "/examples/listbox");

        await Assert.ThrowsAsync<ArgumentException>(
            () => page.Tb().ListBox("Trail").ChooseAsync("Old mill", "Ridge loop"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldThrowAtOnce_WhenTheOptionIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/examples/listbox");

        var trail = page.Tb().ListBox("Trail");

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => trail.ChooseAsync("Lakeshore"));

        Assert.Equal("The option \"Lakeshore\" is disabled.", refusal.Message);
        Assert.DoesNotContain("Lakeshore", await trail.SelectedAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Fill_ShouldMakeTheListAsTallAsItsContainerAndScrollTheRest_WhenSet(string browser)
    {
        var page = await OpenAsync(browser, "/examples/listbox/fill");
        var list = page.GetByRole(AriaRole.Listbox, new() { Name = "Starting points" });

        // How far the field's bottom is from the bottom of its panel's content box, and the list's from its box's.
        var gaps = await list.EvaluateAsync<double[]>("""
            list => {
                const inner = box => {
                    const style = getComputedStyle(box);
                    return box.getBoundingClientRect().bottom - parseFloat(style.paddingBottom)
                        - parseFloat(style.borderBottomWidth);
                };
                return [inner(list.closest('.tb-surface')) - list.closest('.tb-field').getBoundingClientRect().bottom,
                    inner(list.closest('.tb-field__control')) - list.getBoundingClientRect().bottom];
            }
            """);

        Assert.Equal(0, gaps[0], 1.0);
        Assert.Equal(0, gaps[1], 1.0);
        Assert.True(await list.EvaluateAsync<bool>("list => list.scrollHeight > list.clientHeight"),
            "The options should scroll in the room the list fills.");
    }
}
