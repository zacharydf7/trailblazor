using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class BadgeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReadTheBadgeOnAButton_WhenFoundByTheButtonsName(string browser)
    {
        var page = await OpenAsync(browser, "/examples/badge");
        var messages = page.Tb().Badge("Messages, 1 unread");

        Assert.Equal((true, 1, "1", null),
            (await messages.IsShownAsync(), await messages.CountAsync(), await messages.TextAsync(),
                await messages.LabelAsync()));
    }

    // The badge's center, and the button's top end corner, as x and y.
    private const string CornerScript = """
        host => {
            const badge = host.querySelector('[data-part=badge]').getBoundingClientRect();
            const button = host.querySelector('button').getBoundingClientRect();
            const end = getComputedStyle(host).direction === 'rtl' ? button.left : button.right;
            return [badge.left + badge.width / 2, badge.top + badge.height / 2, end, button.top];
        }
        """;

    // The badge's center, and the point where the circle's edge meets the diagonal to its bottom end corner.
    private const string CircleCornerScript = """
        host => {
            const badge = host.querySelector('[data-part=badge]').getBoundingClientRect();
            const circle = host.firstElementChild.getBoundingClientRect();
            const radius = circle.width / 2;
            return [badge.left + badge.width / 2, badge.top + badge.height / 2,
                circle.left + radius + radius * Math.SQRT1_2, circle.top + radius + radius * Math.SQRT1_2];
        }
        """;

    private static ILocator Host(IPage page, string buttonName) => page.Locator(".tb-badge-host")
        .Filter(new() { Has = page.GetByRole(AriaRole.Button, new() { Name = buttonName }) });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Badge_ShouldStraddleTheButtonsTopEndCorner_WhenItSitsOnAButton(string browser)
    {
        var page = await OpenAsync(browser, "/examples/badge");

        var ltr = await Host(page, "Review changes").EvaluateAsync<double[]>(CornerScript);
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        var rtl = await Host(page, "Review changes").EvaluateAsync<double[]>(CornerScript);
        // A left-to-right section inside a right-to-left page goes back to the right-hand corner.
        await Host(page, "Review changes").EvaluateAsync("host => host.parentElement.dir = 'ltr'");
        var nested = await Host(page, "Review changes").EvaluateAsync<double[]>(CornerScript);

        foreach (var corner in new[] { ltr, rtl, nested })
        {
            Assert.Equal(corner[2], corner[0], tolerance: 1);
            Assert.Equal(corner[3], corner[1], tolerance: 1);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Badge_ShouldGrowAwayFromTheCorner_WhenItsCountIsWiderThanOneDigit(string browser)
    {
        var page = await OpenAsync(browser, "/examples/badge");
        // The badge's start edge and the glyph's top end corner, a quarter in from the icon button's, as x; both
        // measured from the start.
        const string WideScript = """
            host => {
                const badge = host.querySelector('[data-part=badge]').getBoundingClientRect();
                const button = host.querySelector('button').getBoundingClientRect();
                const rtl = getComputedStyle(host).direction === 'rtl';
                return rtl ? [innerWidth - badge.right, innerWidth - (button.left + button.width / 4)]
                    : [badge.left, button.right - button.width / 4];
            }
            """;
        var badge = Host(page, "Messages, 120 unread").Locator("[data-part=badge]");
        await Expect(badge).ToHaveTextAsync("99+");

        var ltr = await Host(page, "Messages, 120 unread").EvaluateAsync<double[]>(WideScript);
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        var rtl = await Host(page, "Messages, 120 unread").EvaluateAsync<double[]>(WideScript);

        // Half a one-digit badge, 0.625rem, hangs back over the glyph, and the rest of the count sits past its corner.
        Assert.True((await badge.BoundingBoxAsync())!.Width > 24);
        Assert.Equal(ltr[1] - 10, ltr[0], tolerance: 1);
        Assert.Equal(rtl[1] - 10, rtl[0], tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Badge_ShouldSitOnTheChosenCorner_WhenPlacedAtTheTopStartOrOnACircle(string browser)
    {
        var page = await OpenAsync(browser, "/examples/badge");

        // The badge's center, then where it should be: 4px in from the content's top start corner, or the point where
        // a circle's edge meets the diagonal to its bottom end corner.
        const string StartScript = """
            host => {
                const badge = host.querySelector('[data-part=badge]').getBoundingClientRect();
                const content = host.firstElementChild.getBoundingClientRect();
                const start = getComputedStyle(host).direction === 'rtl' ? content.right - 4 : content.left + 4;
                return [badge.left + badge.width / 2, badge.top + badge.height / 2, start, content.top + 4];
            }
            """;
        var start = await Host(page, "Drafts, 1 new").EvaluateAsync<double[]>(StartScript);
        var avatar = await Host(page, "Messages, sync is on").EvaluateAsync<double[]>(CircleCornerScript);

        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        var startRtl = await Host(page, "Drafts, 1 new").EvaluateAsync<double[]>(StartScript);

        foreach (var corner in new[] { start, avatar, startRtl })
        {
            Assert.Equal(corner[2], corner[0], tolerance: 1);
            Assert.Equal(corner[3], corner[1], tolerance: 1);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Badge_ShouldStayOnItsAvatar_WhenAColumnStretchesItsHost(string browser)
    {
        var page = await OpenAsync(browser, "/examples/avatar");
        var host = page.Locator(".tb-badge-host")
            .Filter(new() { Has = page.GetByRole(AriaRole.Img, new() { Name = "Lynn Conway" }) });

        var corner = await host.EvaluateAsync<double[]>(CircleCornerScript);

        Assert.Equal(corner[2], corner[0], tolerance: 1);
        Assert.Equal(corner[3], corner[1], tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Badge_ShouldLetAFullWidthButtonFillTheColumn_WhenItSitsOnOne(string browser)
    {
        var page = await OpenAsync(browser, "/examples/badge");
        var host = Host(page, "Review changes");
        // A stretching column, as a TbStack is, around a button made full width.
        await host.EvaluateAsync("""
            host => {
                Object.assign(host.parentElement.style,
                    { display: 'flex', flexDirection: 'column', alignItems: 'stretch' });
                host.querySelector('button').classList.add('tb-button--full-width');
            }
            """);

        // The button's width and the column's width inside its padding.
        var widths = await host.EvaluateAsync<double[]>("""
            host => {
                const style = getComputedStyle(host.parentElement);
                return [host.querySelector('button').getBoundingClientRect().width,
                    host.parentElement.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight)];
            }
            """);
        var corner = await host.EvaluateAsync<double[]>(CornerScript);

        Assert.Equal(widths[1], widths[0], tolerance: 1);
        Assert.Equal(corner[2], corner[0], tolerance: 1);
        Assert.Equal(corner[3], corner[1], tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Badge_ShouldLetClicksReachTheButton_WhenThePointerIsOnTheBadge(string browser)
    {
        var page = await OpenAsync(browser, "/examples/badge");

        var hit = await Host(page, "Review changes").EvaluateAsync<string>("""
            host => {
                const badge = host.querySelector('[data-part=badge]').getBoundingClientRect();
                const target = document.elementFromPoint(badge.left + badge.width / 4, badge.bottom - 2);
                return target.closest('button')?.textContent.trim() ?? target.tagName;
            }
            """);

        Assert.Equal("Review changes", hit);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Badge_ShouldHideAndLeaveTheButton_WhenItIsNoLongerVisible(string browser)
    {
        var page = await OpenAsync(browser, "/examples/badge");
        await Expect(Host(page, "Messages, 120 unread").Locator("[data-part=badge]")).ToHaveTextAsync("99+");
        await Expect(Host(page, "Inbox").Locator("[data-part=badge]")).ToHaveTextAsync("5");

        await page.GetByRole(AriaRole.Button, new() { Name = "Mark all read" }).ClickAsync();

        await Expect(Host(page, "Inbox").Locator("[data-part=badge]")).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Inbox", Exact = true }))
            .ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Badge_ShouldKeepItsOutlineAndDot_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/badge", new() { ForcedColors = ForcedColors.Active });

        var text = await SystemColorAsync(page, "CanvasText");

        foreach (var badge in await page.Locator("[data-part=badge]").AllAsync())
        {
            await Expect(badge).ToHaveCSSAsync("border-top-style", "solid");
        }

        await Expect(Host(page, "Filters, some applied").Locator(".tb-badge--dot"))
            .ToHaveCSSAsync("background-color", text);
    }
}
