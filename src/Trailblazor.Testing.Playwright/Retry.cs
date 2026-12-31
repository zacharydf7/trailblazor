using System.Diagnostics;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

internal static class Retry
{
    // As long as Playwright's Expect retries unless told otherwise.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    // Reads until the value matches, or throws with the last value read once the wait is over. The control is waited
    // for first, within the same time, since a read of one that isn't there waits out the action's timeout, and a
    // count of a missing grid's rows is 0. A wait already started, such as a field's for its label, shares the time.
    public static Task UntilAsync<T>(ILocator control, Func<Task<T>> read, Func<T, bool> matches, string what,
        string expected, Func<T, string> show, Stopwatch? waited = null) => VersionHint.WaitAsync(control.Page,
        async () =>
    {
        waited ??= Stopwatch.StartNew();
        // Playwright reads a timeout of 0 as none, so at least a millisecond is left.
        await control.WaitForAsync(new()
        {
            State = WaitForSelectorState.Attached,
            Timeout = (float)Math.Max((Timeout - waited.Elapsed).TotalMilliseconds, 1),
        });
        while (true)
        {
            var value = await read();
            if (matches(value))
            {
                return;
            }

            if (waited.Elapsed >= Timeout)
            {
                throw new TimeoutException($"The wait for {what} to be {expected} timed out after "
                    + $"{Timeout.TotalSeconds} seconds; the last read was {show(value)}.");
            }

            await Task.Delay(Interval);
        }
    });

    public static string Quoted(IEnumerable<string> texts) =>
        texts.Any() ? string.Join(", ", texts.Select(text => $"\"{text}\"")) : "nothing";

    public static string Rows(IEnumerable<IEnumerable<string>> rows) =>
        rows.Any() ? string.Join(", ", rows.Select(row => $"[{Quoted(row)}]")) : "no rows";
}
