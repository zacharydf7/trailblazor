namespace Trailblazor;

/// <summary>Which rows and columns a <see cref="TbDataGrid{TItem}"/> exports.</summary>
public enum GridExportRows
{
    /// <summary>The rows the filters leave, from every page, in the order they show, with the columns shown, in their
    /// order.</summary>
    Shown,

    /// <summary>Every row, whatever the filters, in the grid's sort, with every column, hidden ones too.</summary>
    All,

    /// <summary>The selected rows, from every page and whatever the filters, in the grid's sort, with the columns
    /// shown, in their order. With a <see cref="TbDataGrid{TItem}.DataProvider"/>, they come in the order they were
    /// selected, without asking the provider, unless <see cref="TbDataGrid{TItem}.AllMatching"/> holds every matching
    /// row: then the provider is asked for those rows, in the grid's sort, and the rows unchecked are left out.
    /// </summary>
    Selected,
}
