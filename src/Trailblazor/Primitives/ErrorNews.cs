namespace Trailblazor;

// Reads out the error of a tab, accordion item or step as it appears or changes, since its mark takes no focus.
internal sealed class ErrorNews(IAnnouncer announcer)
{
    private bool _started;
    private string? _last;

    // An error that's there from the start isn't news.
    public void Follow(string? name, string? error)
    {
        if (_started && error != _last && !string.IsNullOrWhiteSpace(error))
        {
            announcer.Polite(string.IsNullOrWhiteSpace(name) ? error : $"{name}: {error}");
        }

        (_started, _last) = (true, error);
    }
}
