using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A dialog that finds a command or a page as the user types, opened from anywhere with a shortcut such as
/// Ctrl+K. Its search matches the letters in order, so "nwtb" finds "New tab", and puts the best matches first.
/// </summary>
/// <typeparam name="TItem">The type of the commands.</typeparam>
public sealed partial class TbCommandPalette<TItem> : TbComponentBase, IDisposable
{
    private string Id => field ??= $"tb-command-palette-{ElementIds.For(Services).Next()}";
    private readonly ItemHandlers<TItem, Func<MouseEventArgs, Task>> _choose;
    private string _query = "";
    private List<Result> _results = [];
    private List<Group> _groups = [];
    private bool _open;
    private bool _openParameter;
    private int? _announcedCount;
    private int _chosen;
    private ControlTelemetry? _telemetry;
    private ElementReference _marker;
    private bool _keepsEarlyKeys;
    private SearchRunner<TItem>? _runner;
    private CancellationTokenSource? _typing;
    // From the first key until the results for what's typed are in, the wait for typing to pause included.
    private bool _searching;

    /// <summary>Creates the command palette.</summary>
    public TbCommandPalette() => _choose = new(item => args => ChooseAsync(item, args));

    /// <summary>The commands and pages to search, in the order they show before the user types.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<TItem> Items { get; set; } = [];

    /// <summary>Finds more results for what was typed, such as customers or orders from a server. All of them show, in
    /// the order given, after the matching <see cref="Items"/>. A result whose <see cref="ItemGroup"/> already shows
    /// joins the end of that group. It runs once the user stops typing for <see cref="DebounceDelay"/>, and the token
    /// is canceled when the user types again or the palette closes. It doesn't run for an empty search box.</summary>
    [Parameter]
    public Func<string, CancellationToken, Task<IEnumerable<TItem>>>? Search { get; set; }

    /// <summary>How long the user must stop typing before <see cref="Search"/> runs, by the app's
    /// <see cref="TimeProvider"/>. Defaults to 200 milliseconds; zero searches at once. <see cref="Items"/> are
    /// filtered at once.</summary>
    [Parameter]
    public TimeSpan DebounceDelay { get; set; } = TimeSpan.FromMilliseconds(200);

    /// <summary>Raised when <see cref="Search"/> fails. The list says so under the matching <see cref="Items"/>, and
    /// typing again searches again. The failure is also logged as a warning, and counted in
    /// <c>trailblazor.control.failed</c> when the palette has a <see cref="TelemetryName"/>.</summary>
    [Parameter]
    public EventCallback<Exception> OnSearchFailed { get; set; }

    /// <summary>A command's name, which the search matches. Defaults to <see cref="object.ToString"/>.</summary>
    [Parameter]
    public Func<TItem, string>? ItemText { get; set; }

    /// <summary>The heading a command shows under, such as "Pages" or "Actions". Commands with the same group show
    /// together.</summary>
    [Parameter]
    public Func<TItem, string?>? ItemGroup { get; set; }

    /// <summary>Other words that find a command, such as "settings" for "Preferences". A match on these ranks below one
    /// on the name.</summary>
    [Parameter]
    public Func<TItem, IEnumerable<string>>? ItemKeywords { get; set; }

    /// <summary>A line shown under a command's name.</summary>
    [Parameter]
    public Func<TItem, string?>? ItemDescription { get; set; }

    /// <summary>An icon shown before a command's name.</summary>
    [Parameter]
    public Func<TItem, Icon?>? ItemIcon { get; set; }

    /// <summary>The keys that run a command elsewhere in the app, such as <c>"Ctrl+S"</c>, shown beside it as a hint.
    /// </summary>
    [Parameter]
    public Func<TItem, string?>? ItemShortcut { get; set; }

    /// <summary>Whether a command shows but can't be chosen.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    /// <summary>A page that choosing the command goes to, after <see cref="OnChoose"/> has run.</summary>
    [Parameter]
    public Func<TItem, string?>? ItemHref { get; set; }

    /// <summary>Draws a command in place of its icon, name, description and shortcut.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>Raised when the user chooses a command, once the palette has closed.</summary>
    [Parameter]
    public EventCallback<TItem> OnChoose { get; set; }

    /// <summary>Whether the palette is open. Bind it with <c>@bind-Open</c> to open it from a button as well as the
    /// shortcut; it turns false when the user chooses a command or dismisses the palette.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Raised when the user opens or closes the palette: with the shortcut, by choosing a command or by
    /// dismissing it.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>The keys that open and close the palette anywhere on the page, such as <c>"Mod+K"</c>, the default:
    /// Mod is ⌘ on Apple devices and Ctrl elsewhere, and Ctrl, Alt, Shift and Meta can be named too. They do nothing
    /// while another modal dialog is open. A key without Mod, Ctrl, Alt or Meta is allowed, as for a
    /// <see cref="TbHotkey"/> with <see cref="TbHotkey.AllowCharacterKey"/>, so let people turn it off. Null leaves
    /// the palette to <see cref="Open"/>.</summary>
    [Parameter]
    public string? Shortcut { get; set; } = "Mod+K";

    /// <summary>The palette's accessible name. Defaults to the app's text for <see
    /// cref="TbStrings.CommandPaletteLabel"/>.</summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>The search box's placeholder. Defaults to the app's text for <see
    /// cref="TbStrings.CommandPalettePlaceholder"/>.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>The words the palette shows and says to screen readers. Each one left null uses the app's text.
    /// </summary>
    [Parameter]
    public CommandPaletteLabels Labels { get; set; } = new();

    /// <summary>A label the palette's use is counted under, such as <c>"app-commands"</c>, through the
    /// <c>Trailblazor</c> meter: shown when it renders, open or not, and used with the action <c>open</c> each time it
    /// opens, and <c>choose</c> with the input <c>pointer</c> or <c>keyboard</c> each time the user chooses a command,
    /// so <c>choose</c> divided by <c>open</c> is the share of openings that end in a command. Each
    /// <see cref="Search"/> also records how long it took. Which command was chosen and what was typed are never
    /// recorded. It names the palette, never the user.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IAnnouncer Announcer { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private TimeProvider Time { get; set; } = default!;

    private SearchRunner<TItem> Runner => _runner ??= new(Time, text => Announcer.Polite(text), () => SearchingText,
        _ => CountText, () => SearchFailedText);

    private ControlTelemetry Telemetry => _telemetry ??= new(Services, GetType());

    private string LabelText => Label ?? Localizer[TbStrings.CommandPaletteLabel];

    private string InputId => $"{Id}-input";

    private string ListboxId => $"{Id}-listbox";

    // Without a header there's no close button, so Escape and a press outside are the only ways to cancel it.
    private static readonly DialogOptions DialogSettings = new()
    {
        Position = DialogPosition.Top,
        ShowHeader = false,
        Size = DialogSize.Medium,
        DismissOnEscape = true,
        DismissOnBackdrop = true,
    };

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Shortcut is not null && !KeyShortcut.IsValid(Shortcut))
        {
            throw new InvalidOperationException($"{nameof(TbCommandPalette<TItem>)} can't read the shortcut "
                + $"\"{Shortcut}\": end it with one key, after any of Mod, Ctrl, Alt, Shift and Meta, as in "
                + "\"Mod+K\" or \"Ctrl+Shift+P\".");
        }

        if (Open != _openParameter)
        {
            _openParameter = Open;
            if (Open != _open)
            {
                SetOpen(Open);
            }
        }

        if (_open)
        {
            Find();
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        Telemetry.Rendered(TelemetryName);
        if (!firstRender)
        {
            return;
        }

        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/command-palette.js");
            await module.InvokeVoidAsync("keepEarlyKeys", _marker);
            _keepsEarlyKeys = true;
            StateHasChanged();
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the palette went with it.
        }
    }

    private string TextOf(TItem item) => ItemText?.Invoke(item) ?? item?.ToString() ?? "";

    private bool IsDisabled(TItem item) => ItemDisabled?.Invoke(item) == true;

    private async Task OnShortcutAsync()
    {
        SetOpen(!_open);
        StateHasChanged();
        await OpenChanged.InvokeAsync(_open);
    }

    private async Task OnDialogOpenChangedAsync(bool open)
    {
        if (!open && _open)
        {
            SetOpen(false);
            await OpenChanged.InvokeAsync(false);
        }
    }

    // Each opening starts from an empty search, and says nothing about the results until the user types.
    private void SetOpen(bool open)
    {
        _open = open;
        StopSearch();
        if (open)
        {
            _query = "";
            Runner.Clear();
            Runner.ForgetCount();
            Find();
            _announcedCount = _results.Count;
            // A palette that starts open opens once on the server and again once the page is interactive.
            if (RendererInfo.IsInteractive)
            {
                Telemetry.Used(TelemetryName, "open");
            }
        }
    }

    // The app's Items are filtered at once. With a Search, the earlier search's results stay until the new ones are in,
    // and the count is read out only then, so each pause in typing brings one count.
    private async Task SetQueryAsync(string? query)
    {
        _query = query ?? "";
        StopSearch();
        if (_open && Search is { } search && !string.IsNullOrWhiteSpace(_query))
        {
            _searching = true;
            _announcedCount = null;
            Find();
            await SearchAsync(search);
            return;
        }

        Runner.Clear();
        Runner.ForgetCount();
        Find();
        // Only a new count is spoken, so typing doesn't bring an announcement with every key.
        if (_results.Count != _announcedCount)
        {
            _announcedCount = _results.Count;
            Announcer.Polite(CountText);
        }
    }

    private void StopSearch()
    {
        _searching = false;
        _typing?.Cancel();
        Runner.Stop();
    }

    private async Task SearchAsync(Func<string, CancellationToken, Task<IEnumerable<TItem>>> search)
    {
        _typing?.Dispose();
        _typing = new CancellationTokenSource();
        var typing = _typing.Token;
        try
        {
            await Task.Delay(DebounceDelay, Time, typing);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        // The user can type or close the palette after the delay has passed but before this runs.
        if (typing.IsCancellationRequested)
        {
            return;
        }

        var text = _query;
        await Runner.RunAsync(text, minCharacters: 0, token => search(text, token), found => [.. found], remote: true,
            () => Telemetry.StartCall(TelemetryName, "search"), async exception =>
            {
                _searching = false;
                Find();
                Telemetry.Failed(TelemetryName, LabelText, "search", exception);
                await OnSearchFailed.InvokeAsync(exception);
            }, () =>
            {
                _searching = false;
                Find();
            });
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _typing?.Cancel();
        _typing?.Dispose();
        _runner?.Dispose();
    }

    private string CountText => _results.Count == 0 ? NoResultsText : string.Format(CultureInfo.CurrentCulture,
        Labels.Results ?? Localizer[TbStrings.CommandPaletteResults], _results.Count);

    private string NoResultsText => Labels.NoResults ?? Localizer[TbStrings.CommandPaletteNoResults];

    private string SearchingText => Labels.Searching ?? Localizer[TbStrings.AutocompleteSearching];

    private string SearchFailedText => Labels.SearchFailed ?? Localizer[TbStrings.CommandPaletteSearchFailed];

    // What the list says under its commands: that more are on their way or couldn't load, or that there are none.
    private string? StatusText => _searching ? SearchingText
        : Runner.Failed ? SearchFailedText
        : _results.Count == 0 ? NoResultsText
        : null;

    // With no search the commands keep their order. Otherwise the best matches come first, ties keeping their order,
    // and each group shows where its best match ranks. The results of the app's own search follow in the order given,
    // and join a group that already shows.
    private void Find()
    {
        var found = new List<Result>();
        var searching = !string.IsNullOrWhiteSpace(_query);
        foreach (var item in Items)
        {
            if (!searching)
            {
                found.Add(new(item, [], 0));
                continue;
            }

            var match = FuzzyMatch.Find(TextOf(item), _query);
            var keywords = ItemKeywords?.Invoke(item) is { } words ? FuzzyMatch.Find(string.Join(' ', words), _query)
                : null;
            if (match is null && keywords is null)
            {
                continue;
            }

            var score = Math.Max(match?.Score ?? int.MinValue, keywords is { } other ? other.Score / 2 : int.MinValue);
            found.Add(new(item, match?.Places ?? [], score));
        }

        var searched = Runner.Results.Select(item =>
            new Result(item, FuzzyMatch.Find(TextOf(item), _query)?.Places ?? [], 0, Searched: true));
        _groups = [.. found.OrderByDescending(result => result.Score).Concat(searched)
            .GroupBy(result => ItemGroup?.Invoke(result.Item)).Select(group => new Group(group.Key, [.. group]))];
        _results = [.. _groups.SelectMany(group => group.Results)];
        _choose.KeepOnly(_results.Select(result => result.Item));
    }

    // The palette closes first, so a dialog the command opens returns focus to where the user was, not to the closed
    // palette.
    private async Task ChooseAsync(TItem item, MouseEventArgs args)
    {
        if (!_open || IsDisabled(item))
        {
            return;
        }

        SetOpen(false);
        try
        {
            await OpenChanged.InvokeAsync(false);
            Telemetry.Used(TelemetryName, "choose", args.Detail > 0 ? "pointer" : "keyboard");
            await OnChoose.InvokeAsync(item);
            if (ItemHref?.Invoke(item) is { } href)
            {
                Navigation.NavigateTo(href);
            }
        }
        finally
        {
            _chosen++;
            StateHasChanged();
        }
    }

    private sealed record Result(TItem Item, int[] Places, int Score, bool Searched = false);

    private sealed record Group(string? Name, List<Result> Results);
}
