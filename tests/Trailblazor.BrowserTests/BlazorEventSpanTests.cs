using System.Diagnostics;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Blazor starts its spans only while something listens to its source, and the host runs in the test's process.
public sealed class BlazorSourceListener : IDisposable
{
    private readonly ActivityListener _listener = new()
    {
        ShouldListenTo = source => source.Name == "Microsoft.AspNetCore.Components",
        Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
    };

    public BlazorSourceListener() => ActivitySource.AddActivityListener(_listener);

    public void Dispose() => _listener.Dispose();
}

// Only a real circuit makes Blazor start its span for an event, so this checks on the server what the bUnit tests
// stand in for: the app's handler runs inside Blazor's span, and the button has tagged it by then.
public sealed class BlazorEventSpanTests(BrowserFixture fixture) : BrowserTest(fixture),
    IClassFixture<BlazorSourceListener>
{
    protected override bool NeedsTheServer => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Button_ShouldTagBlazorsEventSpan_WhenItsHandlerRunsOnTheServer(string browser)
    {
        var page = await OpenAsync(browser, "/blazor-event-span");

        await page.Tb().Button("Export").ClickAsync();

        await Expect(page.GetByLabel("Span")).ToHaveTextAsync(
            "Microsoft.AspNetCore.Components Microsoft.AspNetCore.Components.HandleEvent export-csv TbButton");
    }
}
