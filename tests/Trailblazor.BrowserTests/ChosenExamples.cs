using Trailblazor.Docs.Examples;

namespace Trailblazor.BrowserTests;

// The examples a run opens: every one, or those TRAILBLAZOR_EXAMPLES names, so the tests that check each example can
// run for the few a change touched.
public static class ChosenExamples
{
    private static readonly string[]? Names = Choose(Environment.GetEnvironmentVariable("TRAILBLAZOR_EXAMPLES"));

    // A page of an example the list leaves out, in the test host or the docs site, is skipped.
    public static void SkipWhenLeftOut(Uri address)
    {
        var example = ExampleOf(address);
        Assert.SkipWhen(example is not null && Names is not null && !Names.Contains(example),
            $"TRAILBLAZOR_EXAMPLES leaves out {example}.");
    }

    internal static string[]? Choose(string? list)
    {
        if (string.IsNullOrWhiteSpace(list))
        {
            return null;
        }

        var names = list.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var unknown = names.Except(ExampleCatalog.All.Select(example => example.Name)).ToArray();
        return unknown.Length == 0 ? names : throw new InvalidOperationException(
            $"TRAILBLAZOR_EXAMPLES names {string.Join(", ", unknown)}, which the example catalog doesn't have.");
    }

    // The name after /examples/ in the test host, or after /components/ in the docs site.
    internal static string? ExampleOf(Uri address)
    {
        var segments = address.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var index = Array.FindIndex(segments, segment => segment is "examples" or "components");
        return index >= 0 && index + 1 < segments.Length ? segments[index + 1] : null;
    }
}
