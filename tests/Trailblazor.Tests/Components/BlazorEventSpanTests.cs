using System.Diagnostics;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests.Components;

// bUnit's renderer starts no event spans, so each test starts one as Blazor's renderer would, from a source of its own
// under Blazor's name, which other tests' listeners never hear.
public sealed class BlazorEventSpanTests : BunitContext
{
    private const string HandleEvent = "Microsoft.AspNetCore.Components.HandleEvent";

    private readonly ActivitySource _blazor = new("Microsoft.AspNetCore.Components");
    private readonly ActivitySource _other = new("App.Ui");
    private readonly ActivityListener _listener;

    public BlazorEventSpanTests()
    {
        _listener = new()
        {
            ShouldListenTo = source => source == _blazor || source == _other,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    [Fact]
    public void Button_ShouldTagBlazorsEventSpanWithItsNameAndComponent_WhenClicked()
    {
        this.AddTrailblazor();
        var cut = RenderButton(disabled: false);
        using var span = _blazor.StartActivity(HandleEvent)!;

        cut.Find("button").Click();

        Assert.Equal(("export-csv", "TbButton", null), (span.GetTagItem("trailblazor.telemetry_name"),
            span.GetTagItem("trailblazor.component"), span.GetTagItem("trailblazor.action")));
    }

    [Fact]
    public void Button_ShouldTagBlazorsEventSpanWithTheAction_WhenAUseHasOne()
    {
        this.AddTrailblazor();
        var cut = RenderButton(disabled: true);
        using var span = _blazor.StartActivity(HandleEvent)!;

        cut.Find("button").Click();

        Assert.Equal(("export-csv", "pressed_off"), (span.GetTagItem("trailblazor.telemetry_name"),
            span.GetTagItem("trailblazor.action")));
    }

    [Fact]
    public void Button_ShouldLeaveTheSpanUntagged_WhenItComesFromAnotherSource()
    {
        this.AddTrailblazor();
        var cut = RenderButton(disabled: false);
        using var span = _other.StartActivity(HandleEvent)!;

        cut.Find("button").Click();

        Assert.Empty(span.TagObjects);
    }

    [Fact]
    public void Button_ShouldLeaveBlazorsEventSpanUntagged_WhenTelemetryIsOff()
    {
        this.AddTrailblazor(options => options.Telemetry.Enabled = false);
        var cut = RenderButton(disabled: false);
        using var span = _blazor.StartActivity(HandleEvent)!;

        cut.Find("button").Click();

        Assert.Empty(span.TagObjects);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _listener.Dispose();
            _blazor.Dispose();
            _other.Dispose();
        }

        base.Dispose(disposing);
    }

    private IRenderedComponent<TbButton> RenderButton(bool disabled) =>
        Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "export-csv")
            .Add(button => button.Disabled, disabled).Add(button => button.DisabledReason, "Nothing to export yet.")
            .Add(button => button.ChildContent, (RenderFragment)(builder => builder.AddContent(0, "Export"))));
}
