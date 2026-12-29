using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class MenuHeldEnterTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Item_ShouldRunOnceAndLeaveTheMenuClosed_WhenEnterIsHeldOnIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu-held-enter");
        await page.Tb().Menu("Trip").OpenAsync();
        await Expect(Item(page, "Send")).ToBeFocusedAsync();

        await HoldEnterAsync(page);

        await Expect(page.Locator("output")).ToHaveTextAsync("sent");
        Assert.False(await page.Tb().Menu("Trip").IsOpenAsync());
        await Expect(Button(page, "Trip")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenAndRunNothing_WhenEnterIsHeldOnItsTrigger(string browser)
    {
        var page = await OpenAsync(browser, "/menu-held-enter");
        await Expect(Button(page, "Trip")).ToHaveAttributeAsync("data-ready", "");
        await Button(page, "Trip").FocusAsync();

        await HoldEnterAsync(page);

        await Expect(Item(page, "Send")).ToBeFocusedAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task KeepOpenItem_ShouldChangeOnce_WhenEnterIsHeldOnIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu-held-enter");
        await page.Tb().Menu("Trip").OpenAsync();
        await Expect(Item(page, "Send")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");

        await HoldEnterAsync(page);

        await Expect(page.Locator("output")).ToHaveTextAsync("wrapped");
        Assert.True(await page.Tb().Menu("Trip").IsOpenAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SubMenu_ShouldOpenAndRunNothing_WhenEnterIsHeldOnItsItem(string browser)
    {
        var page = await OpenAsync(browser, "/menu-held-enter");
        await page.Tb().Menu("Trip").OpenAsync();
        await Expect(Item(page, "Send")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");

        await HoldEnterAsync(page);

        await Expect(Item(page, "Email")).ToBeFocusedAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menubar_ShouldOpenItsMenuAndRunNothing_WhenEnterIsHeldOnIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu-held-enter");
        var edit = page.Tb().Menubar("Trail editor").Element.GetByRole(AriaRole.Menuitem, new() { Name = "Edit" });
        await Expect(edit).ToHaveAttributeAsync("data-ready", "");
        await edit.FocusAsync();

        await HoldEnterAsync(page);

        await Expect(Item(page, "Undo")).ToBeFocusedAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContextMenu_ShouldRunTheItemOnceAndPressNothingElse_WhenEnterIsHeldOnIt(string browser)
    {
        var page = await OpenAsync(browser, "/menu-held-enter");
        await Expect(page.Locator(".tb-context-menu").First).ToHaveAttributeAsync("data-ready", "");
        await Button(page, "Ridge loop").FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Expect(Item(page, "Delete")).ToBeFocusedAsync();

        await HoldEnterAsync(page);
        await Expect(page.Locator("output")).ToHaveTextAsync("deleted");
        await Expect(Button(page, "Ridge loop")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Locator("output")).ToHaveTextAsync("deleted pressed");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContextMenu_ShouldLeaveTheTreeRowAsItWas_WhenEnterIsHeldOnAnItem(string browser)
    {
        var page = await OpenAsync(browser, "/menu-held-enter");
        await Expect(page.Locator(".tb-context-menu").Last).ToHaveAttributeAsync("data-ready", "");
        var row = page.GetByRole(AriaRole.Treeitem, new() { Name = "Cascades" });
        await row.FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Expect(Item(page, "Copy")).ToBeFocusedAsync();

        await HoldEnterAsync(page);

        await Expect(page.Locator("output")).ToHaveTextAsync("copied");
        await Expect(row).ToBeFocusedAsync();
        await Expect(row).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContextMenu_ShouldLeaveAHeldEnterAlone_WhenItStartsOutsideTheMenu(string browser)
    {
        var page = await OpenAsync(browser, "/menu-held-enter");
        await Expect(page.Locator(".tb-context-menu").First).ToHaveAttributeAsync("data-ready", "");
        await Button(page, "Ridge loop").FocusAsync();

        await HoldEnterAsync(page);

        await Expect(page.Locator("output")).ToHaveTextAsync(new Regex("^pressed pressed"));
    }

    private static ILocator Button(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private static ILocator Item(IPage page, string name) =>
        page.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true });

    // Each down of a key that's still down is a repeat, sent here as often as Windows sends them. The wait lets
    // anything the last repeats started reach the page.
    private static async Task HoldEnterAsync(IPage page)
    {
        for (var down = 0; down < 12; down++)
        {
            await page.Keyboard.DownAsync("Enter");
            await page.WaitForTimeoutAsync(33);
        }

        await page.Keyboard.UpAsync("Enter");
        await page.WaitForTimeoutAsync(300);
    }
}
