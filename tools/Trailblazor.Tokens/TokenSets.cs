using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trailblazor.Tokens;

// The stylesheet's theme tokens as Design Tokens Community Group (DTCG 2025.10) files: tokens.json holds every token in
// light mode with the default palette and density, tokens.<palette>.json holds all of a palette's colors, and each
// other file holds only what it changes. They load over tokens.json in this order: tokens.dark.json, then
// tokens.<palette>.json and tokens.<palette>.dark.json, then a density's.
public static class TokenSets
{
    // The vendor key, from the docs site's domain, for what DTCG has no place for.
    public const string Extension = "dev.trailblazor";

    // The same bytes on every system, with apostrophes and plus signs left as they are.
    private static readonly JsonSerializerOptions Options =
        new() { WriteIndented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static IReadOnlyList<(string Name, string Json)> Write(string css)
    {
        var sheet = Stylesheet.Parse(css);
        string? Root(string name) => sheet.Root.GetValueOrDefault(name);
        var everything = sheet.Root.Keys.Where(IsPublic).ToList();
        List<(string, string)> files =
        [
            ("tokens.json", Set($"Trailblazor's theme tokens in light mode, with the {sheet.DefaultPalette} palette "
                + "and the comfortable density.", everything, Root, dark: false, beneath: null)),
            ("tokens.dark.json", Set("What dark mode changes. Load it over tokens.json.", everything, Root, dark: true,
                beneath: Root)),
        ];
        foreach (var (palette, tokens) in sheet.Palettes)
        {
            string? Lookup(string name) => tokens.GetValueOrDefault(name) ?? Root(name);
            var names = tokens.Keys.Concat(sheet.PaletteDerived).Where(IsPublic).Distinct().ToList();
            files.Add(($"tokens.{palette}.json", Set($"The {palette} palette in light mode. Load it over tokens.json, "
                + "and over tokens.dark.json for dark mode.", names, Lookup, dark: false, beneath: null)));
            files.Add(($"tokens.{palette}.dark.json", Set($"What dark mode changes in the {palette} palette. Load it "
                + $"over tokens.{palette}.json.", names, Lookup, dark: true, beneath: Lookup)));
        }

        foreach (var (density, tokens) in sheet.Densities)
        {
            string? Lookup(string name) => tokens.GetValueOrDefault(name) ?? Root(name);
            files.Add(($"tokens.{density}.json", Set($"What the {density} density changes. Load it last.",
                [.. tokens.Keys.Where(IsPublic)], Lookup, dark: false, beneath: Root)));
        }

        return files;
    }

    private static bool IsPublic(string name) => name.StartsWith("--tb-", StringComparison.Ordinal);

    // The set's tokens, leaving out each one that is the same in the light mode of what it loads over. A value with no
    // DTCG form is kept as CSS under the vendor key.
    private static string Set(string description, IReadOnlyList<string> names, Func<string, string?> lookup, bool dark,
        Func<string, string?>? beneath)
    {
        var root = new JsonObject { ["$description"] = description };
        var css = new JsonObject();
        foreach (var name in names)
        {
            var (token, value) = TokenValue.Map(name, lookup, dark);
            if (beneath is not null && TokenValue.Map(name, beneath, dark: false) is var under
                && JsonNode.DeepEquals(token, under.Token) && (token is not null || value == under.Css))
            {
                continue;
            }

            if (token is null)
            {
                css[name] = value;
                continue;
            }

            var path = TokenValue.Path(name).Split('.');
            var group = root[path[0]] as JsonObject ?? (JsonObject)(root[path[0]] = new JsonObject());
            group[path[1]] = token;
        }

        if (css.Count > 0)
        {
            root["$extensions"] = new JsonObject
            {
                [Extension] = new JsonObject
                {
                    ["note"] = "These tokens' values are CSS with no DTCG form, kept as the stylesheet writes them.",
                    ["css"] = css,
                },
            };
        }

        return root.ToJsonString(Options) + "\n";
    }
}
