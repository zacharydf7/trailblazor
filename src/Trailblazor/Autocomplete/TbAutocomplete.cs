using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A text field that suggests values as the user types, from a list or an async search, and lets the user
/// choose one. Bind it with <c>@bind-Value</c>.</summary>
public partial class TbAutocomplete<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue>
    : IAsyncDisposable
{
    private static readonly TimeSpan SearchingAnnouncementDelay = TimeSpan.FromMilliseconds(500);

    private ElementReference _input;
    private ElementReference _listbox;
    private string _text = "";
    private TValue? _shownValue;
    private List<TValue> _results = [];
    private bool _searching;
    private bool _searched;
    // The text the shown results answer, so a test or script can tell they're for what was typed.
    private string? _resultsFor;
    private bool _failed;
    private CancellationTokenSource? _search;
    private CancellationTokenSource? _typing;
    private bool _typedSinceReport;
    private int _reports;
    private int _handled;
    private int? _announcedCount;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<AutocompleteEvents>? _events;
    private bool _open;
    private bool _lastOpen;
    private bool _openFromParent;
    // Whether a popup held the list when the script was attached. A change to that replaces the elements the script
    // holds.
    private bool _attachedInPopup;
    private bool _disposed;
    private readonly ItemHandlers<TValue, Func<Task>> _choose;

    /// <summary>Creates the autocomplete.</summary>
    public TbAutocomplete() => _choose = new(item => () => HandledAsync(() => ChooseAsync(item)));

    /// <summary>Finds the suggestions for what the user typed. It runs once the user stops typing for
    /// <see cref="DebounceDelay"/>, and the token is canceled when the user types again.</summary>
    [Parameter]
    public Func<string, CancellationToken, Task<IEnumerable<TValue>>>? Search { get; set; }

    /// <summary>Decides whether two values are the same, such as entities matched by id, so a value loaded again
    /// still matches its option. Defaults to the values' own equality.</summary>
    [Parameter]
    public IEqualityComparer<TValue>? Comparer { get; set; }

    /// <summary>Suggestions to filter by what the user typed, when there is no <see cref="Search"/>.</summary>
    [Parameter]
    public IEnumerable<TValue>? Items { get; set; }

    /// <summary>Turns a suggestion into the text shown for it and put in the field when it is chosen. Defaults to
    /// the value's own text.</summary>
    [Parameter]
    public Func<TValue, string>? ItemText { get; set; }

    /// <summary>Draws a suggestion in the list instead of its text.</summary>
    [Parameter]
    public RenderFragment<TValue>? ItemTemplate { get; set; }

    /// <summary>Whether a suggestion can't be chosen, such as an archived one. It still shows, and screen readers hear
    /// it as unavailable, but the arrow keys skip it and a click doesn't choose it. Without <see cref="FreeText"/>,
    /// typing its text doesn't choose it either; with it, the typed text is taken as free text.</summary>
    [Parameter]
    public Func<TValue, bool>? ItemDisabled { get; set; }

    private bool IsDisabled(TValue item) => ItemDisabled?.Invoke(item) == true;

    /// <summary>The name of the group a suggestion is listed under, or null for none. Each group's suggestions are
    /// shown together under its name as a heading, in the order the groups first appear, and screen readers hear the
    /// group's name. Suggestions with no group are listed together, without a heading, where the first of them appears.
    /// </summary>
    [Parameter]
    public Func<TValue, string?>? ItemGroup { get; set; }

    /// <summary>Content above the suggestions in the list's popup, such as a note on what the list holds. It isn't a
    /// suggestion: the arrow keys pass it by, and a control in it is reached with Tab while the list is open.</summary>
    [Parameter]
    public RenderFragment? Header { get; set; }

    /// <summary>Content below the suggestions in the list's popup, such as a button that adds what was typed. It isn't
    /// a suggestion: the arrow keys pass it by, and a control in it is reached with Tab while the list is open, which
    /// leaves the typed text as it is until focus leaves the field.</summary>
    [Parameter]
    public RenderFragment? Footer { get; set; }

    /// <summary>Shows each suggestion as a row of columns under their titles, like a small grid, such as a trail's
    /// name, length and region. Screen readers hear each suggestion as each column's title and value. When
    /// <see cref="ItemTemplate"/> is also set, it draws the suggestions and the columns aren't shown.</summary>
    [Parameter]
    public IReadOnlyList<AutocompleteColumn<TValue>>? Columns { get; set; }

    private bool ShowsColumns => Columns is { Count: > 0 } && ItemTemplate is null;

    private string? ColumnsStyle => ShowsColumns
        ? "--_tb-autocomplete-columns: " + string.Join(" ", Columns!.Select(column => column.Width ?? "minmax(0, 1fr)"))
        : null;

    private string ColumnsLabel(TValue item) =>
        string.Join(", ", Columns!.Select(column => $"{column.Title}: {column.Value(item)}"));

    /// <summary>Makes what the user typed the value when it isn't a suggestion, read as the value's type. Without
    /// it, leaving the field puts back the chosen value's text.</summary>
    [Parameter]
    public bool FreeText { get; set; }

    /// <summary>Opens the list as focus comes into the input from elsewhere on the page, with suggestions for the
    /// text already there or for an empty field, so people can pick without typing. Focus moving within the field,
    /// such as back from the list, doesn't open it again, and a read-only or disabled field stays closed. For a list
    /// people only pick from, a <see cref="TbSelect{TValue}"/> with <c>Filterable</c> fits better: it shows an arrow
    /// and opens on a click even when it already has focus.</summary>
    [Parameter]
    public bool OpenOnFocus { get; set; }

    /// <summary>How long the user must stop typing before <see cref="Search"/> runs. Defaults to 200 milliseconds;
    /// zero searches at once. With a <see cref="Search"/>, the browser does the waiting, so the server hears nothing
    /// while the user types; without one, <see cref="OnTextChanged"/> waits on the app's <see cref="TimeProvider"/>.
    /// </summary>
    [Parameter]
    public TimeSpan DebounceDelay { get; set; } = TimeSpan.FromMilliseconds(200);

    /// <summary>How many characters the user must type before suggestions show. Defaults to 0.</summary>
    [Parameter]
    public int MinCharacters { get; set; }

    /// <summary>The most suggestions the list shows. Defaults to 50, so a long <see cref="Items"/> list doesn't draw
    /// every match; set it to null to show them all.</summary>
    [Parameter]
    public int? MaxItems { get; set; } = 50;

    /// <summary>Text shown while the field is empty. It is not a label.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Shows a button that clears the field.</summary>
    [Parameter]
    public bool Clearable { get; set; }

    /// <summary>The words it shows and says, such as the clear button's name and the text while a search runs.
    /// </summary>
    [Parameter]
    public AutocompleteLabels Labels { get; set; } = new();

    /// <summary>Raised with the field's text once the user stops typing for <see cref="DebounceDelay"/>, whether or
    /// not a search runs. Choosing a suggestion or clearing the field raises it at once, and so does pressing Enter or
    /// leaving the field with text it hasn't reported yet. Use it to act on what is typed beyond suggesting, such as
    /// filtering a table. Setting <c>Value</c> doesn't raise it.</summary>
    [Parameter]
    public EventCallback<string> OnTextChanged { get; set; }

    /// <summary>Raised when <see cref="Search"/> fails. The field stays usable, and typing again searches again.
    /// The failure is also logged as a warning, and counted in <c>trailblazor.control.failed</c> when the field has a
    /// <c>TelemetryName</c>.</summary>
    [Parameter]
    public EventCallback<Exception> OnSearchFailed { get; set; }

    /// <summary>Content before the input, usually an icon.</summary>
    [Parameter]
    public RenderFragment? Start { get; set; }

    /// <summary>Content after the input, such as a unit or a button. It comes before the field's own buttons.
    /// </summary>
    [Parameter]
    public RenderFragment? End { get; set; }

    /// <summary>Extra CSS classes for the field's inner parts.</summary>
    [Parameter]
    public FieldClasses? Classes { get; set; }

    /// <summary>Whether the list is open. Bind it with <c>@bind-Open</c> to open or close it from code.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Raised when the user opens or closes the list.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private TimeProvider Time { get; set; } = default!;

    private string ListboxId => $"{FieldId}-listbox";

    private string SearchFailedLabel => Labels.SearchFailed ?? Localizer[TbStrings.AutocompleteSearchFailed];

    /// <inheritdoc />
    public override ValueTask FocusAsync(bool preventScroll = false) => _input.FocusAsync(preventScroll);

    private protected override Task OnResetAsync()
    {
        StopSearch();
        _shownValue = Value;
        _text = Value is null ? "" : TextOf(Value);
        _results = [];
        _searched = false;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        // A new value from the parent or the user, or new text for the same value, puts its text in the field.
        if (!SameValue(Value, _shownValue) || (Value is not null && _shownValue is not null
            && TextOf(Value) != TextOf(_shownValue)))
        {
            _shownValue = Value;
            _text = Value is null ? "" : TextOf(Value);
        }

        // Only a new value from the parent opens or closes the list, as in TbSelect.
        if (Open != _lastOpen)
        {
            _lastOpen = Open;
            if (Open != _open)
            {
                _open = Open;
                _openFromParent = true;
            }
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        try
        {
            if (firstRender)
            {
                await AttachAsync();
            }
            else if (_handle is not null && _attachedInPopup != InPopup)
            {
                // Taken out first, so a render during the awaits neither disposes it twice nor skips the new one.
                var old = _handle;
                _handle = null;
                await old.DisposeHandleAsync();
                _events?.Dispose();
                await AttachAsync();
                // A list that was open opens again through the new script.
                _openFromParent = _open;
            }

            if (_handle is not null && _openFromParent)
            {
                _openFromParent = false;
                var opened = await _handle.InvokeAsync<bool>("setOpen", _open);
                if (opened != _open)
                {
                    _open = opened;
                    await OpenChanged.InvokeAsync(opened);
                }

                if (opened)
                {
                    await BrowseAsync();
                }
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the field went with it.
        }
    }

    private async Task AttachAsync()
    {
        var module = await Modules.ImportAsync("./_content/Trailblazor/autocomplete.js");
        if (_disposed)
        {
            return;
        }

        _events = DotNetObjectReference.Create(
            new AutocompleteEvents(DispatchExceptionAsync, OnToggleAsync, BrowseAsync));
        _attachedInPopup = InPopup;
        var handle = await module.InvokeAsync<IJSObjectReference?>("createAutocomplete", _input, _listbox, _events);
        if (handle is null)
        {
            return;
        }

        if (_disposed)
        {
            await handle.DisposeHandleAsync();
            return;
        }

        _handle = handle;
        // A Header or Footer that came or went during the awaits takes effect on the next render.
        if (_attachedInPopup != InPopup)
        {
            StateHasChanged();
        }
    }

    // The list sits in a popup of its own when a header or footer shares it.
    private bool InPopup => Header is not null || Footer is not null;

    private string TextOf(TValue item) => ItemText?.Invoke(item) ?? FormatValue(item) ?? "";

    private bool IsChosen(TValue item) => OptionValues.Same(Comparer, item, Value);

    private protected override bool SameValue(TValue? value, TValue? other) =>
        OptionValues.Same(Comparer, value, other);

    private protected override string FieldModifiers => ClassNames.Join(base.FieldModifiers, "tb-autocomplete");

    // With FreeText, pasted text is taken as typed text is.
    private protected override bool Pastable => FreeText && SmartPasteField.Takes(typeof(TValue));

    // Without free text, smart paste picks one of the Items by its text. What a Search would find isn't known up front.
    private protected override IEnumerable<(string? Text, object? Value)>? PasteChoices =>
        FreeText || Search is not null ? null : Items?.Select(item => ((string?)TextOf(item), (object?)item));

    // Each keystroke cancels the search before it, so only the latest text's suggestions are shown.
    private async Task OnTypedAsync(string? text)
    {
        _text = text ?? "";
        _typedSinceReport = true;
        // The report runs beside the search, so a slow listener doesn't hold back the suggestions.
        var report = ReportTypedAsync();
        await SearchAsync();
        StateHasChanged();
        await report;
    }

    // Each keystroke restarts the wait, so only text the user paused on is reported; with a search, the browser has
    // already waited.
    private async Task ReportTypedAsync()
    {
        if (!OnTextChanged.HasDelegate)
        {
            return;
        }

        _typing?.Cancel();
        _typing?.Dispose();
        _typing = new CancellationTokenSource();
        try
        {
            if (InputDelay is null)
            {
                await Task.Delay(DebounceDelay, Time, _typing.Token);
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await ReportTextAsync();
    }

    private async Task ReportTextAsync()
    {
        // A parent can remove the field while its value change is handled.
        if (_disposed)
        {
            return;
        }

        _typing?.Cancel();
        _typedSinceReport = false;
        _reports++;
        await OnTextChanged.InvokeAsync(_text);
    }

    // Each user action counts once its handlers, OnTextChanged included, have finished, so a test can wait for them.
    private async Task HandledAsync(Func<Task> handle)
    {
        try
        {
            await handle();
        }
        finally
        {
            _handled++;
        }
    }

    // A search the user has moved on from, by choosing, leaving or clearing, is dropped with its results.
    private void StopSearch()
    {
        _search?.Cancel();
        _searching = _failed = false;
        _resultsFor = null;
    }

    // With a search, debounced-input.js holds keystrokes back in the browser until typing pauses for the delay, so the
    // server hears one input per pause and searches at once.
    private string? InputDelay => Search is not null && DebounceDelay > TimeSpan.Zero
        ? DebounceDelay.TotalMilliseconds.ToString(CultureInfo.InvariantCulture) : null;

    private async Task SearchAsync()
    {
        _search?.Cancel();
        _search?.Dispose();
        _search = new CancellationTokenSource();
        var token = _search.Token;
        _failed = false;
        if (_text.Length < MinCharacters)
        {
            _results = [];
            _searched = _searching = false;
            _resultsFor = _text;
            return;
        }

        _searching = true;
        var call = Search is null ? null : Telemetry.StartCall(TelemetryName, "search");
        if (Search is not null)
        {
            _ = AnnounceSearchingAsync(token);
        }

        try
        {
            IEnumerable<TValue> found;
            if (Search is not null)
            {
                found = await Search(_text, token);
            }
            else
            {
                found = Items?.Where(item => TextFold.Contains(TextOf(item), _text)) ?? [];
            }

            token.ThrowIfCancellationRequested();
            var shown = MaxItems is int most ? found.Take(most) : found;
            _results = ItemGroup is null ? [.. shown] : ItemGroups.Order(shown, ItemGroup);
            call?.Finish("succeeded", _results.Count);
            _choose.KeepOnly(_results);
            _searching = false;
            _searched = true;
            _resultsFor = _text;
            // Only a new count is spoken, so typing doesn't bring an announcement with every key.
            if (_results.Count != _announcedCount)
            {
                _announcedCount = _results.Count;
                Announcer.Polite(string.Format(CultureInfo.CurrentCulture,
                    Labels.Results ?? Localizer[TbStrings.AutocompleteResults], _results.Count));
            }
        }
        // A search the user moved on from ends quietly, even when it reports the cancel its own way.
        catch (Exception) when (token.IsCancellationRequested)
        {
            call?.Finish("canceled");
        }
        catch (Exception exception)
        {
            call?.Finish("failed", failure: exception);
            _results = [];
            _searching = _searched = false;
            _failed = true;
            _resultsFor = _text;
            _announcedCount = null;
            Announcer.Polite(SearchFailedLabel);
            Telemetry.Failed(TelemetryName, Label ?? AriaLabel, "search", exception);
            await OnSearchFailed.InvokeAsync(exception);
        }
    }

    // A fast search stays quiet; one still running after the delay announces itself, since aria-busy on the list isn't
    // read out. Its count is then said even if unchanged, so the last thing heard isn't "Searching…".
    private async Task AnnounceSearchingAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(SearchingAnnouncementDelay, Time, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (_searching)
        {
            _announcedCount = null;
            Announcer.Polite(Labels.Searching ?? Localizer[TbStrings.AutocompleteSearching]);
        }
    }

    private async Task ChooseAsync(TValue item)
    {
        // A list that was open before the field turned read-only or disabled still shows its options.
        if (ReadOnly || Disabled || IsDisabled(item))
        {
            return;
        }

        StopSearch();
        _text = TextOf(item);
        _shownValue = item;
        await SetValueAsync(item);
        await ReportTextAsync();
    }

    // Leaving the field, or Enter with no option active, settles what was typed.
    // It then reports text not reported yet (typed since the last report, or changed by settling), unless settling
    // chose a match, which reports it itself.
    private async Task CommitAsync()
    {
        _typing?.Cancel();
        var reports = _reports;
        var before = _text;
        await SettleTextAsync();
        if (_reports == reports && (_typedSinceReport || _text != before))
        {
            await ReportTextAsync();
        }
    }

    private async Task SettleTextAsync()
    {
        StopSearch();
        // Text typed before the field turned read-only or disabled isn't committed.
        if (ReadOnly || Disabled)
        {
            _text = Value is null ? "" : TextOf(Value);
            _results = [];
            _searched = false;
            return;
        }

        if (string.IsNullOrEmpty(_text))
        {
            _shownValue = default;
            await SetValueAsync(default);
            return;
        }

        // Typing the value's own text back keeps the value, and drops an error left by text that didn't parse.
        if (Value is not null && _text == TextOf(Value))
        {
            await SetValueAsync(Value);
            return;
        }

        // Text that equals a suggestion ignoring case takes it; failing that, a match that also ignores accents does,
        // if only one suggestion matches.
        var folded = TextFold.Fold(_text);
        var choosable = _results.Where(item => !IsDisabled(item)).ToList();
        var matches = choosable.Where(item => TextFold.Fold(TextOf(item)) == folded).Take(2).ToList();
        var exact = choosable.FindIndex(item =>
            string.Equals(TextOf(item), _text, StringComparison.CurrentCultureIgnoreCase));
        if (exact >= 0 || matches.Count == 1)
        {
            await ChooseAsync(exact >= 0 ? choosable[exact] : matches[0]);
        }
        else if (FreeText)
        {
            await SetTextAsync(_text);
            _shownValue = Value;
        }
        else
        {
            // Text that isn't a suggestion gives way to the value's own; setting the value again answers the commit.
            _text = Value is null ? "" : TextOf(Value);
            _results = [];
            _searched = false;
            await SetValueAsync(Value);
        }
    }

    // The clear button goes away with the text, so focus moves to the input instead of the page.
    private async Task ClearAsync()
    {
        StopSearch();
        _text = "";
        _results = [];
        _searched = false;
        _shownValue = default;
        await SetValueAsync(default);
        await ReportTextAsync();
        if (!_disposed)
        {
            await _input.FocusAsync();
        }
    }

    private async Task OnToggleAsync(bool open)
    {
        if (!open)
        {
            _announcedCount = null;
        }

        if (open == _open)
        {
            return;
        }

        _open = open;
        await OpenChanged.InvokeAsync(open);
    }

    // Opening the list without typing, by the keys or from code, shows suggestions for the text already there. The
    // browser calls this from outside an event, so the list is rendered as it starts searching and again at the end.
    private async Task BrowseAsync()
    {
        if (_searched || _searching)
        {
            return;
        }

        var search = SearchAsync();
        StateHasChanged();
        await search;
        StateHasChanged();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // Blazor calls only DisposeAsync when both exist, so the field's own cleanup has to run from here.
        Dispose();
        _disposed = true;
        _search?.Cancel();
        _search?.Dispose();
        _typing?.Cancel();
        _typing?.Dispose();
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _events?.Dispose();
    }
}
