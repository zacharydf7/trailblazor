using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// The suggestions for the mention being typed, which the mention input and the rich text editor both list. The script
// numbers each query, and the suggestions carry the number of the query they answer, so only the latest can be chosen.
// The host gives the words it says, and renders when changed is called.
internal sealed class MentionSuggestions(TimeProvider time, Action<string> announce, Func<string> searchingText,
    Func<int, string> countText, Func<string> failedText, Action changed) : IDisposable
{
    private readonly SearchRunner<MentionItem> _runner = new(time, announce, searchingText, countText, failedText,
        slowed: changed);
    private readonly Action _changed = changed;
    private int _asked;

    public string Trigger { get; private set; } = "";

    public int ResultsFor { get; private set; }

    // The number of the query whose search is slow, which opens the list to say so.
    public int? SearchingFor => _runner.Slow ? _asked : null;

    // What the list shows while it has no suggestions: that a slow search runs, or that it failed.
    public string? Status => _runner.Results.Count == 0 ? _runner.Status : null;

    // Finds the suggestions for a query, or clears them for none. Only a remote search can be slow. failed hears a
    // search's own failure once the list shows it.
    public Task FindAsync(MentionQuery? query, int number,
        Func<MentionQuery, CancellationToken, Task<IEnumerable<MentionItem>>> find, int most, bool remote,
        Func<TelemetryCall?> startCall, Func<Exception, Task> failed)
    {
        if (query is null)
        {
            Clear(number);
            return Task.CompletedTask;
        }

        _asked = number;
        return _runner.RunAsync(query.Text, 0, token => find(query, token), found => [.. found.Take(most)], remote,
            startCall, exception =>
            {
                ResultsFor = number;
                _changed();
                return failed(exception);
            }, () =>
            {
                (Trigger, ResultsFor) = (query.Trigger, number);
                _changed();
            });
    }

    // How long the script waits for typing to pause before it asks for a remote search, in milliseconds.
    public static string Delay(TimeSpan delay) => delay.TotalMilliseconds.ToString(CultureInfo.InvariantCulture);

    public static IEnumerable<MentionItem> Matching(IEnumerable<MentionItem>? items, MentionQuery query) =>
        items?.Where(item => TextFold.Contains(item.Text, query.Text)) ?? [];

    // The item at an index of the suggestions that answer the query numbered, or null when newer ones replaced them.
    public MentionItem? At(int index, int resultsFor) =>
        resultsFor == ResultsFor && index >= 0 && index < _runner.Results.Count ? _runner.Results[index] : null;

    // Stops a search still running too, so it can't bring suggestions back.
    public void Clear(int number)
    {
        _runner.Stop();
        _runner.Clear();
        _runner.ForgetCount();
        ResultsFor = number;
        _changed();
    }

    public void Dispose() => _runner.Dispose();

    // The suggestions as a list box's options. An item's text is its accessible name and its description goes in
    // aria-describedby, so the name matches the text inserted. The rich text editor's script needs each item's id.
    public RenderFragment Options(string listboxId, RenderFragment<MentionItem>? template, bool withIds) => builder =>
    {
        // A list box may hold only options, and the status isn't one, so it's hidden from screen readers and describes
        // the list box instead.
        if (Status is { } status)
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "id", $"{listboxId}-status");
            builder.AddAttribute(2, "aria-hidden", "true");
            builder.AddAttribute(3, "data-part", "status");
            builder.AddAttribute(4, "class", "tb-select__status");
            builder.AddContent(5, status);
            builder.CloseElement();
        }

        for (var index = 0; index < _runner.Results.Count; index++)
        {
            var item = _runner.Results[index];
            var id = $"{listboxId}-{index}";
            var described = template is null && item.Description is not null;
            builder.OpenElement(6, "div");
            builder.AddAttribute(7, "id", id);
            builder.AddAttribute(8, "role", "option");
            builder.AddAttribute(9, "aria-selected", "false");
            builder.AddAttribute(10, "data-part", "option");
            builder.AddAttribute(11, "data-insert", Trigger + item.Text);
            builder.AddAttribute(12, "data-mention-id", withIds ? item.Id : null);
            builder.AddAttribute(13, "data-text", template is null ? null : item.Text);
            builder.AddAttribute(14, "class", "tb-select__option");
            builder.AddAttribute(15, "aria-label", template is null ? item.Text : null);
            builder.AddAttribute(16, "aria-describedby", described ? $"{id}-description" : null);
            if (template is not null)
            {
                builder.AddContent(17, template(item));
            }
            else
            {
                builder.OpenElement(18, "span");
                builder.AddAttribute(19, "class", "tb-mention-input__text");
                builder.AddContent(20, item.Text);
                builder.CloseElement();
                if (item.Description is not null)
                {
                    builder.OpenElement(21, "span");
                    builder.AddAttribute(22, "id", $"{id}-description");
                    builder.AddAttribute(23, "data-part", "description");
                    builder.AddAttribute(24, "class", "tb-mention-input__description");
                    builder.AddContent(25, item.Description);
                    builder.CloseElement();
                }
            }

            builder.CloseElement();
        }
    };
}
