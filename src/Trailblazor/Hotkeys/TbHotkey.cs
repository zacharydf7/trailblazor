namespace Trailblazor;

/// <summary>A keyboard shortcut, such as <c>"Mod+S"</c>, that runs <see cref="TbHotkey.OnPress"/> on the whole page or
/// within part of it. It shows nothing; a <see cref="TbHotkeysHelp"/> lists the hotkeys that have a
/// <see cref="TbHotkey.Description"/>.</summary>
public partial class TbHotkey
{
    /// <summary>
    /// Reads <paramref name="keys"/>, such as <c>"Mod+S"</c> or <c>"E Ctrl+E"</c>, into the chords a hotkey listens for,
    /// each with its modifiers in the order Mod, Ctrl, Alt, Shift, Meta, or returns null when a hotkey can't read them.
    /// A component that takes keys as a parameter can check them with it: two chords that are equal, ignoring case, are
    /// the same press.
    /// </summary>
    public static IReadOnlyList<string>? ReadKeys(string keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var chords = KeyShortcut.Chords(keys);
        return chords.Count > 0 && chords.All(KeyShortcut.IsValid) ? [.. chords.Select(KeyShortcut.Normalize)] : null;
    }
}
