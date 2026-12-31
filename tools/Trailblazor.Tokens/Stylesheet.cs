using System.Text.RegularExpressions;

namespace Trailblazor.Tokens;

// The custom properties the stylesheet declares on the root, on each palette and on each density, read the way the
// docs site's token reference reads them.
public sealed partial class Stylesheet
{
    private Stylesheet(IReadOnlyList<(string Selector, string Body)> rules)
    {
        var root = rules.Where(rule => rule.Selector.Contains(":root", StringComparison.Ordinal)
            && !rule.Selector.Contains(".tb-", StringComparison.Ordinal)).ToList();
        Root = Declarations(root);
        DefaultPalette = root.Select(rule => Palette().Match(rule.Selector)).First(match => match.Success)
            .Groups[1].Value;
        Palettes = Named(rules, Palette());
        Densities = Named(rules.Where(rule => !rule.Selector.Contains(":root", StringComparison.Ordinal)), Density());
        PaletteDerived = [.. Declarations(rules.Where(rule => rule.Selector.Contains("[data-tb-palette]",
            StringComparison.Ordinal))).Keys];
    }

    // Every token the root's rules declare, in the stylesheet's order. A name declared twice keeps its first value, as
    // in the token reference.
    public IReadOnlyDictionary<string, string> Root { get; }

    public string DefaultPalette { get; }

    public IReadOnlyList<(string Name, IReadOnlyDictionary<string, string> Tokens)> Palettes { get; }

    public IReadOnlyList<(string Name, IReadOnlyDictionary<string, string> Tokens)> Densities { get; }

    // The tokens derived wherever any palette is set, such as each tone's hover color.
    public IReadOnlyList<string> PaletteDerived { get; }

    public static Stylesheet Parse(string css)
    {
        var text = WithoutMedia(Comment().Replace(css, ""));
        return new([.. Rule().Matches(text).Select(match => (match.Groups[1].Value.Trim(), match.Groups[2].Value))]);
    }

    // Reduced motion, more contrast and forced colors change tokens for a user's settings, which a design tool has no
    // use for.
    private static string WithoutMedia(string css)
    {
        for (var start = css.IndexOf("@media", StringComparison.Ordinal); start >= 0;
            start = css.IndexOf("@media", start, StringComparison.Ordinal))
        {
            var end = css.IndexOf('{', start) + 1;
            for (var depth = 1; depth > 0; end++)
            {
                depth += css[end] switch { '{' => 1, '}' => -1, _ => 0 };
            }

            css = css.Remove(start, end - start);
        }

        return css;
    }

    private static List<(string, IReadOnlyDictionary<string, string>)> Named(
        IEnumerable<(string Selector, string Body)> rules, Regex attribute) =>
        [.. rules.SelectMany(rule => attribute.Matches(rule.Selector).Select(match => (match.Groups[1].Value, rule)))
            .GroupBy(named => named.Value, named => named.rule)
            .Select(group => (group.Key, (IReadOnlyDictionary<string, string>)Declarations(group)))];

    private static OrderedDictionary<string, string> Declarations(IEnumerable<(string Selector, string Body)> rules)
    {
        var declarations = new OrderedDictionary<string, string>();
        foreach (Match match in rules.SelectMany(rule => Declaration().Matches(rule.Body)))
        {
            declarations.TryAdd(match.Groups[1].Value, Whitespace().Replace(match.Groups[2].Value.Trim(), " "));
        }

        return declarations;
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"([^{}]+)\{([^{}]*)\}")]
    private static partial Regex Rule();

    [GeneratedRegex(@"(--_?tb-[\w-]+)\s*:\s*([^;]+);")]
    private static partial Regex Declaration();

    [GeneratedRegex(@"\[data-tb-palette=""([\w-]+)""\]")]
    private static partial Regex Palette();

    [GeneratedRegex(@"\[data-tb-density=""([\w-]+)""\]")]
    private static partial Regex Density();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
