using System.Net;
using System.Text.RegularExpressions;
using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The published docs site, served as GitHub Pages serves it.
public class DocsSiteTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // The titles in the order the site lists them: by category, then as the catalog has them.
    private static string[] Titles => [.. ExampleCatalog.All.OrderBy(example => example.Category)
        .Select(example => example.Title)];

    // The page's own heading; an example, such as the one for text, can show headings of its own.
    private static ILocator PageTitle(IPage page) => page.Locator(":is(.docs-main, .docs-article__body) > h1");

    // A section's code shows only once asked for.
    private static async Task ShowCodeAsync(IPage page, string section)
    {
        var frame = page.Locator(".docs-example").Filter(new() { Has = page.Locator($"#code-{section}") });
        await frame.GetByRole(AriaRole.Button, new() { Name = "Show code" }).ClickAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExampleFrame_ShouldUpdateTheDemo_WhenAControlChanges(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/button");
        var controls = page.GetByRole(AriaRole.Group, new() { Name = "Controls" });
        var demo = page.GetByRole(AriaRole.Button, new() { Name = "Try this button" });
        await Expect(demo).ToHaveClassAsync(new Regex("tb-button--filled"));

        await page.Tb().Select("Variant").ChooseAsync("Outlined");
        await controls.GetByRole(AriaRole.Switch, new() { Name = "Disabled" }).FocusAsync();
        await page.Keyboard.PressAsync(" ");

        await Expect(demo).ToHaveClassAsync(new Regex("tb-button--outlined"));
        await Expect(demo).ToBeDisabledAsync();
    }

    public static TheoryData<string, string> ControlledPagesInBothThemes => new(
        from name in new[] { "button", "text-field", "select", "tabs", "dialog" }
        from theme in new[] { "light", "dark" }
        select (name, theme));

    [Theory, MemberData(nameof(ControlledPagesInBothThemes))]
    public async Task ExampleFrame_ShouldHaveNoAccessibilityViolations_WhenShowingItsControls(string name, string theme)
    {
        var page = await OpenDocsAsync("chromium", $"components/{name}");
        await SetThemeAsync(page, theme);
        await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Controls" })).ToBeVisibleAsync();

        var result = await page.Locator("[data-controls]").RunAxe(AxeTests.WcagAA);

        Assert.Empty(result.Violations.Select(violation =>
            $"{violation.Id}: {string.Join(", ", violation.Nodes.Select(node => node.Target))}"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task IconsGuide_ShouldLoadTheIconPack_WhenOpenedThroughAnyAddressThatRoutesToIt(string browser)
    {
        var page = await OpenDocsAsync(browser, "Guides/Icons?style=rounded#find");

        await Expect(page.GetByRole(AriaRole.List, new() { Name = "Matching icons" }).Locator("svg").First)
            .ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task IconsGuide_ShouldFindEveryIconOfAPack_WhenTheSiteIsTrimmed(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/icons");

        await page.Tb().Select("Icon set").ChooseAsync("Tabler Icons");
        await page.Tb().TextField("Icon name").EnterAsync("arrow");

        await Expect(page.Locator(".docs-example [role=status]")).ToHaveTextAsync(
            new Regex(@"^\d{3,} icons match; the first 60 are shown\.$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task IconPacks_ShouldLoadOnlyWithThePagesThatDrawThem_WhenNavigating(string browser)
    {
        await using var context = await Fixture.NewContextAsync(browser);
        var page = await context.NewPageAsync();
        var loads = new List<string>();
        page.Request += (_, request) =>
        {
            if (request.Url.Contains("Trailblazor.Icons.", StringComparison.Ordinal))
            {
                loads.Add(request.Url);
            }
        };

        await page.GotoAsync(new Uri(Fixture.DocsAddress, "").ToString());
        await page.Locator(".docs-main h1").WaitForAsync();
        await ShowEveryDemoAsync(page);
        Assert.Empty(loads);
        await page.GetByRole(AriaRole.Link, new() { Name = "Icon", Exact = true }).First.ClickAsync();

        await Expect(page.GetByRole(AriaRole.Img, new() { Name = "Hiking" })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Img, new() { Name = "Map" })).ToBeVisibleAsync();
        Assert.Contains(loads, load => load.Contains("Trailblazor.Icons.Material", StringComparison.Ordinal));
        Assert.Contains(loads, load => load.Contains("Trailblazor.Icons.Tabler", StringComparison.Ordinal));
    }

    public static TheoryData<string, string, string> PagesInBothThemes => new(
        from browser in AllBrowsers.Names
        from path in GuideCatalog.All.Where(guide => guide.IsRecipe).Select(guide => guide.Path).Concat(new[]
        {
            "", "components/dialog", "components/form", "components/select", "components/tree-view",
            "components/dock-manager", "components/data-grid/api", "preview/tree-view/many-rows",
            "guides/getting-started", "guides/forms",
            "guides/accessibility", "guides/wrapping", "guides/theming", "guides/palettes", "guides/theme-studio",
            "guides/security",
            "guides/spacing", "guides/browser", "guides/testing", "guides/migrating-tests",
            "guides/announcements", "guides/rich-text", "guides/icons", "guides/localization", "guides/right-to-left",
            "guides/telemetry", "guides/analyzers", "guides/upgrading", "guides/plain-and-helpers",
            "guides/coming-from-another-library", "guides/troubleshooting", "search?q=dialog",
        })
        from theme in new[] { "light", "dark" }
        select (browser, path, theme));

    public static TheoryData<string, string> DirectionSensitivePages => new(
        from browser in AllBrowsers.Names
        from component in new[]
        {
            "slider", "splitter", "menu", "tabs", "toggle-group", "toolbar", "tree-view", "pagination",
            "date-range-picker", "sortable", "accordion", "icon", "calendar",
        }
        select (browser, $"components/{component}"));

    public static TheoryData<string, string> BrowsersInBothThemes => new(
        from browser in AllBrowsers.Names
        from theme in new[] { "light", "dark" }
        select (browser, theme));

    public static TheoryData<string, string, string> PhonePagesInBothThemes => new(
        from browser in AllBrowsers.Names
        from path in new[] { "", "components/button", "guides/getting-started" }
        from theme in new[] { "light", "dark" }
        select (browser, path, theme));

    [Fact]
    public async Task Site_ShouldLinkTheStylesheetBeforeTheAppStarts_WhenItsPageIsServed()
    {
        using var client = new HttpClient { BaseAddress = Fixture.DocsAddress };

        var html = await client.GetStringAsync("", TestContext.Current.CancellationToken);

        Assert.Contains("""<link rel="stylesheet" href="_content/Trailblazor/trailblazor.css" />""", html);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ThemingGuide_ShouldRestyleThePreviewAndItsCss_WhenABrandColorIsPicked(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/theming");
        var color = page.GetByRole(AriaRole.Textbox, new() { Name = "Brand color" });
        var save = page.Locator(".docs-brand-preview").GetByRole(AriaRole.Button, new() { Name = "Save" });
        var before = await save.EvaluateAsync<string>("button => getComputedStyle(button).backgroundColor");

        await color.FillAsync("#b91c1c");
        await color.PressAsync("Enter");

        await Expect(page.GetByText("from #b91c1c min(l, 0.55)").First).ToBeVisibleAsync();
        await Expect(save).Not.ToHaveCSSAsync("background-color", before);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ThemingGuide_ShouldServeEachTokenFileItLinks_WhenOpened(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/theming");
        var links = page.Locator("a[download][href^='_content/Trailblazor/tokens/']");
        await Expect(links.First).ToBeVisibleAsync();

        var addresses = await links.EvaluateAllAsync<string[]>("links => links.map(link => link.href)");

        Assert.Equal(3 + 2 * Palette.BuiltIn.Count, addresses.Distinct().Count());
        foreach (var address in addresses)
        {
            var response = await page.APIRequest.GetAsync(address);
            Assert.True(response.Ok, $"{address} didn't load.");
            Assert.NotNull((await response.JsonAsync())?.GetProperty("$description"));
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ThemeStudio_ShouldRestyleOnlyThePreviewAndRestoreItFromTheLink_WhenASeedChanges(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/theme-studio");
        var primary = page.GetByRole(AriaRole.Textbox, new() { Name = "Primary", Exact = true });
        var region = page.GetByRole(AriaRole.Group, new() { Name = "Theme preview" });
        var save = region.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).First;
        var share = region.GetByRole(AriaRole.Button, new() { Name = "Share", Exact = true }).First;
        const string Background = "element => getComputedStyle(element).backgroundColor";
        const string SitePrimary = "main => getComputedStyle(main).getPropertyValue('--tb-color-primary')";
        const string Secondary = "element => getComputedStyle(element).getPropertyValue('--tb-color-secondary')";
        var before = await save.EvaluateAsync<string>(Background);
        var site = await page.Locator("#main").EvaluateAsync<string>(SitePrimary);

        await primary.FillAsync("#b91c1c");
        await primary.PressAsync("Enter");

        await Expect(save).Not.ToHaveCSSAsync("background-color", before);
        await Expect(page).ToHaveURLAsync(new Regex(@"/guides/theme-studio\?pr=b91c1c$"));
        Assert.Equal(site, await page.Locator("#main").EvaluateAsync<string>(SitePrimary));
        var after = await save.EvaluateAsync<string>(Background);
        await page.ReloadAsync();
        await Expect(primary).ToHaveValueAsync("#b91c1c");
        await Expect(save).ToHaveCSSAsync("background-color", after);

        // With no secondary seed, the preview keeps the stylesheet's secondary whatever palette the site shows.
        var (secondary, shareBefore) = (await region.EvaluateAsync<string>(Secondary),
            await share.EvaluateAsync<string>(Background));
        var siteSecondary = await page.Locator("#main").EvaluateAsync<string>(Secondary);
        await page.Tb().Select("Palette").ChooseAsync("Rose");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-tb-palette", "rose");
        Assert.NotEqual(siteSecondary, await page.Locator("#main").EvaluateAsync<string>(Secondary));
        Assert.Equal(secondary, await region.EvaluateAsync<string>(Secondary));
        Assert.Equal(shareBefore, await share.EvaluateAsync<string>(Background));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LookSwitcher_ShouldApplyAndRememberTheThemePaletteAndDensity_WhenChosen(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/button");

        var dark = page.GetByRole(AriaRole.Group, new() { Name = "Theme" })
            .GetByRole(AriaRole.Button, new() { Name = "Dark" });
        await dark.ClickAsync();
        await page.Tb().Select("Palette").ChooseAsync("Cobalt");
        await page.Tb().Select("Density").ChooseAsync("Compact");

        var html = page.Locator("html");
        await Expect(html).ToHaveAttributeAsync("data-tb-theme", "dark");
        await Expect(html).ToHaveAttributeAsync("data-tb-palette", "cobalt");
        await Expect(html).ToHaveAttributeAsync("data-tb-density", "compact");
        await page.ReloadAsync();
        await page.Locator(".docs-main h1").WaitForAsync();
        await Expect(html).ToHaveAttributeAsync("data-tb-theme", "dark");
        await Expect(html).ToHaveAttributeAsync("data-tb-palette", "cobalt");
        await Expect(html).ToHaveAttributeAsync("data-tb-density", "compact");
        await Expect(dark).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Palette" })).ToHaveTextAsync("Cobalt");
        await Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Density" })).ToHaveTextAsync("Compact");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Site_ShouldShowTheLogoInTheHeaderAndAsItsIcon_WhenAPageBelowTheRootIsOpened(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/button");

        await page.WaitForFunctionAsync(
            "() => document.querySelector('.docs-brand img').complete",
            null, new() { Timeout = 5000 });
        Assert.True(await page.Locator(".docs-brand img").EvaluateAsync<bool>("logo => logo.naturalWidth > 0"),
            "The header's logo didn't load.");

        foreach (var icon in await page.Locator("link[rel=icon]").AllAsync())
        {
            // The address the browser resolved, against the page's base rather than its own path.
            var address = await icon.EvaluateAsync<string>("link => link.href");
            Assert.True((await page.APIRequest.GetAsync(address)).Ok, $"{address} didn't load.");
        }

        await Expect(page.Locator("link[rel=icon]")).ToHaveCountAsync(2);
        // A link before <base> may be fetched against the page's own path; reading href later can't show that.
        Assert.True(await page.EvaluateAsync<bool>("""
            () => [...document.querySelectorAll('link[rel=icon]')].every(link =>
                document.querySelector('base').compareDocumentPosition(link) & Node.DOCUMENT_POSITION_FOLLOWING)
            """), "An icon link comes before <base>.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HeaderLink_ShouldShowTheCatalogBelowTheHeader_WhenComponentsIsClicked(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/button",
            new() { ViewportSize = new() { Width = 1440, Height = 900 } });

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Site" })
            .GetByRole(AriaRole.Link, new() { Name = "Components" }).ClickAsync();

        var heading = page.GetByRole(AriaRole.Heading, new() { Name = "Guides and components" });
        await Expect(heading).ToBeInViewportAsync();
        // The sticky header must not cover the heading the link scrolled to.
        var header = (await page.Locator(".docs-header").BoundingBoxAsync())!;
        var title = (await heading.BoundingBoxAsync())!;
        Assert.True(title.Y >= header.Y + header.Height, $"The heading is at {title.Y}, under the header.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Home_ShouldEndEachCardWithItsLinkAtOneHeightAndFitItsCode_WhenWide(string browser)
    {
        var page = await OpenDocsAsync(browser, "", new() { ViewportSize = new() { Width = 1280, Height = 800 } });
        var cards = page.Locator(".docs-pillar");

        var links = await cards.EvaluateAllAsync<double[]>(
            "cards => cards.map(card => card.lastElementChild.getBoundingClientRect().bottom)");
        var starts = await cards.EvaluateAllAsync<double[]>("cards => cards.map(card => card.lastElementChild"
            + ".getBoundingClientRect().left - card.querySelector('h3').getBoundingClientRect().left)");

        Assert.Equal(3, links.Length);
        Assert.All(links, bottom => Assert.Equal(links[0], bottom, 1));
        Assert.All(starts, start => Assert.Equal(0, start, 1));
        Assert.True(await cards.Locator("pre").EvaluateAllAsync<bool>(
            "blocks => blocks.every(pre => pre.scrollWidth <= pre.clientWidth)"), "A card's code should fit it.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Home_ShouldKeepEachSentenceOfItsTitleOnOneLine_WhenTheWindowIsAnyWidth(string browser)
    {
        var page = await OpenDocsAsync(browser, "", everyDemo: false);
        var title = page.GetByRole(AriaRole.Heading, new() { Level = 1 });
        await page.EvaluateAsync("() => document.fonts.ready.then(() => null)");

        // The hero has one column up to 1024px and two above it.
        foreach (var width in new[] { 320, 390, 1024, 1025, 1280, 1920 })
        {
            await page.SetViewportSizeAsync(width, 800);

            var lines = await title.EvaluateAsync<double>(
                "title => title.clientHeight / parseFloat(getComputedStyle(title).lineHeight)");
            Assert.True(Math.Round(lines) == 2, $"The title takes {lines} lines at {width}px.");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Home_ShouldFitEachCardsCode_WhenTheScreenIsANarrowPhone(string browser)
    {
        var page = await OpenDocsAsync(browser, "", new() { ViewportSize = new() { Width = 360, Height = 800 } });

        Assert.True(await page.Locator(".docs-pillar pre").EvaluateAllAsync<bool>(
            "blocks => blocks.every(pre => pre.scrollWidth <= pre.clientWidth)"), "A card's code should fit it.");
    }

    public static TheoryData<string, string> Guides => new(
        from browser in AllBrowsers.Names
        from guide in GuideCatalog.All
        select (browser, guide.Path));

    [Theory, MemberData(nameof(Guides))]
    public async Task Guide_ShouldFitThePageWidthAndKeepControlsApart_WhenTheScreenIsAPhone(string browser, string path)
    {
        // 320 pixels is the narrowest common phone, or a wider one with display zoom.
        var page = await OpenDocsAsync(browser, path, new() { ViewportSize = new() { Width = 320, Height = 640 } });
        await Expect(page.Locator(".docs-article__body > .docs-section > h2").First).ToBeVisibleAsync();
        await GridsLoadedAsync(page);
        await page.EvaluateAsync("() => document.fonts.ready");

        Assert.True(await page.Locator("html").EvaluateAsync<bool>("html => html.scrollWidth <= html.clientWidth"),
            "Wide code and tables should scroll inside their own box, not the page.");
        var overlaps = await OverlappingControlsAsync(page);
        Assert.True(overlaps.Count == 0, string.Join(Environment.NewLine, overlaps));
    }

    public static TheoryData<string> ComponentPages => new(ExampleCatalog.All.Select(example => example.Name));

    // Layout doesn't differ enough between engines to run every page in each. 320 pixels, as in the guides test
    // above, is the width WCAG's reflow criterion uses.
    [Theory, MemberData(nameof(ComponentPages))]
    public async Task ComponentPage_ShouldFitThePageWidthAndKeepControlsApart_WhenTheScreenIsAPhone(string example)
    {
        var page = await OpenDocsAsync("chromium", $"components/{example}",
            new() { ViewportSize = new() { Width = 320, Height = 640 } });
        await Expect(page.Locator(".docs-example__stage").First).ToBeVisibleAsync();

        await GridsLoadedAsync(page);
        await page.EvaluateAsync("() => document.fonts.ready");

        Assert.True(await page.Locator("html").EvaluateAsync<bool>("html => html.scrollWidth <= html.clientWidth"),
            "Wide demos should scroll inside their own box, not the page.");
        var overlaps = await OverlappingControlsAsync(page);
        Assert.True(overlaps.Count == 0, string.Join(Environment.NewLine, overlaps));
    }

    // An in-place editor's field takes more room than its value, so each example's first one is checked open too, one
    // at a time, since an editor that saves on blur closes when another opens.
    private static async Task<List<string>> OverlappingControlsAsync(IPage page)
    {
        var found = await OverlapsInBothFontsAsync(page, null, "");
        var examples = page.Locator(".docs-example");
        for (var i = 0; i < await examples.CountAsync(); i++)
        {
            var value = examples.Nth(i).Locator(EditableValue);
            if (await value.CountAsync() == 0)
            {
                continue;
            }

            await value.First.ClickAsync();
            var editor = examples.Nth(i).Locator(".tb-in-place-editor__editor").First;
            await Expect(editor).ToBeVisibleAsync();
            found.AddRange(await OverlapsInBothFontsAsync(page, examples.Nth(i), " while editing"));
            await page.Keyboard.PressAsync("Escape");
            await Expect(editor).ToBeHiddenAsync();
        }

        return found;
    }

    // CI's Linux font is wider than Windows', so each check runs again in a wide font, to catch locally what CI would.
    private static async Task<List<string>> OverlapsInBothFontsAsync(IPage page, ILocator? example, string state)
    {
        Task<string[]> FindAsync() =>
            example is null ? page.EvaluateAsync<string[]>(Overlaps) : example.EvaluateAsync<string[]>(Overlaps);

        var found = (await FindAsync()).Select(overlap => overlap + state).ToList();
        var wide = await page.AddStyleTagAsync(new() { Content = WideFont });
        found.AddRange((await FindAsync()).Select(overlap => $"{overlap}{state}, in a wide font"));
        await wide.EvaluateAsync("style => style.remove()");
        return found;
    }

    // As wide as CI's font or wider, from a font Windows and macOS have.
    private const string WideFont =
        "body, body * { font-family: Verdana, sans-serif !important; letter-spacing: 0.03em; }";

    private const string EditableValue = ".tb-in-place-editor__display:not(:disabled):visible";

    // Two controls overlap when their boxes share more than a pixel each way and a tap in the middle of what they
    // share reaches both, so one painted over the other takes it. Left out: a control inside the other, one that's
    // hidden or that pointer-events lets taps through, one clipped away by a scrolling box, and controls in a popover
    // or dialog, which stack on purpose. Also left out is a focusable surface, such as a grid cell, separator or
    // scrolling region, under a control, since components put controls on surfaces by design; one painted over a
    // control still counts. Given an example, it checks only that one.
    private const string Overlaps = """
        async only => {
            await new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)));
            const widgets = 'a[href], button, input:not([type=hidden]), select, textarea, summary, [role=button], '
                + '[role=link], [role=checkbox], [role=radio], [role=switch], [role=tab], [role=option], '
                + '[role=menuitem], [role=slider]';
            const controls = `${widgets}, [tabindex]:not([tabindex^="-"])`;
            const shown = element => element.checkVisibility({ opacityProperty: true, visibilityProperty: true })
                && element.offsetWidth > 2 && element.offsetHeight > 2 && !element.closest('[popover], dialog');
            const name = element => element.localName + [...element.classList].map(each => `.${each}`).join('')
                + ` "${(element.getAttribute('aria-label') ?? element.labels?.[0]?.textContent ?? element.textContent)
                    .replace(/\s+/g, ' ').trim().slice(0, 40)}"`;
            const shared = (a, b) => {
                const [first, second] = [a.getBoundingClientRect(), b.getBoundingClientRect()];
                const [left, top] = [Math.max(first.left, second.left), Math.max(first.top, second.top)];
                return { left, top, width: Math.min(first.right, second.right) - left,
                    height: Math.min(first.bottom, second.bottom) - top };
            };
            const all = [...document.querySelectorAll('.docs-example')];
            const found = [];
            for (const example of only ? [only] : all) {
                const section = example.querySelector('.docs-example__code')?.id.slice('code-'.length)
                    ?? `example ${all.indexOf(example) + 1}`;
                const elements = [...example.querySelectorAll(controls)]
                    .filter(element => shown(element) && element.closest('.docs-example') === example);
                for (let i = 0; i < elements.length; i++) {
                    for (let j = i + 1; j < elements.length; j++) {
                        const [a, b] = [elements[i], elements[j]];
                        if (a.contains(b) || b.contains(a)) continue;
                        let box = shared(a, b);
                        if (box.width <= 1 || box.height <= 1) continue;
                        // A point off the screen hits nothing, so the pair is brought into view first.
                        a.scrollIntoView({ block: 'center', inline: 'nearest', behavior: 'instant' });
                        box = shared(a, b);
                        const hits = document.elementsFromPoint(box.left + box.width / 2, box.top + box.height / 2);
                        const [onA, onB] = [a, b].map(element => hits.findIndex(hit => element.contains(hit)));
                        if (onA < 0 || onB < 0) continue;
                        const [over, under] = onA < onB ? [a, b] : [b, a];
                        if (!under.matches(widgets)) continue;
                        const size = `${Math.round(box.width)}x${Math.round(box.height)}px`;
                        found.push(`${section}: ${name(over)} covers ${name(under)} by ${size}`);
                    }
                }
            }

            return found;
        }
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ComponentPage_ShouldSpaceTheFindingItCodeFromTheTextAroundIt_WhenShown(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/button");
        var before = (await page.GetByText("Find it by its role, the way a person finds it:").BoundingBoxAsync())!;
        var code = (await page.Locator(".docs-code").Filter(new()
        {
            Has = page.GetByRole(AriaRole.Region, new() { Name = "Finding it in Playwright" }),
        }).BoundingBoxAsync())!;
        var after = (await page.GetByText("Its parts carry a stable").BoundingBoxAsync())!;

        Assert.True(code.Y - (before.Y + before.Height) >= 12, "The code should sit apart from the text above it.");
        Assert.True(after.Y - (code.Y + code.Height) >= 12, "The text below the code should sit apart from it.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ComponentPage_ShouldScrollLongCodeLinesWithoutWrapping_WhenTheyDontFit(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/tree-view",
            new() { ViewportSize = new() { Width = 1024, Height = 800 } });
        await ShowCodeAsync(page, "filter-and-select");
        var source = page.GetByRole(AriaRole.Region, new() { Name = "TreeViewExample.razor" });
        var code = await source.EvaluateAsync<string>("pre => pre.textContent");

        Assert.True(await source.EvaluateAsync<bool>("pre => pre.scrollWidth > pre.clientWidth"),
            "A line too long for the block should scroll it sideways.");
        // A line that doesn't wrap takes one row, so the code has a row for each line with text.
        Assert.True(await source.EvaluateAsync<bool>("""
            pre => {
                const code = pre.querySelector('code');
                const range = document.createRange();
                range.selectNodeContents(code);
                const rows = new Set([...range.getClientRects()].filter(rect => rect.width > 0)
                    .map(rect => Math.round(rect.top)));
                return rows.size === code.textContent.split('\n').filter(line => line.length > 0).length;
            }
            """), "No line should wrap onto a second row.");
        Assert.Contains("26rem\">\n    <TbTextField", code);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ComponentPage_ShouldScrollCodeSideways_WhenTheScreenIsAPhone(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/tree-view",
            new() { ViewportSize = new() { Width = 390, Height = 844 } });
        await ShowCodeAsync(page, "filter-and-select");
        var source = page.GetByRole(AriaRole.Region, new() { Name = "TreeViewExample.razor" });

        Assert.True(await source.EvaluateAsync<bool>("pre => pre.scrollWidth > pre.clientWidth"),
            "On a phone, long lines should scroll rather than wrap.");
    }

    public static TheoryData<string, string> WidePages => new(
        from browser in AllBrowsers.Names from path in new[] { "components/tree-view", "guides/getting-started" }
        select (browser, path));

    [Theory, MemberData(nameof(WidePages))]
    public async Task Article_ShouldCenterItsColumnBesideItsContentsAndKeepTextReadable_WhenTheScreenIsWide(
        string browser, string path)
    {
        var page = await OpenDocsAsync(browser, path, new() { ViewportSize = new() { Width = 2000, Height = 1000 } });

        var article = (await page.Locator(".docs-article").BoundingBoxAsync())!;
        var body = (await page.Locator(".docs-article__body").BoundingBoxAsync())!;
        var rail = (await page.Locator(".docs-article__rail").BoundingBoxAsync())!;
        var lead = (await page.Locator(".docs-lead").BoundingBoxAsync())!;
        var code = (await page.Locator(".docs-article__body > .docs-code, .docs-example").First.BoundingBoxAsync())!;

        Assert.Equal(60 * 16, body.Width, 1);
        Assert.Equal(body.X - article.X, article.X + article.Width - rail.X - rail.Width, 1);
        Assert.True(rail.X - body.X - body.Width <= 3 * 16 + 1, "The contents should sit beside the column.");
        Assert.True(lead.Width is >= 36 * 16 and <= 44 * 16,
            $"A paragraph should be 36rem to 44rem wide, about 65 to 80 characters a line, but is {lead.Width}px.");
        Assert.Equal(body.Width, code.Width, 1);
    }

    // The demo's links pick its views by the address's query, so following them stays on this page.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DashboardRecipe_ShouldShowTheViewEachLinkPicks_WhenItsLinksAreFollowed(string browser)
    {
        var page = await OpenDocsAsync(browser, "recipes/dashboard");
        var bookings = page.GetByRole(AriaRole.Link, new() { Name = "Bookings" });
        var huts = page.GetByRole(AriaRole.Link, new() { Name = "Huts" });

        await bookings.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Bookings", Level = 3 })).ToBeVisibleAsync();
        await huts.ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex(@"/recipes/dashboard\?view=huts$"));
        await Expect(huts).ToHaveAttributeAsync("aria-current", "page");
        await Expect(bookings).Not.ToHaveAttributeAsync("aria-current", "page");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Huts", Level = 3 })).ToBeVisibleAsync();
    }

    // The demo's links change only the query: a path change makes Blazor scroll to the top, and with fragment-only
    // links the second click wouldn't reach the demo.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NavRowExample_ShouldMarkEachViewAndKeepThePagesPlace_WhenItsLinksAreFollowed(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/app-shell");
        var row = page.GetByRole(AriaRole.Navigation, new() { Name = "Trip" });
        var notes = row.GetByRole(AriaRole.Link, new() { Name = "Notes" });
        var plan = row.GetByRole(AriaRole.Link, new() { Name = "Plan" });
        await notes.ScrollIntoViewIfNeededAsync();
        var place = await page.EvaluateAsync<double>("() => window.scrollY");

        await notes.ClickAsync();
        await Expect(notes).ToHaveAttributeAsync("aria-current", "page");
        await plan.ClickAsync();

        await Expect(plan).ToHaveAttributeAsync("aria-current", "page");
        Assert.Equal(place, await page.EvaluateAsync<double>("() => window.scrollY"));
    }

    // The demo's links keep the address's fragment, which Blazor scrolls to after a navigation.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NavRowExample_ShouldKeepThePagesPlace_WhenTheAddressNamesASection(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/app-shell#top-navigation");
        await Expect(page.Locator("#top-navigation")).ToBeInViewportAsync();
        var notes = page.GetByRole(AriaRole.Navigation, new() { Name = "Trip" })
            .GetByRole(AriaRole.Link, new() { Name = "Notes" });
        await Expect(notes).ToHaveAttributeAsync("href", new Regex("#top-navigation$"));
        await notes.ScrollIntoViewIfNeededAsync();
        var place = await page.EvaluateAsync<double>("() => window.scrollY");

        await notes.ClickAsync();

        await Expect(notes).ToHaveAttributeAsync("aria-current", "page");
        Assert.Equal(place, await page.EvaluateAsync<double>("() => window.scrollY"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DeleteRecipe_ShouldMoveFocusToTheList_WhenADeleteIsConfirmed(string browser)
    {
        var page = await OpenDocsAsync(browser, "recipes/confirm-and-delete");

        await page.GetByRole(AriaRole.Button, new() { Name = "Delete Cedar Flats" }).ClickAsync();
        await page.GetByRole(AriaRole.Alertdialog).GetByRole(AriaRole.Button, new() { Name = "Delete" }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Group, new() { Name = "Saved trails" })).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Delete Cedar Flats" })).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task GettingStarted_ShouldOpenADialogAndThenAToast_WhenTheSetupIsChecked(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/getting-started");

        await page.GetByRole(AriaRole.Button, new() { Name = "Check the setup" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Is this dialog showing?" });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Yes" }).ClickAsync();

        await Expect(dialog).ToBeHiddenAsync();
        await page.Tb().Toasts.WaitForAsync("Trailblazor is set up.");
    }

    // CodeBlockTests covers the spans; this checks only that the stylesheet colors them.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CodeBlock_ShouldColorTokensApartFromPlainText_WhenItShowsRazor(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/getting-started");
        var code = page.GetByRole(AriaRole.Region, new() { Name = "Check your setup" });

        var colors = await code.EvaluateAsync<string[]>("""
            pre => ['tag', 'attribute', 'string', 'keyword'].map(kind => getComputedStyle(
                pre.querySelector(`.docs-code__${kind}`)).color).concat(getComputedStyle(pre).color)
            """);

        Assert.Equal(colors.Length, colors.Distinct().Count());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ComponentPage_ShouldListItsSectionsBesideIt_WhenTheScreenIsWide(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/tree-view",
            new() { ViewportSize = new() { Width = 1600, Height = 900 } });
        var contents = page.GetByRole(AriaRole.Navigation, new() { Name = "On this page" });
        await Expect(contents).ToHaveAttributeAsync("data-ready", "");

        await Expect(contents.GetByRole(AriaRole.Link)).ToHaveTextAsync(["Try it", "Usage", "Filter, select and open",
            "Showing the children of a match", "Multiple selection", "Checkboxes", "Independent checks", "Disabled rows",
            "Item template", "Row classes and attributes", "Rows that read page state", "Items that change often",
            "Flat data", "Keeping state when data reloads", "Type-ahead", "Children that load when opened",
            "Open rows on a prerendered page", "Empty", "Move and insert", "Moving without dragging",
            "Custom move buttons", "Preventing drops into a row", "Drop onto a row", "Different drops on different rows",
            "Moving rows to and from other lists", "Rename in place", "Row context menu", "Sizes",
            "Many rows", "Content instead of rows", "Storing open state on your items", "Built-in text", "Accessibility",
            "Notes and limitations", "Telemetry", "Design tokens", "Testing", "Related"]);
        await contents.GetByRole(AriaRole.Link, new() { Name = "Many rows" }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Many rows", Level = 2 })).ToBeInViewportAsync();
        await Expect(contents.GetByRole(AriaRole.Link, new() { Name = "Many rows" }))
            .ToHaveAttributeAsync("aria-current", "location");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ComponentPage_ShouldShowOnlyTheGroupInView_WhenItsContentsAreGrouped(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/data-grid",
            new() { ViewportSize = new() { Width = 1600, Height = 900 } }, everyDemo: false);
        var contents = page.GetByRole(AriaRole.Navigation, new() { Name = "On this page" });
        await Expect(contents).ToHaveAttributeAsync("data-ready", "");
        await Expect(contents.GetByRole(AriaRole.Link, new() { Name = "Edit rows" })).ToBeHiddenAsync();

        await contents.GetByRole(AriaRole.Link, new() { Name = "Editing" }).ClickAsync();

        await Expect(contents.GetByRole(AriaRole.Link, new() { Name = "Edit rows" })).ToBeVisibleAsync();
        await Expect(contents.GetByRole(AriaRole.Link, new() { Name = "Filter menu" })).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ComponentPage_ShouldKeepItsContentsInReach_WhenANarrowScreenIsScrolled(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/tree-view",
            new() { ViewportSize = new() { Width = 390, Height = 844 } }, everyDemo: false);
        var contents = page.GetByRole(AriaRole.Navigation, new() { Name = "On this page" });
        var bar = page.GetByText("On this page");
        var section = page.Locator("#many-rows");
        await Expect(contents).ToBeHiddenAsync();
        await section.EvaluateAsync("section => section.scrollIntoView()");
        var top = await section.EvaluateAsync<double>("section => section.getBoundingClientRect().top");

        // A click through the locator would scroll the page first, in WebKit, since the bar is in its scroll padding.
        var box = (await bar.BoundingBoxAsync())!;
        await page.Mouse.ClickAsync(box.X + 20, box.Y + box.Height / 2);
        await Expect(contents.GetByRole(AriaRole.Link, new() { Name = "Many rows" })).ToBeInViewportAsync();
        Assert.Equal(top, await section.EvaluateAsync<double>("section => section.getBoundingClientRect().top"), 2.0);
        await contents.GetByRole(AriaRole.Link, new() { Name = "Checkboxes" }).ClickAsync();

        var heading = page.GetByRole(AriaRole.Heading, new() { Name = "Checkboxes" });
        await Expect(contents).ToBeHiddenAsync();
        await Expect(heading).ToBeFocusedAsync();
        await Expect(heading).ToBeInViewportAsync();
        await Expect(bar).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContentsBar_ShouldOpenAtTheCurrentSectionsLink_WhenALongPageIsOpenedAtASection(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/data-grid#labels",
            new() { ViewportSize = new() { Width = 390, Height = 844 } }, everyDemo: false);
        var current = page.Locator(".docs-article__panel a[aria-current]");
        await Expect(current).ToHaveAttributeAsync("data-target", "labels");

        await page.Locator(".docs-article__folded > summary").ClickAsync();

        await Expect(current).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContentsBar_ShouldKeepTheFocusedLinkAndThePageInPlace_WhenTabbedBackward(string browser)
    {
        Assert.SkipWhen(browser == "webkit", "WebKit, as Safari does by default, leaves links out of Tab.");
        var page = await OpenDocsAsync(browser, "components/tree-view",
            new() { ViewportSize = new() { Width = 390, Height = 844 } }, everyDemo: false);
        var links = page.Locator(".docs-article__panel nav").GetByRole(AriaRole.Link);
        var section = page.Locator("#many-rows");
        await section.EvaluateAsync("section => section.scrollIntoView()");
        await page.Locator(".docs-article__folded > summary").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await links.Last.FocusAsync();
        var top = await section.EvaluateAsync<double>("section => section.getBoundingClientRect().top");

        for (var index = await links.CountAsync() - 2; index >= 0; index--)
        {
            await page.Keyboard.PressAsync("Shift+Tab");
            await Expect(links.Nth(index)).ToBeFocusedAsync();
            await Expect(links.Nth(index)).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        Assert.Equal(top, await section.EvaluateAsync<double>("section => section.getBoundingClientRect().top"), 2.0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContentsBar_ShouldCloseAndTakeFocusBack_WhenEscapeIsPressed(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/telemetry",
            new() { ViewportSize = new() { Width = 390, Height = 844 } });
        var contents = page.GetByRole(AriaRole.Navigation, new() { Name = "On this page" });
        var bar = page.Locator(".docs-article__folded > summary");
        await bar.ClickAsync();
        await contents.GetByRole(AriaRole.Link).First.FocusAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(contents).ToBeHiddenAsync();
        await Expect(bar).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContentsBar_ShouldClose_WhenThePageIsPressedBesideIt(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/telemetry",
            new() { ViewportSize = new() { Width = 390, Height = 844 } });
        var contents = page.GetByRole(AriaRole.Navigation, new() { Name = "On this page" });
        await page.Locator(".docs-article__folded > summary").ClickAsync();
        await Expect(contents).ToBeVisibleAsync();

        // A drag that starts in the contents, as over some of their text, isn't a press on the page.
        var panel = (await page.Locator(".docs-article__panel").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(panel.X + 4, panel.Y + 10);
        await page.Mouse.DownAsync();
        await page.Locator("h1").HoverAsync();
        await page.Mouse.UpAsync();
        await Expect(contents).ToBeVisibleAsync();

        await page.Locator("h1").ClickAsync();

        await Expect(contents).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Preview_ShouldLoadTheIconPack_WhenTheIconExampleIsOpenedOnItsOwn(string browser)
    {
        var page = await OpenDocsAsync(browser, "preview/icon/icon-sets");

        await Expect(page.GetByRole(AriaRole.Main).Locator("svg").First).ToBeVisibleAsync();
        await Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
    }

    public static TheoryData<string, string> IconButtonAddresses => new(
        from browser in AllBrowsers.Names
        from path in new[] { "components/icon-button", "preview/icon-button/mixed" }
        select (browser, path));

    [Theory, MemberData(nameof(IconButtonAddresses))]
    public async Task IconButtonPage_ShouldLoadTheIconPack_WhenOpenedDirectly(string browser, string path)
    {
        var page = await OpenDocsAsync(browser, path);

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Bold" })).ToBeVisibleAsync();
        await Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Preview_ShouldShowTheExampleWithoutTheSite_WhenASectionIsOpenedOnItsOwn(string browser)
    {
        var page = await OpenDocsAsync(browser, "preview/tree-view/many-rows");

        await Expect(page.GetByRole(AriaRole.Tree, new() { Name = "Trail atlas" })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Contents" })).ToHaveCountAsync(0);
        await Expect(page).ToHaveTitleAsync("Many rows · Tree view · Trailblazor");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Site_ShouldOpenEveryComponentPage_WhenEachIsChosenFromTheList(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/getting-started");
        var nav = page.GetByRole(AriaRole.Navigation, new() { Name = "Contents" });

        foreach (var title in Titles)
        {
            await nav.GetByRole(AriaRole.Link, new() { Name = title, Exact = true }).ClickAsync();

            await Expect(PageTitle(page)).ToHaveTextAsync(title);
            // Not text: an example can be all icons.
            await Expect(page.Locator(".docs-example__demo > *")).Not.ToHaveCountAsync(0);
        }

        await Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
    }

    [Theory, MemberData(nameof(PagesInBothThemes))]
    public async Task Site_ShouldHaveNoAccessibilityViolations_WhenOpenedInTheme(string browser, string path,
        string theme)
    {
        var page = await OpenDocsAsync(browser, path);
        await SetThemeAsync(page, theme);

        var result = await page.RunAxe(AxeTests.WcagAA);

        Assert.Empty(result.Violations.Select(violation =>
            $"{violation.Id}: {string.Join(", ", violation.Nodes.Select(node => node.Target))}"));
    }

    [Theory, MemberData(nameof(DirectionSensitivePages))]
    public async Task Site_ShouldHaveNoAccessibilityViolations_WhenOpenedRightToLeft(string browser, string path)
    {
        var page = await OpenDocsAsync(browser, path);
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        var violations = new List<string>();

        foreach (var theme in new[] { "light", "dark" })
        {
            await SetThemeAsync(page, theme);
            violations.AddRange((await page.RunAxe(AxeTests.WcagAA)).Violations.Select(violation =>
                $"{theme} {violation.Id}: {string.Join(", ", violation.Nodes.Select(node => node.Target))}"));
        }

        Assert.Empty(violations);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ApiPage_ShouldScrollToTheMemberBelowTheHeader_WhenItsAnchorIsOpened(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/data-grid/api#tbdatagrid-refreshasync");
        var row = page.Locator("tr#tbdatagrid-refreshasync");

        await Expect(row).ToBeInViewportAsync();
        var header = (await page.Locator(".docs-header").BoundingBoxAsync())!;
        Assert.True((await row.BoundingBoxAsync())!.Y >= header.Y + header.Height, "The row is under the header.");
    }

    public static TheoryData<string, string, string, string> PhoneApiTables => new(
        from browser in AllBrowsers.Names
        from table in new[]
        {
            ("components/data-grid/api", "tr#tbdatagrid-items", "The rows, held in memory"),
            ("guides/browser", "tr#ibrowserservice-scrollintoviewasync", "Scrolls"),
        }
        select (browser, table.Item1, table.Item2, table.Item3));

    [Theory, MemberData(nameof(PhoneApiTables))]
    public async Task ApiPage_ShouldShowEachDescriptionWithoutScrolling_WhenTheScreenIsAPhone(string browser,
        string path, string row, string text)
    {
        var page = await OpenDocsAsync(browser, path, new() { ViewportSize = new() { Width = 390, Height = 844 } });
        var member = page.Locator(row);
        await Expect(member).ToBeVisibleAsync();

        Assert.True(await page.Locator(".docs-api--members").EvaluateAllAsync<bool>(
            "regions => regions.every(region => region.scrollWidth <= region.clientWidth)"),
            "A member table should fit a phone without scrolling sideways.");
        var name = member.GetByRole(AriaRole.Rowheader);
        var description = member.GetByRole(AriaRole.Cell).Last;
        await Expect(description).ToContainTextAsync(text);
        // Stacked under the name, the description starts where the name does rather than in a squeezed column.
        Assert.Equal((await name.BoundingBoxAsync())!.X, (await description.BoundingBoxAsync())!.X, 1);
        Assert.Empty((await page.RunAxe(AxeTests.WcagAA)).Violations.Select(violation => violation.Id));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SkipLink_ShouldShowAndMoveFocusToTheContent_WhenFollowed(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/button");
        var skip = page.GetByRole(AriaRole.Link, new() { Name = "Skip to content" });

        await skip.FocusAsync();
        await Expect(skip).ToBeInViewportAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Locator("main#main")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HeadingLink_ShouldShowOnlyWhileItsHeadingIsHoveredOrItHasFocus_WhenThePointerCanHover(
        string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/testing");
        var link = page.GetByRole(AriaRole.Link, new() { Name = "Link to Set up bUnit" });
        await Expect(link).ToHaveCSSAsync("opacity", "0");

        await page.Locator("h2#bunit").HoverAsync();
        await Expect(link).ToHaveCSSAsync("opacity", "1");
        await page.Locator("h1").HoverAsync();
        await Expect(link).ToHaveCSSAsync("opacity", "0");
        await link.FocusAsync();

        await Expect(link).ToHaveCSSAsync("opacity", "1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SectionLink_ShouldScrollTheSectionsRuleClearOfTheHeader_WhenFollowed(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/button");

        await page.Locator(".docs-article__rail").GetByRole(AriaRole.Link, new() { Name = "Accessibility" }).ClickAsync();

        // The table of contents scrolls smoothly, so the page has arrived once two frames in a row share a position.
        await page.WaitForFunctionAsync("""
            () => {
                const y = window.scrollY, settled = y > 0 && y === window.lastScrollY;
                window.lastScrollY = y;
                return settled;
            }
            """);
        Assert.True(await page.EvaluateAsync<bool>("""
            () => document.getElementById('accessibility').parentElement.getBoundingClientRect().top
                >= document.querySelector('.docs-header').getBoundingClientRect().bottom
            """), "The section's rule should show below the header, not behind it.");
    }

    // SiteTests covers what the suggestions say and where choosing one goes; these need the browser's keys.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SearchBox_ShouldListResultsAsYouTypeAndOpenOneChosenWithTheKeys_WhenAWordIsTyped(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/testing");
        var search = page.GetByRole(AriaRole.Combobox, new() { Name = "Search" });
        await Expect(search).ToHaveAttributeAsync("data-ready", "");

        await search.PressSequentiallyAsync("set up bunit");
        await Expect(page.GetByRole(AriaRole.Option).First).ToContainTextAsync("Testing › Set up bUnit");
        await search.PressAsync("ArrowDown");
        await search.PressAsync("Enter");

        // Choosing a section of the page that's already open changes only the fragment, and the field still empties.
        await Expect(page).ToHaveURLAsync(new Regex("/guides/testing#bunit$"));
        await Expect(search).ToHaveValueAsync("");
    }

    // The form can submit before the field settles what was typed, so this checks the event order a real browser uses.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SearchBox_ShouldOpenTheResultsForWhatWasTyped_WhenEnterIsPressedWithNoSuggestionActive(
        string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/testing");
        var search = page.GetByRole(AriaRole.Combobox, new() { Name = "Search" });
        await Expect(search).ToHaveAttributeAsync("data-ready", "");
        await search.PressSequentiallyAsync("focus trap");

        await search.PressAsync("Enter");

        await Expect(page).ToHaveURLAsync(new Regex("/search\\?q=focus%20trap$"));
        await Expect(page.Locator(".docs-lead[role=status]")).ToContainTextAsync("match “focus trap”");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SearchBox_ShouldKeepTheActiveSuggestionInView_WhenTheArrowsGoBackUp(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/forms");
        var suggestions = page.GetByRole(AriaRole.Option);
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Search" }).FillAsync("grid");
        await Expect(suggestions.Last).ToBeAttachedAsync();
        var count = await suggestions.CountAsync();

        for (var press = 0; press < count; press++)
        {
            await page.Keyboard.PressAsync("ArrowDown");
        }

        await Expect(suggestions.Last).ToHaveAttributeAsync("data-active", "");
        for (var press = 1; press < count; press++)
        {
            await page.Keyboard.PressAsync("ArrowUp");
        }

        await Expect(suggestions.First).ToHaveAttributeAsync("data-active", "");
        await Expect(suggestions.First).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SearchBox_ShouldTakeFocus_WhenSlashOrControlKIsPressedOutsideAField(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/testing");
        var search = page.GetByRole(AriaRole.Combobox, new() { Name = "Search" });
        var phone = await OpenDocsAsync(browser, "guides/testing",
            new() { ViewportSize = new() { Width = 390, Height = 844 } });
        var phoneSearch = phone.GetByRole(AriaRole.Combobox, new() { Name = "Search" });
        await Expect(page.Locator("html[data-shortcuts]")).ToHaveCountAsync(1);
        await Expect(phone.Locator("html[data-shortcuts]")).ToHaveCountAsync(1);
        await Expect(search).ToHaveAttributeAsync("aria-keyshortcuts",
            OperatingSystem.IsMacOS() ? "/ Meta+K" : "/ Control+K");

        await page.Keyboard.PressAsync("/");
        await Expect(search).ToBeFocusedAsync();
        await Expect(search).ToHaveValueAsync("");
        await page.Keyboard.PressAsync("/");
        await Expect(search).ToHaveValueAsync("/");
        await Expect(phoneSearch).ToBeHiddenAsync();
        await phone.Keyboard.PressAsync("ControlOrMeta+k");

        await Expect(phoneSearch).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SearchBox_ShouldLeaveControlKToThePagesCommandPalette_WhenThePageShowsOne(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/command-palette");
        await Expect(page.Locator("html[data-shortcuts]")).ToHaveCountAsync(1);
        await Expect(page.Locator("[data-command-palette='Command palette'] [data-part=hotkey]"))
            .ToHaveAttributeAsync("data-ready", "Mod+K");

        await page.Keyboard.PressAsync("ControlOrMeta+k");

        await Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Command palette" })).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Search" })).Not.ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SearchBox_ShouldLeaveControlKToTheFieldsAndTakeCommandK_WhenTheDeviceIsAMac(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/testing");
        var search = page.GetByRole(AriaRole.Combobox, new() { Name = "Search" });
        var errors = new List<string>();
        page.PageError += (_, error) => errors.Add(error);
        await Expect(page.Locator("html[data-shortcuts]")).ToHaveCountAsync(1);
        await page.EvaluateAsync("() => Object.defineProperty(navigator, 'platform', { get: () => 'MacIntel' })");
        await page.EvaluateAsync("() => Object.defineProperty(navigator, 'userAgentData', { get: () => undefined })");
        // Autofill sends keydown events without a key.
        await page.EvaluateAsync("() => document.dispatchEvent(new Event('keydown'))");

        // dispatchEvent runs the listener synchronously, so defaultPrevented shows at once whether it took the key.
        Assert.False(await TakesAsync("ctrlKey"));
        Assert.True(await TakesAsync("metaKey"));
        await page.Keyboard.PressAsync("Meta+k");

        await Expect(search).ToBeFocusedAsync();
        Assert.Empty(errors);

        Task<bool> TakesAsync(string modifier) => page.EvaluateAsync<bool>($$"""
            () => {
                const key = new KeyboardEvent('keydown',
                    { key: 'k', {{modifier}}: true, bubbles: true, cancelable: true });
                document.body.dispatchEvent(key);
                return key.defaultPrevented;
            }
            """);
    }

    [Theory, MemberData(nameof(BrowsersInBothThemes))]
    public async Task Site_ShouldHaveNoAccessibilityViolations_WhenSearchSuggestionsAreOpen(string browser,
        string theme)
    {
        var page = await OpenDocsAsync(browser, "guides/testing");
        await SetThemeAsync(page, theme);
        var search = page.GetByRole(AriaRole.Combobox, new() { Name = "Search" });
        await Expect(search).ToHaveAttributeAsync("data-ready", "");
        await search.PressSequentiallyAsync("dialog");
        await Expect(page.GetByRole(AriaRole.Option, new() { Disabled = false }).First).ToBeVisibleAsync();

        var result = await page.RunAxe(AxeTests.WcagAA);

        Assert.Empty(result.Violations.Select(violation =>
            $"{violation.Id}: {string.Join(", ", violation.Nodes.Select(node => node.Target))}"));
    }

    [Fact]
    public async Task Site_ShouldServeEachPageAsMarkdownAndAnIndexOfThem_WhenPublished()
    {
        using var client = new HttpClient { BaseAddress = Fixture.DocsAddress };

        var cancel = TestContext.Current.CancellationToken;

        var index = await client.GetStringAsync("llms.txt", cancel);
        using var select = await client.GetAsync("components/select.md", cancel);

        Assert.StartsWith("# Trailblazor\n", index);
        Assert.Contains("(https://trailblazor.dev/components/select.md)", index);
        Assert.StartsWith("# Select\n", await select.Content.ReadAsStringAsync(cancel));
        Assert.Contains("# Getting started\n", await client.GetStringAsync("llms-full.txt", cancel));
    }

    // A deep link answers with the page's own index.html, after the redirect that adds the trailing slash, and the
    // app then starts on that page.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DeepLink_ShouldAnswerWithThePagesOwnTitleAndStartTheAppThere_WhenOpened(string browser)
    {
        using var client = new HttpClient { BaseAddress = Fixture.DocsAddress };
        using var response = await client.GetAsync("components/tree-view", TestContext.Current.CancellationToken);

        var page = await OpenDocsAsync(browser, "components/tree-view");

        Assert.Equal((HttpStatusCode.OK, "/components/tree-view/"),
            (response.StatusCode, response.RequestMessage!.RequestUri!.AbsolutePath));
        Assert.Contains("<title>Tree view · Trailblazor</title>",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        await Expect(page.Locator(".docs-main h1").First).ToHaveTextAsync("Tree view");
        await Expect(page).ToHaveTitleAsync("Tree view · Trailblazor");
    }

    // The site's links have no trailing slash, so with one left in the address, Blazor took a link to a section of the
    // page for another page and scrolled to the top.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SectionLink_ShouldJumpToTheSectionWithoutScrollingToTheTop_WhenThePageOpensWithATrailingSlash(
        string browser)
    {
        // The section's heading sits at the top of the view, where a link to it scrolls.
        const string AtTheTop = """
            () => {
                const heading = document.getElementById('moving-focus');
                const offset = parseFloat(getComputedStyle(document.documentElement).scrollPaddingTop)
                    + parseFloat(getComputedStyle(heading).scrollMarginBlockStart);
                return Math.abs(heading.getBoundingClientRect().top - offset) < 2;
            }
            """;
        var page = await OpenDocsAsync(browser, "components/link/");
        var link = page.GetByRole(AriaRole.Link, new() { Name = "Trail map" });
        await link.ScrollIntoViewIfNeededAsync();
        // A link to another page starts the progress bar, so a bar that never starts shows the link stayed on the page.
        await page.EvaluateAsync("""
            () => {
                window.scrolls = [];
                addEventListener('scroll', () => scrolls.push(scrollY));
                window.loading = false;
                new MutationObserver(() => window.loading ||= 'loading' in document.documentElement.dataset)
                    .observe(document.documentElement, { attributes: true, attributeFilter: ['data-loading'] });
            }
            """);

        await link.ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex("/components/link#moving-focus$"));
        await page.WaitForFunctionAsync(AtTheTop);
        Assert.DoesNotContain(0, await page.EvaluateAsync<double[]>("() => window.scrolls"));
        Assert.False(await page.EvaluateAsync<bool>("() => window.loading"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DeepLink_ShouldOpenAtTheSectionWithItsDemo_WhenItHasATrailingSlashAndAFragment(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/link/#moving-focus", everyDemo: false);

        await Expect(page).ToHaveURLAsync(new Regex("/components/link#moving-focus$"));
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Trail map" })).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DeepLink_ShouldDropTheOpenedPagesHeadTags_WhenTheAppGoesToAnotherPage(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/tree-view");
        await Expect(page.Locator("link[rel=canonical]"))
            .ToHaveAttributeAsync("href", "https://trailblazor.dev/components/tree-view/");

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Site" })
            .GetByRole(AriaRole.Link, new() { Name = "Get started" }).ClickAsync();

        await Expect(page.Locator(".docs-main h1").First).ToHaveTextAsync("Getting started");
        await Expect(page).ToHaveTitleAsync("Getting started · Trailblazor");
        await Expect(page.Locator("head").Locator("link[rel=canonical], link[rel=alternate], meta[name=description], "
            + "meta[property^='og:']")).ToHaveCountAsync(0);
    }

    // PageMarkdownTests covers what is copied and said; this checks the clipboard and the tab a browser opens.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ComponentPage_ShouldCopyThePageAsMarkdown_WhenCopyIsClicked(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/select", browser == "chromium"
            ? new() { Permissions = ["clipboard-read", "clipboard-write"] } : null);
        var copy = page.GetByRole(AriaRole.Button, new() { Name = "Copy page as Markdown" });

        await copy.ClickAsync();
        await Expect(page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Copied the page as Markdown." }))
            .ToHaveCountAsync(1);
        var popup = await page.RunAndWaitForPopupAsync(() =>
            page.GetByRole(AriaRole.Link, new() { Name = "View as Markdown" }).ClickAsync());

        await Expect(popup).ToHaveURLAsync(new Regex("/components/select\\.md$"));
        if (browser == "chromium")
        {
            // The clipboard may turn the line breaks into the system's own.
            Assert.StartsWith("# Select", await page.EvaluateAsync<string>("() => navigator.clipboard.readText()"));
        }
    }

    // SiteTests covers the switch's state; this checks the page mirroring and the choice outlasting a reload.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task LookSwitcher_ShouldMirrorThePageAndRememberIt_WhenRightToLeftIsChosen(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/slider");
        var rightToLeft = page.GetByRole(AriaRole.Button, new() { Name = "Right to left" });
        var contents = page.GetByRole(AriaRole.Navigation, new() { Name = "Contents" });

        await rightToLeft.ClickAsync();
        await Expect(page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        Assert.True((await contents.BoundingBoxAsync())!.X > (await page.Locator("main").BoundingBoxAsync())!.X,
            "The contents should move to the right of the page.");
        await Expect(page.Locator(".docs-article p code").First).ToHaveCSSAsync("direction", "ltr");
        await Expect(page.Locator(".docs-source").First).ToHaveCSSAsync("direction", "ltr");
        await page.ReloadAsync();

        await Expect(page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(rightToLeft).ToHaveAttributeAsync("aria-pressed", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Browser_ShouldFollowTheViewportAndDownloadTheList_WhenUsed(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/browser");
        var viewport = page.GetByText("Your window is");

        await page.SetViewportSizeAsync(700, 500);
        await Expect(viewport).ToHaveTextAsync("Your window is 700 by 500 pixels, at the Sm breakpoint.");
        var download = await page.RunAndWaitForDownloadAsync(() =>
            page.GetByRole(AriaRole.Button, new() { Name = "Download the list" }).ClickAsync());

        Assert.Equal("packing-list.csv", download.SuggestedFilename);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Telemetry_ShouldCountTheDemoMenusOpensAndItsItemsChosen_WhenOpenedByPointerAndKey(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/telemetry");
        var counts = page.GetByTestId("telemetry-counts");
        var more = page.GetByRole(AriaRole.Button, new() { Name = "More", Exact = true });
        await Expect(more).ToHaveAttributeAsync("aria-expanded", "false");

        // The menu reports an open from its toggle event, which an Escape pressed straight after could beat.
        await more.ClickAsync();
        await Expect(more).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("Escape");
        await Expect(more).ToHaveAttributeAsync("aria-expanded", "false");
        await more.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Duplicate" }).ClickAsync();

        await Expect(Counts("more-actions")).ToHaveTextAsync(["1", "2"]);
        await Expect(Counts("duplicate")).ToHaveTextAsync(["0", "1"]);
        await Expect(counts.Locator("tbody tr").Filter(new() { HasText = "rename" })).ToHaveCountAsync(0);

        ILocator Counts(string name) => counts.Locator("tbody tr").Filter(new() { HasText = name }).Locator("td");
    }

    // SiteTests covers the buttons' state; this checks only that the stylesheet hides and shows what they open.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Header_ShouldKeepTheRestHiddenUntilAskedFor_WhenTheScreenIsAPhone(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/getting-started",
            new() { ViewportSize = new() { Width = 390, Height = 844 } });
        var contents = page.GetByRole(AriaRole.Navigation, new() { Name = "Contents" });
        var site = page.GetByRole(AriaRole.Navigation, new() { Name = "Site" });
        var search = page.GetByRole(AriaRole.Combobox, new() { Name = "Search" });
        await Expect(contents).ToBeHiddenAsync();
        await Expect(site).ToBeHiddenAsync();
        await Expect(search).ToBeHiddenAsync();
        await Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Palette" })).ToBeHiddenAsync();
        var menu = page.GetByRole(AriaRole.Button, new() { Name = "Menu", Exact = true });
        var row = (await menu.BoundingBoxAsync())!.Y;

        await menu.ClickAsync();
        await Expect(contents.GetByRole(AriaRole.Link, new() { Name = "Menu", Exact = true })).ToBeVisibleAsync();
        Assert.Equal(row, (await menu.BoundingBoxAsync())!.Y, 1);
        await Expect(site.GetByRole(AriaRole.Link, new() { Name = "Get started" })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Palette" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();

        await Expect(search).ToBeFocusedAsync();
        await Expect(site).ToBeHiddenAsync();
        // The field fills the row inside the header's 16px padding.
        Assert.InRange((await page.Locator("#docs-search > .tb-field").BoundingBoxAsync())!.Width, 357, 359);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Header_ShouldShowItsBrandsNameOnlyWhereItFits_WhenTheWindowIsNarrow(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/button",
            new() { ViewportSize = new() { Width = 320, Height = 800 } });
        var brand = page.GetByRole(AriaRole.Link, new() { Name = "Trailblazor", Exact = true });
        await Expect(brand).ToBeVisibleAsync();
        // Whether the middle of the name can be seen. A name with no room beside the buttons wraps below the mark,
        // where the link cuts it off.
        const string ShowsItsName = """
            brand => {
                const name = brand.querySelector('.docs-brand__name').getBoundingClientRect();
                const [across, down] = [name.left + name.width / 2, name.top + name.height / 2];
                return brand.contains(document.elementFromPoint(across, down));
            }
            """;

        Assert.False(await brand.EvaluateAsync<bool>(ShowsItsName));
        await page.SetViewportSizeAsync(480, 800);
        Assert.True(await brand.EvaluateAsync<bool>(ShowsItsName));
        // With room to spare the link ends where its name does, and doesn't take clicks meant for the bare header.
        Assert.True(await brand.EvaluateAsync<bool>("""
            brand => brand.getBoundingClientRect().right
                - brand.querySelector('.docs-brand__name').getBoundingClientRect().right < 1
            """));
    }

    public static TheoryData<string, string, int> HeaderWidths => new(
        from browser in AllBrowsers.Names
        from screen in new[] { (Path: "components/button", Width: 320), (Path: "components/button", Width: 360),
            (Path: "components/button", Width: 390),
            (Path: "components/button", Width: 1000), (Path: "components/button", Width: 1160),
            (Path: "", Width: 320), (Path: "", Width: 1160), (Path: "", Width: 1280), (Path: "", Width: 1440) }
        select (browser, screen.Path, screen.Width));

    [Theory, MemberData(nameof(HeaderWidths))]
    public async Task Header_ShouldStayOneRowHighAtTheTop_WhenThePageIsScrolled(string browser, string path, int width)
    {
        var page = await OpenDocsAsync(browser, path, new() { ViewportSize = new() { Width = width, Height = 800 } });
        var header = page.Locator(".docs-header");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Trailblazor", Exact = true })).ToBeVisibleAsync();

        await page.EvaluateAsync("() => window.scrollTo(0, document.body.scrollHeight)");

        await Expect(header).ToBeInViewportAsync();
        var box = (await header.BoundingBoxAsync())!;
        Assert.Equal(0, box.Y, 1);
        // The brand row is 4rem, or 4.5rem from 1,280px; a second row would be at least as tall again.
        Assert.InRange(box.Height, 60, 75);
        // A row too wide for the window would spill sideways rather than wrap.
        Assert.True(await page.EvaluateAsync<bool>("""
            () => document.querySelector('.docs-header__inner').scrollWidth
                <= document.querySelector('.docs-header__inner').clientWidth
                && document.documentElement.scrollWidth <= document.documentElement.clientWidth
            """), "The header's row should fit the window.");
    }

    [Theory, MemberData(nameof(BrowsersInBothDirections))]
    public async Task Header_ShouldLineUpWithTheHomePagesSections_WhenTheWindowIsWide(string browser, string direction)
    {
        var page = await OpenDocsAsync(browser, "", new() { ViewportSize = new() { Width = 1440, Height = 900 } });
        await page.EvaluateAsync("direction => document.documentElement.dir = direction", direction);

        foreach (var width in new[] { 1440, 2560 })
        {
            await page.SetViewportSizeAsync(width, 900);
            var header = (await page.Locator(".docs-header__inner").EvaluateAsync<double[]>(Edges))!;
            var section = (await page.Locator(".docs-hero__grid").EvaluateAsync<double[]>(Edges))!;
            Assert.Equal(section[0], header[0], 1);
            Assert.Equal(section[1], header[1], 1);
        }
    }

    // The left edge of an element's leftmost visible child and the right edge of its rightmost one.
    private const string Edges = """
        element => {
            const boxes = [...element.children].filter(child => child.offsetWidth > 0)
                .map(child => child.getBoundingClientRect());
            return [Math.min(...boxes.map(box => box.left)), Math.max(...boxes.map(box => box.right))];
        }
        """;

    public static TheoryData<string, string> BrowsersInBothDirections => new(
        from browser in AllBrowsers.Names from direction in new[] { "ltr", "rtl" } select (browser, direction));

    [Theory, MemberData(nameof(BrowsersInBothDirections))]
    public async Task Sidebar_ShouldEndAboveTheFooterWithItsLastLinkInView_WhenThePageIsScrolledToTheBottom(
        string browser, string direction)
    {
        var page = await OpenDocsAsync(browser, "components/button",
            new() { ViewportSize = new() { Width = 1440, Height = 900 } });
        var sidebar = page.GetByRole(AriaRole.Navigation, new() { Name = "Contents" });
        await page.EvaluateAsync("direction => document.documentElement.dir = direction", direction);

        await page.EvaluateAsync("() => window.scrollTo(0, document.body.scrollHeight)");
        await sidebar.EvaluateAsync("sidebar => sidebar.scrollTop = sidebar.scrollHeight");

        var footer = (await page.Locator(".docs-footer").BoundingBoxAsync())!;
        Assert.True(footer.Y < 900, "The footer should be in view.");
        var box = (await sidebar.BoundingBoxAsync())!;
        Assert.True(box.Y + box.Height <= footer.Y + 1, "The sidebar should end above the footer.");
        var last = (await sidebar.GetByRole(AriaRole.Link).Last.BoundingBoxAsync())!;
        Assert.True(last.Y >= 0 && last.Y + last.Height <= footer.Y + 1, "The sidebar's last link should be in view.");
    }

    [Theory, MemberData(nameof(PhonePagesInBothThemes))]
    public async Task Site_ShouldHaveNoAccessibilityViolations_WhenThePhoneMenuIsClosedOrOpen(string browser,
        string path, string theme)
    {
        var page = await OpenDocsAsync(browser, path, new() { ViewportSize = new() { Width = 390, Height = 844 } });
        await SetThemeAsync(page, theme);
        var closed = await page.RunAxe(AxeTests.WcagAA);
        await page.GetByRole(AriaRole.Button, new() { Name = "Menu", Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Site" })).ToBeVisibleAsync();

        var open = await page.RunAxe(AxeTests.WcagAA);

        Assert.Empty(Describe("closed", closed).Concat(Describe("open", open)));

        static IEnumerable<string> Describe(string state, AxeResult result) => result.Violations.Select(violation =>
            $"{state} {violation.Id}: {string.Join(", ", violation.Nodes.Select(node => node.Target))}");
    }
}
