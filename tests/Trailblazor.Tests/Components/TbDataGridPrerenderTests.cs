using System.Linq.Expressions;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Trailblazor.Tests.Components;

public class TbDataGridPrerenderTests : BunitContext
{
    private readonly List<GridRequest> _requests = [];
    private BunitPersistentComponentState? _state;

    public TbDataGridPrerenderTests()
    {
        this.AddTrailblazor();
    }

    public sealed record Hike(int Id, string Name, decimal Miles);

    private static readonly Hike[] Hikes =
        [new(1, "Pine Hollow", 4m), new(2, "Eagle Ridge", 8.5m), new(3, "Cedar Flats", 2m), new(4, "Summit Gate", 7m)];

    private BunitPersistentComponentState State => _state ??= AddBunitPersistentComponentState();

    [Fact]
    public void PrerenderKey_ShouldShowTheKeptRowsAndNotAskAgain_WhenTheInteractiveGridAsksForTheSameRows()
    {
        Prerender();

        var cut = RenderGrid(LoadAsync);

        Assert.Single(_requests);
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Names(cut));
        Assert.Equal("1–2 of 4", cut.Find("[data-part=summary]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-part=loading]"));
        Assert.NotEqual("true", cut.Find("table").GetAttribute("aria-busy"));
    }

    [Fact]
    public void PrerenderKey_ShouldAskAgain_WhenTheRequestChangesAfterTheKeptRowsShow()
    {
        Prerender();
        var cut = RenderGrid(LoadAsync);

        cut.Find("th[data-column=Name] button").Click();

        Assert.Equal(2, _requests.Count);
        Assert.Equal([new GridSort("Name", SortDirection.Ascending)], _requests[1].Sorts);
        Assert.Equal(["Cedar Flats", "Eagle Ridge"], Names(cut));
    }

    [Fact]
    public void PrerenderKey_ShouldAskForTheTotalsWithTheKeptRowsInView_WhenAColumnHasAnAggregate()
    {
        Prerender();
        var totals = new TaskCompletionSource<GridResult<Hike>>();

        var cut = RenderGrid(request =>
        {
            _requests.Add(request);
            return totals.Task;
        }, total: true);

        // The kept rows answer a request without totals, so the grid asks for them and shows the rows meanwhile.
        Assert.Equal([new GridAggregate("Miles", ColumnAggregate.Sum)], _requests[1].Aggregates);
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Names(cut));
        Assert.Empty(cut.FindAll("[data-part=loading]"));
        totals.SetResult(Page(_requests[1]));

        cut.WaitForAssertion(() => Assert.Contains("21.5", cut.Find("[data-part=totals]").TextContent));
    }

    [Fact]
    public void PrerenderKey_ShouldAskAgain_WhenThePrerenderedGridShowedTotals()
    {
        // A second pass while prerendering knows the columns, so it asks for totals, which aren't kept.
        var prerendered = Prerender(total: true, passes: 2);
        Assert.Contains("21.5", prerendered.Find("[data-part=totals]").TextContent);

        var cut = RenderGrid(LoadAsync, total: true);

        Assert.Equal(3, _requests.Count);
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Names(cut));
        Assert.Contains("21.5", cut.Find("[data-part=totals]").TextContent);
    }

    [Fact]
    public void PrerenderKey_ShouldKeepNothing_WhenThePrerenderedLoadFailed()
    {
        Prerender(_ => Task.FromException<GridResult<Hike>>(new InvalidOperationException("No rows today.")));

        var cut = RenderGrid(LoadAsync);

        Assert.Single(_requests);
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Names(cut));
    }

    [Fact]
    public void PrerenderKey_ShouldKeepNothing_WhenTheProviderGroupsTheRows()
    {
        Task<GridResult<Hike>> GroupAsync(GridRequest request)
        {
            _requests.Add(request);
            return Task.FromResult(request.Groups.Count == 0 ? Page(request)
                : new GridResult<Hike>([], null) { Groups = [new("Pine Hollow", 1), new("Eagle Ridge", 1)] });
        }

        // A second pass while prerendering knows the columns, so it asks for the groups.
        Prerender(GroupAsync, passes: 2, groups: ["Name"]);
        Assert.Equal(["Name"], _requests[^1].Groups);

        var cut = RenderGrid(GroupAsync, groups: ["Name"]);

        Assert.Equal(3, _requests.Count);
        Assert.Equal(2, cut.FindAll("[data-part=group-toggle]").Count);
    }

    [Fact]
    public void PrerenderKey_ShouldShowTheKeptRows_WhenTheGroupsHaveNotLoadedYet()
    {
        Prerender(groups: ["Name"]);

        var cut = RenderGrid(request =>
        {
            _requests.Add(request);
            return new TaskCompletionSource<GridResult<Hike>>().Task;
        }, groups: ["Name"]);

        Assert.Equal(["Name"], _requests[^1].Groups);
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Names(cut));
    }

    [Fact]
    public void PrerenderKey_ShouldKeepNothing_WhenTheGridIsInteractiveAlready()
    {
        _ = State;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        RenderGrid(LoadAsync);
        State.TriggerOnPersisting();

        RenderGrid(LoadAsync);

        Assert.Equal(2, _requests.Count);
    }

    [Fact]
    public void PrerenderKey_ShouldAskTheProviderAndWarn_WhenWhatWasKeptCannotBeRead()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<TbDataGrid<Hike>>>(new FakeLogger<TbDataGrid<Hike>>(logs));
        State.Persist("hikes", "not rows");
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        var cut = RenderGrid(LoadAsync);

        Assert.Single(_requests);
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Names(cut));
        var warning = Assert.Single(logs.GetSnapshot(), log => log.Level == LogLevel.Warning);
        Assert.Contains("PrerenderKey", warning.Message);
    }

    [Fact]
    public void PrerenderKey_ShouldAskTheProviderAndWarn_WhenTwoOfTheKeptRowsHaveTheSameKey()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<TbDataGrid<Hike>>>(new FakeLogger<TbDataGrid<Hike>>(logs));
        // Two rows that came back alike, as rows whose key was lost on the way do.
        State.Persist("hikes", new { Asked = (string?)null, Items = new[] { Hikes[0], Hikes[0] }, TotalCount = 2 });
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        var cut = RenderGrid(LoadAsync);

        Assert.Single(_requests);
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Names(cut));
        var warning = Assert.Single(logs.GetSnapshot(), log => log.Level == LogLevel.Warning);
        Assert.Contains("same key", warning.Message);
    }

    [Fact]
    public void PrerenderKey_ShouldLoadAsUsual_WhenTheAppKeepsNoStateAcrossPrerendering()
    {
        // No PersistentComponentState is registered, as in a host that doesn't provide one.
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        RenderGrid(LoadAsync);
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        var cut = RenderGrid(LoadAsync);

        Assert.Equal(2, _requests.Count);
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Names(cut));
    }

    [Fact]
    public void PrerenderKey_ShouldKeepOfferingTheNextPage_WhenTheProviderDoesNotCountTheRows()
    {
        Prerender(UncountedAsync);

        var cut = RenderGrid(UncountedAsync);

        Assert.Single(_requests);
        Assert.Equal("1–2 of many", cut.Find("[data-part=summary]").TextContent.Trim());
        Assert.Equal("2", cut.Find("[data-part=pager] nav").GetAttribute("data-page-count"));
    }

    [Fact]
    public async Task PrerenderKey_ShouldKeepThePagesItReached_WhenTheUserMovesAfterTheRestore()
    {
        Prerender(UncountedAsync, page: 2);
        var cut = RenderGrid(UncountedAsync, page: 2);

        await cut.Tb().Grid("Hikes").GoToPageAsync(1);

        Assert.Equal("1–2 of 4", cut.Find("[data-part=summary]").TextContent.Trim());
        Assert.Equal("2", cut.Find("[data-part=pager] nav").GetAttribute("data-page-count"));
    }

    [Fact]
    public void PrerenderJson_ShouldKeepTheRowsThroughTheAppsMetadata_WhenItIsSet()
    {
        Prerender(json: MarkedJson.Default.Hike);

        var cut = RenderGrid(LoadAsync, json: MarkedJson.Default.Hike);

        Assert.Single(_requests);
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Names(cut));
    }

    [Fact]
    public void PrerenderJson_ShouldWriteTheRowsWithTheAppsMetadata_WhenItIsSet()
    {
        Prerender(json: MarkedJson.Default.Hike);

        Assert.True(State.TryTake<JsonElement>("hikes", out var kept));
        Assert.Equal("~Pine Hollow", kept.GetProperty("items")[0].GetProperty("name").GetString());
    }

    private Task<GridResult<Hike>> UncountedAsync(GridRequest request)
    {
        _requests.Add(request);
        var page = Page(request);
        return Task.FromResult(new GridResult<Hike>(page.Items, null)
        {
            HasMore = request.StartIndex + page.Items.Count < Hikes.Length,
        });
    }

    // Renders the grid as a static pass, keeps what it persists, and leaves the renderer interactive for the next grid.
    private IRenderedComponent<TbDataGrid<Hike>> Prerender(Func<GridRequest, Task<GridResult<Hike>>>? load = null,
        bool total = false, int passes = 1, int page = 1, JsonTypeInfo<Hike>? json = null,
        IReadOnlyList<string>? groups = null)
    {
        _ = State;
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = RenderGrid(load ?? LoadAsync, total, page, json, groups);
        for (var pass = 1; pass < passes; pass++)
        {
            cut.Render();
        }

        State.TriggerOnPersisting();
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        return cut;
    }

    private Task<GridResult<Hike>> LoadAsync(GridRequest request)
    {
        _requests.Add(request);
        return Task.FromResult(Page(request));
    }

    private static GridResult<Hike> Page(GridRequest request)
    {
        var sorted = request.Sorts.Count == 0 ? Hikes : [.. Hikes.OrderBy(hike => hike.Name)];
        return new([.. sorted.Skip(request.StartIndex).Take(request.Count ?? Hikes.Length)], Hikes.Length)
        {
            Totals = request.Aggregates.ToDictionary(asked => asked.Column, _ => (object?)Hikes.Sum(hike => hike.Miles)),
        };
    }

    private static string[] Names(IRenderedComponent<TbDataGrid<Hike>> cut) =>
        [.. cut.FindAll("[data-part=row]").Select(row => row.Children[0].TextContent.Trim())];

    private IRenderedComponent<TbDataGrid<Hike>> RenderGrid(Func<GridRequest, Task<GridResult<Hike>>> load,
        bool total = false, int page = 1, JsonTypeInfo<Hike>? json = null, IReadOnlyList<string>? groups = null) =>
        Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.DataProvider, (request, _) => load(request))
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.PageSize, 2).Add(grid => grid.PrerenderKey, "hikes")
            .Add(grid => grid.PrerenderJson, json).Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.Page, page).Add(grid => grid.Groups, groups)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder => Columns(builder, total))));

    private static void Columns(RenderTreeBuilder builder, bool total)
    {
        builder.OpenComponent<TbColumn<Hike, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field),
            (Expression<Func<Hike, object?>>)(hike => hike.Name));
        builder.AddAttribute(2, nameof(TbColumn<Hike, object?>.Sortable), true);
        builder.AddAttribute(6, nameof(TbColumn<Hike, object?>.Groupable), true);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Hike, object?>>(3);
        builder.AddAttribute(4, nameof(TbColumn<Hike, object?>.Field),
            (Expression<Func<Hike, object?>>)(hike => hike.Miles));
        builder.AddAttribute(5, nameof(TbColumn<Hike, object?>.Aggregate),
            total ? ColumnAggregate.Sum : ColumnAggregate.None);
        builder.CloseComponent();
    }
}
