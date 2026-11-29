using Trailblazor.Docs.Markdown;

// Writes each docs page into the published site as Markdown and as its own index.html, plus llms.txt,
// llms-full.txt, sitemap.xml and robots.txt:
// dotnet run --project tools/Trailblazor.Docs.Markdown -- publish/wwwroot
if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: <the published site's wwwroot folder>");
    return 1;
}

// A wrong folder would otherwise be created and written to, and the site would quietly publish without its Markdown.
if (!File.Exists(Path.Combine(args[0], "index.html")))
{
    Console.Error.WriteLine($"{args[0]} isn't a published site: it has no index.html.");
    return 1;
}

await DocsMarkdown.WriteAsync(args[0]);
return 0;
