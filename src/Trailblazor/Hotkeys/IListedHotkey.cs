namespace Trailblazor;

// What a TbHotkeysHelp lists: a TbHotkey, or a TbHotkeyEntry for keys that something else handles.
internal interface IListedHotkey
{
    IReadOnlyList<string> Chords { get; }

    string? Description { get; }

    string? Group { get; }

    bool Listed { get; }
}
