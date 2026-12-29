using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace Trailblazor.Testing;

// Which elements a browser lays out as a box of their own rather than in a line of text. The browser puts a space
// around such an element's text in a name. bUnit has no styles to tell by, so this goes by HTML's block elements and
// the library's own stylesheets; an app's CSS isn't seen.
internal static partial class PartLayout
{
    private static readonly HashSet<string> BlockElements =
    [
        "address", "article", "aside", "blockquote", "br", "button", "dd", "details", "dialog", "div", "dl", "dt",
        "fieldset", "figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hgroup",
        "hr", "legend", "li", "main", "menu", "nav", "ol", "optgroup", "option", "p", "pre", "search", "section",
        "select", "summary", "table", "tbody", "td", "tfoot", "th", "thead", "tr", "ul",
    ];

    private static readonly Lazy<(HashSet<string> Boxes, HashSet<string> Containers)> Library = new(ReadStylesheets);

    // A flex or grid container makes a box of each element inside it.
    public static bool IsBox(IElement element) => BlockElements.Contains(element.LocalName)
        || element.ClassList.Any(Library.Value.Boxes.Contains)
        || element.ParentElement?.ClassList.Any(Library.Value.Containers.Contains) == true;

    private static (HashSet<string> Boxes, HashSet<string> Containers) ReadStylesheets()
    {
        var assembly = typeof(PartLayout).Assembly;
        HashSet<string> boxes = [], containers = [];
        foreach (var rule in assembly.GetManifestResourceNames().Where(name => name.EndsWith(".css"))
            .SelectMany(name => LibraryRule().Matches(Read(name))))
        {
            var classes = rule.Groups["name"].Captures.Select(name => name.Value).ToList();
            var body = rule.Groups["body"].Value;
            if (Box().IsMatch(body))
            {
                boxes.UnionWith(classes);
            }

            if (Container().IsMatch(body))
            {
                containers.UnionWith(classes);
            }
        }

        return (boxes, containers);

        string Read(string name)
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            return reader.ReadToEnd();
        }
    }

    // A rule for library classes alone, such as ".tb-chip, .tb-badge { ... }".
    [GeneratedRegex(@"(?<=[{};/]\s*)\.(?<name>tb-[\w-]+)(\s*,\s*\.(?<name>tb-[\w-]+))*\s*\{(?<body>[^{}]*)\}",
        RegexOptions.ExplicitCapture)]
    private static partial Regex LibraryRule();

    [GeneratedRegex(@"(?<![-\w])(display:\s*(block|flex|grid|inline-|-webkit-box)|position:\s*(absolute|fixed))")]
    private static partial Regex Box();

    [GeneratedRegex(@"(?<![-\w])display:\s*(inline-)?(flex|grid)")]
    private static partial Regex Container();
}
