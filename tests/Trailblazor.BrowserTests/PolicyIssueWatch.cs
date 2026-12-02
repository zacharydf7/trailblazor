using System.Text.Json;
using Microsoft.Playwright;

namespace Trailblazor.BrowserTests;

/// <summary>Reports a page's Content Security Policy issues, which Chromium sends through its debugging protocol.</summary>
public static class PolicyIssueWatch
{
    // Chromium keeps a page's policy issues, including those from before the session attached, and sends them all on
    // Audits.enable; they outlast a reload and the document.open() that clears a dock panel's window. A popup that
    // closes before its session attaches has nothing to report.
    public static async Task WatchAsync(IBrowserContext context, IPage page, Action<JsonElement> onIssue)
    {
        try
        {
            var session = await context.NewCDPSessionAsync(page);
            session.Event("Audits.issueAdded").OnEvent += (_, issue) =>
            {
                if (issue is { } added && added.GetProperty("issue").GetProperty("code").GetString()
                    == "ContentSecurityPolicyIssue")
                {
                    onIssue(added);
                }
            };
            await session.SendAsync("Audits.enable");
        }
        catch (PlaywrightException) when (page.IsClosed)
        {
        }
    }
}
