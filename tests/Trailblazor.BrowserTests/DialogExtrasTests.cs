using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class DialogExtrasTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Busy_ShouldKeepTheDialogOpenAndTurnOffItsCloseButton_WhenEscapeIsPressedWhileItSaves(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog/saving");
        await page.GetByRole(AriaRole.Button, new() { Name = "Book the hut" }).ClickAsync();
        var dialog = page.Tb().Dialog("Book the hut");
        var element = await dialog.WaitForAsync();

        await element.GetByRole(AriaRole.Button, new() { Name = "Book" }).ClickAsync();
        await Expect(element).ToHaveAttributeAsync("data-busy", "");
        await Expect(element.Locator("[data-part=close]")).ToHaveAttributeAsync("aria-disabled", "true");
        await page.Keyboard.PressAsync("Escape");

        // The example's first save fails, so the dialog shows why once it's no longer busy.
        await Expect(element.GetByText("The hut's calendar didn't answer. Try again.")).ToBeVisibleAsync();
        Assert.False(await dialog.IsBusyAsync());
        await Expect(element).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldOpenTheFormChosenFromAMenuByItsType_WhenAnItemIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");

        await page.GetByRole(AriaRole.Button, new() { Name = "Open a form" }).ClickAsync();
        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Rename report" }).ClickAsync();

        var rename = page.GetByRole(AriaRole.Dialog, new() { Name = "Rename report" });
        await Expect(rename.GetByLabel("Name")).ToHaveValueAsync("Quarterly report");
    }

    [Theory]
    [MemberData(nameof(OpenedBy))]
    public async Task Dialog_ShouldRingTheOpenerOnlyForTheKeyboard_WhenAMenuOpenedDialogCloses(string browser,
        bool keyboard)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Open a form" });
        await trigger.ClickAsync();
        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Rename report" }).ClickAsync();
        var rename = page.GetByRole(AriaRole.Dialog, new() { Name = "Rename report" });
        await Expect(rename).ToBeVisibleAsync();

        if (keyboard)
        {
            await page.Keyboard.PressAsync("Escape");
        }
        else
        {
            await rename.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        }

        await Expect(rename).ToBeHiddenAsync();
        await Expect(trigger).ToBeFocusedAsync();
        Assert.Equal(keyboard, await trigger.EvaluateAsync<bool>("button => button.matches(':focus-visible')"));
    }

    [Theory]
    [MemberData(nameof(OpenedBy))]
    public async Task Dialog_ShouldRingItsFirstButtonOnlyForTheKeyboard_WhenItOpens(string browser, bool keyboard)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        var delete = page.GetByRole(AriaRole.Button, new() { Name = "Delete report" });

        if (keyboard)
        {
            await delete.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
        }
        else
        {
            await delete.ClickAsync();
        }

        var cancel = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Delete report?" })
            .GetByRole(AriaRole.Button, new() { Name = "Cancel" });
        await Expect(cancel).ToBeFocusedAsync();
        Assert.Equal(keyboard, await cancel.EvaluateAsync<bool>("button => button.matches(':focus-visible')"));
    }

    [Theory]
    [MemberData(nameof(OpenedBy))]
    public async Task Dialog_ShouldRingItselfOnlyForTheKeyboard_WhenItsInitialFocusIsTheDialog(string browser,
        bool keyboard)
    {
        var page = await OpenAsync(browser, "/dialogs");
        var about = page.GetByRole(AriaRole.Button, new() { Name = "About" });

        if (keyboard)
        {
            await about.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
        }
        else
        {
            await about.ClickAsync();
        }

        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "About" });
        await Expect(dialog).ToBeFocusedAsync();
        Assert.Equal(keyboard, await dialog.EvaluateAsync<bool>("dialog => dialog.matches(':focus-visible')"));
    }

    public static TheoryData<string, bool> OpenedBy => new(
        from browser in AllBrowsers.Names from keyboard in new[] { true, false } select (browser, keyboard));

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldAskBeforeDiscardingTheNewName_WhenEscapeTheBackdropCancelOrTheCloseButtonLeaveIt(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.GetByRole(AriaRole.Button, new() { Name = "Rename report" }).ClickAsync();
        var rename = page.GetByRole(AriaRole.Dialog, new() { Name = "Rename report" });
        await rename.GetByLabel("Name").PressSequentiallyAsync(" draft");
        var discard = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Discard the new name?" });

        await page.Keyboard.PressAsync("Escape");
        await discard.GetByRole(AriaRole.Button, new() { Name = "Keep editing" }).ClickAsync();
        await Expect(discard).ToHaveCountAsync(0);
        await page.Mouse.ClickAsync(5, 5);
        await discard.GetByRole(AriaRole.Button, new() { Name = "Keep editing" }).ClickAsync();
        await Expect(discard).ToHaveCountAsync(0);
        await rename.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await discard.GetByRole(AriaRole.Button, new() { Name = "Keep editing" }).ClickAsync();
        await Expect(discard).ToHaveCountAsync(0);
        await Expect(rename.GetByLabel("Name")).ToHaveValueAsync("Quarterly report draft");
        await rename.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await discard.GetByRole(AriaRole.Button, new() { Name = "Discard" }).ClickAsync();

        await Expect(rename).ToHaveCountAsync(0);
        await Expect(page.GetByText("Renamed to")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldCloseWithoutAsking_WhenTheNameIsUnchanged(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.GetByRole(AriaRole.Button, new() { Name = "Rename report" }).ClickAsync();
        var rename = page.GetByRole(AriaRole.Dialog, new() { Name = "Rename report" });
        await Expect(rename.GetByLabel("Name")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(rename).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Alertdialog)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldShowProgressThenCloseAndAlert_WhenThePageUpdatesAndClosesItsReference(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        var export = page.GetByRole(AriaRole.Button, new() { Name = "Export report" });

        await export.ClickAsync();
        var exporting = page.GetByRole(AriaRole.Dialog, new() { Name = "Exporting report", Exact = true });
        await Expect(exporting.Locator("[data-part=header] h2 svg")).ToBeVisibleAsync();
        await Expect(exporting.GetByRole(AriaRole.Progressbar))
            .ToHaveAttributeAsync("aria-valuenow", new Regex("^[1-9]"));

        var alert = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Report exported" });
        await Expect(alert).ToHaveAccessibleDescriptionAsync("The PDF is in your downloads.");
        await Expect(exporting).ToHaveCountAsync(0);
        await alert.GetByRole(AriaRole.Button, new() { Name = "OK" }).ClickAsync();
        await Expect(page.GetByText("Exported", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(export).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldStopTheExport_WhenItsStopButtonIsPressed(string browser)
    {
        // The example's export ends on its own after a moment, so a page keeps the dialog open until Stop.
        var page = await OpenAsync(browser, "/export-dialog");

        await page.GetByRole(AriaRole.Button, new() { Name = "Export report" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Exporting report" })
            .GetByRole(AriaRole.Button, new() { Name = "Stop" }).ClickAsync();

        await Expect(page.GetByText("Export stopped")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Alertdialog)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldOpenFromMarkupDescribedAndCloseThroughItsBinding_WhenShared(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        var share = page.GetByRole(AriaRole.Button, new() { Name = "Share" });
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Share report" });

        await share.ClickAsync();
        await Expect(dialog).ToHaveAccessibleDescriptionAsync("Anyone with the link can view Quarterly report.");
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(share).ToBeFocusedAsync();
        await share.ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Done" }).ClickAsync();

        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(share).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldStartOnTheSafeChoice_WhenAButtonIsMarkedAutofocus(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");

        await page.GetByRole(AriaRole.Button, new() { Name = "Start at the safe choice" }).ClickAsync();

        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Discard the draft?" });
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Keep the draft" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldStartOnItsFirstButton_WhenConfirming(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");

        await page.GetByRole(AriaRole.Button, new() { Name = "Delete report" }).ClickAsync();

        var dialog = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Delete report?" });
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldScrollItsBodyAndKeepItsHeaderAndActionsInView_WhenItsContentIsLong(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.GetByRole(AriaRole.Button, new() { Name = "Read the trail rules" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Trail rules" });
        var close = dialog.GetByRole(AriaRole.Button, new() { Name = "Close" });
        var done = dialog.GetByRole(AriaRole.Button, new() { Name = "Done" });
        var body = dialog.Locator("[data-part=body]");
        await Expect(close).ToBeInViewportAsync();
        await Expect(done).ToBeInViewportAsync(new() { Ratio = 1 });
        Assert.True(await body.EvaluateAsync<bool>("body => body.scrollHeight > body.clientHeight"));
        Assert.InRange(await ActionsBelowBodyAsync(dialog), -1, 1);
        // The actions hide the rules that scroll under them, in the dialog's own color.
        var surface = await dialog.EvaluateAsync<string>("dialog => getComputedStyle(dialog).backgroundColor");
        await Expect(dialog.Locator("[data-part=actions]")).ToHaveCSSAsync("background-color", surface);

        // Scrolled to the middle of the rules, the actions are still at the bottom of the body.
        await body.EvaluateAsync("body => body.scrollTop = (body.scrollHeight - body.clientHeight) / 2");

        Assert.InRange(await ActionsBelowBodyAsync(dialog), -1, 1);
        await Expect(done).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(close).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldScrollAFocusedFieldOutFromBehindItsActions_WhenTheyCoverIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.GetByRole(AriaRole.Button, new() { Name = "Read the trail rules" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Trail rules" });
        var done = dialog.GetByRole(AriaRole.Button, new() { Name = "Done" });
        await Expect(done).ToBeInViewportAsync();
        // Add a control at the end of the rules and scroll the body so it sits just behind the actions.
        await dialog.Locator("[data-part=body]").EvaluateAsync("""
            body => {
                const field = Object.assign(document.createElement('button'), { textContent: 'Low field' });
                const actions = body.querySelector('[data-part=actions]');
                actions.before(field);
                body.scrollTop += field.getBoundingClientRect().bottom - body.getBoundingClientRect().bottom + 2;
            }
            """);
        var field = dialog.GetByRole(AriaRole.Button, new() { Name = "Low field" });
        await done.FocusAsync();

        await page.Keyboard.PressAsync("Shift+Tab");

        await Expect(field).ToBeFocusedAsync();
        var fieldBox = (await field.BoundingBoxAsync())!;
        var actionsBox = (await dialog.Locator("[data-part=actions]").BoundingBoxAsync())!;
        Assert.True(fieldBox.Y + fieldBox.Height <= actionsBox.Y + 1,
            $"The field ends at {fieldBox.Y + fieldBox.Height}, below the top of the actions at {actionsBox.Y}.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldKeepItsActionsInView_WhenAFormHoldsThemAndItsContentScrolls(string browser)
    {
        var page = await OpenAsync(browser, "/dialogs");
        await page.GetByRole(AriaRole.Button, new() { Name = "Form name", Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Form name" });
        await Expect(dialog).ToBeVisibleAsync();
        var body = dialog.Locator("[data-part=body]");

        await body.EvaluateAsync("""
            body => {
                const filler = Object.assign(document.createElement('div'), { style: 'flex: none; height: 3000px' });
                body.querySelector('[data-part=actions]').before(filler);
                body.scrollTop = (body.scrollHeight - body.clientHeight) / 2;
            }
            """);

        Assert.InRange(await ActionsBelowBodyAsync(dialog), -1, 1);
        var save = dialog.GetByRole(AriaRole.Button, new() { Name = "Save" });
        await Expect(save).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldDrawItsActionsOverContentScrolledUnderThem_WhenTheContentHasALayerOfItsOwn(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.GetByRole(AriaRole.Button, new() { Name = "Read the trail rules" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Trail rules" });
        var done = dialog.GetByRole(AriaRole.Button, new() { Name = "Done" });
        await Expect(done).ToBeInViewportAsync();
        // The highest layer the library gives content that isn't a popup, as a reloading grid's progress line has.
        await dialog.Locator("[data-part=body]").EvaluateAsync("""
            body => {
                body.prepend(Object.assign(document.createElement('div'),
                    { style: 'position: relative; z-index: 3; height: 3000px; background: canvas' }));
                body.scrollTop = 1000;
            }
            """);

        var onTop = await done.EvaluateAsync<bool>("""
            done => {
                const box = done.getBoundingClientRect();
                return done.contains(document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2));
            }
            """);

        Assert.True(onTop, "The content covers the Done button.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldBeCoveredActionsAndAll_WhenAContainedOverlayIsPutOverIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.GetByRole(AriaRole.Button, new() { Name = "Read the trail rules" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Trail rules" });
        var done = dialog.GetByRole(AriaRole.Button, new() { Name = "Done" });
        await Expect(done).ToBeInViewportAsync();
        // The markup of a contained TbOverlay, as an app puts over a dialog while it saves, once the user has scrolled
        // to the end of it.
        await dialog.Locator("[data-part=body]").EvaluateAsync("""
            body => {
                body.scrollTop = body.scrollHeight;
                body.append(Object.assign(document.createElement('div'),
                    { className: 'tb-overlay tb-overlay--contained', id: 'saving' }));
            }
            """);

        foreach (var button in new[] { done, dialog.Locator("[data-part=close]") })
        {
            Assert.True(await button.EvaluateAsync<bool>("""
                button => {
                    const box = button.getBoundingClientRect();
                    return document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2).id === 'saving';
                }
                """), "A button shows through the overlay.");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldEndWithItsActionsAndNotScroll_WhenItsContentIsShort(string browser)
    {
        var page = await OpenAsync(browser, "/dialogs");
        await page.GetByRole(AriaRole.Button, new() { Name = "Rename", Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Rename" });
        await Expect(dialog).ToBeVisibleAsync();
        var body = dialog.Locator("[data-part=body]");

        Assert.False(await body.EvaluateAsync<bool>("body => body.scrollHeight > body.clientHeight"));
        Assert.InRange(await ActionsBelowBodyAsync(dialog), -1, 1);
        // The actions follow the content after a gap and aren't pushed to the bottom of a taller body.
        var gap = await body.EvaluateAsync<double>("body => { const actions = body.querySelector("
            + "'[data-part=actions]'); return actions.getBoundingClientRect().top - "
            + "actions.previousElementSibling.getBoundingClientRect().bottom; }");
        Assert.InRange(gap, 16, 28);
    }

    // The space each body leaves above its actions: 20px, or the form's own 16px gap where a form holds them.
    public static TheoryData<string, string, string, double> StackedBodies => new(
        from browser in AllBrowsers.Names
        from body in new[]
        {
            ("/dialogs", "Full notes", 20.0), ("/dialogs", "Full form name", 16.0), ("/examples/drawer", "Filters", 20.0),
        }
        select (browser, body.Item1, body.Item2, body.Item3));

    [Theory, MemberData(nameof(StackedBodies))]
    public async Task Actions_ShouldStayClearOfTheEndOfTheContent_WhenItScrolls(string browser, string path,
        string button, double space)
    {
        var page = await OpenAsync(browser, path);
        await page.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }).ClickAsync();
        var actions = page.Locator("dialog[open] [data-part=actions]");
        await Expect(actions).ToBeVisibleAsync();

        var above = await actions.EvaluateAsync<double>("""
            actions => {
                const tall = document.createElement('div');
                tall.style.cssText = 'block-size: 3000px; flex: none';
                actions.before(tall);
                const body = actions.closest('[data-part=body]');
                body.scrollTop = body.scrollHeight;
                return actions.getBoundingClientRect().top - tall.getBoundingClientRect().bottom;
            }
            """);

        Assert.Equal(space, above, 1.0);
    }

    // How far the bottom of the actions is below the bottom of the body they sit in.
    private static Task<double> ActionsBelowBodyAsync(ILocator dialog) => dialog.Locator("[data-part=body]")
        .EvaluateAsync<double>("body => body.querySelector('[data-part=actions]').getBoundingClientRect().bottom "
            + "- body.getBoundingClientRect().bottom");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldStayOpenWithItsErrorThenClose_WhenSavingFailsThenSucceeds(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.GetByRole(AriaRole.Button, new() { Name = "Book the hut" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Book the hut" });
        var book = dialog.GetByRole(AriaRole.Button, new() { Name = "Book", Exact = true });

        await book.ClickAsync();
        await Expect(dialog.GetByRole(AriaRole.Alert).Filter(new() { HasText = "Try again" })).ToBeVisibleAsync();
        await Expect(dialog.GetByLabel("Guest name")).ToHaveValueAsync("Ada Lovelace");
        await book.ClickAsync();

        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.GetByText("Booked for Ada Lovelace")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldAskFirstOnlyAfterSomethingIsWritten_WhenEscapeIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        var open = page.GetByRole(AriaRole.Button, new() { Name = "Ask before closing" });
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Write a trail note" });

        await open.ClickAsync();
        await dialog.GetByLabel("Trail note").FocusAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();

        await open.ClickAsync();
        await dialog.GetByLabel("Trail note").PressSequentiallyAsync("Muddy");
        await page.Keyboard.PressAsync("Escape");

        await Expect(page.GetByRole(AriaRole.Alertdialog, new() { Name = "Discard the note?" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldFadeOutWhileStillOpen_WhenItCloses(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog");
        await page.GetByRole(AriaRole.Button, new() { Name = "Share" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Share report" });
        await Expect(dialog).ToHaveCSSAsync("opacity", "1");
        await WatchLeavingAsync(page);

        await dialog.GetByRole(AriaRole.Button, new() { Name = "Done" }).ClickAsync();

        Assert.True(await page.EvaluateAsync<bool>("() => window.leaving"));
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldOpenAndCloseWithoutFading_WhenReducedMotionIsPreferred(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog", new() { ReducedMotion = ReducedMotion.Reduce });

        await page.GetByRole(AriaRole.Button, new() { Name = "Share" }).ClickAsync();

        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Share report" });
        await Expect(dialog).ToHaveCSSAsync("transition-duration", "0s");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Done" }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FocusScope_ShouldFocusTheMarkedFieldKeepTabInsideAndGiveFocusBack_WhenOpenedAndClosed(
        string browser)
    {
        var page = await OpenAsync(browser, "/tb-focus-scope");
        var close = page.GetByRole(AriaRole.Button, new() { Name = "Close" });

        await page.GetByTestId("opener").ClickAsync();
        await Expect(page.GetByLabel("Second")).ToBeFocusedAsync();
        await close.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByLabel("First")).ToBeFocusedAsync();
        await close.ClickAsync();

        await Expect(page.GetByTestId("opener")).ToBeFocusedAsync();
    }

    // Records into window.leaving whether the dialog was still open when it began to fade out.
    private static Task WatchLeavingAsync(IPage page) => page.EvaluateAsync("""
        () => {
            window.leaving = new Promise(resolve => {
                setTimeout(() => resolve('never faded'), 5000);
                new MutationObserver((_, observer) => {
                    const leaving = document.querySelector('dialog[data-leaving]');
                    if (leaving) {
                        observer.disconnect();
                        resolve(leaving.open && getComputedStyle(leaving).transitionDuration !== '0s');
                    }
                }).observe(document.body, { subtree: true, attributes: true, attributeFilter: ['data-leaving'] });
            });
        }
        """);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Actions_ShouldPutTheStartContentBeforeTheButtonsAndKeepThemAtTheEnd_WhenGivenStart(string browser)
    {
        var page = await OpenAsync(browser, "/examples/dialog/actions-start");
        await page.GetByRole(AriaRole.Button, new() { Name = "Edit notes" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Trail notes" });
        var actions = dialog.Locator("[data-part=actions]");
        await Expect(actions.GetByRole(AriaRole.Status)).ToHaveTextAsync("All changes saved");

        var row = (await actions.BoundingBoxAsync())!;
        var status = (await actions.Locator("[data-part=actions-start]").BoundingBoxAsync())!;
        var close = (await actions.GetByRole(AriaRole.Button, new() { Name = "Close" }).BoundingBoxAsync())!;
        var save = (await actions.GetByRole(AriaRole.Button, new() { Name = "Save" }).BoundingBoxAsync())!;
        var padding = await actions.EvaluateAsync<double[]>(
            "row => [parseFloat(getComputedStyle(row).paddingLeft), parseFloat(getComputedStyle(row).paddingRight)]");

        Assert.True(status.X + status.Width <= close.X, "The status should come before the buttons.");
        Assert.Equal(row.X + padding[0], status.X, 1.0);
        Assert.Equal(row.X + row.Width - padding[1], save.X + save.Width, 1.0);
        Assert.InRange(status.Y + status.Height / 2, close.Y, close.Y + close.Height);
        await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Note" }).FillAsync("Bring a map.");
        await Expect(actions.GetByRole(AriaRole.Status)).ToHaveTextAsync("Unsaved changes");
    }
}
