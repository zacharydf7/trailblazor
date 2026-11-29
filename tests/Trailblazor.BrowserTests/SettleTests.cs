using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class SettleTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldWaitForAWebFont_WhenTheFontArrivesLate(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        var font = File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, "docs-site", "wwwroot", "fonts", "sora-latin.woff2"));
        var held = new TaskCompletionSource();
        await page.RouteAsync("**/late-font.woff2", async route =>
        {
            await held.Task;
            await route.FulfillAsync(new() { BodyBytes = font, ContentType = "font/woff2" });
        });
        await page.EvaluateAsync("""
            () => {
                const face = new FontFace('Late', 'url(/late-font.woff2)');
                document.fonts.add(face);
                face.load();
            }
            """);

        var settle = page.Tb().SettleAsync();
        var waited = await Task.WhenAny(settle, Task.Delay(500, TestContext.Current.CancellationToken)) != settle;
        held.SetResult();
        await settle;

        Assert.True(waited, "SettleAsync returned before the font arrived.");
        Assert.Equal("loaded", await page.EvaluateAsync<string>("() => document.fonts.status"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldWaitForADialogToLeave_WhenItIsClosing(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        // Over a slow link the app takes the closed dialog off the page well after its fade has ended.
        await page.UseSlowLinkAsync(TimeSpan.FromMilliseconds(400));
        await page.ReloadAsync();
        await page.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await page.GetByRole(AriaRole.Button, new() { Name = "Delete report" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Delete report?" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await page.Locator("[data-leaving]").WaitForAsync(new() { State = WaitForSelectorState.Attached });

        await page.Tb().SettleAsync();

        Assert.Equal(0, await page.Locator("[data-leaving]").CountAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldWaitForATooltipToHide_WhenThePointerWasOnItsTrigger(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tooltip");
        var tooltip = page.GetByRole(AriaRole.Tooltip, new() { Name = "Add an item" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Add" }).HoverAsync();
        await Expect(tooltip).ToBeVisibleAsync();

        await page.Tb().SettleAsync();

        Assert.False(await tooltip.IsVisibleAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldWaitForAHoverPopoverToHide_WhenThePointerWasOnItsTrigger(string browser)
    {
        var page = await OpenAsync(browser, "/examples/popover/hover");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Keyboard shortcuts" });
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        var panel = page.GetByRole(AriaRole.Dialog, new() { Name = "Keyboard shortcuts" });
        await trigger.HoverAsync();
        await Expect(panel).ToBeVisibleAsync();

        await page.Tb().SettleAsync();

        Assert.False(await panel.IsVisibleAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldWaitForAnAnimationToEnd_WhenOneIsRunning(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.EvaluateAsync("""
            () => window.fade = document.querySelector('main').animate([{ opacity: 1 }, { opacity: 0.5 }], 600)
            """);

        await page.Tb().SettleAsync();

        Assert.Equal("finished", await page.EvaluateAsync<string>("() => window.fade.playState"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldWaitForThePageToStopChanging_WhenAScriptKeepsChangingIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.EvaluateAsync("""
            () => {
                window.ticks = 0;
                const tick = () => {
                    document.querySelector('main').dataset.tick = ++window.ticks;
                    if (window.ticks < 30) {
                        requestAnimationFrame(tick);
                    }
                };
                requestAnimationFrame(tick);
            }
            """);

        await page.Tb().SettleAsync();

        Assert.Equal(30, await page.EvaluateAsync<int>("() => window.ticks"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Screenshot_ShouldMatchTheShotBefore_WhenTakenTwiceInARow(string browser)
    {
        // The skeleton pulses forever, so the shots match only with its animation stopped.
        var page = await OpenAsync(browser, "/examples/skeleton");
        var example = page.Locator("main");

        var first = await page.Tb().ScreenshotAsync(example);
        var second = await page.Tb().ScreenshotAsync(example);

        Assert.Equal(first, second);
    }
}
