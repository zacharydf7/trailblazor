namespace Trailblazor;

// Runs the searches of a field that finds its options as the user types, as the autocomplete and the multi select do:
// each search cancels the one before, and the runner keeps the results and whether a search runs, ended or failed.
// The field gives the words it says and does the rest with the results. A field that searches on every key can have
// its no-results words, which may include the typed text, said only once until something matches.
internal sealed class SearchRunner<TItem>(TimeProvider time, Action<string> announce, Func<string> searchingText,
    Func<int, string> countText, Func<string> failedText, Func<bool>? saysNoneOnce = null) : IDisposable
{
    private static readonly TimeSpan SearchingAnnouncementDelay = TimeSpan.FromMilliseconds(500);

    private CancellationTokenSource? _search;
    private string? _lastSaid;
    private bool _lastSaidNone;

    public List<TItem> Results { get; private set; } = [];

    public bool Searching { get; private set; }

    public bool Searched { get; private set; }

    public bool Failed { get; private set; }

    // The text the shown results answer, so a test or script can tell they're for what was typed.
    public string? ResultsFor { get; private set; }

    // Finds the results for the text with find, which keep turns into the list to show. Text shorter than
    // minCharacters clears the results without searching. A search the user moved on from ends quietly, even when it
    // reports the cancel its own way; one that fails clears the results, says so and hands the failure to failed.
    // A remote search still running after half a second says so too. startCall times a search that runs, and shown
    // runs once the results are in, before their count is said.
    public async Task RunAsync(string text, int minCharacters, Func<CancellationToken, Task<IEnumerable<TItem>>> find,
        Func<IEnumerable<TItem>, List<TItem>> keep, bool remote, Func<TelemetryCall?> startCall,
        Func<Exception, Task> failed, Action? shown = null)
    {
        _search?.Cancel();
        _search?.Dispose();
        _search = new CancellationTokenSource();
        var token = _search.Token;
        Failed = false;
        if (text.Length < minCharacters)
        {
            Results = [];
            Searched = Searching = false;
            ResultsFor = text;
            return;
        }

        Searching = true;
        var call = startCall();
        if (remote)
        {
            _ = AnnounceSearchingAsync(token);
        }

        try
        {
            var found = await find(token);
            token.ThrowIfCancellationRequested();
            Results = keep(found);
            call?.Finish("succeeded", Results.Count);
            Searching = false;
            Searched = true;
            ResultsFor = text;
            shown?.Invoke();
            // Only new words are spoken, so typing doesn't bring the same announcement with every key.
            var said = countText(Results.Count);
            var none = Results.Count == 0 && saysNoneOnce?.Invoke() == true;
            if (said != _lastSaid && !(none && _lastSaid is not null && _lastSaidNone))
            {
                _lastSaidNone = none;
                _lastSaid = said;
                announce(said);
            }
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            call?.Finish("canceled");
        }
        catch (Exception exception)
        {
            call?.Finish("failed", failure: exception);
            Results = [];
            Searching = Searched = false;
            Failed = true;
            ResultsFor = text;
            _lastSaid = null;
            announce(failedText());
            await failed(exception);
        }
    }

    // A search the user has moved on from, by choosing, leaving or clearing, is dropped.
    public void Stop()
    {
        _search?.Cancel();
        Searching = Failed = false;
        ResultsFor = null;
    }

    public void Clear()
    {
        Results = [];
        Searched = false;
    }

    // Once the list closes, the next count is said even if unchanged.
    public void ForgetCount() => _lastSaid = null;

    // A fast search stays quiet; one still running after the delay announces itself, since aria-busy on the list isn't
    // read out. Its count is then said even if unchanged, so the last thing heard isn't "Searching…".
    private async Task AnnounceSearchingAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(SearchingAnnouncementDelay, time, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (Searching)
        {
            _lastSaid = null;
            announce(searchingText());
        }
    }

    public void Dispose()
    {
        _search?.Cancel();
        _search?.Dispose();
    }
}
