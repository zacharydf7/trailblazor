using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

// Moves the test clock that MapTrailblazorTestClock, in Trailblazor.Testing.Server, maps in the app the page opened.
internal static class ServerClock
{
    public const string Path = "/_trailblazor/test-clock";

    public static async Task<DateTimeOffset> PostAsync(IPage page, string path, string action, string name,
        string value)
    {
        if (!Uri.TryCreate(page.Url, UriKind.Absolute, out var opened) || opened.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException("Open the app on the page before moving its clock, since the request "
                + $"goes to the page's address. The page is at {page.Url}.");
        }

        var address = new Uri(opened, $"{path.TrimEnd('/')}/{action}?{name}={Uri.EscapeDataString(value)}");
        // A redirect, such as to a sign-in page, is an answer from something other than the clock.
        await using var response = await page.APIRequest.PostAsync(address.ToString(), new() { MaxRedirects = 0 });
        var text = await response.TextAsync();
        // An app's fallback page answers any address with 200 and HTML.
        return response.Ok && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind,
            out var now) ? now : throw new InvalidOperationException($"The test clock at "
            + $"{address.GetLeftPart(UriPartial.Path)} answered {response.Status} {text}. Call AddTrailblazorTestClock "
            + "and MapTrailblazorTestClock from Trailblazor.Testing.Server in the app, and pass the same path here "
            + "when the app maps the clock somewhere other than the default.");
    }
}
