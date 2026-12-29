using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class DialogHeldEnterTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Confirm_ShouldWaitForAnAnswer_WhenEnterIsHeldOnTheButtonThatOpensIt(string browser)
    {
        var page = await OpenAsync(browser, "/dialog-held-enter");
        await Button(page, "Close trail").FocusAsync();

        await HoldEnterAsync(page);

        await Expect(page.Locator("output")).ToHaveTextAsync("asked");
        await Expect(Button(page, "Cancel")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("output")).ToHaveTextAsync("asked no");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Confirm_ShouldWaitForAnAnswer_WhenEnterIsHeldOnTheMenuItemThatOpensIt(string browser)
    {
        var page = await OpenAsync(browser, "/dialog-held-enter");
        await page.Tb().Menu("Trail").OpenAsync();

        await HoldEnterAsync(page);

        await Expect(page.Locator("output")).ToHaveTextAsync("asked");
        await Expect(Button(page, "Cancel")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldStayOpen_WhenEnterIsHeldOnTheButtonThatOpensIt(string browser)
    {
        var page = await OpenAsync(browser, "/dialog-held-enter");
        await Button(page, "Rename").FocusAsync();

        await HoldEnterAsync(page);

        await Expect(page.Locator("output")).ToHaveTextAsync("opened");
        Assert.True(await page.Tb().Dialog("Rename trail").IsOpenAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldStayOpen_WhenEnterIsHeldOnTheMenuItemThatOpensIt(string browser)
    {
        var page = await OpenAsync(browser, "/dialog-held-enter");
        await page.Tb().Menu("Trail").OpenAsync();
        await page.Keyboard.PressAsync("ArrowDown");

        await HoldEnterAsync(page);

        await Expect(page.Locator("output")).ToHaveTextAsync("opened");
        Assert.True(await page.Tb().Dialog("Rename trail").IsOpenAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldStayClosed_WhenEnterIsHeldOnTheButtonThatClosesIt(string browser)
    {
        var page = await OpenAsync(browser, "/dialog-held-enter");
        await Button(page, "Rename").ClickAsync();
        await Button(page, "Save").FocusAsync();

        await HoldEnterAsync(page);

        await Expect(page.Locator("output")).ToHaveTextAsync("opened saved");
        Assert.False(await page.Tb().Dialog("Rename trail").IsOpenAsync());
        await Expect(Button(page, "Rename")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popconfirm_ShouldWaitForAnAnswer_WhenEnterIsHeldOnItsButton(string browser)
    {
        var page = await OpenAsync(browser, "/dialog-held-enter");
        await Button(page, "Clear notes").FocusAsync();

        await HoldEnterAsync(page);

        await Expect(page.Locator("output")).ToHaveTextAsync("");
        await Expect(Button(page, "Cancel")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popconfirm_ShouldStayClosed_WhenEnterIsHeldOnItsConfirmButton(string browser)
    {
        var page = await OpenAsync(browser, "/dialog-held-enter");
        await Button(page, "Clear notes").ClickAsync();
        await Expect(Button(page, "Cancel")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");

        await HoldEnterAsync(page);

        await Expect(page.Locator("output")).ToHaveTextAsync("cleared");
        await Expect(Button(page, "Clear notes")).ToBeFocusedAsync();
        await Expect(Button(page, "Cancel")).ToBeHiddenAsync();
    }

    private static ILocator Button(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    // Each down of a key that's still down is a repeat, sent here after the shortest delay Windows has and then as often
    // as Windows sends them. The wait lets anything the last repeats started reach the page.
    private static async Task HoldEnterAsync(IPage page)
    {
        await page.Keyboard.DownAsync("Enter");
        await page.WaitForTimeoutAsync(250);
        for (var repeat = 0; repeat < 15; repeat++)
        {
            await page.Keyboard.DownAsync("Enter");
            await page.WaitForTimeoutAsync(33);
        }

        await page.Keyboard.UpAsync("Enter");
        await page.WaitForTimeoutAsync(300);
    }
}
