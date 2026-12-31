using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TransferListTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private async Task<IPage> OpenCrewAsync(string browser, BrowserNewContextOptions? options = null)
    {
        var page = await OpenAsync(browser, "/examples/transfer-list", options);
        var crew = page.GetByRole(AriaRole.Group, new() { Name = "Trip crew" });
        foreach (var list in await crew.GetByRole(AriaRole.Listbox).AllAsync())
        {
            await Expect(list).ToHaveAttributeAsync("data-ready", "");
        }

        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TransferList_ShouldLineItsListsUpAtTheTop_WhenOneIsShorterThanTheOther(string browser)
    {
        var page = await OpenCrewAsync(browser);
        var crew = page.GetByRole(AriaRole.Group, new() { Name = "Trip crew" });
        var (available, chosen) = (crew.Locator("[data-part=available]"), crew.Locator("[data-part=chosen]"));
        var (left, right) = ((await available.BoundingBoxAsync())!, (await chosen.BoundingBoxAsync())!);

        // The lists are side by side and of different heights, and start level.
        Assert.NotEqual(left.X, right.X);
        Assert.NotEqual(left.Height, right.Height, 1.0);
        Assert.Equal(left.Y, right.Y, 0.5);
        // The buttons between them stay centered beside the taller one.
        var moves = (await crew.Locator("[data-part=moves]").BoundingBoxAsync())!;
        var taller = left.Height > right.Height ? left : right;
        Assert.Equal(taller.Y + taller.Height / 2, moves.Y + moves.Height / 2, 1.0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TransferList_ShouldMoveTheMarkedItem_WhenItsMarkedAndMovedWithTheKeys(string browser)
    {
        var page = await OpenCrewAsync(browser);
        await page.GetByRole(AriaRole.Listbox, new() { Name = "Hikers" }).FocusAsync();
        var move = page.GetByRole(AriaRole.Button, new() { Name = "Move to On this trip" });

        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Space");
        // The button turns on once the server has the mark; until then Enter on it does nothing.
        await Expect(move).Not.ToHaveAttributeAsync("aria-disabled", "true");
        await page.Keyboard.PressAsync("Tab");
        await Expect(move).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByLabel("Crew")).ToHaveTextAsync("Blake, Casey, Emery");
        await Expect(move).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Listbox, new() { Name = "On this trip" }).GetByRole(AriaRole.Option))
            .ToHaveTextAsync(["Blake", "Casey", "Emery"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SelectedOption_ShouldFillItsBoxWithTheHighlight_WhenColorsAreForced(string browser)
    {
        var page = await OpenCrewAsync(browser, new() { ForcedColors = ForcedColors.Active });
        var avery = page.GetByRole(AriaRole.Listbox, new() { Name = "Hikers" })
            .GetByRole(AriaRole.Option, new() { Name = "Avery" });

        await avery.ClickAsync();

        await Expect(avery).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(avery.Locator(".tb-select__box"))
            .ToHaveCSSAsync("background-color", await SystemColorAsync(page, "Highlight"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Option_ShouldMoveToTheOtherList_WhenDoubleClicked(string browser)
    {
        var page = await OpenCrewAsync(browser);
        var crew = page.GetByLabel("Crew");

        await page.GetByRole(AriaRole.Listbox, new() { Name = "Hikers" })
            .GetByRole(AriaRole.Option, new() { Name = "Avery" }).DblClickAsync();
        await Expect(crew).ToHaveTextAsync("Avery, Blake, Emery");
        await page.GetByRole(AriaRole.Listbox, new() { Name = "On this trip" })
            .GetByRole(AriaRole.Option, new() { Name = "Blake" }).DblClickAsync();

        await Expect(crew).ToHaveTextAsync("Avery, Emery");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task List_ShouldHaveNoActiveOption_WhenItsLastItemIsDoubleClickedAway(string browser)
    {
        var page = await OpenCrewAsync(browser);
        var hikers = page.GetByRole(AriaRole.Listbox, new() { Name = "Hikers" });

        await hikers.GetByRole(AriaRole.Option, new() { Name = "Jordan" }).DblClickAsync();

        await Expect(page.GetByLabel("Crew")).ToHaveTextAsync("Blake, Emery, Jordan");
        await Expect(hikers).Not.ToHaveAttributeAsync("aria-activedescendant", new Regex("."));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldMoveTheItemsAndWaitForThem_WhenCalled(string browser)
    {
        var page = await OpenCrewAsync(browser);
        var crew = page.Tb().TransferList("Trip crew");

        await crew.MoveAsync("Casey", "Jordan");
        await crew.MoveBackAsync("Blake");

        Assert.Equal(["Casey", "Emery", "Jordan"], await crew.ChosenAsync());
        await Expect(page.GetByLabel("Crew")).ToHaveTextAsync("Casey, Emery, Jordan");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TransferList_ShouldMoveOnlyTheItemsShown_WhenTheListIsFilteredAndAllAreMoved(string browser)
    {
        var page = await OpenCrewAsync(browser);

        await page.GetByLabel("Filter Hikers").FillAsync("er");
        await Expect(page.GetByRole(AriaRole.Listbox, new() { Name = "Hikers" }).GetByRole(AriaRole.Option))
            .ToHaveTextAsync(["Avery", "Harper"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Move all to On this trip" }).ClickAsync();

        await Expect(page.GetByLabel("Crew")).ToHaveTextAsync("Avery, Blake, Emery, Harper");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TransferList_ShouldTurnItsArrowsAround_WhenTheTextIsRightToLeft(string browser)
    {
        var page = await OpenCrewAsync(browser);
        var crew = page.GetByRole(AriaRole.Group, new() { Name = "Trip crew" });

        await crew.EvaluateAsync("fieldset => fieldset.dir = 'rtl'");

        await Expect(crew.Locator("[data-part=move-chosen] svg"))
            .ToHaveCSSAsync("transform", "matrix(-1, 0, 0, 1, 0, 0)");
    }

    // Shows Trail, Difficulty and Length, in that order.
    private async Task<(IPage Page, ILocator Shown)> OpenColumnsAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/transfer-list/order");
        var shown = page.GetByRole(AriaRole.Listbox, new() { Name = "Shown" });
        await Expect(shown).ToHaveAttributeAsync("data-ready", "");
        return (page, shown);
    }

    private static ILocator Order(IPage page) => page.GetByLabel("Order in the report");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChosenList_ShouldMoveTheActiveItem_WhenAltAndAnArrowArePressed(string browser)
    {
        var (page, shown) = await OpenColumnsAsync(browser);
        await shown.FocusAsync();
        await page.Keyboard.PressAsync("End");

        // The second press may come before the page shows the mark the first one put on the item.
        await page.Keyboard.PressAsync("Alt+ArrowUp");
        await page.Keyboard.PressAsync("Alt+ArrowUp");
        await Expect(Order(page)).ToHaveTextAsync("Length, Trail, Difficulty");
        await page.Keyboard.PressAsync("Alt+ArrowDown");

        await Expect(Order(page)).ToHaveTextAsync("Trail, Length, Difficulty");
        await Expect(shown).ToBeFocusedAsync();
        var length = shown.GetByRole(AriaRole.Option, new() { Name = "Length" });
        await Expect(shown).ToHaveAttributeAsync("aria-activedescendant", (await length.GetAttributeAsync("id"))!);
        await Expect(shown.Locator("[aria-selected=true]")).ToHaveTextAsync(["Length"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChosenList_ShouldMoveTheMarkedItems_WhenTheUserMarkedThem(string browser)
    {
        var (page, shown) = await OpenColumnsAsync(browser);
        await shown.FocusAsync();

        // Trail has only the mark the keys gave it, so the next press moves Length instead.
        await page.Keyboard.PressAsync("Home");
        await page.Keyboard.PressAsync("Alt+ArrowDown");
        await Expect(Order(page)).ToHaveTextAsync("Difficulty, Trail, Length");
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Alt+ArrowUp");
        await Expect(Order(page)).ToHaveTextAsync("Difficulty, Length, Trail");

        // Trail is marked with Length, so both move from another item.
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Space");
        await page.Keyboard.PressAsync("Home");
        await page.Keyboard.PressAsync("Alt+ArrowUp");

        await Expect(Order(page)).ToHaveTextAsync("Length, Trail, Difficulty");
        await Expect(shown.Locator("[aria-selected=true]")).ToHaveTextAsync(["Length", "Trail"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChosenList_ShouldMoveTheMarkedItems_WhenTheUserAddedToTheKeysOwnMark(string browser)
    {
        var (page, shown) = await OpenColumnsAsync(browser);
        await page.Tb().TransferList("Report columns").MoveAsync("Region");
        await shown.FocusAsync();
        await page.Keyboard.PressAsync("Home");
        await page.Keyboard.PressAsync("Alt+ArrowDown");
        await Expect(Order(page)).ToHaveTextAsync("Difficulty, Trail, Length, Region");

        // The keys marked Trail, and Shift+Space marks Length with it, so both move from Region.
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Shift+Space");
        await Expect(shown.Locator("[aria-selected=true]")).ToHaveTextAsync(["Trail", "Length"]);
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Alt+ArrowUp");

        await Expect(Order(page)).ToHaveTextAsync("Trail, Length, Difficulty, Region");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChosenList_ShouldKeepTheActiveItemInView_WhenItMovesPastTheEdge(string browser)
    {
        var (page, shown) = await OpenColumnsAsync(browser);
        // Seven items, in a list that shows five.
        await page.Tb().TransferList("Report columns").MoveAsync("Region", "Climb", "Season", "Permit");
        await shown.FocusAsync();
        await page.Keyboard.PressAsync("Home");

        for (var place = 1; place < 7; place++)
        {
            await page.Keyboard.PressAsync("Alt+ArrowDown");
        }

        await Expect(Order(page)).ToHaveTextAsync(new Regex(", Trail$"));
        var trail = (await shown.GetByRole(AriaRole.Option, new() { Name = "Trail" }).BoundingBoxAsync())!;
        var list = (await shown.BoundingBoxAsync())!;
        Assert.InRange(trail.Y + trail.Height, list.Y, list.Y + list.Height + 0.5);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveUp_ShouldKeepFocusAndTheMark_WhenTheItemReachesTheTop(string browser)
    {
        var (page, shown) = await OpenColumnsAsync(browser);
        var moveUp = page.GetByRole(AriaRole.Button, new() { Name = "Move up" });
        await shown.GetByRole(AriaRole.Option, new() { Name = "Difficulty" }).ClickAsync();
        await Expect(moveUp).Not.ToHaveAttributeAsync("aria-disabled", "true");
        await moveUp.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(Order(page)).ToHaveTextAsync("Difficulty, Trail, Length");
        await Expect(moveUp).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(moveUp).ToBeFocusedAsync();
        await Expect(shown.Locator("[aria-selected=true]")).ToHaveTextAsync(["Difficulty"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveUpAsync_ShouldMoveOnlyTheItemsNamedAndWaitForThem_WhenCalled(string browser)
    {
        var (page, _) = await OpenColumnsAsync(browser);
        var columns = page.Tb().TransferList("Report columns");

        await columns.MoveUpAsync("Length");
        // Length stays marked after its move, and this move leaves it out.
        await columns.MoveDownAsync("Trail");

        Assert.Equal(["Length", "Trail", "Difficulty"], await columns.ChosenAsync());
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => columns.MoveUpAsync("Length"));
        Assert.Equal("\"Move up\" is off: the transfer list is read-only, or the items can't move further.",
            thrown.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveUpAsync_ShouldWaitForTheLastMove_WhenTheAppSavesSlowly(string browser)
    {
        var page = await OpenAsync(browser, "/slow-fields");
        var route = page.Tb().TransferList("Route");

        // The save is slow enough for the button to show it's busy, which it does a while longer than the save takes.
        await route.MoveUpAsync("Summit");
        await route.MoveUpAsync("Summit");

        Assert.Equal(["Summit", "Trailhead", "Lake"], await route.ChosenAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OrderButtons_ShouldSitBesideOrBelowTheChosenList_WhenTheWidthChanges(string browser)
    {
        var (page, shown) = await OpenColumnsAsync(browser);
        var columns = page.GetByRole(AriaRole.Group, new() { Name = "Report columns" });
        var buttons = columns.Locator("[data-part=order]");
        var (list, beside) = ((await shown.BoundingBoxAsync())!, (await buttons.BoundingBoxAsync())!);

        await page.SetViewportSizeAsync(390, 800);
        await Expect(buttons).ToHaveCSSAsync("flex-direction", "row");

        var (stacked, below) = ((await shown.BoundingBoxAsync())!, (await buttons.BoundingBoxAsync())!);
        Assert.InRange(beside.X, list.X + list.Width, float.MaxValue);
        Assert.InRange(below.Y, stacked.Y + stacked.Height, float.MaxValue);
        // The arrows between the lists turn to point down; Move up's and Move down's don't turn.
        await Expect(columns.Locator("[data-part=move-chosen] svg")).ToHaveCSSAsync("rotate", "90deg");
        await Expect(buttons.Locator("svg").First).ToHaveCSSAsync("rotate", "none");
    }
}
