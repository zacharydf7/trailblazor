using System.Collections.Concurrent;
using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class ToastTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldFindTheNewestToastToClickItsAction_WhenGivenTextTwoToastsShow(string browser)
    {
        var page = await OpenAsync(browser, "/examples/toast");
        var archive = page.GetByRole(AriaRole.Button, new() { Name = "Archive report" });
        await archive.ClickAsync();
        await archive.ClickAsync();
        await Expect(page.Locator("[data-part=toast]")).ToHaveCountAsync(2);

        var toast = await page.Tb().Toasts.WaitForAsync("Report archived");
        Assert.True(await toast.EvaluateAsync<bool>(
            "toast => [...document.querySelectorAll('[data-part=toast]')].at(-1) === toast"));
        await toast.GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();

        await Expect(page.GetByText("Restored", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.Locator("[data-part=toast]:not([data-leaving])")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldFindTheNewestToast_WhenItShowsAtAPositionThatComesFirst(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save twice" }).ClickAsync();
        await Expect(page.Locator("[data-part=toast]")).ToHaveCountAsync(2);

        var toast = await page.Tb().Toasts.WaitForAsync("Route saved");

        await Expect(toast).ToContainTextAsync("again");
        Assert.True(await toast.EvaluateAsync<bool>(
            "toast => document.querySelector('[data-part=toast]') === toast"));
    }

    private static ILocator Toast(IPage page, string message) =>
        page.Locator("[data-part=toast]").Filter(new() { HasText = message });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldAppearAnnouncedWithoutTakingFocusAndCloseByItself_WhenShown(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        var quick = page.GetByRole(AriaRole.Button, new() { Name = "Quick" });
        await quick.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(Toast(page, "Quick note")).ToBeVisibleAsync();
        // Said once, whatever else has been said.
        var said = page.Locator("[data-part=announcer] [role=status]").GetByText("Quick note", new() { Exact = true });
        await Expect(said).ToHaveCountAsync(1);
        await Expect(quick).ToBeFocusedAsync();
        await Expect(Toast(page, "Quick note")).ToHaveCountAsync(0, new() { Timeout = 10_000 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldPutItsTwoActionsUnderTheMessage_WhenItHasASecondaryAction(string browser)
    {
        var page = await OpenAsync(browser, "/examples/toast");
        await page.GetByRole(AriaRole.Button, new() { Name = "Move photo" }).ClickAsync();
        var toast = Toast(page, "Photo moved");
        var undo = toast.GetByRole(AriaRole.Button, new() { Name = "Undo" });
        var open = toast.GetByRole(AriaRole.Button, new() { Name = "Open album" });
        await Expect(undo).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("F8");
        await Expect(undo).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(open).ToBeFocusedAsync();
        await Expect(toast).ToHaveCSSAsync("translate", "none");
        var message = (await toast.Locator("[data-part=message]").BoundingBoxAsync())!;
        var (first, second) = ((await undo.BoundingBoxAsync())!, (await open.BoundingBoxAsync())!);
        await page.Tb().Toasts.ChooseAsync("Photo moved", "Open album");

        Assert.True(first.Y >= message.Y + message.Height);
        Assert.Equal(first.Y, second.Y);
        Assert.True(second.X > first.X);
        await Expect(page.GetByText("Album opened")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldFadeOutOfReachBeforeItGoes_WhenClosed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/toast");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save report" }).ClickAsync();
        var toast = Toast(page, "Report saved");
        await Expect(toast).ToHaveCSSAsync("opacity", "1");

        await toast.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();

        await Expect(toast).ToHaveAttributeAsync("data-leaving", "");
        await Expect(toast).ToHaveAttributeAsync("inert", "");
        await Expect(toast).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldAppearAndGoWithoutFading_WhenReducedMotionIsPreferred(string browser)
    {
        var page = await OpenAsync(browser, "/examples/toast", new() { ReducedMotion = ReducedMotion.Reduce });

        await page.GetByRole(AriaRole.Button, new() { Name = "Save report" }).ClickAsync();
        await Expect(Toast(page, "Report saved")).ToHaveCSSAsync("transition-duration", "0s, 0s");
        await WatchLeavingAsync(page, "getComputedStyle(leaving).display");
        await Toast(page, "Report saved").GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();

        Assert.Equal("none", await page.EvaluateAsync<string>("() => window.leaving"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldShowItsTitleIconAndContentAndSayWhyItClosed_WhenShownWithThem(string browser)
    {
        var page = await OpenAsync(browser, "/examples/toast");

        await page.GetByRole(AriaRole.Button, new() { Name = "Fail to sync" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Export map" }).ClickAsync();
        var failed = Toast(page, "Check your connection");
        await Expect(failed.Locator("[data-part=title]")).ToHaveTextAsync("Couldn't reach the server");
        await Expect(failed.Locator(".tb-toast__icon")).ToBeVisibleAsync();
        await Expect(Toast(page, "Trail map exported").GetByRole(AriaRole.Link, new() { Name = "Open it" }))
            .ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Dismiss all" }).ClickAsync();

        await Expect(page.GetByText("The export toast closed (App).")).ToBeVisibleAsync();
        await Expect(page.Locator("[data-part=toast]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldStayOpen_WhenThePointerRestsOnIt(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        await page.GetByRole(AriaRole.Button, new() { Name = "Quick" }).ClickAsync();
        await Expect(Toast(page, "Quick note")).ToBeVisibleAsync();

        // Force skips the wait for the toast to hold still, which on a slow runner can outlast it.
        await Toast(page, "Quick note").HoverAsync(new() { Force = true });
        await page.WaitForTimeoutAsync(4000);
        await Expect(Toast(page, "Quick note")).ToBeVisibleAsync();

        await page.Mouse.MoveAsync(5, 300);
        await Expect(Toast(page, "Quick note")).ToHaveCountAsync(0, new() { Timeout = 10_000 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toasts_ShouldAllStayOpen_WhenThePointerRestsOnOne(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show a pair" }).ClickAsync();
        await Expect(Toast(page, "Quick two")).ToBeVisibleAsync();

        await Toast(page, "Quick two").HoverAsync(new() { Force = true });
        await page.WaitForTimeoutAsync(4000);
        await Expect(Toast(page, "Quick one")).ToBeVisibleAsync();
        await Expect(Toast(page, "Quick two")).ToBeVisibleAsync();

        await page.Mouse.MoveAsync(5, 300);
        await Expect(page.Locator("[data-part=toast]")).ToHaveCountAsync(0, new() { Timeout = 10_000 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toasts_ShouldAllStayOpen_WhenFocusIsOnOne(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        var pair = page.GetByRole(AriaRole.Button, new() { Name = "Show a pair" });
        await pair.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Toast(page, "Quick two")).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("F8");
        await Expect(page.Locator("[data-part=toast] :focus")).ToHaveCountAsync(1);
        await page.WaitForTimeoutAsync(4000);
        await Expect(Toast(page, "Quick one")).ToBeVisibleAsync();
        await Expect(Toast(page, "Quick two")).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator("[data-part=toast]")).ToHaveCountAsync(0, new() { Timeout = 10_000 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toasts_ShouldTimeOutAgain_WhenTheFocusedToastIsDismissed(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        await page.GetByRole(AriaRole.Button, new() { Name = "Fail" }).ClickAsync();
        var dismiss = Toast(page, "Upload failed").GetByRole(AriaRole.Button, new() { Name = "Close" });
        await dismiss.FocusAsync();
        await dismiss.ClickAsync();
        await Expect(Toast(page, "Upload failed")).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Button, new() { Name = "Quick", Exact = true }).ClickAsync();
        await Expect(Toast(page, "Quick note")).ToBeVisibleAsync();

        await Expect(Toast(page, "Quick note")).ToHaveCountAsync(0, new() { Timeout = 10_000 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toasts_ShouldKeepTiming_WhenAnotherIsDismissedWithTheMouse(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        await page.GetByRole(AriaRole.Button, new() { Name = "Quick" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Fail" }).ClickAsync();
        var dismiss = Toast(page, "Upload failed").GetByRole(AriaRole.Button, new() { Name = "Close" });
        var box = (await dismiss.BoundingBoxAsync())!;

        await page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.MoveAsync(5, 300);

        await Expect(Toast(page, "Upload failed")).ToHaveCountAsync(0);
        Assert.False(await page.Locator("[data-part=toaster]").EvaluateAsync<bool>("toaster => toaster.contains(document.activeElement)"));
        await Expect(Toast(page, "Quick note")).ToHaveCountAsync(0, new() { Timeout = 10_000 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldStillCloseByItself_WhenTapped(string browser)
    {
        var page = await OpenAsync(browser, "/toasts", new() { HasTouch = true });
        await page.GetByRole(AriaRole.Button, new() { Name = "Quick" }).ClickAsync();
        await Expect(Toast(page, "Quick note")).ToBeVisibleAsync();
        var box = (await Toast(page, "Quick note").Locator("[data-part=message]").BoundingBoxAsync())!;

        await page.Touchscreen.TapAsync(box.X + box.Width / 2, box.Y + box.Height / 2);

        await Expect(Toast(page, "Quick note")).ToHaveCountAsync(0, new() { Timeout = 10_000 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldStayOpen_WhileThePageIsHidden(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        await page.GetByRole(AriaRole.Button, new() { Name = "Quick" }).ClickAsync();
        await Expect(Toast(page, "Quick note")).ToBeVisibleAsync();

        await SetHiddenAsync(page, true);
        await page.WaitForTimeoutAsync(4000);
        await Expect(Toast(page, "Quick note")).ToBeVisibleAsync();
        await SetHiddenAsync(page, false);

        await Expect(Toast(page, "Quick note")).ToHaveCountAsync(0, new() { Timeout = 10_000 });
    }

    // A test can't switch tabs, so the page reports itself hidden or shown, as a switch would.
    private static Task SetHiddenAsync(IPage page, bool hidden) => page.EvaluateAsync("""
        hidden => {
            Object.defineProperty(document, 'hidden', { configurable: true, get: () => hidden });
            document.dispatchEvent(new Event('visibilitychange'));
        }
        """, hidden);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toaster_ShouldTakeFocusOnF8AndGiveItBackOnEscape_WhenAToastIsOpen(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        var delete = page.GetByRole(AriaRole.Button, new() { Name = "Delete" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Fail" }).ClickAsync();
        await delete.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        var undo = Toast(page, "Deleted").GetByRole(AriaRole.Button, new() { Name = "Undo" });
        await Expect(undo).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("F8");
        await Expect(undo).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");

        await Expect(delete).ToBeFocusedAsync();
        await Expect(Toast(page, "Deleted")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldShowTheControlUnderIt_WhenThatControlTakesKeyboardFocus(string browser)
    {
        // Without motion, the toast is in its place as soon as it shows.
        var page = await OpenAsync(browser, "/toasts", new() { ReducedMotion = ReducedMotion.Reduce });
        ILocator Button(string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
        await Button("Fail").ClickAsync();
        var toast = Toast(page, "Upload failed");
        await Expect(toast).ToBeVisibleAsync();
        var covered = Button("Delete");
        await PutUnderAsync(covered, toast);

        await Button("Fail").FocusAsync();
        await Expect(toast).ToHaveCSSAsync("opacity", "1");
        await page.Keyboard.PressAsync("Tab");
        await Expect(covered).ToBeFocusedAsync();
        await Expect(toast).ToHaveCSSAsync("opacity", "0.2");

        // Focus can leave without going to another control, as when the one that has it is turned off.
        await covered.BlurAsync();
        await Expect(toast).ToHaveCSSAsync("opacity", "1");
        await Button("Fail").FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(toast).ToHaveCSSAsync("opacity", "0.2");

        // Hovering or focusing the toast, or focus moving on, brings it back.
        await toast.HoverAsync(new() { Position = new() { X = 5, Y = 5 } });
        await Expect(toast).ToHaveCSSAsync("opacity", "1");
        await page.Mouse.MoveAsync(5, 300);
        await Expect(toast).ToHaveCSSAsync("opacity", "0.2");
        await page.Keyboard.PressAsync("F8");
        await Expect(toast).ToHaveCSSAsync("opacity", "1");
        await page.Keyboard.PressAsync("Escape");
        await Expect(toast).ToHaveCSSAsync("opacity", "0.2");
        await page.Keyboard.PressAsync("Tab");
        await Expect(toast).ToHaveCSSAsync("opacity", "1");
    }

    // The page comes to rest only a while after focus has moved.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldShowTheControlUnderIt_WhenThePageScrollsSmoothlyToIt(string browser)
    {
        var page = await OpenAsync(browser, "/toasts", new() { ReducedMotion = ReducedMotion.Reduce });
        var fail = page.GetByRole(AriaRole.Button, new() { Name = "Fail" });
        await fail.ClickAsync();
        var toast = Toast(page, "Upload failed");
        await Expect(toast).ToBeVisibleAsync();
        var covered = page.GetByRole(AriaRole.Button, new() { Name = "Delete" });
        await covered.EvaluateAsync("""
            (button, toast) => {
                document.documentElement.style.scrollBehavior = 'smooth';
                document.body.style.minBlockSize = '6000px';
                // Browsers bring the button to different places, all under this toast.
                Object.assign(toast.style, { position: 'fixed', inset: '-10px' });
                Object.assign(button.style, { position: 'absolute', top: '3000px' });
            }
            """, await toast.ElementHandleAsync());

        await fail.FocusAsync();
        await page.Keyboard.PressAsync("Tab");

        // The pointer rests on a toast this large, so it stays opaque.
        await Expect(covered).ToBeFocusedAsync();
        await Expect(toast).ToHaveAttributeAsync("data-over-focus", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldStayOpaque_WhenItOpensOverTheControlThatHasFocus(string browser)
    {
        var page = await OpenAsync(browser, "/toasts", new() { ReducedMotion = ReducedMotion.Reduce });
        var upload = page.GetByRole(AriaRole.Button, new() { Name = "Upload" });
        await upload.ClickAsync();
        var toasts = Toast(page, "Uploading");
        await Expect(toasts).ToHaveCountAsync(1);
        await PutUnderAsync(upload, toasts);
        await page.GetByRole(AriaRole.Button, new() { Name = "Restore" }).FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(toasts).ToHaveCSSAsync("opacity", "0.2");

        await page.Keyboard.PressAsync("Enter");

        // The newest toast takes the place at the window's edge, over the button, and the one before it moves up.
        await Expect(toasts).ToHaveCountAsync(2);
        await Expect(toasts.First).ToHaveCSSAsync("opacity", "1");
        await Expect(toasts.Last).ToHaveCSSAsync("opacity", "1");
    }

    private static async Task PutUnderAsync(ILocator button, ILocator toast) => await button.EvaluateAsync("""
        (button, toast) => {
            const box = toast.getBoundingClientRect();
            Object.assign(button.style, { position: 'fixed', left: `${box.left + 20}px`, top: `${box.top + 2}px` });
        }
        """, await toast.ElementHandleAsync());

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toaster_ShouldTakeFocusToTheNewestToastAtAnyPosition_WhenF8IsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        var delete = page.GetByRole(AriaRole.Button, new() { Name = "Delete" });
        var upload = page.GetByRole(AriaRole.Button, new() { Name = "Upload" });
        await delete.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await upload.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        var uploading = Toast(page, "Uploading");
        await Expect(uploading).ToBeVisibleAsync();

        var (deleted, uploaded) = ((await Toast(page, "Deleted").BoundingBoxAsync())!,
            (await uploading.BoundingBoxAsync())!);
        await page.Keyboard.PressAsync("F8");
        await Expect(uploading.GetByRole(AriaRole.Button, new() { Name = "Close" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(upload).ToBeFocusedAsync();
        await delete.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Toast(page, "Deleted")).ToHaveCountAsync(2);
        await page.Keyboard.PressAsync("F8");

        await Expect(Toast(page, "Deleted").Last.GetByRole(AriaRole.Button, new() { Name = "Undo" })).ToBeFocusedAsync();
        var viewport = page.ViewportSize!;
        Assert.True(deleted.Y < viewport.Height / 2 && deleted.X > viewport.Width / 2,
            $"Deleted is at {deleted.X}, {deleted.Y}.");
        Assert.True(uploaded.Y > viewport.Height / 2 && uploaded.X < viewport.Width / 2,
            $"Uploading is at {uploaded.X}, {uploaded.Y}.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toaster_ShouldGiveFocusBack_WhenTheFocusedToastIsDismissed(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        var fail = page.GetByRole(AriaRole.Button, new() { Name = "Fail" });
        await fail.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        var dismiss = Toast(page, "Upload failed").GetByRole(AriaRole.Button, new() { Name = "Close" });
        await Expect(dismiss).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("F8");
        await Expect(dismiss).ToBeFocusedAsync();
        await WatchLeavingAsync(page, "document.activeElement?.textContent.trim()", delay: 100);
        await page.Keyboard.PressAsync("Enter");

        Assert.Equal("Fail", await page.EvaluateAsync<string>("() => window.leaving"));
        await Expect(Toast(page, "Upload failed")).ToHaveCountAsync(0);
        await Expect(fail).ToBeFocusedAsync();
    }

    // Records the expression, in milliseconds after a toast starts fading out, into window.leaving; the fade lasts 200.
    private static Task WatchLeavingAsync(IPage page, string expression, int delay = 0) => page.EvaluateAsync($$"""
        () => {
            window.leaving = new Promise(resolve => {
                setTimeout(() => resolve('no toast left'), 5000);
                new MutationObserver((_, observer) => {
                    const leaving = document.querySelector('[data-leaving]');
                    if (leaving) {
                        observer.disconnect();
                        setTimeout(() => resolve({{expression}}), {{delay}});
                    }
                }).observe(document.body, { subtree: true, attributes: true, attributeFilter: ['data-leaving'] });
            });
        }
        """);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toast_ShouldBeUsableAboveAModalDialog_WhenShownFromIt(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dialog" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Toasting" });

        await dialog.GetByRole(AriaRole.Button, new() { Name = "Copy" }).ClickAsync();

        var toast = Toast(page, "Copied");
        await Expect(toast).ToBeVisibleAsync();
        Assert.True(await toast.EvaluateAsync<bool>("""
            toast => {
                const box = toast.getBoundingClientRect();
                return toast.contains(document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2));
            }
            """), "The toast is covered by the dialog or can't be clicked.");
        await toast.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Expect(toast).ToHaveCountAsync(0);
        await Expect(dialog).ToBeVisibleAsync();
    }

    // A click that can't reach its button fails, as one on a toast outside what fills the screen would.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toasts_ShouldBeUsableAndAnnounced_WhenAnElementFillsTheScreen(string browser)
    {
        var page = await OpenForFullScreenAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Upload" }).ClickAsync();
        await Expect(Toast(page, "Uploading")).ToBeVisibleAsync();

        await FillTheScreenAsync(page, ".tb-stack");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();

        await Expect(page.Locator(":fullscreen [data-part=announcer] [role=status]")).ToContainTextAsync("Saved");
        await DismissAsync(page, "Saved");
        await page.EvaluateAsync("() => document.exitFullscreen()");
        await Expect(page.Locator(".tb-stack").Locator("[data-part=toaster], [data-part=announcer]"))
            .ToHaveCountAsync(0);
        await DismissAsync(page, "Uploading");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toaster_ShouldKeepTheFocus_WhenFullScreenEnds(string browser)
    {
        var page = await OpenForFullScreenAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Upload" }).ClickAsync();
        await FillTheScreenAsync(page, ".tb-stack");
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true });
        await save.FocusAsync();
        await page.Keyboard.PressAsync("F8");
        var dismiss = Toast(page, "Uploading").GetByRole(AriaRole.Button, new() { Name = "Close" });
        await Expect(dismiss).ToBeFocusedAsync();

        await page.EvaluateAsync("() => document.exitFullscreen()");

        await Expect(page.Locator(".tb-stack [data-part=toaster]")).ToHaveCountAsync(0);
        await Expect(dismiss).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(save).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toasts_ShouldComeBackToThePage_WhenTheElementThatFillsTheScreenIsRemoved(string browser)
    {
        var page = await OpenForFullScreenAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = "Upload" }).ClickAsync();
        await page.Locator(".tb-stack").EvaluateAsync("stack => stack.after(document.createElement('article'))");
        await FillTheScreenAsync(page, "article");
        await Expect(page.Locator(":fullscreen [data-part=toaster]")).ToHaveCountAsync(1);
        var errors = new ConcurrentQueue<string>();
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                errors.Enqueue(message.Text);
            }
        };

        // The toaster is off the page, with the element, when it's told of the toast that just came.
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true, IncludeHidden = true })
            .EvaluateAsync("""
                button => {
                    const screen = document.fullscreenElement;
                    new MutationObserver(() => screen.remove()).observe(screen, { childList: true, subtree: true });
                    button.click();
                }
                """);

        await DismissAsync(page, "Saved");
        await DismissAsync(page, "Uploading");
        Assert.Empty(errors);
        await Expect(page.Locator("[data-part=announcer]")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public Task Toast_ShouldBeUsable_WhenAnElementInAModalDialogFillsTheScreen(string browser) =>
        ExpectUsableToastAsync(browser, "Dialog");

    [Theory, ClassData(typeof(AllBrowsers))]
    public Task Toast_ShouldBeUsable_WhenAnElementInANonModalDialogFillsTheScreen(string browser) =>
        ExpectUsableToastAsync(browser, "Panel");

    private async Task ExpectUsableToastAsync(string browser, string dialogButton)
    {
        var page = await OpenForFullScreenAsync(browser);
        await page.GetByRole(AriaRole.Button, new() { Name = dialogButton }).ClickAsync();
        await FillTheScreenAsync(page, "dialog [data-part=body]");

        await page.GetByRole(AriaRole.Button, new() { Name = "Copy" }).ClickAsync();

        await Expect(page.Locator(":fullscreen [data-part=announcer] [role=status]")).ToHaveTextAsync("Copied");
        await DismissAsync(page, "Copied");
    }

    private Task<IPage> OpenForFullScreenAsync(string browser)
    {
        Assert.SkipWhen(Popped && browser != "firefox",
            "Headless Chromium and WebKit refuse full screen in a window that a page opened.");
        return OpenAsync(browser, "/toasts");
    }

    private static async Task DismissAsync(IPage page, string toast)
    {
        await Toast(page, toast).GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Expect(Toast(page, toast)).ToHaveCountAsync(0);
    }

    // From a click, since a browser fills the screen only just after the user acts.
    private static async Task FillTheScreenAsync(IPage page, string selector)
    {
        await page.Locator(selector).EvaluateAsync("""
            element => {
                const fill = document.createElement('button');
                fill.textContent = 'Fill the screen';
                fill.onclick = () => element.requestFullscreen();
                element.append(fill);
            }
            """);
        await page.GetByRole(AriaRole.Button, new() { Name = "Fill the screen" }).ClickAsync();
        await page.WaitForFunctionAsync("() => document.fullscreenElement");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toaster_ShouldAnnounceAndGiveFocusBackInsideTheDialog_WhenShownFromAModal(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dialog" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Toasting" });
        var copy = dialog.GetByRole(AriaRole.Button, new() { Name = "Copy" });
        await copy.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(dialog.Locator("[data-part=announcer] [role=status]")).ToHaveTextAsync("Copied");
        await Expect(Toast(page, "Copied")).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("F8");
        await Expect(Toast(page, "Copied").GetByRole(AriaRole.Button, new() { Name = "Close" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");

        await Expect(copy).ToBeFocusedAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(Toast(page, "Copied")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Announcer_ShouldOpenTheDialogWithAnEmptyRegion_WhenAMessageComesAsItOpens(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        // Records each dialog's polite region in the frame after it opens, when it joins the accessibility tree.
        await page.EvaluateAsync("""
            () => {
                window.politeAtOpen = [];
                new MutationObserver(records => records
                    .filter(record => record.target.open)
                    .forEach(record => requestAnimationFrame(() => window.politeAtOpen.push(
                        record.target.querySelector('[data-part=announcer] [role=status]')?.textContent ?? null))))
                    .observe(document.body, { attributeFilter: ['open'], subtree: true });
            }
            """);

        await page.GetByRole(AriaRole.Button, new() { Name = "Restore" }).ClickAsync();

        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Toasting" });
        await Expect(dialog.Locator("[data-part=announcer] [role=status]")).ToHaveTextAsync("Draft restored");
        Assert.Equal([""], await page.EvaluateAsync<string?[]>("() => window.politeAtOpen"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toaster_ShouldHandFocusToTheDialog_WhenEscapeIsPressedOnAToastReachedWithoutF8(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dialog" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Toasting" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Copy" }).ClickAsync();
        var dismiss = Toast(page, "Copied").GetByRole(AriaRole.Button, new() { Name = "Close" });
        await dismiss.FocusAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(dialog).ToBeFocusedAsync();
        await Expect(Toast(page, "Copied")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toaster_ShouldHaveNoAccessibilityViolations_WhenToastsAreOpenInEitherTheme(string browser)
    {
        var page = await OpenAsync(browser, "/toasts");
        await page.GetByRole(AriaRole.Button, new() { Name = "Fail" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Delete" }).ClickAsync();
        await Expect(Toast(page, "Deleted")).ToBeVisibleAsync();

        foreach (var theme in new[] { "light", "dark" })
        {
            await SetThemeAsync(page, theme);
            var result = await page.RunAxe(new AxeRunOptions
            {
                RunOnly = new RunOnlyOptions
                {
                    Type = "tag",
                    Values = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"],
                },
            });

            Assert.Empty(result.Violations.Select(violation =>
                $"{theme} {violation.Id}: {string.Join(", ", violation.Nodes.Select(node => node.Target))}"));
        }
    }
}
