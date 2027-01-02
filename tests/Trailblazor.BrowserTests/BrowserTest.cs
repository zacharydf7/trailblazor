using System.Globalization;
using System.Text.RegularExpressions;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public abstract partial class BrowserTest(BrowserFixture fixture) : IAsyncDisposable
{
    private readonly List<IBrowserContext> _contexts = [];
    private IBrowser? _alone;

    protected BrowserFixture Fixture { get; } = fixture;

    // While one of Firefox's pages holds a mouse button down, clicks and moves meant for its other pages go astray, and
    // theirs reach it. A class with a test that holds one, itself or through one of the testing library's drags, says
    // so here, and each of its tests has a Firefox to itself while it runs. MouseHoldTests fails for a class that
    // should and doesn't.
    protected virtual bool HoldsTheMouse => false;

    // A class that drops, slows or watches the circuit says so here, and its pages run on the server in every render
    // mode.
    protected virtual bool NeedsTheServer => false;

    // Runs before a page opens anything, for a test class that sets up every page the same way.
    protected virtual Task PreparePageAsync(IPage page) => Task.CompletedTask;

    // TRAILBLAZOR_POPPED=1 runs a page's tests against the page inside a dock panel that shows in a browser window of
    // its own, which is where a script that assumes one window gives itself away. A test that can't run there says
    // why with Assert.SkipWhen(Popped, ...).
    protected static bool Popped { get; } = Environment.GetEnvironmentVariable("TRAILBLAZOR_POPPED") == "1";

    // TRAILBLAZOR_CSP=strict has the host send a strict Content Security Policy, and in Chromium a test fails when the
    // library's scripts cause a violation in any of its pages or the windows they open. Fixtures, examples and tests
    // may use inline handlers and styles of their own, and a contract test checks that the components' markup has none.
    protected static bool StrictPolicy { get; } = Environment.GetEnvironmentVariable("TRAILBLAZOR_CSP") == "strict";

    // A text field on macOS takes Command and the arrow keys to the start or end of its line, and ignores Home and End.
    protected static string LineStart { get; } = OperatingSystem.IsMacOS() ? "Meta+ArrowLeft" : "Home";

    protected static string LineEnd { get; } = OperatingSystem.IsMacOS() ? "Meta+ArrowRight" : "End";

    // In Playwright's WebKit on macOS, one undo takes back everything typed or put in since the page opened.
    protected static bool UndoesEverythingAtOnce(string browser) => browser == "webkit" && OperatingSystem.IsMacOS();

    // Why a test skips itself under the strict policy.
    protected const string UsesInlineContent =
        "It adds an inline style or handler of its own, which the strict Content Security Policy refuses.";

    private readonly List<string> _violations = [];
    private readonly List<string> _issues = [];
    private readonly List<Task> _watches = [];

    // Why a test skips itself there.
    protected const string LeavesThePage = "It follows a link or reloads, which takes the panel's window away.";
    protected const string AtThePagesTopEdge =
        "What it looks at sits at the page's top edge, where the panel's window has its Return bar.";
    protected const string TheFocusFallsToThePanel =
        "It waits for the focus to fall to the page, and in the panel's window it falls to the panel.";
    protected const string ScrollsThePage = "It scrolls the page, and in the panel's window the panel is what scrolls.";
    protected const string PatchesTheWindow =
        "It changes a built-in of the window it is given, and the panel's elements keep the page's.";
    protected const string ChangesThePagesMain =
        "It changes the page's main element, which the panel's window doesn't have.";
    protected const string ScansAnElement =
        "axe narrows a scan to an element only from the window it runs in, and the page made the panel's elements.";
    protected const string ThePageFailsToRender = "The page fails to render on purpose, so it has no panel to open.";
    protected const string WarnsInThePagesConsole =
        "The library's scripts warn in the page's console, not the panel's window's.";
    protected const string AddsToThePagesBody =
        "The page's own script adds its popup to the page's body, which the panel's window doesn't show.";
    protected const string OpensAModalAsItLoads =
        "The page opens a modal dialog as it loads, which leaves the panel inert before it has a window of its own.";

    protected const string TabHasNowhereToGo = "Headless Firefox keeps focus on the last control when Tab has nowhere "
        + "to go, where a browser with a toolbar moves it to the toolbar.";

    // Waits until the window has closed, which it may have done already.
    protected static async Task ClosedAsync(IPage window)
    {
        for (var tries = 0; !window.IsClosed && tries < 100; tries++)
        {
            await Task.Delay(50);
        }

        Assert.True(window.IsClosed);
    }

    // Waits until the element is its own page's focused one. With more than one window open, which of them a test
    // browser counts as the active one varies, and Playwright's own focus check also needs the element's window to be
    // the active one.
    protected static async Task FocusedAsync(ILocator element) => await element.Page.WaitForFunctionAsync(
        "element => document.activeElement === element", await element.ElementHandleAsync());

    protected async Task<IPage> OpenAsync(string browser, string path, BrowserNewContextOptions? options = null)
    {
        if (Popped)
        {
            return (await OpenPoppedAsync(browser, path, options)).Window;
        }

        var page = await OpenStaticAsync(browser, path, options);
        await page.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        return page;
    }

    // Opens the page in a dock panel's own browser window, and gives the page that holds the dock too.
    protected async Task<(IPage Host, IPage Window)> OpenPoppedAsync(string browser, string path,
        BrowserNewContextOptions? options = null)
    {
        var host = await OpenStaticAsync(browser, $"/popped{path}", options);
        await host.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        var window = (await host.Tb().Dock("Popped host").PopOutAsync("Qz")).Page;
        var size = options?.ViewportSize ?? new() { Width = 1280, Height = 720 };
        await window.SetViewportSizeAsync(size.Width, size.Height);
        return (host, window);
    }

    // Opens an interactive page with the script matching the glob, such as "**/menu.*js", held back until the returned
    // source is set, so a test can act before the component's script has attached.
    protected async Task<(IPage Page, TaskCompletionSource Script)> OpenWithAScriptHeldAsync(string browser,
        string path, string script)
    {
        var (page, held) = await OpenWithRequestsHeldAsync(browser, path, script);
        // A click before this is lost anyway, when the interactive render replaces the prerendered page.
        await page.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        return (page, held);
    }

    // Clicks the trigger and keeps the page busy, so the Tab sent meanwhile waits and can come before the popup's
    // toggle event. The message, which arrives while the page is busy, keeps the Tab from coming before the click.
    protected static async Task TabAsItOpensAsync(IPage page, ILocator trigger)
    {
        await page.RunAndWaitForConsoleMessageAsync(() => trigger.EvaluateAsync("""
            trigger => {
                setTimeout(() => {
                    trigger.click();
                    console.log('clicked');
                    const until = performance.now() + 500;
                    while (performance.now() < until) { }
                });
            }
            """), new() { Predicate = message => message.Text == "clicked" });
        await page.Keyboard.PressAsync("Tab");
    }

    // Opens a page with its interactive session held back until the returned source is set, so a test can act before
    // the session's components first render.
    protected Task<(IPage Page, TaskCompletionSource Session)> OpenWithTheSessionHeldAsync(string browser,
        string path) => OpenWithRequestsHeldAsync(browser, path, "**/_blazor/negotiate**");

    private async Task<(IPage Page, TaskCompletionSource Held)> OpenWithRequestsHeldAsync(string browser, string path,
        string requests)
    {
        var held = new TaskCompletionSource();
        var page = await OpenStaticAsync(browser, "about:blank");
        await page.RouteAsync(requests, async route =>
        {
            await held.Task;
            await route.ContinueAsync();
        });
        await page.GotoAsync(HostAddress(path).ToString());
        return (page, held);
    }

    // Opens a page under a new run id, so a count the page keeps by run is this test's alone, holds it before it
    // turns interactive, and from when its prerendered content shows, notes in window.sawLoading whether a loading row
    // ever shows.
    protected async Task<(IPage Page, TaskCompletionSource Held)> OpenPrerenderedAsync(string browser, string path,
        string query, Func<IPage, ILocator> prerendered)
    {
        var (page, held) = await OpenHeldAsync(browser, path);
        await page.GotoAsync(new Uri(new Uri(page.Url), $"{path}?run={Guid.NewGuid():N}&{query}").ToString(),
            new() { WaitUntil = WaitUntilState.Commit });
        await Expect(prerendered(page)).ToBeVisibleAsync();
        await page.EvaluateAsync("""
            () => {
                window.sawLoading = false;
                new MutationObserver(() => window.sawLoading ||= document.querySelector('[data-part=loading]') !== null)
                    .observe(document.documentElement, { childList: true, subtree: true });
            }
            """);
        return (page, held);
    }

    // Such a page shows the count it had when it last drew, so the count is read once a click on its Count button
    // has drawn it again.
    protected static async Task<string> CallsAsync(IPage page, int counted)
    {
        // WebAssembly can take longer to start than the click waits for its button to turn interactive.
        await page.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await page.Tb().Button("Count").ClickAsync();
        await Expect(page.GetByTestId("counted")).ToHaveTextAsync($"{counted}");
        return (await page.GetByTestId("calls").TextContentAsync())!;
    }

    // The page stays prerendered until Blazor's script is let through, which the test does once the helper is waiting.
    protected async Task<(IPage Page, TaskCompletionSource Held)> OpenHeldAsync(string browser, string path)
    {
        var held = new TaskCompletionSource();
        var page = await OpenStaticAsync(browser, path);
        await page.RouteAsync("**/_framework/blazor.web*.js", async route =>
        {
            await held.Task;
            await route.ContinueAsync();
        });
        await page.ReloadAsync(new() { WaitUntil = WaitUntilState.Commit });
        return (page, held);
    }

    // For pages rendered as static SSR, which never become interactive.
    protected Task<IPage> OpenStaticAsync(string browser, string path, BrowserNewContextOptions? options = null) =>
        OpenAtAsync(browser, HostAddress(path), options);

    // For the published docs site, a WebAssembly app that has loaded once its page heading shows.
    protected async Task<IPage> OpenDocsAsync(string browser, string path, BrowserNewContextOptions? options = null,
        bool everyDemo = true)
    {
        var page = await OpenAtAsync(browser, new Uri(Fixture.DocsAddress, path), options);
        // WebAssembly has taken over 30 seconds to start in WebKit on CI's macOS runner.
        await page.Locator(".docs-main h1").First.WaitForAsync(new() { Timeout = 60_000 });
        // Demos mount as they near the view, and most tests use demos anywhere on the page, so by default this mounts
        // them all.
        if (everyDemo)
        {
            await ShowEveryDemoAsync(page);
        }

        return page;
    }

    // Mounts every demo on the docs page, and on each page it goes to after.
    protected static async Task ShowEveryDemoAsync(IPage page)
    {
        await page.EvaluateAsync("async () => (await import('./js/demos.js')).showAll()");
        await Expect(page.Locator(".docs-example__demo[data-waiting]")).ToHaveCountAsync(0, new() { Timeout = 30_000 });
    }

    // A virtualized grid asks its provider for rows only once it's in view, so each grid still loading is shown in
    // turn and stays in view until it has loaded.
    protected static async Task GridsLoadedAsync(IPage page)
    {
        var loading = page.Locator(".tb-data-grid--loading");
        for (var shown = 0; shown < 20 && await page.QuerySelectorAsync(".tb-data-grid--loading") is { } grid; shown++)
        {
            await grid.ScrollIntoViewIfNeededAsync();
            await page.WaitForFunctionAsync("grid => !grid.classList.contains('tb-data-grid--loading')", grid);
        }

        await Expect(loading).ToHaveCountAsync(0);
    }

    // The trimmed app isn't prerendered, so its buttons appear only after WebAssembly starts.
    protected async Task<IPage> OpenTrimmedAppAsync(string browser)
    {
        var page = await OpenAtAsync(browser, Fixture.TrimmedAppAddress, null);
        await page.GetByRole(AriaRole.Button).First.WaitForAsync();
        return page;
    }

    // TRAILBLAZOR_RENDER_MODE=webassembly or auto runs the host's pages that way, unless a test names its own ?mode= or
    // its class needs the server. A page that runs WebAssembly also gets the host's culture, which it would otherwise
    // take from the browser.
    private Uri HostAddress(string path)
    {
        var address = new Uri(Fixture.BaseAddress, path);
        var query = QueryHelpers.ParseQuery(address.Query);
        var mode = Environment.GetEnvironmentVariable("TRAILBLAZOR_RENDER_MODE");
        var added = new Dictionary<string, string?>();
        if (!NeedsTheServer && !string.IsNullOrEmpty(mode) && !query.ContainsKey("mode"))
        {
            added["mode"] = mode;
        }

        var runs = query.TryGetValue("mode", out var asked) ? asked.ToString() : added.GetValueOrDefault("mode");
        if (runs is "webassembly" or "auto" && !query.ContainsKey("culture"))
        {
            added["culture"] = CultureInfo.CurrentCulture.Name;
        }

        return added.Count == 0 ? address : new Uri(QueryHelpers.AddQueryString(address.ToString(), added));
    }

    private async Task<IBrowserContext> NewContextAsync(string browser, BrowserNewContextOptions? options)
    {
        if (!HoldsTheMouse || browser != "firefox")
        {
            return await Fixture.NewContextAsync(browser, options);
        }

        _alone ??= await Fixture.TakeAFirefoxAsync();
        return await _alone.NewContextAsync(options);
    }

    private async Task<IPage> OpenAtAsync(string browser, Uri address, BrowserNewContextOptions? options)
    {
        ChosenExamples.SkipWhenLeftOut(address);
        var context = await NewContextAsync(browser, options);
        _contexts.Add(context);
        if (StrictPolicy && browser == "chromium")
        {
            context.Page += (_, opened) =>
            {
                lock (_watches)
                {
                    _watches.Add(WatchForViolationsAsync(context, opened));
                }
            };
        }

        var page = await context.NewPageAsync();
        await PreparePageAsync(page);
        await page.GotoAsync(address.ToString());
        return page;
    }

    // What a browser sends a field when its window loses focus and gets it back: the field stays the active element.
    // No browser run by Playwright loses its window's focus.
    protected static async Task SwitchWindowsAsync(ILocator field)
    {
        await field.EvaluateAsync("field => field.dispatchEvent(new FocusEvent('focusout', { bubbles: true }))");
        await field.EvaluateAsync("field => field.dispatchEvent(new FocusEvent('focusin', { bubbles: true }))");
    }

    protected static Task FillInAsTheBrowserDoesAsync(ILocator input, string text) => input.EvaluateAsync("""
        (input, text) => {
            input.value = text;
            input.dispatchEvent(new Event('input', { bubbles: true }));
            input.dispatchEvent(new Event('change', { bubbles: true }));
        }
        """, text);

    // The browser fires a popover's toggle event a task after it closes. Holding that event back stands in for a slow
    // machine, where a test or the app focuses something else before the component hears the close. This also adds a
    // button named Elsewhere for the test to focus.
    protected static Task HoldBackTheClosedToggleAsync(IPage page, string popover) => page.EvaluateAsync("""
        popover => {
            document.addEventListener('toggle', event => {
                if (event.isTrusted && event.newState === 'closed' && event.target.matches(popover)) {
                    event.stopImmediatePropagation();
                    window.hearTheClose = () => event.target.dispatchEvent(
                        new ToggleEvent('toggle', { oldState: 'open', newState: 'closed' }));
                }
            }, true);
            const other = document.createElement('button');
            other.textContent = 'Elsewhere';
            document.body.append(other);
        }
        """, popover);

    // Focuses the Elsewhere button once the popover has closed, and only then lets the component hear the close.
    protected static async Task<ILocator> FocusElsewhereBeforeTheCloseIsHeardAsync(IPage page)
    {
        var elsewhere = page.GetByRole(AriaRole.Button, new() { Name = "Elsewhere" });
        await page.WaitForFunctionAsync("() => typeof window.hearTheClose === 'function'");
        await elsewhere.FocusAsync();
        await page.EvaluateAsync("() => window.hearTheClose()");
        return elsewhere;
    }

    // Colors transition when the theme flips, so wait until no CSS transition is still running. A transition another
    // replaces, as when a component re-renders for the new theme, ends canceled, so the wait goes on to its successor.
    // Where a label's text ends: its last line's right edge, top and bottom. A label's own box can run past its text,
    // as when it keeps room for an info button, so the text is measured on its own.
    protected static Task<double[]> LastLineAsync(ILocator text) => text.EvaluateAsync<double[]>(
        "e => { const text = document.createRange(); text.selectNodeContents(e); "
        + "const line = [...text.getClientRects()].at(-1); return [line.right, line.top, line.bottom]; }");

    protected static Task SetThemeAsync(IPage page, string theme) =>
        page.EvaluateAsync("""
            async theme => {
                document.documentElement.dataset.tbTheme = theme;
                await new Promise(resolve => requestAnimationFrame(resolve));
                const running = () => document.getAnimations().filter(animation => animation instanceof CSSTransition);
                for (let transitions = running(); transitions.length > 0; transitions = running()) {
                    await Promise.allSettled(transitions.map(transition => transition.finished));
                }
            }
            """, theme);

    // The page's timers then fire only when the test runs the clock. The installed clock runs until the pause, which
    // can't lie in its past, so the pause leaves room for a slow machine.
    protected static async Task HoldTimersAsync(IPage page)
    {
        var now = DateTime.Now;
        await page.Clock.InstallAsync(new() { TimeDate = now });
        await page.Clock.PauseAtAsync(now + PauseMargin);
    }

    private static readonly TimeSpan PauseMargin = TimeSpan.FromSeconds(5);

    // Safari and Firefox on macOS leave focus on the page when a button is pressed, unless the press is prevented.
    protected static Task MakeButtonsTakeNoFocusAsync(IPage page) => page.EvaluateAsync("""
        () => document.addEventListener('mousedown', event => {
            if (!event.defaultPrevented && event.target.closest('button')) {
                document.activeElement.blur();
            }
        })
        """);

    // A press that lands on no control focuses the nearest element around it that can take focus, such as an app
    // shell's main area, and in Safari so does one on a button with no tabindex. In a dock panel's own window, which
    // has no main element, that's the panel.
    protected static Task MakePressesFocusAroundButtonsAsync(IPage page) => page.EvaluateAsync("""
        () => {
            document.querySelector('main')?.setAttribute('tabindex', '-1');
            document.addEventListener('mousedown', event => {
                const button = event.target.closest('button:not([tabindex])');
                if (button && !event.defaultPrevented) {
                    event.preventDefault();
                    button.parentElement.closest('[tabindex]').focus();
                }
            });
        }
        """);

    // A slow tap: a finger holds still on the target past the moment that picks a draggable item up, then lifts where
    // it was. Returns whether the hold picked the item up: whether the target, or the ancestor it is carried with, had
    // the attribute that marks a carried item. The target is brought to the middle of the window first: a finger held
    // near the top or bottom of what scrolls keeps it scrolling, which counts as a move.
    protected static Task<bool> SlowTapAsync(ILocator target, string carrier, string attribute) =>
        target.EvaluateAsync<bool>("""
            async (target, { carrier, attribute }) => {
                target.scrollIntoView({ block: 'center', behavior: 'instant' });
                const box = target.getBoundingClientRect();
                const fire = type => target.dispatchEvent(new PointerEvent(type, { bubbles: true, pointerId: 7,
                    pointerType: 'touch', isPrimary: true, button: 0, clientX: box.left + box.width / 2,
                    clientY: box.top + box.height / 2 }));
                fire('pointerdown');
                await new Promise(resolve => setTimeout(resolve, 400));
                const carried = target.closest(carrier).hasAttribute(attribute);
                fire('pointerup');
                target.click();
                return carried;
            }
            """, new { carrier, attribute });

    // Waits out fades and color transitions before a check reads colors, but not infinite animations like a spinner.
    protected static Task WaitForFadesAsync(IPage page) => page.WaitForFunctionAsync("""
        () => document.getAnimations().every(animation => animation.playState !== 'running'
            || animation.effect?.getComputedTiming().iterations === Infinity)
        """);

    // What a system color, such as Highlight, computes to in this browser while colors are forced.
    protected static Task<string> SystemColorAsync(IPage page, string color) => page.EvaluateAsync<string>("""
        color => {
            const probe = document.body.appendChild(document.createElement('div'));
            probe.style.cssText = `forced-color-adjust: none; color: ${color}`;
            const computed = getComputedStyle(probe).color;
            probe.remove();
            return computed;
        }
        """, color);

    // How many nodes of each role Chromium's own accessibility tree holds, which, unlike Playwright's roles, follows
    // the layout.
    protected static async Task<int[]> BrowserRoleCountsAsync(IPage page, params string[] roles)
    {
        var cdp = await page.Context.NewCDPSessionAsync(page);
        var nodes = (await cdp.SendAsync("Accessibility.getFullAXTree"))!.Value.GetProperty("nodes").EnumerateArray()
            .Select(node => node.TryGetProperty("role", out var role) ? role.GetProperty("value").GetString() : null)
            .ToList();
        return [.. roles.Select(role => nodes.Count(each => each == role))];
    }

    // The muted text color in the form getComputedStyle reports, so it compares with an element's color.
    protected static Task<string> MutedColorAsync(IPage page) => page.EvaluateAsync<string>("""
        () => {
            const probe = document.body.appendChild(document.createElement('span'));
            probe.style.color = 'var(--tb-color-text-muted)';
            const color = getComputedStyle(probe).color;
            probe.remove();
            return color;
        }
        """);

    // Centers the field holding this element, as the docs site's example frame does, so it takes its content's width.
    protected static Task CenterFieldAsync(ILocator inField) =>
        StyleFieldsParentAsync(inField, new { display = "grid", justifyItems = "center" });

    // Sets these styles, named as in JavaScript, on the parent of the field holding this element.
    protected static Task StyleFieldsParentAsync(ILocator inField, object styles) => inField.EvaluateAsync(
        "(element, styles) => Object.assign(element.closest('.tb-field').parentElement.style, styles)", styles);

    // Whether a text box is wide enough to show its whole value, or its whole placeholder.
    protected static Task<bool> ShowsWholeValueAsync(ILocator input, bool placeholder = false) =>
        input.EvaluateAsync<bool>("""
        (input, placeholder) => {
            const text = placeholder ? input.placeholder : input.value;
            const style = getComputedStyle(input);
            const probe = document.body.appendChild(document.createElement('span'));
            for (const name of ['fontFamily', 'fontSize', 'fontWeight', 'letterSpacing', 'fontVariantNumeric']) {
                probe.style[name] = style[name];
            }
            probe.style.whiteSpace = 'pre';
            probe.textContent = text;
            const needed = probe.getBoundingClientRect().width;
            probe.remove();
            // Firefox's clientWidth for a text box leaves out its padding, so this starts from its bounding box instead.
            const shown = input.getBoundingClientRect().width - parseFloat(style.borderLeftWidth)
                - parseFloat(style.borderRightWidth) - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
            return text.length > 0 && shown >= needed;
        }
        """, placeholder);

    public async ValueTask DisposeAsync()
    {
        Task[] watches;
        lock (_watches)
        {
            watches = [.. _watches];
        }

        await Task.WhenAll(watches);
        foreach (var context in _contexts)
        {
            await context.CloseAsync();
        }

        if (_alone is not null)
        {
            Fixture.HandBack(_alone);
        }

        lock (_violations)
        {
            Assert.True(_violations.Count == 0, string.Join(Environment.NewLine, _violations.Distinct()));
        }
    }

    protected static Task HoldEnterAsync(IPage page) => HoldKeyAsync(page, "Enter");

    // Each down of a key that's still down is a repeat, sent here after the shortest delay Windows has and then as often
    // as Windows sends them. The wait lets anything the last repeats started reach the page.
    protected static async Task HoldKeyAsync(IPage page, string key)
    {
        await page.Keyboard.DownAsync(key);
        await page.WaitForTimeoutAsync(250);
        for (var repeat = 0; repeat < 15; repeat++)
        {
            await page.Keyboard.DownAsync(key);
            await page.WaitForTimeoutAsync(33);
        }

        await page.Keyboard.UpAsync(key);
        await page.WaitForTimeoutAsync(300);
    }

    // Every policy issue the test's pages and windows reported so far in Chromium, whatever caused it.
    protected string[] PolicyIssues()
    {
        lock (_violations)
        {
            return [.. _issues];
        }
    }

    private Task WatchForViolationsAsync(IBrowserContext context, IPage page) =>
        PolicyIssueWatch.WatchAsync(context, page, added =>
        {
            lock (_violations)
            {
                _issues.Add(added.GetRawText());
                if (LibraryViolation(added) is { } violation)
                {
                    _violations.Add(violation);
                }
            }
        });

    // A policy issue the library's scripts caused, leaving out the rich text editor's: it parses pasted HTML in an
    // inert document, whose handlers and styles Chromium still reports, so its writes into the page go unchecked
    // here.
    private static string? LibraryViolation(JsonElement added)
    {
        var details = added.GetProperty("issue").GetProperty("details")
            .GetProperty("contentSecurityPolicyIssueDetails");
        var directive = details.GetProperty("violatedDirective").GetString();
        var source = details.TryGetProperty("sourceCodeLocation", out var at) ? at.GetProperty("url").GetString() : null;
        var pasted = source?.Contains("/rich-text-editor.") == true && directive is "script-src-attr" or "style-src-elem";
        return source is not null && LibraryScript().IsMatch(source) && !pasted
            ? $"{directive} blocked {(details.TryGetProperty("blockedURL", out var url) ? url.GetString() : "inline")}"
                + $" at {source}:{at.GetProperty("lineNumber").GetInt32() + 1}"
            : null;
    }

    [GeneratedRegex("/_content/Trailblazor/")]
    private static partial Regex LibraryScript();
}
