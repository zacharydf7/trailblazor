using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.BrowserTests;

// Visually hidden text is absolutely positioned, so a part that scrolls or clips has to hold it, or the page or dialog
// around the part scrolls into empty space.
public class HeldInTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // How much further an element scrolls than it shows.
    private static Task<int> ScrollsByAsync(ILocator element) =>
        element.EvaluateAsync<int>("element => element.scrollHeight - element.clientHeight");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Accordion_ShouldLeaveThePageItsHeight_WhenAClosedPanelEndsInHiddenText(string browser)
    {
        var page = await OpenAsync(browser, "/held-in");

        Assert.Equal(0, await ScrollsByAsync(page.Locator("html")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldScrollOnlyItsBody_WhenALongBodyEndsInHiddenText(string browser)
    {
        var page = await OpenAsync(browser, "/held-in");
        await page.GetByRole(AriaRole.Button, new() { Name = "Permit" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Permit" });
        await Expect(dialog).ToBeVisibleAsync();

        Assert.True(await ScrollsByAsync(dialog.Locator(".tb-dialog__body")) > 0);
        Assert.InRange(await ScrollsByAsync(dialog), 0, 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldNotScroll_WhenItHoldsAHiddenFileUpload(string browser)
    {
        var page = await OpenAsync(browser, "/held-in");
        await page.GetByRole(AriaRole.Button, new() { Name = "Photo" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Photo" });
        await Expect(dialog).ToBeVisibleAsync();

        Assert.InRange(await ScrollsByAsync(dialog.Locator(".tb-dialog__body")), 0, 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Text_ShouldNotMakeThePageScrollSideways_WhenCutOffTextEndsInHiddenText(string browser)
    {
        var page = await OpenAsync(browser, "/held-in");

        Assert.Equal(0, await page.EvaluateAsync<int>(
            "() => document.documentElement.scrollWidth - document.documentElement.clientWidth"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldFollowItsLink_WhenItsContentIsPositioned(string browser)
    {
        var page = await OpenAsync(browser, "/held-in");
        var text = (await page.GetByText("The path follows the creek.").BoundingBoxAsync())!;

        await page.Mouse.ClickAsync(text.X + 100, text.Y + text.Height / 2);

        await Expect(page).ToHaveURLAsync(new Regex("/held-in#creek$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Part_ShouldFitItsPane_WhenItFillsAndHasAPadding(string browser)
    {
        var page = await OpenAsync(browser, "/held-in");
        var panes = await page.GetByTestId("Pane").AllAsync();

        Assert.Equal(3, panes.Count);
        foreach (var pane in panes)
        {
            Assert.InRange(await ScrollsByAsync(pane), 0, 1);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Sortable_ShouldCenterAnEmptyState_WhenItIsEmpty(string browser)
    {
        var page = await OpenAsync(browser, "/held-in");

        // How far the title's middle is from its list's, in a column and in a row.
        var found = await page.Locator(".tb-sortable__list").EvaluateAllAsync<double[]>("""
            lists => lists.map(list => {
                const middle = element => {
                    const box = element.getBoundingClientRect();
                    return box.left + box.width / 2;
                };
                return middle(list.querySelector('.tb-empty-state__title')) - middle(list);
            })
            """);

        Assert.Equal(2, found.Length);
        Assert.All(found, by => Assert.Equal(0, by, tolerance: 1));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Chip_ShouldLineUpAnIconWithItsText_WhenItsContentHasOne(string browser)
    {
        var page = await OpenAsync(browser, "/held-in");
        var chip = (await page.Locator(".tb-chip").BoundingBoxAsync())!;
        var icon = (await page.Locator(".tb-chip .tb-icon").BoundingBoxAsync())!;

        Assert.Equal(chip.Y + chip.Height / 2, icon.Y + icon.Height / 2, tolerance: 0.75);
    }
}
