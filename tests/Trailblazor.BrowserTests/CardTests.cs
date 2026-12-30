using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class CardTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Card(IPage page, string title) =>
        page.GetByRole(AriaRole.Listitem).Filter(new() { Has = page.GetByRole(AriaRole.Link, new() { Name = title }) });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldFollowItsLink_WhenClickedAwayFromTheTitle(string browser)
    {
        var page = await OpenAsync(browser, "/examples/card");

        // A corner, away from the title, where only the link's cover is.
        await Card(page, "Old mill").GetByRole(AriaRole.Article).ClickAsync(new() { Position = new() { X = 6, Y = 6 } });

        await Expect(page).ToHaveURLAsync(new Regex("/examples/card#old-mill$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldRunItsAction_WhenEnterOrSpaceIsPressedOnItsButton(string browser)
    {
        var page = await OpenAsync(browser, "/examples/card");
        var button = page.GetByRole(AriaRole.Button, new() { Name = "Beacon hill", Exact = true });
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Beacon hill today" });

        foreach (var key in new[] { "Enter", "Space" })
        {
            await button.PressAsync(key);
            await Expect(panel).ToBeVisibleAsync();
            await page.Keyboard.PressAsync("Escape");
            await Expect(panel).ToBeHiddenAsync();
            await Expect(button).ToBeFocusedAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldRunItsActionAndShowAHand_WhenClickedAwayFromTheTitle(string browser)
    {
        var page = await OpenAsync(browser, "/examples/card");
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Beacon hill today" });
        var card = page.Tb().Card("Beacon hill");

        await card.ClickAsync();
        await Expect(panel).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(panel).ToBeHiddenAsync();
        var cursor = await card.Element.EvaluateAsync<string>("""
            card => {
                const box = card.getBoundingClientRect();
                return getComputedStyle(document.elementFromPoint(box.x + 6, box.y + 6)).cursor;
            }
            """);
        await card.Element.ClickAsync(new() { Position = new() { X = 6, Y = 6 } });

        await Expect(panel).ToBeVisibleAsync();
        Assert.Equal("pointer", cursor);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldLeaveThePressToAChartInItAndAButtonOverIt_WhenItLinks(string browser)
    {
        var page = await OpenAsync(browser, "/card-link");

        Assert.True(await page.Locator(".tb-chart__plot").EvaluateAsync<bool>("""
            plot => {
                const box = plot.getBoundingClientRect();
                return plot.contains(document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2));
            }
            """));
        await page.GetByRole(AriaRole.Button, new() { Name = "Pin" }).ClickAsync();

        await Expect(page.GetByTestId("pins")).ToHaveTextAsync("1");
        Assert.EndsWith("/card-link", page.Url);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldPressItsButtonWithoutFollowingTheLink_WhenTheButtonIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/card");
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save Pine hollow" });

        await save.ClickAsync();

        await Expect(save).ToHaveAttributeAsync("aria-pressed", "true");
        Assert.DoesNotContain("#", page.Url);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldBeOneTabStopRingedAllAround_WhenItsLinkIsFocused(string browser)
    {
        var page = await OpenAsync(browser, "/examples/card");
        var card = Card(page, "Old mill").GetByRole(AriaRole.Article);

        await page.GetByRole(AriaRole.Link, new() { Name = "Old mill" }).FocusAsync();
        await Expect(card).ToHaveCSSAsync("outline-style", "solid");
        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save Old mill" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldShowItsPictureAboveTheTitle_WhenItHasMedia(string browser)
    {
        var page = await OpenAsync(browser, "/examples/card");
        var card = page.GetByRole(AriaRole.Article, new() { Name = "Creek path" });

        var picture = await card.Locator("[data-part=media]").BoundingBoxAsync();
        var title = await card.Locator("[data-part=title]").BoundingBoxAsync();

        Assert.True(picture!.Y + picture.Height <= title!.Y, $"The picture ends at {picture.Y + picture.Height}, "
            + $"below the title's top at {title.Y}.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldFillAndCropItsPictureToTheMediaShape_WhenGivenAMediaAspectRatio(string browser)
    {
        var page = await OpenAsync(browser, "/examples/card");
        var card = page.GetByRole(AriaRole.Article, new() { Name = "Creek path" });

        var media = (await card.Locator("[data-part=media]").BoundingBoxAsync())!;
        var picture = card.GetByRole(AriaRole.Img, new() { Name = "A trail winding between two hills" });

        Assert.Equal(media.Width * 3 / 4, media.Height, tolerance: 0.5);
        Assert.Equal(media.Height, (await picture.BoundingBoxAsync())!.Height, tolerance: 0.5);
        await Expect(picture).ToHaveCSSAsync("object-fit", "cover");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldOpenANewTab_WhenItHasNewTabAndIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/card/new-tab");

        var tab = await page.RunAndWaitForPopupAsync(
            () => page.Tb().Card("Park map (opens in a new tab)").ClickAsync());

        await Expect(tab).ToHaveURLAsync(new Regex("components/card#new-tab$"));
        await Expect(page).ToHaveURLAsync(new Regex("/examples/card/new-tab$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldLetThePicturesOwnFitWin_WhenTheMediaHasAShape(string browser)
    {
        var page = await OpenAsync(browser, "/card-media-fit");

        await Expect(page.GetByRole(AriaRole.Img, new() { Name = "The outfitter's logo" }))
            .ToHaveCSSAsync("object-fit", "contain");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Card_ShouldKeepABorder_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/card", new() { ForcedColors = ForcedColors.Active });

        await Expect(page.GetByRole(AriaRole.Article, new() { Name = "Ridge loop" }))
            .ToHaveCSSAsync("border-top-style", "solid");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Footer_ShouldReachTheCardsEdgesAndSquareItsTopElement_WhenGiven(string browser)
    {
        var page = await OpenAsync(browser, "/examples/card/footer");
        var footer = page.Locator("[data-part=footer]");

        // The gaps between the footer and the card's sides and bottom, inside the card's border.
        var gaps = await footer.EvaluateAsync<double[]>("""
            footer => {
                const card = footer.closest('[data-part=card]');
                const outer = card.getBoundingClientRect(), inner = footer.getBoundingClientRect();
                const style = getComputedStyle(card);
                return [inner.left - outer.left - parseFloat(style.borderLeftWidth),
                    outer.right - inner.right - parseFloat(style.borderRightWidth),
                    outer.bottom - inner.bottom - parseFloat(style.borderBottomWidth)];
            }
            """);

        Assert.All(gaps, gap => Assert.Equal(0, gap, 1.0));
        await Expect(footer.Locator(".tb-alert")).ToHaveCSSAsync("border-top-left-radius", "0px");
    }
}
