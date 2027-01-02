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
    // The drag test holds the mouse button, so it opens its page in a Firefox of its own.
    protected override bool HoldsTheMouse => true;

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
        await Expect(save.Element).ToHaveAttributeAsync("data-clicks", "2");
        await FlushAsync(page);

        var times = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(times).ToHaveTextAsync([new Regex("^save-draft TbButton click pointer server "),
            new Regex("^save-draft TbButton click keyboard server ")]);
        Assert.All(await times.AllTextContentsAsync(), time => Assert.InRange(Seconds(time), 0.001, 5));
    }

    // The library sends the click on to the button, as when the press makes a field's message show above it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldTimeTheClick_WhenThePressMovesTheButton(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);

        var save = page.Tb().Button("Save").Element;

        await save.HoverAsync();
        await page.Mouse.DownAsync();
        await page.EvaluateAsync("() => { document.body.style.paddingTop = '200px'; }");
        await page.Mouse.UpAsync();
        await Expect(save).ToHaveAttributeAsync("data-clicks", "1");
        await FlushAsync(page);

        await Expect(page.GetByLabel("Click times").GetByRole(AriaRole.Listitem))
            .ToHaveTextAsync([new Regex("^save-draft TbButton click pointer server ")]);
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
        var page = await OpenTimedAsync(context, "?hold=true");
        var button = page.Tb().Button("Save once").Element;

        await button.ClickAsync();
        await Expect(button).ToHaveAttributeAsync("aria-disabled", "true");
        await button.ClickAsync(new() { Force = true });
        await page.GetByRole(AriaRole.Button, new() { Name = "Finish saving" }).ClickAsync();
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
        var page = await OpenTimedAsync(context, "?hold=true");
        var menu = page.Tb().Menu("Actions");

        await menu.OpenAsync();
        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Archive" }).ClickAsync();
        await menu.ChooseAsync("Note");
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Actions", IncludeHidden = true }))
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

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldTimeTheClickUntilTheAppAnswers_WhenItsHandlerTakesAWhile(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);

        await page.Tb().Tabs("Sections").SelectAsync("Billing");
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync(new Regex("^billing-tab TbTab click pointer server "));
        Assert.InRange(Seconds((await time.TextContentAsync())!), 0.3, 10);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldRecordNoTime_WhenItHasNoTelemetryName(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);
        var tabs = page.Tb().Tabs("Sections");

        // Overview is selected already, so the labeled tab is chosen first and the unlabeled one after it.
        await tabs.SelectAsync("Billing");
        await tabs.SelectAsync("Overview");
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("2");
        await FlushAsync(page);

        await Expect(page.GetByLabel("Click times").GetByRole(AriaRole.Listitem))
            .ToHaveTextAsync([new Regex("^billing-tab ")]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Chip_ShouldTimeTheClickUntilTheAppAnswers_WhenItsHandlerTakesAWhile(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);

        await page.Tb().Chip("Open trails").ClickAsync();
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync(new Regex("^filter-open TbChip click pointer server "));
        Assert.InRange(Seconds((await time.TextContentAsync())!), 0.3, 10);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Chip_ShouldRecordNoTime_WhenItHasNoTelemetryName(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);

        await page.Tb().Chip("Closed trails").ClickAsync();
        await page.Tb().Chip("Open trails").ClickAsync();
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("2");
        await FlushAsync(page);

        await Expect(page.GetByLabel("Click times").GetByRole(AriaRole.Listitem))
            .ToHaveTextAsync([new Regex("^filter-open ")]);
    }

    // The arrow key chooses the option by clicking it from the list box's script, so the time starts at the key.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldTimeTheArrowKeysChoiceUntilTheAppAnswers_WhenItsHandlerTakesAWhile(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);
        var list = page.GetByRole(AriaRole.Listbox, new() { Name = "Trail" });
        // The script handles the keys once it has attached.
        await Expect(list).ToHaveAttributeAsync("data-ready", "");

        await list.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(page.Locator(".tb-field", new() { Has = list })).ToHaveAttributeAsync("data-commits", "1");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync(new Regex("^trail-list TbListBox click keyboard server "));
        Assert.InRange(Seconds((await time.TextContentAsync())!), 0.3, 10);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldRecordNoTime_WhenItHasNoTelemetryName(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);

        await page.GetByRole(AriaRole.Option, new() { Name = "South" }).ClickAsync();
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await page.GetByRole(AriaRole.Option, new() { Name = "Creek path" }).ClickAsync();
        var list = page.GetByRole(AriaRole.Listbox, new() { Name = "Trail" });
        await Expect(page.Locator(".tb-field", new() { Has = list })).ToHaveAttributeAsync("data-commits", "1");
        await FlushAsync(page);

        await Expect(page.GetByLabel("Click times").GetByRole(AriaRole.Listitem))
            .ToHaveTextAsync([new Regex("^trail-list TbListBox click pointer ")]);
    }

    // Each repeat of the held key chooses the next option, so a time for the first would last as long as the hold. The
    // labeled click afterward shows that the batch went through without one.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldRecordNoTime_WhenTheArrowKeyIsHeldDown(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);
        var list = page.GetByRole(AriaRole.Listbox, new() { Name = "Trail" });
        await Expect(list).ToHaveAttributeAsync("data-ready", "");

        await list.FocusAsync();
        // Playwright sends a key pressed again before it's let go as a repeat.
        for (var press = 0; press < 3; press++)
        {
            await page.Keyboard.DownAsync("ArrowDown");
        }

        await page.Keyboard.UpAsync("ArrowDown");
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("3");
        await page.Tb().Button("Save").ClickAsync();
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("4");
        await FlushAsync(page);

        await Expect(page.GetByLabel("Click times").GetByRole(AriaRole.Listitem))
            .ToHaveTextAsync([new Regex("^save-draft ")]);
    }

    // The click that ends a drag never reaches the app, so it mustn't hold the next click on the same tab. The page
    // runs in WebAssembly, since only the base class's pages get a Firefox of their own.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldTimeTheNextClick_WhenADragEndedOverTheSameTab(string browser)
    {
        Assert.SkipWhen(Popped, "A click in the panel's own window reaches the page only as a copy, which isn't timed");
        var page = await OpenAsync(browser, "/interaction-timing?mode=webassembly&timing=on");
        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-renderer", "WebAssembly");
        var stages = page.GetByRole(AriaRole.Tablist, new() { Name = "Stages" });
        await Expect(stages).ToHaveAttributeAsync("data-ready", "");
        var draft = stages.GetByRole(AriaRole.Tab, new() { Name = "Draft" });
        var box = (await draft.BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2 + 8, new() { Steps = 2 });
        await page.Mouse.MoveAsync(box.X + box.Width * 0.6f, box.Y + box.Height / 2, new() { Steps = 10 });
        await Expect(draft).ToHaveAttributeAsync("data-dragging", "");
        await page.Mouse.UpAsync();
        await Expect(draft).ToHaveAttributeAsync("data-clicks", "0");
        await page.Tb().Tabs("Stages").SelectAsync("Draft");
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("1");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync([new Regex("^draft-stage TbTab click pointer webassembly ")]);
        Assert.InRange(Seconds((await time.TextContentAsync())!), 0.3, 10);
    }

    // The drag starts while the first click's second-long handler runs, so its click comes while the first waits.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldTimeBothClicks_WhenADragEndsOverTheSameTabWhileItsFirstClickRuns(string browser)
    {
        Assert.SkipWhen(Popped, "A click in the panel's own window reaches the page only as a copy, which isn't timed");
        var page = await OpenAsync(browser, "/interaction-timing?mode=webassembly&timing=on");
        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-renderer", "WebAssembly");
        var stages = page.GetByRole(AriaRole.Tablist, new() { Name = "Stages" });
        await Expect(stages).ToHaveAttributeAsync("data-ready", "");
        var draft = stages.GetByRole(AriaRole.Tab, new() { Name = "Draft" });
        var box = (await draft.BoundingBoxAsync())!;

        await page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2 + 8, new() { Steps = 2 });
        await page.Mouse.MoveAsync(box.X + box.Width * 0.6f, box.Y + box.Height / 2, new() { Steps = 10 });
        await Expect(draft).ToHaveAttributeAsync("data-dragging", "");
        await page.Mouse.UpAsync();
        Assert.Equal("0", await page.GetByLabel("Saves").TextContentAsync());
        await Expect(draft).ToHaveAttributeAsync("data-clicks", "1");
        await page.Tb().Tabs("Stages").SelectAsync("Draft");
        await Expect(page.GetByLabel("Saves")).ToHaveTextAsync("2");
        await FlushAsync(page);

        var times = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(times).ToHaveTextAsync([new Regex("^draft-stage TbTab click pointer webassembly "),
            new Regex("^draft-stage TbTab click pointer webassembly ")]);
        Assert.All(await times.AllTextContentsAsync(), time => Assert.InRange(Seconds(time), 1, 10));
    }

    // Space follows a link only by a click the menu's script makes, so the time starts at the key.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MenuItem_ShouldTimeTheChoiceFromTheKey_WhenALinkItemIsChosenWithSpace(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);
        var item = page.GetByRole(AriaRole.Menuitem, new() { Name = "Read the notes" });

        await page.GetByRole(AriaRole.Button, new() { Name = "Links" }).ClickAsync();
        await Expect(item).ToBeFocusedAsync();
        await page.Keyboard.PressAsync(" ");
        await Expect(page.GetByRole(AriaRole.Menu, new() { Name = "Links", IncludeHidden = true }))
            .ToHaveAttributeAsync("data-commits", "1");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync(new Regex("^notes-link TbMenuItem click keyboard server "));
        Assert.InRange(Seconds((await time.TextContentAsync())!), 0.3, 10);
    }

    // The key tip clicks the button from the ribbon's script, so the time starts at the key.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RibbonButton_ShouldTimeTheChoiceFromTheKey_WhenChosenByItsKeyTip(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await OpenTimedAsync(context);
        var ribbon = page.Locator(".tb-ribbon");
        await Expect(ribbon).ToHaveAttributeAsync("data-ready", "");
        await Expect(page.GetByRole(AriaRole.Toolbar, new() { Name = "Home" })).ToHaveAttributeAsync("data-ready", "");

        await page.Keyboard.PressAsync("Alt");
        await Expect(ribbon).ToHaveAttributeAsync("data-key-tips", "tabs");
        await page.Keyboard.PressAsync("h");
        await Expect(page.Locator("[data-key-tip-shown][data-key-tip=N]")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("n");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "New entry" }))
            .ToHaveAttributeAsync("data-clicks", "1");
        await FlushAsync(page);

        var time = page.GetByLabel("Click times").GetByRole(AriaRole.Listitem);
        await Expect(time).ToHaveTextAsync(new Regex(@"^new-entry \S+ click keyboard server "));
        Assert.InRange(Seconds((await time.TextContentAsync())!), 0.3, 10);
    }

    private async Task<IPage> OpenTimedAsync(IBrowserContext context, string query = "")
    {
        var page = await context.NewPageAsync();
        await page.GotoAsync(new Uri(host.BaseAddress, "/interaction-timing" + query).ToString());
        await page.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        return page;
    }

    // The script sends what it has when the page is hidden, as when the user switches tabs; a frame and a task first
    // let it time the last click. Wait for that click's counter first, as the kit's helpers do: "Saves" can change
    // a render earlier, and a click whose counter changes after the hide isn't timed.
    internal static Task FlushAsync(IPage page) => page.EvaluateAsync("""
        () => new Promise(resolve => requestAnimationFrame(() => setTimeout(() => {
            Object.defineProperty(document, 'visibilityState', { value: 'hidden', configurable: true });
            document.dispatchEvent(new Event('visibilitychange'));
            delete document.visibilityState;
            resolve();
        })))
        """);

    private static double Seconds(string time) => double.Parse(time.Split(' ')[^1], CultureInfo.InvariantCulture);
}
