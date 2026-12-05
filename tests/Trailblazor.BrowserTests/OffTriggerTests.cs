namespace Trailblazor.BrowserTests;

public class OffTriggerTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Button(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private static ILocator OpenPanels(IPage page) => page.Locator(":popover-open");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Popover_ShouldStayClosed_WhenTheMouseRestsOnACustomTriggerThatIsOff(string browser)
    {
        var page = await OpenAsync(browser, "/off-triggers");

        foreach (var name in new[] { "Profile", "Details" })
        {
            var trigger = Button(page, name);
            await Expect(trigger).ToHaveAttributeAsync("aria-disabled", "true");
            await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
            await trigger.HoverAsync(new() { Force = true });
            await page.WaitForTimeoutAsync(800);
        }

        await Expect(OpenPanels(page)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldStayClosed_WhenAnArrowIsPressedOnACustomTriggerThatIsOff(string browser)
    {
        var page = await OpenAsync(browser, "/off-triggers");

        foreach (var name in new[] { "Export", "More" })
        {
            var trigger = Button(page, name);
            await Expect(trigger).ToHaveAttributeAsync("aria-disabled", "true");
            await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
            await trigger.FocusAsync();
            await page.Keyboard.PressAsync("ArrowDown");
            await page.Keyboard.PressAsync("ArrowUp");
        }

        // The script opens a menu itself, with no server round trip, so two frames after the keys are enough for
        // one to show.
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        await Expect(OpenPanels(page)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldStayClosedAndSayWhy_WhenItsBuiltInTriggerIsOffWithAReason(string browser)
    {
        var page = await OpenAsync(browser, "/off-triggers");
        var trigger = Button(page, "Tools");
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");

        await trigger.ClickAsync(new() { Force = true });
        // WebKit doesn't focus a button that's clicked.
        await trigger.FocusAsync();
        foreach (var key in new[] { "Enter", " ", "ArrowDown" })
        {
            await page.Keyboard.PressAsync(key);
        }

        await Expect(trigger).ToBeFocusedAsync();
        await Expect(trigger).ToHaveAccessibleDescriptionAsync("Sign in to use the tools.");
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        // The reason's tooltip may show, so only the menu is checked.
        await Expect(page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
    }
}
