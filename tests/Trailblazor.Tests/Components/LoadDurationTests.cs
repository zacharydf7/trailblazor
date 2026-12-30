using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Every call to the app's data that a control traces is also timed, so an app that collects metrics without traces
// still sees which grids, trees and searches are slow.
public class LoadDurationTests : BunitContext
{
    private readonly FakeTimeProvider _time = new();
    private readonly TelemetryRecorder _telemetry;

    public LoadDurationTests()
    {
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor();
        JSInterop.Mode = JSRuntimeMode.Loose;
        _telemetry = this.CollectTelemetry();
    }

    [Fact]
    public void Grid_ShouldRecordHowLongItsProviderTook_WhenItLoadsTheRows()
    {
        var cut = Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.TelemetryName, "trail-grid").Add(grid => grid.ChildContent, NameColumn())
            .Add(grid => grid.DataProvider, (_, _) =>
            {
                _time.Advance(TimeSpan.FromMilliseconds(400));
                return Task.FromResult(new GridResult<string>(["Ridge", "Lake"], 2));
            }));

        cut.WaitForAssertion(() => Assert.Single(_telemetry.Loads("trail-grid")));

        var load = Assert.Single(_telemetry.Loads("trail-grid"));
        Assert.Equal(("load", "succeeded", "TbDataGrid", 0.4), (load.Action, load.Outcome, load.Component, load.Value));
        Assert.Null(load.ErrorType);
    }

    [Fact]
    public void Grid_ShouldRecordTheLoadAsFailed_WhenItsProviderThrows()
    {
        var cut = Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.TelemetryName, "trail-grid").Add(grid => grid.ChildContent, NameColumn())
            .Add(grid => grid.DataProvider, (_, _) => Task.FromException<GridResult<string>>(new IOException("Down"))));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-part=failed]")));

        var load = Assert.Single(_telemetry.Loads("trail-grid"));
        Assert.Equal(("load", "failed", "System.IO.IOException"), (load.Action, load.Outcome, load.ErrorType));
    }

    [Fact]
    public void Tree_ShouldRecordHowLongLoadingChildrenTook_WhenARowOpens()
    {
        var cut = Render<TbTreeView<string, string>>(parameters => parameters.Add(tree => tree.AriaLabel, "Places")
            .Add(tree => tree.TelemetryName, "place-tree").Add(tree => tree.Items, ["North"])
            .Add(tree => tree.HasChildren, item => item == "North").Add(tree => tree.LoadChildren, (_, _) =>
            {
                _time.Advance(TimeSpan.FromMilliseconds(250));
                return Task.FromResult<IEnumerable<string>>(["Ridge"]);
            }));

        cut.Find("[role=treeitem] [data-part=toggle]").Click();

        cut.WaitForAssertion(() => Assert.Single(_telemetry.Loads("place-tree")));
        var load = Assert.Single(_telemetry.Loads("place-tree"));
        Assert.Equal(("load", "succeeded", "TbTreeView", 0.25),
            (load.Action, load.Outcome, load.Component, load.Value));
    }

    [Fact]
    public async Task Autocomplete_ShouldRecordHowLongItsSearchTook_WhenTheUserTypes()
    {
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.TelemetryName, "trail-search").Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.Search, (_, _) =>
            {
                _time.Advance(TimeSpan.FromMilliseconds(120));
                return Task.FromResult<IEnumerable<string>>(["Pine Ridge"]);
            }));

        await cut.InvokeAsync(() => cut.Find("input").Input("pi"));

        cut.WaitForAssertion(() => Assert.Single(_telemetry.Loads("trail-search")));
        var search = Assert.Single(_telemetry.Loads("trail-search", "search"));
        Assert.Equal(("succeeded", "TbAutocomplete", 0.12), (search.Outcome, search.Component, search.Value));
    }

    [Fact]
    public async Task Autocomplete_ShouldRecordOnlyTheLastSearch_WhenTheUserTypesAgainWhileOneRuns()
    {
        var first = new TaskCompletionSource<IEnumerable<string>>();
        var searches = 0;
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.TelemetryName, "trail-search").Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.Search, (_, cancel) => ++searches == 1
                ? first.Task.WaitAsync(cancel) : Task.FromResult<IEnumerable<string>>(["Pine Ridge"])));

        await cut.InvokeAsync(() => cut.Find("input").Input("p"));
        await cut.InvokeAsync(() => cut.Find("input").Input("pi"));

        cut.WaitForAssertion(() => Assert.Single(_telemetry.Loads("trail-search")));
        Assert.Equal("succeeded", Assert.Single(_telemetry.Loads("trail-search")).Outcome);
    }

    [Fact]
    public async Task TagInput_ShouldRecordHowLongItsSearchTook_WhenTheUserTypes()
    {
        var cut = Render<TbTagInput>(parameters => parameters.Add(field => field.Label, "Features")
            .Add(field => field.TelemetryName, "feature-tags").Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.Search, (_, _) =>
            {
                _time.Advance(TimeSpan.FromMilliseconds(90));
                return Task.FromResult<IEnumerable<string>>(["Shade"]);
            }));

        await cut.Tb().TagInput("Features").SearchAsync("sh");

        var search = Assert.Single(_telemetry.Loads("feature-tags"));
        Assert.Equal(("search", "succeeded", "TbTagInput", 0.09),
            (search.Action, search.Outcome, search.Component, search.Value));
    }

    [Fact]
    public async Task CommandPalette_ShouldRecordHowLongItsSearchTook_WhenTheUserTypes()
    {
        var cut = Render<TbCommandPalette<string>>(parameters => parameters.Add(palette => palette.Items, [])
            .Add(palette => palette.Open, true).Add(palette => palette.TelemetryName, "app-commands")
            .Add(palette => palette.DebounceDelay, TimeSpan.Zero).Add(palette => palette.Search, (_, _) =>
            {
                _time.Advance(TimeSpan.FromMilliseconds(90));
                return Task.FromResult<IEnumerable<string>>(["Order 1042"]);
            }));

        await cut.Tb().CommandPalette().SearchAsync("1042");

        var search = Assert.Single(_telemetry.Loads("app-commands"));
        Assert.Equal(("search", "succeeded", "TbCommandPalette", 0.09),
            (search.Action, search.Outcome, search.Component, search.Value));
    }

    [Fact]
    public async Task MentionInput_ShouldRecordHowLongItsSearchTook_WhenTheUserTypesATrigger()
    {
        JSInterop.SetupModule("./_content/Trailblazor/mention-input.js")
            .SetupModule("createMentionInput", _ => true).SetupVoid("dispose", _ => true).SetVoidResult();
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.TelemetryName, "comment-box").Add(field => field.Search, (_, _) =>
            {
                _time.Advance(TimeSpan.FromMilliseconds(80));
                return Task.FromResult<IEnumerable<MentionItem>>([new("Ada")]);
            }));

        await cut.Tb().MentionInput("Comment").TypeAsync("@a");

        var search = Assert.Single(_telemetry.Loads("comment-box"));
        Assert.Equal(("search", "succeeded", "TbMentionInput", 0.08),
            (search.Action, search.Outcome, search.Component, search.Value));
    }

    [Fact]
    public async Task FileUpload_ShouldTraceAndTimeEachUpload_WhenNamed()
    {
        var cut = Render<TbFileUpload>(parameters => parameters.Add(field => field.Label, "Photos")
            .Add(field => field.TelemetryName, "trail-photos").Add(field => field.Upload, (_, _, _) =>
            {
                _time.Advance(TimeSpan.FromMilliseconds(600));
                return Task.CompletedTask;
            }));
        var photos = cut.Tb().FileUpload("Photos");

        await photos.ChooseAsync(InputFileContent.CreateFromText("x", "ridge.pdf", contentType: "application/pdf"));
        await photos.WaitForUploadsAsync();

        var upload = Assert.Single(_telemetry.Loads("trail-photos", "upload"));
        Assert.Equal(("succeeded", "TbFileUpload", 0.6), (upload.Outcome, upload.Component, upload.Value));
        Assert.Equal("TbFileUpload upload", Assert.Single(_telemetry.Spans("trail-photos")).OperationName);
        Assert.Empty(_telemetry.Failed("trail-photos"));
    }

    private static RenderFragment NameColumn() => builder =>
    {
        builder.OpenComponent<TbColumn<string, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<string, object?>.Field),
            (Expression<Func<string, object?>>)(name => name));
        builder.AddAttribute(2, nameof(TbColumn<string, object?>.Title), "Name");
        builder.CloseComponent();
    };

    protected override void Dispose(bool disposing)
    {
        _telemetry.Dispose();
        base.Dispose(disposing);
    }
}
