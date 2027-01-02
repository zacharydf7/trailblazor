namespace Trailblazor;

/// <summary>The words a <see cref="TbTabs"/> says to screen readers, and the text of the tab menu's items.</summary>
public sealed record TabsLabels
{
    /// <summary>Names the add button. Leave it null for the app's text for <see cref="TbStrings.TabsAdd"/>.</summary>
    public string? Add { get; init; }

    /// <summary>Describes a tab that can be closed, telling screen reader users how. Leave it null for the app's text
    /// for <see cref="TbStrings.TabsCloseHint"/>.</summary>
    public string? CloseHint { get; init; }

    /// <summary>Names the button that closes the selected tab, for people who can't press the tab's mark or Delete,
    /// with <c>{0}</c> for the tab's name. Leave it null for the app's text for
    /// <see cref="TbStrings.TabsCloseNamed"/>.</summary>
    public string? CloseTab { get; init; }

    /// <summary>Describes each tab that can be moved, telling screen reader users how, with
    /// <see cref="TbTabs.Reorderable"/>. Leave it null for the app's text for <see cref="TbStrings.TabsMoveHint"/>.
    /// </summary>
    public string? MoveHint { get; init; }

    /// <summary>Names the menu of moves that a right-click, a long press, Shift+F10 or the context menu key opens on a
    /// tab, with <see cref="TbTabs.Reorderable"/>. Leave it null for the app's text for
    /// <see cref="TbStrings.DockTabMenu"/>, which a dock's tabs use too.</summary>
    public string? TabMenu { get; init; }

    /// <summary>The tab menu's item that moves the tab one place toward the start. Leave it null for the app's text for
    /// <see cref="TbStrings.DockMoveTabBack"/>.</summary>
    public string? MoveBack { get; init; }

    /// <summary>The tab menu's item that moves the tab one place toward the end. Leave it null for the app's text for
    /// <see cref="TbStrings.DockMoveTabForward"/>.</summary>
    public string? MoveForward { get; init; }

    /// <summary>The tab menu's item that moves the tab to the start. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMoveToStart"/>.</summary>
    public string? MoveToStart { get; init; }

    /// <summary>The tab menu's item that moves the tab to the end. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMoveToEnd"/>.</summary>
    public string? MoveToEnd { get; init; }

    /// <summary>Describes a tab with <see cref="TbTab.Invalid"/> set and no <see cref="TbTab.Error"/>, and is read out
    /// after the tab's text when the mark appears. Leave it null for the app's text for
    /// <see cref="TbStrings.HasErrors"/>.</summary>
    public string? HasErrors { get; init; }

    /// <summary>Read out after the user moves a tab, with <c>{0}</c> for the tab's name, <c>{1}</c> for its new
    /// position, counting from 1, and <c>{2}</c> for the number of tabs. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMoved"/>, which a sortable list reads out too.</summary>
    public string? Moved { get; init; }

    /// <summary>Names the button that scrolls the tab row toward its start, or a column up. Leave it null for the
    /// app's text for <see cref="TbStrings.TabsScrollStart"/>.</summary>
    public string? ScrollStart { get; init; }

    /// <summary>Names the button that scrolls the tab row toward its end, or a column down. Leave it null for the
    /// app's text for <see cref="TbStrings.TabsScrollEnd"/>.</summary>
    public string? ScrollEnd { get; init; }
}
