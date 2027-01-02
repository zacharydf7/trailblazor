using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

public class DocsSearchTests
{
    [Fact]
    public void Find_ShouldFindTheDataGridsTestingAdvice_WhenGivenAHelperItNames()
    {
        var results = DocsSearch.Find("ClickRowAsync");

        Assert.Contains(results, result => result.Page == "Data grid");
    }

    [Fact]
    public void Find_ShouldNotMatchAMethodsParameters_WhenGivenAParameterName()
    {
        var results = DocsSearch.Find("preventScroll");

        Assert.DoesNotContain(results, result => result.Page == "Button");
    }

    [Fact]
    public void Find_ShouldPutATypesPagesFirst_WhenGivenItsNameWithOrWithoutItsPrefix()
    {
        // Pages can share a type, such as ChoiceClasses.
        var pages = ExampleCatalog.All.Select(example => (Path: $"components/{example.Name}", example.Api))
            .Concat(GuideCatalog.All.Select(guide => (guide.Path, guide.Api)))
            .SelectMany(page => page.Api.Select(type => (Name: type.Name.Split('`')[0], page.Path)))
            .SelectMany(type => type.Name.StartsWith("Tb") ? [type, type with { Name = type.Name[2..] }] : new[] { type })
            .ToLookup(type => type.Name, type => type.Path, StringComparer.OrdinalIgnoreCase);

        Assert.Contains("TbTab", pages.Select(type => type.Key));
        Assert.All(pages, type =>
        {
            var expected = type.Distinct().Order().ToList();
            Assert.Equal(expected,
                DocsSearch.Find(type.Key).Take(expected.Count).Select(result => result.Path).Order());
        });
        // A type's name alone doesn't bring in its members.
        Assert.DoesNotContain(DocsSearch.Find("TbDivider"), result => result.Match == SearchMatch.Member);
    }

    [Theory]
    [InlineData("tbtab", "components/tabs")]
    [InlineData("TbSelect<TValue>", "components/select")]
    [InlineData("TbRadioGroup", "components/radio-group")]
    [InlineData("radio", "components/radio-group")]
    [InlineData("TbThemeHead", "guides/security")]
    public void Find_ShouldPutThePageNamedAfterATypeFirst_WhenGivenTheType(string query, string path) =>
        Assert.Equal(path, DocsSearch.Find(query)[0].Path);

    [Fact]
    public void Find_ShouldRankTitleMatchesFirst_WhenOthersMatchElsewhere()
    {
        var results = DocsSearch.Find("group");

        Assert.Equal(["Button group", "Toggle group", "Checkbox group", "Radio group"],
            results.Take(4).Select(result => result.Page));
        Assert.All(results.Take(4), result => Assert.Equal(SearchMatch.Title, result.Match));
        Assert.Contains(results.Skip(4), result => result.Page == "Surface");
        Assert.Equal("components/button-group", results[0].Path);
    }

    [Fact]
    public void Find_ShouldLinkTheMembersRow_WhenGivenItsName()
    {
        var results = DocsSearch.Find("placeholder");

        Assert.Contains(results, result => result is { Page: "Select", PagePath: "components/select",
            Section: "TbSelect<TValue>.Placeholder", Path: "components/select/api#tbselect-placeholder",
            Match: SearchMatch.Member });
        Assert.Contains(results, result => result is { Page: "Text field", Match: SearchMatch.Member });
        Assert.DoesNotContain(results, result => result.Page == "Button");
    }

    [Fact]
    public void Find_ShouldLinkTheMembersRow_WhenGivenThePageAndMemberNames()
    {
        var results = DocsSearch.Find("stack gap");

        Assert.Contains(results, result => result is
            { Page: "Stack", Section: "Gap", Path: "components/stack/api#tbstack-gap", Match: SearchMatch.Member });
        // The page's title alone doesn't bring in every member.
        Assert.DoesNotContain(DocsSearch.Find("stack"), result => result.Path == "components/stack/api#tbstack-gap");
    }

    [Fact]
    public void Find_ShouldRankEachKindOfMatchInOrder_WhenAWordMatchesEach()
    {
        var matches = DocsSearch.Find("dialog").Select(result => result.Match).ToList();

        Assert.Equal([SearchMatch.Type, SearchMatch.Title, SearchMatch.Heading, SearchMatch.Member, SearchMatch.Text],
            matches.Distinct());
    }

    [Fact]
    public void Find_ShouldNameAMembersType_WhenAnotherTypeOnThePageHasTheSameName()
    {
        var results = DocsSearch.Find("childcontent").Where(result => result.Page == "Dialog").ToList();

        Assert.Contains(results, result => result.Section == "TbDialog.ChildContent");
        Assert.Contains(results, result => result.Section == "TbDialogTitle.ChildContent");
        // The type prefix in a member's label isn't searched, so searching a type's name doesn't return all its
        // members.
        Assert.DoesNotContain(DocsSearch.Find("select"), result =>
            result is { Page: "Select", Match: SearchMatch.Member }
            && !result.Section!.Split('.')[^1].Contains("select", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Find_ShouldNeedEveryWord_WhenGivenSeveral()
    {
        Assert.True(DocsSearch.Find("getting started")[0] is
            { Page: "Getting started", Section: null, Path: "guides/getting-started", Match: SearchMatch.Title });
        Assert.Empty(DocsSearch.Find("dialog xylophone"));
    }

    [Theory]
    [InlineData("overlays", new[] { "Tooltip", "Menu", "Context menu", "Command palette", "Dialog", "Drawer",
        "Lightbox", "Focus scope", "Popover", "Popconfirm", "Product tour",
        "Overlay" })]
    [InlineData("guides",
        new[] { "Getting started", "Forms and validation", "Accessibility", "Accessibility conformance report", "Theming",
            "Palettes", "Theme studio", "Spacing", "Browser", "Announcements", "Rich text", "Icons", "Localization",
            "Right-to-left and culture", "Time zones", "Recurring events", "Testing", "Migrating tests",
            "Plain bUnit and Playwright, and the helpers", "Wrapping components", "Coming from another library",
            "Troubleshooting", "Upgrading", "Content Security Policy", "Analyzers", "Telemetry" })]
    public void Find_ShouldRankEverythingInACategoryAsATitleMatch_WhenGivenItsName(string category, string[] titles)
    {
        var results = DocsSearch.Find(category);

        Assert.Equal(titles, results.Where(result => result.Match == SearchMatch.Title).Select(result => result.Page));
    }

    [Fact]
    public void Find_ShouldFindAComponentsAccessibility_WhenTheWordsAreInItsRightToLeftKeys()
    {
        var results = DocsSearch.Find("key points");

        Assert.Contains(results, result => result is { Page: "Slider", Section: "Accessibility" });
    }

    [Fact]
    public void Find_ShouldFindAComponent_WhenTheWordIsOnlyInItsNotes()
    {
        var results = DocsSearch.Find("field-sizing");

        Assert.Contains(results, result => result is { Page: "Text field", Section: "Notes and limitations",
            Path: "components/text-field#notes", Match: SearchMatch.Text });
    }

    [Fact]
    public void Find_ShouldLinkTheSection_WhenASectionTitleMatches()
    {
        var results = DocsSearch.Find("many rows");

        Assert.Contains(results, result => result is { Page: "Tree view", Section: "Many rows",
            Path: "components/tree-view#many-rows", Match: SearchMatch.Heading });
    }

    [Fact]
    public void Find_ShouldLinkTheGroup_WhenItsTitleMatches()
    {
        var results = DocsSearch.Find("height and virtualization");

        Assert.Contains(results, result => result is { Page: "Data grid", Section: "Height and virtualization",
            Path: "components/data-grid#height-and-virtualization", Match: SearchMatch.Heading });
    }

    [Fact]
    public void Find_ShouldFindAGuideSection_WhenItsHeadingMatches()
    {
        var results = DocsSearch.Find("set up bunit");

        Assert.Equal(new SearchMatch[] { SearchMatch.Heading }, results.Where(result => result.Page == "Testing")
            .Where(result => result.Path == "guides/testing#bunit").Select(result => result.Match));
    }

    [Fact]
    public void Find_ShouldFindEveryPageAboutDialogs_WhenGivenDialog()
    {
        var pages = DocsSearch.Find("dialog").Select(result => result.Page).ToHashSet();

        Assert.Superset(
            new HashSet<string> { "Dialog", "Popover", "Overlay", "Focus scope", "Testing", "Getting started" }, pages);
    }

    [Fact]
    public void Find_ShouldShowTheWordsAroundTheMatch_WhenTheTextIsLong()
    {
        var snippet = DocsSearch.Find("F8")
            .Single(result => result.Page == "Toast" && result.Path.EndsWith("#action")).Snippet;

        Assert.Contains("F8", snippet);
        Assert.StartsWith("…", snippet);
        Assert.InRange(snippet.Length, 60, 142);
        // The catalog writes code in backticks; the snippet keeps the code and drops the backticks.
        Assert.Contains(" UnmatchedText ", Assert.Single(DocsSearch.Find("UnmatchedText"),
            result => result.Section == "Options that load after the value").Snippet);
    }

    [Fact]
    public void Find_ShouldShowTheWordsOfAListOrTableWithoutTheirMarkup_WhenTheSectionHasThem()
    {
        var snippets = DocsSearch.Find("ReturnAsync").Where(result => result.Section == "Browser windows")
            .Select(result => result.Snippet).ToList();
        var table = Assert.Single(DocsSearch.Find("circuit"), result => result.Section == "Browser windows").Snippet;

        Assert.Contains("ReturnAsync brings a panel back.", Assert.Single(snippets));
        Assert.Contains("The server no longer has the page's circuit, and the page comes back on a new one The", table);
        Assert.All<string>([.. snippets, table], snippet => Assert.DoesNotContain('\n', snippet));
        Assert.DoesNotContain('|', table);
    }

    [Fact]
    public void Find_ShouldLeaveOutTheSectionsAPageDoesntShow_WhenTheirHeadingMatches()
    {
        var notes = DocsSearch.Find("limitations").Where(result => result.Section == "Notes and limitations").ToList();

        Assert.NotEmpty(notes);
        Assert.All(notes, result => Assert.NotEmpty(result.Snippet));
    }

    [Theory]
    [InlineData("CS1503")]
    [InlineData("CS8669")]
    [InlineData("RZ9996")]
    public void Find_ShouldLinkTheTroubleshootingBuildSection_WhenGivenABuildErrorCode(string code)
    {
        var results = DocsSearch.Find(code);

        Assert.Contains(results, result => result is { Page: "Troubleshooting",
            Path: "guides/troubleshooting#build" });
    }

    [Fact]
    public void Find_ShouldLinkAPalettesSection_WhenItsNameIsSearched()
    {
        var results = DocsSearch.Find("graphite");

        Assert.Contains(results, result => result is { Page: "Palettes", Section: "Graphite",
            Path: "guides/palettes#palette-graphite", Match: SearchMatch.Heading });
    }

    [Fact]
    public void Find_ShouldLinkAnUpgradingSection_WhenAnOldNameIsSearched()
    {
        var results = DocsSearch.Find("ItemEnd");

        Assert.Contains(results, result => result is { Page: "Upgrading", Section: "November 12, 2026",
            Path: "guides/upgrading#changes-2026-11-12", Match: SearchMatch.Text });
    }

    [Theory]
    [InlineData("1.4.12")]
    [InlineData("text spacing")]
    public void Find_ShouldLinkTheConformanceReportsRow_WhenACriterionIsSearched(string query)
    {
        var results = DocsSearch.Find(query);

        Assert.Contains(results, result => result is { Page: "Accessibility conformance report",
            Section: "1.4.12 Text Spacing", Path: "guides/conformance#wcag-1-4-12", Match: SearchMatch.Text });
    }

    [Fact]
    public void Find_ShouldLinkAPlainAndHelpersSection_WhenATaskIsSearched()
    {
        var results = DocsSearch.Find("Upload a file");

        Assert.Contains(results, result => result is { Page: "Plain bUnit and Playwright, and the helpers",
            Section: "Upload a file", Path: "guides/plain-and-helpers#upload-a-file", Match: SearchMatch.Heading });
    }

    [Fact]
    public void Find_ShouldLinkAMarkupChange_WhenAnAttributeItNamesIsSearched()
    {
        var results = DocsSearch.Find("data-placement");

        Assert.Contains(results, result => result is { Page: "Upgrading", Section: "Markup and behavior, November 13, 2026",
            Path: "guides/upgrading#behavior-2026-11-13", Match: SearchMatch.Text });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Find_ShouldReturnNothing_WhenGivenNoWords(string? query)
    {
        Assert.Empty(DocsSearch.Find(query));
    }
}
