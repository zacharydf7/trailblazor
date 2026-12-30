using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>A field for choosing any number of its <see cref="TbOption{TValue}"/>s. Bind it with <c>@bind-Value</c>
/// to an <see cref="IReadOnlyList{T}"/>. Values chosen interactively keep the order they were chosen in; a static form
/// post lists them in the options' order.</summary>
public class TbMultiSelect<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>
    : TbSelectBase<IReadOnlyList<TItem>>
{
    private SearchRunner<TItem>? _runner;
    private string _typed = "";
    // Whether the text typed without a search was last said to match nothing.
    private bool _saidNoMatches;
    // Each chosen value no option has keeps its chip's id while it stays chosen, so a late removal can't hit another.
    private readonly List<(TItem Item, string Id)> _chipIds = [];
    private int _chipCount;

    [Inject]
    private TimeProvider Time { get; set; } = default!;

    /// <summary>Finds the options for what the user types in the box above the list, such as people from a directory.
    /// It runs once the user stops typing for <see cref="DebounceDelay"/>, and for the empty text as the list opens
    /// when <see cref="MinCharacters"/> is 0. The token is canceled when the user types again or closes the list. Its
    /// results take the place of <see cref="Items"/> and <see cref="TbOption{TValue}"/> children. Chosen values stay
    /// chosen, and stay in the field, when a later search leaves them out.</summary>
    [Parameter]
    public Func<string, CancellationToken, Task<IEnumerable<TItem>>>? Search { get; set; }

    /// <summary>How long the user must stop typing before <see cref="Search"/> runs. Defaults to 200 milliseconds;
    /// zero searches at once. The browser does the waiting, so the server hears nothing while the user types.
    /// </summary>
    [Parameter]
    public TimeSpan DebounceDelay { get; set; } = TimeSpan.FromMilliseconds(200);

    /// <summary>How many characters the user must type before <see cref="Search"/> runs. Defaults to 0.</summary>
    [Parameter]
    public int MinCharacters { get; set; }

    /// <summary>Raised when <see cref="Search"/> fails. The list says so and stays usable, and typing again searches
    /// again. The failure is also logged as a warning, and counted in <c>trailblazor.control.failed</c> when the select
    /// has a <c>TelemetryName</c>.</summary>
    [Parameter]
    public EventCallback<Exception> OnSearchFailed { get; set; }

    /// <summary>Makes a value from text the user typed that no option has, such as a new tag. With it, the list ends
    /// with an "Add “text”" option while the box above the list holds such text, and choosing that option chooses the
    /// value this returns; return null to add nothing. The option doesn't show for text an option or a chosen value
    /// already has, ignoring case, and with <see cref="Search"/> it waits until the search for the text has answered,
    /// and doesn't show after a failed one. Without <see cref="Search"/>, the box also narrows the
    /// <see cref="Items"/> as <c>Filterable</c> does. The value shows in the field like any other; to list it too, add
    /// it to <see cref="Items"/>, or, with <see cref="Search"/>, return it from the search.</summary>
    [Parameter]
    public Func<string, TItem?>? NewItem { get; set; }
    /// <summary>Decides whether two values are the same, such as entities matched by id, so a value loaded again
    /// still matches its option. Defaults to the values' own equality.</summary>
    [Parameter]
    public IEqualityComparer<TItem>? Comparer { get; set; }

    private protected override bool SameValue(IReadOnlyList<TItem>? value, IReadOnlyList<TItem>? other) =>
        SameItems(value, other, Comparer);

    /// <summary>Shows the chosen options as chips, each with a button that removes it; Backspace removes the last.
    /// </summary>
    [Parameter]
    public bool Chips { get; set; }

    /// <summary>Starts the list with an option that chooses every enabled option, or takes them all out once they are
    /// all chosen. It is hidden while the filter has text or with <see cref="MaxSelected"/> or <see cref="Search"/>,
    /// and a statically rendered select has none.</summary>
    [Parameter]
    public bool SelectAll { get; set; }

    /// <summary>The most options the user can choose: null, the default, sets no limit; set 1 or more. Once that many
    /// are chosen, the rest are disabled until one is taken out, and reaching the limit is read out. Options a
    /// <see cref="TbSmartPaste"/> fills past the limit are left out. A value the app sets, or a static form posts,
    /// isn't held to it, so check the limit on the server too.</summary>
    [Parameter]
    public int? MaxSelected { get; set; }

    /// <summary>How many chosen options the field names, as text or <see cref="Chips"/>, before it counts the rest, as
    /// in "Cheese, Ham, 2 more", which keeps the field and what screen readers hear short. It names the first ones in
    /// the list's order, or with <see cref="Search"/> in the order they were chosen. Null, the default, shows them
    /// all; set 1 or more, as a lower number counts as 1. With chips, Backspace removes the last chip shown.</summary>
    [Parameter]
    public int? MaxShown { get; set; }

    /// <summary>The text shown for a chosen value that none of the options has, such as one that has left the list.
    /// Defaults to the value's text. Return empty text to leave the value out of the field; it stays chosen. Since the
    /// list doesn't have it, the user takes it out with <see cref="Chips"/> or <c>Clearable</c>. With
    /// <see cref="Search"/> or <see cref="NewItem"/>, <see cref="ItemText"/> names such a value instead.</summary>
    [Parameter]
    public Func<TItem, string>? UnmatchedText { get; set; }

    /// <summary>The values to offer, such as a long list or one loaded from a database, in place of
    /// <see cref="TbOption{TValue}"/> children. They render without a component each. Past 100, only those in view
    /// are in the page, though the keys, type-ahead and the filter still reach them all. Ignored when
    /// <see cref="Search"/> is set.</summary>
    [Parameter]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>An item's text, which the list shows, type-ahead matches, screen readers read and a
    /// <see cref="TbSmartPaste"/> names the item by. Defaults to the value's text.</summary>
    [Parameter]
    public Func<TItem, string>? ItemText { get; set; }

    /// <summary>Other words that find an item in a <c>Filterable</c> list, such as a code or an old name. They match as
    /// the item's text does, but aren't shown, and type-ahead and screen readers leave them out. An item found by one
    /// keeps its place in the list. Not used with a <see cref="Search"/>.</summary>
    [Parameter]
    public Func<TItem, IEnumerable<string>>? ItemKeywords { get; set; }

    /// <summary>Shows an item in the list and, once chosen, in the select, in place of its text. The text still names
    /// the item for screen readers and type-ahead. Give the text any words the template adds, such as a count, so screen
    /// reader and voice control users get them too.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>Whether an item can't be chosen.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    /// <summary>Why an item can't be chosen, shown under it and read as its description, so the item is still found by
    /// its text alone. The arrow keys then stop on the item, though they skip a disabled one with no reason. It's asked
    /// for only while <see cref="ItemDisabled"/> says the item is off.</summary>
    [Parameter]
    public Func<TItem, string?>? ItemDisabledReason { get; set; }

    /// <summary>The shorter text a chosen item shows in the select and its chip, in place of its option's content,
    /// such as "Standard" for "Standard (.docx)". Screen readers read it there too; the list still shows the full
    /// content.</summary>
    [Parameter]
    public Func<TItem, string>? ChosenText { get; set; }

    private protected override string? ChosenTextOf(object? value) =>
        ChosenText is { } text && value is TItem chosen ? text(chosen) : null;

    /// <summary>The name of the group an item is listed under, or null for none. Each group's items are shown together
    /// under its name as a heading, in the order the groups first appear, and screen readers hear the group's name.
    /// Items with no group are listed together, without a heading, where the first of them appears.</summary>
    [Parameter]
    public Func<TItem, string?>? ItemGroup { get; set; }

    /// <summary>Extra attributes for an item's option, such as an <c>id</c> or a hook a test finds it by. A
    /// <c>class</c> or <c>aria-describedby</c> joins the option's own, and an <c>id</c> replaces it. Any other attribute
    /// the list sets itself wins, such as its role.</summary>
    [Parameter]
    public Func<TItem, IReadOnlyDictionary<string, object>?>? ItemAttributes { get; set; }

    private protected override void UseItems() => UseItems(Source);

    private ItemSource<TItem> Source => new(Search is null ? Items : Runner.Results, ItemText, ItemTemplate,
        ItemDisabled, ItemDisabledReason, ItemGroup, ItemAttributes, Search is null ? ItemKeywords : null);

    private protected override bool TakesText => Search is not null || NewItem is not null;

    private protected override bool Searches => Search is not null;

    private protected override string? TypingDelay => Search is not null && DebounceDelay > TimeSpan.Zero
        ? DebounceDelay.TotalMilliseconds.ToString(CultureInfo.InvariantCulture) : null;

    // Without a search, the add option answers the text as soon as the server has it.
    private protected override string? ResultsFor =>
        Search is not null ? Runner.ResultsFor : NewItem is null ? null : _typed;

    private protected override bool Busy => _runner?.Searching ?? false;

    private string NoResultsText => Labels.NoResults ?? Localizer[TbStrings.SelectNoResults];

    private string SearchingText => Labels.Searching ?? Localizer[TbStrings.AutocompleteSearching];

    private string SearchFailedText => Labels.SearchFailed ?? Localizer[TbStrings.AutocompleteSearchFailed];

    // Without a search, whether typed text matches none of the items, as the browser's filter sees it.
    private bool NothingMatches =>
        NewItem is not null && _typed.Trim() is { Length: > 0 } text && !AnyOptionContains(text);

    // With nothing found, the add option is said with "No matches", since it's the one option left to move to.
    private string NoMatchesText => AddOptionName is { } add ? $"{NoResultsText}. {add}" : NoResultsText;

    private SearchRunner<TItem> Runner => _runner ??= new(Time, text => Announcer.Polite(text), () => SearchingText,
        count => count == 0 ? NoMatchesText
            : string.Format(CultureInfo.CurrentCulture, Labels.Results ?? Localizer[TbStrings.SelectResults], count),
        () => SearchFailedText);

    // Without a search, the browser filters the items and the list says "No matches" only for text it can't add.
    private protected override string? SearchStatus => Search is null
        ? NothingMatches && AddText is null ? NoResultsText : null
        : Runner.Results.Count > 0 ? null
        : Runner.Searching ? SearchingText
        : Runner.Failed ? SearchFailedText
        : Runner.Searched ? AddText is null ? NoResultsText : null
        : Labels.TypeToSearch ?? Localizer[TbStrings.AutocompleteTypeToSearch];

    // The search must have answered the text before the add option shows, so it never adds a value the search would
    // find.
    private protected override string? AddText => NewItem is not null && _typed.Trim() is { Length: > 0 } text
        && (Search is null || (Runner.Searched && Runner.ResultsFor == _typed)) && !HasOptionNamed(text)
            ? text : null;

    // With a search, the field names the chosen values in the order they were chosen, as its results come and go.
    // Otherwise it names the chosen options in the list's order, then any value no option has.
    private protected override IReadOnlyList<ISelectOption> ChosenOptions(IReadOnlyList<ISelectOption> options)
    {
        var chosen = Value ?? [];
        var matched = Search is null ? options.Where(option => IsChosen(option.Value)).ToList() : [];
        _chipIds.RemoveAll(each => !chosen.Any(item => OptionValues.Same(Comparer, item, each.Item)));
        return [.. matched, .. chosen
            .Where(item => !matched.Any(option => OptionValues.Same(Comparer, item, option.Value)))
            .DistinctBy(ChipId).Select(OptionFor)];
    }

    private ItemOption OptionFor(TItem item) => TakesText
        ? ItemOption.For(ChipId(item), item, ItemGroup?.Invoke(item), Source, FormatItem)
        : ItemOption.Unmatched(ChipId(item), item, UnmatchedText?.Invoke(item) ?? FormatItem(item) ?? "");

    private string ChipId(TItem item)
    {
        foreach (var (kept, id) in _chipIds)
        {
            if (OptionValues.Same(Comparer, kept, item))
            {
                return id;
            }
        }

        var next = $"{FieldId}-chosen-{++_chipCount}";
        _chipIds.Add((item, next));
        return next;
    }

    private protected override async Task OnTypedAsync(string text)
    {
        _typed = text;
        if (Search is not null)
        {
            await SearchAsync();
            return;
        }

        // The browser's filter says how many options match, and leaves "No matches" to the server, which adds the offer
        // to add; the first text that matches nothing says it.
        var nothing = NothingMatches;
        if (nothing && !_saidNoMatches)
        {
            Announcer.Polite(NoMatchesText);
        }

        _saidNoMatches = nothing;
    }

    // Opening the list searches for the empty text, once; closing it drops a search with the text the script cleared.
    private protected override async Task OnListToggledAsync(bool open)
    {
        if (Search is null)
        {
            // A letter typed on the closed select can reach the server before the list says it opened.
            if (!open)
            {
                _typed = "";
                _saidNoMatches = false;
            }

            return;
        }

        if (!open)
        {
            Runner.ForgetCount();
            if (_typed != "" || Runner.Searching || Runner.Failed)
            {
                Runner.Stop();
                Runner.Clear();
                _typed = "";
                UseItems();
            }

            return;
        }

        if (!Runner.Searched && !Runner.Searching)
        {
            var search = SearchAsync();
            StateHasChanged();
            await search;
            StateHasChanged();
        }
    }

    // The options follow the results, which the runner may have replaced, so they're made again once it's done.
    private async Task SearchAsync()
    {
        var text = _typed;
        var search = Search!;
        await Runner.RunAsync(text, MinCharacters, token => search(text, token), found => [.. found], remote: true,
            () => Telemetry.StartCall(TelemetryName, "search"), async exception =>
            {
                UseItems();
                Telemetry.Failed(TelemetryName, Label ?? AriaLabel, "search", exception);
                await OnSearchFailed.InvokeAsync(exception);
            }, UseItems);
        UseItems();
    }

    // A null from the app adds nothing, but still answers the choice, so a test waiting for it goes on.
    private protected override async Task AddAsync(string text, string input)
    {
        if (NewItem!(text) is not { } item)
        {
            await SetValueAsync(Value);
            return;
        }

        Telemetry.Used(TelemetryName, "add", input);
        await SetValueAsync(IsChosen(item) ? Value : [.. Value ?? [], item], edit: ValueEdit.Uncounted);
        Announcer.Polite(string.Format(CultureInfo.CurrentCulture, Labels.Added
            ?? Localizer[TbStrings.MultiSelectAdded], ItemText?.Invoke(item) ?? FormatItem(item) ?? text));
    }

    private protected override Task OnResetAsync()
    {
        Runner.Stop();
        Runner.Clear();
        _typed = "";
        UseItems();
        return Task.CompletedTask;
    }

    private protected override void OnDisposed() => _runner?.Dispose();

    private protected override bool ShowChips => Chips;

    private protected override bool ShowSelectAll => SelectAll && MaxSelected is null && Search is null;

    private protected override int? Limit => MaxSelected;

    private protected override int? MaxShownCount => MaxShown is int most ? Math.Max(most, 1) : null;

    private protected override bool AtLimit => MaxSelected is int most && (Value?.Count ?? 0) >= most;

    private protected override bool Multiple => true;

    private protected override Type ItemType => Nullable.GetUnderlyingType(typeof(TItem)) ?? typeof(TItem);

    private protected override bool HasChoice => Value is { Count: > 0 };

    private protected override IReadOnlyList<TItem> Cleared => [];

    private protected override bool IsChosen(object? item) =>
        Value?.Any(chosen => OptionValues.Same(Comparer, chosen, item)) ?? false;

    // Choosing an option that's already chosen takes it out again.
    private protected override IReadOnlyList<TItem> Choose(object? item) => IsChosen(item)
        ? Value!.Where(chosen => !OptionValues.Same(Comparer, chosen, item)).ToList()
        : [.. Value ?? [], (TItem)item!];

    private protected override IReadOnlyList<TItem> ChooseAll(IEnumerable<object?> items, bool choose) => choose
        ? [.. Value ?? [], .. items.Where(item => !IsChosen(item)).Cast<TItem>()]
        : (Value ?? []).Where(chosen => !items.Any(item => OptionValues.Same(Comparer, chosen, item))).ToList();

    private protected override IReadOnlyList<TItem> ChoosePasted(IReadOnlyList<object?> named,
        IReadOnlyList<object?> offered)
    {
        var pasted = OptionValues.Pasted(Comparer, Value, named, offered);
        return MaxSelected is int most && pasted.Count > most ? [.. pasted.Take(most)] : pasted;
    }

    private protected override string? FormatItem(object? item) =>
        BindConverter.FormatValue((TItem?)item, CultureFor(typeof(TItem)))?.ToString();
}
