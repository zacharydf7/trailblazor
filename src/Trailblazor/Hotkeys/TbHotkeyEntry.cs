using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>Keys or a gesture that something other than a <see cref="TbHotkey"/> handles, such as Ctrl and the mouse
/// wheel to zoom a map or the arrow keys inside a viewer, which a <see cref="TbHotkeysHelp"/> lists beside the
/// hotkeys. It never fires and shows nothing.</summary>
public sealed class TbHotkeyEntry : ComponentBase, IListedHotkey, IDisposable
{
    private IReadOnlyList<string> _chords = [];

    /// <summary>The keys, written as a hotkey's <see cref="TbHotkey.Keys"/> are, such as <c>"Mod+Wheel"</c> or
    /// <c>"Left Right"</c>. Since nothing listens for them, the last part of each can name any key or gesture, such as
    /// <c>Wheel</c> or <c>Double-click</c>. Write it without spaces, since a space separates alternates. Required.
    /// </summary>
    [Parameter, EditorRequired]
    public string Keys { get; set; } = "";

    /// <summary>What the keys do, such as "Zoom". Required.</summary>
    [Parameter, EditorRequired]
    public string Description { get; set; } = "";

    /// <summary>The heading the help lists the keys under, such as "Map".</summary>
    [Parameter]
    public string? Group { get; set; }

    [Inject]
    private HotkeyRegistry Registry { get; set; } = default!;

    IReadOnlyList<string> IListedHotkey.Chords => _chords;

    string? IListedHotkey.Description => Description;

    bool IListedHotkey.Listed => true;

    /// <inheritdoc />
    protected override void OnInitialized() => Registry.Add(this);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _chords = KeyShortcut.Read(Keys, nameof(TbHotkeyEntry));
        Registry.Update();
    }

    /// <inheritdoc />
    public void Dispose() => Registry.Remove(this);
}
