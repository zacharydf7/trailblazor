using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Trailblazor.Icons.Generator;

/// <summary>Turns SVG files into a static class with an <see cref="Icon"/> property for each, as the Material pack
/// is made.</summary>
public static class IconSet
{
    /// <summary>Reads every SVG file in a folder, keyed by the property name its file name gives.</summary>
    /// <param name="folder">The folder that holds the SVG files.</param>
    /// <param name="viewBox">The view box for a file whose <c>&lt;svg&gt;</c> gives none.</param>
    /// <param name="strokeWidth">Draws a file that sets no fill or stroke as outlines of this width.</param>
    public static SortedDictionary<string, Icon> Read(string folder, string? viewBox = null, string? strokeWidth = null)
    {
        var icons = new SortedDictionary<string, Icon>(StringComparer.Ordinal);
        var files = new Dictionary<string, string>();
        foreach (var file in Directory.GetFiles(folder, "*.svg").Order(StringComparer.Ordinal))
        {
            var fileName = Path.GetFileName(file);
            var name = PropertyName(Path.GetFileNameWithoutExtension(file))
                ?? throw new InvalidOperationException($"{fileName} has no letter or digit to name its icon after.");
            if (!files.TryAdd(name, fileName))
            {
                throw new InvalidOperationException(
                    $"{files[name]} and {fileName} would both be named {name}; rename one of them.");
            }

            icons.Add(name, Load(file, viewBox, strokeWidth));
        }

        return icons;
    }

    /// <summary>Reads one SVG file as <see cref="Icon.FromSvg"/> does.</summary>
    public static Icon Load(string file, string? viewBox = null, string? strokeWidth = null)
    {
        try
        {
            var root = XElement.Load(file);
            if (viewBox is not null && root.Attribute("viewBox") is null)
            {
                root.SetAttributeValue("viewBox", viewBox);
            }

            if (strokeWidth is not null && root.Attribute("fill") is null && root.Attribute("stroke") is null)
            {
                root.SetAttributeValue("fill", "none");
                root.SetAttributeValue("stroke", "currentColor");
                root.SetAttributeValue("stroke-width", strokeWidth);
                root.SetAttributeValue("stroke-linecap", "round");
                root.SetAttributeValue("stroke-linejoin", "round");
            }

            return Icon.FromSvg(root.ToString(SaveOptions.DisableFormatting));
        }
        catch (Exception exception) when (exception is XmlException or ArgumentException)
        {
            throw new InvalidOperationException($"{file}: {exception.Message}", exception);
        }
    }

    /// <summary>The property name for an icon's file name: <c>add_circle</c> and <c>arrow-up</c> become
    /// <c>AddCircle</c> and <c>ArrowUp</c>, and <c>10k</c> becomes <c>_10k</c>, since a name can't start with a
    /// digit. It's null for a name with no letter or digit.</summary>
    public static string? PropertyName(string name)
    {
        var words = Regex.Split(name, @"[^\p{L}\p{Nd}]+").Where(word => word.Length > 0);
        var pascal = string.Concat(words.Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
        return pascal.Length == 0 ? null : char.IsDigit(pascal[0]) ? $"_{pascal}" : pascal;
    }

    /// <summary>The icon as the C# expression that makes it.</summary>
    public static string Expression(Icon icon) => $"new({Literal(icon.Svg)}, {Literal(icon.ViewBox)})";

    /// <summary>A C# string literal of the text.</summary>
    public static string Literal(string text) => "\"" + text.Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal).Replace("\t", "\\t", StringComparison.Ordinal) + "\"";

    // Names a property can't take: object's members, which it would hide.
    private static readonly string[] Taken = ["Equals", "GetHashCode", "GetType", "ToString", "ReferenceEquals",
        "MemberwiseClone", "Finalize"];

    /// <summary>The source of a static class with the given properties, each its own member so that trimming leaves
    /// out the icons an app never uses.</summary>
    /// <param name="origin">What the icons were made from, for the file's header.</param>
    /// <param name="space">The class's namespace.</param>
    /// <param name="container">A static partial class to nest the class in, or null for none.</param>
    /// <param name="className">The class's name.</param>
    /// <param name="summary">The class's XML doc summary.</param>
    /// <param name="properties">Each property's name and the C# expression for its icon.</param>
    /// <param name="aliases">Older names for some of the icons, as hidden properties after the others.</param>
    public static string Source(string origin, string space, string? container, string className, string summary,
        IEnumerable<KeyValuePair<string, string>> properties, IEnumerable<IconAlias>? aliases = null)
    {
        var indent = container is null ? "" : "    ";
        var source = new StringBuilder()
            .AppendLine("// <auto-generated>")
            .AppendLine($"// Made by tools/Trailblazor.Icons.Generator from {origin}.")
            .AppendLine("// </auto-generated>")
            .AppendLine("#pragma warning disable CS1591")
            .AppendLine();

        // Code in Trailblazor's own namespaces sees Icon already.
        if (space != "Trailblazor" && !space.StartsWith("Trailblazor.", StringComparison.Ordinal))
        {
            source.AppendLine("using Trailblazor;").AppendLine();
        }

        source.AppendLine($"namespace {space};").AppendLine();
        if (container is not null)
        {
            source.AppendLine($"public static partial class {container}").AppendLine("{");
        }

        source.AppendLine($"{indent}/// <summary>{new XText(summary)}</summary>")
            .AppendLine($"{indent}public static class {className}")
            .AppendLine($"{indent}{{");
        foreach (var (name, expression) in properties)
        {
            if (name == className || Taken.Contains(name))
            {
                throw new InvalidOperationException($"An icon can't be named {name}, which {className} already has; "
                    + "rename its file.");
            }

            source.AppendLine($"{indent}    public static Icon {name} => {expression};");
        }

        foreach (var alias in aliases ?? [])
        {
            source.AppendLine()
                .AppendLine($"{indent}    /// <summary>{alias.Summary}</summary>")
                .AppendLine($"{indent}    [System.ComponentModel.EditorBrowsable("
                    + "System.ComponentModel.EditorBrowsableState.Never)]")
                .AppendLine($"{indent}    public static Icon {alias.Name} => {alias.Target};");
        }

        source.AppendLine($"{indent}}}");
        if (container is not null)
        {
            source.AppendLine("}");
        }

        return source.ToString();
    }
}

/// <summary>An older name for an icon of the class, kept so code that uses it still compiles.</summary>
/// <param name="Name">The older name.</param>
/// <param name="Target">The name of the icon it returns.</param>
/// <param name="Summary">Its XML doc summary, which may hold tags such as <c>&lt;see cref="..."/&gt;</c>.</param>
public sealed record IconAlias(string Name, string Target, string Summary);
