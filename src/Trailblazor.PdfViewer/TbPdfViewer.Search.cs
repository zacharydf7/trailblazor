using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.Virtualization;

namespace Trailblazor.PdfViewer;

// The find bar: its text and options, and the searches they start through the controller.
public partial class TbPdfViewer
{
    private static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(300);

    private TbTextField<string>? _searchField;
    private string _searchText = "";
    private bool _matchCase;
    private bool _wholeWord;
    private int _searching;
    // Null until the first parameters, so a bar that starts open doesn't take focus.
    private bool? _searchShown;
    private bool _focusSearch;

    // The side panel's tabs, by key.
    private const string PagesTab = "pages";
    private const string OutlineTab = "outline";
    private const string AttachmentsTab = "attachments";
    private const string LayersTab = "layers";
    private const string ResultsTab = "results";
    private string _sideTab = PagesTab;
    private TbVirtualList<PdfSearchMatch>? _matchList;
    // What the list of results shows: another search, query or count makes it a new list.
    private (int Search, string Query, int Total) _listedMatches;

    // The tab the user has open stays while they type another search, which ends the one before.
    private bool ResultsTabShows => ShowSearchResults
        && (ActiveController.SearchResult is not null || (ShowSearch && SearchOpen && _sideTab == ResultsTab));

    // A tab that's gone leaves the pages showing, until it's back.
    private string SideTab => (_sideTab == ResultsTab && !ResultsTabShows)
        || (_sideTab == AttachmentsTab && !AttachmentsTabShows)
        || (_sideTab == LayersTab && !LayersTabShows) ? PagesTab : _sideTab;

    private bool ResultsShow => SidePanelShows && SideTab == ResultsTab;

    private async Task ToggleResultsAsync(MouseEventArgs click)
    {
        var open = !ResultsShow;
        if (open)
        {
            Telemetry.Clicked(TelemetryName, click, "search_results");
            _sideTab = ResultsTab;
        }
        if (SidePanelOpen != open)
        {
            SidePanelOpen = open;
            await SidePanelOpenChanged.InvokeAsync(open);
        }
    }

    private async ValueTask<ItemsProviderResult<PdfSearchMatch>> ReadMatchesAsync(ItemsProviderRequest request)
    {
        var matches = await ActiveController.GetSearchMatchesAsync(request.StartIndex + 1, request.Count,
            request.CancellationToken);
        return new(matches, ActiveController.SearchResult?.Total ?? 0);
    }

    private bool CanSearch => ActiveController.IsDocumentOpen && !string.IsNullOrWhiteSpace(_searchText);

    // The search's result, while it's for the text in the field.
    private PdfSearchResult? BarResult =>
        _searching == 0 && ActiveController.SearchResult is { } result && result.Query == _searchText ? result : null;

    private string? SearchCount => BarResult switch
    {
        null => null,
        { Total: 0 } => Text(Labels.NoMatches, TbStrings.PdfViewerNoMatches),
        var result => string.Format(CultureInfo.CurrentCulture,
            Text(Labels.SearchResult, TbStrings.PdfViewerSearchResult), result.Index, result.Total),
    };

    // The app can open or close the bar through its parameters. A controller swapped in with them takes no commands
    // until they're sent, so the search is ended without it.
    private Task FollowSearchOpenAsync(IViewerBackend backend)
    {
        var shown = ShowSearch && SearchOpen;
        if (shown == _searchShown)
        {
            return Task.CompletedTask;
        }
        _focusSearch = shown && _searchShown is not null;
        _searchShown = shown;
        return !shown && HasSearch ? backend.ClearSearchAsync() : Task.CompletedTask;
    }

    private Task ToggleSearchAsync() => SearchOpen ? CloseSearchAsync() : OpenSearchAsync();

    // With the bar already open, its shortcut selects the text again, ready to be replaced.
    private async Task OpenSearchAsync()
    {
        _focusSearch = true;
        if (!SearchOpen)
        {
            _searchShown = SearchOpen = true;
            await SearchOpenChanged.InvokeAsync(true);
        }
    }

    // The app hears first: the search's end can render it, and it would open the bar again if it still thought it open.
    private async Task CloseSearchAsync()
    {
        _searchShown = SearchOpen = false;
        await SearchOpenChanged.InvokeAsync(false);
        await EndSearchAsync();
    }

    // Focus moves to the pages before the bar that holds it goes away, so it isn't lost.
    private async Task LeaveSearchAsync()
    {
        await _host.FocusAsync(preventScroll: true);
        await CloseSearchAsync();
    }

    private bool HasSearch => _searching > 0 || ActiveController.SearchResult is not null;

    private Task EndSearchAsync() => HasSearch ? ActiveController.ClearSearchAsync() : Task.CompletedTask;

    private Task SearchTextAsync(string? text)
    {
        _searchText = text ?? "";
        return string.IsNullOrWhiteSpace(_searchText) ? EndSearchAsync() : SearchAsync();
    }

    private Task ToggleMatchCaseAsync()
    {
        _matchCase = !_matchCase;
        return SearchAsync();
    }

    private Task ToggleWholeWordAsync()
    {
        _wholeWord = !_wholeWord;
        return SearchAsync();
    }

    private Task SearchAsync()
    {
        if (!CanSearch)
        {
            return Task.CompletedTask;
        }
        Telemetry.Used(TelemetryName, "search");
        return FindAsync();
    }

    // A new document or closing the bar ends the search, so text still in the bar is searched for again, as is text
    // typed while no document was open.
    private async Task SearchAgainAsync()
    {
        if (ShowSearch && SearchOpen && CanSearch)
        {
            var finding = FindAsync();
            StateHasChanged();
            await finding;
            StateHasChanged();
        }
    }

    private async Task FindAsync()
    {
        _searching++;
        try
        {
            await ActiveController.SearchAsync(_searchText,
                new PdfSearchOptions { CaseSensitive = _matchCase, WholeWord = _wholeWord });
        }
        finally
        {
            _searching--;
        }
    }

    // Enter right after typing sends the text first, and that search shows the first match, so there's nothing to step
    // to yet.
    private Task GoToMatchAsync(bool next)
    {
        if (_searching > 0)
        {
            return Task.CompletedTask;
        }
        if (BarResult is null)
        {
            return SearchAsync();
        }
        return next ? ActiveController.NextMatchAsync() : ActiveController.PreviousMatchAsync();
    }
}
