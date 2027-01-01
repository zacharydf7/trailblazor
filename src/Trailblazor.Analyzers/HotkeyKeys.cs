using System.Text.RegularExpressions;

namespace Trailblazor.Analyzers;

// Reads a hotkey's keys as TbHotkey does: any of Mod, Ctrl, Alt, Shift and Meta, then one key, joined by plus signs,
// with alternates separated by spaces.
internal static class HotkeyKeys
{
    private static readonly string[] Modifiers = ["Mod", "Ctrl", "Alt", "Shift", "Meta"];

    public static bool IsReadable(string keys)
    {
        var chords = Chords(keys);
        return chords.Length > 0 && chords.All(IsReadableChord);
    }

    public static bool IsCharacterKey(string keys) => Chords(keys).Any(IsCharacterChord);

    // The alternates Chrome and Edge never let a page in a tab act on. Firefox keeps some of them.
    public static IEnumerable<string> KeptByTheBrowser(string keys) => Chords(keys).Where(chord => Split(chord) is
        ("Mod" or "Ctrl" or "Meta" or "Mod+Shift" or "Ctrl+Shift" or "Shift+Meta", "N" or "T" or "W")
        or ("Mod" or "Ctrl" or "Mod+Shift" or "Ctrl+Shift", "TAB")
        or ("Mod" or "Ctrl", "PAGEUP" or "PAGEDOWN")
        or ("Mod" or "Ctrl" or "Alt", "F4"));

    // The alternates some people can't use, each with why.
    public static IEnumerable<(string Chord, string Reason)> Clashes(string keys)
    {
        foreach (var chord in Chords(keys))
        {
            var (modifiers, key) = Split(chord);
            var controlAlt = modifiers.StartsWith("Mod+Alt", StringComparison.Ordinal)
                || modifiers.StartsWith("Ctrl+Alt", StringComparison.Ordinal);
            if (controlAlt && (key.Length == 1 || key == "PLUS"))
            {
                yield return (chord, "Ctrl+Alt is the same as AltGr, which types characters on many keyboards");
            }
            else if (controlAlt && key is "ARROWUP" or "ARROWDOWN" or "ARROWLEFT" or "ARROWRIGHT" or "HOME" or "END"
                or "PAGEUP" or "PAGEDOWN")
            {
                yield return (chord, "screen readers such as NVDA move through tables with it");
            }
            else if (modifiers.StartsWith("Ctrl+Alt", StringComparison.Ordinal))
            {
                yield return (chord, "on a Mac, the VoiceOver screen reader starts its own commands with Ctrl+Alt");
            }
            else if (key == "INSERT")
            {
                yield return (chord, "the NVDA and JAWS screen readers start their own commands with Insert");
            }
            else if (modifiers is "Mod+Shift" or "Ctrl+Shift" && key == "P")
            {
                yield return (chord, "Firefox opens a private window with it");
            }
        }
    }

    // Spaces around a plus sign don't separate alternates.
    private static string[] Chords(string keys) =>
        Regex.Replace(keys, @"\s*\+\s*", "+").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    // The chord's modifiers in the order above, joined by plus signs, and its key in capitals.
    private static (string Modifiers, string Key) Split(string chord)
    {
        var parts = chord.Split('+');
        var given = parts.Take(parts.Length - 1).ToList();
        return (string.Join("+", Modifiers.Where(name => given.Contains(name, StringComparer.OrdinalIgnoreCase))),
            parts[parts.Length - 1].ToUpperInvariant());
    }

    private static bool IsReadableChord(string chord)
    {
        var parts = chord.Split('+');
        return parts[parts.Length - 1].Trim().Length > 0 && parts.Take(parts.Length - 1)
            .All(part => Modifiers.Contains(part.Trim(), StringComparer.OrdinalIgnoreCase));
    }

    // One character, Space or Plus, with Shift at most: a key people type. A named key such as Escape or F2 isn't.
    private static bool IsCharacterChord(string chord)
    {
        var parts = chord.Split('+');
        var key = parts[parts.Length - 1].Trim();
        return (key.Length == 1 || key.Equals("Space", StringComparison.OrdinalIgnoreCase)
                || key.Equals("Plus", StringComparison.OrdinalIgnoreCase))
            && parts.Take(parts.Length - 1)
                .All(part => part.Trim().Equals("Shift", StringComparison.OrdinalIgnoreCase));
    }
}
