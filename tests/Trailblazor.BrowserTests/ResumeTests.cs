using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Once a circuit is gone, as after the computer has slept for a while, Blazor's reconnect dialog can resume the page on
// a new one. The components start again there, so the page must be free of all that the old ones set up.
public class ResumeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool NeedsTheServer => true;

    // A modal in the browser's top layer, one kept on the page layer, and an overlay, all closed with Escape.
    public static TheoryData<string, string, string> Layers => new(
        from browser in AllBrowsers.Names
        from layer in new[] { ("/hotkeys", "Open dialog"), ("/hotkeys", "Open page dialog"), ("/overlays", "Closable") }
        select (browser, layer.Item1, layer.Item2));

    [Theory, MemberData(nameof(Layers))]
    public async Task Layer_ShouldOpenAndCloseAgain_WhenThePageResumesWhileItIsOpen(string browser, string path,
        string opener)
    {
        var page = await OpenAsync(browser, path);
        var errors = ErrorsOf(page);
        var open = page.GetByRole(AriaRole.Button, new() { Name = opener, Exact = true });
        var layer = page.Locator("dialog:visible, .tb-overlay[data-ready]:visible");
        await open.ClickAsync();
        await Expect(layer).ToBeVisibleAsync();

        await ResumeAsync(page, open);

        await Expect(layer).ToHaveCountAsync(0);
        // Nothing is open, so only a layer left behind would answer.
        await page.Keyboard.PressAsync("Escape");
        await open.ClickAsync();
        await Expect(layer).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(layer).ToHaveCountAsync(0);
        await Expect(page.Locator("[inert]")).ToHaveCountAsync(0);
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldCloseOnce_WhenTheAppKeepsItOpenThroughTheResume(string browser)
    {
        var page = await OpenAsync(browser, "/resume");
        var errors = ErrorsOf(page);
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Notes" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Open" }).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();

        await ResumeAsync(page, dialog);

        await Expect(dialog).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("Escape");
        await page.GetByRole(AriaRole.Button, new() { Name = "Open" }).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    // A list is out of the page, and so no longer open, by the time its script is let go.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Dialog_ShouldStillCloseWithEscape_WhenThePageResumesWithACascaderOpen(string browser)
    {
        var page = await OpenAsync(browser, "/resume");
        var errors = ErrorsOf(page);
        var (dialog, choice) = (page.GetByRole(AriaRole.Dialog, new() { Name = "Notes" }),
            page.GetByRole(AriaRole.Option, new() { Name = "North ridge" }));
        await page.GetByRole(AriaRole.Button, new() { Name = "Show trailheads" }).ClickAsync();
        await Expect(choice).ToBeVisibleAsync();

        await ResumeAsync(page, choice);

        await page.GetByRole(AriaRole.Button, new() { Name = "Open", Exact = true }).ClickAsync();
        await Expect(dialog).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToHaveCountAsync(0);
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    // Chromium sends focusout as it removes the focused field, whose script then closes its list.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Autocomplete_ShouldSuggestAgain_WhenThePageResumesWhileTheUserTypes(string browser)
    {
        var page = await OpenAsync(browser, "/resume");
        var errors = ErrorsOf(page);
        var trail = page.GetByRole(AriaRole.Combobox, new() { Name = "Trail", Exact = true });
        var suggestion = page.GetByRole(AriaRole.Option, new() { Name = "Pine Hollow" });
        await Expect(trail).ToHaveAttributeAsync("data-ready", "");
        await trail.PressSequentiallyAsync("pine");
        await Expect(suggestion).ToBeVisibleAsync();

        await ResumeAsync(page, trail);

        await Expect(trail).ToHaveAttributeAsync("data-ready", "");
        await trail.PressSequentiallyAsync("pine");
        await Expect(suggestion).ToBeVisibleAsync();
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    public static MatrixTheoryData<string, string> Blocks => new(AllBrowsers.Names, ["Scope", "Overlay"]);

    // The static part of the page doesn't render again, so only a script can free it.
    [Theory, MemberData(nameof(Blocks))]
    public async Task Page_ShouldTakeInputAgain_WhenItResumesWhileAPartBlocksTheRest(string browser, string block)
    {
        var page = await OpenStaticAsync(browser, "/per-page-modes");
        await page.Tb().Hotkey("F8").PressAsync();
        await Expect(page.GetByTestId("server")).ToContainTextAsync("F8 pressed 1 times");
        await page.GetByRole(AriaRole.Button, new() { Name = $"{block} in the server part" }).ClickAsync();
        await Expect(page.Locator("[inert]")).Not.ToHaveCountAsync(0);

        await ResumeAsync(page, page.GetByTestId("server"));

        await Expect(page.Locator("[inert]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollLock_ShouldBeReleased_WhenThePageResumes(string browser)
    {
        var page = await OpenAsync(browser, "/browser");
        var errors = ErrorsOf(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Lock the page" }).ClickAsync();
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-tb-scroll-lock", "");

        await ResumeAsync(page, page.GetByTestId("result"));

        await Expect(page.Locator("html")).Not.ToHaveAttributeAsync("data-tb-scroll-lock", "");
        await page.SetViewportSizeAsync(700, 500);
        await Expect(page.GetByTestId("viewport-control")).ToHaveTextAsync("700x500");
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    // The part that runs in the browser keeps its state, and what its scripts set up, while the other starts again.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hotkey_ShouldFireOnceInEachPart_WhenThePageResumesWithOnePartInWebAssembly(string browser)
    {
        var page = await OpenStaticAsync(browser, "/per-page-modes");
        var errors = ErrorsOf(page);
        var (server, inBrowser) = (page.GetByTestId("server"), page.GetByTestId("browser"));
        await page.Tb().Hotkey("F8").PressAsync();
        await page.Tb().Hotkey("F9").PressAsync();
        await Expect(server).ToContainTextAsync("F8 pressed 1 times");
        await Expect(inBrowser).ToContainTextAsync("F9 pressed 1 times");

        await ResumeAsync(page, server);
        await page.SetViewportSizeAsync(700, 500);
        await page.Tb().Hotkey("F8").PressAsync();
        await page.Tb().Hotkey("F9").PressAsync();

        await Expect(server).ToHaveTextAsync("F8 pressed 1 times in a window 700 wide");
        await Expect(inBrowser).ToHaveTextAsync("F9 pressed 2 times in a window 700 wide");
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    // Resumes the page on a new circuit, and waits until the new circuit has replaced the element.
    private static async Task ResumeAsync(IPage page, ILocator element)
    {
        var old = await element.ElementHandleAsync();
        await page.EvaluateAsync("async () => { await Blazor.pauseCircuit(); await Blazor.resumeCircuit(); }");
        await page.WaitForFunctionAsync("old => !old.isConnected", old);
    }

    // What goes wrong in the page's scripts, such as a call the new circuit can't take. Blazor itself raises "Cannot
    // send data" for an answer to .NET still on its way as the circuit closes, so that one doesn't count.
    private static List<string> ErrorsOf(IPage page)
    {
        List<string> errors = [];
        void Add(string error)
        {
            if (!error.Contains("Cannot send data", StringComparison.Ordinal))
            {
                errors.Add(error);
            }
        }

        page.PageError += (_, error) => Add(error);
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                Add(message.Text);
            }
        };
        return errors;
    }
}
