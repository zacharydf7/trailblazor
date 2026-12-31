using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// A press blurs the field being edited, which can show or clear a message or end a grid row's edit, and so move the
// button. The button still gets the click.
public class MovedPressTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Press_ShouldSubmitTheForm_WhenTheBlurItCausesShowsAMessageAndASummary(string browser)
    {
        var page = await OpenAsync(browser, "/moved-press");
        await page.GetByLabel("Email").FillAsync("nobody");

        await PressAsync(page, "Send", () => Expect(page.Locator(".tb-validation-summary")).ToBeVisibleAsync());

        await Expect(page.GetByLabel("Sends")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Press_ShouldSubmitTheForm_WhenTheBlurItCausesClearsAMessage(string browser)
    {
        var page = await OpenAsync(browser, "/moved-press");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        var message = page.Locator("[data-part=error]");
        await Expect(message).ToBeVisibleAsync();
        await page.GetByLabel("Name").FillAsync("Ada");

        await PressAsync(page, "Save", () => Expect(message).ToHaveCountAsync(0));

        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Press_ShouldClickAButtonBelowAGrid_WhenTheBlurItCausesEndsARowsEdit(string browser)
    {
        var page = await OpenAsync(browser, "/moved-press");
        await page.Tb().Grid("Hikes").EditRowAsync("Pine");

        await PressAsync(page, "Count",
            () => Expect(page.Locator("tr[data-key=Pine] [data-part=editor]")).ToHaveCountAsync(0));

        await Expect(page.GetByLabel("Counted")).ToHaveTextAsync("1");
    }

    // WebAssembly renders as the tap's blur is handled, before the tap's click target is chosen.
    [Theory, InlineData("Name", "Ada", "Save", "Saves"), InlineData("Email", "nobody", "Send", "Sends")]
    public async Task Tap_ShouldSubmitTheForm_WhenTheBlurItCausesClearsOrShowsAMessageInWebAssembly(string field,
        string text, string button, string counter)
    {
        var page = await OpenAsync("chromium", "/moved-press?mode=webassembly", new() { HasTouch = true });
        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-renderer", "WebAssembly");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).TapAsync();
        await Expect(page.Locator("[data-part=error]")).ToBeVisibleAsync();
        await page.GetByLabel(field).FillAsync(text);

        await page.GetByRole(AriaRole.Button, new() { Name = button }).TapAsync();

        await Expect(page.GetByLabel(counter)).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Press_ShouldNotSubmitTheForm_WhenThePointerIsDraggedOffTheButton(string browser)
    {
        var page = await OpenAsync(browser, "/moved-press");
        await page.GetByLabel("Email").FillAsync("nobody");

        await PressAsync(page, "Send", () => Expect(page.Locator(".tb-validation-summary")).ToBeVisibleAsync(),
            dragged: true);
        await page.GetByRole(AriaRole.Button, new() { Name = "Count" }).ClickAsync();

        await Expect(page.GetByLabel("Counted")).ToHaveTextAsync("1");
        await Expect(page.GetByLabel("Sends")).ToHaveTextAsync("0");
    }

    // Presses near the button's bottom edge, where even a small move up takes the button out from under the pointer.
    // The pointer then drifts a little, as a hand's does, or is dragged off the button.
    private static async Task PressAsync(IPage page, string button, Func<Task> whilePressed, bool dragged = false)
    {
        var pressed = page.GetByRole(AriaRole.Button, new() { Name = button });
        var box = (await pressed.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height - 2);
        await page.Mouse.DownAsync();
        await whilePressed();
        Assert.NotEqual(box.Y, (await pressed.BoundingBoxAsync())!.Y);
        await page.Mouse.MoveAsync(dragged ? box.X + box.Width + 20 : box.X + box.Width / 2 + 8,
            box.Y + box.Height - 2);
        await page.Mouse.UpAsync();
    }
}
