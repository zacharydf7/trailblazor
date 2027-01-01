using System.Net;
using System.Text.RegularExpressions;
using Trailblazor.Docs.Examples;
using Trailblazor.Docs.Markdown;

namespace Trailblazor.Tests.Docs;

public class MarkdownTests
{
    // Rendering every page takes a few seconds, so the tests share one run.
    private static readonly Lazy<Task<IReadOnlyList<MarkdownPage>>> Pages = new(DocsMarkdown.RenderAsync);

    public static TheoryData<string> Names => new(ExampleCatalog.All.Select(example => example.Name));

    public static TheoryData<string> Guides => new(GuideCatalog.All.Select(guide => guide.Path));

    private static async Task<string> MarkdownOf(string path) =>
        (await Pages.Value).Single(page => page.Path == path).Markdown;

    [Theory, MemberData(nameof(Names))]
    public async Task ComponentMarkdown_ShouldIncludeEveryApiMember_WhenGenerated(string name)
    {
        var markdown = await MarkdownOf($"components/{name}/api");

        Assert.All(ExampleCatalog.Find(name)!.Api.Select(ApiDocs.Describe), api =>
        {
            Assert.Contains($"## `{api.Name}`", markdown);
            // A required member's name is marked as such in the same cell.
            Assert.All(api.Members, member => Assert.Contains($"| `{member.Name}`", markdown));
        });
    }

    [Theory, MemberData(nameof(Names))]
    public async Task ComponentMarkdown_ShouldIncludeEachSectionWithItsCodeButNoControls_WhenGenerated(string name)
    {
        var example = ExampleCatalog.Find(name)!;

        var markdown = await MarkdownOf($"components/{name}");

        Assert.StartsWith($"# {example.Title}\n\n{example.Summary}\n", markdown);
        Assert.All(example.Sections, section =>
        {
            // A section in a group is a level below its group's heading.
            var level = example.Groups.Any(group => group.Sections.Contains(section.Id)) ? "###" : "##";
            Assert.Contains($"\n{level} {section.Title}\n", markdown);
            // A section with controls shows the markup for their starting values, not the demo that takes them.
            var code = section.Controls is { } controls ? [controls.MarkupFor(controls.Initial)]
                : section.Sources.Select(source => source.Text.ReplaceLineEndings("\n").Trim());
            Assert.All(code, text => Assert.Contains(text, markdown));
        });
        // Each note's longest run of plain words in one paragraph, item or cell, which the markup leaves as they are.
        Assert.All(example.NotesShown, note => Assert.Contains(CatalogMarkup.Blocks(note.Text)
            .SelectMany(block => block.Texts).SelectMany(text => text.Split('`', '[', ']', '(', ')'))
            .MaxBy(run => run.Length)!.Trim(), markdown));
        Assert.All(new[] { "## Accessibility", "## Telemetry", "## Design tokens", "## Testing" },
            heading => Assert.Contains($"\n{heading}\n", markdown));
        Assert.All(new[] { "Show code", "Copy code", "Open on its own", "View as Markdown" },
            control => Assert.DoesNotContain(control, markdown));
    }

    [Fact]
    public async Task Markdown_ShouldNotMentionGitHub_WhenEveryPageAndTheIndexAreGenerated()
    {
        var pages = await Pages.Value;

        Assert.All(pages, page =>
            Assert.DoesNotContain("github", page.Markdown, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("github", DocsMarkdown.Index(pages), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Markdown_ShouldLeaveOutCopyButtonsTooltips_WhenEveryPageIsGenerated()
    {
        var pages = await Pages.Value;

        Assert.All(pages, page => Assert.DoesNotMatch(@"(?m)^Copy ", page.Markdown));
    }

    [Fact]
    public async Task ComponentMarkdown_ShouldTableAnEnumsValues_WhenItsApiPageIsGenerated()
    {
        var viewer = await MarkdownOf("components/pdf-viewer/api");

        Assert.Contains("\n| Name | Number | Description |\n", viewer);
        Assert.Contains("\n| Name | Description |\n", viewer);
    }

    [Fact]
    public async Task ComponentMarkdown_ShouldWriteNotesAndKeyboardTablesAsMarkdown_WhenGenerated()
    {
        var markdown = await MarkdownOf("components/select");

        Assert.Contains("\n- Shared by every field:\n  - `OnFocus` and `OnBlur` report focus moving into the field", markdown);
        Assert.Contains("\n| Key | Action |\n| --- | --- |\n| **While closed** |  |\n"
            + "| Down Up Enter Space | Opens the list. Holding Enter or Space only opens it. |", markdown);
        Assert.Contains("[radio group](https://trailblazor.dev/components/radio-group.md)", markdown);
        Assert.Contains("\n**SelectExample.razor**\n\n```razor\n<TbStack Gap=\"2\"", markdown);
    }

    [Fact]
    public async Task ComponentMarkdown_ShouldWriteASectionsParagraphsListsAndTablesAsMarkdown_WhenGenerated()
    {
        var markdown = await MarkdownOf("components/dock-manager");

        Assert.Contains("still rendered by this page.\n\n**DockManagerPopOutExample.razor**\n", markdown);
        Assert.Contains("\n```\n\nA panel whose own `AllowPopOut` is false", markdown);
        Assert.Contains("\nFrom code:\n\n- `PoppedOut` lists the panels that are away", markdown);
        Assert.Contains("\n- `ReturnAsync` brings a panel back.\n", markdown);
        Assert.Contains("\n| When | What happens |\n| --- | --- |\n| The panel's browser window closes, or its Return "
            + "to the dock button is pressed | The panel comes back to where it was. |\n", markdown);
    }

    [Theory, MemberData(nameof(Guides))]
    public async Task GuideMarkdown_ShouldIncludeEachSectionsHeading_WhenGenerated(string path)
    {
        var guide = GuideCatalog.All.Single(guide => guide.Path == path);

        var markdown = await MarkdownOf(path);

        Assert.StartsWith($"# {guide.Title}\n", markdown);
        // Some sections, such as the testing guide's helpers, start at a third-level heading.
        Assert.All(GuideText.Of(guide).Sections,
            section => Assert.Matches($@"\n###? {Regex.Escape(section.Title)}\n", markdown));
    }

    [Theory]
    [InlineData("guides/palettes", "Owner email")]
    [InlineData("guides/theming", "Brand color")]
    [InlineData("guides/telemetry", "| Shown | Used |")]
    public async Task GuideMarkdown_ShouldLeaveOutLiveDemos_WhenGenerated(string path, string demo)
    {
        var markdown = await MarkdownOf(path);

        Assert.DoesNotContain(demo, markdown);
    }

    [Fact]
    public async Task Index_ShouldLinkEveryPagesMarkdownWithWhatItCovers_WhenGenerated()
    {
        var pages = await Pages.Value;

        var index = DocsMarkdown.Index(pages);

        Assert.StartsWith("# Trailblazor\n\n> ", index);
        Assert.Equal(GuideCatalog.All.Count + 2 * ExampleCatalog.All.Count, pages.Count);
        Assert.All(pages, page =>
            Assert.Contains($"\n- [{page.Title}]({DocsMarkdown.Site}{page.Path}.md): {page.Summary}\n", index));
    }

    [Fact]
    public async Task PublishedSite_ShouldHaveAPageForEveryRoute_WhenPublished()
    {
        var pages = await Pages.Value;
        var cancel = TestContext.Current.CancellationToken;
        var root = Directory.CreateTempSubdirectory("trailblazor-site-");
        await File.WriteAllTextAsync(Path.Combine(root.FullName, "index.html"),
            "<html><head>\n    <title>Trailblazor</title>\n</head><body></body></html>", cancel);

        try
        {
            // Twice, as the browser tests' build runs it on a site it already wrote.
            await DocsMarkdown.WriteAsync(root.FullName, pages);
            await DocsMarkdown.WriteAsync(root.FullName, pages);

            var sitemap = await File.ReadAllTextAsync(Path.Combine(root.FullName, "sitemap.xml"), cancel);
            var routes = GuideCatalog.All.Select(guide => guide.Path).Concat(ExampleCatalog.All
                .SelectMany(example => new[] { $"components/{example.Name}", $"components/{example.Name}/api" }));
            Assert.All(routes, route =>
            {
                var page = pages.Single(page => page.Path == route);
                var html = File.ReadAllText(Path.Combine(root.FullName, route, "index.html"));
                var title = $"{WebUtility.HtmlEncode(page.Title)} · Trailblazor";
                var address = $"{DocsMarkdown.Site}{route}/";
                Assert.Single(Regex.Matches(html, "<title>"));
                Assert.Contains($"<title>{title}</title>", html);
                Assert.Contains($"<meta name=\"description\" content=\"{WebUtility.HtmlEncode(page.Summary)}\" />",
                    html);
                Assert.Contains($"<link rel=\"canonical\" href=\"{address}\" />", html);
                Assert.Contains($"type=\"text/markdown\" href=\"{DocsMarkdown.Site}{route}.md\"", html);
                Assert.Contains($"<meta property=\"og:title\" content=\"{title}\" />", html);
                Assert.Contains($"<meta property=\"og:url\" content=\"{address}\" />", html);
                Assert.Contains($"<loc>{address}</loc>", sitemap);
            });
            Assert.Contains($"<loc>{DocsMarkdown.Site}</loc>", sitemap);
            // The home page gets its own tags, and an address with no page of its own keeps the generic head.
            Assert.Contains($"<link rel=\"canonical\" href=\"{DocsMarkdown.Site}\" />",
                await File.ReadAllTextAsync(Path.Combine(root.FullName, "index.html"), cancel));
            Assert.DoesNotContain("rel=\"canonical\"",
                await File.ReadAllTextAsync(Path.Combine(root.FullName, "404.html"), cancel));
            Assert.Contains($"Sitemap: {DocsMarkdown.Site}sitemap.xml",
                await File.ReadAllTextAsync(Path.Combine(root.FullName, "robots.txt"), cancel));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void Convert_ShouldKeepWhatReadsAndLeaveOutWhatOnlyWorksInTheBrowser_WhenGivenAPage()
    {
        const string html = """
            <div class="docs-article__body">
                <h1>Trail</h1>
                <details class="docs-article__folded">On this page</details>
                <div class="docs-heading"><h2 id="a">Parts</h2><a class="docs-heading__link" href="#a">#</a></div>
                <p>Read the <a href="guides/theming#tokens">theming guide</a>, or <code>TbTrail</code>.</p>
                <div class="docs-example"><button>Try it</button></div>
                <div class="tb-alert" role="note"><p>Watch out</p><p>It's steep.</p></div>
                <ol><li>One<ul><li>Inside</li></ul></li><li>Two</li></ol>
            </div>
            """;

        var markdown = HtmlMarkdown.Convert(html);

        Assert.Equal("""
            # Trail

            ## Parts

            Read the [theming guide](https://trailblazor.dev/guides/theming.md#tokens), or `TbTrail`.

            > Watch out
            >
            > It's steep.

            1. One
              - Inside
            2. Two

            """.ReplaceLineEndings("\n"), markdown);
    }

    // As DocsText renders a note of "Lead:\n- `a`\n- b\n\nAfter." and one plain note.
    [Fact]
    public void Convert_ShouldKeepANotesParagraphsAndListInTheItem_WhenTheNoteHasThem()
    {
        const string html = """
            <div class="docs-article__body"><ul class="docs-notes">
                <li><p class="tb-text">Lead:</p><ul class="docs-list"><li><code>a</code></li><li>b</li></ul>
                    <p class="tb-text">After.</p></li>
                <li>Second note.</li>
            </ul></div>
            """;

        var markdown = HtmlMarkdown.Convert(html);

        Assert.Equal("- Lead:\n  - `a`\n  - b\n\n  After.\n- Second note.\n", markdown);
    }

    // As DocsText renders a note of "Keys:\n| Key | Does |\n| `Esc` | Closes it. |".
    [Fact]
    public void Convert_ShouldIndentANotesTableUnderItsLead_WhenTheNoteHasOne()
    {
        const string html = """
            <div class="docs-article__body"><ul class="docs-notes"><li><p class="tb-text">Keys:</p>
                <div class="docs-api docs-text-table"><table><thead><tr><th scope="col">Key</th>
                <th scope="col">Does</th></tr></thead>
                <tbody><tr><td><code>Esc</code></td><td>Closes it.</td></tr></tbody></table></div>
            </li></ul></div>
            """;

        var markdown = HtmlMarkdown.Convert(html);

        Assert.Equal("- Keys:\n\n  | Key | Does |\n  | --- | --- |\n  | `Esc` | Closes it. |\n", markdown);
    }

    [Theory]
    [InlineData("<li>Opens it.</li><li>Moves focus.</li>", "Opens it. Moves focus.")]
    [InlineData("<li>Opens it</li><li>Moves focus</li>", "Opens it; Moves focus")]
    public void Convert_ShouldPutAListOnOneLine_WhenItIsInATableCell(string items, string cell)
    {
        var html = $"""
            <div class="docs-article__body"><table><tr><th>Key</th><th>Does</th></tr>
                <tr><td>Enter</td><td><p>Either:</p><ul>{items}</ul></td></tr></table></div>
            """;

        var markdown = HtmlMarkdown.Convert(html);

        Assert.Equal($"| Key | Does |\n| --- | --- |\n| Enter | Either: {cell} |\n", markdown);
    }
}
