using System.Text.RegularExpressions;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests;

// Visually hidden text is absolutely positioned, so a part that scrolls or clips has to be positioned to hold it, or the
// page or dialog around the part scrolls into empty space.
public partial class ScrollingPartsTests
{
    // The parts that scroll or clip without being positioned, by why they needn't be.
    private static readonly Dictionary<string, string[]> Exempt = new()
    {
        ["The browser positions a popup in its top layer."] =
        [
            ".tb-ai-prompt--inline", ".tb-cascader__popup", ".tb-date-range__panel", ".tb-menu__list",
            ".tb-nav-menu__popup", ".tb-popover__panel", ".tb-select__listbox", ".tb-select__popup",
        ],
        ["It's as large as what it holds, and clips only its corners or a slide."] =
        [
            ".tb-accordion--outlined", ".tb-accordion__item", ".tb-card__footer", ".tb-card__media",
            ".tb-carousel__slides", ".tb-pdf-print__page",
        ],
        ["The component's root or box around it is positioned, and scrolls or clips too."] =
        [
            ":is(th, td)", ".tb-autocomplete__cell", ".tb-data-grid__actions-ruler", ".tb-data-grid__sort",
            ".tb-dialog__title", ".tb-nav-menu__label", ".tb-pdf-side",
            ".tb-scheduler__event--timeline", ".tb-scheduler__event-time", ".tb-scheduler__more-button",
            ".tb-sortable__item",
        ],
        ["It holds only text, or what the user writes."] =
        [
            "[data-part=\"text\"]", "span", ".tb-chart__y-sizer", ".tb-chip__label",
            ".tb-data-grid__text", ".tb-dock__title", ".tb-in-place-editor__label", ".tb-rich-text-editor__content--limited",
            ".tb-select__placeholder",
        ],
        ["Its base class is positioned."] = [".tb-splitter__pane--collapsed", ".tb-tree--virtual"],
        ["It's the page itself."] = [":root[data-tb-scroll-lock]"],
    };

    [Fact]
    public void Stylesheets_ShouldPositionEachPart_WhenItScrollsOrClips()
    {
        var parts = Directory.EnumerateFiles(Path.Combine(Repository.Root, "src"), "*.css", SearchOption.AllDirectories)
            .Where(file => file.Contains("wwwroot") && !file.Contains("bundle") && !IsBuilt(file))
            .SelectMany(file => Rules(File.ReadAllText(file)))
            .SelectMany(rule => Parts(rule.Selector).Select(part => (Part: part, rule.Body, rule.Conditional)))
            .ToList();
        var positioned = parts.Where(rule => !rule.Conditional && Positions().IsMatch(rule.Body))
            .SelectMany(rule => Names(rule.Part)).Where(name => name.StartsWith('.')).ToHashSet();
        var loose = parts.Where(rule => Clips().IsMatch(rule.Body) && !Positions().IsMatch(rule.Body)
                && !Names(rule.Part).Any(positioned.Contains))
            .Select(rule => Names(rule.Part)[0]).Distinct().Order(StringComparer.Ordinal).ToList();

        // Position a new part in trailblazor.css, beside the others, or say here why it needn't be.
        Assert.Equal(Exempt.Values.SelectMany(names => names).Order(StringComparer.Ordinal), loose);
    }

    private static bool IsBuilt(string file) => Path.GetRelativePath(Repository.Root, file)
        .Split(Path.DirectorySeparatorChar).Any(folder => folder is "bin" or "obj");

    // Every rule with its selector list and declarations, and whether it's inside a condition such as @media, which may
    // not hold.
    private static IEnumerable<(string Selector, string Body, bool Conditional)> Rules(string css)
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
                    yield return (selector, css[start..at], open.Any(outer => !outer.StartsWith("@layer",
                        StringComparison.Ordinal)));
                }
            }
            else if (css[at] != ';' || open.TryPeek(out var inside) && !inside.StartsWith('@'))
            {
                continue;
            }

            start = at + 1;
        }
    }

    // The element each selector in the list styles, which is what follows its last space, `>`, `+` or `~`.
    private static IEnumerable<string> Parts(string selectors) => Split(selectors, ',')
        .SelectMany(selector => WholeWhere().Match(selector) is { Success: true } where
            ? Parts(where.Groups[1].Value) : [Split(selector, ' ', '>', '+', '~')[^1]])
        .Where(part => !part.Contains("::"));

    // The part's classes, or when it has none, its element.
    private static string[] Names(string part) =>
        [.. Classes().Matches(Without().Replace(part, "")).Select(name => name.Value)
            .DefaultIfEmpty(part.StartsWith(':') ? part : part.Split(':')[0])];

    // Splits at the separators that aren't inside parentheses or brackets.
    private static List<string> Split(string text, params char[] separators)
    {
        var (depth, start) = (0, 0);
        List<string> pieces = [];
        for (var at = 0; at <= text.Length; at++)
        {
            if (at == text.Length || depth == 0 && separators.Contains(text[at]))
            {
                pieces.Add(text[start..at].Trim());
                start = at + 1;
            }
            else
            {
                depth += text[at] is '(' or '[' ? 1 : text[at] is ')' or ']' ? -1 : 0;
            }
        }

        return [.. pieces.Where(piece => piece.Length > 0)];
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"(?:^|[;\s])position:\s*(?:relative|absolute|fixed|sticky)")]
    private static partial Regex Positions();

    [GeneratedRegex(@"(?:^|[;\s])overflow(?:-[a-z]+)?:[^;]*(?:auto|scroll|hidden|clip)")]
    private static partial Regex Clips();

    [GeneratedRegex(@"^:where\((.*)\)$")]
    private static partial Regex WholeWhere();

    [GeneratedRegex(@"\.[\w-]+")]
    private static partial Regex Classes();

    [GeneratedRegex(@":(?:not|has)\((?:[^()]|\([^()]*\))*\)")]
    private static partial Regex Without();
}
