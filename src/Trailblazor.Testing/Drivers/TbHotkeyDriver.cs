using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>A <c>TbHotkey</c>, found by its keys.</summary>
public sealed class TbHotkeyDriver
{
    private readonly Func<IElement> _find;

    internal TbHotkeyDriver(Func<IElement> find) => _find = find;

    /// <summary>The hotkey's own element, a hidden marker that holds its keys.</summary>
    public IElement Element => _find();

    /// <summary>Fires the hotkey as its script does when its keys are pressed where it applies. Throws for a disabled
    /// hotkey, whose keys reach the page instead.</summary>
    public async Task PressAsync()
    {
        var hotkey = _find();
        if (hotkey.HasAttribute("data-disabled"))
        {
            throw new InvalidOperationException($"The hotkey \"{hotkey.GetAttribute("data-keys")}\" is disabled.");
        }

        await hotkey.TriggerEventAsync("ontbhotkey", EventArgs.Empty);
    }
}
