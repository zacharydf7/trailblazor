using System.Reflection;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

// When a wait fails, says so if the page runs another version of Trailblazor than these helpers, since they may then
// look for parts and marks the page doesn't have. TbRoot's announcer holds the page's version.
internal static class VersionHint
{
    private const string PageVersion = """
        () => {
            const root = [...document.querySelectorAll('[data-part=announcer]')].find(host => !host.closest('dialog'));
            return root ? root.dataset.tbVersion ?? '' : null;
        }
        """;

    private static readonly string Kit = typeof(VersionHint).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    public static async Task WaitAsync(IPage page, Func<Task> wait)
    {
        try
        {
            await wait();
        }
        catch (Exception error) when (error is TimeoutException or PlaywrightException)
        {
            // A wait inside another has said it already.
            if (await DifferenceAsync(page) is not { } difference
                || error.Message.EndsWith(difference, StringComparison.Ordinal))
            {
                throw;
            }

            var message = error.Message + difference;
            throw error is TimeoutException ? new TimeoutException(message, error)
                : new PlaywrightException(message, error);
        }
    }

    private static async Task<string?> DifferenceAsync(IPage page)
    {
        foreach (var frame in page.Frames)
        {
            string? version;
            try
            {
                // A page that is loading has nothing to read yet, and the failure shouldn't wait for it.
                version = await frame.EvaluateAsync<string?>(PageVersion).WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch (Exception error) when (error is TimeoutException or PlaywrightException)
            {
                continue;
            }

            if (version is not null && version != Kit)
            {
                var runs = version == "" ? "an older Trailblazor" : $"Trailblazor {version}";
                return $" The page runs {runs}, and this test uses Trailblazor.Testing.Playwright {Kit}, which may "
                    + "look for parts that version doesn't have. Use the same version of both.";
            }
        }

        return null;
    }
}
