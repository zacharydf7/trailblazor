using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDataGridColumnMenuTests : BunitContext
{
    public TbDataGridColumnMenuTests()
    {
        this.AddTrailblazor();
    }

    public sealed record Hike(int Id, string Name, string Region, double LengthKm);

    private static IReadOnlyList<Hike> Hikes =>
    [
        new(1, "Pine Hollow", "North ridge", 6.4),
        new(2, "Eagle Ridge", "North ridge", 14.2),
        new(3, "Cedar Flats", "River valley", 3.1),
    ];

    private List<GridState> States { get; } = [];

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Hike>>>? configure = null) =>
        Render<TbDataGrid<Hike>>(parameters =>
        {
            parameters.Add(grid => grid.Items, Hikes).Add(grid => grid.AriaLabel, "Hikes")
                .Add(grid => grid.KeySelector, hike => hike.Id).Add(grid => grid.HideableColumns, true)
                .Add(grid => grid.StateChanged, (GridState next) => States.Add(next))
                .Add(grid => grid.ChildContent, (RenderFragment)Columns);
            configure?.Invoke(parameters);
        });

    private static void Columns(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbColumn<Hike, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field),
            (Expression<Func<Hike, object?>>)(hike => hike.Name));
        builder.AddAttribute(8, nameof(TbColumn<Hike, object?>.Sortable), true);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Hike, object?>>(2);
        builder.AddAttribute(3, nameof(TbColumn<Hike, object?>.Field),
            (Expression<Func<Hike, object?>>)(hike => hike.Region));
        builder.AddAttribute(4, nameof(TbColumn<Hike, object?>.Groupable), true);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Hike, object?>>(5);
        builder.AddAttribute(6, nameof(TbColumn<Hike, object?>.Field),
            (Expression<Func<Hike, object?>>)(hike => hike.LengthKm));
        builder.AddAttribute(7, nameof(TbColumn<Hike, object?>.Sortable), true);
        builder.CloseComponent();
    }

    private static IReadOnlyList<string> Items(IRenderedComponent<TbDataGrid<Hike>> cut, string column) =>
        [.. cut.Find($"th[data-column={column}] [data-part=column-menu]").QuerySelectorAll("[role=menuitem]")
            .Select(item => item.TextContent.Trim())];

    private static bool IsOff(IRenderedComponent<TbDataGrid<Hike>> cut, string column, string item) =>
        cut.Find($"th[data-column={column}] [data-part=column-menu]").QuerySelectorAll("[role=menuitem]")
            .Single(each => each.TextContent.Trim() == item).GetAttribute("aria-disabled") == "true";

    private static IReadOnlyList<string?> Headers(IRenderedComponent<TbDataGrid<Hike>> cut) =>
        [.. cut.FindAll("thead th[data-column]").Select(header => header.GetAttribute("data-column"))];

    private static IReadOnlyList<string> Names(IRenderedComponent<TbDataGrid<Hike>> cut) =>
        [.. cut.FindAll("tbody tr[data-key] td[data-column=Name]").Select(cell => cell.TextContent.Trim())];

    [Fact]
    public void ColumnMenu_ShouldOfferSortAndGroupOnlyForColumnsThatAllowThem_WhenOpened()
    {
        var cut = RenderHikes();

        Assert.Equal(["Hide Name", "Sort Name ascending", "Sort Name descending"], Items(cut, "Name"));
        Assert.Equal(["Hide Region", "Group by Region"], Items(cut, "Region"));
        Assert.Equal(["Hide Length km", "Sort Length km ascending", "Sort Length km descending"],
            Items(cut, "LengthKm"));
    }

    [Fact]
    public async Task ColumnMenu_ShouldSortByTheColumnAloneAndTurnOffThatItem_WhenASortItemIsChosen()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Sorts,
            [new GridSort("Name", SortDirection.Ascending)]));

        await cut.Tb().Menu("Options for Length km").ChooseAsync("Sort Length km descending");

        Assert.Equal(["Eagle Ridge", "Pine Hollow", "Cedar Flats"], Names(cut));
        Assert.Equal(["Hide Length km", "Sort Length km ascending", "Sort Length km descending",
            "Clear the sort on Length km"], Items(cut, "LengthKm"));
        Assert.True(IsOff(cut, "LengthKm", "Sort Length km descending"));
        Assert.False(IsOff(cut, "LengthKm", "Sort Length km ascending"));
        Assert.Equal([[new GridSort("LengthKm", SortDirection.Descending)]], States.Select(state => state.Sorts));
        Assert.Contains("Sorted by Length km, descending.", host.FindAll("[role=status] p").Select(p => p.TextContent));
    }

    [Fact]
    public async Task ColumnMenu_ShouldTakeOnlyItsColumnOutOfTheSort_WhenClearIsChosen()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Sorts,
            [new GridSort("Name", SortDirection.Ascending), new GridSort("LengthKm", SortDirection.Descending)]));
        var offOnBoth = IsOff(cut, "LengthKm", "Sort Length km descending");

        await cut.Tb().Menu("Options for Length km").ChooseAsync("Clear the sort on Length km");

        Assert.False(offOnBoth);
        Assert.Equal([[new GridSort("Name", SortDirection.Ascending)]], States.Select(state => state.Sorts));
        Assert.Equal(["Hide Length km", "Sort Length km ascending", "Sort Length km descending"],
            Items(cut, "LengthKm"));
    }

    [Fact]
    public async Task ColumnMenu_ShouldPutTheSortInTheAddress_WhenTheGridHasAStateHref()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.StateHref,
            state => $"/hikes?sort={string.Join(",", state.Sorts.Select(sort => $"{sort.Column}-{sort.Direction}"))}"));

        await cut.Tb().Menu("Options for Length km").ChooseAsync("Sort Length km ascending");

        Assert.EndsWith("/hikes?sort=LengthKm-Ascending", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task ColumnMenu_ShouldPinTheColumnAndUnpinIt_WhenThePinItemsAreChosen()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.PinnableColumns, true));
        var offered = Items(cut, "LengthKm");

        await cut.Tb().Menu("Options for Length km").ChooseAsync("Pin Length km to the start");
        var pinned = Headers(cut);
        var side = cut.Find("th[data-column=LengthKm]").GetAttribute("data-pinned");
        var offeredPinned = Items(cut, "LengthKm");
        await cut.Tb().Menu("Options for Length km").ChooseAsync("Unpin Length km");

        Assert.Contains("Pin Length km to the end", offered);
        Assert.DoesNotContain("Unpin Length km", offered);
        Assert.Equal(["LengthKm", "Name", "Region"], pinned);
        Assert.Equal("start", side);
        Assert.DoesNotContain("Pin Length km to the start", offeredPinned);
        Assert.Contains("Unpin Length km", offeredPinned);
        Assert.Equal(["Name", "Region", "LengthKm"], Headers(cut));
        Assert.Equal([ColumnPin.Start, ColumnPin.None], States.Select(state => state.PinnedColumns["LengthKm"]));
        Assert.Equal(["Length km pinned to the start", "Length km unpinned"],
            host.FindAll("[role=status] p").Select(p => p.TextContent));
    }

    [Fact]
    public async Task ColumnMenu_ShouldMoveTheColumnLast_WhenPinToTheEndIsChosen()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.PinnableColumns, true));

        await cut.Tb().Menu("Options for Name").ChooseAsync("Pin Name to the end");

        Assert.Equal(["Region", "LengthKm", "Name"], Headers(cut));
        Assert.Equal("end", cut.Find("th[data-column=Name]").GetAttribute("data-pinned"));
        Assert.Equal(ColumnPin.End, States.Single().PinnedColumns["Name"]);
    }

    [Fact]
    public void State_ShouldLeaveAColumnUnpinned_WhenItsPinIsNotASide()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.State,
            new GridState { PinnedColumns = new Dictionary<string, ColumnPin> { ["Name"] = (ColumnPin)7 } }));

        Assert.Equal(["Name", "Region", "LengthKm"], Headers(cut));
        Assert.Null(cut.Find("th[data-column=Name]").GetAttribute("data-pinned"));
    }

    [Fact]
    public void State_ShouldPinTheColumnsItNames_WhenItHasPinnedColumns()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.State,
            new GridState { PinnedColumns = new Dictionary<string, ColumnPin> { ["Name"] = ColumnPin.End } }));

        Assert.Equal(["Region", "LengthKm", "Name"], Headers(cut));
        Assert.Equal("end", cut.Find("th[data-column=Name]").GetAttribute("data-pinned"));
    }

    [Fact]
    public async Task ColumnMenu_ShouldGroupByTheColumnAndStop_WhenTheGroupItemsAreChosen()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes();

        await cut.Tb().Menu("Options for Region").ChooseAsync("Group by Region");
        var headings = cut.FindAll("[data-part=group]").Count;
        await cut.Tb().Menu("Options for Region").ChooseAsync("Stop grouping by Region");

        Assert.Equal(2, headings);
        Assert.Equal([["Region"], []], States.Select(state => state.Groups));
        Assert.Equal(["Grouped by Region", "No longer grouped by Region"],
            host.FindAll("[role=status] p").Select(p => p.TextContent));
    }
}
