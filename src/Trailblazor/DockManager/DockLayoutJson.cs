using System.Text;
using System.Text.Json;

namespace Trailblazor;

// A layout as JSON: {"version":1,"root":…,"closed":[…]}, where a group is {"panels":[…],"active":…,"size":…}, with
// "maximized":true when it fills the dock, and a split is {"split":"row" or "column","size":…,"children":[…]}. A
// layout with windows adds "floating":[…], each {"panels":[…],"active":…,"x":…,"y":…,"width":…,"height":…}, and one
// with strips "autoHidden":[…], each {"panel":…,"edge":"start", "end", "top" or "bottom","size":…}. A layout
// with closed panels adds "left":{…}, the "root", "floating" and "autoHidden" from before they closed. One with panels
// that open in browser windows of their own adds "opensInWindow":[…]. Which panel is slid out isn't written.
internal static class DockLayoutJson
{
    private const int Version = 1;

    private static readonly Dictionary<string, DockPosition> Edges = new(StringComparer.Ordinal)
    {
        ["start"] = DockPosition.Start,
        ["end"] = DockPosition.End,
        ["top"] = DockPosition.Top,
        ["bottom"] = DockPosition.Bottom,
    };

    public static string Write(DockLayout layout)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", Version);
            WriteRoot(writer, layout);
            WriteStrings(writer, "closed", layout.Closed);
            WriteWindowsAndStrips(writer, layout);
            if (layout.OpensInWindow.Count > 0)
            {
                WriteStrings(writer, "opensInWindow", layout.OpensInWindow);
            }

            if (layout.Left is { } left)
            {
                writer.WriteStartObject("left");
                WriteRoot(writer, left);
                WriteWindowsAndStrips(writer, left);
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteRoot(Utf8JsonWriter writer, DockLayout layout)
    {
        if (layout.Root is not null)
        {
            writer.WritePropertyName("root");
            Write(writer, layout.Root);
        }
    }

    private static void WriteWindowsAndStrips(Utf8JsonWriter writer, DockLayout layout)
    {
        if (layout.Floating.Count > 0)
        {
            writer.WriteStartArray("floating");
            foreach (var window in layout.Floating)
            {
                writer.WriteStartObject();
                WritePanels(writer, window.Group);
                writer.WriteNumber("x", window.X);
                writer.WriteNumber("y", window.Y);
                writer.WriteNumber("width", window.Width);
                writer.WriteNumber("height", window.Height);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        if (layout.AutoHidden.Count > 0)
        {
            writer.WriteStartArray("autoHidden");
            foreach (var hidden in layout.AutoHidden)
            {
                writer.WriteStartObject();
                writer.WriteString("panel", hidden.Panel);
                writer.WriteString("edge", Edges.Single(edge => edge.Value == hidden.Edge).Key);
                writer.WriteNumber("size", hidden.Size);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }
    }

    // Null for anything that isn't a layout this version wrote.
    public static DockLayout? Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("version", out var version)
                || !version.TryGetInt32(out var number) || number != Version)
            {
                return null;
            }

            return new(ReadRoot(root), root.TryGetProperty("closed", out var closed) ? Strings(closed) : [],
                ReadWindows(root), ReadStrips(root))
            {
                Left = root.TryGetProperty("left", out var left)
                    ? new(ReadRoot(left), null, ReadWindows(left), ReadStrips(left)) : null,
                OpensInWindow = root.TryGetProperty("opensInWindow", out var opens) ? Strings(opens) : [],
            };
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException
            or KeyNotFoundException or ArgumentException or FormatException)
        {
            return null;
        }
    }

    private static DockNode? ReadRoot(JsonElement layout) =>
        layout.TryGetProperty("root", out var node) ? Read(node) : null;

    private static List<DockFloat> ReadWindows(JsonElement layout) =>
        layout.TryGetProperty("floating", out var windows) ? [.. windows.EnumerateArray().Select(ReadWindow)] : [];

    private static List<DockAutoHidden> ReadStrips(JsonElement layout) =>
        layout.TryGetProperty("autoHidden", out var strips) ? [.. strips.EnumerateArray().Select(ReadHidden)] : [];

    private static void Write(Utf8JsonWriter writer, DockNode node)
    {
        writer.WriteStartObject();
        if (node is DockGroup group)
        {
            WritePanels(writer, group);
            if (group.Maximized)
            {
                writer.WriteBoolean("maximized", true);
            }
        }
        else
        {
            var split = (DockSplit)node;
            writer.WriteString("split", split.Vertical ? "column" : "row");
            writer.WriteStartArray("children");
            foreach (var child in split.Children)
            {
                Write(writer, child);
            }

            writer.WriteEndArray();
        }

        writer.WriteNumber("size", node.Size);
        writer.WriteEndObject();
    }

    private static void WritePanels(Utf8JsonWriter writer, DockGroup group)
    {
        WriteStrings(writer, "panels", group.Panels);
        writer.WriteString("active", group.Active);
    }

    private static void WriteStrings(Utf8JsonWriter writer, string name, IEnumerable<string> values)
    {
        writer.WriteStartArray(name);
        foreach (var value in values)
        {
            writer.WriteStringValue(value);
        }

        writer.WriteEndArray();
    }

    private static DockFloat ReadWindow(JsonElement window) => new(
        new DockGroup(Strings(window.GetProperty("panels"))) { Active = window.GetProperty("active").GetString() },
        window.GetProperty("x").GetDouble(), window.GetProperty("y").GetDouble(),
        window.GetProperty("width").GetDouble(), window.GetProperty("height").GetDouble());

    // An edge that isn't one of the four throws KeyNotFoundException, as a missing property does.
    private static DockAutoHidden ReadHidden(JsonElement hidden) =>
        new(hidden.GetProperty("panel").GetString() ?? throw new FormatException(),
            Edges[hidden.GetProperty("edge").GetString() ?? throw new FormatException()])
        {
            Size = hidden.GetProperty("size").GetDouble(),
        };

    // A missing property throws KeyNotFoundException, a value of the wrong kind InvalidOperationException, and a bad
    // size or panel id ArgumentException.
    private static DockNode Read(JsonElement node)
    {
        var size = node.GetProperty("size").GetDouble();
        if (node.TryGetProperty("panels", out var panels))
        {
            return new DockGroup(Strings(panels))
            {
                Active = node.GetProperty("active").GetString(),
                Size = size,
                Maximized = node.TryGetProperty("maximized", out var maximized) && maximized.GetBoolean(),
            };
        }

        var direction = node.GetProperty("split").GetString();
        if (direction is not ("row" or "column"))
        {
            throw new FormatException();
        }

        return new DockSplit(node.GetProperty("children").EnumerateArray().Select(Read).ToList())
        {
            Vertical = direction == "column",
            Size = size,
        };
    }

    private static List<string> Strings(JsonElement list) =>
        [.. list.EnumerateArray().Select(item => item.GetString() ?? throw new FormatException())];
}
