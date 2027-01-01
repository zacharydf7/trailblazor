using Trailblazor.Testing.Playwright;
using Trailblazor.Docs.Examples;

namespace Trailblazor.BrowserTests;

public class ReadyMarkTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    public static TheoryData<string> MarkedExamples =>
        new(ExampleCatalog.All.Where(example => example.Ready is not null).Select(example => example.Name));

    // The marks come from the scripts and the server, not the engine, so chromium alone checks them.
    [Theory, MemberData(nameof(MarkedExamples))]
    public async Task Example_ShouldMarkItsReadyElement_WhenTheExampleIsInteractive(string name)
    {
        var ready = ExampleCatalog.Find(name)!.Ready!;
        var page = await OpenAsync("chromium", $"/examples/{name}");
        var marked = page.Locator($"{ready.Selector}[data-ready]");
        if (ready.OpenedBy is { } opener)
        {
            // The mark is looked for on what the opener brings, so what is there already is set aside: a page can
            // hold another such element that is marked from the start.
            await page.Locator(ready.Selector).EvaluateAllAsync<int>(
                "elements => elements.map(element => element.dataset.thereBefore = '').length");
            await ExampleTargetTests.Find(page, opener).ClickAsync();
            marked = page.Locator($"{ready.Selector}[data-ready]:not([data-there-before])");
        }

        await Expect(marked.First).ToBeAttachedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Ready_ShouldStartATriggerThatWaitsForItsFirstUse_WhenTheTestActsOnItItself(string browser)
    {
        var page = await OpenAsync(browser, "/select-on-use");
        var trail = page.GetByRole(AriaRole.Combobox, new() { Name = "Trail" });
        await Expect(trail).ToHaveAttributeAsync("data-attach-on-use", "");

        await page.Tb().ReadyAsync(trail);

        Assert.Equal("", await trail.GetAttributeAsync("data-ready"));
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(trail).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Ready_ShouldWaitForATriggerToShow_WhenItsPanelIsStillHidden(string browser)
    {
        var page = await OpenAsync(browser, "/select-on-use");
        var trail = page.Locator("[role=combobox]");
        await Expect(trail).ToHaveAttributeAsync("data-attach-on-use", "");
        await trail.EvaluateAsync("trigger => trigger.closest('[data-commits]').hidden = true");

        var ready = page.Tb().ReadyAsync(trail);
        await page.WaitForTimeoutAsync(300);
        await trail.EvaluateAsync("trigger => trigger.closest('[data-commits]').hidden = false");
        await ready;

        await Expect(trail).ToHaveAttributeAsync("data-ready", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Ready_ShouldNameTheElementsInsideAndAroundWithTheMark_WhenGivenOneWithoutIt(string browser)
    {
        var page = await OpenAsync(browser, "/accordion");
        var menu = page.GetByRole(AriaRole.Button, new() { Name = "Care options" });
        await page.Tb().ReadyAsync(menu);
        await page.Tb().ReadyAsync(page.Locator(".tb-accordion").First);
        page.SetDefaultTimeout(500);
        async Task<string> ErrorAsync(ILocator given) =>
            (await Assert.ThrowsAsync<TimeoutException>(() => page.Tb().ReadyAsync(given))).Message;

        Assert.EndsWith("The element given never gets data-ready, but button.tb-button inside it does, and "
            + "div.tb-accordion around it does. Give the element of the component to wait for.",
            await ErrorAsync(menu.Locator("xpath=..")));
        Assert.EndsWith("but div.tb-accordion around it does. Give the element of the component to wait for.",
            await ErrorAsync(page.GetByText("Washing content")));
        Assert.DoesNotContain("never gets", await ErrorAsync(page.GetByText("No such text")));
    }

    public static TheoryData<string> MarkedOpeners => new(ExampleCatalog.All
        .Where(example => example.Target is { OpenerGetsReady: true }).Select(example => example.Name));

    [Theory, MemberData(nameof(MarkedOpeners))]
    public async Task Example_ShouldMarkItsOpener_WhenThePagesStepsWaitForIt(string name)
    {
        var page = await OpenAsync("chromium", $"/examples/{name}");
        var opener = ExampleTargetTests.Find(page, ExampleCatalog.Find(name)!.Target!.OpenedBy!);

        await page.Tb().ReadyAsync(opener);

        await Expect(opener).ToHaveAttributeAsync("data-ready", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Ready_ShouldTakeAnyValueOfTheMark_WhenAHotkeysMarkHoldsItsKeys(string browser)
    {
        var page = await OpenAsync(browser, "/examples/hotkeys");

        await page.Tb().ReadyAsync(page.Tb().Hotkey("Alt+Shift+S").Element);
        await page.Keyboard.PressAsync("Alt+Shift+S");

        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Last shortcut" })).ToHaveTextAsync("Saved");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Interactive_ShouldReturnOnceThePageHandlesEvents_WhenTheHostsStartInteractively(string browser)
    {
        // Opened without waiting for the layout's own mark, so only the helper's wait stands between load and click.
        var page = await OpenStaticAsync(browser, "/examples/dialog");

        await page.Tb().InteractiveAsync();

        Assert.Equal(1, await page.Locator("[data-tb-interactive]").CountAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Delete report" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alertdialog, new() { Name = "Delete report?" })).ToBeVisibleAsync();
    }
}
