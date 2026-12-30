using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

// Nothing inside an example takes the reader to another docs page; cross-references go in the page's prose.
public partial class ExampleLinkTests : DocsTest
{
    // A validation summary's link names its field by a bare fragment, which this site's base would send home, but it
    // moves focus to the field instead of being followed. A sample document opened in a new tab leaves the page open.
    private const string Links =
        "a[href]:not(.tb-validation-summary__link):not([target='_blank'][href^='_content/'])";

    public static TheoryData<string> Pages => new(ExampleCatalog.All.Select(example => $"components/{example.Name}")
        .Concat(GuideCatalog.All.Select(guide => guide.Path)));

    [Theory, MemberData(nameof(Pages))]
    public void Example_ShouldKeepItsLinksOnItsOwnPage_WhenItsPageIsOpened(string path)
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(path);

        var links = path.Split('/') switch
        {
            ["components", var name] => ComponentPage(name).FindAll($".docs-example__demo {Links}"),
            _ => PageAt(path).FindAll($".docs-example {Links}"),
        };

        var away = links.Select(link => link.GetAttribute("href")!)
            .Where(href => LeavesPage(new Uri(new Uri(navigation.BaseUri), href), path));

        Assert.Empty(away);
    }

    // The site is at the test's own address here and at trailblazor.dev live. An address elsewhere on the web, or this
    // page with a query or a fragment, keeps the reader on the page.
    private static bool LeavesPage(Uri target, string path) =>
        target.Host is "localhost" or "trailblazor.dev" && target.AbsolutePath.Trim('/') != path;

    // A render shows only the first state, not a toast's content or an address an example goes to from code, so each
    // example's source is read too: a docs page it names must be one that shows it.
    [Fact]
    public void ExampleSources_ShouldNameOnlyThePagesThatShowThem_WhenTheyNameADocsPage()
    {
        var owners = PagesShowing();
        var folders = new[] { "Trailblazor.Docs.Examples", "Trailblazor.Docs.Recipes" };
        var files = folders.SelectMany(folder =>
            Directory.GetFiles(Path.Combine(Repository.Root, "docs", folder), "*.razor"));

        var away = files.SelectMany(file => DocsPath().Matches(File.ReadAllText(file))
            .Select(match => (File: Path.GetFileName(file), Page: match.Groups[1].Value.TrimEnd('/')))
            .Where(named => !owners[named.File].Contains(named.Page)))
            .Select(named => $"{named.File}: {named.Page}");

        Assert.Empty(away);
    }

    // The pages that show each file: a component's page for its examples' files, a recipe for its demo's files, and a
    // guide or recipe for the files it names as typeof(FormExample) or OfRecipeFile("HikeLog.razor").
    private static ILookup<string, string> PagesShowing()
    {
        var shown = GuidePages.Sources().SelectMany(page => GuideFile().Matches(page).Select(match => (
            File: match.Groups[1].Success ? $"{match.Groups[1].Value}.razor" : match.Groups[2].Value,
            Page: GuideRoute().Match(page).Groups[1].Value)));

        return ExampleCatalog.All.SelectMany(example => example.Sources.Select(source =>
                (source.File, Page: $"components/{example.Name}")))
            .Concat(GuideCatalog.All.SelectMany(guide => (guide.Demo?.Sources ?? []).Select(source =>
                (source.File, Page: guide.Path))))
            .Concat(shown).ToLookup(each => each.File, each => each.Page);
    }

    [GeneratedRegex(@"""((?:components|guides|recipes)/[^""?#]*)")]
    private static partial Regex DocsPath();

    [GeneratedRegex(@"ExampleSource\.Of\(typeof\((\w+)\)\)|ExampleSource\.OfRecipeFile\(""([^""]+)""\)")]
    private static partial Regex GuideFile();

    [GeneratedRegex(@"@page ""/([^""]+)""")]
    private static partial Regex GuideRoute();
}
