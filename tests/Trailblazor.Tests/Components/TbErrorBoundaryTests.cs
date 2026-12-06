using System.Diagnostics.Metrics;
using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbErrorBoundaryTests : BunitContext
{
    private int _reads;

    public TbErrorBoundaryTests() => this.AddTrailblazor();

    // A report whose first reads fail, as a part whose service is down would.
    private IRenderedComponent<TbErrorBoundary> RenderBoundary(int failingReads = int.MaxValue,
        Action<ComponentParameterCollectionBuilder<TbErrorBoundary>>? parameters = null) =>
        Render<TbErrorBoundary>(builder =>
        {
            builder.AddChildContent<Report>(report => report.Add(part => part.Read, () => ++_reads <= failingReads
                ? throw new HttpRequestException("The trail service didn't answer.") : "Pine Hollow loop is dry."));
            parameters?.Invoke(builder);
        });

    [Fact]
    public void Render_ShouldShowTheChildContent_WhenNothingThrows()
    {
        var cut = RenderBoundary(failingReads: 0);

        Assert.Equal("<p>Pine Hollow loop is dry.</p>", cut.Markup.Trim());
    }

    [Fact]
    public void Render_ShouldShowTheMessageAndRetryInADangerAlert_WhenAComponentInsideThrows()
    {
        var cut = RenderBoundary();

        var alert = cut.Find(".tb-error-boundary");
        Assert.Equal("alert", alert.GetAttribute("role"));
        Assert.Contains("tb-alert--danger", alert.ClassList);
        Assert.Equal("Something went wrong.", cut.Tb().ErrorBoundary().Message);
        Assert.Equal("Retry", cut.Find("[data-part=retry]").TextContent.Trim());
        Assert.Empty(cut.FindAll("p"));
    }

    [Fact]
    public void Render_ShouldShowTheMessage_WhenAnEventHandlerInsideThrows()
    {
        var cut = Render<TbErrorBoundary>(parameters => parameters.AddChildContent<TbButton>(button => button
            .Add(part => part.OnClick, () => throw new InvalidOperationException("The save failed."))
            .AddChildContent("Save")));

        cut.Find("button").Click();

        Assert.Equal("Something went wrong.", cut.Tb().ErrorBoundary().Message);
    }

    [Fact]
    public void Render_ShouldShowTheMessage_WhenItsOwnChildContentThrows()
    {
        var cut = Render<TbErrorBoundary>(parameters => parameters.Add(boundary => boundary.ChildContent,
            (RenderFragment)(_ => throw new InvalidOperationException("The markup failed."))));

        Assert.Equal("Something went wrong.", cut.Tb().ErrorBoundary().Message);
    }

    [Fact]
    public void Render_ShouldShowTheAppsWords_WhenTheAppIsInAnotherLanguage()
    {
        Services.AddTrailblazorLocalization();
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");

        var cut = RenderBoundary();

        Assert.Equal("Etwas ist schiefgelaufen.", cut.Tb().ErrorBoundary().Message);
        Assert.Equal("Erneut versuchen", cut.Find("[data-part=retry]").TextContent.Trim());
    }

    [Fact]
    public void Labels_ShouldReplaceTheWords_WhenGiven()
    {
        var cut = RenderBoundary(parameters: parameters => parameters.Add(boundary => boundary.Labels,
            new ErrorBoundaryLabels { Message = "The trail report couldn't be shown.", Retry = "Try again" }));

        Assert.Equal("The trail report couldn't be shown.", cut.Tb().ErrorBoundary().Message);
        Assert.Equal("Try again", cut.Find("[data-part=retry]").TextContent.Trim());
    }

    [Fact]
    public void ShowRetry_ShouldLeaveRetryOut_WhenFalse()
    {
        var cut = RenderBoundary(parameters: parameters => parameters.Add(boundary => boundary.ShowRetry, false));

        Assert.Equal("Something went wrong.", cut.Tb().ErrorBoundary().Message);
        Assert.Empty(cut.FindAll("[data-part=actions]"));
    }

    [Fact]
    public void Render_ShouldOfferNoRetry_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderBoundary();

        Assert.Equal("Something went wrong.", cut.Tb().ErrorBoundary().Message);
        Assert.Empty(cut.FindAll("button"));
    }

    [Fact]
    public void ErrorContent_ShouldTakeTheMessagesPlace_WhenGiven()
    {
        var cut = RenderBoundary(parameters: parameters => parameters.Add(boundary => boundary.ErrorContent,
            failure => $"<p class=\"failure\">{failure.GetType().Name}</p>"));

        Assert.Equal("HttpRequestException", cut.Find(".failure").TextContent);
        Assert.Empty(cut.FindAll(".tb-error-boundary"));
    }

    [Fact]
    public async Task Retry_ShouldRenderTheContentAgain_WhenPressed()
    {
        var cut = RenderBoundary(failingReads: 1);

        await cut.Tb().ErrorBoundary().RetryAsync();

        Assert.Equal("Pine Hollow loop is dry.", cut.Find("p").TextContent);
        Assert.Empty(cut.FindAll(".tb-error-boundary"));
    }

    [Fact]
    public async Task Retry_ShouldShowTheMessageAgain_WhenTheContentThrowsAgain()
    {
        var cut = RenderBoundary();

        await cut.Tb().ErrorBoundary().RetryAsync();

        Assert.Equal(2, _reads);
        Assert.Equal("Something went wrong.", cut.Tb().ErrorBoundary().Message);
    }

    [Fact]
    public async Task OnRecovered_ShouldBeRaisedOnceTheContentShowsAgain_WhenRetryIsPressed()
    {
        var shown = new List<bool>();
        IRenderedComponent<TbErrorBoundary>? cut = null;
        cut = RenderBoundary(failingReads: 1, parameters => parameters.Add(boundary => boundary.OnRecovered,
            () => shown.Add(cut!.FindAll("p").Count == 1)));

        await cut.Tb().ErrorBoundary().RetryAsync();
        cut.Render();

        Assert.Equal([true], shown);
    }

    [Fact]
    public async Task OnRecovered_ShouldBeRaisedOnceTheContentShowsAgain_WhenTheAppCallsRecover()
    {
        var shown = new List<bool>();
        IRenderedComponent<TbErrorBoundary>? cut = null;
        cut = RenderBoundary(failingReads: 1, parameters => parameters.Add(boundary => boundary.OnRecovered,
            () => shown.Add(cut!.FindAll("p").Count == 1)));

        await cut.InvokeAsync(cut.Instance.Recover);

        Assert.Equal([true], shown);
    }

    [Fact]
    public void OnRecovered_ShouldNotBeRaised_WhenTheContentRendersWithoutAnError()
    {
        var raised = 0;
        var cut = RenderBoundary(failingReads: 0, parameters => parameters.Add(boundary => boundary.OnRecovered,
            () => raised++));

        cut.Render(parameters => parameters.Add(boundary => boundary.Class, "report"));

        Assert.Equal(0, raised);
    }

    [Fact]
    public async Task OnRecovered_ShouldNotBeRaised_WhenTheContentThrowsAgain()
    {
        var raised = 0;
        var cut = RenderBoundary(parameters: parameters => parameters.Add(boundary => boundary.OnRecovered,
            () => raised++));

        await cut.Tb().ErrorBoundary().RetryAsync();
        await cut.InvokeAsync(cut.Instance.Recover);

        Assert.Equal(0, raised);
        Assert.Equal("Something went wrong.", cut.Tb().ErrorBoundary().Message);
    }

    [Fact]
    public async Task Retry_ShouldStartTheErrorCountOver_WhenPressed()
    {
        // With a maximum of 2, a second error before a Retry would go past the boundary.
        var cut = RenderBoundary(parameters: parameters => parameters.Add(boundary => boundary.MaximumErrorCount, 2));

        await cut.Tb().ErrorBoundary().RetryAsync();
        await cut.Tb().ErrorBoundary().RetryAsync();

        Assert.Equal(3, _reads);
        Assert.Equal("Something went wrong.", cut.Tb().ErrorBoundary().Message);
    }

    [Fact]
    public void Render_ShouldLogTheException_WhenAComponentInsideThrows()
    {
        var logger = new RecordingLogger();
        Services.AddSingleton<IErrorBoundaryLogger>(logger);

        RenderBoundary();

        Assert.IsType<HttpRequestException>(Assert.Single(logger.Logged));
    }

    [Fact]
    public void Render_ShouldPutClassStyleAndAttributesOnTheMessage_WhenGiven()
    {
        var cut = RenderBoundary(parameters: parameters => parameters.Add(boundary => boundary.Class, "report-failed")
            .Add(boundary => boundary.Style, "margin: 1rem").AddUnmatched("id", "report-error"));

        var alert = cut.Find(".tb-error-boundary");
        Assert.Contains("report-failed", alert.ClassList);
        Assert.Equal("margin: 1rem", alert.GetAttribute("style"));
        Assert.Equal("report-error", alert.Id);
    }

    [Fact]
    public async Task Telemetry_ShouldCountTheBoundaryItsErrorsAndRetries_WhenNamed()
    {
        var meters = Services.GetRequiredService<IMeterFactory>();
        using var shown = new MetricCollector<long>(meters, "Trailblazor", "trailblazor.control.shown");
        using var failed = new MetricCollector<long>(meters, "Trailblazor", "trailblazor.control.failed");
        using var used = new MetricCollector<long>(meters, "Trailblazor", "trailblazor.control.used");
        var cut = RenderBoundary(failingReads: 1,
            parameters => parameters.Add(boundary => boundary.TelemetryName, "trail-report"));

        await cut.Tb().ErrorBoundary().RetryAsync();

        Assert.Equal("trail-report",
            Assert.Single(shown.GetMeasurementSnapshot()).Tags["trailblazor.telemetry_name"]);
        var failure = Assert.Single(failed.GetMeasurementSnapshot());
        Assert.Equal("render", failure.Tags["trailblazor.action"]);
        Assert.Equal(typeof(HttpRequestException).FullName, failure.Tags["error.type"]);
        Assert.Equal("retry", Assert.Single(used.GetMeasurementSnapshot()).Tags["trailblazor.action"]);
    }

    private sealed class Report : ComponentBase
    {
        [Parameter]
        public Func<string> Read { get; set; } = default!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "p");
            builder.AddContent(1, Read());
            builder.CloseElement();
        }
    }

    private sealed class RecordingLogger : IErrorBoundaryLogger
    {
        public List<Exception> Logged { get; } = [];

        public ValueTask LogErrorAsync(Exception exception)
        {
            Logged.Add(exception);
            return ValueTask.CompletedTask;
        }
    }
}
