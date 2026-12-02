using System.Text.RegularExpressions;
using Trailblazor;
using Trailblazor.Icons.Generator;

// Writes a static class of icons from a folder of SVG files, Trailblazor.Icons.Material's classes from an unpacked
// @material-symbols/svg-400 npm package and the older names in the output folder's MaterialIconsNames.txt, or
// Trailblazor.Icons.Tabler's classes from an unpacked @tabler/icons npm package:
// dotnet run --project tools/Trailblazor.Icons.Generator -- svg <folder> <output file> --class AppIcons --namespace App
// dotnet run --project tools/Trailblazor.Icons.Generator -- material <package folder> src/Trailblazor.Icons.Material
// dotnet run --project tools/Trailblazor.Icons.Generator -- tabler <package folder> src/Trailblazor.Icons.Tabler
const string Usage = """
    Usage:
      svg <folder of SVG files> <output .cs file> --class <name> --namespace <namespace> [--view-box "<box>"]
          [--stroke <width>]

    For regenerating Trailblazor's own icon packages:
      material <unpacked @material-symbols/svg-400 package folder> <output folder>
      tabler <unpacked @tabler/icons package folder> <output folder>
    """;

try
{
    switch (args)
    {
        case ["svg", var folder, var output, .. var options] when Options(options) is { } named
            && named.TryGetValue("--class", out var className) && named.TryGetValue("--namespace", out var space):
            var origin = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
            var icons = IconSet.Read(folder, named.GetValueOrDefault("--view-box"), named.GetValueOrDefault("--stroke"));
            File.WriteAllText(output, IconSet.Source(origin, space, null, className,
                $"Icons made from the SVG files in {origin}.",
                icons.Select(icon => KeyValuePair.Create(icon.Key, IconSet.Expression(icon.Value)))));
            Console.WriteLine($"Wrote {icons.Count} icons to {output}.");
            return 0;
        case ["material", var package, var output]:
            WriteMaterial(package, output);
            return 0;
        case ["tabler", var package, var output]:
            WriteTabler(package, output);
            return 0;
        default:
            Console.Error.WriteLine(Usage);
            return 1;
    }
}
catch (Exception exception) when (exception is InvalidOperationException or IOException)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

// Each option with its value, or null when one has none, isn't known or is given twice.
static Dictionary<string, string>? Options(string[] options)
{
    string[] known = ["--class", "--namespace", "--view-box", "--stroke"];
    if (options.Length % 2 != 0)
    {
        return null;
    }

    var named = new Dictionary<string, string>();
    foreach (var option in options.Chunk(2))
    {
        if (!known.Contains(option[0]) || !named.TryAdd(option[0], option[1]))
        {
            return null;
        }
    }

    return named;
}

static void WriteMaterial(string package, string output)
{
    var version = PackageVersion(package);
    var renames = File.ReadLines(Path.Combine(output, "MaterialIconsNames.txt"))
        .Where(line => line.Length > 0 && !line.StartsWith('#'))
        .Select(line => line.Split(' ') is [var old, var symbol, .. var marks]
            && marks.All(mark => mark is "outline" or "filled" or "drawing")
                ? (Old: old, Symbol: symbol, Outline: marks.Contains("outline"), Filled: marks.Contains("filled"),
                    Drawing: marks.Contains("drawing"))
                : throw new InvalidOperationException(
                    $"MaterialIconsNames.txt's line \"{line}\" isn't a name, a symbol and known marks."))
        .Where(rename => rename.Symbol != "-").ToList();
    foreach (var style in new[] { "Outlined", "Rounded", "Sharp" })
    {
        var folder = Path.Combine(package, style.ToLowerInvariant());
        var names = Directory.GetFiles(folder, "*.svg").Select(Path.GetFileNameWithoutExtension).OfType<string>()
            .Where(name => !name.EndsWith("-fill", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList();
        var plain = new List<KeyValuePair<string, string>>();
        var filled = new List<KeyValuePair<string, string>>();
        foreach (var name in names)
        {
            var path = MaterialPath(Path.Combine(folder, $"{name}.svg"));
            var filledPath = MaterialPath(Path.Combine(folder, $"{name}-fill.svg"));
            var property = IconSet.PropertyName(name)!;
            plain.Add(KeyValuePair.Create(property, $"new({IconSet.Literal(path)}, ViewBox)"));
            filled.Add(KeyValuePair.Create(property, filledPath == path
                ? $"{style}.{property}"
                : $"new({IconSet.Literal(filledPath)}, ViewBox)"));
        }

        var symbols = plain.Select(icon => icon.Key).ToHashSet();
        var aliases = new List<IconAlias>();
        var filledAliases = new List<IconAlias>();
        foreach (var (old, symbol, outline, solid, drawing) in renames)
        {
            var alias = IconSet.PropertyName(old)!;
            var target = IconSet.PropertyName(symbol)!;
            if (!symbols.Contains(target))
            {
                throw new InvalidOperationException(
                    $"MaterialIconsNames.txt renames {old} to {symbol}, which the package doesn't have.");
            }

            if (symbols.Contains(alias))
            {
                throw new InvalidOperationException(
                    $"MaterialIconsNames.txt lists {old}, which the package now has; remove its line.");
            }

            aliases.Add(Alias(old, alias, solid ? $"{style}Filled.{target}" : target, drawing));
            filledAliases.Add(Alias(old, alias, outline ? $"{style}.{target}" : target, drawing));
        }

        Write(style, $"Material Symbols in the {style} style.", plain, aliases);
        Write($"{style}Filled", $"Material Symbols in the {style} style, filled.", filled, filledAliases);
    }

    static IconAlias Alias(string old, string name, string target, bool drawing) => new(name, target, drawing
        ? $"Material Icons' <c>{old}</c>, which Material Symbols dropped; use <see cref=\"{target}\"/>, which draws "
            + "the same mark."
        : $"Material Icons' <c>{old}</c>, which Material Symbols renamed <see cref=\"{target}\"/>; use that name "
            + "instead.");

    void Write(string className, string summary, List<KeyValuePair<string, string>> properties,
        List<IconAlias> aliases) =>
        File.WriteAllText(Path.Combine(output, $"MaterialSymbols.{className}.g.cs"),
            IconSet.Source($"@material-symbols/svg-400 {version} and MaterialIconsNames.txt",
                "Trailblazor.Icons.Material", "MaterialSymbols", className, summary, properties, aliases));
}

// Every icon in the package is one path on the same 960-unit grid, which MaterialSymbols.ViewBox holds.
static string MaterialPath(string file)
{
    var icon = IconSet.Load(file);
    if (icon.ViewBox != "0 -960 960 960" || !Regex.IsMatch(icon.Svg, "^<path d=\"[^\"]+\" />$"))
    {
        throw new InvalidOperationException($"{file} isn't a single path on the 960-unit grid.");
    }

    return icon.Svg;
}

static void WriteTabler(string package, string output)
{
    var version = PackageVersion(package);
    foreach (var (style, summary) in new[] { ("Outline", "Tabler Icons' outline icons, drawn with 2-unit strokes."),
        ("Filled", "Tabler Icons' filled icons.") })
    {
        var folder = Path.Combine(package, "icons", style.ToLowerInvariant());
        var properties = IconSet.Read(folder).Select(icon =>
            KeyValuePair.Create(icon.Key, $"new({IconSet.Literal(TablerSvg($"{style}.{icon.Key}", icon.Value))})"));
        File.WriteAllText(Path.Combine(output, $"TablerIcons.{style}.g.cs"), IconSet.Source($"@tabler/icons {version}",
            "Trailblazor.Icons.Tabler", "TablerIcons", style, summary, properties));
    }
}

// Every Tabler icon is on the 24-unit grid, Icon's default, and starts with a transparent square that only keeps its
// bounds in design tools, so it's left out.
static string TablerSvg(string name, Icon icon)
{
    const string Bounds = "<path stroke=\"none\" d=\"M0 0h24v24H0z\" fill=\"none\" />";
    if (icon.ViewBox != "0 0 24 24" || !icon.Svg.Contains(Bounds, StringComparison.Ordinal))
    {
        throw new InvalidOperationException($"{name} isn't on Tabler's 24-unit grid or lacks its bounding square.");
    }

    return icon.Svg.Replace(Bounds, "", StringComparison.Ordinal);
}

static string PackageVersion(string package) =>
    Regex.Match(File.ReadAllText(Path.Combine(package, "package.json")), "\"version\": \"([^\"]+)\"").Groups[1].Value;
