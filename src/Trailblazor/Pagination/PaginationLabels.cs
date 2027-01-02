namespace Trailblazor;

/// <summary>The words a <see cref="TbPagination"/> shows and says to screen readers. The pagination's own
/// <c>AriaLabel</c> names its landmark.</summary>
public sealed record PaginationLabels
{
    /// <summary>The items the page holds, shown with a <c>TotalCount</c> and read out as the user moves, with
    /// <c>{0}</c> and <c>{1}</c> for the first and last item and <c>{2}</c> for the count of all. Leave it null for the
    /// app's text for <see cref="TbStrings.PaginationRange"/>.</summary>
    public string? Range { get; init; }

    /// <summary>Names the list of page sizes. Leave it null for the app's text for <see
    /// cref="TbStrings.PaginationPageSize"/>.</summary>
    public string? PageSize { get; init; }

    /// <summary>Where the user is, read out as they move in a pagination that has no <c>TotalCount</c>, with <c>{0}</c>
    /// for the page and <c>{1}</c> for the page count. Leave it null for the app's text for
    /// <see cref="TbStrings.PaginationPageOf"/>.</summary>
    public string? PageOf { get; init; }

    /// <summary>Describes the page box and the list of page sizes to screen readers when the pagination has a
    /// <c>PageHref</c>, since a change there goes to another address. Leave it null for the app's text for
    /// <see cref="TbStrings.PaginationChangeOpensPage"/>.</summary>
    public string? ChangeOpensPage { get; init; }

    /// <summary>Names a page button, with <c>{0}</c> for its number. Leave it null for the app's text for <see
    /// cref="TbStrings.PaginationPage"/>.</summary>
    public string? Page { get; init; }

    /// <summary>Names the page box in compact mode. Leave it null for the app's text for <see
    /// cref="TbStrings.PaginationPageBox"/>.</summary>
    public string? PageBox { get; init; }

    /// <summary>The text after the page box in compact mode, with <c>{0}</c> for the page count. Leave it null for the
    /// app's text for <see cref="TbStrings.PaginationOf"/>.</summary>
    public string? Of { get; init; }

    /// <summary>Names the button that goes to the previous page. Leave it null for the app's text for <see
    /// cref="TbStrings.PaginationPrevious"/>.</summary>
    public string? Previous { get; init; }

    /// <summary>Names the button that goes to the next page. Leave it null for the app's text for <see
    /// cref="TbStrings.PaginationNext"/>.</summary>
    public string? Next { get; init; }

    /// <summary>Names the button that goes to the first page. Leave it null for the app's text for <see
    /// cref="TbStrings.PaginationFirst"/>.</summary>
    public string? First { get; init; }

    /// <summary>Names the button that goes to the last page. Leave it null for the app's text for <see
    /// cref="TbStrings.PaginationLast"/>.</summary>
    public string? Last { get; init; }
}
