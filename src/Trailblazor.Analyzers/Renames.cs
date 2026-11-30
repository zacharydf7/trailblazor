namespace Trailblazor.Analyzers;

// Each parameter renamed under "Renamed and removed" in CHANGELOG.md, by the component it was on, with what to write
// now. A test checks that every renamed parameter the changelog lists is here.
internal static class Renames
{
    internal static readonly (string Type, string Old, string New)[] All =
    [
        ("Trailblazor.TbQrCode", "Size", "Width"),
        ("Trailblazor.TbDataGrid`1", "CanMoveRow", "CanMove"),
        ("Trailblazor.TbDataGrid`1", "OnRowMove", "OnMove"),
        ("Trailblazor.TbTreeView`2", "CanMoveItem", "ItemMovable"),
        ("Trailblazor.TbTreeView`2", "CanDrag", "ItemMovable"),
        ("Trailblazor.TbTreeView`2", "CanDrop", "CanMove"),
        ("Trailblazor.TbTreeView`2", "OnDrop", "OnMove"),
        ("Trailblazor.TbTreeView`2", "IsSelectable", "ItemSelectable"),
        ("Trailblazor.TbTreeView`2", "IsDisabled", "ItemDisabled"),
        ("Trailblazor.TbTreeView`2", "ItemEnd", "ItemEndTemplate"),
        ("Trailblazor.TbTreeSelect`2", "IsSelectable", "ItemSelectable"),
        ("Trailblazor.TbTreeSelect`2", "IsDisabled", "ItemDisabled"),
        ("Trailblazor.TbTreeSelect`2", "Searchable", "Filterable"),
        ("Trailblazor.TbTreeSelect`2", "SearchLabel", "Labels.Filter"),
        ("Trailblazor.TbMultiTreeSelect`2", "IsSelectable", "ItemSelectable"),
        ("Trailblazor.TbMultiTreeSelect`2", "MoreLabel", "Labels.More"),
        ("Trailblazor.TbTreeItem`1", "EndContent", "End"),
        ("Trailblazor.TbTableOfContents", "Active", "ActiveKey"),
        ("Trailblazor.TbTableOfContents", "ActiveChanged", "ActiveKeyChanged"),
        ("Trailblazor.TbStepper", "Active", "ActiveKey"),
        ("Trailblazor.TbStepper", "ActiveChanged", "ActiveKeyChanged"),
        ("Trailblazor.TbCarousel", "Index", "ActiveIndex"),
        ("Trailblazor.TbCarousel", "IndexChanged", "ActiveIndexChanged"),
        ("Trailblazor.TbCarousel", "AutoPlay", "AutoPlayInterval"),
        ("Trailblazor.TbSortable`1", "ItemKey", "KeySelector"),
        ("Trailblazor.TbSortable`1", "ItemText", "ItemLabel"),
        ("Trailblazor.TbColumn`1", "Cell", "CellTemplate"),
        ("Trailblazor.TbCalendar`1", "DayContent", "DayTemplate"),
        ("Trailblazor.TbChip", "OnClose", "OnRemove"),
        ("Trailblazor.TbSlider`1", "ValueCommitted", "OnValueCommitted"),
        ("Trailblazor.TbRangeSlider`1", "ValueCommitted", "OnValueCommitted"),
        ("Trailblazor.TbRangeSlider`1", "StartLabel", "Labels.Start"),
        ("Trailblazor.TbRangeSlider`1", "EndLabel", "Labels.End"),
        ("Trailblazor.TbTransferList`1", "Searchable", "Filterable"),
        ("Trailblazor.TbAppShell", "MenuLabel", "Labels.Menu"),
        ("Trailblazor.TbAppShell", "NavigationLabel", "Labels.Navigation"),
        ("Trailblazor.TbAppShell", "SkipLinkText", "Labels.SkipLink"),
        ("Trailblazor.TbTabs", "AddLabel", "Labels.Add"),
        ("Trailblazor.TbTextField`1", "ClearLabel", "Labels.Clear"),
        ("Trailblazor.TbOverlay", "Visible", "Open"),
        ("Trailblazor.TbOverlay", "VisibleChanged", "OpenChanged"),
        ("Trailblazor.TbToolbarButton", "Text", "Label, or AriaLabel for an icon-only button"),
    ];
}
