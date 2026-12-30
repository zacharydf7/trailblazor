using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbActionColumnTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;
    private int _sequence;

    public TbActionColumnTests()
    {
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/action-column.js");
        _module.SetupModule("attachActionColumn", _ => true).Mode = JSRuntimeMode.Loose;
    }

    public sealed record Hike(int Id, string Name, bool Archived = false);

    private static readonly Hike[] Hikes = [new(1, "Cedar Flats"), new(2, "Fern Gully", Archived: true)];

    [Fact]
    public void Render_ShouldNameEachRowsActionsForTheRow_WhenCalled()
    {
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Delete"));

        var actions = Actions(cut, "1");
        Assert.Equal("toolbar", actions.GetAttribute("role"));
        Assert.Equal("Actions for Cedar Flats", actions.GetAttribute("aria-label"));
        Assert.Equal(["Edit Cedar Flats", "Delete Cedar Flats"],
            actions.QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")));
        Assert.Equal(["Edit", "Delete"],
            actions.QuerySelectorAll("button").Select(button => button.TextContent.Trim()));
    }

    [Fact]
    public void Render_ShouldMakeTheFirstActionThatIsOnTheRowsOnlyTabStop_WhenCalled()
    {
        var cut = RenderGrid(Hikes, Action("Restore", disabled: hike => !hike.Archived), Action("Edit"),
            Action("Delete"));

        Assert.Equal(["-1", "0", "-1"], TabIndexes(cut, "1"));
        Assert.Equal(["0", "-1", "-1"], TabIndexes(cut, "2"));
        Assert.NotNull(Actions(cut, "1").QuerySelector("button[aria-label='Restore Cedar Flats']")!
            .GetAttribute("disabled"));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    public async Task DisabledReason_ShouldBeReadForTheRowsTheActionIsOffIn_WhenItIsAButtonOrInTheMenu(int fit)
    {
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Restore", disabled: hike => !hike.Archived,
            reason: hike => $"{hike.Name} isn't archived."));
        await FitAsync(cut, fit);
        var grid = cut.Tb().Grid("Hikes");

        Assert.Equal([null, "Cedar Flats isn't archived."],
            (await grid.RowActionsAsync("Cedar Flats")).Select(action => action.DisabledReason));
        Assert.Equal([null, null], (await grid.RowActionsAsync("Fern Gully")).Select(action => action.DisabledReason));
        await Assert.ThrowsAsync<InvalidOperationException>(() => grid.ChooseRowActionAsync("Cedar Flats", "Restore"));
    }

    [Fact]
    public void Render_ShouldMakeAnActionWithAReasonTheRowsTabStop_WhenItIsTheFirst()
    {
        var cut = RenderGrid(Hikes, Action("Restore", disabled: hike => !hike.Archived, reason: _ => "Not archived."),
            Action("Edit"));

        Assert.Equal(["0", "-1"], TabIndexes(cut, "1"));
        var restore = Actions(cut, "1").QuerySelector("button")!;
        Assert.Equal((false, "true"), (restore.HasAttribute("disabled"), restore.GetAttribute("aria-disabled")));
    }

    [Fact]
    public async Task Fit_ShouldMoveTheActionsThatDontFitIntoAMenuNamedForTheRow_WhenTheScriptReportsIt()
    {
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Copy"), Action("Delete"));

        await FitAsync(cut, 1);

        var actions = Actions(cut, "1");
        Assert.Equal(["Edit Cedar Flats", "More actions for Cedar Flats"],
            actions.QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")));
        Assert.Equal(["0", "-1"], TabIndexes(cut, "1"));
    }

    [Fact]
    public async Task Fit_ShouldMoveAnActionThatJoinsLaterIntoTheMenu_WhenEveryActionFitBeforeIt()
    {
        var joined = false;
        RenderFragment later = builder =>
        {
            if (joined)
            {
                builder.AddContent(0, Action("Delete"));
            }
        };
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Copy"), later);
        await MeasureAsync(cut, [10, 10], 25);

        joined = true;
        cut.Render();

        Assert.Equal(["Edit Cedar Flats", "Copy Cedar Flats", "More actions for Cedar Flats"],
            Actions(cut, "1").QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")));
    }

    [Fact]
    public async Task Fit_ShouldMakeTheMenuTheRowsTabStop_WhenNoActionShownIsOn()
    {
        var cut = RenderGrid(Hikes, Action("Edit", disabled: _ => true), Action("Delete"));

        await FitAsync(cut, 1);

        Assert.Equal(["-1", "0"], TabIndexes(cut, "1"));
    }

    [Fact]
    public async Task Fit_ShouldKeepAnActionsToneInTheMenu_WhenItIsntPrimary()
    {
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Copy"), Action("Delete", tone: Tone.Danger));

        await FitAsync(cut, 1);

        var menu = cut.Tb().Menu("More actions for Cedar Flats");
        Assert.Equal((null, Tone.Danger), (menu.Tone("Copy Cedar Flats"), menu.Tone("Delete Cedar Flats")));
    }

    [Fact]
    public async Task Fit_ShouldGiveAHiddenActionsRoomToTheNextOnes_WhenTheRowHidesItsFirstAction()
    {
        var cut = RenderGrid(Hikes, Action("Cancel", visible: hike => !hike.Archived), Action("Outputs"),
            Action("Report"));

        await MeasureAsync(cut, [10, 10, 10], 20);

        Assert.Equal(["Cancel Cedar Flats", "More actions for Cedar Flats"],
            Actions(cut, "1").QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")));
        Assert.Equal(["Outputs Fern Gully", "Report Fern Gully"],
            Actions(cut, "2").QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")));
    }

    [Fact]
    public async Task Fit_ShouldFitEachRowsOwnActionsByTheirWidths_WhenTheyDiffer()
    {
        var cut = RenderGrid(Hikes, Action("Restore everything", visible: hike => !hike.Archived), Action("Edit"),
            Action("Copy"));

        await MeasureAsync(cut, [100, 10, 10], 30);

        Assert.Equal(["More actions for Cedar Flats"],
            Actions(cut, "1").QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")));
        Assert.Equal(["0"], TabIndexes(cut, "1"));
        Assert.Equal(["Edit Fern Gully", "Copy Fern Gully"],
            Actions(cut, "2").QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")));
    }

    [Fact]
    public async Task Measure_ShouldMarkItShownWithoutDrawingTheRowsAgain_WhenNoRowFitsDifferently()
    {
        var reads = 0;
        var cut = RenderGrid(Hikes, Action("Edit", visible: _ => ++reads > 0), Action("Copy"), Action("Delete"));
        await MeasureAsync(cut, [10, 10, 10], 20);
        var drawn = reads;

        await MeasureAsync(cut, [10, 10, 10], 22);

        Assert.Equal(drawn, reads);
        Assert.Equal("2", cut.Find("[data-part=actions-ruler]").GetAttribute("data-shown"));
        await MeasureAsync(cut, [10, 10, 10], 30);
        Assert.True(reads > drawn);
        Assert.Equal(3, Actions(cut, "1").QuerySelectorAll("button").Length);
    }

    [Fact]
    public async Task Measure_ShouldBeLeftForTheNextOne_WhenItHasAWidthForADifferentNumberOfActions()
    {
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Copy"), Action("Delete"));

        await MeasureAsync(cut, [10, 10], 10);

        Assert.Equal("0", cut.Find("[data-part=actions-ruler]").GetAttribute("data-shown"));
        Assert.Equal(3, Actions(cut, "1").QuerySelectorAll("button").Length);
    }

    [Fact]
    public async Task Fit_ShouldLeaveAGapAfterEachActionButTheLast_WhenTheScriptReportsOne()
    {
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Delete"));

        await MeasureAsync(cut, [10, 10], 24, gap: 4);
        Assert.Equal(["Edit Cedar Flats", "Delete Cedar Flats"],
            Actions(cut, "1").QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")));

        await MeasureAsync(cut, [10, 10], 23, gap: 4);
        Assert.Equal(["Edit Cedar Flats", "More actions for Cedar Flats"],
            Actions(cut, "1").QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")));
    }

    [Fact]
    public async Task Variant_ShouldDrawTheButtonsAndTheRulerInIt_WhenGiven()
    {
        var cut = RenderGrid(Hikes, new DataGridLabels(), Variant.Outlined, Action("Edit"), Action("Delete"));

        await FitAsync(cut, 1);

        Assert.Equal(2, Actions(cut, "1").QuerySelectorAll("button").Length);
        Assert.All(Actions(cut, "1").QuerySelectorAll("button"),
            button => Assert.Contains("tb-button--outlined", button.ClassList));
        Assert.All(cut.FindAll("[data-part=actions-ruler] :is([data-ruler-action], [data-ruler-more])"),
            button => Assert.Contains("tb-button--outlined", button.ClassList));
    }

    [Fact]
    public void Visible_ShouldLeaveTheActionOutOfARow_WhenItReturnsFalse()
    {
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Restore", visible: hike => hike.Archived));

        Assert.Equal(["Edit"],
            Actions(cut, "1").QuerySelectorAll("button").Select(button => button.TextContent.Trim()));
        Assert.Equal(["Edit", "Restore"],
            Actions(cut, "2").QuerySelectorAll("button").Select(button => button.TextContent.Trim()));
    }

    [Fact]
    public async Task OnClick_ShouldGetTheRowsItem_WhenTheActionsButtonIsClicked()
    {
        Hike? edited = null;
        var cut = RenderGrid(Hikes, Action("Edit", onClick: hike => edited = hike));

        await Actions(cut, "2").QuerySelector("button")!.ClickAsync(new MouseEventArgs { Detail = 1 });

        Assert.Equal(Hikes[1], edited);
    }

    [Fact]
    public async Task ChooseRowActionAsync_ShouldClickTheRowsButton_WhenTheActionShowsAsAButton()
    {
        Hike? deleted = null;
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Delete", onClick: hike => deleted = hike));

        await cut.Tb().Grid("Hikes").ChooseRowActionAsync("Fern Gully", "Delete");

        Assert.Equal(Hikes[1], deleted);
    }

    [Fact]
    public async Task ChooseRowActionAsync_ShouldChooseFromTheRowsMenu_WhenTheActionFoldedIntoIt()
    {
        Hike? deleted = null;
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Copy"), Action("Delete", onClick: hike => deleted = hike));
        await FitAsync(cut, 1);

        await cut.Tb().Grid("Hikes").ChooseRowActionAsync("Fern Gully", "Delete");

        Assert.Equal(Hikes[1], deleted);
    }

    [Fact]
    public async Task ChooseRowActionAsync_ShouldLookInEachColumnsMenu_WhenTheGridHasTwoActionColumns()
    {
        Hike? archived = null;
        var cut = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                Column("Edits", Action("Edit"), Action("Copy"));
                Column("Others", Action("Share"), Action("Archive", onClick: hike => archived = hike));

                void Column(string title, params RenderFragment[] actions)
                {
                    builder.OpenComponent<TbActionColumn<Hike>>(0);
                    builder.AddComponentParameter(1, nameof(TbActionColumn<Hike>.Title), title);
                    builder.AddComponentParameter(2, nameof(TbActionColumn<Hike>.ChildContent),
                        (RenderFragment)(content =>
                        {
                            foreach (var action in actions)
                            {
                                content.AddContent(0, action);
                            }
                        }));
                    builder.CloseComponent();
                }
            })));
        foreach (var invocation in _module.Invocations["attachActionColumn"])
        {
            await MeasureAsync(cut, invocation.Arguments[1], [10, 10], 15);
        }

        await cut.Tb().Grid("Hikes").ChooseRowActionAsync(GridRowMatch.Key("2"), "Archive");

        Assert.Equal(Hikes[1], archived);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(1)]
    public async Task ChooseRowActionAsync_ShouldThrow_WhenTheActionIsOffForTheRow(int fit)
    {
        var restored = false;
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Copy"),
            Action("Restore", disabled: hike => !hike.Archived, onClick: _ => restored = true));
        await FitAsync(cut, fit);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().Grid("Hikes").ChooseRowActionAsync("Cedar Flats", "Restore"));

        Assert.Contains("is off", error.Message);
        Assert.False(restored);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(1)]
    public async Task ChooseRowActionAsync_ShouldThrow_WhenTheRowShowsNoSuchAction(int fit)
    {
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Copy"), Action("Delete", visible: hike => hike.Archived));
        await FitAsync(cut, fit);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().Grid("Hikes").ChooseRowActionAsync("Cedar Flats", "Delete"));

        Assert.Contains("shows no action labeled \"Delete\"", error.Message);
    }

    [Fact]
    public void Loading_ShouldShowABusyButtonUnderItsLoadingLabel_WhenItReturnsTrueForTheRow()
    {
        var cut = RenderGrid(Hikes, Action("Edit"),
            Action("Outputs", loading: hike => hike.Archived, loadingLabel: "Zipping outputs"));

        var loading = Actions(cut, "2").QuerySelectorAll("button")[1];
        Assert.Equal(["true", "Zipping outputs Fern Gully", "Zipping outputs"],
            [loading.GetAttribute("aria-busy"), loading.GetAttribute("aria-label"), loading.TextContent.Trim()]);
        Assert.NotNull(loading.QuerySelector("[data-part=spinner]"));
        var idle = Actions(cut, "1").QuerySelectorAll("button")[1];
        Assert.Equal([null, "Outputs Cedar Flats"], [idle.GetAttribute("aria-busy"), idle.GetAttribute("aria-label")]);
    }

    [Fact]
    public async Task Click_ShouldKeepTheActionsLabel_WhenItRunsForALongTimeButLoadingIsNotSet()
    {
        var time = new FakeTimeProvider();
        Services.AddSingleton<TimeProvider>(time);
        var work = new TaskCompletionSource();
        var cut = RenderGrid(Hikes, Action("Outputs", loadingLabel: "Zipping outputs", work: _ => work.Task));
        IElement Outputs() => Actions(cut, "1").QuerySelector("button")!;

        var click = Outputs().ClickAsync(new MouseEventArgs());
        time.Advance(TimeSpan.FromSeconds(1));

        cut.WaitForAssertion(() => Assert.Equal("true", Outputs().GetAttribute("aria-busy")));
        Assert.Equal(["Outputs Cedar Flats", "Outputs"],
            [Outputs().GetAttribute("aria-label"), Outputs().TextContent.Trim()]);
        await cut.InvokeAsync(work.SetResult);
        await click;
    }

    [Theory]
    [InlineData(3)]
    [InlineData(1)]
    public async Task RowActionsAsync_ShouldReportEachActionsLabelAndState_WhenTheRowShowsThemAsButtonsOrInAMenu(
        int fit)
    {
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Restore", disabled: hike => !hike.Archived),
            Action("Outputs", loading: hike => hike.Archived, loadingLabel: "Zipping outputs"));
        await FitAsync(cut, fit);

        var actions = await cut.Tb().Grid("Hikes").RowActionsAsync(GridRowMatch.Key("2"));

        Assert.Equal([new("Edit", false, false), new("Restore", false, false),
            new RowActionInfo("Zipping outputs", false, true)], actions);
        Assert.Equal(new RowActionInfo("Restore", true, false),
            (await cut.Tb().Grid("Hikes").RowActionsAsync(GridRowMatch.Key("1")))[1]);
    }

    [Theory]
    [InlineData(3, "Zipping outputs")]
    [InlineData(1, "Zipping outputs")]
    [InlineData(3, "Outputs")]
    [InlineData(1, "Outputs")]
    public async Task ChooseRowActionAsync_ShouldThrow_WhenTheActionIsLoadingForTheRow(int fit, string label)
    {
        var zipped = false;
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Copy"), Action("Outputs", loading: hike => hike.Archived,
            loadingLabel: "Zipping outputs", onClick: _ => zipped = true));
        await FitAsync(cut, fit);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().Grid("Hikes").ChooseRowActionAsync("Fern Gully", label));

        Assert.Contains("is loading", error.Message);
        Assert.False(zipped);
    }

    [Fact]
    public void Ruler_ShouldMeasureBothLooksOfAnActionThatCanLoad_WhenCalled()
    {
        var cut = RenderGrid(Hikes, Action("Edit"), Action("Outputs", loading: _ => false, loadingLabel: "Zipping"));

        var measured = cut.FindAll("[data-part=actions-ruler] [data-ruler-action]");

        Assert.Equal(["Edit", "OutputsZipping"], measured.Select(action => action.TextContent.Replace(" ", "")
            .Replace("\n", "").Replace("\r", "")));
        Assert.Equal("true", measured[1].QuerySelectorAll("button")[1].GetAttribute("aria-busy"));
    }

    [Fact]
    public async Task Labels_ShouldWordTheRowsActionsAndItsMenu_WhenGiven()
    {
        var labels = new DataGridLabels
        {
            RowActions = "Do with {0}", MoreRowActions = "Other things for {0}", RowAction = "{1}: {0}",
        };
        var cut = RenderGrid(Hikes, labels, Action("Edit"), Action("Delete"));

        await FitAsync(cut, 1);

        var actions = Actions(cut, "1");
        Assert.Equal("Do with Cedar Flats", actions.GetAttribute("aria-label"));
        Assert.Equal(["Cedar Flats: Edit", "Other things for Cedar Flats"],
            actions.QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")));
    }

    [Fact]
    public void Render_ShouldAttachOneScriptForTheColumn_WhenTheGridHasManyRows()
    {
        var hikes = Enumerable.Range(1, 100).Select(id => new Hike(id, $"Hike {id}")).ToArray();

        var cut = RenderGrid(hikes, Action("Edit"), Action("Delete"));

        Assert.Equal(100, cut.FindAll("[data-part=actions]").Count);
        Assert.Single(_module.Invocations["attachActionColumn"]);
        Assert.Single(cut.FindAll("[data-part=actions-ruler]"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenAnActionHasNoLabel()
    {
        var error = Assert.Throws<InvalidOperationException>(() => RenderGrid(Hikes, Action("")));

        Assert.Contains("Label", error.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheColumnIsGivenACellTemplate()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbDataGrid<Hike>>(parameters => parameters
            .Add(grid => grid.Items, Hikes).Add(grid => grid.AriaLabel, "Hikes")
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbActionColumn<Hike>>(0);
                builder.AddComponentParameter(1, nameof(TbActionColumn<Hike>.Title), "Actions");
                builder.AddComponentParameter(2, nameof(TbActionColumn<Hike>.CellTemplate),
                    (RenderFragment<Hike>)(hike => text => text.AddContent(0, hike.Name)));
                builder.CloseComponent();
            }))));

        Assert.Contains("CellTemplate", error.Message);
    }

    private static RenderFragment Action(string label, Func<Hike, bool>? disabled = null,
        Func<Hike, bool>? visible = null, Action<Hike>? onClick = null, Func<Hike, bool>? loading = null,
        string? loadingLabel = null, Tone tone = Tone.Primary, Func<Hike, string?>? reason = null,
        Func<Hike, Task>? work = null) => builder =>
    {
        builder.OpenComponent<TbRowAction<Hike>>(0);
        builder.AddComponentParameter(1, nameof(TbRowAction<Hike>.Label), label);
        builder.AddComponentParameter(2, nameof(TbRowAction<Hike>.Disabled), disabled);
        builder.AddComponentParameter(3, nameof(TbRowAction<Hike>.Visible), visible);
        builder.AddComponentParameter(4, nameof(TbRowAction<Hike>.OnClick),
            work is null ? EventCallback.Factory.Create<Hike>(new object(), hike => onClick?.Invoke(hike))
                : EventCallback.Factory.Create(new object(), work));
        builder.AddComponentParameter(5, nameof(TbRowAction<Hike>.Loading), loading);
        builder.AddComponentParameter(6, nameof(TbRowAction<Hike>.LoadingLabel), loadingLabel);
        builder.AddComponentParameter(7, nameof(TbRowAction<Hike>.Tone), tone);
        builder.AddComponentParameter(8, nameof(TbRowAction<Hike>.DisabledReason), reason);
        builder.CloseComponent();
    };

    private IRenderedComponent<TbDataGrid<Hike>> RenderGrid(Hike[] hikes, params RenderFragment[] actions) =>
        RenderGrid(hikes, new DataGridLabels(), actions);

    private IRenderedComponent<TbDataGrid<Hike>> RenderGrid(Hike[] hikes, DataGridLabels labels,
        params RenderFragment[] actions) => RenderGrid(hikes, labels, Variant.Text, actions);

    private IRenderedComponent<TbDataGrid<Hike>> RenderGrid(Hike[] hikes, DataGridLabels labels, Variant variant,
        params RenderFragment[] actions) =>
        Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.Labels, labels).Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Hike, string>>(0);
                builder.AddComponentParameter(1, nameof(TbColumn<Hike, string>.Field),
                    (System.Linq.Expressions.Expression<Func<Hike, string>>)(hike => hike.Name));
                builder.CloseComponent();
                builder.OpenComponent<TbActionColumn<Hike>>(2);
                builder.AddComponentParameter(3, nameof(TbActionColumn<Hike>.Title), "Actions");
                builder.AddComponentParameter(4, nameof(TbActionColumn<Hike>.Variant), variant);
                builder.AddComponentParameter(5, nameof(TbActionColumn<Hike>.ChildContent),
                    (RenderFragment)(content =>
                    {
                        foreach (var action in actions)
                        {
                            content.AddContent(0, action);
                        }
                    }));
                builder.CloseComponent();
            })));

    // Measures each of the column's actions 10 pixels wide, with room for the first `fit` of them beside the menu.
    private Task FitAsync(IRenderedComponent<TbDataGrid<Hike>> cut, int fit)
    {
        var count = cut.FindAll("[data-part=actions-ruler] [data-ruler-action]").Count;
        return MeasureAsync(cut, _module.Invocations["attachActionColumn"].Single().Arguments[1],
            Enumerable.Repeat(10.0, count).ToArray(), fit * 10 + (fit < count ? 5 : 0));
    }

    // Reports a measure as the script does, with a 5-pixel menu button and no gap unless given one.
    private Task MeasureAsync(IRenderedComponent<TbDataGrid<Hike>> cut, object? listener, double[] widths,
        double room, double gap = 0) => cut.InvokeAsync(() => ((DotNetObjectReference<ActionFitListener>)listener!)
        .Value.OnMeasure(++_sequence, widths, 5, gap, room));

    private Task MeasureAsync(IRenderedComponent<TbDataGrid<Hike>> cut, double[] widths, double room,
        double gap = 0) => MeasureAsync(cut, _module.Invocations["attachActionColumn"].Single().Arguments[1], widths,
        room, gap);

    private static AngleSharp.Dom.IElement Actions(IRenderedComponent<TbDataGrid<Hike>> cut, string key) =>
        cut.Find($"tr[data-key='{key}'] [data-part=actions]");

    private static IEnumerable<string?> TabIndexes(IRenderedComponent<TbDataGrid<Hike>> cut, string key) =>
        Actions(cut, key).QuerySelectorAll("button").Select(button => button.GetAttribute("tabindex"));
}
