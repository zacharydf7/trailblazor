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
    public async Task Settle_ShouldNameTheFont_WhenItNeverArrives(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.RouteAsync("**/late-font.woff2", _ => Task.CompletedTask);

        var message = await TimeoutAsync(page, """
            () => {
                const face = new FontFace('Late', 'url(/late-font.woff2)');
                document.fonts.add(face);
                face.load();
            }
            """);

        Assert.EndsWith("The page didn't settle: a web font is loading (Late).", message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldNameTheElement_WhenItNeverFinishesLeaving(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");

        var message = await TimeoutAsync(page, "() => { document.querySelector('main').dataset.leaving = ''; }");

        Assert.Matches(@"didn't settle: <main[^>]*> is fading out \(data-leaving\)\.$", message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldNameTheElement_WhenItNeverHides(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");

        var message = await TimeoutAsync(page, "() => { document.querySelector('main').dataset.hiding = ''; }");

        Assert.Matches(@"didn't settle: <main[^>]*> is waiting to hide \(data-hiding\)\.$", message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldNameTheLabelAndItsControl_WhenTheLabelStaysHovered(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        // The mark keeps the page from settling before the pointer comes back over it.
        await page.EvaluateAsync("""
            () => {
                document.querySelector('main').dataset.leaving = '';
                document.querySelector('main').insertAdjacentHTML('afterbegin',
                    '<label id="name-label" for="name">Name</label><p>Hint</p><input id="name">');
            }
            """);
        page.SetDefaultTimeout(3000);

        var settle = page.Tb().SettleAsync();
        await page.WaitForFunctionAsync("() => window.tbSettle?.holding.length > 0");
        await page.Locator("#name-label").HoverAsync();
        var error = await Assert.ThrowsAsync<TimeoutException>(() => settle);

        Assert.EndsWith("(data-leaving); <label id=\"name-label\"> still shows as hovered; "
            + "<input id=\"name\"> still shows as hovered.", error.Message);
    }

    // Stands in for a hover that Firefox keeps: only moving the pointer again ends it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldMoveThePointerAwayAgain_WhenAnElementStaysHovered(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.EvaluateAsync("() => { document.querySelector('main').dataset.leaving = ''; }");

        var settle = page.Tb().SettleAsync();
        await page.WaitForFunctionAsync("() => window.tbSettle?.holding.length > 0");
        await page.GetByRole(AriaRole.Button, new() { Name = "Delete report" }).HoverAsync();
        await page.EvaluateAsync("() => { delete document.querySelector('main').dataset.leaving; }");
        await settle;

        Assert.Equal(0, await page.Locator(":hover").CountAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldNameEachAnimationAndItsElement_WhenTheyOutlastTheTimeout(string browser)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, "/examples/dialog");

        var message = await TimeoutAsync(page, """
            () => {
                document.body.insertAdjacentHTML('beforeend', `
                    <style>@keyframes slide { to { translate: 9px; } }</style>
                    <p id="slides" style="animation: slide 60s"></p>
                    <p id="fades" style="transition: opacity 60s"></p>
                    <p id="scripted"></p>`);
                const fades = document.getElementById('fades');
                getComputedStyle(fades).opacity;
                fades.style.opacity = 0.5;
                document.getElementById('scripted').animate({ opacity: 0.5 }, { duration: 60000, id: 'dim' });
            }
            """);

        Assert.Contains("an animation (slide) is running on <p id=\"slides\">", message);
        Assert.Contains("an animation (opacity) is running on <p id=\"fades\">", message);
        Assert.Contains("an animation (dim) is running on <p id=\"scripted\">", message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldNameTheAttribute_WhenItKeepsChanging(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");

        var message = await TimeoutAsync(page, """
            () => {
                const main = document.querySelector('main');
                let ticks = 0;
                const tick = () => {
                    main.dataset.tick = ++ticks;
                    requestAnimationFrame(tick);
                };
                tick();
            }
            """);

        Assert.Contains("didn't settle: the page keeps changing (last change: data-tick on <main", message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldNameTheElement_WhenItsTextKeepsChanging(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");

        var message = await TimeoutAsync(page, """
            () => {
                const text = document.createTextNode('');
                document.querySelector('main').append(text);
                let ticks = 0;
                const tick = () => {
                    text.data = ++ticks;
                    requestAnimationFrame(tick);
                };
                tick();
            }
            """);

        Assert.Contains("didn't settle: the page keeps changing (last change: the content of <main", message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldSayThePageStoppedDrawing_WhenNoFrameComes(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");

        var message = await TimeoutAsync(page, "() => { window.requestAnimationFrame = () => 0; }", 4000);

        Assert.Matches(@"didn't settle: the page hasn't drawn a frame for \d+ seconds\.$", message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Settle_ShouldNotSayThePageChanges_WhenATimeoutIsTooShortForItsFrames(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");

        var message = await TimeoutAsync(page, "() => { window.requestAnimationFrame = () => 0; }", 1000);

        Assert.EndsWith("didn't settle: the page has drawn too few frames to tell.", message);
    }

    // The message of a settle that times out once the script has run in the page.
    private static async Task<string> TimeoutAsync(IPage page, string script, float timeout = 1500)
    {
        await page.EvaluateAsync(script);
        page.SetDefaultTimeout(timeout);
        return (await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().SettleAsync())).Message;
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
