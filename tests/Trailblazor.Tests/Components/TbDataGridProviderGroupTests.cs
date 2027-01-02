using System.Linq.Expressions;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Groups a DataProvider makes itself, a level at a time, loaded as they open.
public class TbDataGridProviderGroupTests : BunitContext
{
    public TbDataGridProviderGroupTests()
    {
        this.AddTrailblazor();
    }

    public enum Difficulty
    {
        Easy,
        Moderate,
        Hard,
    }

    public sealed record Hike(int Id, string Name, Difficulty Difficulty, bool Loop, int LengthKm)
    {
        public string Name { get; set; } = Name;
    }

    private readonly List<Hike> _hikes =
    [
        new(1, "Pine Hollow", Difficulty.Easy, true, 6),
        new(2, "Eagle Ridge", Difficulty.Hard, false, 14),
        new(3, "Cedar Flats", Difficulty.Easy, false, 4),
        new(4, "Ridge Loop", Difficulty.Moderate, true, 9),
    ];

    private readonly List<GridRequest> _requests = [];

    // When set, the provider fails a request for a group's contents.
    private bool _failGroups;

    // When set, the provider fails a request for the top-level groups.
    private bool _failTopGroups;

    // When set, each request for a group's contents waits for its own gate, ignoring cancellation as a slow call
    // that wasn't given the token would.
    private bool _holdGroups;

    private readonly List<TaskCompletionSource> _gates = [];

    // When set, each request for the top-level groups waits for its own gate, ignoring cancellation.
    private bool _holdTopGroups;

    // Groups as a server would: the requested group's rows, or the groups one level in, each with its count and, when
    // asked, its total length.
    private async Task<GridResult<Hike>> ProvideAsync(GridRequest request, CancellationToken token)
    {
        _requests.Add(request);
        if (request.Group.Count > 0 ? _holdGroups : request.Groups.Count > 0 && _holdTopGroups)
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _gates.Add(gate);
            await gate.Task;
        }

        if (request.Group.Count > 0 ? _failGroups : _failTopGroups)
        {
            throw new InvalidOperationException("The server is down.");
        }

        IEnumerable<Hike> rows = _hikes;
        for (var at = 0; at < request.Group.Count; at++)
        {
            var (column, value) = (request.Groups[at], request.Group[at]);
            rows = rows.Where(hike => Equals(ValueOf(hike, column), value));
        }

        if (request.Group.Count < request.Groups.Count)
        {
            var column = request.Groups[request.Group.Count];
            var groups = rows.GroupBy(hike => ValueOf(hike, column)).OrderBy(group => group.Key)
                .Select(group => new GridGroup(group.Key, group.Count())
                {
                    Totals = request.Aggregates.Count == 0 ? new Dictionary<string, object?>()
                        : new Dictionary<string, object?> { ["LengthKm"] = group.Sum(hike => hike.LengthKm) },
                });
            return new([], null) { Groups = [.. groups] };
        }

        var descending = request.Sorts.Any(sort => sort.Direction == SortDirection.Descending);
        return new([.. descending ? rows.OrderByDescending(hike => hike.Name) : rows.OrderBy(hike => hike.Name)],
            null);
    }

    private static object? ValueOf(Hike hike, string column) => column switch
    {
        "Difficulty" => hike.Difficulty,
        "Loop" => hike.Loop,
        _ => null,
    };

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(IReadOnlyList<string> groups,
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Hike>>>? configure = null) =>
        Render<TbDataGrid<Hike>>(parameters =>
        {
            parameters.Add(grid => grid.DataProvider, ProvideAsync).Add(grid => grid.AriaLabel, "Hikes")
                .Add(grid => grid.KeySelector, hike => hike.Id).Add(grid => grid.Groups, groups)
                .Add(grid => grid.ChildContent, (RenderFragment)Columns);
            configure?.Invoke(parameters);
        });

    private static string Text(IElement element) => string.Join(" ", element.TextContent.Split(
        (char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static List<string> Lines(IRenderedComponent<TbDataGrid<Hike>> cut) =>
        [.. cut.FindAll("tbody tr[data-part=group], tbody tr[data-part=row]").Select(line =>
            line.GetAttribute("data-part") == "group" ? Text(line) : line.QuerySelector("td[data-column=Name]")!
                .TextContent)];

    private static IElement Toggle(IRenderedComponent<TbDataGrid<Hike>> cut, string heading) =>
        cut.FindAll("[data-part=group-toggle]")
            .Single(toggle => Text(toggle).StartsWith(heading, StringComparison.Ordinal));

    private static Task ToggleAsync(IRenderedComponent<TbDataGrid<Hike>> cut, string heading) =>
        Toggle(cut, heading).ClickAsync(new MouseEventArgs { Detail = 1 });

    [Fact]
    public void Groups_ShouldShowTheProvidersGroupsClosed_WhenRowsComeFromAProvider()
    {
        var cut = RenderHikes(["Difficulty"]);

        Assert.Equal(["Difficulty: Easy Rows: 2", "Difficulty: Moderate Rows: 1", "Difficulty: Hard Rows: 1"],
            Lines(cut));
        Assert.All(cut.FindAll("[data-part=group-toggle]"),
            toggle => Assert.Equal("false", toggle.GetAttribute("aria-expanded")));
        var request = Assert.Single(_requests);
        Assert.Equal(["Difficulty"], request.Groups);
        Assert.Empty(request.Group);
    }

    [Fact]
    public async Task GroupToggle_ShouldAskForTheGroupsRowsOnce_WhenTheGroupOpensAgain()
    {
        var cut = RenderHikes(["Difficulty"]);

        await ToggleAsync(cut, "Difficulty: Easy");
        await ToggleAsync(cut, "Difficulty: Easy");
        await ToggleAsync(cut, "Difficulty: Easy");

        Assert.Equal(["Difficulty: Easy Rows: 2", "Cedar Flats", "Pine Hollow", "Difficulty: Moderate Rows: 1",
            "Difficulty: Hard Rows: 1"], Lines(cut));
        Assert.Equal([Difficulty.Easy], Assert.Single(_requests, request => request.Group.Count > 0).Group);
    }

    [Fact]
    public async Task ExpandAllGroupsAsync_ShouldOpenOnlyTheGroupsThatHaveLoaded_WhenAProviderGroups()
    {
        var cut = RenderHikes(["Difficulty"]);
        await ToggleAsync(cut, "Difficulty: Easy");

        await cut.InvokeAsync(cut.Instance.CollapseAllGroupsAsync);
        Assert.Equal(3, Lines(cut).Count);
        await cut.InvokeAsync(cut.Instance.ExpandAllGroupsAsync);

        Assert.Equal(["Difficulty: Easy Rows: 2", "Cedar Flats", "Pine Hollow", "Difficulty: Moderate Rows: 1",
            "Difficulty: Hard Rows: 1"], Lines(cut));
        Assert.Equal(2, _requests.Count);
    }

    [Fact]
    public async Task CollapseAllGroupsAsync_ShouldCancelTheLoadUnderWay_WhenAGroupIsStillLoading()
    {
        _holdGroups = true;
        var cut = RenderHikes(["Difficulty"]);
        var opening = ToggleAsync(cut, "Difficulty: Easy");

        await cut.InvokeAsync(cut.Instance.CollapseAllGroupsAsync);
        Assert.Empty(cut.FindAll("[aria-busy=true]"));

        _gates.Single().SetResult();
        await opening;
        Assert.Equal(3, Lines(cut).Count);
    }

    [Theory]
    [InlineData("expand")]
    [InlineData("collapse")]
    [InlineData("render")]
    public async Task Page_ShouldStayWhereTheAppPutIt_WhenTheFirstGroupsAreStillLoading(string meanwhile)
    {
        _holdTopGroups = true;
        List<int> pages = [];
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.Page, 2).Add(grid => grid.PageChanged, (int page) => pages.Add(page)));

        await cut.InvokeAsync(meanwhile switch
        {
            "expand" => cut.Instance.ExpandAllGroupsAsync,
            "collapse" => cut.Instance.CollapseAllGroupsAsync,
            _ => () =>
            {
                cut.Render(parameters => parameters.Add(grid => grid.Striped, true));
                return Task.CompletedTask;
            },
        });
        _gates.Single().SetResult();

        cut.WaitForAssertion(() => Assert.Equal(["Difficulty: Hard Rows: 1"], Lines(cut)));
        Assert.Empty(pages);
    }

    [Fact]
    public void Render_ShouldThrow_WhenAProvidersGroupsAreToldHowToStart()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => RenderHikes(["Difficulty"],
            parameters => parameters.Add(grid => grid.ExpandedGroupLevels, 0)));

        Assert.Contains("ExpandedGroupLevels", exception.Message);
    }

    [Fact]
    public async Task ExpandGroupAsync_ShouldShowTheInnerGroupsThenTheirRows_WhenGivenTwoColumns()
    {
        var cut = RenderHikes(["Loop", "Difficulty"]);
        var grid = cut.Tb().Grid("Hikes");

        await grid.ExpandGroupAsync("Loop: No");
        await grid.ExpandGroupAsync("Difficulty: Hard");

        Assert.Equal(["Loop: No Rows: 2", "Difficulty: Easy Rows: 1", "Difficulty: Hard Rows: 1", "Eagle Ridge",
            "Loop: Yes Rows: 2"], Lines(cut));
        Assert.Equal([false, (object)Difficulty.Hard], _requests[^1].Group);
    }

    [Fact]
    public async Task ExpandGroupAsync_ShouldFindTheInnerGroupByItsOuterOnes_WhenItsHeadingShowsTwice()
    {
        var cut = RenderHikes(["Loop", "Difficulty"]);
        var grid = cut.Tb().Grid("Hikes");
        await grid.ExpandGroupAsync("Loop: No");
        await grid.ExpandGroupAsync("Loop: Yes");

        await Assert.ThrowsAsync<InvalidOperationException>(() => grid.ExpandGroupAsync("Difficulty: Easy"));
        await grid.ExpandGroupAsync("Loop: Yes", "Difficulty: Easy");

        Assert.Equal([true, (object)Difficulty.Easy], _requests[^1].Group);
        Assert.Contains("Pine Hollow", Lines(cut));
        Assert.DoesNotContain("Cedar Flats", Lines(cut));
    }

    [Fact]
    public async Task CollapseGroupAsync_ShouldHideTheGroupsRows_WhenTheGroupIsOpen()
    {
        var cut = RenderHikes(["Difficulty"]);
        var grid = cut.Tb().Grid("Hikes");
        await grid.ExpandGroupAsync("Difficulty: Easy");

        await grid.CollapseGroupAsync("Difficulty: Easy");

        Assert.Empty(cut.FindAll("tbody tr[data-part=row]"));
        Assert.Equal("false", Toggle(cut, "Difficulty: Easy").GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task GroupToggle_ShouldCloseTheGroupReportItAndSaySo_WhenItsRowsFailToLoad()
    {
        var host = Render<AnnouncerHost>();
        Exception? failed = null;
        _failGroups = true;
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.OnLoadFailed,
            (Exception exception) => failed = exception));

        await ToggleAsync(cut, "Difficulty: Easy");

        Assert.Equal("The server is down.", failed?.Message);
        Assert.Equal("false", Toggle(cut, "Difficulty: Easy").GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll("tbody tr[data-part=row]"));
        host.WaitForAssertion(() => Assert.Contains("Couldn't load the rows.", host.Find("[role=status]").TextContent));
    }

    [Fact]
    public async Task GroupToggle_ShouldShowTheRow_WhenItMovedFromAGroupThatIsClosed()
    {
        Exception? failed = null;
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.OnLoadFailed,
            (Exception exception) => failed = exception));
        await ToggleAsync(cut, "Difficulty: Easy");
        await ToggleAsync(cut, "Difficulty: Easy");
        _hikes[0] = _hikes[0] with { Difficulty = Difficulty.Hard };

        await ToggleAsync(cut, "Difficulty: Hard");
        await ToggleAsync(cut, "Difficulty: Easy");

        Assert.Null(failed);
        Assert.Equal(["Cedar Flats", "Eagle Ridge", "Pine Hollow"], cut.FindAll("tr[data-part=row] td[data-column=Name]")
            .Select(cell => cell.TextContent.Trim()));
    }

    [Fact]
    public async Task GroupToggle_ShouldCloseBothGroupsAndLoadThemAgain_WhenARowMovedBetweenTheirLoads()
    {
        Exception? failed = null;
        using var telemetry = this.CollectTelemetry();
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.TelemetryName, "hikes")
            .Add(grid => grid.OnLoadFailed, (Exception exception) => failed = exception));
        await ToggleAsync(cut, "Difficulty: Easy");
        _hikes[0] = _hikes[0] with { Difficulty = Difficulty.Hard };

        await ToggleAsync(cut, "Difficulty: Hard");

        Assert.Contains("the same key (1)", failed?.Message);
        Assert.Equal(["succeeded", "succeeded", "failed"], telemetry.Loads("hikes").Select(load => load.Outcome));
        Assert.Empty(cut.FindAll("tbody tr[data-part=row]"));
        await ToggleAsync(cut, "Difficulty: Easy");
        await ToggleAsync(cut, "Difficulty: Hard");
        Assert.Equal(["Cedar Flats", "Eagle Ridge", "Pine Hollow"], cut.FindAll("tr[data-part=row] td[data-column=Name]")
            .Select(cell => cell.TextContent.Trim()));
    }

    [Fact]
    public async Task GroupToggle_ShouldMarkTheHeadingBusy_WhileTheGroupsRowsLoad()
    {
        _holdGroups = true;
        var cut = RenderHikes(["Difficulty"]);

        var opening = ToggleAsync(cut, "Difficulty: Easy");

        var heading = cut.Find("tbody tr[data-part=group]");
        Assert.Equal("true", heading.GetAttribute("aria-busy"));
        Assert.NotNull(heading.QuerySelector(".tb-data-grid__tree-spinner"));
        _gates.Single().SetResult();
        await opening;
        Assert.Null(cut.Find("tbody tr[data-part=group]").GetAttribute("aria-busy"));
    }

    [Fact]
    public async Task GroupToggle_ShouldLoadTheRowsAgain_WhenTheGroupOpensAgainBeforeItsCanceledLoadEnds()
    {
        _holdGroups = true;
        var cut = RenderHikes(["Difficulty"]);
        _ = ToggleAsync(cut, "Difficulty: Easy");
        await ToggleAsync(cut, "Difficulty: Easy");

        var reopening = ToggleAsync(cut, "Difficulty: Easy");
        _gates[0].SetResult();
        _gates[1].SetResult();
        await reopening;

        Assert.Equal(2, _requests.Count(request => request.Group.Count > 0));
        Assert.Equal(["Difficulty: Easy Rows: 2", "Cedar Flats", "Pine Hollow", "Difficulty: Moderate Rows: 1",
            "Difficulty: Hard Rows: 1"], Lines(cut));
    }

    [Fact]
    public async Task Sorts_ShouldLoadTheOpenGroupsAgain_WhenTheRowsSortAnotherWay()
    {
        var cut = RenderHikes(["Difficulty"]);
        await ToggleAsync(cut, "Difficulty: Easy");

        cut.Render(parameters => parameters.Add(grid => grid.Sorts,
            [new GridSort("Name", SortDirection.Descending)]));

        cut.WaitForAssertion(() => Assert.Equal(["Difficulty: Easy Rows: 2", "Pine Hollow", "Cedar Flats",
            "Difficulty: Moderate Rows: 1", "Difficulty: Hard Rows: 1"], Lines(cut)));
    }

    [Fact]
    public async Task Sorts_ShouldLoadTheGroupAgain_WhenTheRowsSortWhileItsRowsLoad()
    {
        _holdGroups = true;
        var cut = RenderHikes(["Difficulty"]);
        _ = ToggleAsync(cut, "Difficulty: Easy");

        cut.Render(parameters => parameters.Add(grid => grid.Sorts,
            [new GridSort("Name", SortDirection.Descending)]));
        cut.WaitForAssertion(() => Assert.Equal(2, _gates.Count));
        _gates[0].SetResult();
        _gates[1].SetResult();

        cut.WaitForAssertion(() => Assert.Equal(["Difficulty: Easy Rows: 2", "Pine Hollow", "Cedar Flats",
            "Difficulty: Moderate Rows: 1", "Difficulty: Hard Rows: 1"], Lines(cut)));
    }

    [Fact]
    public async Task Refresh_ShouldCloseAnOpenGroup_WhenTheRowsNoLongerHoldIt()
    {
        var cut = RenderHikes(["Difficulty"]);
        await ToggleAsync(cut, "Difficulty: Moderate");
        var moderate = _hikes.Single(hike => hike.Difficulty == Difficulty.Moderate);

        _hikes.Remove(moderate);
        await cut.InvokeAsync(() => cut.Instance.RefreshAsync());
        _hikes.Add(moderate);
        await cut.InvokeAsync(() => cut.Instance.RefreshAsync());

        Assert.Equal("false", Toggle(cut, "Difficulty: Moderate").GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll("tbody tr[data-part=row]"));
    }

    [Fact]
    public async Task GroupTotals_ShouldShowEachGroupsTotalsFromTheProvider_WhenTheGroupIsOpen()
    {
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.GroupTotals, true));

        await ToggleAsync(cut, "Difficulty: Easy");

        Assert.Equal(["Sum 10"], cut.Tb().Grid("Hikes").GroupTotals("Length km"));
    }

    [Fact]
    public void GroupTemplate_ShouldGetEachGroupsTotalsFromTheProvider_WhenTheGroupsAreClosed()
    {
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.GroupTemplate,
            group => builder => builder.AddContent(0, $"{group.Text}: {group.Totals["LengthKm"]} km")));

        cut.WaitForAssertion(() => Assert.Contains("Easy: 10 km",
            cut.FindAll("[data-part=group-content]").Select(content => content.TextContent.Trim())));
    }

    [Fact]
    public async Task Groups_ShouldCountHeadingsAmongAPagesRows_WhenPaged()
    {
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.PageSize, 2));

        await ToggleAsync(cut, "Difficulty: Easy");

        Assert.Equal(["Difficulty: Easy Rows: 2", "Cedar Flats"], Lines(cut));
    }

    [Fact]
    public async Task Refresh_ShouldSayThePageMoved_WhenFewerLinesLeaveThePagePastTheLast()
    {
        int? page = null;
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.PageChanged, (int changed) => page = changed));
        await ToggleAsync(cut, "Difficulty: Easy");
        await cut.Tb().Grid("Hikes").GoToPageAsync(2);

        _hikes.RemoveAll(hike => hike.Name != "Pine Hollow");
        await cut.InvokeAsync(() => cut.Instance.RefreshAsync());

        Assert.Equal(1, page);
        Assert.Equal(["Difficulty: Easy Rows: 1", "Pine Hollow"], Lines(cut));
    }

    [Theory]
    [InlineData("refresh")]
    [InlineData("edit")]
    [InlineData("delete")]
    public async Task Page_ShouldStay_WhenTheOpenGroupsLoadAgain(string after)
    {
        _hikes.Add(new(5, "Aspen Draw", Difficulty.Hard, true, 11));
        List<int> pages = [];
        List<GridState> states = [];
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.PageChanged, (int page) => pages.Add(page))
            .Add(grid => grid.StateChanged, (GridState state) => states.Add(state))
            .Add(grid => grid.OnRowDelete, (GridRowDelete<Hike> row) => _hikes.Remove(row.Item)));
        var grid = cut.Tb().Grid("Hikes");
        await ToggleAsync(cut, "Difficulty: Easy");
        await grid.GoToPageAsync(3);
        await ToggleAsync(cut, "Difficulty: Hard");
        await grid.GoToPageAsync(4);
        Assert.Equal(["Eagle Ridge"], Lines(cut));
        (pages, states) = ([], []);

        await (after switch
        {
            "edit" => grid.EditCellAsync("Eagle Ridge", "Name",
                cell => cell.TextField("Name").EnterAsync("Eagle Loop")),
            "delete" => grid.DeleteRowAsync("Eagle Ridge"),
            _ => cut.InvokeAsync(() => cut.Instance.RefreshAsync()),
        });

        Assert.Equal(after switch
        {
            "edit" => ["Eagle Loop"],
            "delete" => ["Difficulty: Hard Rows: 1", "Aspen Draw"],
            _ => ["Eagle Ridge"],
        }, Lines(cut));
        // Only the delete takes the last page away.
        Assert.Equal(after == "delete" ? [3] : [], pages);
        Assert.Equal(after == "delete" ? [3] : [], states.Select(state => state.Page));
    }

    [Fact]
    public async Task Refresh_ShouldKeepTheOpenGroupsRowsInView_WhenTheyHaveNotLoadedAgainYet()
    {
        var cut = RenderHikes(["Difficulty"]);
        await ToggleAsync(cut, "Difficulty: Easy");
        await ToggleAsync(cut, "Difficulty: Hard");
        _holdGroups = true;
        _hikes.Add(new(5, "Aspen Draw", Difficulty.Easy, true, 11));
        _hikes.Add(new(6, "Birch Hill", Difficulty.Hard, true, 8));

        var refreshing = cut.InvokeAsync(() => cut.Instance.RefreshAsync());

        cut.WaitForAssertion(() => Assert.Equal(["Difficulty: Easy Rows: 3", "Cedar Flats", "Pine Hollow",
            "Difficulty: Moderate Rows: 1", "Difficulty: Hard Rows: 2", "Eagle Ridge"], Lines(cut)));
        _gates[0].SetResult();
        cut.WaitForAssertion(() => Assert.Equal(["Difficulty: Easy Rows: 3", "Aspen Draw", "Cedar Flats",
            "Pine Hollow", "Difficulty: Moderate Rows: 1", "Difficulty: Hard Rows: 2", "Eagle Ridge"], Lines(cut)));
        cut.WaitForAssertion(() => Assert.Equal(2, _gates.Count));
        _gates[1].SetResult();
        await refreshing;
        Assert.Equal(["Birch Hill", "Eagle Ridge"], Lines(cut)[^2..]);
    }

    [Fact]
    public async Task Refresh_ShouldShowEachRowOnce_WhenRowsMovedToAGroupThatLoadsBeforeTheirOldOne()
    {
        Exception? failed = null;
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.OnLoadFailed,
            (Exception exception) => failed = exception));
        await ToggleAsync(cut, "Difficulty: Moderate");
        await ToggleAsync(cut, "Difficulty: Easy");
        await ToggleAsync(cut, "Difficulty: Hard");
        // One leaves a group that stays, and the other takes its group with it.
        _hikes[1] = _hikes[1] with { Difficulty = Difficulty.Easy };
        _hikes[3] = _hikes[3] with { Difficulty = Difficulty.Easy };
        _hikes.Add(new(5, "Aspen Draw", Difficulty.Hard, true, 11));

        await cut.InvokeAsync(() => cut.Instance.RefreshAsync());

        Assert.Null(failed);
        Assert.Equal(["Difficulty: Easy Rows: 4", "Cedar Flats", "Eagle Ridge", "Pine Hollow", "Ridge Loop",
            "Difficulty: Hard Rows: 1", "Aspen Draw"], Lines(cut));
    }

    [Fact]
    public async Task PageChanged_ShouldBeRaised_WhenOpeningAGroupClosesAnotherAndThePageGoes()
    {
        List<int> pages = [];
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.PageChanged, (int page) => pages.Add(page)));
        await ToggleAsync(cut, "Difficulty: Easy");
        await cut.Tb().Grid("Hikes").GoToPageAsync(3);
        var moved = _hikes.FindIndex(hike => hike.Name == "Pine Hollow");
        _hikes[moved] = _hikes[moved] with { Difficulty = Difficulty.Hard };

        await ToggleAsync(cut, "Difficulty: Hard");

        Assert.Equal([3, 2], pages);
        Assert.Equal(["Difficulty: Hard Rows: 1"], Lines(cut));
    }

    [Fact]
    public async Task Refresh_ShouldComeBackToThePage_WhenTheLoadBeforeItFailed()
    {
        List<int> pages = [];
        var cut = RenderHikes(["Difficulty"], parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.PageChanged, (int page) => pages.Add(page)));
        await ToggleAsync(cut, "Difficulty: Easy");
        await cut.Tb().Grid("Hikes").GoToPageAsync(3);
        _failTopGroups = true;
        await cut.InvokeAsync(() => cut.Instance.RefreshAsync());
        Assert.Empty(Lines(cut));
        _failTopGroups = false;

        await cut.InvokeAsync(() => cut.Instance.RefreshAsync());

        Assert.Equal(["Difficulty: Hard Rows: 1"], Lines(cut));
        Assert.Equal([3], pages);
    }

    [Fact]
    public async Task Refresh_ShouldStopLoadingTheGroups_WhenANewerRefreshStarts()
    {
        var cut = RenderHikes(["Difficulty"]);
        await ToggleAsync(cut, "Difficulty: Easy");
        await ToggleAsync(cut, "Difficulty: Hard");
        _requests.Clear();
        _holdGroups = true;
        var older = cut.InvokeAsync(() => cut.Instance.RefreshAsync());
        cut.WaitForAssertion(() => Assert.Single(_gates));

        var newer = cut.InvokeAsync(() => cut.Instance.RefreshAsync());
        cut.WaitForAssertion(() => Assert.Equal(2, _gates.Count));
        _gates[0].SetResult();
        await older;
        _holdGroups = false;
        _gates[1].SetResult();
        await newer;

        Assert.Equal([Difficulty.Easy, Difficulty.Easy, Difficulty.Hard],
            _requests.Where(request => request.Group.Count > 0).Select(request => request.Group[0]));
        Assert.Equal(6, Lines(cut).Count);
    }

    [Fact]
    public async Task ExpandAllGroupsAsync_ShouldLeaveAGroupClosed_WhenItClosedBeforeItLoadedAgain()
    {
        var cut = RenderHikes(["Difficulty"]);
        await ToggleAsync(cut, "Difficulty: Easy");
        _holdGroups = true;
        var refreshing = cut.InvokeAsync(() => cut.Instance.RefreshAsync());
        cut.WaitForAssertion(() => Assert.Single(_gates));
        await cut.InvokeAsync(() => cut.Instance.CollapseAllGroupsAsync());

        await cut.InvokeAsync(() => cut.Instance.ExpandAllGroupsAsync());

        _gates[0].SetResult();
        await refreshing;
        Assert.Equal("false", Toggle(cut, "Difficulty: Easy").GetAttribute("aria-expanded"));
        Assert.Equal(3, Lines(cut).Count);
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldWriteTheRowsGrouped_WhenTheProviderGroupsThem()
    {
        var cut = RenderHikes(["Difficulty"]);

        var csv = await cut.InvokeAsync(() => cut.Instance.ExportCsvAsync());

        var names = csv.Split('\n').Skip(1).Where(line => line.Length > 0).Select(line => line.Split(',')[0]);
        Assert.Equal(["Cedar Flats", "Pine Hollow", "Ridge Loop", "Eagle Ridge"], names);
    }

    [Fact]
    public void GroupBy_ShouldBeOffered_WhenRowsComeFromAProvider()
    {
        var cut = RenderHikes([]);

        Assert.NotNull(cut.Find("[data-part=group-by]"));
    }

    [Fact]
    public void Virtualize_ShouldNumberEachHeadingAmongTheLines_WhenTheProviderGroupsTheRows()
    {
        var cut = RenderVirtualHikes(["Difficulty"]);

        cut.WaitForAssertion(() => Assert.Equal(["Difficulty: Easy Rows: 2", "Difficulty: Moderate Rows: 1",
            "Difficulty: Hard Rows: 1"], Lines(cut)));
        // The header, three headings and the totals row.
        Assert.Equal("5", cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Equal(["2", "3", "4"], RowIndexes(cut));
        var request = Assert.Single(_requests);
        Assert.Equal(["Difficulty"], request.Groups);
        Assert.Empty(request.Group);
    }

    [Fact]
    public void Virtualize_ShouldAskOnlyForTheGroups_WhenNoColumnAsksForTotals()
    {
        var cut = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.DataProvider, ProvideAsync)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.Groups, ["Difficulty"]).Add(grid => grid.Virtualize, true)
            .Add(grid => grid.Height, "20rem").Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Hike, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Name));
                builder.CloseComponent();
                builder.OpenComponent<TbColumn<Hike, object?>>(2);
                builder.AddAttribute(3, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Difficulty));
                builder.AddAttribute(4, nameof(TbColumn<Hike, object?>.Groupable), true);
                builder.CloseComponent();
            })));

        cut.WaitForAssertion(() => Assert.Equal(["Difficulty: Easy Rows: 2", "Difficulty: Moderate Rows: 1",
            "Difficulty: Hard Rows: 1"], Lines(cut)));
        Assert.Equal(["Difficulty"], Assert.Single(_requests).Groups);
    }

    [Fact]
    public async Task GroupToggle_ShouldLoadTheGroupsRowsUnderItsHeading_WhenAVirtualizedGroupOpens()
    {
        var cut = RenderVirtualHikes(["Difficulty"]);
        cut.WaitForAssertion(() => Assert.Equal(3, Lines(cut).Count));

        await ToggleAsync(cut, "Difficulty: Easy");

        Assert.Equal(["Difficulty: Easy Rows: 2", "Cedar Flats", "Pine Hollow", "Difficulty: Moderate Rows: 1",
            "Difficulty: Hard Rows: 1"], Lines(cut));
        Assert.Equal("7", cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Equal(["2", "3", "4", "5", "6"], RowIndexes(cut));
        var request = Assert.Single(_requests, request => request.Group.Count > 0);
        Assert.Equal([Difficulty.Easy], request.Group);
        Assert.Equal((0, null), (request.StartIndex, request.Count));
    }

    [Fact]
    public async Task ExpandGroupAsync_ShouldAskOnceForEachLevel_WhenAVirtualizedGridsOuterThenInnerGroupOpens()
    {
        var cut = RenderVirtualHikes(["Loop", "Difficulty"]);
        var grid = cut.Tb().Grid("Hikes");
        cut.WaitForAssertion(() => Assert.Equal(2, Lines(cut).Count));

        await grid.ExpandGroupAsync("Loop: No");
        await grid.ExpandGroupAsync("Difficulty: Hard");

        Assert.Equal(["Loop: No Rows: 2", "Difficulty: Easy Rows: 1", "Difficulty: Hard Rows: 1", "Eagle Ridge",
            "Loop: Yes Rows: 2"], Lines(cut));
        Assert.Equal(["2", "3", "4", "5", "6"], RowIndexes(cut));
        Assert.Equal([[], [false], [false, Difficulty.Hard]], _requests.Select(request => request.Group.ToList()));
    }

    [Fact]
    public async Task Sorts_ShouldLoadTheOpenGroupsAgain_WhenAVirtualizedGridsRowsSortAnotherWay()
    {
        var cut = RenderVirtualHikes(["Difficulty"]);
        cut.WaitForAssertion(() => Assert.Equal(3, Lines(cut).Count));
        await ToggleAsync(cut, "Difficulty: Easy");

        cut.Render(parameters => parameters.Add(grid => grid.Sorts,
            [new GridSort("Name", SortDirection.Descending)]));

        cut.WaitForAssertion(() => Assert.Equal(["Difficulty: Easy Rows: 2", "Pine Hollow", "Cedar Flats",
            "Difficulty: Moderate Rows: 1", "Difficulty: Hard Rows: 1"], Lines(cut)));
        Assert.Equal(2, _requests.Count(request => request.Group.Count > 0));
    }

    [Fact]
    public async Task GroupToggle_ShouldCloseTheGroupAndReportIt_WhenAVirtualizedGroupsRowsFailToLoad()
    {
        Exception? failed = null;
        _failGroups = true;
        var cut = RenderVirtualHikes(["Difficulty"], parameters => parameters.Add(grid => grid.OnLoadFailed,
            (Exception exception) => failed = exception));
        cut.WaitForAssertion(() => Assert.Equal(3, Lines(cut).Count));

        await ToggleAsync(cut, "Difficulty: Easy");

        Assert.Equal("The server is down.", failed?.Message);
        Assert.Equal("false", Toggle(cut, "Difficulty: Easy").GetAttribute("aria-expanded"));
        Assert.Equal(3, Lines(cut).Count);
    }

    [Fact]
    public async Task GroupToggle_ShouldMarkTheHeadingBusy_WhileAVirtualizedGroupsRowsLoad()
    {
        _holdGroups = true;
        var cut = RenderVirtualHikes(["Difficulty"]);
        cut.WaitForAssertion(() => Assert.Equal(3, Lines(cut).Count));

        var opening = ToggleAsync(cut, "Difficulty: Easy");

        Assert.Equal("true", cut.Find("tbody tr[data-part=group]").GetAttribute("aria-busy"));
        _gates.Single().SetResult();
        await opening;
        Assert.Null(cut.Find("tbody tr[data-part=group]").GetAttribute("aria-busy"));
    }

    [Fact]
    public async Task GroupTotals_ShouldShowEachGroupsTotalsFromTheProvider_WhenAVirtualizedGroupIsOpen()
    {
        var cut = RenderVirtualHikes(["Difficulty"], parameters => parameters.Add(grid => grid.GroupTotals, true));
        cut.WaitForAssertion(() => Assert.Equal(3, Lines(cut).Count));

        await ToggleAsync(cut, "Difficulty: Easy");

        Assert.Equal(["Sum 10"], cut.Tb().Grid("Hikes").GroupTotals("Length km"));
    }

    [Fact]
    public async Task CollapseGroupAsync_ShouldDropTheRowsAndNumberTheHeadingsAgain_WhenAVirtualizedGroupCloses()
    {
        var cut = RenderVirtualHikes(["Difficulty"]);
        var grid = cut.Tb().Grid("Hikes");
        cut.WaitForAssertion(() => Assert.Equal(3, Lines(cut).Count));
        await grid.ExpandGroupAsync("Difficulty: Moderate");

        await grid.CollapseGroupAsync("Difficulty: Moderate");
        await grid.ExpandGroupAsync("Difficulty: Hard");

        Assert.Equal(["Difficulty: Easy Rows: 2", "Difficulty: Moderate Rows: 1", "Difficulty: Hard Rows: 1",
            "Eagle Ridge"], Lines(cut));
        Assert.Equal(["2", "3", "4", "5"], RowIndexes(cut));
        Assert.Equal([[Difficulty.Moderate], [Difficulty.Hard]],
            _requests.Where(request => request.Group.Count > 0).Select(request => request.Group.ToList()));
    }

    [Fact]
    public async Task GroupToggle_ShouldCountEachOpenAndCloseAndTimeEachLoad_WhenAVirtualizedGridHasATelemetryName()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderVirtualHikes(["Difficulty"], parameters => parameters.Add(grid => grid.TelemetryName, "hikes"));
        cut.WaitForAssertion(() => Assert.Equal(3, Lines(cut).Count));

        await ToggleAsync(cut, "Difficulty: Easy");
        await ToggleAsync(cut, "Difficulty: Easy");

        Assert.Equal(["expand", "collapse"], telemetry.Used("hikes").Select(use => use.Action));
        Assert.Equal([("load", "succeeded"), ("load", "succeeded")],
            telemetry.Loads("hikes").Select(load => (load.Action, load.Outcome)));
    }

    [Fact]
    public async Task GroupBy_ShouldLoadTheRowsAsTheyScrollAgain_WhenAVirtualizedGridStopsGrouping()
    {
        var cut = RenderVirtualHikes(["Difficulty"]);
        cut.WaitForAssertion(() => Assert.Equal(3, Lines(cut).Count));
        await ToggleAsync(cut, "Difficulty: Easy");

        cut.Render(parameters => parameters.Add(grid => grid.Groups, []));

        cut.WaitForAssertion(() => Assert.Equal(["Cedar Flats", "Eagle Ridge", "Pine Hollow", "Ridge Loop"],
            Lines(cut).Order()));
        Assert.Equal("6", cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Empty(_requests[^1].Groups);
        Assert.NotNull(_requests[^1].Count);
    }

    [Fact]
    public async Task GroupBy_ShouldKeepTheRows_WhenTheGroupsLoadEndsAfterAVirtualizedGridStopsGrouping()
    {
        var host = Render<AnnouncerHost>();
        _holdTopGroups = true;
        var cut = RenderVirtualHikes(["Difficulty"]);
        cut.WaitForAssertion(() => Assert.Single(_gates));

        cut.Render(parameters => parameters.Add(grid => grid.Groups, []));
        cut.WaitForAssertion(() => Assert.Equal(4, Lines(cut).Count));
        await cut.InvokeAsync(() => _gates[0].SetResult());

        Assert.Equal(["Cedar Flats", "Eagle Ridge", "Pine Hollow", "Ridge Loop"], Lines(cut).Order());
        Assert.Equal("6", cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Empty(cut.FindAll("tbody tr[data-part=empty], tbody tr[data-part=loading]"));
        Assert.DoesNotContain("Nothing to show.", host.Markup);
    }

    [Fact]
    public void GroupBy_ShouldBeOffered_WhenAVirtualizedGridsRowsComeFromAProvider()
    {
        var cut = RenderVirtualHikes([]);

        Assert.NotNull(cut.Find("[data-part=group-by]"));
    }

    [Fact]
    public async Task ScrollToAsync_ShouldScrollToTheRowsPlaceAmongTheLines_WhenItsVirtualizedGroupIsOpen()
    {
        var script = JSInterop.SetupModule("./_content/Trailblazor/data-grid.js")
            .SetupModule("createDataGrid", _ => true);
        script.Mode = JSRuntimeMode.Loose;
        var cut = RenderVirtualHikes(["Difficulty"]);
        cut.WaitForAssertion(() => Assert.Equal(3, Lines(cut).Count));
        await ToggleAsync(cut, "Difficulty: Hard");

        await cut.InvokeAsync(() => cut.Instance.ScrollToAsync(_hikes[1]));

        Assert.Equal(["2", 3], script.Invocations["scrollToRow"].Single().Arguments);
    }

    private IRenderedComponent<TbDataGrid<Hike>> RenderVirtualHikes(IReadOnlyList<string> groups,
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Hike>>>? configure = null) =>
        RenderHikes(groups, parameters =>
        {
            parameters.Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "20rem");
            configure?.Invoke(parameters);
        });

    private static List<string?> RowIndexes(IRenderedComponent<TbDataGrid<Hike>> cut) =>
        [.. cut.FindAll("tbody tr[aria-rowindex]").Select(line => line.GetAttribute("aria-rowindex"))];

    private static Expression<Func<Hike, object?>> Field(Expression<Func<Hike, object?>> field) => field;

    private static void Columns(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbColumn<Hike, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Name));
        builder.AddAttribute(2, nameof(TbColumn<Hike, object?>.Sortable), true);
        builder.AddAttribute(12, nameof(TbColumn<Hike, object?>.Editable), true);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Hike, object?>>(3);
        builder.AddAttribute(4, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Difficulty));
        builder.AddAttribute(5, nameof(TbColumn<Hike, object?>.Groupable), true);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Hike, object?>>(6);
        builder.AddAttribute(7, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Loop));
        builder.AddAttribute(8, nameof(TbColumn<Hike, object?>.Groupable), true);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Hike, object?>>(9);
        builder.AddAttribute(10, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.LengthKm));
        builder.AddAttribute(11, nameof(TbColumn<Hike, object?>.Aggregate), ColumnAggregate.Sum);
        builder.CloseComponent();
    }
}
