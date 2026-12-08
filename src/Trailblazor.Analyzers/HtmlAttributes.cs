using System.Text.RegularExpressions;

namespace Trailblazor.Analyzers;

// The attributes a component may pass on to its element: HTML's own and SVG's common ones, aria-*, data-*, an
// event such as onclick (as @onclick writes it), and the patterns an app lists in .editorconfig. The library compiles
// this file too, for the warning it logs about an attribute as the page runs.
internal static class HtmlAttributes
{
    // The .editorconfig key that lists an app's own attributes, separated by commas, with * for any text.
    public const string AppPatternsKey = "trailblazor_known_attributes";

    private static readonly HashSet<string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        // Global attributes.
        "accesskey", "autocapitalize", "autocorrect", "autofocus", "class", "contenteditable", "dir", "draggable",
        "enterkeyhint", "exportparts", "hidden", "id", "inert", "inputmode", "is", "itemid", "itemprop", "itemref",
        "itemscope", "itemtype", "lang", "nonce", "part", "popover", "role", "slot", "spellcheck", "style",
        "tabindex", "title", "translate", "writingsuggestions",
        // Forms and their controls.
        "accept", "accept-charset", "action", "alt", "autocomplete", "capture", "checked", "cols", "command",
        "commandfor", "dirname", "disabled", "enctype", "for", "form", "formaction", "formenctype", "formmethod",
        "formnovalidate", "formtarget", "height", "label", "list", "max", "maxlength", "method", "min", "minlength",
        "multiple", "name", "novalidate", "pattern", "placeholder", "popovertarget", "popovertargetaction",
        "readonly", "required", "rows", "selected", "size", "src", "step", "type", "value", "width", "wrap",
        // Links, media, tables and the rest.
        "abbr", "allow", "autoplay", "cite", "colspan", "controls", "crossorigin", "datetime", "decoding",
        "download", "fetchpriority", "headers", "href", "hreflang", "ismap", "loading", "loop", "media", "muted",
        "open", "ping", "playsinline", "poster", "preload", "referrerpolicy", "rel", "reversed", "rowspan",
        "sandbox", "scope", "sizes", "span", "srcdoc", "srcset", "start", "target", "usemap", "webkitdirectory",
        // SVG, which icons, charts, barcodes and QR codes draw.
        "fill", "fill-opacity", "fill-rule", "focusable", "opacity", "preserveaspectratio", "stroke",
        "stroke-dasharray", "stroke-dashoffset", "stroke-linecap", "stroke-linejoin", "stroke-opacity", "stroke-width",
        "transform", "viewbox", "xmlns",
    };

    public static bool IsHtml(string name) =>
        Known.Contains(name) || name.StartsWith("aria-", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("data-", StringComparison.OrdinalIgnoreCase) || IsEvent(name);

    private static bool IsEvent(string name) => name.Length > 2 && name.StartsWith("on", StringComparison.Ordinal)
        && name.All(letter => letter is >= 'a' and <= 'z');

    public static bool IsKnown(string name, string? appPatterns) => IsHtml(name)
        || (appPatterns ?? "").Split(',').Select(pattern => pattern.Trim()).Where(pattern => pattern.Length > 0)
            .Any(pattern => Regex.IsMatch(name, "^" + Regex.Escape(pattern).Replace(@"\*", ".*") + "$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
}
