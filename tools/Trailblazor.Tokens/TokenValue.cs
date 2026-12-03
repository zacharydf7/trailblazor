using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Trailblazor.Tokens;

// One custom property as a DTCG token: its type from its name, and its value in one mode as an alias, a DTCG value or,
// for a color the stylesheet works out with a formula, the color that formula gives. A value with no DTCG form, such
// as a calc() of rem and px, maps to null.
public static partial class TokenValue
{
    private sealed record Oklch(decimal L, decimal C, decimal H, decimal? Alpha);

    // The name's last word under the rest, so --tb-font-size-sm is font-size.sm and a scale's steps share a group.
    public static string Path(string name) =>
        Name().Match(name) is { Success: true } match ? $"{match.Groups[1].Value}.{match.Groups[2].Value}"
            : throw new InvalidOperationException($"{name} has no group to file it under.");

    public static string Type(string name, string value) => name switch
    {
        _ when name.Contains("color", StringComparison.Ordinal)
            || name.StartsWith("--tb-border-", StringComparison.Ordinal)
            || name.StartsWith("--tb-chart-", StringComparison.Ordinal)
            || name is "--tb-scrollbar-thumb" or "--tb-scrollbar-track"
            || value.StartsWith("oklch(", StringComparison.Ordinal) => "color",
        _ when name.StartsWith("--tb-font-family", StringComparison.Ordinal) => "fontFamily",
        _ when name.StartsWith("--tb-font-weight-", StringComparison.Ordinal) => "fontWeight",
        _ when name.StartsWith("--tb-motion-duration-", StringComparison.Ordinal) => "duration",
        _ when name.StartsWith("--tb-motion-easing-", StringComparison.Ordinal) => "cubicBezier",
        _ when name.StartsWith("--tb-shadow-", StringComparison.Ordinal) => "shadow",
        _ when name.StartsWith("--tb-line-height-", StringComparison.Ordinal) || name == "--tb-disabled-opacity" =>
            "number",
        _ => "dimension",
    };

    // The token, or null with the value in this mode when it has no DTCG form.
    public static (JsonObject? Token, string Css) Map(string name, Func<string, string?> lookup, bool dark)
    {
        var css = lookup(name) ?? throw new InvalidOperationException($"{name} isn't declared.");
        var value = InMode(css, dark);
        var type = Type(name, value);
        string? source = null;
        JsonNode? json = Alias(value) is { } alias ? alias : type switch
        {
            "color" => Color(value, lookup, dark, ref source),
            "dimension" => Dimension(value),
            "number" or "fontWeight" => Number(value),
            "duration" => Duration().Match(value) is { Success: true } match
                ? new JsonObject { ["value"] = (double)Parse(match.Groups[1].Value), ["unit"] = match.Groups[2].Value }
                : null,
            "cubicBezier" => CubicBezier().Match(value) is { Success: true } match
                && Split(match.Groups[1].Value, ',') is { Count: 4 } points
                ? new JsonArray([.. points.Select(point => (JsonNode?)(double)Parse(point))]) : null,
            "fontFamily" => new JsonArray([.. Split(value, ',').Select(font => (JsonNode?)font.Trim('"', '\''))]),
            "shadow" => Shadow(value, lookup, dark),
            _ => null,
        };
        if (json is null)
        {
            return (null, value);
        }

        var token = new JsonObject { ["$type"] = type, ["$value"] = json };
        if (source is not null)
        {
            token["$description"] =
                $"Worked out from {Path(source)} by the stylesheet's formula, for this file's palette and mode.";
        }

        return (token, value);
    }

    // The value with each light-dark() replaced by its light or dark argument.
    public static string InMode(string value, bool dark)
    {
        for (var start = value.IndexOf("light-dark(", StringComparison.Ordinal); start >= 0;
            start = value.IndexOf("light-dark(", StringComparison.Ordinal))
        {
            var open = start + "light-dark(".Length;
            var close = Closing(value, open);
            var arguments = Split(value[open..close], ',');
            value = value[..start] + arguments[dark ? 1 : 0] + value[(close + 1)..];
        }

        return value;
    }

    private static JsonValue? Alias(string value) =>
        Variable().Match(value) is { Success: true } match
        && match.Groups[1].Value.StartsWith("--tb-", StringComparison.Ordinal)
            ? JsonValue.Create($"{{{Path(match.Groups[1].Value)}}}") : null;

    private static JsonNode? Color(string value, Func<string, string?> lookup, bool dark, ref string? source)
    {
        if (value == "white")
        {
            return new JsonObject { ["colorSpace"] = "srgb", ["components"] = new JsonArray(1, 1, 1) };
        }

        if (value == "transparent")
        {
            return new JsonObject { ["colorSpace"] = "srgb", ["components"] = new JsonArray(0, 0, 0), ["alpha"] = 0 };
        }

        if (Resolve(value, lookup, dark, ref source) is not { } color)
        {
            return null;
        }

        var json = new JsonObject
        {
            ["colorSpace"] = "oklch",
            ["components"] = new JsonArray((double)color.L, (double)color.C, (double)color.H),
        };
        if (color.Alpha is { } alpha)
        {
            json["alpha"] = (double)alpha;
        }

        return json;
    }

    // An oklch() color, following var() through the set's tokens and working out relative colors and a color mixed
    // with transparent. The first public token passed through is the source a worked-out color names.
    private static Oklch? Resolve(string value, Func<string, string?> lookup, bool dark, ref string? source)
    {
        value = InMode(value, dark).Trim();
        if (Variable().Match(value) is { Success: true } variable)
        {
            var name = variable.Groups[1].Value;
            if (name.StartsWith("--tb-", StringComparison.Ordinal))
            {
                source ??= name;
            }

            return lookup(name) is { } next ? Resolve(next, lookup, dark, ref source) : null;
        }

        if (Function(value, "oklch") is not { } oklch)
        {
            return Function(value, "color-mix") is { } mix ? Mix(mix, lookup, dark, ref source) : null;
        }

        var parts = Split(oklch, ' ');
        if (parts is ["from", var origin, var lightness, var chroma, var hue])
        {
            return Resolve(origin, lookup, dark, ref source) is not { } from ? null
                : new(Channel.Evaluate(lightness, from.L, from.C, from.H),
                    Channel.Evaluate(chroma, from.L, from.C, from.H), Channel.Evaluate(hue, from.L, from.C, from.H),
                    from.Alpha);
        }

        return parts switch
        {
            [var l, var c, var h] => new(Parse(l), Parse(c), Parse(h), null),
            [var l, var c, var h, "/", var alpha] => new(Parse(l), Parse(c), Parse(h), Parse(alpha)),
            _ => null,
        };
    }

    // Mixing a color with transparent keeps the color and scales its alpha by the color's share.
    private static Oklch? Mix(string arguments, Func<string, string?> lookup, bool dark, ref string? source)
    {
        if (Split(arguments, ',') is not ["in srgb", var first, "transparent"]
            || Split(first, ' ') is not [var color, var share] || !share.EndsWith('%')
            || Resolve(color, lookup, dark, ref source) is not { } mixed)
        {
            return null;
        }

        return mixed with { Alpha = (mixed.Alpha ?? 1) * Parse(share[..^1]) / 100 };
    }

    private static JsonObject? Shadow(string value, Func<string, string?> lookup, bool dark)
    {
        var parts = Split(value, ' ');
        string? source = null;
        if (parts.Count is < 3 or > 5 || Color(parts[^1], lookup, dark, ref source) is not { } color)
        {
            return null;
        }

        var lengths = parts[..^1].Select(Dimension).ToList();
        if (lengths.Any(length => length is null))
        {
            return null;
        }

        // CSS leaves out a zero blur and spread.
        while (lengths.Count < 4)
        {
            lengths.Add(Dimension("0"));
        }

        return new JsonObject
        {
            ["color"] = color, ["offsetX"] = lengths[0], ["offsetY"] = lengths[1], ["blur"] = lengths[2],
            ["spread"] = lengths[3],
        };
    }

    private static JsonObject? Dimension(string value) =>
        value == "0" ? new JsonObject { ["value"] = 0, ["unit"] = "px" }
        : Length().Match(value) is { Success: true } match
            ? new JsonObject { ["value"] = (double)Parse(match.Groups[1].Value), ["unit"] = match.Groups[2].Value }
            : null;

    private static JsonValue? Number(string value) =>
        TryParse(value) is { } number ? JsonValue.Create((double)number) : null;

    // Decimal, so a worked-out channel such as 0.33 - 0.06 comes out as 0.27 and not a binary fraction near it.
    public static decimal Parse(string value) =>
        TryParse(value) ?? throw new InvalidOperationException($"{value} isn't a number.");

    public static decimal? TryParse(string value) =>
        decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    // The arguments of a value that is one call of the function, such as oklch(...).
    private static string? Function(string value, string name) =>
        value.StartsWith($"{name}(", StringComparison.Ordinal) && Closing(value, name.Length + 1) == value.Length - 1
            ? value[(name.Length + 1)..^1] : null;

    private static int Closing(string value, int open)
    {
        var end = open;
        for (var depth = 1; depth > 0; end++)
        {
            depth += value[end] switch { '(' => 1, ')' => -1, _ => 0 };
        }

        return end - 1;
    }

    // The parts of a value between separators that aren't inside parentheses.
    public static List<string> Split(string value, char separator)
    {
        var parts = new List<string>();
        var depth = 0;
        var start = 0;
        for (var index = 0; index < value.Length; index++)
        {
            depth += value[index] switch { '(' => 1, ')' => -1, _ => 0 };
            if (depth == 0 && value[index] == separator)
            {
                parts.Add(value[start..index].Trim());
                start = index + 1;
            }
        }

        parts.Add(value[start..].Trim());
        return [.. parts.Where(part => part.Length > 0)];
    }

    [GeneratedRegex(@"^--tb-([\w-]+)-([a-z0-9]+)$")]
    private static partial Regex Name();

    [GeneratedRegex(@"^var\((--_?tb-[\w-]+)\)$")]
    private static partial Regex Variable();

    [GeneratedRegex(@"^(-?\d*\.?\d+)(px|rem)$")]
    private static partial Regex Length();

    [GeneratedRegex(@"^(\d*\.?\d+)(ms|s)$")]
    private static partial Regex Duration();

    [GeneratedRegex(@"^cubic-bezier\((.*)\)$")]
    private static partial Regex CubicBezier();
}
