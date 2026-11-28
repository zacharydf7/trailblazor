namespace Trailblazor;

// The hotkeys and entries on the page, in the order they first rendered, which a TbHotkeysHelp lists.
internal sealed class HotkeyRegistry
{
    private readonly List<IListedHotkey> _hotkeys = [];

    public event Action? Changed;

    public IReadOnlyList<IListedHotkey> Hotkeys => _hotkeys;

    public void Add(IListedHotkey hotkey)
    {
        _hotkeys.Add(hotkey);
        Changed?.Invoke();
    }

    public void Remove(IListedHotkey hotkey)
    {
        if (_hotkeys.Remove(hotkey))
        {
            Changed?.Invoke();
        }
    }

    // A hotkey's keys or description changed.
    public void Update() => Changed?.Invoke();
}
