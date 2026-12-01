using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The test host again, on a port of its own, with TelemetrySettings.TimeInteractions on for its server's pages.
public sealed class InteractionTimingHost : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;

    public Uri BaseAddress { get; private set; } = null!;

    public ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.UseUrls("http://127.0.0.1:0")
            .UseSetting("TimeInteractions", "true"));
        _factory.UseKestrel();
        _factory.StartServer();
        BaseAddress = _factory.ClientOptions.BaseAddress;
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }
}

// Only a browser paints, so only a real page can time a click from the click to the paint after its answer.
public sealed class InteractionTimingTests(BrowserFixture fixture, InteractionTimingHost host) : BrowserTest(fixture),
    IClassFixture<InteractionTimingHost>
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldRecordEachClicksTimeOnTheServer_WhenTimingIsOn(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);
        var save = page.Tb().Button("Save");

        await save.ClickAsync();
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await save.Element.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("2");
        await FlushAsync(page);

        var times = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(times).ToHaveTextAsync([new Regex("^save-draft TbButton click pointer server "),
            new Regex("^save-draft TbButton click keyboard server ")]);
        Assert.All(await times.AllTextContentsAsync(), time => Assert.InRange(Seconds(time), 0.001, 5));
    }

    // The menu closes in the browser at once, and a busy button shows its spinner, before the app answers.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldTimeTheClickUntilTheAppAnswers_WhenItsHandlerTakesAWhile(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);

        await page.Tb().Button("Save slowly").ClickAsync();
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync(new Regex("^slow-save TbButton click pointer server "));
        Assert.InRange(Seconds((await time.TextContentAsync())!), 0.3, 10);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MenuItem_ShouldTimeTheClickUntilTheAppAnswers_WhenItsHandlerTakesAWhile(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);

        await page.Tb().Menu("Actions").ChooseAsync("Archive");
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync(new Regex("^slow-archive TbMenuItem click pointer server "));
        Assert.InRange(Seconds((await time.TextContentAsync())!), 1, 10);
    }

    // The second click is ignored while the first runs, yet its render is the first the button's counter shows.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldTimeOnlyTheFirstClickToItsAnswer_WhenClickedAgainWhileBusy(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);
        var button = page.Tb().Button("Save slowly").Element;

        await button.DblClickAsync();
        await Expect(button).ToHaveAttributeAsync("data-clicks", "2");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync([new Regex("^slow-save TbButton click pointer server ")]);
        Assert.InRange(Seconds((await time.TextContentAsync())!), 0.3, 10);
    }

    // The button's off while its handler runs, so the second click has no mark, yet its press counts in data-clicks.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldTimeTheFirstClickToItsAnswer_WhenClickedAgainWhileItsOffWithAReason(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);
        var button = page.Tb().Button("Save once").Element;

        await button.ClickAsync();
        await Expect(button).ToHaveAttributeAsync("aria-disabled", "true");
        await button.ClickAsync(new() { Force = true });
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await Expect(button).ToHaveAttributeAsync("data-clicks", "2");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync([new Regex("^save-once TbButton click pointer server ")]);
        Assert.InRange(Seconds((await time.TextContentAsync())!), 0.3, 10);
    }

    // Archive takes a second, so the quick item's answer comes first, and the menu counts both items' answers.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MenuItem_ShouldTimeTheSlowChoiceToItsAnswer_WhenAQuickOneIsChosenWhileItRuns(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);
        var menu = page.Tb().Menu("Actions");

        await menu.OpenAsync();
        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Archive" }).ClickAsync();
        await menu.ChooseAsync("Note");
        await Expect(page.GetByRole(AriaRole.Menu, new() { IncludeHidden = true }))
            .ToHaveAttributeAsync("data-commits", "2");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync([new Regex("^slow-archive TbMenuItem click pointer server ")]);
        Assert.InRange(Seconds((await time.TextContentAsync())!), 1, 10);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldRecordItsClicksTimeInWebAssembly_WhenTimingIsOn(string browser)
    {
        Assert.SkipWhen(Popped, "A click in the panel's own window reaches the page only as a copy, which isn't timed");
        var page = await OpenAsync(browser, "/interaction-timing?mode=webassembly&timing=on");
        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-renderer", "WebAssembly");

        await page.Tb().Button("Save").ClickAsync();
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync(new Regex("^save-draft TbButton click pointer webassembly "));
        Assert.InRange(Seconds((await time.TextContentAsync())!), 0.001, 5);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldRecordNoTime_WhenItHasNoTelemetryName(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);

        // The labeled click afterward shows that the batch went through without the unlabeled one.
        await page.Tb().Button("Publish").ClickAsync();
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await page.Tb().Button("Save").ClickAsync();
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("2");
        await FlushAsync(page);

        await Expect(page.GetByLabel("Click times").GetByRole(AriaRole.Listitem))
            .ToHaveTextAsync([new Regex("^save-draft ")]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Page_ShouldLoadNoScriptAndRecordNothing_WhenTimingIsOff(string browser)
    {
        var page = await OpenAsync(browser, "/interaction-timing");

        await page.Tb().Button("Save").ClickAsync();
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await FlushAsync(page);

        Assert.Equal(0, await page.Locator("[data-tb-telemetry]").CountAsync());
        Assert.False(await page.EvaluateAsync<bool>("() => performance.getEntriesByType('resource')"
            + ".some(entry => entry.name.includes('interaction-timing'))"));
        await Expect(page.GetByLabel("Click times").GetByRole(AriaRole.Listitem)).ToHaveCountAsync(0);
    }

    private async Task<IPage> OpenTimedAsync(IBrowserContext context)
    {
        var page = await context.NewPageAsync();
        await page.GotoAsync(new Uri(host.BaseAddress, "/interaction-timing").ToString());
        await page.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        return page;
    }

    // The script sends what it has when the page is hidden, as when the user switches tabs; a frame and a task first
    // let it time the last click.
    private static Task FlushAsync(IPage page) => page.EvaluateAsync("""
        () => new Promise(resolve => requestAnimationFrame(() => setTimeout(() => {
            Object.defineProperty(document, 'visibilityState', { value: 'hidden', configurable: true });
            document.dispatchEvent(new Event('visibilitychange'));
            delete document.visibilityState;
            resolve();
        })))
        """);

    private static double Seconds(string time) => double.Parse(time.Split(' ')[^1], CultureInfo.InvariantCulture);
}
