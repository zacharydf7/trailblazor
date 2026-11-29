using Bunit.Extensions.WaitForHelpers;

namespace Trailblazor.Testing;

internal static class Retry
{
    // Reads again after each render until the value matches, or throws with the last value read once bUnit's wait is
    // over. The first read is made outside the wait, so a component that isn't there fails with its own message.
    public static async Task UntilAsync<T>(ScriptCalls scripts, Func<T> read, Func<T, bool> matches, string what,
        string expected, Func<T, string> show)
    {
        if (matches(read()))
        {
            return;
        }

        try
        {
            await scripts.WaitForAsync(() => matches(read()));
        }
        catch (WaitForFailedException)
        {
            throw new TimeoutException(
                $"The wait for {what} to be {expected} timed out; the last read was {show(read())}.");
        }
    }

    public static string Quoted(IEnumerable<string> texts) =>
        texts.Any() ? string.Join(", ", texts.Select(text => $"\"{text}\"")) : "nothing";

    public static string Rows(IEnumerable<IEnumerable<string>> rows) =>
        rows.Any() ? string.Join(", ", rows.Select(row => $"[{Quoted(row)}]")) : "no rows";
}
