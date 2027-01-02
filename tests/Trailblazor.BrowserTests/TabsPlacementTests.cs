using System.Text.Json;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TabsPlacementTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator List(IPage page, string name) =>
        page.GetByRole(AriaRole.Tablist, new() { Name = name, Exact = true });

    private static ILocator Panel(ILocator list) =>
        list.Locator("xpath=..").Locator(":scope > [role=tabpanel]:not([hidden])");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tabs_ShouldSitOnTheirSideOfThePanel_WhenPlacedOnEachSide(string browser)
    {
        var page = await OpenAsync(browser, "/tabs-placement");

        foreach (var (name, side) in new[]
        {
            ("below", "under"), ("before", "left"), ("after", "right"),
            ("Flipped below", "under"), ("Flipped before", "right"), ("Flipped after", "left"),
        })
        {
            var list = (await List(page, name).BoundingBoxAsync())!;
            var panel = (await Panel(List(page, name)).BoundingBoxAsync())!;
            var placed = side switch
            {
                "under" => list.Y >= panel.Y + panel.Height - 0.5,
                "left" => list.X + list.Width <= panel.X + 0.5 && Math.Abs(list.Y - panel.Y) < 1,
                _ => list.X >= panel.X + panel.Width - 0.5 && Math.Abs(list.Y - panel.Y) < 1,
            };
            Assert.True(placed, $"The {name} list isn't {side} its panel.");
        }

        // A column after its panel keeps its add button under the tabs, in the column.
        var after = List(page, "after");
        var (column, add) = ((await after.BoundingBoxAsync())!,
            (await after.Locator("xpath=..").Locator("[data-part=add]").BoundingBoxAsync())!);
        Assert.True(add.Y >= column.Y + column.Height - 1 && add.X >= column.X - 1,
            "The add button isn't under the column.");

        // A column after its panel draws the lines of its cells only on their side facing the panel.
        await Expect(List(page, "Tall").Locator("xpath=..").Locator("[data-part=scroll-end]")).ToBeVisibleAsync();
        foreach (var (name, cells, inner) in new[]
        {
            ("after", ".tb-tabs__actions", "left"), ("Flipped after", ".tb-tabs__actions", "right"),
            ("Tall", ".tb-tabs__scroll:not([hidden])", "left"),
        })
        {
            var lined = await List(page, name).Locator("xpath=..").Locator($":scope > :is({cells})")
                .EvaluateAllAsync<string[]>("""
                    cells => cells.map(cell => ['top', 'right', 'bottom', 'left']
                        .filter(side => getComputedStyle(cell).getPropertyValue(`border-${side}-width`) !== '0px')
                        .join(' '))
                    """);
            Assert.NotEmpty(lined);
            Assert.All(lined, sides => Assert.Equal(inner, sides));
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tabs_ShouldKeepThePanelsContentOffTheDivider_WhenTheColumnIsAfterThePanel(string browser)
    {
        var page = await OpenAsync(browser, "/tabs-placement");

        foreach (var name in new[] { "after", "Flipped after" })
        {
            var list = (await List(page, name).BoundingBoxAsync())!;
            var content = await Panel(List(page, name)).EvaluateAsync<float[]>("""
                panel => {
                    const box = panel.getBoundingClientRect();
                    const style = getComputedStyle(panel);
                    return [box.left + parseFloat(style.paddingLeft), box.right - parseFloat(style.paddingRight)];
                }
                """);
            var gap = name == "after" ? list.X - content[1] : content[0] - (list.X + list.Width);
            Assert.InRange(gap, 15.5, 16.5);
        }
    }

    public static TheoryData<string, string, string> PagesInEachDirection => new(
        from browser in AllBrowsers.Names
        from path in new[] { "/tabs-placement", "/tab-variants" }
        from direction in new[] { "ltr", "rtl" }
        select (browser, path, direction));

    // How many lists on each page have a shown panel to check against.
    private static readonly Dictionary<string, int> ListsWithAPanel =
        new() { ["/tabs-placement"] = 10, ["/tab-variants"] = 3 };

    // Each list's line is checked against the side its shown panel is on, and a pill list's copy of the fill against
    // the selected tab, 1px inside it. Reduced motion, so a line moved by the change of direction is read where it
    // lands.
    [Theory, MemberData(nameof(PagesInEachDirection))]
    public async Task Tabs_ShouldLineTheSelectedTabsEdgeThatFacesThePanel_WhenPlacedOnEachSide(string browser,
        string path, string direction)
    {
        var page = await OpenAsync(browser, path, new() { ReducedMotion = ReducedMotion.Reduce });

        var result = await page.EvaluateAsync<JsonElement>("""
            ([direction, browser]) => {
                document.documentElement.dir = direction;
                const misplaced = [];
                let checked = 0;
                for (const list of document.querySelectorAll('[role=tablist]')) {
                    const tab = list.querySelector(':scope > [aria-selected=true]');
                    const panel = list.parentElement.querySelector(':scope > [role=tabpanel]:not([hidden])');
                    if (!tab || !panel) {
                        continue;
                    }

                    checked++;
                    const name = list.getAttribute('aria-label');
                    const ownLine = getComputedStyle(tab).boxShadow;
                    // A soft tab has an edge all around, which isn't a line.
                    if (!/^(none|rgba\(0, 0, 0, 0\))|0px 0px 0px 1px inset$/.test(ownLine)) {
                        misplaced.push(`${name}: the tab draws a line of its own, ${ownLine}`);
                    }

                    const line = getComputedStyle(list, '::after');
                    const pill = list.parentElement.matches('.tb-tabs--soft, .tb-tabs--filled');
                    if (line.content === 'none') {
                        misplaced.push(`${name}: the list draws no ${pill ? 'fill' : 'line'}`);
                        continue;
                    }

                    const [box, selected, shown] = [list, tab, panel].map(element => element.getBoundingClientRect());
                    const drawn = [box.left + list.clientLeft + parseFloat(line.left) - list.scrollLeft,
                        box.top + list.clientTop + parseFloat(line.top) - list.scrollTop,
                        parseFloat(line.width), parseFloat(line.height)];
                    const edge = shown.top >= box.bottom - 1 ? 'bottom' : shown.bottom <= box.top + 1 ? 'top'
                        : shown.left >= box.right - 1 ? 'right' : 'left';
                    const expected = pill
                        ? [selected.left + 1, selected.top + 1, selected.width - 2, selected.height - 2]
                        : {
                            bottom: [selected.left, selected.bottom - 2, selected.width, 2],
                            top: [selected.left, selected.top, selected.width, 2],
                            right: [selected.right - 2, selected.top, 2, selected.height],
                            left: [selected.left, selected.top, 2, selected.height],
                        }[edge];
                    // In a right-to-left row that scrolls sideways, Chromium reports the line's left and right from
                    // another origin, though it draws the line in the right place.
                    const skewed = browser === 'chromium' && list.scrollWidth > list.clientWidth
                        && getComputedStyle(list).direction === 'rtl';
                    const compared = skewed ? [1, 2, 3] : [0, 1, 2, 3];
                    if (compared.some(index => Math.abs(drawn[index] - expected[index]) > 0.5)) {
                        misplaced.push(`${name}: the ${pill ? 'fill' : 'line'} is at ${drawn.map(Math.round)}, not `
                            + `${pill ? 'over the tab' : `along the ${edge} edge`} at ${expected.map(Math.round)}`);
                    }
                }

                return { checked, misplaced };
            }
            """, new[] { direction, browser });

        Assert.Empty(result.GetProperty("misplaced").EnumerateArray().Select(entry => entry.GetString()));
        Assert.True(result.GetProperty("checked").GetInt32() >= ListsWithAPanel[path],
            $"Only {result.GetProperty("checked").GetInt32()} lists were checked.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tabs_ShouldLineTheSelectedTabsEdgeThatFacesThePanel_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/tabs-placement", new() { ForcedColors = ForcedColors.Active });

        foreach (var (name, edge) in new[]
        {
            ("below", "top"), ("before", "right"), ("after", "left"),
            ("Flipped below", "top"), ("Flipped before", "left"), ("Flipped after", "right"),
        })
        {
            var lined = await List(page, name).GetByRole(AriaRole.Tab).EvaluateAllAsync<string[]>("""
                tabs => tabs.map(tab => {
                    const style = getComputedStyle(tab);
                    return ['top', 'right', 'bottom', 'left']
                        .filter(side => style.getPropertyValue(`border-${side}-width`) !== '0px').join(' ');
                })
                """);

            Assert.Equal([edge, ""], lined);
            // The border is the only mark: the list draws no line of its own.
            Assert.Equal("none", await List(page, name).EvaluateAsync<string>(
                "list => getComputedStyle(list, '::after').content"));
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tabs_ShouldScrollTheColumnAndTurnEachButtonOffAtItsEnd_WhenItsScrollButtonsAreClicked(
        string browser)
    {
        var page = await OpenAsync(browser, "/tabs-placement");
        var list = List(page, "Tall");
        var tabs = list.Locator("xpath=..");
        var (start, end) = (tabs.Locator("[data-part=scroll-start]"), tabs.Locator("[data-part=scroll-end]"));
        await Expect(end).ToBeEnabledAsync();
        await Expect(start).ToBeDisabledAsync();

        // The buttons sit just above and below the tabs, in their column.
        var (column, up, down) = ((await list.BoundingBoxAsync())!, (await start.BoundingBoxAsync())!,
            (await end.BoundingBoxAsync())!);
        Assert.True(up.Y + up.Height <= column.Y + 1 && down.Y >= column.Y + column.Height - 1,
            "The scroll buttons aren't above and below the tabs.");
        Assert.True(up.X >= column.X - 1 && up.X + up.Width <= column.X + column.Width + 1,
            "The scroll buttons aren't in the tabs' column.");

        await end.ClickAsync();
        await Expect(start).ToBeEnabledAsync();
        Assert.True(await list.EvaluateAsync<double>("list => list.scrollTop") > 0, "The column didn't scroll.");
        // Forced, since the button can turn off between the check and the click as a smooth scroll ends.
        for (var click = 0; click < 10 && await end.IsEnabledAsync(); click++)
        {
            await end.ClickAsync(new() { Force = true });
            await page.WaitForTimeoutAsync(300);
        }

        await Expect(end).ToBeDisabledAsync();
        Assert.True(await list.EvaluateAsync<bool>(
            "list => list.scrollTop >= list.scrollHeight - list.clientHeight - 1"), "The column isn't at its end.");
        await start.ClickAsync();
        await Expect(end).ToBeEnabledAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tabs_ShouldKeepTheWholeRowUnderThePanelAtTheBoxsFoot_WhenARowUnderItHasMoreBesideIt(
        string browser)
    {
        var page = await OpenAsync(browser, "/tabs-placement");
        var list = List(page, "Footer");
        var tabs = list.Locator("xpath=..");
        var end = tabs.Locator("[data-part=scroll-end]");
        await Expect(end).ToBeVisibleAsync();

        var (box, row, panel) = ((await tabs.Locator("xpath=..").BoundingBoxAsync())!,
            (await list.BoundingBoxAsync())!, (await Panel(list).BoundingBoxAsync())!);
        Assert.Equal(box.Y, panel.Y, tolerance: 1);
        Assert.Equal(box.Y + box.Height, row.Y + row.Height, tolerance: 1);
        foreach (var part in new[] { tabs.Locator("[data-part=scroll-start]"), end, tabs.Locator("[data-part=add]") })
        {
            var cell = (await part.BoundingBoxAsync())!;
            Assert.True(cell.Y >= panel.Y + panel.Height - 1 && cell.Y + cell.Height <= row.Y + row.Height + 1,
                "A part of the row isn't in the row under the panel.");
        }
    }

    [Fact]
    public async Task Tabs_ShouldShowTheSelectedTab_WhenItStartsBelowTheFoldOfAColumn()
    {
        var page = await OpenAsync("chromium", "/tabs-placement");
        var list = List(page, "Picked");
        var tab = list.GetByRole(AriaRole.Tab, new() { Name = "Stop 12" });
        await Expect(tab).ToHaveAttributeAsync("aria-selected", "true");

        await page.WaitForFunctionAsync("""
            tab => {
                const own = tab.getBoundingClientRect();
                const column = tab.parentElement.getBoundingClientRect();
                return own.top >= column.top - 1 && own.bottom <= column.bottom + 1;
            }
            """, await tab.ElementHandleAsync(), new() { Timeout = 5000 });
        Assert.Equal(0, await page.EvaluateAsync<double>("() => window.scrollY"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tabs_ShouldKeepTheLineAlongTheRowsTop_WhenARowUnderItsPanelFades(string browser)
    {
        var page = await OpenAsync(browser, "/tabs-placement");
        var list = List(page, "Footer");
        await Expect(list).ToHaveAttributeAsync("data-ready", "");
        // A scrollbar that takes room shows that the row scrolls, so the row is given none, as on a phone.
        await list.EvaluateAsync("list => { list.style.scrollbarWidth = 'none'; list.scrollLeft = 0; }");
        await Expect(list).ToHaveAttributeAsync("data-more-right", "");

        var position = await list.EvaluateAsync<string>("list => getComputedStyle(list).maskPosition");

        Assert.Matches(@",\s*\S+\s+0(%|px)$", position);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tabs_ShouldKeepTheRowAtTheFootAndItsOwnHeight_WhenEveryTabUnderAFillingPanelIsClosed(
        string browser)
    {
        var page = await OpenAsync(browser, "/tabs-placement");
        var list = List(page, "Closing");
        var tabs = list.Locator("xpath=..");
        var actions = tabs.Locator(":scope > .tb-tabs__actions");
        await Expect(list).ToHaveAttributeAsync("data-ready", "");
        var before = (await actions.BoundingBoxAsync())!;

        await page.Tb().Tabs("Closing").CloseAsync("Note 1");
        await page.Tb().Tabs("Closing").CloseAsync("Note 2");
        await Expect(list.GetByRole(AriaRole.Tab)).ToHaveCountAsync(0);

        var (box, row) = ((await tabs.Locator("xpath=..").BoundingBoxAsync())!, (await actions.BoundingBoxAsync())!);
        Assert.Equal(box.Y + box.Height, row.Y + row.Height, tolerance: 1);
        Assert.True(row.Height <= before.Height + 1, $"The row grew from {before.Height} to {row.Height}.");
    }
}
