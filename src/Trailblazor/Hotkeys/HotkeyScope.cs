namespace Trailblazor;

/// <summary>Where a <see cref="TbHotkey"/> fires.</summary>
public enum HotkeyScope
{
    /// <summary>Anywhere on the page. While a modal dialog is open, or focus is in a non-modal one or in an element
    /// marked <c>data-tb-own-hotkeys</c>, only the hotkeys inside it fire. A blocking <see cref="TbFocusScope"/> stops
    /// the hotkeys in what it holds. Without <see cref="TbHotkey.AllowEditingKey"/>, a field people type in keeps the
    /// keys that edit or move through text, such as Mod+Z, Mod+C, Delete, Enter or an arrow key. When Ctrl, Alt and
    /// Meta aren't held, sliders and radio buttons keep such a key too, and a button, link or other control keeps the
    /// Enter or Space that presses it.</summary>
    Page,

    /// <summary>Only while focus is inside the element the hotkey sits in, such as an editor or a list, and not in a
    /// non-modal dialog or an element marked <c>data-tb-own-hotkeys</c> inside that element. It doesn't fire in what a
    /// blocking <see cref="TbFocusScope"/> holds.</summary>
    Parent,
}
