using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace Trailblazor.BrowserTests;

// Hears the Trailblazor meter of the host, which runs in the test's process, as an app's OpenTelemetry setup would.
public sealed class TrailblazorMeterListener : IDisposable
{
    private readonly MeterListener _listener = new();
    private readonly ConcurrentQueue<(string Instrument, Dictionary<string, object?> Tags)> _counted = new();

    public TrailblazorMeterListener()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == "Trailblazor")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
            _counted.Enqueue((instrument.Name, tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value))));
        _listener.Start();
    }

    // The value of a tag on each count of an instrument under a telemetry name, in the order they were counted.
    public List<object?> Read(string instrument, string telemetryName, string tag) =>
    [
        .. _counted.Where(count => count.Instrument == instrument
                && Equals(count.Tags.GetValueOrDefault("trailblazor.telemetry_name"), telemetryName))
            .Select(count => count.Tags.GetValueOrDefault(tag)),
    ];

    public void Clear() => _counted.Clear();

    public void Dispose() => _listener.Dispose();
}

// Only the host's static page makes a real form post, which the server counts as an interactive form's submit.
public sealed class StaticFormTelemetryTests(BrowserFixture fixture, TrailblazorMeterListener meter)
    : BrowserTest(fixture), IClassFixture<TrailblazorMeterListener>
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Form_ShouldCountEachPostAndItsInvalidFields_WhenPostedFromAStaticPage(string browser)
    {
        // A class's tests run one at a time, so the counts heard are this test's.
        meter.Clear();
        var name = "static-sign-up";
        var page = await OpenStaticAsync(browser, "/static-form-telemetry");
        var signUp = page.GetByRole(AriaRole.Button, new() { Name = "Sign up" });

        await signUp.ClickAsync();
        await Expect(page.GetByLabel("Ranger")).ToHaveAttributeAsync("aria-invalid", "true");
        await page.GetByLabel("Email").FillAsync("robin@example.com");
        await page.GetByLabel("Ranger").FillAsync("Robin");
        await signUp.ClickAsync();
        await Expect(page.GetByTestId("saved")).ToHaveTextAsync("saved");

        Assert.Equal(["invalid", "valid"], meter.Read("trailblazor.form.submitted", name, "trailblazor.outcome"));
        Assert.Equal(["TbTextField"],
            meter.Read("trailblazor.field.invalid", $"{name}-email", "trailblazor.component"));
        Assert.Equal(["TbTextField"],
            meter.Read("trailblazor.field.invalid", $"{name}-ranger", "trailblazor.component"));
        // Nothing runs after a static page is sent, so nothing on it counts as shown.
        Assert.Empty(meter.Read("trailblazor.control.shown", name, "trailblazor.component"));
    }
}
