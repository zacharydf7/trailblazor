using System.Net;
using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.Components;
using Trailblazor.Docs.Examples;
using Trailblazor.Docs.Pages;

namespace Trailblazor.Docs.Markdown;

// A docs page as Markdown. Its file sits at the page's address with .md added, such as components/select.md.
public sealed record MarkdownPage(string Path, string Title, string Summary, string Markdown);

// Every guide, component page and API page as Markdown and as its own index.html, plus llms.txt, sitemap.xml and
// robots.txt, for readers that don't run the site's WebAssembly, such as search engines and coding assistants.
public static class DocsMarkdown
{
    public const string Site = "https://trailblazor.dev/";

    public const string Tagline = "Accessible Blazor components for .NET 10 and .NET 11, built on the browser's own "
        + "dialogs and popovers, themed with design tokens, easy to test with bUnit and Playwright, with built-in "
        + "telemetry that counts which features people use.";

    public static async Task<IReadOnlyList<MarkdownPage>> RenderAsync()
    {
        await using var renderer = new PageRenderer();
        var pages = new List<MarkdownPage>();
        foreach (var guide in GuideCatalog.All)
        {
            var html = await renderer.RenderAsync(guide.Path, GuidePage(guide));
            pages.Add(new(guide.Path, guide.Title, guide.Summary, HtmlMarkdown.Convert(html)));
        }

        foreach (var example in ExampleCatalog.All)
        {
            var name = new Dictionary<string, object?> { [nameof(ComponentPage.Name)] = example.Name };
            var path = $"components/{example.Name}";
            var page = await renderer.RenderAsync(path, typeof(ComponentPage), name);
            pages.Add(new(path, example.Title, example.Summary, HtmlMarkdown.Convert(page)));
            var api = await renderer.RenderAsync($"{path}/api", typeof(ComponentApiPage), name);
            pages.Add(new($"{path}/api", $"{example.Title} API",
                $"{example.Title} parameters, events and methods.",
                HtmlMarkdown.Convert(api)));
        }

        return pages;
    }

    public static async Task WriteAsync(string root) => await WriteAsync(root, await RenderAsync());

    public static async Task WriteAsync(string root, IReadOnlyList<MarkdownPage> pages)
    {
        var index = await File.ReadAllTextAsync(Path.Combine(root, "index.html"));
        // When run again on a site it already wrote, as the browser tests' build does, the generic head is in 404.html.
        if (index.Contains("rel=\"canonical\"", StringComparison.Ordinal))
        {
            index = await File.ReadAllTextAsync(Path.Combine(root, "404.html"));
        }

        // Pages answers an address with no page of its own with 404.html, which keeps the generic head.
        await File.WriteAllTextAsync(Path.Combine(root, "404.html"), index);
        await File.WriteAllTextAsync(Path.Combine(root, "index.html"), HomeIndex(index));
        foreach (var page in pages)
        {
            var file = Path.Combine(root, $"{page.Path}.md");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, page.Markdown);
            Directory.CreateDirectory(Path.Combine(root, page.Path));
            await File.WriteAllTextAsync(Path.Combine(root, page.Path, "index.html"), PageIndex(index, page));
        }

        await File.WriteAllTextAsync(Path.Combine(root, "llms.txt"), Index(pages));
        await File.WriteAllTextAsync(Path.Combine(root, "llms-full.txt"),
            string.Join("\n", pages.Select(page => page.Markdown)));
        await File.WriteAllTextAsync(Path.Combine(root, "sitemap.xml"), Sitemap(pages));
        await File.WriteAllTextAsync(Path.Combine(root, "robots.txt"),
            $"User-agent: *\nAllow: /\n\nSitemap: {Site}sitemap.xml\n");
    }

    // The site's index.html with the page's own title, description, canonical address, Markdown link and Open Graph
    // tags. Served at the page's address, it makes a link to the page answer 200 rather than 404, and gives search
    // engines and link previews the page's details without running WebAssembly.
    public static string PageIndex(string index, MarkdownPage page) => WithHead(index,
        $"{WebUtility.HtmlEncode(page.Title)} · Trailblazor", page.Summary, Address(page), $"{Site}{page.Path}.md");

    // The home page's own tags, with llms.txt as its Markdown.
    public static string HomeIndex(string index) => WithHead(index, "Trailblazor", Tagline, Site, $"{Site}llms.txt");

    private static string WithHead(string index, string name, string description, string address, string markdown)
    {
        const string title = "<title>Trailblazor</title>";
        if (!index.Contains(title, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The site's index.html has no {title} to replace.");
        }

        var summary = WebUtility.HtmlEncode(description);
        // The docs site's js/head.js drops these tags when the app leaves the page, so a new one goes in its list too.
        string[] head =
        [
            $"<title>{name}</title>",
            $"<meta name=\"description\" content=\"{summary}\" />",
            $"<link rel=\"canonical\" href=\"{address}\" />",
            $"<link rel=\"alternate\" type=\"text/markdown\" href=\"{markdown}\" />",
            "<meta property=\"og:type\" content=\"website\" />",
            "<meta property=\"og:site_name\" content=\"Trailblazor\" />",
            $"<meta property=\"og:title\" content=\"{name}\" />",
            $"<meta property=\"og:description\" content=\"{summary}\" />",
            $"<meta property=\"og:url\" content=\"{address}\" />",
        ];
        return index.Replace(title, string.Join("\n    ", head), StringComparison.Ordinal);
    }

    // The home page and every other page, each at its address with a trailing slash, which GitHub Pages serves
    // without a redirect.
    public static string Sitemap(IReadOnlyList<MarkdownPage> pages)
    {
        XNamespace map = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var urls = new XElement(map + "urlset", pages.Select(Address).Prepend(Site)
            .Select(address => new XElement(map + "url", new XElement(map + "loc", address))));
        return $"<?xml version=\"1.0\" encoding=\"utf-8\"?>\n{urls}\n";
    }

    public static string Address(MarkdownPage page) => $"{Site}{page.Path}/";

    // The site in brief, then a link to each page's Markdown with what it covers, as llmstxt.org lays it out.
    public static string Index(IReadOnlyList<MarkdownPage> pages)
    {
        var index = new StringBuilder($"# Trailblazor\n\n> {Tagline}\n\n## Guides\n\n");
        foreach (var page in pages.Where(page => page.Path.StartsWith("guides/", StringComparison.Ordinal)))
        {
            index.Append($"- [{page.Title}]({Site}{page.Path}.md): {page.Summary}\n");
        }

        index.Append("\n## Recipes\n\n");
        foreach (var page in pages.Where(page => page.Path.StartsWith("recipes/", StringComparison.Ordinal)))
        {
            index.Append($"- [{page.Title}]({Site}{page.Path}.md): {page.Summary}\n");
        }

        index.Append("\n## Components\n\n");
        foreach (var page in pages.Where(page => page.Path.StartsWith("components/", StringComparison.Ordinal)))
        {
            index.Append($"- [{page.Title}]({Site}{page.Path}.md): {page.Summary}\n");
        }

        return index.ToString();
    }

    private static Type GuidePage(Guide guide) => typeof(ComponentPage).Assembly.GetTypes().Single(type =>
        type.GetCustomAttributes<RouteAttribute>().Any(route => route.Template == $"/{guide.Path}"));
}
