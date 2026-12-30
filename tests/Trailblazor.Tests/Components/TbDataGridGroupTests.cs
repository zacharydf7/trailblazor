using System.Globalization;
using System.Linq.Expressions;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging.Abstractions;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDataGridGroupTests : BunitContext
{
    public TbDataGridGroupTests()
    {
        this.AddTrailblazor();
    }

    public enum Difficulty
    {
        Easy,
        Moderate,
        Hard,
    }

    public sealed record Hike(int Id, string Name, Difficulty Difficulty, bool Loop);

    private static IReadOnlyList<Hike> Hikes =>
    [
        new(1, "Pine Hollow", Difficulty.Easy, true),
        new(2, "Eagle Ridge", Difficulty.Hard, false),
        new(3, "Cedar Flats", Difficulty.Easy, false),
        new(4, "Ridge Loop", Difficulty.Moderate, true),
    ];

    [Fact]
    public void Groups_ShouldHeadEachGroupWithItsValueAndCountAndKeepItsRowsSorted_WhenGivenAColumn()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.Sorts, [new GridSort("Name", SortDirection.Ascending)]));

        Assert.Equal(["Difficulty: Easy Rows: 2", "Cedar Flats", "Pine Hollow", "Difficulty: Moderate Rows: 1",
            "Ridge Loop", "Difficulty: Hard Rows: 1", "Eagle Ridge"], Lines(cut));
    }

    [Fact]
    public void GroupTemplate_ShouldDrawEachHeadingFromItsGroupWithItsTotals_WhenGiven()
    {
        var seen = new List<GridGroupContext>();
        var cut = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.GroupTemplate, group => builder =>
            {
                seen.Add(group);
                builder.AddContent(0, $"{group.Text} ({group.Totals["Name"]} hikes)");
            })
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Hike, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Name));
                builder.AddAttribute(2, nameof(TbColumn<Hike, object?>.Aggregate), ColumnAggregate.Count);
                builder.CloseComponent();
                builder.OpenComponent<TbColumn<Hike, object?>>(3);
                builder.AddAttribute(4, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Difficulty));
                builder.AddAttribute(5, nameof(TbColumn<Hike, object?>.Groupable), true);
                builder.CloseComponent();
            })));

        var toggles = cut.FindAll("[data-part=group-toggle]");

        Assert.Equal(["Easy (2 hikes)", "Moderate (1 hikes)", "Hard (1 hikes)"],
            toggles.Select(toggle => toggle.QuerySelector("[data-part=group-content]")!.TextContent.Trim()));
        Assert.Empty(cut.FindAll(".tb-data-grid__group-count"));
        Assert.Contains(new GridGroupContext("Difficulty", Difficulty.Easy, "Easy", 1, 2, true, seen[0].Totals), seen);
        Assert.Empty(cut.FindAll("[data-part=group-totals]"));
    }

    [Fact]
    public async Task CollapseGroupAsync_ShouldFindAHeadingByItsNameAsOneLine_WhenItsTemplateRunsOverSeveralLines()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.GroupTemplate, group => builder => builder.AddMarkupContent(0,
                $"\n    <span aria-hidden=\"true\">#</span>\n    {group.Text}\n    <em>hikes</em>\n")));

        await cut.Tb().Grid("Hikes").CollapseGroupAsync("Easy hikes");

        Assert.Equal("false", cut.FindAll("[data-part=group-toggle]")[0].GetAttribute("aria-expanded"));
    }

    [Fact]
    public void GroupTemplate_ShouldDrawTheHeadings_WhenTheAppSetsItAfterTheFirstRender()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"]));

        cut.Render(parameters => parameters.Add(grid => grid.GroupTemplate,
            group => builder => builder.AddContent(0, $"{group.Text}, {group.Count}")));

        Assert.Equal(["Easy, 2", "Moderate, 1", "Hard, 1"],
            cut.FindAll("[data-part=group-content]").Select(content => content.TextContent.Trim()));
    }

    [Fact]
    public void Groups_ShouldComeLargestFirst_WhenTheirColumnSortsDescending()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.Sorts, [new GridSort("Difficulty", SortDirection.Descending)]));

        Assert.Equal(["Difficulty: Hard Rows: 1", "Difficulty: Moderate Rows: 1", "Difficulty: Easy Rows: 2"],
            cut.FindAll("tr[data-part=group]").Select(Text));
    }

    [Fact]
    public void Groups_ShouldNestInTheOrderGiven_WhenGivenTwoColumns()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Loop", "Difficulty"]));

        Assert.Equal(["Loop: No Rows: 2", "Difficulty: Easy Rows: 1", "Cedar Flats", "Difficulty: Hard Rows: 1",
            "Eagle Ridge", "Loop: Yes Rows: 2", "Difficulty: Easy Rows: 1", "Pine Hollow",
            "Difficulty: Moderate Rows: 1", "Ridge Loop"], Lines(cut));
        Assert.Equal(["1", "2", "2", "1", "2", "2"],
            cut.FindAll("tr[data-part=group]").Select(group => group.GetAttribute("data-level")));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 6)]
    [InlineData(null, 10)]
    public void Groups_ShouldStartOpenDownToTheLevel_WhenGivenExpandedGroupLevels(int? levels, int lines)
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Loop", "Difficulty"])
            .Add(grid => grid.ExpandedGroupLevels, levels));

        Assert.Equal(lines, Lines(cut).Count);
    }

    [Fact]
    public async Task Groups_ShouldStartAgain_WhenTheGroupingOrTheLevelChanges()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.ExpandedGroupLevels, 0));
        await cut.Tb().Grid("Hikes").ExpandGroupAsync("Difficulty: Easy");
        Assert.Equal(5, Lines(cut).Count);

        cut.Render(parameters => parameters.Add(grid => grid.Groups, ["Loop"]));
        Assert.Equal(["Loop: No Rows: 2", "Loop: Yes Rows: 2"], Lines(cut));

        cut.Render(parameters => parameters.Add(grid => grid.ExpandedGroupLevels, 1));
        Assert.Equal(6, Lines(cut).Count);
    }

    [Fact]
    public async Task AllGroups_ShouldOpenAndCloseAtEveryLevel_WhenCalled()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Loop", "Difficulty"]));

        await cut.InvokeAsync(cut.Instance.CollapseAllGroupsAsync);
        Assert.Equal(["Loop: No Rows: 2", "Loop: Yes Rows: 2"], Lines(cut));

        await cut.Tb().Grid("Hikes").ExpandGroupAsync("Loop: No");
        Assert.Equal(["Loop: No Rows: 2", "Difficulty: Easy Rows: 1", "Difficulty: Hard Rows: 1", "Loop: Yes Rows: 2"],
            Lines(cut));

        await cut.InvokeAsync(cut.Instance.ExpandAllGroupsAsync);
        Assert.Equal(10, Lines(cut).Count);
    }

    [Fact]
    public async Task CollapseAllGroupsAsync_ShouldGoToTheLastPageLeftAndTellTheApp_WhenItsPageIsGone()
    {
        List<int> pages = [];
        List<int> savedPages = [];
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.PageSize, 3).Add(grid => grid.Page, 3)
            .Add(grid => grid.PageChanged, (int page) => pages.Add(page))
            .Add(grid => grid.StateChanged, (GridState state) => savedPages.Add(state.Page)));
        Assert.Equal(["Eagle Ridge"], Lines(cut));

        await cut.InvokeAsync(cut.Instance.CollapseAllGroupsAsync);

        Assert.Equal(3, Lines(cut).Count);
        Assert.Equal([1], pages);
        Assert.Equal([1], savedPages);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Page_ShouldStayWhereTheAppPutIt_WhenTheHeadingsMakeThePagesUpToIt(bool inColumnGroup)
    {
        List<int> pages = [];
        var cut = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.PageSize, 3).Add(grid => grid.Page, 3)
            .Add(grid => grid.PageChanged, (int page) => pages.Add(page))
            .Add(grid => grid.ChildContent, inColumnGroup ? GroupedColumns : Columns));

        Assert.Equal(["Eagle Ridge"], Lines(cut));
        Assert.Empty(pages);
    }

    [Fact]
    public void Page_ShouldBeTheLastAndTellTheApp_WhenTheGridStartsPastIt()
    {
        List<int> pages = [];
        List<int> savedPages = [];
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.ExpandedGroupLevels, 0).Add(grid => grid.PageSize, 2).Add(grid => grid.Page, 3)
            .Add(grid => grid.PageChanged, (int page) => pages.Add(page))
            .Add(grid => grid.StateChanged, (GridState state) => savedPages.Add(state.Page)));

        Assert.Equal(["Difficulty: Hard Rows: 1"], Lines(cut));
        Assert.Equal([2], pages);
        Assert.Equal([2], savedPages);
    }

    [Theory]
    [InlineData("refresh")]
    [InlineData("scroll")]
    public void Page_ShouldFollowTheAppsCode_WhenItMovesAsThePageFirstRenders(string how)
    {
        List<int> pages = [];
        Func<TbDataGrid<Hike>, Task> move = how == "refresh" ? grid => grid.RefreshAsync(3)
            : grid => grid.ScrollToAsync(Hikes[1]);

        var cut = Render<HikesPage>(parameters => parameters.Add(page => page.Ready, move)
            .Add(page => page.PageChanged, pages.Add));

        cut.WaitForAssertion(() => Assert.Equal(["Eagle Ridge"],
            Lines(cut.FindComponent<TbDataGrid<Hike>>())));
        Assert.Equal([3], pages);
    }

    [Fact]
    public async Task Page_ShouldFollowTheApp_WhenAStaticPageSetsItAfterAWait()
    {
        await using var renderer = new HtmlRenderer(Services, NullLoggerFactory.Instance);
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(HikesPage.Load)] = (Func<Task<int>>)(async () =>
            {
                await Task.Delay(20, Xunit.TestContext.Current.CancellationToken);
                return 3;
            }),
        });

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<HikesPage>(parameters)).ToHtmlString());

        Assert.Contains("Eagle Ridge", html);
        Assert.DoesNotContain("Pine Hollow", html);
    }

    // An app's page with a grouped grid of three lines a page, which moves the grid once it has rendered or loaded.
    private sealed class HikesPage : ComponentBase
    {
        private TbDataGrid<Hike> _grid = default!;
        private int _page = 1;

        [Parameter]
        public Func<TbDataGrid<Hike>, Task>? Ready { get; set; }

        [Parameter]
        public Func<Task<int>>? Load { get; set; }

        [Parameter]
        public Action<int>? PageChanged { get; set; }

        private IReadOnlyList<Hike> Items { get; } = Hikes;

        private IReadOnlyList<string> Groups { get; } = ["Difficulty"];

        protected override async Task OnInitializedAsync()
        {
            if (Load is not null)
            {
                _page = await Load();
            }
        }

        protected override Task OnAfterRenderAsync(bool firstRender) =>
            firstRender && Ready is not null ? Ready(_grid) : Task.CompletedTask;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbDataGrid<Hike>>(0);
            builder.AddComponentParameter(1, nameof(TbDataGrid<Hike>.Items), Items);
            builder.AddComponentParameter(2, nameof(TbDataGrid<Hike>.AriaLabel), "Hikes");
            builder.AddComponentParameter(3, nameof(TbDataGrid<Hike>.KeySelector),
                (Func<Hike, object>)(hike => hike.Id));
            builder.AddComponentParameter(4, nameof(TbDataGrid<Hike>.Groups), Groups);
            builder.AddComponentParameter(5, nameof(TbDataGrid<Hike>.PageSize), 3);
            builder.AddComponentParameter(6, nameof(TbDataGrid<Hike>.Page), _page);
            builder.AddComponentParameter(7, nameof(TbDataGrid<Hike>.PageChanged),
                EventCallback.Factory.Create<int>(this, page =>
                {
                    _page = page;
                    PageChanged?.Invoke(page);
                }));
            builder.AddComponentParameter(8, nameof(TbDataGrid<Hike>.ChildContent), (RenderFragment)Columns);
            builder.AddComponentReferenceCapture(9, grid => _grid = (TbDataGrid<Hike>)grid);
            builder.CloseComponent();
        }
    }

    // Name on its own, and Difficulty in a column group, which joins the grid a render later.
    private static void GroupedColumns(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbColumn<Hike, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Name));
        builder.CloseComponent();
        builder.OpenComponent<TbColumnGroup<Hike>>(2);
        builder.AddAttribute(3, nameof(TbColumnGroup<Hike>.Title), "Trail");
        builder.AddAttribute(4, nameof(TbColumnGroup<Hike>.ChildContent), (RenderFragment)(inner =>
        {
            inner.OpenComponent<TbColumn<Hike, object?>>(0);
            inner.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Difficulty));
            inner.AddAttribute(2, nameof(TbColumn<Hike, object?>.Groupable), true);
            inner.CloseComponent();
        }));
        builder.CloseComponent();
    }

    [Fact]
    public async Task GroupToggle_ShouldHideItsRowsAndShowThemAgain_WhenClickedTwice()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"]));
        IElement Toggle() => cut.FindAll("[data-part=group-toggle]")[0];

        await Toggle().ClickAsync(new());

        Assert.Equal("false", Toggle().GetAttribute("aria-expanded"));
        Assert.Equal(["Difficulty: Easy Rows: 2", "Difficulty: Moderate Rows: 1", "Ridge Loop",
            "Difficulty: Hard Rows: 1", "Eagle Ridge"], Lines(cut));
        await Toggle().ClickAsync(new());
        Assert.Equal("true", Toggle().GetAttribute("aria-expanded"));
        Assert.Equal(7, Lines(cut).Count);
    }

    [Fact]
    public async Task GroupBy_ShouldOfferTheGroupableColumnsAndGroupInTheOrderPicked_WhenTheUserPicksThem()
    {
        IReadOnlyList<string>? groups = null;
        var cut = RenderHikes(parameters => parameters
            .Add(grid => grid.GroupsChanged, (IReadOnlyList<string> changed) => groups = changed));
        var groupBy = cut.Tb().Select("Group by");
        Assert.Equal(["Difficulty", "Loop"], groupBy.Options);

        await groupBy.ChooseAsync("Loop", "Difficulty");

        Assert.Equal(["Loop", "Difficulty"], groups);
        Assert.Equal("Loop: No Rows: 2", Text(cut.Find("tr[data-part=group]")));
    }

    [Fact]
    public void GroupBy_ShouldNameOnlyTheGroupsThatApply_WhenASavedGroupsColumnIsGone()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Loop", "Region"]));

        Assert.Equal("Loop", cut.Tb().Select("Group by").Text);
    }

    [Fact]
    public async Task GroupBy_ShouldLeaveThePagesFormUnmodified_WhenTheGridIsInsideIt()
    {
        var form = new EditContext(new object());
        var cut = Render<CascadingValue<EditContext>>(parameters => parameters.Add(value => value.Value, form)
            .Add(value => value.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbDataGrid<Hike>>(0);
                builder.AddComponentParameter(1, nameof(TbDataGrid<Hike>.Items), Hikes);
                builder.AddComponentParameter(2, nameof(TbDataGrid<Hike>.AriaLabel), "Hikes");
                builder.AddComponentParameter(3, nameof(TbDataGrid<Hike>.ChildContent), (RenderFragment)Columns);
                builder.CloseComponent();
            })));

        await cut.Tb().Select("Group by").ChooseAsync("Loop");

        Assert.Equal(2, cut.FindAll("tr[data-part=group]").Count);
        Assert.False(form.IsModified());
    }

    [Fact]
    public void GroupBy_ShouldNotShow_WhenNoColumnIsGroupable()
    {
        var cut = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Hike, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Name));
                builder.CloseComponent();
            })));

        Assert.Empty(cut.FindAll("[data-part=group-by]"));
    }

    [Fact]
    public void Groups_ShouldCountHeadingsAmongAPagesRows_WhenPaged()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.PageSize, 3));

        Assert.Equal(["Difficulty: Easy Rows: 2", "Pine Hollow", "Cedar Flats"], Lines(cut));
        Assert.Equal("1–3 of 7", cut.Find("[data-part=summary]").TextContent.Trim());
    }

    [Fact]
    public async Task ScrollToAsync_ShouldOpenTheGroupsHoldingTheRow_WhenTheyAreClosed()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"]));
        await cut.FindAll("[data-part=group-toggle]")[2].ClickAsync(new());
        Assert.DoesNotContain("Eagle Ridge", Lines(cut));

        _ = cut.InvokeAsync(() => cut.Instance.ScrollToAsync(Hikes[1]));

        cut.WaitForAssertion(() => Assert.Contains("Eagle Ridge", Lines(cut)));
        Assert.Equal("true", cut.FindAll("[data-part=group-toggle]")[2].GetAttribute("aria-expanded"));
    }

    [Fact]
    public void ScrollToAsync_ShouldOpenTheGroupsHoldingTheRow_WhenEveryGroupStartsClosed()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Loop", "Difficulty"])
            .Add(grid => grid.ExpandedGroupLevels, 0));

        _ = cut.InvokeAsync(() => cut.Instance.ScrollToAsync(Hikes[1]));

        cut.WaitForAssertion(() => Assert.Equal(["Loop: No Rows: 2", "Difficulty: Easy Rows: 1",
            "Difficulty: Hard Rows: 1", "Eagle Ridge", "Loop: Yes Rows: 2"], Lines(cut)));
    }

    [Fact]
    public async Task ScrollToAsync_ShouldDrawTheRowsOfTheGroupsItOpens_WhenTheRowsAreVirtualized()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "20rem"));
        await cut.FindAll("[data-part=group-toggle]")[2].ClickAsync(new());

        await cut.InvokeAsync(() => cut.Instance.ScrollToAsync(Hikes[1]));

        Assert.Equal("true", cut.FindAll("[data-part=group-toggle]")[2].GetAttribute("aria-expanded"));
        Assert.Contains("Eagle Ridge", Lines(cut));
    }

    [Fact]
    public void Groups_ShouldTurnTheRowsHandlesOff_WhenRowsCouldOtherwiseMove()
    {
        List<Hike> hikes = [.. Hikes];
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.OnMove, (SortableMove<Hike> move) => move.ApplyTo(hikes)));

        Assert.Single(cut.FindAll("[data-part=order]"));
        Assert.All(cut.FindAll("[data-part=handle] [aria-haspopup=menu]"),
            trigger => Assert.Equal("true", trigger.GetAttribute("aria-disabled")));
    }

    [Fact]
    public void Groups_ShouldNameAGroupWithoutAValue_WhenItsRowsHaveNone()
    {
        var cut = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.Groups, ["Kind"])
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Hike, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Name));
                builder.CloseComponent();
                builder.OpenComponent<TbTemplateColumn<Hike>>(2);
                builder.AddAttribute(3, nameof(TbTemplateColumn<Hike>.Title), "Kind");
                builder.AddAttribute(4, nameof(TbTemplateColumn<Hike>.Groupable), true);
                builder.AddAttribute(5, nameof(TbTemplateColumn<Hike>.GroupBy),
                    (Func<Hike, object?>)(hike => hike.Loop ? "Loop" : null));
                builder.CloseComponent();
            })));

        Assert.Equal(["Kind: None Rows: 2", "Kind: Loop Rows: 2"], cut.FindAll("tr[data-part=group]").Select(Text));
    }

    [Fact]
    public void Groups_ShouldPlaceHeadingsAmongTheRows_WhenTheRowsAreVirtualized()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "20rem"));

        Assert.Equal("8", cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Equal(["2", "3", "4"], cut.FindAll("tbody tr").Where(row => row.HasAttribute("aria-rowindex")).Take(3)
            .Select(row => row.GetAttribute("aria-rowindex")));
        Assert.Equal("group", cut.Find("tbody tr[aria-rowindex='2']").GetAttribute("data-part"));
    }

    [Fact]
    public async Task Groups_ShouldNumberTheHeadingsAgain_WhenAGroupOnAPagedGridCloses()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.PageSize, 10));

        await cut.FindAll("[data-part=group-toggle]")[0].ClickAsync(new());

        Assert.Equal(["2", "3"], cut.FindAll("tr[data-part=group]").Take(2)
            .Select(row => row.GetAttribute("aria-rowindex")));
    }

    [Fact]
    public async Task Groups_ShouldShowOnlyTheirHeadings_WhenEveryGroupIsClosed()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"]));

        foreach (var at in Enumerable.Range(0, 3))
        {
            await cut.FindAll("[data-part=group-toggle]")[at].ClickAsync(new());
        }

        Assert.Equal(3, Lines(cut).Count);
        Assert.Empty(cut.FindAll("[data-part=empty]"));
    }

    [Fact]
    public async Task Filter_ShouldSayHowManyRowsItLeaves_WhenTheRowsAreGrouped()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"]), filterable: true);

        await cut.Tb().Grid("Hikes").FilterAsync("Name", "ridge");

        announcer.WaitForAssertion(() =>
            Assert.Equal("Rows shown: 2.", announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public async Task Groups_ShouldKeepGroupsApart_WhenTheirValuesDifferButLookAlike()
    {
        var cut = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.Groups, ["Note"])
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Hike, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Name));
                builder.CloseComponent();
                builder.OpenComponent<TbTemplateColumn<Hike>>(2);
                builder.AddAttribute(3, nameof(TbTemplateColumn<Hike>.Title), "Note");
                builder.AddAttribute(4, nameof(TbTemplateColumn<Hike>.Groupable), true);
                builder.AddAttribute(5, nameof(TbTemplateColumn<Hike>.GroupBy),
                    (Func<Hike, object?>)(hike => hike.Id switch { 1 => null, 2 => "", _ => "Steep" }));
                builder.CloseComponent();
            })));

        await cut.FindAll("[data-part=group-toggle]")[0].ClickAsync(new());

        Assert.Equal(["false", "true", "true"],
            cut.FindAll("[data-part=group-toggle]").Select(toggle => toggle.GetAttribute("aria-expanded")));
        Assert.Equal(["Note: None Rows: 1", "Note: Rows: 1", "Eagle Ridge", "Note: Steep Rows: 2", "Cedar Flats",
            "Ridge Loop"], Lines(cut));
    }

    [Fact]
    public void Groups_ShouldGroupByTheTextCellsShow_WhenTheColumnHasAFormat()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("en-US");
        try
        {
            var cut = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
                .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.Groups, ["Size"])
                .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<TbColumn<Hike, object?>>(0);
                    builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Id * 0.4));
                    builder.AddAttribute(2, nameof(TbColumn<Hike, object?>.Title), "Size");
                    builder.AddAttribute(3, nameof(TbColumn<Hike, object?>.Format), "N0");
                    builder.AddAttribute(4, nameof(TbColumn<Hike, object?>.Groupable), true);
                    builder.CloseComponent();
                })));

            Assert.Equal(["Size: 0 Rows: 1", "Size: 1 Rows: 2", "Size: 2 Rows: 1"],
                cut.FindAll("tr[data-part=group]").Select(Text));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public async Task Groups_ShouldPlaceEachRowAnew_WhenAGroupOfVirtualizedRowsCloses()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "20rem"));

        await cut.FindAll("[data-part=group-toggle]")[0].ClickAsync(new());

        Assert.Equal("6", cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Equal("4", cut.Find("tr[data-key='4']").GetAttribute("aria-rowindex"));
        Assert.Equal("6", cut.Find("tr[data-key='2']").GetAttribute("aria-rowindex"));
    }

    private static string Text(IElement element) => string.Join(" ", element.TextContent.Split(
        (char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // Each line's text: a heading's, or a row's first cell.
    private static List<string> Lines(IRenderedComponent<TbDataGrid<Hike>> cut) =>
        [.. cut.FindAll("tbody tr[data-part=group], tbody tr[data-part=row]").Select(line =>
            line.GetAttribute("data-part") == "group" ? Text(line) : line.QuerySelector("td[data-column=Name]")!
                .TextContent)];

    private static Expression<Func<Hike, object?>> Field(Expression<Func<Hike, object?>> field) => field;

    [Fact]
    public void Render_ShouldAddPartClassesAndDrawTheRowsAgain_WhenClassesAreSetLater()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Groups, ["Difficulty"])
            .Add(grid => grid.PageSize, 2));

        cut.Render(parameters => parameters.Add(grid => grid.Classes, new DataGridClasses
        {
            Toolbar = "my-toolbar", Header = "my-header", Row = "my-row", Cell = "my-cell", Group = "my-group",
            Pager = "my-pager",
        }));

        Assert.Contains("my-toolbar", cut.Find("[data-part=toolbar]").ClassList);
        Assert.All(cut.FindAll("th[data-column]"), header => Assert.Contains("my-header", header.ClassList));
        Assert.All(cut.FindAll("tr[data-part=row]"), row => Assert.Contains("my-row", row.ClassList));
        Assert.All(cut.FindAll("tr[data-part=row] td[data-column]"),
            cell => Assert.Contains("my-cell", cell.ClassList));
        Assert.All(cut.FindAll("tr[data-part=group]"), group => Assert.Contains("my-group", group.ClassList));
        Assert.Contains("my-pager", cut.Find("[data-part=pager]").ClassList);
        Assert.NotEmpty(cut.FindAll("tr[data-part=row]"));
        Assert.NotEmpty(cut.FindAll("tr[data-part=group]"));
    }

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Hike>>>? configure = null, bool filterable = false) =>
        Render<TbDataGrid<Hike>>(parameters =>
        {
            parameters.Add(grid => grid.Items, Hikes).Add(grid => grid.AriaLabel, "Hikes")
                .Add(grid => grid.KeySelector, hike => hike.Id)
                .Add(grid => grid.ChildContent, (RenderFragment)(builder => Columns(builder, filterable)));
            configure?.Invoke(parameters);
        });

    private static void Columns(RenderTreeBuilder builder) => Columns(builder, filterable: false);

    private static void Columns(RenderTreeBuilder builder, bool filterable)
    {
        builder.OpenComponent<TbColumn<Hike, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Name));
        builder.AddAttribute(2, nameof(TbColumn<Hike, object?>.Sortable), true);
        builder.AddAttribute(10, nameof(TbColumn<Hike, object?>.Filterable), filterable);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Hike, object?>>(3);
        builder.AddAttribute(4, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Difficulty));
        builder.AddAttribute(5, nameof(TbColumn<Hike, object?>.Groupable), true);
        builder.AddAttribute(6, nameof(TbColumn<Hike, object?>.Sortable), true);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Hike, object?>>(7);
        builder.AddAttribute(8, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Loop));
        builder.AddAttribute(9, nameof(TbColumn<Hike, object?>.Groupable), true);
        builder.CloseComponent();
    }
}
