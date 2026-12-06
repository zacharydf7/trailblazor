using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Trailblazor.Tests;

public class TelemetryRecorderTests : BunitContext
{
    private sealed class CustomerTags : ITelemetryTags
    {
        public IEnumerable<KeyValuePair<string, object?>> Tags => [new("customer", "acme")];
    }

    [Fact]
    public async Task ShownAndUsed_ShouldHoldTheButtonShownOnceAndEachClickWithTheAppsTags_WhenItHasATelemetryName()
    {
        Services.AddScoped<ITelemetryTags, CustomerTags>();
        this.AddTrailblazor();
        using var telemetry = this.CollectTelemetry();
        var cut = Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "export-csv")
            .AddChildContent("Export"));

        await cut.Tb().Button("Export").ClickAsync();
        await cut.Tb().Button("Export").ClickAsync();

        var shown = Assert.Single(telemetry.Shown("export-csv"));
        Assert.Equal(("TbButton", 1.0, "acme"), (shown.Component, shown.Value, shown.Tags["customer"]));
        Assert.Equal(2, telemetry.Used("export-csv").Count);
        Assert.Empty(telemetry.Used("export-pdf"));
    }

    [Fact]
    public async Task Used_ShouldHoldOnlyTheUsesWithThatAction_WhenGivenAnAction()
    {
        this.AddTrailblazor();
        using var telemetry = this.CollectTelemetry();
        var cut = Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.TelemetryName, "trails").Add(grid => grid.Items, ["Ridge", "Lake"])
            .Add(grid => grid.PageSize, 1).Add(grid => grid.ChildContent, NameColumn()));
        var trails = cut.Tb().Grid("Trails");

        await trails.SortAsync("Name");
        await trails.GoToPageAsync(2);

        Assert.Equal(["sort", "page"], telemetry.Used("trails").Select(use => use.Action));
        Assert.Equal("sort", Assert.Single(telemetry.Used("trails", "sort")).Action);
    }

    [Fact]
    public void FailedAndLoads_ShouldHoldTheFailedLoadAndHowLongItTook_WhenALoadThrows()
    {
        var time = new FakeTimeProvider();
        Services.AddSingleton<TimeProvider>(time);
        this.AddTrailblazor();
        using var telemetry = this.CollectTelemetry();
        // The 150 ms load stays under the 200 ms before a spinner shows, so the failure isn't held for its minimum.
        var cut = Render<TbAsyncContent>(parameters => parameters.Add(region => region.Label, "Groups")
            .Add(region => region.TelemetryName, "groups").Add(region => region.Load, _ =>
            {
                time.Advance(TimeSpan.FromMilliseconds(150));
                return Task.FromException(new HttpRequestException("Offline"));
            }));

        cut.WaitForAssertion(() => Assert.Single(telemetry.Loads("groups")));

        var load = Assert.Single(telemetry.Loads("groups"));
        Assert.Equal(("failed", "TbAsyncContent"), (load.Outcome, load.Component));
        Assert.Equal(0.15, load.Value, precision: 6);
        Assert.Single(telemetry.Loads("groups", "load"));
        Assert.Empty(telemetry.Loads("groups", "search"));
        Assert.Single(telemetry.Failed("groups", "load"));
        Assert.Empty(telemetry.Failed("groups", "search"));
    }

    [Fact]
    public async Task DialogClosed_ShouldHoldHowTheDialogClosed_WhenItHasATelemetryName()
    {
        this.AddTrailblazor();
        using var telemetry = this.CollectTelemetry();
        var dialogs = Services.GetRequiredService<IDialogService>();

        var answer = dialogs.ConfirmAsync("Delete the trail?", "It can't be undone.", telemetryName: "delete-trail");
        await dialogs.OpenDialogs.Single().CancelAsync();
        await answer;

        var closed = Assert.Single(telemetry.DialogClosed("delete-trail"));
        Assert.Equal(("canceled", "ConfirmDialog"), (closed.Outcome, closed.Component));
    }

    [Fact]
    public async Task FormSubmitted_ShouldHoldEachSubmitOrOnlyTheValidOrInvalidOnes_WhenGivenValid()
    {
        this.AddTrailblazor();
        using var telemetry = this.CollectTelemetry();
        string? name = null;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.TelemetryName, "new-trail")
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Name");
                builder.AddAttribute(2, nameof(TbTextField<string>.Value), name);
                builder.AddAttribute(3, nameof(TbTextField<string>.ValueChanged),
                    EventCallback.Factory.Create<string>(this, value => name = value));
                builder.AddAttribute(4, nameof(TbTextField<string>.Validation),
                    (Func<string?, IEnumerable<string>>)(value => string.IsNullOrWhiteSpace(value) ? ["Enter a name."]
                        : []));
                builder.CloseComponent();
            })));

        await cut.Find("form").SubmitAsync();
        await cut.Tb().TextField("Name").EnterAsync("Pine Hollow");
        await cut.Find("form").SubmitAsync();

        Assert.Equal(["invalid", "valid"], telemetry.FormSubmitted("new-trail").Select(submit => submit.Outcome));
        Assert.Equal("valid", Assert.Single(telemetry.FormSubmitted("new-trail", valid: true)).Outcome);
        Assert.Equal("invalid", Assert.Single(telemetry.FormSubmitted("new-trail", valid: false)).Outcome);
    }

    [Fact]
    public void Spans_ShouldHoldTheEndedSpanWithItsTags_WhenAControlTracesALoad()
    {
        this.AddTrailblazor();
        using var telemetry = this.CollectTelemetry();
        var cut = Render<TbAsyncContent>(parameters => parameters.Add(region => region.Label, "Groups")
            .Add(region => region.TelemetryName, "group-spans").Add(region => region.Load, _ => Task.CompletedTask));

        cut.WaitForAssertion(() => Assert.Single(telemetry.Spans("group-spans")));

        var span = Assert.Single(telemetry.Spans("group-spans"));
        Assert.Equal(("TbAsyncContent load", "succeeded"), (span.OperationName, span.GetTagItem("trailblazor.outcome")));
        Assert.Empty(telemetry.Spans("other-spans"));
    }

    [Fact]
    public void Dispose_ShouldStopRecordingButKeepWhatWasRecorded_WhenCalled()
    {
        this.AddTrailblazor();
        var telemetry = this.CollectTelemetry();
        var cut = Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "export-csv")
            .AddChildContent("Export"));
        cut.Find("button").Click();

        telemetry.Dispose();
        cut.Find("button").Click();

        Assert.Single(telemetry.Used("export-csv"));
        Assert.Single(telemetry.Shown("export-csv"));
    }

    [Fact]
    public async Task CollectTelemetry_ShouldGiveEachTestOnlyItsOwnCountsAndSpans_WhenTwoTestsUseTheSameNameAtOnce()
    {
        // Each grid's load waits until both are loading, so both tests' spans are open at the same time.
        var loading = 0;
        var bothLoading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<(int Shown, string Items)> RunTest(params string[] rows)
        {
            await using var context = new BunitContext();
            context.AddTrailblazor();
            using var telemetry = context.CollectTelemetry();
            var cut = context.Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
                .Add(grid => grid.TelemetryName, "shared-grid").Add(grid => grid.ChildContent, NameColumn())
                .Add(grid => grid.DataProvider, async (_, _) =>
                {
                    if (Interlocked.Increment(ref loading) == 2)
                    {
                        bothLoading.SetResult();
                    }

                    await bothLoading.Task;
                    return new GridResult<string>(rows, rows.Length);
                }));

            // The other test can start seconds later on a busy machine, longer than a bUnit wait allows.
            await bothLoading.Task.WaitAsync(TimeSpan.FromMinutes(1), Xunit.TestContext.Current.CancellationToken);
            cut.WaitForAssertion(() => Assert.Equal(rows, cut.Tb().Grid("Trails").Rows.Select(row => row[0])),
                TimeSpan.FromSeconds(10));
            return (telemetry.Shown("shared-grid").Count,
                string.Join(", ", telemetry.Spans("shared-grid").Select(span => span.GetTagItem("trailblazor.items"))));
        }

        var results = await Task.WhenAll(Task.Run(() => RunTest("Ridge")), Task.Run(() => RunTest("Ridge", "Lake")));

        Assert.Equal([(1, "1"), (1, "2")], results);
    }

    private static RenderFragment NameColumn() => builder =>
    {
        builder.OpenComponent<TbColumn<string, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<string, object?>.Field),
            (Expression<Func<string, object?>>)(name => name));
        builder.AddAttribute(2, nameof(TbColumn<string, object?>.Title), "Name");
        builder.AddAttribute(3, nameof(TbColumn<string, object?>.Sortable), true);
        builder.CloseComponent();
    };
}
