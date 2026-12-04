namespace Trailblazor;

/// <summary>Where a <see cref="TbHotkey"/> fires.</summary>
public enum HotkeyScope
{
    /// <summary>Anywhere on the page. While a modal dialog is open, or focus is in a non-modal one, only the hotkeys
    /// inside that dialog fire. In a field people type in, a slider or a radio button, a key that edits or moves
    /// through text, such as Delete, Enter or an arrow key, goes to the control instead unless Ctrl, Alt or Meta is
    /// held.</summary>
    Page,

    /// <summary>Only while focus is inside the element the hotkey sits in, such as an editor or a list, and not in a
    /// non-modal dialog inside that element.</summary>
    Parent,
}
