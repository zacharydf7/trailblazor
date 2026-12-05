using System.Text.RegularExpressions;

namespace Trailblazor;

// Reads a keyboard shortcut such as "Mod+K": any of Mod, Ctrl, Alt, Shift and Meta, then one key.
internal static class KeyShortcut
{
    // Each modifier by the exact name aria-keyshortcuts takes; Mod becomes Control or Meta there.
    private static readonly Dictionary<string, string> Modifiers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Mod"] = "Mod", ["Ctrl"] = "Control", ["Alt"] = "Alt", ["Shift"] = "Shift", ["Meta"] = "Meta",
    };

    // Alternates are separated by spaces, as aria-keyshortcuts separates them; spaces around a plus sign don't count.
    public static IReadOnlyList<string> Chords(string keys) =>
        Regex.Replace(keys, @"\s*\+\s*", "+").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    // The keys' chords, or a message naming the one that can't be read.
    public static IReadOnlyList<string> Read(string keys, string component)
    {
        var chords = Chords(keys);
        var unread = chords.Count == 0 ? keys : chords.FirstOrDefault(chord => !IsValid(chord));
        return unread is null ? chords : throw new InvalidOperationException($"{component} can't read the keys "
            + $"\"{unread}\": end each alternate with one key, after any of Mod, Ctrl, Alt, Shift and Meta, as in "
            + "\"Mod+S\" or \"Ctrl+Shift+P\", and separate alternates with spaces, as in \"E Ctrl+E\".");
    }

    public static void Check(string? shortcut, string component)
    {
        if (shortcut is not null && !IsValid(shortcut))
        {
            throw new InvalidOperationException($"{component} can't read the shortcut \"{shortcut}\": end it with one "
                + "key, after any of Mod, Ctrl, Alt, Shift and Meta, as in \"Mod+S\".");
        }
    }

    public static bool IsValid(string shortcut) => shortcut.Split('+') is [.. var modifiers, var key]
        && key.Trim().Length > 0 && modifiers.All(modifier => Modifiers.ContainsKey(modifier.Trim()));

    // The same shortcut written one way: each modifier by its name here, in the order Mod, Ctrl, Alt, Shift, Meta.
    public static string Normalize(string shortcut)
    {
        string[] order = ["Mod", "Ctrl", "Alt", "Shift", "Meta"];
        var parts = shortcut.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = order.Where(name => parts[..^1].Contains(name, StringComparer.OrdinalIgnoreCase));
        return string.Join('+', modifiers.Append(parts[^1]));
    }

    // A shortcut of one character, Space or Plus, with Shift at most, fires on a key people type. A named key such as
    // Escape or F2 doesn't.
    public static bool IsCharacterKey(string shortcut) => shortcut.Split('+') is [.. var modifiers, var key]
        && (key.Trim().Length == 1 || key.Trim().Equals("Space", StringComparison.OrdinalIgnoreCase)
            || key.Trim().Equals("Plus", StringComparison.OrdinalIgnoreCase))
        && modifiers.All(modifier => string.Equals(modifier.Trim(), "Shift", StringComparison.OrdinalIgnoreCase));

    // For aria-keyshortcuts: Mod is ⌘ on Apple devices and Ctrl elsewhere, so "Mod+K" gives "Control+K Meta+K".
    public static string Aria(string shortcut)
    {
        var parts = shortcut.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = parts[..^1].Select(part => Modifiers[part]).ToList();
        string With(string mod) =>
            string.Join('+', modifiers.Select(modifier => modifier == "Mod" ? mod : modifier).Append(parts[^1]));
        return modifiers.Contains("Mod") ? $"{With("Control")} {With("Meta")}" : With("");
    }
}
