using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Bunit;
using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

public class GuideTests : DocsTest
{
    public static TheoryData<string> Guides => new(GuideCatalog.All.Select(guide => guide.Path));

    [Fact]
    public void SecurityGuide_ShouldShowTheSamePolicyInItsMiddleware_WhenOpened()
    {
        var cut = PageAt("guides/security");

        var middleware = cut.FindAll("pre code").Select(code => code.TextContent)
            .Single(code => code.Contains("static string Policy"));
        var directives = Regex.Matches(middleware,
            @"\$?""((?:default|script|style|img|connect|object|base|form)-[^""]*)""")
            .Select(match => match.Groups[1].Value);
        Assert.Equal(ContentSecurityPolicy.Directives("{nonce}"), directives);
    }

    [Theory, MemberData(nameof(Guides))]
    public void Guide_ShouldListEachSectionOnThePageAndKeepItsNotesQuiet_WhenOpened(string path)
    {
        var cut = PageAt(path);
        var sections = cut.FindAll(".docs-article__body > .docs-section > h2");

        var rail = cut.FindAll(".docs-article__rail a");

        Assert.Equal(GuideCatalog.All.Single(guide => guide.Path == path).Title, cut.Find("h1").TextContent.Trim());
        Assert.NotEmpty(sections);
        Assert.Equal(Texts(sections), Texts(rail));
        Assert.Equal(sections.Select(heading => $"#{heading.Id}"),
            rail.Select(link => new Uri(link.GetAttribute("href")!).Fragment));
        // A guide's notes are part of its text, so none is a live region that a screen reader would read out at once.
        Assert.Empty(cut.FindAll(".docs-article__body .tb-alert:not([role=note])"));
    }

    [Theory, MemberData(nameof(Guides))]
    public void GuideText_ShouldReadEachSectionTheGuideShowsWithoutItsMarkup_WhenIndexed(string path)
    {
        var cut = PageAt(path);

        var text = GuideText.Of(GuideCatalog.All.Single(guide => guide.Path == path));

        // The palettes, upgrading and comparison guides build a section for each palette, date or task; search reads
        // those from PaletteCatalog, UpgradeCatalog and PlainAndHelpersCatalog, not from the page's source.
        var shown = cut.FindAll(".docs-article__body > .docs-section > h2").Where(heading =>
            !heading.Id!.StartsWith("palette-", StringComparison.Ordinal)
            && !heading.Id.StartsWith("changes-", StringComparison.Ordinal)
            && PlainAndHelpersCatalog.All.All(task => task.Id != heading.Id));
        // A third-level heading with an id of its own, such as a helper's in the testing guide, starts a section too.
        Assert.Equal(shown.Select(heading => (heading.Id!, heading.TextContent.Trim())),
            text.Sections.Where(section => cut.Find($"#{section.Id}").LocalName == "h2")
                .Select(section => (section.Id, section.Title)));
        // Code the guide shows, such as <TbStack Gap="4">, @bind-Value or Value="@("week")", is text; Razor it runs
        // is not, unless it's an attribute's value.
        Assert.All(text.Sections.Select(section => section.Text).Prepend(text.Intro),
            words => Assert.DoesNotMatch(@"@(?:(?<!=""@)\(|if\b|foreach\b|for\b)|PageTitle|· Trailblazor", words));
    }

    [Fact]
    public void GuideText_ShouldKeepALiteralAt_WhenTheGuideEscapesIt()
    {
        var text = GuideText.Of(GuideCatalog.All.Single(guide => guide.Path == "guides/analyzers"));

        Assert.Contains(text.Sections, section => section.Text.Contains("Use @bind-Value or handle ValueChanged"));
        Assert.Contains(text.Sections, section => section.Text.Contains("Attributes spread with @attributes"));
    }

    [Theory, MemberData(nameof(Guides))]
    public void Guide_ShouldTableTheTypesItsEntryLists_WhenOpened(string path)
    {
        var cut = PageAt(path);

        Assert.Equal(GuideCatalog.All.Single(guide => guide.Path == path).Api.Select(ApiDocs.IdOf),
            cut.FindAll(".docs-api__name > [id]").Select(heading => heading.Id));
    }

    [Theory, MemberData(nameof(Guides))]
    public void Guide_ShouldLinkItsNeighbors_WhenOpened(string path)
    {
        var guides = GuideCatalog.All.ToList();
        var index = guides.FindIndex(guide => guide.Path == path);
        var cut = PageAt(path);

        var pager = cut.Find("nav[aria-label='Previous and next guides']");

        Assert.Equal(index > 0 ? guides[index - 1].Path : null,
            pager.QuerySelector("a[rel=prev]")?.GetAttribute("href"));
        Assert.Equal(index < guides.Count - 1 ? guides[index + 1].Path : null,
            pager.QuerySelector("a[rel=next]")?.GetAttribute("href"));
    }

    [Fact]
    public void GettingStarted_ShouldShowACompleteAppWithTheThemeHeadAndNextSteps_WhenOpened()
    {
        var cut = PageAt("guides/getting-started");

        var app = cut.Find("[role=region][aria-label='App.razor']").TextContent;

        Assert.Contains("<!DOCTYPE html>", app);
        Assert.Contains("<TbThemeHead />", app);
        Assert.Contains("<ImportMap />", app);
        Assert.Contains("<Routes @rendermode=", app);
        var next = cut.Find("#next-steps").ParentElement!.ParentElement!.QuerySelectorAll("a");
        Assert.Superset(
            new HashSet<string?> { "guides/theming", "guides/forms", "guides/testing", "guides/accessibility" },
            next.Select(link => link.GetAttribute("href")).ToHashSet());
    }

    [Fact]
    public void GettingStarted_ShouldShowTheTwoProjectAndStandaloneSetups_WhenOpened()
    {
        var cut = PageAt("guides/getting-started");

        string Code(string label) => cut.Find($"[role=region][aria-label='{label}']").TextContent;

        Assert.Contains("builder.Services.AddTrailblazor();", Code("Program.cs, server project"));
        Assert.Contains("WebAssemblyHostBuilder", Code("Program.cs, client project"));
        Assert.Contains("builder.Services.AddTrailblazor();", Code("Program.cs, client project"));
        Assert.Contains("<Routes @rendermode=\"InteractiveAuto\" />", Code("App.razor, server project"));
        Assert.Contains("<TbRoot />", Code("MainLayout.razor, client project"));
        Assert.Contains("<TbRoot HostRenderMode=\"InteractiveAuto\" />",
            Code("MainLayout.razor, server project, interactivity per page"));
        Assert.Contains("builder.RootComponents.Add<App>(\"#app\");", Code("Program.cs, standalone WebAssembly"));
        Assert.Contains("builder.Services.AddTrailblazor();", Code("Program.cs, standalone WebAssembly"));
        Assert.Contains("theme-head.js", Code("index.html, standalone WebAssembly"));
        Assert.Contains("<TbRoot />", Code("MainLayout.razor, standalone WebAssembly"));
    }

    [Fact]
    public void AnalyzersGuide_ShouldListEveryRuleTheAnalyzerReleases_WhenOpened()
    {
        var releases = Path.Combine(Repository.Root, "src", "Trailblazor.Analyzers");
        var released = new[] { "AnalyzerReleases.Shipped.md", "AnalyzerReleases.Unshipped.md" }
            .SelectMany(file => File.ReadLines(Path.Combine(releases, file)))
            .Select(line => Regex.Match(line, @"^(TB\d+) \|")).Where(match => match.Success)
            .Select(match => match.Groups[1].Value).Order().ToArray();

        var rules = PageAt("guides/analyzers").FindAll("[aria-label='Analyzer rules'] tbody th[scope=row]");

        Assert.NotEmpty(released);
        Assert.Equal(released, Texts(rules));
    }

    [Fact]
    public void AnalyzersGuide_ShouldGiveEachRulesRowTheIdItsHelpLinkOpens_WhenOpened()
    {
        var rows = PageAt("guides/analyzers").FindAll("[aria-label='Analyzer rules'] tbody tr");

        Assert.All(rows, row => Assert.Equal(row.QuerySelector("th")!.TextContent.Trim().ToLowerInvariant(), row.Id));
    }

    [Fact]
    public void BrowserGuide_ShouldTableTheBrowserServicesMethods_WhenOpened()
    {
        var methods = PageAt("guides/browser").Find("[role=region][aria-label='IBrowserService methods']");

        Assert.Equal(["Name", "Type", "Description"], Texts(methods.QuerySelectorAll("thead th")));
        Assert.Contains("PickColorAsync()", Texts(methods.QuerySelectorAll("tbody th code")));
    }

    [Fact]
    public async Task SpacingGuide_ShouldShowAndApplyTheChosenClass_WhenAPropertySideAndStepArePicked()
    {
        var cut = PageAt("guides/spacing");

        await cut.Tb().Select("Property").ChooseAsync("Margin");
        await cut.Tb().Select("Side").ChooseAsync("Block start (t)");
        await cut.Tb().Select("Step").ChooseAsync("8");

        var box = cut.Find(".docs-spacing-box");
        Assert.Equal("tb-mt-8", box.TextContent.Trim());
        Assert.Contains("tb-mt-8", box.ClassList);
        Assert.Matches(@"\.tb-mt-8 \{\s*margin-block-start: var\(--tb-space-8\);",
            File.ReadAllText(Path.Combine(Repository.Root, "src", "Trailblazor", "wwwroot", "trailblazor.css")));
    }

    [Fact]
    public void RightToLeftGuide_ShouldTurnTheDemoAround_WhenTheSwitchIsToggled()
    {
        var cut = PageAt("guides/right-to-left");
        Assert.Equal("rtl", cut.Find("[role=tablist]").Closest("[dir]")?.GetAttribute("dir"));

        cut.Find("[role=switch]").Change(false);

        Assert.Equal("ltr", cut.Find("[role=tablist]").Closest("[dir]")?.GetAttribute("dir"));
    }

    [Fact]
    public async Task RightToLeftGuide_ShouldFormatTheFeeInTheChosenCulture_WhenACultureIsPicked()
    {
        var french = new CultureInfo("fr-FR");
        var cut = PageAt("guides/right-to-left");

        await cut.Tb().Select("Culture").ChooseAsync(french.NativeName);

        Assert.Equal(1250.5m.ToString("C2", french), cut.Tb().NumberField("Permit fee").Text);
    }

    [Fact]
    public void PalettesGuide_ShouldShowDisabledInvalidAndSelectedStates_WhenOpened()
    {
        var cobalt = PageAt("guides/palettes")
            .Find(".docs-palette__panel[data-tb-palette=cobalt][data-tb-theme=light]");

        Assert.True(cobalt.QuerySelectorAll("button").Single(button => button.TextContent.Trim() == "Publish")
            .HasAttribute("disabled"));
        Assert.Equal("true", Input(cobalt, "Owner email").GetAttribute("aria-invalid"));
        Assert.Equal("true", cobalt.QuerySelectorAll("button").Single(button => button.TextContent.Trim() == "Open")
            .GetAttribute("aria-pressed"));
    }

    [Fact]
    public void PalettesGuide_ShouldShowEachRampsStepsInItsColor_WhenOpened()
    {
        var cut = PageAt("guides/palettes");

        var teal = cut.FindAll("section[aria-label='teal ramp'] li");

        Assert.Equal(["50", "100", "200", "300", "400", "500", "600", "700", "800", "900", "950"], Texts(teal));
        Assert.Equal(15, cut.FindAll("section[aria-label='graphite ramp'] li").Count);
        Assert.Equal("background: var(--tb-teal-600)",
            teal[6].QuerySelector(".docs-ramp__swatch")!.GetAttribute("style"));
    }

    [Fact]
    public void ThemingGuide_ShouldNameEveryPalette_WhenOpened()
    {
        var text = PageAt("guides/theming").Find(".docs-article").TextContent;

        Assert.All(PaletteCatalog.All,
            palette => Assert.Contains(palette.Name, text, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ThemingGuide_ShouldSayWhichColorADerivedTokenComesFrom_WhenOpened()
    {
        var text = PageAt("guides/theming").Find(".docs-article").TextContent;

        Assert.Contains("From the primary", text);
        Assert.Contains("From the success color", text);
        Assert.DoesNotContain("var(--_tb-color-", text);
    }

    [Fact]
    public void IconsGuide_ShouldShowAndCopyTheMatchingIcons_WhenSearched()
    {
        var root = Render<TbRoot>();
        var cut = PageAt("guides/icons");

        Input(cut.Find(".docs-article"), "Icon name").Input("hiking");
        var icons = cut.FindAll("[role=list][aria-label='Matching icons'] button");
        Assert.Equal(["Hiking"], Texts(icons));
        icons[0].Click();

        Assert.Equal(["MaterialSymbols.Outlined.Hiking"], Browser.Copied);
        root.WaitForAssertion(() => Assert.Contains("Copied MaterialSymbols.Outlined.Hiking", root.Markup));
    }

    [Fact]
    public async Task IconsGuide_ShouldShowAndCopyTablerIcons_WhenThatSetIsChosen()
    {
        var root = Render<TbRoot>();
        var cut = PageAt("guides/icons");

        await cut.Tb().Select("Icon set").ChooseAsync("Tabler Icons");
        Input(cut.Find(".docs-article"), "Icon name").Input("a-b-2");
        var icons = cut.FindAll("[role=list][aria-label='Matching icons'] button");
        Assert.Equal(["AB2"], Texts(icons));
        icons[0].Click();

        Assert.Equal("Outline", cut.Tb().Select("Style").Text);
        Assert.Equal(["TablerIcons.Outline.AB2"], Browser.Copied);
        root.WaitForAssertion(() => Assert.Contains("Copied TablerIcons.Outline.AB2", root.Markup));
    }

    [Fact]
    public void IconsGuide_ShouldLeaveOutTheOlderMaterialIconsNames_WhenSearched()
    {
        var cut = PageAt("guides/icons");

        Input(cut.Find(".docs-article"), "Icon name").Input("clear");
        var icons = Texts(cut.FindAll("[role=list][aria-label='Matching icons'] button"));
        Assert.Contains("ClearAll", icons);
        Assert.DoesNotContain("Clear", icons);

        Input(cut.Find(".docs-article"), "Icon name").Input("warning_amber");
        Assert.Equal("No icons match.", cut.Find(".docs-example [role=status]").TextContent);
    }

    [Fact]
    public void RichTextGuide_ShouldShowTheValueAndTextTheHtmlReadsAs_WhenHtmlIsEntered()
    {
        var cut = PageAt("guides/rich-text");
        string Region(string label) => cut.Find($"[role=region][aria-label='{label}']").TextContent;
        Assert.Contains("<h2>A heading</h2><p><strong>Bold</strong> and <em>italic</em></p><ul><li>A <a "
            + "href=\"https://example.com\">link</a></li><li>Not a link</li></ul>", Region("Canonical value"));

        cut.Find(".docs-article textarea").Input("<b>New</b> <i>notes</i><script>alert(1)</script>");

        Assert.Contains("<p><strong>New</strong> <em>notes</em></p>", Region("Canonical value"));
        Assert.Contains("New notes", Region("Plain text"));
        Assert.DoesNotContain("alert", Region("Canonical value"));
    }

    [Fact]
    public void AnnouncementsGuide_ShouldSpeakClearAndExpireMessages_WhenTheButtonsArePressed()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = PageAt("guides/announcements");
        IReadOnlyList<string> Polite() => Texts(announcer.FindAll("[role=status] p"));
        IReadOnlyList<string> Assertive() => Texts(announcer.FindAll("[role=alert] p"));

        Button(cut, "Announce politely").Click();
        Button(cut, "Announce now").Click();
        announcer.WaitForAssertion(() => Assert.StartsWith("Trail saved", Assert.Single(Polite())));
        Assert.Equal(["Couldn't reach the server"], Assertive());
        Button(cut, "Clear").Click();
        announcer.WaitForAssertion(() => Assert.Empty(Polite()));
        Assert.Empty(Assertive());

        Button(cut, "Announce politely").Click();
        announcer.WaitForAssertion(() => Assert.Single(Polite()));
        Time.Advance(TimeSpan.FromSeconds(7));

        announcer.WaitForAssertion(() => Assert.Empty(Polite()));
    }

    [Fact]
    public void UpgradingGuide_ShouldShowEachDateAndChangeTheChangelogLists_WhenOpened()
    {
        var page = PageAt("guides/upgrading")
            .FindAll(".docs-article__body > .docs-section > h3, .docs-article__body tbody tr")
            .Where(part => part.TagName != "H3" || part.Id!.StartsWith("changes-", StringComparison.Ordinal))
            .Select(part => part.TagName == "H3" ? $"#### {part.Id!["changes-".Length..]}"
                : $"- {part.Children[0].TextContent.Trim()} → {part.Children[1].TextContent.Trim()}");

        Assert.Equal(ChangelogSection("Renamed and removed"), page);
    }

    [Fact]
    public void PlainAndHelpersGuide_ShouldShowEachTasksCodeFromTheRecipe_WhenOpened()
    {
        var code = PageAt("guides/plain-and-helpers").FindAll("pre").Select(block => block.TextContent.Trim()).ToList();

        // Each task shows its plain bUnit code when bUnit has one, its plain Playwright code, and the helpers' code
        // when they have one, in that order, all read from TestingComparison.cs.
        var expected = PlainAndHelpersCatalog.All.SelectMany(task => new[]
            { task.PlainBunit, task.PlainPlaywright, task.WithHelpers }).OfType<string>().Select(text => text.Trim());
        Assert.Equal(expected, code);
        Assert.Contains("// bUnit\nawait cut.Tb().Button(\"Add a stop\").ClickAsync();", string.Join("\n", code));
        Assert.Contains("// Playwright\nawait page.Tb().InteractiveAsync();", code);
        Assert.StartsWith("var button = cut.FindAll(\"button\").Single(", code[0]);
        Assert.Contains("await page.Tb().FileUpload(\"Route map\").ChooseAsync(\n    new FilePayload { Name = \"route.gpx\"",
            string.Join("\n", code));
    }

    [Fact]
    public void UpgradingGuide_ShouldShowEachMarkupAndBehaviorChange_WhenOpened()
    {
        // The section runs from its own heading to the next h2, Related. A change with a list under it has its own text
        // in a paragraph.
        var page = PageAt("guides/upgrading")
            .FindAll(".docs-article__body > .docs-section > :is(h2, h3), .docs-article__body > ul > li, "
                + ".docs-article__body > ul > li > ul > li")
            .SkipWhile(part => part.Id != "behavior").Skip(1).TakeWhile(part => part.TagName != "H2")
            .Select(part => part switch
            {
                { TagName: "H3" } => $"#### {part.Id!["behavior-".Length..]}",
                { ParentElement.ParentElement.TagName: "LI" } => $"  - {Markup(part)}",
                _ => $"- {Markup(part.QuerySelector("p") ?? part)}",
            });

        Assert.Equal(ChangelogSection("Markup and behavior"), page);

        // Code shows a name the changelog backticks.
        static string Markup(AngleSharp.Dom.IElement text) => string.Concat(text.ChildNodes.Select(node =>
            node is AngleSharp.Dom.IElement { TagName: "CODE" } ? $"`{node.TextContent}`" : node.TextContent));
    }

    // Every line of a section, from its "###" heading to the next "##" or "###".
    private static IEnumerable<string> ChangelogSection(string name) =>
        File.ReadAllLines(Path.Combine(Repository.Root, "CHANGELOG.md"))
            .SkipWhile(line => line != $"### {name}").Skip(1)
            .TakeWhile(line => !line.StartsWith('#') || line.StartsWith("#### ", StringComparison.Ordinal))
            .Where(line => line.Length > 0)
            .Select(line => line.Replace(@"\<", "<"));

    // The last argument lists the helpers a table covers in another helper's row, such as a switch beside a checkbox.
    [Theory]
    [InlineData("bUnit helpers", typeof(Trailblazor.Testing.TrailblazorMarkup),
        new[] { "Banner", "ChipGroup", "DateRangePicker", "DateTimePicker", "Switch" })]
    [InlineData("Playwright helpers", typeof(Trailblazor.Testing.Playwright.TrailblazorPage),
        new[] { "ChipGroup", "Switch" })]
    public void TestingGuide_ShouldGiveEachDriverAndLocatorARow_WhenOpened(string table, Type entry,
        string[] sharedRows)
    {
        const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var cells = PageAt("guides/testing").FindAll($"[aria-label='{table}'] :is(th, td)")
            .Select(cell => cell.TextContent.Trim()).ToList();
        // A row starts with its helper's call, as in Tour() or Toasts.WaitForAsync(text).
        bool HasRow(string helper) => sharedRows.Contains(helper)
            ? cells.Any(cell => Regex.IsMatch(cell, $@"\b{helper}\b"))
            : cells.Any(cell => cell.StartsWith($"{helper}(", StringComparison.Ordinal)
                || cell.StartsWith($"{helper}.", StringComparison.Ordinal));

        // A driver or a locator comes from a method or a property whose type starts with Tb.
        var helpers = entry.GetMethods(Declared)
            .Where(method => method.ReturnType.Name.StartsWith("Tb", StringComparison.Ordinal))
            .Select(method => method.IsSpecialName ? method.Name["get_".Length..] : method.Name).Distinct();

        Assert.DoesNotContain(helpers, helper => !HasRow(helper));
    }

    [Fact]
    public void TestingGuide_ShouldNameEachTestingPackagesLowestVersion_WhenOpened()
    {
        var versions = XDocument.Load(Path.Combine(Repository.Root, "Directory.Packages.props"));
        string Minimum(string name) => versions.Descendants(name).Single().Value;

        var text = Regex.Replace(PageAt("guides/testing").Find(".docs-article__body").TextContent, @"\s+", " ");

        Assert.Contains($"bUnit {Minimum("BunitMinimum")} or later", text);
        Assert.Contains($"Microsoft.Extensions.TimeProvider.Testing {Minimum("TimeProviderTestingMinimum")} or later",
            text);
        Assert.Contains($"Microsoft.Playwright {Minimum("PlaywrightMinimum")} or later", text);
    }
}

// The demo counts every named control on the process's Trailblazor meter, so it runs with no other test alongside.
[CollectionDefinition(nameof(MeterReaders), DisableParallelization = true)]
public class MeterReaders;

[Collection(nameof(MeterReaders))]
public class TelemetryGuideTests : DocsTest
{
    [Fact]
    public void TelemetryGuide_ShouldCountTheDemoButtonsShownAndUsed_WhenTheyAreClicked()
    {
        var cut = PageAt("guides/telemetry");
        var counts = cut.Find("[data-testid=telemetry-counts]");
        IReadOnlyList<string> Counts(string name) => Texts(cut.FindAll("[data-testid=telemetry-counts] tbody tr")
            .Single(row => row.QuerySelector("th")!.TextContent.Trim() == name).QuerySelectorAll("td"));

        Assert.Equal(5, counts.QuerySelectorAll("tbody tr").Length);
        Assert.True(Button(cut, "Archive").HasAttribute("disabled"));
        Button(cut, "Export").Click();
        Button(cut, "Export").Click();

        cut.WaitForAssertion(() => Assert.Equal(["1", "2"], Counts("export-csv")));
        Assert.Equal(["1", "0"], Counts("archive"));
        Assert.Equal(["1", "0"], Counts("print"));
    }

    [Fact]
    public void TelemetryGuide_ShouldListEachComponentsActionsWithALinkToThem_WhenRendered()
    {
        var cut = PageAt("guides/telemetry");

        var rows = cut.FindAll("[data-testid=telemetry-actions] tbody tr").ToDictionary(
            row => row.QuerySelector("th a")!.GetAttribute("href")!,
            row => string.Join(" ", Texts(row.QuerySelectorAll("td code"))));

        Assert.Equal("activate change_view load move page refuse resize retry select",
            rows["components/scheduler#telemetry"]);
        Assert.Equal("pick show_next show_previous", rows["components/carousel#telemetry"]);
        // It counts these in place of a field's change.
        Assert.Equal("add remove search", rows["components/tag-input#telemetry"]);
        Assert.DoesNotContain("components/stack#telemetry", rows.Keys);
    }
}
