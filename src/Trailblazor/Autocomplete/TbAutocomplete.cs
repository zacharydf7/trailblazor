using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A text field that suggests values as the user types, from a list or an async search, and lets the user
/// choose one. Bind it with <c>@bind-Value</c>.</summary>
public partial class TbAutocomplete<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue>
    : IAsyncDisposable
{
    private ElementReference _input;
    private ElementReference _listbox;
    private string _text = "";
    private TValue? _shownValue;
    // Whether UpdateOnInput took the value from the typed text, so leaving the field can still choose its suggestion.
    private bool _valueTyped;
    // The value from before that typing, which typing its text back brings back.
    private TValue? _valueBeforeTyping;
    private int _typedUpdates;
    private SearchRunner<TValue>? _runner;
    private CancellationTokenSource? _typing;
    private bool _typedSinceReport;
    private int _reports;
    private int _handled;
    // The opens and closes the script reported whose OpenChanged has finished, shown as data-open-commits.
    private int _openCommits;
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

    /// <summary>Other words that find one of the <see cref="Items"/>, such as a trail's number or its old name. They
    /// match as the item's text does, and suggestions found only by a keyword come after those found by their text, or,
    /// with an <see cref="ItemGroup"/>, after those in the same group. Leaving the field or pressing Enter with no
    /// suggestion active still chooses only a suggestion whose whole text is what was typed, ignoring case and accents.
    /// Not used with a <see cref="Search"/>.</summary>
    [Parameter]
    public Func<TValue, IEnumerable<string>>? ItemKeywords { get; set; }

    /// <summary>Draws a suggestion in the list instead of its text.</summary>
    [Parameter]
    public RenderFragment<TValue>? ItemTemplate { get; set; }

    /// <summary>Whether a suggestion can't be chosen, such as an archived one. It still shows, and screen readers hear
    /// it as unavailable, but the arrow keys skip it and a click doesn't choose it. Without <see cref="FreeText"/>,
    /// typing its text doesn't choose it either; with it, the typed text is taken as free text.</summary>
    [Parameter]
    public Func<TValue, bool>? ItemDisabled { get; set; }

    /// <summary>Why a suggestion can't be chosen, shown under it and read as its description, so the suggestion is
    /// still found by its text alone. The arrow keys then stop on the suggestion, though they skip a disabled one with no
    /// reason. It's asked for only while <see cref="ItemDisabled"/> says the suggestion is off.</summary>
    [Parameter]
    public Func<TValue, string?>? ItemDisabledReason { get; set; }

    /// <summary>Extra attributes for a suggestion, such as an <c>id</c> or a hook a test finds it by. A <c>class</c>
    /// or <c>aria-describedby</c> joins the suggestion's own, and an <c>id</c> replaces it. Any other attribute the list
    /// sets itself wins, such as its role.</summary>
    [Parameter]
    public Func<TValue, IReadOnlyDictionary<string, object>?>? ItemAttributes { get; set; }

    private bool IsDisabled(TValue item) => ItemDisabled?.Invoke(item) == true;

    private ItemSource<TValue> OptionSource => new(null, ItemText, ItemTemplate, ItemDisabled, ItemDisabledReason, null,
        ItemAttributes);

    /// <summary>The name of the group a suggestion is listed under, or null for none. Each group's suggestions are
    /// shown together under its name as a heading, in the order the groups first appear, and screen readers hear the
    /// group's name. Suggestions with no group are listed together, without a heading, where the first of them appears.
    /// </summary>
    [Parameter]
    public Func<TValue, string?>? ItemGroup { get; set; }

    /// <summary>Content above the suggestions in the list's popup, such as a note on what the list holds. It isn't a
    /// suggestion: the arrow keys pass it by, and a control in it is reached with Tab while the list is open. It's drawn
    /// again after each search, and takes no room while it's empty.</summary>
    [Parameter]
    public RenderFragment? Header { get; set; }

    /// <summary>Content below the suggestions in the list's popup, such as a button that adds what was typed. It isn't
    /// a suggestion: the arrow keys pass it by, and a control in it is reached with Tab while the list is open, which
    /// leaves the typed text as it is until focus leaves the field. It's drawn again after each search, so it can show
    /// what <see cref="Search"/> found, such as how many matched in all, and takes no room while it's empty.</summary>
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

    /// <summary>Makes what the user typed the value when it isn't a suggestion, read as the value's type. With it, when
    /// the typed text reads as a new value and no suggestion that can be chosen has it, the list also offers it as an
    /// option of its own, such as "Use “Bear Creek”", unless <see cref="HideFreeTextOption"/> or
    /// <see cref="UpdateOnInput"/> is set. Without it, leaving the field puts back the chosen value's text.</summary>
    [Parameter]
    public bool FreeText { get; set; }

    /// <summary>With <see cref="FreeText"/>, leaves the typed text's own option out of the list, such as in a search
    /// box, where "Use “Bear Creek”" means little. Enter or leaving the field still takes the text.</summary>
    [Parameter]
    public bool HideFreeTextOption { get; set; }

    /// <summary>With <see cref="FreeText"/>, updates the value as the user types, not only when they leave the field,
    /// press Enter or choose an option, so a Save button can turn on as soon as there is a value. With a
    /// <see cref="Search"/>, it updates once the user stops typing for <see cref="DebounceDelay"/>. Leaving the field or
    /// pressing Enter still chooses a suggestion the text matches, or shows an error for text that doesn't read as the
    /// value's type.</summary>
    [Parameter]
    public bool UpdateOnInput { get; set; }

    /// <summary>The most characters the field takes, counted as the browser counts them (UTF-16 code units), so typing
    /// and pasting stop there. A longer value set from code shows an error.</summary>
    [Parameter]
    public int? MaxLength { get; set; }

    /// <summary>Shows a count of the field's characters under the field, as "12 / 200" with a <see cref="MaxLength"/>
    /// or "12" without one. It follows typing in the browser, and screen readers hear it as the field's description.
    /// With a limit, the field announces the characters left as they reach 20 and 0.</summary>
    [Parameter]
    public bool ShowCount { get; set; }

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

    private string NoResultsLabel => Labels.NoResults ?? Localizer[TbStrings.AutocompleteNoResults];

    // With nothing found, the typed text's own option is said with "No matches", since it's the one option to move to.
    // Searching on every key, with no wait for typing to pause, that is said once until something matches, as a multi
    // select's offer is.
    private SearchRunner<TValue> Runner => _runner ??= new(Time, text => Announcer.Polite(text),
        () => Labels.Searching ?? Localizer[TbStrings.AutocompleteSearching],
        count => count == 0 && UseOptionName is { } use ? $"{NoResultsLabel}. {use}"
            : string.Format(CultureInfo.CurrentCulture, Labels.Results ?? Localizer[TbStrings.AutocompleteResults],
                count),
        () => SearchFailedLabel, () => InputDelay is null && UseOptionName is not null);

    // With FreeText, typed text that reads as a new value is offered once its search is done, unless committing it
    // would take a suggestion.
    private string? UseText => FreeText && !HideFreeTextOption && !UpdateOnInput && !ReadOnly && !Disabled
        && !string.IsNullOrWhiteSpace(_text) && Runner.Searched && Runner.ResultsFor == _text
        && !(Value is not null && _text == TextOf(Value)) && !TryMatch(_text, out _)
        && TryParse(_text, out _, out _) ? _text : null;

    private string? UseOptionName => UseText is { } text
        ? string.Format(CultureInfo.CurrentCulture, Labels.Use ?? Localizer[TbStrings.AutocompleteUse], text) : null;

    private string CountId => $"{FieldId}-count";

    private protected override RenderFragment? AfterMessages => ShowCount
        ? FieldCount.Render(CountId, _text.Length, MaxLength, _text,
            count => FieldCount.Said(Localizer, MaxLength, count, Labels.Count, Labels.CountOfLimit))
        : null;

    private void OnCharactersLeft(CharactersLeftEventArgs args) =>
        Announcer.Polite(FieldCount.CharactersLeft(Localizer, args.Left, Labels.CharactersLeft));

    // A value set from code can be longer than the browser lets anyone type.
    private protected override string? ValueError(TValue? value) =>
        MaxLength is { } max && value is not null && TextOf(value).Length > max
            ? Labels.TooLong is { } template ? FormatMessage(template, max)
                : CountedMessage(TbStrings.TextFieldTooLong, max)
            : null;

    /// <inheritdoc />
    public override ValueTask FocusAsync(bool preventScroll = false) => _input.FocusAsync(preventScroll);

    private protected override Task OnResetAsync()
    {
        Runner.Stop();
        _shownValue = Value;
        _valueTyped = false;
        _text = Value is null ? "" : TextOf(Value);
        Runner.Clear();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (MaxLength < 1)
        {
            throw new InvalidOperationException(
                $"{NameInErrors(ShownLabel)} has a {nameof(MaxLength)} of {MaxLength}; it has to be at least 1.");
        }

        // A new value from the parent or the user, or new text for the same value, puts its text in the field, unless
        // it answers typing that more typing followed.
        if (_typedUpdates < 2 && (!SameValue(Value, _shownValue) || (Value is not null && _shownValue is not null
            && TextOf(Value) != TextOf(_shownValue))))
        {
            _shownValue = Value;
            _valueTyped = false;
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

    private protected override InputChecks InputChecks => InputChecks.Required;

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
        // These run beside the search, so a slow listener doesn't hold back the suggestions.
        var update = UpdateValueAsync();
        var report = ReportTypedAsync();
        await SearchAsync();
        StateHasChanged();
        await update;
        await report;
    }

    private async Task UpdateValueAsync()
    {
        if (!UpdateOnInput || !FreeText || ReadOnly || Disabled)
        {
            return;
        }

        _typedUpdates++;
        try
        {
            await TakeTypedTextAsync();
        }
        finally
        {
            _typedUpdates--;
        }
    }

    // _shownValue is set first, so the value coming back from the parent doesn't write over the text, such as "2." with
    // a 2.
    private async Task TakeTypedTextAsync()
    {
        var before = _valueTyped ? _valueBeforeTyping : Value;
        if (before is not null && _text == TextOf(before))
        {
            _shownValue = before;
            _valueTyped = false;
            await SetValueAsync(before, ValueEdit.Ongoing);
            return;
        }

        if (TryParse(_text, out var value, out _))
        {
            _shownValue = value;
            _valueBeforeTyping = before;
            _valueTyped = true;
        }

        await SetTypedTextAsync(_text);
    }

    // An emptied field holds no value, rather than empty text.
    private protected override bool TryParse(string? text, out TValue? value, out string? error)
    {
        if (string.IsNullOrEmpty(text))
        {
            (value, error) = (default, null);
            return true;
        }

        return base.TryParse(text, out value, out error);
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

    // With a search, debounced-input.js holds keystrokes back in the browser until typing pauses for the delay, so the
    // server hears one input per pause and searches at once.
    private string? InputDelay => Search is not null && DebounceDelay > TimeSpan.Zero
        ? DebounceDelay.TotalMilliseconds.ToString(CultureInfo.InvariantCulture) : null;

    private async Task SearchAsync()
    {
        var text = _text;
        await Runner.RunAsync(text, MinCharacters, async token => Search is not null ? await Search(text, token)
                : MatchingItems(text), Keep, remote: Search is not null,
            () => Search is null ? null : Telemetry.StartCall(TelemetryName, "search"), async exception =>
            {
                Telemetry.Failed(TelemetryName, Label ?? AriaLabel, "search", exception);
                await OnSearchFailed.InvokeAsync(exception);
            });
    }

    private IEnumerable<TValue> MatchingItems(string text)
    {
        var items = Items ?? [];
        bool HasText(TValue item) => TextFold.Contains(TextOf(item), text);
        return ItemKeywords is null ? items.Where(HasText) : items.Where(HasText).Concat(items.Where(item =>
            !HasText(item) && ItemKeywords(item).Any(keyword => TextFold.Contains(keyword, text))));
    }

    private List<TValue> Keep(IEnumerable<TValue> found)
    {
        var shown = MaxItems is int most ? found.Take(most) : found;
        List<TValue> results = ItemGroup is null ? [.. shown] : ItemGroups.Order(shown, ItemGroup);
        _choose.KeepOnly(results);
        return results;
    }

    private async Task ChooseAsync(TValue item)
    {
        // A list that was open before the field turned read-only or disabled still shows its options.
        if (ReadOnly || Disabled || IsDisabled(item))
        {
            return;
        }

        Runner.Stop();
        _text = TextOf(item);
        _shownValue = item;
        _valueTyped = false;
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
        Runner.Stop();
        // Text typed before the field turned read-only or disabled isn't committed.
        if (ReadOnly || Disabled)
        {
            _text = Value is null ? "" : TextOf(Value);
            Runner.Clear();
            return;
        }

        if (string.IsNullOrEmpty(_text))
        {
            _shownValue = default;
            _valueTyped = false;
            await SetValueAsync(default);
            return;
        }

        // Typing the value's own text back keeps the value, and drops an error left by text that didn't parse.
        if (!_valueTyped && Value is not null && _text == TextOf(Value))
        {
            await SetValueAsync(Value);
            return;
        }

        if (TryMatch(_text, out var match))
        {
            await ChooseAsync(match);
        }
        else if (FreeText)
        {
            await SetTextAsync(_text);
            _shownValue = Value;
            // Text typed as "2.50" settles as its value's, as it does when the parent gives a new value.
            if (_valueTyped && !HasParseError)
            {
                _valueTyped = false;
                _text = Value is null ? "" : TextOf(Value);
            }
        }
        else
        {
            // Text that isn't a suggestion gives way to the value's own; setting the value again answers the commit.
            _text = Value is null ? "" : TextOf(Value);
            Runner.Clear();
            await SetValueAsync(Value);
        }
    }

    // Text that equals a suggestion ignoring case takes it; failing that, a match that also ignores accents does, if
    // only one suggestion matches.
    private bool TryMatch(string text, [MaybeNullWhen(false)] out TValue match)
    {
        var folded = TextFold.Fold(text);
        var choosable = Runner.Results.Where(item => !IsDisabled(item)).ToList();
        var matches = choosable.Where(item => TextFold.Fold(TextOf(item)) == folded).Take(2).ToList();
        var exact = choosable.FindIndex(item =>
            string.Equals(TextOf(item), text, StringComparison.CurrentCultureIgnoreCase));
        match = exact >= 0 ? choosable[exact] : matches.Count == 1 ? matches[0] : default;
        return exact >= 0 || matches.Count == 1;
    }

    // The clear button goes away with the text, so focus moves to the input instead of the page.
    private async Task ClearAsync()
    {
        Runner.Stop();
        _text = "";
        Runner.Clear();
        _shownValue = default;
        _valueTyped = false;
        await SetValueAsync(default);
        await ReportTextAsync();
        if (!_disposed)
        {
            await _input.FocusAsync();
        }
    }

    // Each report is counted in finally, after the app's callback, since the script shows the list before it runs.
    private async Task OnToggleAsync(bool open)
    {
        try
        {
            if (!open)
            {
                Runner.ForgetCount();
            }

            if (open == _open)
            {
                return;
            }

            _open = open;
            await OpenChanged.InvokeAsync(open);
        }
        finally
        {
            _openCommits++;
            StateHasChanged();
        }
    }

    // Opening the list without typing, by the keys or from code, shows suggestions for the text already there. The
    // browser calls this from outside an event, so the list is rendered as it starts searching and again at the end.
    private async Task BrowseAsync()
    {
        if (Runner.Searched || Runner.Searching)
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
        _runner?.Dispose();
        _typing?.Cancel();
        _typing?.Dispose();
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _events?.Dispose();
    }
}
