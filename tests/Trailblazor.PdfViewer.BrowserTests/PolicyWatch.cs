using System.Text.Json;
using Microsoft.Playwright;

namespace Trailblazor.PdfViewer.BrowserTests;

/// <summary>
/// TRAILBLAZOR_CSP=strict has the test host send a strict Content Security Policy, and in Chromium a test fails when
/// the viewer's scripts or pdf.js cause a violation on any of its pages. Chromium reports violations through its
/// debugging protocol, which the other browsers don't have.
/// </summary>
public sealed class PolicyWatch
{
    public static bool Strict { get; } = Environment.GetEnvironmentVariable("TRAILBLAZOR_CSP") == "strict";

    private readonly List<string> _violations = [];
    private readonly List<Task> _watches = [];

    /// <summary>Watches every page the context opens from now on.</summary>
    public void Watch(IBrowserContext context, string browser)
    {
        if (!Strict || browser != "chromium")
        {
            return;
        }
        context.Page += (_, page) =>
        {
            lock (_watches)
            {
                _watches.Add(WatchAsync(context, page));
            }
        };
    }

    /// <summary>Fails with every violation seen, once each page's watch has started or found its page closed.</summary>
    public async Task AssertNoneAsync()
    {
        Task[] watches;
        lock (_watches)
        {
            watches = [.. _watches];
        }
        await Task.WhenAll(watches);
        lock (_violations)
        {
            Assert.True(_violations.Count == 0, string.Join(Environment.NewLine, _violations.Distinct()));
        }
    }

    private Task WatchAsync(IBrowserContext context, IPage page) => PolicyIssueWatch.WatchAsync(context, page, added =>
    {
        if (ViewerViolation(added) is { } violation)
        {
            lock (_violations)
            {
                _violations.Add(violation);
            }
        }
    });

    /// <summary>A violation the viewer's files caused, pdf.js's among them, and not the test host's.</summary>
    private static string? ViewerViolation(JsonElement added)
    {
        var details = added.GetProperty("issue").GetProperty("details")
            .GetProperty("contentSecurityPolicyIssueDetails");
        var directive = details.GetProperty("violatedDirective").GetString();
        var blocked = details.TryGetProperty("blockedURL", out var url) ? url.GetString() : "inline";
        var source = details.TryGetProperty("sourceCodeLocation", out var at)
            ? at.GetProperty("url").GetString() : null;
        const string viewerFiles = "/_content/Trailblazor.PdfViewer/";
        return source?.Contains(viewerFiles, StringComparison.Ordinal) == true
            || blocked?.Contains(viewerFiles, StringComparison.Ordinal) == true
            ? $"{directive} blocked {blocked} at {source}"
            : null;
    }
}
