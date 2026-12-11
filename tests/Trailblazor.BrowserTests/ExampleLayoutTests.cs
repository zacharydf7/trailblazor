using Trailblazor.Docs.Examples;

namespace Trailblazor.BrowserTests;

// Every docs example, on its component page, must fit its frame, show what it holds without cutting it off or squeezing
// its text and log no errors: at a desktop width in the dark theme and at a phone's in the light one, as the 2026-11-23
// screenshot sweep looked at them.
public class ExampleLayoutTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private readonly List<string> _errors = [];

    private static readonly Dictionary<string, (BrowserNewContextOptions Options, string Theme)> Views = new()
    {
        ["desktop"] = (new() { ViewportSize = new() { Width = 1440, Height = 900 } }, "dark"),
        ["phone"] = (new() { ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true }, "light"),
    };

    // Sections that overflow their frame or cut off what they hold on purpose, or until a design choice settles them.
    private static readonly (string Example, string Section, string View, string Reason)[] Allowed =
    [
        ("field-row", "labels-beside", "phone", "A field row keeps its items on one line, so on a phone the two fields "
            + "and the button share the width and each box is narrower than the place name in it."),
    ];

    // Examples that show a picture's fallback load a missing-* file on purpose, so its failed load isn't an error.
    private const string MissingPicture = "/missing-";

    // The error boundary's examples catch an error on purpose, which Blazor's error boundary logger writes as an error.
    private const string CaughtOnPurpose = "Microsoft.AspNetCore.Components.Web.ErrorBoundary";

    // TRAILBLAZOR_GALLERY names a folder that gets a screenshot of each page, by browser and view, for a person to
    // look through. No test compares them.
    private static readonly string? Gallery = Environment.GetEnvironmentVariable("TRAILBLAZOR_GALLERY");

    public static TheoryData<string, string, string> ExamplesInEachView => new(
        from browser in AllBrowsers.Names
        from example in ExampleCatalog.All
        from view in Views.Keys
        select (browser, example.Name, view));

    protected override Task PreparePageAsync(IPage page)
    {
        page.Console += (_, message) =>
        {
            if (message.Type == "error" && !message.Location.Contains(MissingPicture, StringComparison.Ordinal))
            {
                AddError($"{message.Text} at {message.Location}");
            }
        };
        page.PageError += (_, error) => AddError(error);
        return Task.CompletedTask;
    }

    [Theory, MemberData(nameof(ExamplesInEachView))]
    public async Task Example_ShouldFitItsFrameWithNothingCutOffOrLogged_WhenShownInEachView(string browser,
        string example, string view)
    {
        var (options, theme) = Views[view];
        var page = await OpenDocsAsync(browser, $"components/{example}", options);
        // The search box's script attaches once the app is interactive, which the prerendered page isn't.
        await page.Locator("#docs-search input[data-ready]")
            .WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await GridsLoadedAsync(page);
        await page.EvaluateAsync("() => document.fonts.ready");
        await SetThemeAsync(page, theme);
        await WaitForFadesAsync(page);

        var found = await page.EvaluateAsync<Found>(Problems);
        var problems = found.Problems.Where(problem => !Allowed.Any(allowed => allowed.Example == example
                && allowed.Section == problem.Section && allowed.View == view))
            .Select(problem => $"{problem.Section}: {problem.Text}").ToList();
        if (Gallery is not null)
        {
            await page.ScreenshotAsync(new()
            {
                Path = Path.Combine(Gallery, browser, view, $"{example}.png"), FullPage = true,
            });
        }

        lock (_errors)
        {
            var errors = _errors.Where(error => example != "error-boundary"
                || !error.Contains(CaughtOnPurpose, StringComparison.Ordinal)).ToList();
            Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
        }

        Assert.Equal(ExampleCatalog.Find(example)!.Sections.Count, found.Frames);
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    private void AddError(string error)
    {
        lock (_errors)
        {
            _errors.Add(error);
        }
    }

    private sealed class Found
    {
        public int Frames { get; set; }

        public Problem[] Problems { get; set; } = [];
    }

    private sealed class Problem
    {
        public string Section { get; set; } = "";

        public string Text { get; set; } = "";
    }

    // A frame overflows when its content is wider than it, and an element cuts off what it holds when it hides its
    // overflow and has more than fits. Text cut short with an ellipsis or a line clamp is cut on purpose, and a box a
    // pixel or two across is a visually hidden label, which is meant to clip. So is a child that an endless animation
    // slides through its box, such as an indeterminate progress bar's indicator, and a rating display's part-filled
    // star, whose fill shows only part of the star it holds. Text squeezed to a word a line has lost its room, as a
    // banner does when a centered frame lets it shrink to nothing; a visually hidden label wraps that way on purpose.
    private const string Problems = """
        () => {
            const hides = value => value === 'hidden' || value === 'clip';
            const shown = element => element.checkVisibility({ opacityProperty: true, visibilityProperty: true });
            const name = element => element.localName + [...element.classList].map(each => `.${each}`).join('');
            const moving = element => element.getAnimations().some(animation =>
                animation.effect?.getComputedTiming().iterations === Infinity
                && animation.effect.getKeyframes().some(frame => 'translate' in frame
                    || String(frame.transform ?? '').includes('translate')));
            const problems = [];
            const stages = document.querySelectorAll('.docs-example__stage');
            for (const stage of stages) {
                const section = stage.parentElement.querySelector('.docs-example__code').id.slice('code-'.length);
                if (stage.scrollWidth > stage.clientWidth + 1) {
                    const by = stage.scrollWidth - stage.clientWidth;
                    problems.push({ section, text: `overflows its frame by ${by}px` });
                }

                for (const element of stage.querySelectorAll('*')) {
                    if (!shown(element) || element.clientWidth <= 2 || element.clientHeight <= 2) continue;
                    const style = getComputedStyle(element);
                    if (style.textOverflow === 'ellipsis' || (style.webkitLineClamp ?? 'none') !== 'none') continue;
                    if ([...element.children].some(moving) || element.matches('.tb-rating-display__fill')) continue;
                    const wide = hides(style.overflowX) && element.scrollWidth > element.clientWidth + 1;
                    const tall = hides(style.overflowY) && element.scrollHeight > element.clientHeight + 1;
                    if (wide || tall) {
                        const sizes = `${element.scrollWidth}x${element.scrollHeight} in `
                            + `${element.clientWidth}x${element.clientHeight}`;
                        problems.push({ section, text: `${name(element)} cuts off what it holds: ${sizes}` });
                    }
                }

                const texts = document.createTreeWalker(stage, NodeFilter.SHOW_TEXT);
                for (let text = texts.nextNode(); text; text = texts.nextNode()) {
                    const words = text.data.trim().split(/\s+/);
                    if (words.length < 4 || !shown(text.parentElement)) continue;
                    let hidden = false;
                    for (let box = text.parentElement; box !== stage; box = box.parentElement) {
                        hidden ||= box.clientWidth > 0 && box.clientWidth <= 2;
                    }

                    const range = document.createRange();
                    range.selectNodeContents(text);
                    const lines = new Set([...range.getClientRects()].map(line => Math.round(line.top))).size;
                    if (!hidden && lines >= words.length) {
                        const start = words.slice(0, 4).join(' ');
                        problems.push({ section, text: `${name(text.parentElement)} wraps "${start}" to a word a line` });
                    }
                }
            }

            return { frames: stages.length, problems };
        }
        """;
}
