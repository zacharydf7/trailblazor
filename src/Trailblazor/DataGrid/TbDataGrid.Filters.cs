using System.Globalization;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor;

// The filters: a field per filterable column in the filter row, or a menu on its header, each reading its column's
// filters and replacing them.
public partial class TbDataGrid<TItem>
{
    // Names the Blank choice among the values' own keys.
    private const string BlankKey = "tb-blank";

    private readonly Dictionary<string, FilterDraft> _drafts = [];

    private bool HasFilterRow => FilterMode == GridFilterMode.Row && _columns.Any(column => column.CanFilter);

    private bool HasFilterMenu(TbColumnBase<TItem> column) => FilterMode == GridFilterMode.Menu && column.CanFilter;

    private bool IsFiltered(TbColumnBase<TItem> column) => _filters.Any(filter => filter.Column == column.Key);

    private IReadOnlyList<GridFilter> FiltersOf(TbColumnBase<TItem> column) =>
        [.. _filters.Where(filter => filter.Column == column.Key)];

    private static string FilterClass(TbColumnBase<TItem> column) => column.CanFilter
        ? ClassNames.Join("tb-data-grid__filter", ClassNames.Modifier("tb-data-grid__filter", column.FilterKind))
        : "tb-data-grid__filter";

    // The filter values in invariant text, the form a number input holds, so tests can see a filter has applied.
    private string? FilterText(TbColumnBase<TItem> column) => IsFiltered(column)
        ? string.Join(" ", FiltersOf(column).SelectMany(filter => filter.Values).Select(ChoiceKey)
            .Where(text => text.Length > 0))
        : null;

    // The current filters, search, searched columns and query as text for the request key. Filter values are invariant.
    private string FiltersKey => string.Join(",", _filters.Select(filter =>
        $"{filter.Column}|{filter.Join}|{filter.Operator}|{string.Join(";", filter.Values.Select(ChoiceKey))}"))
        + $"|{Searched}|{SearchedIn}|{QueryKey}";

    private string FilterLabel(TbColumnBase<TItem> column) =>
        Format(Labels.Filter, TbStrings.DataGridFilter, column.Heading);

    private string FilterValueLabel => Text(Labels.FilterValue, TbStrings.DataGridFilterValue);

    private object? FilterValue(TbColumnBase<TItem> column, FilterOperator op) =>
        _filters.FirstOrDefault(filter => filter.Column == column.Key && filter.Operator == op)?.Value;

    private string? TextFilter(TbColumnBase<TItem> column) => FilterValue(column, FilterOperator.Contains) as string;

    private decimal? NumberFilter(TbColumnBase<TItem> column) =>
        NumberTypes.TryToDecimal(FilterValue(column, FilterOperator.EqualTo), out var number) ? number : null;

    private DateRange<DateOnly> DateFilter(TbColumnBase<TItem> column) => new(
        FilterValue(column, FilterOperator.GreaterThanOrEqualTo) as DateOnly?,
        FilterValue(column, FilterOperator.LessThanOrEqualTo) as DateOnly?);

    private bool HasBlankFilter(TbColumnBase<TItem> column) =>
        FiltersOf(column).Any(filter => filter.Operator == FilterOperator.IsEmpty);

    private bool HasNotBlankFilter(TbColumnBase<TItem> column) =>
        FiltersOf(column) is [{ Operator: FilterOperator.IsNotEmpty }];

    // A choice is named by its value's invariant text, as an enum value or bool writes itself.
    private IReadOnlyList<string> ChoicesFilter(TbColumnBase<TItem> column) =>
        [.. FiltersOf(column).SelectMany(filter => filter.Operator switch
        {
            FilterOperator.EqualTo or FilterOperator.IsAnyOf => filter.Values.Select(value =>
                value is null or "" ? BlankKey : ChoiceKey(value)),
            FilterOperator.IsEmpty => [BlankKey],
            _ => [],
        })];

    // The filter row's single select shows a choice only when that choice is the whole filter.
    private string? ChoiceFilter(TbColumnBase<TItem> column) =>
        ChoicesFilter(column) is [var choice] ? choice : null;

    private static string ChoiceKey(object? value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";

    // A column with choices, or whose values are an enum's or a bool's, filters by a list in the menu.
    private static bool HasChoiceList(TbColumnBase<TItem> column) =>
        column.FilterChoices is not null || column.FilterKind is ColumnFilterKind.Choice or ColumnFilterKind.YesNo;

    private string BlankLabel => Text(Labels.FilterBlank, TbStrings.DataGridFilterBlank);

    private string NotBlankLabel => Text(Labels.FilterNotBlank, TbStrings.DataGridFilterNotBlank);

    // Blank takes the place of a null among the column's FilterChoices, and otherwise comes last.
    private IEnumerable<(string Key, string Label, object? Value)> ChoicesOf(TbColumnBase<TItem> column)
    {
        (string, string, object?) blank = (BlankKey, BlankLabel, null);
        IEnumerable<(string, string, object?)> choices = column.FilterChoices is { } given
            ? given.Select(value => value is null or "" ? blank : (ChoiceKey(value), column.TextOf(value) ?? "", value))
            : column.FilterKind == ColumnFilterKind.YesNo
                ? [(ChoiceKey(true), YesNo(true), true), (ChoiceKey(false), YesNo(false), false)]
                : column.Choices.Select(choice => (ChoiceKey(choice.Value), choice.Label, (object?)choice.Value));
        return (column.IsNullable ? choices.Append(blank) : choices).DistinctBy(choice => choice.Item3);
    }

    private Task FilterTextAsync(TbColumnBase<TItem> column, string? text) => SetFiltersAsync(column,
        string.IsNullOrEmpty(text) ? [] : [new(column.Key, FilterOperator.Contains, text)]);

    private Task FilterNumberAsync(TbColumnBase<TItem> column, decimal? number) => SetFiltersAsync(column,
        number is { } value ? [new(column.Key, FilterOperator.EqualTo, value)] : []);

    private Task FilterDatesAsync(TbColumnBase<TItem> column, DateRange<DateOnly> range, bool blank) =>
        SetFiltersAsync(column, DateFilters(column, range, blank));

    // Not blank covers any range and rules out Blank, so it's the column's only filter.
    private Task FilterNotBlankAsync(TbColumnBase<TItem> column, bool notBlank) =>
        SetFiltersAsync(column, notBlank ? NotBlank(column) : []);

    private static List<GridFilter> NotBlank(TbColumnBase<TItem> column) =>
        [new(column.Key, FilterOperator.IsNotEmpty)];

    // A range is a filter for each end it has, and the rows without a date join it by Or.
    private static List<GridFilter> DateFilters(TbColumnBase<TItem> column, DateRange<DateOnly> range, bool blank)
    {
        List<GridFilter> filters = [];
        if (range.Start is { } start)
        {
            filters.Add(new(column.Key, FilterOperator.GreaterThanOrEqualTo, start));
        }

        if (range.End is { } end)
        {
            filters.Add(new(column.Key, FilterOperator.LessThanOrEqualTo, end));
        }

        return blank ? OrBlank(column, filters) : filters;
    }

    private static List<GridFilter> OrBlank(TbColumnBase<TItem> column, List<GridFilter> filters) =>
    [
        .. filters,
        new(column.Key, FilterOperator.IsEmpty) { Join = filters.Count == 0 ? FilterJoin.And : FilterJoin.Or },
    ];

    private Task FilterChoiceAsync(TbColumnBase<TItem> column, string? choice) => SetFiltersAsync(column,
        choice == BlankKey ? OrBlank(column, []) : ChoicesOf(column).Where(option => option.Key == choice)
            .Select(option => new GridFilter(column.Key, FilterOperator.EqualTo, option.Value)).Take(1).ToList());

    private Task FilterChoicesAsync(TbColumnBase<TItem> column, IReadOnlyList<string>? chosen) =>
        SetFiltersAsync(column, AnyOf(column, chosen ?? []));

    private List<GridFilter> AnyOf(TbColumnBase<TItem> column, IReadOnlyList<string> chosen)
    {
        var values = ChoicesOf(column).Where(option => option.Key != BlankKey && chosen.Contains(option.Key))
            .Select(option => option.Value).ToList();
        List<GridFilter> filters = values.Count == 0 ? [] : [new(column.Key, FilterOperator.IsAnyOf, values)];
        return chosen.Contains(BlankKey) ? OrBlank(column, filters) : filters;
    }

    // A template's handlers may belong to the page, so the grid renders itself again after applying their filters.
    private GridFilterContext FilterContext(TbColumnBase<TItem> column) => new(column.Key, FiltersOf(column),
        async filters =>
        {
            if (filters.FirstOrDefault(filter => filter.Column != column.Key) is { } other)
            {
                throw new ArgumentException($"A filter template for the \"{column.Key}\" column applied a filter "
                    + $"for \"{other.Column}\"; use the context's {nameof(GridFilterContext.Column)}.",
                    nameof(filters));
            }

            await SetFiltersAsync(column, [.. filters]);
            StateHasChanged();
        });

    // A closed menu's draft is dropped when its column's filters change, so it opens on them next time.
    private void ForgetClosedDrafts(string? column = null)
    {
        foreach (var (key, draft) in _drafts.Where(pair => (column is null || pair.Key == column) && !pair.Value.Open)
                     .ToList())
        {
            _drafts.Remove(key);
        }
    }

    // A menu starts from the column's filters as they are, and changes them only when applied.
    private FilterDraft DraftFor(TbColumnBase<TItem> column)
    {
        if (!_drafts.TryGetValue(column.Key, out var draft))
        {
            draft = _drafts[column.Key] = new();
            ResetDraft(column, draft);
        }

        return draft;
    }

    private void OpenFilterMenu(TbColumnBase<TItem> column, bool open)
    {
        var draft = DraftFor(column);
        draft.Open = open;
        if (open)
        {
            ResetDraft(column, draft);
        }
    }

    private void ResetDraft(TbColumnBase<TItem> column, FilterDraft draft)
    {
        var filters = FiltersOf(column);
        draft.First.Reset(filters.FirstOrDefault(), FilterOperators(column));
        draft.Second.Reset(filters.Skip(1).FirstOrDefault(), FilterOperators(column));
        draft.HasSecond = filters.Count > 1;
        draft.FocusSecond = false;
        draft.Join = filters.Skip(1).FirstOrDefault()?.Join ?? FilterJoin.And;
        draft.Range = DateFilter(column);
        draft.Blank = HasBlankFilter(column);
        draft.NotBlank = HasNotBlankFilter(column);
        draft.Chosen = ChoicesFilter(column);
    }

    private static IReadOnlyList<FilterOperator> FilterOperators(TbColumnBase<TItem> column) =>
        column.FilterKind == ColumnFilterKind.Number ? Comparisons.ForNumbers : Comparisons.ForText;

    private string OperatorLabel(FilterOperator op) => Comparisons.NameOf(op, Labels.Comparisons, Localizer);

    // Enter in the value applies the menu, as Apply does, unless it confirms an IME composition. The value field
    // updates as the user types, so the draft already holds the text.
    private Task ApplyOnEnterAsync(TbColumnBase<TItem> column, KeyboardEventArgs args) =>
        args is { Key: "Enter", IsComposing: false } ? ApplyFilterMenuAsync(column) : Task.CompletedTask;

    // A second condition counts only when the first one is complete.
    private Task ApplyFilterMenuAsync(TbColumnBase<TItem> column)
    {
        var draft = DraftFor(column);
        draft.Open = false;
        if (HasChoiceList(column) || column.FilterKind == ColumnFilterKind.Date)
        {
            return SetFiltersAsync(column, HasChoiceList(column) ? AnyOf(column, draft.Chosen)
                : draft.NotBlank ? NotBlank(column) : DateFilters(column, draft.Range, draft.Blank));
        }

        List<GridFilter> filters = [];
        if (draft.First.FilterFor(column) is { } first)
        {
            filters.Add(first);
            if (draft.HasSecond && draft.Second.FilterFor(column) is { } second)
            {
                filters.Add(second with { Join = draft.Join });
            }
        }

        return SetFiltersAsync(column, filters);
    }

    private static void AddSecond(FilterDraft draft)
    {
        draft.HasSecond = true;
        draft.FocusSecond = true;
    }

    private static void RemoveSecond(FilterDraft draft)
    {
        draft.HasSecond = false;
        draft.FocusAdd = true;
    }

    // Adding or removing the second condition takes away the button that had focus, so focus moves to the second
    // condition's select, or back to the Add a condition button, once the menu has drawn it.
    private async Task FocusFilterMenusAsync()
    {
        foreach (var draft in _drafts.Values.Where(draft => draft.FocusSecond || draft.FocusAdd))
        {
            if (draft.FocusSecond && draft.Second.Select is { } select)
            {
                draft.FocusSecond = false;
                await select.FocusAsync();
            }
            else if (draft.FocusAdd && draft.AddButton is { } add)
            {
                draft.FocusAdd = false;
                await add.FocusAsync();
            }
        }
    }

    private Task ClearFilterMenuAsync(TbColumnBase<TItem> column)
    {
        DraftFor(column).Open = false;
        return SetFiltersAsync(column, []);
    }

    private Task SetFiltersAsync(TbColumnBase<TItem> column, List<GridFilter> filters) =>
        AnsweredAsync(() => ReplaceFiltersAsync(column, filters));

    // A column's filters are replaced together, so a range's two ends change as one. The page goes back to the first,
    // and the rows now shown are counted aloud once they have loaded, unless newer filters replaced these.
    private async Task ReplaceFiltersAsync(TbColumnBase<TItem> column, List<GridFilter> filters)
    {
        List<GridFilter> next = [.. _filters.Where(filter => filter.Column != column.Key), .. filters];
        if (next.SequenceEqual(_filters))
        {
            return;
        }

        Telemetry.Used(TelemetryName, "filter");
        _filters = next;
        ForgetClosedDrafts(column.Key);
        var pageMoved = _page != 1;
        _page = 1;
        var show = ShowAsync(force: false);
        await FiltersChanged.InvokeAsync(_filters);
        if (pageMoved)
        {
            await PageChanged.InvokeAsync(1);
        }

        await StateChangedAsync();

        await show;
        if (ReferenceEquals(next, _filters))
        {
            AnnounceRowsShown();
        }
    }

    // A provider that finds nothing says so itself.
    private void AnnounceRowsShown()
    {
        if (!_failed && (RowCount > 0 || DataProvider is null))
        {
            Announcer.Polite(CountUnknown
                ? Format(Labels.RowsShownAtLeast, TbStrings.DataGridRowsShownAtLeast, RowCount)
                : Format(Labels.RowsShown, TbStrings.DataGridRowsShown, RowCount));
        }
    }

    private Task SearchFromFieldAsync(string? text) => AnsweredAsync(() => SearchAsync(text));

    // As with a filter, the page goes back to the first, and the rows now shown are counted aloud once they have
    // loaded, unless a newer search has replaced this one. Spaces typed around the text change no search.
    private async Task SearchAsync(string? text)
    {
        var before = Searched;
        _searchText = text ?? "";
        var next = Searched;
        if (next == before)
        {
            return;
        }

        Telemetry.Used(TelemetryName, "search");
        var pageMoved = _page != 1;
        _page = 1;
        var show = ShowAsync(force: false);
        await SearchTextChanged.InvokeAsync(string.IsNullOrEmpty(text) ? null : text);
        if (pageMoved)
        {
            await PageChanged.InvokeAsync(1);
        }

        await StateChangedAsync();
        await show;
        if (next == Searched)
        {
            AnnounceRowsShown();
        }

        // The field isn't a link, so the grid puts the search in the address itself, in place of the last one.
        if (StateHref is not null)
        {
            Navigation.NavigateTo(StateHref(CurrentState), replace: true);
        }
    }

    // What a filter menu shows until it is applied: up to two conditions, or a range, or the chosen values.
    private sealed class FilterDraft
    {
        public bool Open { get; set; }

        public ConditionDraft First { get; } = new();

        public bool HasSecond { get; set; }

        public bool FocusSecond { get; set; }

        public bool FocusAdd { get; set; }

        public TbButton? AddButton { get; set; }

        public FilterJoin Join { get; set; }

        public ConditionDraft Second { get; } = new();

        public DateRange<DateOnly> Range { get; set; }

        public bool Blank { get; set; }

        // Choosing this clears the range and Blank, and choosing either of those clears this.
        public bool NotBlank { get; set; }

        public void DropNotBlank() => NotBlank = false;

        public void DropDates() => (Range, Blank) = (default, false);

        public IReadOnlyList<string> Chosen { get; set; } = [];
    }

    // A condition and its value in a filter menu.
    private sealed class ConditionDraft
    {
        public FilterOperator Operator { get; set; }

        public string? Text { get; set; }

        public decimal? Number { get; set; }

        // The end of a Between range, whose start is Number.
        public decimal? NumberTo { get; set; }

        public TbSelect<FilterOperator>? Select { get; set; }

        public void Reset(GridFilter? filter, IReadOnlyList<FilterOperator> operators)
        {
            Operator = filter?.Operator is { } op && operators.Contains(op) ? op : operators[0];
            Text = filter?.Value as string;
            var values = filter?.Operator == FilterOperator.Between ? filter.Values.ToList() : [filter?.Value];
            Number = NumberTypes.TryToDecimal(values.ElementAtOrDefault(0), out var number) ? number : null;
            NumberTo = NumberTypes.TryToDecimal(values.ElementAtOrDefault(1), out var end) ? end : null;
        }

        // The filter this condition makes, or null while it still needs a value.
        public GridFilter? FilterFor(TbColumnBase<TItem> column)
        {
            if (!Comparisons.NeedsValue(Operator))
            {
                return new(column.Key, Operator);
            }

            if (Operator == FilterOperator.Between)
            {
                return Number is null && NumberTo is null ? null
                    : new(column.Key, Operator, new object?[] { Number, NumberTo });
            }

            object? value = column.FilterKind == ColumnFilterKind.Number ? Number
                : string.IsNullOrEmpty(Text) ? null : Text;
            return value is null ? null : new(column.Key, Operator, value);
        }
    }
}
