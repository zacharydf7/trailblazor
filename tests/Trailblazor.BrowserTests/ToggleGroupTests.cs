using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class ToggleGroupTests(BrowserFixture fixture) : ToggleGroupKeysTests(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToggleGroup_ShouldClearThePressedItem_WhenItIsPressedAgainInAClearableGroup(string browser)
    {
        var page = await OpenGroupsAsync(browser);
        var miles = Item(page, "Distance units", "Miles");

        await miles.ClickAsync();
        await Expect(page.GetByText("Units: ")).ToHaveTextAsync("Units: Miles");
        await miles.ClickAsync();

        await Expect(page.GetByText("Units: ")).ToHaveTextAsync("Units: none");
        await Expect(miles).ToHaveAttributeAsync("aria-pressed", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToggleGroup_ShouldFillThePressedItemWithTheHighlight_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/toggle-group", new() { ForcedColors = ForcedColors.Active });

        await Expect(Item(page, "Map view", "Trails"))
            .ToHaveCSSAsync("background-color", await SystemColorAsync(page, "Highlight"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToggleGroup_ShouldFillAReadOnlyGroupsPressedItemWithTheHighlight_WhenColorsAreForced(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/toggle-group/disabled",
            new() { ForcedColors = ForcedColors.Active });

        await Expect(Item(page, "Trail grade, set by the ranger", "Hard"))
            .ToHaveCSSAsync("background-color", await SystemColorAsync(page, "Highlight"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToggleGroup_ShouldKeepThePressedItemsHighlight_WhenHoveredWithColorsForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/toggle-group", new() { ForcedColors = ForcedColors.Active });
        var highlight = await SystemColorAsync(page, "Highlight");

        // The outlined group and the quiet text one each have a hover fill of their own.
        foreach (var (group, item) in new[] { ("Map view", "Trails"), ("Note style", "Bold") })
        {
            await Item(page, group, item).HoverAsync();
            await Expect(Item(page, group, item)).ToHaveCSSAsync("background-color", highlight);
        }

        // A disabled pressed item keeps it too, since the hover rules skip disabled buttons.
        var bold = Item(page, "Note style", "Bold");
        await bold.EvaluateAsync("bold => bold.disabled = true");
        await bold.HoverAsync(new() { Force = true });
        await Expect(bold).ToHaveCSSAsync("background-color", highlight);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToggleGroup_ShouldStopOnADisabledItemAndShowItsReason_WhenItHasOne(string browser)
    {
        var page = await OpenAsync(browser, "/examples/toggle-group/disabled");
        var detail = page.Tb().ToggleGroup("Map detail");
        await Expect(detail.Element).ToHaveAttributeAsync("data-ready", "");
        var relief = Item(page, "Map detail", "Relief");
        await Item(page, "Map detail", "Flat").FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(relief).ToBeFocusedAsync();
        await Expect(relief.Locator("[data-part=tooltip]")).ToBeVisibleAsync();
        await Expect(relief).ToHaveAccessibleDescriptionAsync("Zoom in to see relief.");
        Assert.Equal("Zoom in to see relief.", await detail.DisabledReasonAsync("Relief"));
        Assert.Null(await detail.DisabledReasonAsync("Flat"));
        await page.Keyboard.PressAsync("Enter");
        await Expect(relief).ToHaveAttributeAsync("data-clicks", "1");
        Assert.Equal(["Flat"], await detail.PressedAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldSayWhyAndLeaveOnlyDisabledItemsDimmed_WhenTheGroupIsDisabledOrReadOnly(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/toggle-group/disabled");
        var grade = page.Tb().ToggleGroup("Trail grade, set by the ranger");
        var season = page.Tb().ToggleGroup("Season on the old map");

        var readOnly = await Assert.ThrowsAsync<InvalidOperationException>(() => grade.ChooseAsync("Easy"));
        var disabled = await Assert.ThrowsAsync<InvalidOperationException>(() => season.ChooseAsync("Winter"));

        Assert.Equal("This toggle group is read-only, so its choices can't be changed.", readOnly.Message);
        Assert.Equal("\"Winter\" is disabled.", disabled.Message);
        await Expect(Item(page, "Trail grade, set by the ranger", "Easy")).ToHaveCSSAsync("opacity", "1");
        await Expect(Item(page, "Trail grade, set by the ranger", "Hard")).ToHaveCSSAsync("cursor", "default");
        await Expect(Item(page, "Season on the old map", "Winter")).Not.ToHaveCSSAsync("opacity", "1");
        Assert.Equal(["Hard"], await grade.PressedAsync());
    }
}
