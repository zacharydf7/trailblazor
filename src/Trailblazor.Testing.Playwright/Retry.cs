using System.Diagnostics;

namespace Trailblazor.Testing.Playwright;

internal static class Retry
{
    // As long as Playwright's Expect retries unless told otherwise.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    // Reads until the value matches, or throws with the last value read once the wait is over.
    public static async Task UntilAsync<T>(Func<Task<T>> read, Func<T, bool> matches, string what, string expected,
        Func<T, string> show)
    {
        var waited = Stopwatch.StartNew();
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
    }

    public static string Quoted(IEnumerable<string> texts) =>
        texts.Any() ? string.Join(", ", texts.Select(text => $"\"{text}\"")) : "nothing";

    public static string Rows(IEnumerable<IEnumerable<string>> rows) =>
        rows.Any() ? string.Join(", ", rows.Select(row => $"[{Quoted(row)}]")) : "no rows";
}
