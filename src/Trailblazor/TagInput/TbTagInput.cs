using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A field where people type tags, such as a trail's features. Enter or a separator adds what was typed as a
/// tag, shown as a chip with a remove button. Bind it with <c>@bind-Value</c> to an <see cref="IReadOnlyList{T}"/> of
/// strings. With <see cref="Items"/> or <see cref="Search"/>, it also suggests known tags as people type.</summary>
public partial class TbTagInput : IAsyncDisposable
{
    // Where focus goes once a tag is removed, as the script names it in a remove event.
    private const string FocusPrevious = "previous";
    private const string FocusNext = "next";
    private const string FocusInput = "input";

    private ElementReference _input;
    private ElementReference _listbox;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<TagInputEvents>? _events;
    // Whether the script was attached with the suggestions' list. A change to that attaches it again.
    private bool _attachedWithList;
    private SearchRunner<string>? _runner;
    private readonly TextParts _addParts = new();
    private string _typed = "";
    private bool _listOpen;
    private int? _focusAfter;
    private bool _disposed;
    private readonly ItemHandlers<string, Func<MouseEventArgs, Task>> _remove;
    private readonly ItemHandlers<string, Func<Task>> _choose;
    private readonly List<int> _ids = [];
    private List<string> _idsFor = [];
    private int _nextId;

    /// <summary>Creates the tag input.</summary>
    public TbTagInput()
    {
        _remove = new(key => args => OnRemoveClickAsync(key, args));
        _choose = new(suggestion => () => ChooseAsync(suggestion));
    }

    [Inject]
    private TimeProvider Time { get; set; } = default!;

    /// <summary>Tags to suggest as people type, such as those already in use. The list shows the ones that contain the
    /// typed text, ignoring case and accents, and leaves out tags the field already has. Ignored when
    /// <see cref="Search"/> is set.</summary>
    [Parameter]
    public IEnumerable<string>? Items { get; set; }

    /// <summary>Finds the tags to suggest for what was typed, such as from a server. It runs once the user stops typing
    /// for <see cref="DebounceDelay"/>, and the token is canceled when the user types again or adds a tag. Tags the
    /// field already has are left out of its results.</summary>
    [Parameter]
    public Func<string, CancellationToken, Task<IEnumerable<string>>>? Search { get; set; }

    /// <summary>How long the user must stop typing before <see cref="Search"/> runs. Defaults to 200 milliseconds;
    /// zero searches at once. The browser does the waiting, so the server hears nothing while the user types.
    /// <see cref="Items"/> are filtered at once.</summary>
    [Parameter]
    public TimeSpan DebounceDelay { get; set; } = TimeSpan.FromMilliseconds(200);

    /// <summary>How many characters the user must type before suggestions show. Defaults to 0, so Down in the empty
    /// input lists suggestions.</summary>
    [Parameter]
    public int MinCharacters { get; set; }

    /// <summary>The most suggestions the list shows. Defaults to 50, so a long <see cref="Items"/> list doesn't draw
    /// every match; set it to null to show them all.</summary>
    [Parameter]
    public int? MaxItems { get; set; } = 50;

    /// <summary>Raised when <see cref="Search"/> fails. The list says so, the field stays usable, and typing again
    /// searches again. The failure is also logged as a warning, and counted in <c>trailblazor.control.failed</c> when
    /// the field has a <c>TelemetryName</c>.</summary>
    [Parameter]
    public EventCallback<Exception> OnSearchFailed { get; set; }

    /// <summary>Example text shown while nothing is typed. It is not a label.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Characters that add what was typed as a tag, as Enter does. Pasted text is split at them and at line
    /// breaks. Defaults to a comma; empty leaves only Enter and line breaks, and then only the first refused part of a
    /// paste goes back into the input.</summary>
    [Parameter]
    public string Separators { get; set; } = ",";

    /// <summary>The most tags the field takes. A tag typed past it stays in the input with a message, and one from a
    /// <see cref="TbSmartPaste"/> is left out.</summary>
    [Parameter]
    public int? MaxTags { get; set; }

    /// <summary>Decides whether a typed tag is already there. Defaults to ignoring case in the current culture.
    /// </summary>
    [Parameter]
    public IEqualityComparer<string>? Comparer { get; set; }

    // Comparer only finds duplicates, so a tag typed again in another case is still a change.
    private protected override bool SameValue(IReadOnlyList<string>? value, IReadOnlyList<string>? other) =>
        SameItems(value, other, comparer: null);

    /// <summary>Checks a typed tag before it's added, returning a message to show, or null to add it. A tag with a
    /// message stays in the input for the user to fix. A tag from a <see cref="TbSmartPaste"/> is checked too, and
    /// left out, with no message shown, when it gets one.</summary>
    [Parameter]
    public Func<string, string?>? TagValidation { get; set; }

    /// <summary>Shows a button that removes every tag. Text not yet added as a tag stays in the input.</summary>
    [Parameter]
    public bool Clearable { get; set; }

    /// <summary>Replaces the words the field says and shows, such as its hint and its messages.</summary>
    [Parameter]
    public TagInputLabels Labels { get; set; } = new();

    /// <summary>Content before the tags, usually an icon.</summary>
    [Parameter]
    public RenderFragment? Start { get; set; }

    /// <summary>Content after the input, such as a unit or a button. It comes before the field's own buttons.</summary>
    [Parameter]
    public RenderFragment? End { get; set; }

    /// <summary>Extra CSS classes for the field's inner parts.</summary>
    [Parameter]
    public FieldClasses? Classes { get; set; }

    /// <inheritdoc />
    public override ValueTask FocusAsync(bool preventScroll = false) => _input.FocusAsync(preventScroll);

    private protected override string FieldModifiers => ClassNames.Join(base.FieldModifiers, "tb-tag-input");

    private IReadOnlyList<string> Tags => Value ?? [];

    // Tags are added and removed through the script, so a page that isn't interactive only shows them.
    private bool Editable => !Disabled && !ReadOnly && RendererInfo.IsInteractive;

    private string HintId => $"{FieldId}-hint";

    private string? Described => !Editable ? InputDescribedBy
        : InputDescribedBy is { } described ? $"{described} {HintId}" : HintId;

    private string RemoveFormat => Labels.Remove ?? Localizer[TbStrings.TagInputRemove];

    private static string Format(string format, object? arg) => string.Format(CultureInfo.CurrentCulture, format, arg);

    private IEqualityComparer<string> TagComparer => Comparer ?? StringComparer.CurrentCultureIgnoreCase;

    // The suggestions' list needs the script, so a static page has none.
    private bool Suggests => (Items is not null || Search is not null) && RendererInfo.IsInteractive;

    private string ListboxId => $"{FieldId}-listbox";

    // With a search, debounced-input.js holds keystrokes back in the browser until typing pauses for the delay.
    private string? InputDelay => Search is not null && DebounceDelay > TimeSpan.Zero
        ? DebounceDelay.TotalMilliseconds.ToString(CultureInfo.InvariantCulture) : null;

    // Without suggestions, the server doesn't hear each keystroke.
    private EventCallback<ChangeEventArgs> TypedHandler =>
        Suggests ? EventCallback.Factory.Create<ChangeEventArgs>(this, OnTypedAsync) : default;

    private string SearchingText => Labels.Searching ?? Localizer[TbStrings.AutocompleteSearching];

    private string SearchFailedText => Labels.SearchFailed ?? Localizer[TbStrings.AutocompleteSearchFailed];

    private string ListStatus => Runner.Searching ? SearchingText
        : Runner.Failed ? SearchFailedText
        : Runner.Searched ? Labels.NoResults ?? Localizer[TbStrings.AutocompleteNoResults]
        : Labels.TypeToSearch ?? Localizer[TbStrings.AutocompleteTypeToSearch];

    private SearchRunner<string> Runner => _runner ??= new(Time, text => Announcer.Polite(text), () => SearchingText,
        count => Format(Labels.Results ?? Localizer[TbStrings.AutocompleteResults], count), () => SearchFailedText);

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        _remove.KeepOnly(_ids.Select(id => id.ToString(CultureInfo.InvariantCulture)));
        if (!RendererInfo.IsInteractive)
        {
            return;
        }

        try
        {
            if (firstRender)
            {
                await AttachAsync();
            }
            else if (_handle is not null && _attachedWithList != Suggests)
            {
                // The render may have taken away an open list, whose script then never says it closed.
                _listOpen = false;
                _runner?.Clear();
                // Taken out first, so a render during the awaits neither disposes it twice nor skips the new one.
                var old = _handle;
                _handle = null;
                await old.DisposeHandleAsync();
                _events?.Dispose();
                await AttachAsync();
            }

            if (_focusAfter is { } index && _handle is not null)
            {
                _focusAfter = null;
                await _handle.InvokeVoidAsync("focusTag", index);
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the field with it.
        }
    }

    private async Task AttachAsync()
    {
        var module = await Modules.ImportAsync("./_content/Trailblazor/tag-input.js");
        if (_disposed)
        {
            return;
        }

        _attachedWithList = Suggests;
        _events = Suggests ? DotNetObjectReference.Create(
            new TagInputEvents(DispatchExceptionAsync, OnToggleAsync, BrowseAsync)) : null;
        var handle = await module.InvokeAsync<IJSObjectReference?>("createTagInput", _input,
            Suggests ? _listbox : (ElementReference?)null, _events);
        if (_disposed && handle is not null)
        {
            await handle.DisposeHandleAsync();
            return;
        }

        _handle = handle;
    }

    // Each keystroke cancels the search before it, so only the latest text's suggestions are shown.
    private async Task OnTypedAsync(ChangeEventArgs e)
    {
        _typed = e.Value as string ?? "";
        await SearchAsync();
    }

    private async Task SearchAsync()
    {
        var text = _typed;
        var search = Search;
        await Runner.RunAsync(text, MinCharacters, async token => search is not null ? await search(text, token)
                : (Items ?? []).Where(item => TextFold.Contains(item, text)), Keep, remote: search is not null,
            () => search is null ? null : Telemetry.StartCall(TelemetryName, "search"), async exception =>
            {
                Telemetry.Failed(TelemetryName, Label ?? AriaLabel, "search", exception);
                await OnSearchFailed.InvokeAsync(exception);
            });
    }

    // A tag the field has, or a repeat of one suggested already, would only be refused, so it isn't suggested.
    private List<string> Keep(IEnumerable<string> found)
    {
        var fresh = found.Distinct(TagComparer).Where(item => !Tags.Contains(item, TagComparer));
        List<string> results = [.. MaxItems is int most ? fresh.Take(most) : fresh];
        _choose.KeepOnly(results);
        return results;
    }

    private Task OnToggleAsync(bool open)
    {
        _listOpen = open;
        if (!open)
        {
            Runner.ForgetCount();
        }

        return Task.CompletedTask;
    }

    // Opening the list without typing shows suggestions for the input's text, which may be a tag the field put back.
    // The browser calls this from outside an event, so the list is rendered as it starts searching and again at the end.
    private async Task BrowseAsync(string text)
    {
        if (!Editable || Runner.Searched || Runner.Searching)
        {
            return;
        }

        _typed = text;
        var search = SearchAsync();
        StateHasChanged();
        await search;
        StateHasChanged();
    }

    // A chosen suggestion is added whole, even when it holds a separator.
    private async Task ChooseAsync(string suggestion)
    {
        if (Editable)
        {
            await AddAsync([suggestion]);
        }
    }

    private async Task OnAddAsync(TagAddEventArgs e)
    {
        if (_addParts.Add(e.Text, e.Starts, e.Continues) is { } text && Editable)
        {
            await AddAsync(Parts(text));
        }
    }

    // Each tag is added unless it's already there, past the limit or refused by the check. What's refused goes back
    // into the input with the first refusal's message; with nothing refused, an earlier message is taken back. What
    // was typed is used up either way, so its search and suggestions go.
    private async Task AddAsync(IEnumerable<string> texts)
    {
        _runner?.Stop();
        _runner?.Clear();
        _typed = "";
        var tags = Tags.ToList();
        var added = new List<string>();
        var refused = new List<string>();
        string? error = null;
        foreach (var text in texts)
        {
            if (Refusal(tags, text) is { } problem)
            {
                refused.Add(text);
                error ??= problem;
                continue;
            }

            tags.Add(text);
            added.Add(text);
        }

        if (added.Count > 0)
        {
            Telemetry.Used(TelemetryName, "add");
            SyncIds();
            _ids.AddRange(added.Select(_ => _nextId++));
            _idsFor = [.. tags];
            await SetValueAsync(tags, edit: ValueEdit.Uncounted);
            Announcer.Polite(string.Join(", ", added.Select(tag => Format(Labels.Added
                ?? Localizer[TbStrings.TagInputAdded], tag))));
        }

        if (error is null)
        {
            ClearParseError();
            return;
        }

        ShowParseError(error, null);
        if (_handle is not null && !_disposed)
        {
            await _handle.InvokeVoidAsync("restore", refused);
        }
    }

    private IEnumerable<string> Parts(string text) =>
        text.Split([.. Separators, '\r', '\n']).Select(part => part.Trim()).Where(part => part.Length > 0);

    private protected override bool Pastable => true;

    private protected override bool PastesSeveral => true;

    // Smart paste's tags replace the field's. Each is checked as a typed tag is, and one that is refused is left out.
    private protected override bool TryTakePasted(string text, out IReadOnlyList<string>? taken)
    {
        var tags = new List<string>();
        foreach (var tag in Parts(text))
        {
            if (Refusal(tags, tag) is null)
            {
                tags.Add(tag);
            }
        }

        taken = tags;
        return tags.Count > 0;
    }

    private string? Refusal(List<string> tags, string text)
    {
        if (tags.Contains(text, TagComparer))
        {
            return Format(Labels.Duplicate ?? Localizer[TbStrings.TagInputDuplicate], text);
        }

        if (MaxTags is int most && tags.Count >= most)
        {
            return Format(Labels.TooMany ?? Localizer.Plural(TbStrings.TagInputTooMany, most), most);
        }

        return TagValidation?.Invoke(text);
    }

    // A click with the pointer goes back to typing; Enter or Space on the button moves on to the next tag. The tag is
    // looked up by its key when the click arrives, since an earlier removal can shift its position.
    private Task OnRemoveClickAsync(string key, MouseEventArgs e) =>
        RemoveAsync(IndexOf(key), e.Detail > 0 ? FocusInput : FocusNext, ControlTelemetry.InputOf(e));

    // A tag keeps its id through the field's own changes, since a bound value can repeat a tag's text. Any other change
    // to the tags, such as a value the app replaced or changed in place, gives every tag a new id.
    private void SyncIds()
    {
        if (!Tags.SequenceEqual(_idsFor))
        {
            // The app changed the tags, so suggestions filtered against the old ones are found again on the next open.
            _runner?.Clear();
            _ids.Clear();
            _ids.AddRange(Tags.Select(_ => _nextId++));
            _idsFor = [.. Tags];
        }
    }

    private string KeyOf(int at) => _ids[at].ToString(CultureInfo.InvariantCulture);

    private int IndexOf(string key)
    {
        SyncIds();
        return Enumerable.Range(0, Tags.Count).FirstOrDefault(at => KeyOf(at) == key, -1);
    }

    private Task OnRemoveKeyAsync(TagRemoveEventArgs e) => RemoveAsync(IndexOf(e.Key), e.Focus, "keyboard");

    private async Task RemoveAsync(int index, string focus, string input)
    {
        if (!Editable || index < 0 || index >= Tags.Count)
        {
            return;
        }

        var tag = Tags[index];
        var tags = Tags.Where((_, at) => at != index).ToList();
        Telemetry.Used(TelemetryName, "remove", input);
        _ids.RemoveAt(index);
        _idsFor = [.. tags];
        await SetValueAsync(tags, edit: ValueEdit.Uncounted);
        await RemovedAsync(tag);

        // -1 is the input, which takes focus when no tag is left in that direction.
        _focusAfter = focus switch
        {
            FocusPrevious => index > 0 ? index - 1 : tags.Count > 0 ? 0 : -1,
            FocusNext => index < tags.Count ? index : -1,
            _ => -1,
        };
        StateHasChanged();
    }

    private async Task RemovedAsync(string tags)
    {
        Announcer.Polite(Format(Labels.Removed ?? Localizer[TbStrings.TagInputRemoved], tags));
        // A removed tag can be suggested again: an open list searches again, and a closed one when it next opens.
        if (_listOpen && Runner.Searched)
        {
            await SearchAsync();
        }
        else
        {
            _runner?.Clear();
        }
    }

    private async Task ClearAsync(MouseEventArgs args)
    {
        var removed = string.Join(", ", Tags);
        _ids.Clear();
        _idsFor = [];
        // The button goes away with the tags, so focus moves to the input instead of the page.
        _focusAfter = -1;
        Telemetry.Clicked(TelemetryName, args, "remove");
        await SetValueAsync([], edit: ValueEdit.Uncounted);
        await RemovedAsync(removed);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // Blazor calls only DisposeAsync when both exist, so the field's own cleanup has to run from here.
        Dispose();
        _disposed = true;
        _runner?.Dispose();
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _events?.Dispose();
    }
}
