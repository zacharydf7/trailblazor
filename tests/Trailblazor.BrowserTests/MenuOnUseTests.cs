using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// A menu that attaches on first use isn't on the page when its trigger is first clicked over a slow link.
public class MenuOnUseTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(TimeSpan.FromMilliseconds(600));

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenOnceWithItsFirstItemFocused_WhenClickedBeforeTheServerHearsOfIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu-on-use");
        var trigger = Trigger(page);
        await Expect(trigger).ToHaveAttributeAsync("data-attach-on-use", "");

        await trigger.ClickAsync();

        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Rename" })).ToBeFocusedAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("heard")).ToHaveTextAsync("True, Rename, False");
        await Expect(trigger).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpen_WhenEnterIsPressedBeforeTheServerHearsOfTheFocus(string browser)
    {
        var page = await OpenAsync(browser, "/menu-on-use");
        await Expect(Trigger(page)).ToHaveAttributeAsync("data-attach-on-use", "");

        await Trigger(page).FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Rename" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenAndCloseByClicks_WhenItHasBeenOnlyPointedAt(string browser)
    {
        var page = await OpenAsync(browser, "/menu-on-use");
        await Expect(Trigger(page)).ToHaveAttributeAsync("data-attach-on-use", "");
        await Trigger(page).HoverAsync();
        await Expect(Trigger(page)).ToHaveAttributeAsync("data-ready", "");
        await Expect(page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);

        await Trigger(page).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menu)).ToBeVisibleAsync();
        await Trigger(page).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("heard")).ToHaveTextAsync("True, False");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldStayClosed_WhenClosedBeforeTheServerAnswersTheClickThatOpenedIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu-on-use");
        await Expect(Trigger(page)).ToHaveAttributeAsync("data-attach-on-use", "");
        await Trigger(page).HoverAsync();
        await Expect(Trigger(page)).ToHaveAttributeAsync("popovertarget", new Regex("."));

        // The browser opens the menu, and the server, which hears of the click before the script attaches, asks for it
        // to open once it has.
        await Trigger(page).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Rename" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");

        await Expect(page.GetByTestId("heard")).ToHaveTextAsync("True, False");
        await Expect(page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
        await Expect(Trigger(page)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldLeaveFocusOnTheItem_WhenItIsReachedBeforeTheScriptArrives(string browser)
    {
        var arrive = new TaskCompletionSource();
        var page = await OpenAsync(browser, "/menu-on-use");
        await page.RouteAsync("**/menu*.js", async route =>
        {
            await arrive.Task;
            await route.ContinueAsync();
        });
        var more = page.GetByRole(AriaRole.Button, new() { Name = "More", Exact = true });
        await Expect(more).ToHaveAttributeAsync("data-attach-on-use", "");
        await more.HoverAsync();
        await Expect(more).ToHaveAttributeAsync("popovertarget", new Regex("."));
        await more.ClickAsync();
        var item = page.GetByRole(AriaRole.Menuitem, new() { Name = "Share" });

        await item.FocusAsync();
        arrive.SetResult();

        await Expect(more).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(item).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldStayClosed_WhenTheFocusMovesOnBeforeTheMenuIsDrawn(string browser)
    {
        // WebAssembly draws the menu at once, so only over a circuit can the focus move on before it's drawn.
        var page = await OpenAsync(browser, "/menu-on-use?mode=server");
        await Expect(Trigger(page)).ToHaveAttributeAsync("data-attach-on-use", "");
        var notes = page.GetByRole(AriaRole.Textbox, new() { Name = "Notes" });

        await Trigger(page).ClickAsync();
        await notes.FocusAsync();
        await Expect(Trigger(page)).ToHaveAttributeAsync("data-ready", "");
        // The server hears of this key after it has asked for the menu to open.
        await page.Keyboard.PressAsync("a");

        await Expect(page.GetByTestId("heard")).ToHaveTextAsync("Notes");
        await Expect(notes).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpen_WhenAnAssistiveToolClicksItInWebAssembly(string browser)
    {
        var page = await OpenAsync(browser, "/menu-on-use?mode=webassembly");
        // Using the other menu first loads the script, so this one can attach and open before the browser acts on the
        // click.
        await page.Tb().Menu("More").ChooseAsync("Print");
        // Some assistive tools click without pointing or moving the focus first.
        await page.EvaluateAsync("""
            () => ['pointerenter', 'focus', 'focusin'].forEach(type =>
                window.addEventListener(type, event => event.stopImmediatePropagation(), true))
            """);

        await Trigger(page).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Rename" })).ToBeFocusedAsync();
        await Expect(Trigger(page)).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldBeReadChosenFromAndClosedByTheTestingHelper_WhenNotUsedYet(string browser)
    {
        var page = await OpenAsync(browser, "/menu-on-use");
        var menu = page.Tb().Menu("Actions");

        Assert.False(await menu.IsOpenAsync());
        await menu.CloseAsync();
        Assert.True(await menu.IsDisabledAsync("Delete"));
        await Expect(Trigger(page)).Not.ToBeFocusedAsync();
        await menu.ChooseAsync("Rename");

        Assert.Equal("True, Rename, False", await page.GetByTestId("heard").TextContentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldOpenItsMenu_WhenAFingerHoldsAndLiftsBeforeTheServerHearsOfIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu-on-use");
        await Expect(page.Locator(".tb-sortable")).ToHaveAttributeAsync("data-ready", "");

        Assert.True(await SlowTapAsync(Handle(page), "[data-part=item]", "data-dragging"));

        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Move down" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldLeaveItsMenuClosed_WhenADragEndsBeforeTheServerHearsOfIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu-on-use");
        await Expect(page.Locator(".tb-sortable")).ToHaveAttributeAsync("data-ready", "");
        var box = (await Handle(page).BoundingBoxAsync())!;
        var (x, y) = (box.X + box.Width / 2, box.Y + box.Height / 2);

        // Carried a little way and back, so the release lands on the handle it was pressed on.
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y + 12, new() { Steps = 3 });
        await page.Mouse.MoveAsync(x, y, new() { Steps = 3 });
        await page.Mouse.UpAsync();

        // The list's answer to this key comes after any the release could have sent.
        await Expect(Handle(page)).ToHaveAttributeAsync("data-ready", "");
        await Handle(page).PressAsync("ArrowDown");
        await Expect(page.GetByTestId("order")).ToHaveTextAsync("Flag invoices, Block spam, Star the team");
        await Expect(page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
    }

    private static ILocator Trigger(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = "Actions" });

    private static ILocator Handle(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = "Move Block spam" });
}
