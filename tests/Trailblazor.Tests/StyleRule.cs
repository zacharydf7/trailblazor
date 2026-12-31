using System.Text.RegularExpressions;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests;

// A rule of a stylesheet: its selector list, its declarations, and the conditions around it, such as @media.
internal sealed partial record StyleRule(string Selector, string Body, IReadOnlyList<string> Conditions)
{
    // Every rule of the stylesheets the packages ship.
    public static IEnumerable<StyleRule> InSource() =>
        Directory.EnumerateFiles(Path.Combine(Repository.Root, "src"), "*.css", SearchOption.AllDirectories)
            .Where(file => file.Contains("wwwroot") && !file.Contains("bundle") && !IsBuilt(file))
            .SelectMany(file => Parse(File.ReadAllText(file)));

    private static bool IsBuilt(string file) => Path.GetRelativePath(Repository.Root, file)
        .Split(Path.DirectorySeparatorChar).Any(folder => folder is "bin" or "obj");

    private static IEnumerable<StyleRule> Parse(string css)
    {
        var open = new Stack<string>();
        var start = 0;
        css = Comments().Replace(css, "");
        for (var at = 0; at < css.Length; at++)
        {
            if (css[at] == '{')
            {
                open.Push(Spaces().Replace(css[start..at], " ").Trim());
            }
            else if (css[at] == '}')
            {
                var selector = open.Pop();
                if (!selector.StartsWith('@'))
                {
                    yield return new(selector, css[start..at], [.. open.Where(outer => !outer.StartsWith("@layer",
                        StringComparison.Ordinal))]);
                }
            }
            else if (css[at] != ';' || open.TryPeek(out var inside) && !inside.StartsWith('@'))
            {
                continue;
            }

            start = at + 1;
        }
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
