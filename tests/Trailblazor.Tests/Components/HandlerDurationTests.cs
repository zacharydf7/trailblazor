using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// The app's click handlers are timed and their throws counted, so a slow or failing feature shows by its name.
public sealed class HandlerDurationTests : BunitContext
{
    private readonly FakeTimeProvider _time = new();
    private readonly TelemetryRecorder _telemetry;

    public HandlerDurationTests()
    {
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor();
        JSInterop.Mode = JSRuntimeMode.Loose;
        _telemetry = this.CollectTelemetry();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Button_ShouldRecordHowLongItsHandlerTook_WhenClicked(bool busyWhileRunning)
    {
        var cut = RenderButton(EventCallback.Factory.Create<MouseEventArgs>(this,
            () => _time.Advance(TimeSpan.FromSeconds(8))), busyWhileRunning);

        cut.Find("button").Click();

        var handler = Assert.Single(_telemetry.Handlers("export-csv"));
        Assert.Equal(("click", "TbButton", 8.0, null), (handler.Action, handler.Component, handler.Value,
            handler.ErrorType));
        Assert.Empty(_telemetry.Failed("export-csv"));
    }

    [Fact]
    public async Task Button_ShouldCountTheFailureAndRethrow_WhenItsHandlerThrows()
    {
        var cut = RenderButton(EventCallback.Factory.Create<MouseEventArgs>(this, () =>
        {
            _time.Advance(TimeSpan.FromSeconds(2));
            throw new TimeoutException("The export of /srv/secret timed out");
        }));

        await Assert.ThrowsAsync<TimeoutException>(() => cut.Find("button").ClickAsync(new()));

        var failure = Assert.Single(_telemetry.Failed("export-csv"));
        Assert.Equal(("click", "TbButton", "System.TimeoutException"), (failure.Action, failure.Component,
            failure.ErrorType));
        var handler = Assert.Single(_telemetry.Handlers("export-csv"));
        Assert.Equal((2.0, "System.TimeoutException"), (handler.Value, handler.ErrorType));
        Assert.DoesNotContain(failure.Tags.Values, value => value?.ToString()?.Contains("secret") == true);
    }

    [Fact]
    public async Task Button_ShouldTimeTheHandlerButNotCountAFailure_WhenItIsCanceled()
    {
        var cut = RenderButton(EventCallback.Factory.Create<MouseEventArgs>(this, () =>
        {
            _time.Advance(TimeSpan.FromSeconds(100));
            throw new TaskCanceledException();
        }));

        await Record.ExceptionAsync(() => cut.Find("button").ClickAsync(new()));

        var handler = Assert.Single(_telemetry.Handlers("export-csv"));
        Assert.Equal((100.0, "System.Threading.Tasks.TaskCanceledException"), (handler.Value, handler.ErrorType));
        Assert.Empty(_telemetry.Failed("export-csv"));
    }

    [Fact]
    public void Button_ShouldRecordNoHandlerTime_WhenItHasNoOnClick()
    {
        var cut = RenderButton(default);

        cut.Find("button").Click();

        Assert.Single(_telemetry.Used("export-csv"));
        Assert.Empty(_telemetry.Handlers("export-csv"));
    }

    [Fact]
    public void MenuItem_ShouldRecordHowLongItsHandlerTook_WhenChosen()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.Add(menuItem => menuItem.TelemetryName, "archive-trail")
                .Add(menuItem => menuItem.OnClick, () => _time.Advance(TimeSpan.FromMilliseconds(300)))
                .AddChildContent("Archive")));

        cut.Find("[role=menuitem]").Click();

        var handler = Assert.Single(_telemetry.Handlers("archive-trail"));
        Assert.Equal(("click", "TbMenuItem", 0.3), (handler.Action, handler.Component, handler.Value));
    }

    protected override void Dispose(bool disposing)
    {
        _telemetry.Dispose();
        base.Dispose(disposing);
    }

    private IRenderedComponent<TbButton> RenderButton(EventCallback<MouseEventArgs> onClick,
        bool busyWhileRunning = true) =>
        Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "export-csv")
            .Add(button => button.OnClick, onClick).Add(button => button.BusyWhileRunning, busyWhileRunning)
            .Add(button => button.ChildContent, (RenderFragment)(builder => builder.AddContent(0, "Export"))));
}
