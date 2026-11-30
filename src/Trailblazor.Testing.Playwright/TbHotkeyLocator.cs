using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbHotkey</c>, found by its keys.</summary>
public sealed class TbHotkeyLocator(ILocator scope, string keys)
{
    /// <summary>The hotkey's own element, a hidden marker that holds its keys, to assert on with <c>Expect</c>, take a
    /// screenshot of or check with axe.</summary>
    public ILocator Element
    {
        get
        {
            var quoted = Chords.Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("\"", "\\\"", StringComparison.Ordinal);
            // One chord finds a hotkey that has it among its alternates; the whole keys find it exactly.
            var match = Chords.Contains(' ', StringComparison.Ordinal) ? "=" : "~=";
            return scope.Locator($"[data-part=hotkey][data-keys{match}\"{quoted}\"]").First;
        }
    }

    // The marker holds the chords as the hotkey reads them, without spaces around a plus sign.
    private string Chords => string.Join(' ', Regex.Replace(keys, @"\s*\+\s*", "+")
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Presses the hotkey's keys on the page once its script listens for them, with Mod pressed as ⌘ on Apple
    /// devices and Ctrl elsewhere, then waits until the app has run the <c>OnPress</c> of the hotkey that fired, or until
    /// a dialog opens. It presses the alternate this locator names, or the first one when it names all of the hotkey's
    /// keys. The hotkey fires only where its scope allows, so focus what it needs first, such as a field inside a
    /// <c>Parent</c> hotkey's element. If no hotkey fires, the press returns at once.</summary>
    public async Task PressAsync()
    {
        var marker = Element;
        var listed = (await marker.GetAttributeAsync("data-keys"))!;
        await Assertions.Expect(marker).ToHaveAttributeAsync("data-ready", listed);
        // Playwright names the platform's own modifier ControlOrMeta.
        var parts = Chords.Split(' ')[0].Split('+').Select(part => part.ToUpperInvariant() switch
        {
            "MOD" => "ControlOrMeta",
            "CTRL" => "Control",
            "ALT" => "Alt",
            "SHIFT" => "Shift",
            "META" => "Meta",
            "SPACE" => "Space",
            "PLUS" => "+",
            _ => part,
        });
        // Several hotkeys can share keys and only one fires, so the wait follows the marker the script fires on.
        await Commit.FiredAsync(marker, "tb-hotkey", "data-commits",
            () => scope.Page.Keyboard.PressAsync(string.Join('+', parts)));
    }
}
