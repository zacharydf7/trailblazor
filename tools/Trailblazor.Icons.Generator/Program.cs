using System.Text.RegularExpressions;
using Trailblazor;
using Trailblazor.Icons.Generator;

// Writes a static class of icons from a folder of SVG files, or Trailblazor.Icons.Material's classes from an unpacked
// @material-symbols/svg-400 npm package:
// dotnet run --project tools/Trailblazor.Icons.Generator -- svg <folder> <output file> --class AppIcons --namespace App
// dotnet run --project tools/Trailblazor.Icons.Generator -- material <package folder> src/Trailblazor.Icons.Material
const string Usage = """
    Usage:
      svg <folder of SVG files> <output .cs file> --class <name> --namespace <namespace> [--view-box "<box>"]
          [--stroke <width>]
      material <unpacked @material-symbols/svg-400 package folder> <output folder>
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
    var version = Regex.Match(File.ReadAllText(Path.Combine(package, "package.json")), "\"version\": \"([^\"]+)\"")
        .Groups[1].Value;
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

        Write(style, $"Material Symbols in the {style} style.", plain);
        Write($"{style}Filled", $"Material Symbols in the {style} style, filled.", filled);
    }

    void Write(string className, string summary, List<KeyValuePair<string, string>> properties) =>
        File.WriteAllText(Path.Combine(output, $"MaterialSymbols.{className}.g.cs"),
            IconSet.Source($"@material-symbols/svg-400 {version}", "Trailblazor.Icons.Material", "MaterialSymbols",
                className, summary, properties));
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
