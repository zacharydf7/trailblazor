using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDataGridTests : BunitContext
{
    public TbDataGridTests()
    {
        this.AddTrailblazor();
    }

    private sealed record Trail(int Id, string Name, double LengthKm, DateOnly LastHiked);

    private sealed record Town(string City);

    private sealed record Spot(int Id, string Name, Spot? Parent);

    private sealed record Trip(Town From, Town To);

    private enum Season { Summer, AllYear }

    [Flags]
    private enum Amenities { None = 0, FirePit = 1, Water = 2 }

    private sealed record Camp(int Id, Season Season, bool Water, Amenities Amenities, bool? Shade);

    // A class compared by reference, so a new one never equals the last.
    private sealed class Holder(string name)
    {
        public string Name { get; } = name;
    }

    // A class whose name can change in place, as an entity's can, with a version that says so.
    private sealed class Shelter(int id, string name)
    {
        public int Id { get; } = id;

        public string Name { get; set; } = name;

        public int Version { get; set; }
    }

    // A plain class, whose text is its type's name, so two of them can't tell rows apart without a key.
    private sealed class Place(string name)
    {
        public string Name { get; } = name;
    }

    private static IReadOnlyList<Trail> Trails =>
    [
        new(1, "Pine Hollow", 6.4, new(2026, 5, 2)),
        new(2, "Eagle Ridge", 14.2, new(2026, 6, 14)),
        new(3, "Cedar Flats", 3.1, new(2026, 4, 20)),
        new(4, "Fern Gully", 5.8, new(2026, 7, 4)),
        new(5, "Lake Camp", 8.5, new(2026, 8, 23)),
    ];

    [Fact]
    public async Task Grid_ShouldCountTheUsersChanges_WhenSelectedClickedSortedOrPaged()
    {
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple).Add(grid => grid.PageSize, 2));
        var grid = cut.Tb().Grid("Trails");

        await grid.SelectAsync("Pine Hollow");
        await grid.ClickRowAsync("Eagle Ridge");
        await grid.SortAsync("Name");
        await grid.GoToPageAsync(2);

        Assert.Equal("4", cut.Find("[data-part=grid]").GetAttribute("data-commits"));
    }

    [Fact]
    public async Task Grid_ShouldCountAResizeOnceStateChangedHasRun_WhenTheUserSetsAWidth()
    {
        var changed = new TaskCompletionSource();
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.ResizableColumns, true)
            .Add(grid => grid.StateChanged, (GridState _) => changed.Task));

        var resizing = cut.Find("table").TriggerEventAsync("ontbcolumnwidths",
            new ColumnWidthsEventArgs { Widths = new() { ["Name"] = 200 } });
        var pending = cut.Find("[data-part=grid]").GetAttribute("data-commits");
        await cut.InvokeAsync(changed.SetResult);
        await resizing;

        Assert.Equal(("0", "1"), (pending, cut.Find("[data-part=grid]").GetAttribute("data-commits")));
    }

    [Fact]
    public async Task Grid_ShouldCountTheUsersChanges_WhenAllAreSelectedOrThePageSizeChanges()
    {
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple).Add(grid => grid.PageSize, 2)
            .Add(grid => grid.PageSizes, [2, 3]));

        await cut.Find("[data-part=select-all]").ChangeAsync(new ChangeEventArgs { Value = true });
        var selected = cut.Find("[data-part=grid]").GetAttribute("data-commits");
        await cut.Tb().Select("Rows per page").ChooseAsync("3");

        Assert.Equal(("1", "2"), (selected, cut.Find("[data-part=grid]").GetAttribute("data-commits")));
    }

    [Fact]
    public void Render_ShouldWarnOnce_WhenTheSameItemsCollectionComesBackWithAnotherCount()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<TbDataGrid<Trail>>>(new FakeLogger<TbDataGrid<Trail>>(logs));
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails);

        cut.Render(parameters => parameters.Add(grid => grid.Items, trails));
        trails.Add(trails[0] with { Id = 99 });
        cut.Render(parameters => parameters.Add(grid => grid.Items, trails));
        trails.Add(trails[0] with { Id = 100 });
        cut.Render(parameters => parameters.Add(grid => grid.Items, trails));

        var warning = Assert.Single(logs.GetSnapshot(), log => log.Level == LogLevel.Warning);
        Assert.Contains("RefreshAsync", warning.Message);
    }

    [Fact]
    public async Task Render_ShouldNotWarn_WhenTheItemsChangedInPlaceAreRefreshed()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<TbDataGrid<Trail>>>(new FakeLogger<TbDataGrid<Trail>>(logs));
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails);

        trails.Add(trails[0] with { Id = 99 });
        await cut.InvokeAsync(cut.Instance.RefreshAsync);
        cut.Render(parameters => parameters.Add(grid => grid.Items, trails));

        Assert.Empty(logs.GetSnapshot());
    }

    [Theory]
    [InlineData(GridLines.Horizontal, null)]
    [InlineData(GridLines.None, "tb-data-grid--lines-none")]
    [InlineData(GridLines.Vertical, "tb-data-grid--lines-vertical")]
    [InlineData(GridLines.Both, "tb-data-grid--lines-both")]
    public void Render_ShouldSetTheGridLinesClass_WhenGivenGridLines(GridLines lines, string? modifier)
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.GridLines, lines));

        Assert.Equal(modifier,
            cut.Find("[data-part=grid]").ClassList.SingleOrDefault(name => name.StartsWith("tb-data-grid--lines")));
    }

    [Fact]
    public void Render_ShouldTitleFormatAndAlignEachColumn_WhenGivenFields()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("en-US");
        try
        {
            var cut = RenderTrails();

            Assert.Equal(["Name", "Length km", "Last hiked"],
                cut.FindAll("th").Select(header => header.TextContent.Trim()));
            var first = cut.FindAll("tr[data-part=row]")[0];
            Assert.Equal(["Pine Hollow", "6.4", "5/2/2026"],
                first.QuerySelectorAll("td").Select(cell => cell.TextContent));
            Assert.Contains("tb-data-grid__cell--end", first.QuerySelector("td[data-column=LengthKm]")!.ClassList);
            Assert.Equal("1", first.GetAttribute("data-key"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Render_ShouldThrow_WhenTwoRowsHaveTheSameKey()
    {
        var error = Assert.ThrowsAny<InvalidOperationException>(() => RenderTrails(
            [Trails[0], Trails[1] with { Id = Trails[0].Id }],
            grid => grid.Add(trail => trail.RowLabel, trail => trail.Name)));

        Assert.Contains("KeySelector", error.Message);
        Assert.Contains($"the same key ({Trails[0].Id}): \"{Trails[0].Name}\" and \"{Trails[1].Name}\"", error.Message);
    }

    [Fact]
    public async Task Render_ShouldNameEachRowBesideItsIndexInItems_WhenSortedRowsShareAKey()
    {
        var cut = RenderTrails(configure: grid => grid.Add(trail => trail.RowLabel, trail => trail.Name));
        await cut.Tb().Grid("Trails").SortAsync("Name");

        // Sorted by name, the clashing rows show in the other order, and further apart, than in Items.
        var error = Assert.ThrowsAny<InvalidOperationException>(() => cut.Render(parameters => parameters
            .Add(grid => grid.Items, [Trails[4], Trails[0], Trails[1] with { Id = Trails[0].Id }, Trails[2]])));

        Assert.Contains($"\"{Trails[0].Name}\" and \"{Trails[1].Name}\", at indexes 1 and 2 in Items.", error.Message);
    }

    [Fact]
    public void Render_ShouldNotWarn_WhenTheGridHasARowVersion()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<TbDataGrid<Trail>>>(new FakeLogger<TbDataGrid<Trail>>(logs));
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, grid => grid.Add(trail => trail.RowVersion, trail => trail.Id));

        trails.Add(trails[0] with { Id = 99 });
        cut.Render(parameters => parameters.Add(grid => grid.Items, trails));

        Assert.DoesNotContain(logs.GetSnapshot(), log => log.Level == LogLevel.Warning);
        Assert.Equal(Trails.Count + 1, cut.FindAll("tbody tr[data-part=row]").Count);
    }

    [Fact]
    public void Render_ShouldLeaveTheRowsDataOutOfTheError_WhenTwoRowsAreEqualItemsWithNoKeySelector()
    {
        var error = Assert.ThrowsAny<InvalidOperationException>(() => Render<TbDataGrid<Trail>>(parameters => parameters
            .Add(grid => grid.Items, [Trails[0], Trails[0] with { }]).Add(grid => grid.AriaLabel, "Trails")));

        Assert.Contains("the same key, at indexes 0 and 1 in Items.", error.Message);
        Assert.DoesNotContain(Trails[0].Name, error.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RowClick_ShouldCountAnActivation_WhenTheGridHasAnOnRowClick(bool listens)
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderTrails(Trails, parameters =>
        {
            parameters.Add(grid => grid.TelemetryName, "trails").Add(grid => grid.RowClickSelects, true)
                .Add(grid => grid.SelectionMode, SelectionMode.Single);
            if (listens)
            {
                parameters.Add(grid => grid.OnRowClick, (Trail _) => { });
            }
        });

        await cut.Tb().Grid("Trails").ClickRowAsync(Trails[0].Name);

        Assert.Equal(listens ? 1 : 0, telemetry.Used("trails", "activate").Count);
        Assert.Single(telemetry.Used("trails", "select"));
    }

    [Fact]
    public async Task RowClick_ShouldFindTheRowClicked_WhenPlainItemsAreTheirOwnKeys()
    {
        Place? clicked = null;
        var cut = Render<TbDataGrid<Place>>(parameters => parameters
            .Add(grid => grid.Items, [new Place("North"), new Place("South")]).Add(grid => grid.AriaLabel, "Places")
            .Add(grid => grid.OnRowClick, (Place place) => clicked = place)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Place, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Place, object?>.Field),
                    (Expression<Func<Place, object?>>)(place =>
                    place.Name));
                builder.CloseComponent();
            })));
        var keys = cut.FindAll("tr[data-part=row]").Select(row => row.GetAttribute("data-key")!).ToList();

        await ClickAsync(cut.FindAll("tr[data-part=row]")[1]);

        Assert.Equal(2, keys.Distinct().Count());
        Assert.Equal("South", clicked?.Name);
    }

    [Fact]
    public async Task RowClick_ShouldFindTheRowClicked_WhenTwoKeysHaveTheSameText()
    {
        Trail? clicked = null;
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, [Trails[0], Trails[1]])
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.ChildContent, (RenderFragment)Columns)
            .Add(grid => grid.KeySelector, trail => trail.Id == 2 ? "1" : trail.Id)
            .Add(grid => grid.OnRowClick, (Trail trail) => clicked = trail));
        var keys = cut.FindAll("tr[data-part=row]").Select(row => row.GetAttribute("data-key")!).ToList();

        await ClickAsync(cut.FindAll("tr[data-part=row]")[1]);

        Assert.Equal("1", keys[0]);
        Assert.NotEqual(keys[0], keys[1]);
        Assert.Equal(2, clicked?.Id);
    }

    [Fact]
    public void Render_ShouldNameAColumnByItsLastMember_WhenItsFieldIsntAPlainChain()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.KeySelector, trail => trail.Id)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Trail, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Trail, object?>.Field),
                    (Expression<Func<Trail, object?>>)(trail =>
                    new[] { trail }[0].Name));
                builder.CloseComponent();
            })));

        Assert.Equal("Name", cut.Find("th").GetAttribute("data-column"));
    }

    [Fact]
    public void Render_ShouldKeepARecordKeysFieldsOutOfThePage_WhenTheItemIsItsOwnKey()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.ChildContent, (RenderFragment)Columns));

        Assert.DoesNotContain("LengthKm", cut.Find("tr[data-part=row]").GetAttribute("data-key"));
    }

    [Fact]
    public void Render_ShouldNameColumnsByTheirFieldsPath_WhenTwoFieldsEndInTheSameName()
    {
        var cut = Render<TbDataGrid<Trip>>(parameters => parameters
            .Add(grid => grid.Items, [new Trip(new Town("Bend"), new Town("Sisters"))])
            .Add(grid => grid.AriaLabel, "Trips")
            .Add(grid => grid.KeySelector, trip => trip.From.City)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Trip, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Trip, object?>.Field), (Expression<Func<Trip, object?>>)(trip =>
                    trip.From.City));
                builder.CloseComponent();
                builder.OpenComponent<TbColumn<Trip, object?>>(2);
                builder.AddAttribute(3, nameof(TbColumn<Trip, object?>.Field), (Expression<Func<Trip, object?>>)(trip =>
                    trip.To.City));
                builder.CloseComponent();
            })));

        Assert.Equal(["From.City", "To.City"],
            cut.FindAll("th").Select(header => header.GetAttribute("data-column")!));
    }

    [Fact]
    public void Render_ShouldThrow_WhenGivenItemsAndADataProvider()
    {
        var error = Assert.Throws<InvalidOperationException>(() => RenderTrails(configure: parameters => parameters
            .Add(grid => grid.DataProvider, (_, _) => Task.FromResult(new GridResult<Trail>([], 0)))));

        Assert.Contains("takes Items or a DataProvider, not both", error.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenTwoColumnsShareAnId()
    {
        var error = Assert.Throws<InvalidOperationException>(() => RenderTrails(configure: parameters => parameters
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTemplateColumn<Trail>>(0);
                builder.AddAttribute(1, nameof(TbTemplateColumn<Trail>.Id), "name");
                builder.CloseComponent();
                builder.OpenComponent<TbTemplateColumn<Trail>>(2);
                builder.AddAttribute(3, nameof(TbTemplateColumn<Trail>.Id), "name");
                builder.CloseComponent();
            }))));

        Assert.Contains("\"name\"", error.Message);
    }

    [Fact]
    public async Task DataProvider_ShouldOfferToTryAgain_WhenTwoRowsHaveTheSameKey()
    {
        Exception? failure = null;
        List<Trail> rows = [Trails[1], Trails[0], Trails[0] with { }];
        using var telemetry = this.CollectTelemetry();
        var cut = RenderProvided(_ => Task.FromResult(new GridResult<Trail>(rows, 3)), parameters => parameters
            .Add(grid => grid.TelemetryName, "trails").Add(grid => grid.OnLoadFailed, (Exception exception) => failure = exception));

        Assert.Contains("KeySelector", failure?.Message);
        Assert.Contains("at indexes 1 and 2 in the rows the provider returned.", failure?.Message);
        rows = [Trails[1], Trails[0]];
        await cut.Find("[data-part=failed] button").ClickAsync(new());
        Assert.Equal(2, cut.FindAll("tbody tr[data-part=row]").Count);
        Assert.Equal(["failed", "succeeded"], telemetry.Loads("trails").Select(load => load.Outcome));
    }

    [Fact]
    public void DataProvider_ShouldOfferToTryAgain_WhenTwoVirtualRowsHaveTheSameKey()
    {
        var cut = RenderVirtualProvided((_, _) =>
            Task.FromResult(new GridResult<Trail>([Trails[0], Trails[0] with { }], 2)));

        Assert.NotNull(cut.Find("[data-part=failed] button"));
    }

    [Fact]
    public void Render_ShouldShowEachColumnsOwnValues_WhenLoopBuiltColumnsAreReordered()
    {
        List<string> order = ["Name", "Length"];
        RenderFragment columns = builder =>
        {
            foreach (var column in order)
            {
                builder.OpenComponent<TbColumn<Trail, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Trail, object?>.Title), column);
                builder.AddAttribute(2, nameof(TbColumn<Trail, object?>.Field),
                    (Expression<Func<Trail, object?>>)(trail =>
                    column == "Name" ? trail.Name : trail.LengthKm.ToString(CultureInfo.InvariantCulture)));
                builder.CloseComponent();
            }
        };
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.KeySelector, trail => trail.Id)
            .Add(grid => grid.ChildContent, columns));

        order = ["Length", "Name"];
        cut.Render(parameters => parameters.Add(grid => grid.ChildContent, columns));

        Assert.Equal(["6.4", "Pine Hollow"], Row(cut, "1").QuerySelectorAll("td").Select(cell => cell.TextContent));
    }

    [Fact]
    public void Render_ShouldShowTheField_WhenItGuardsACapturedValueThatIsNull()
    {
        Holder? unit = null;
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.KeySelector, trail => trail.Id)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Trail, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Trail, object?>.Id), "name");
                builder.AddAttribute(2, nameof(TbColumn<Trail, object?>.Field),
                    (Expression<Func<Trail, object?>>)(trail => unit == null ? trail.Name : unit.Name));
                builder.CloseComponent();
            })));

        Assert.Equal("Pine Hollow", Row(cut, "1").QuerySelector("td")!.TextContent);
    }

    [Fact]
    public void Render_ShouldShowTheField_WhenItReadsACapturedNullableThatHasAValue()
    {
        int? limit = 5;
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.KeySelector, trail => trail.Id)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Trail, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Trail, object?>.Id), "name");
                builder.AddAttribute(2, nameof(TbColumn<Trail, object?>.Field),
                    (Expression<Func<Trail, object?>>)(trail =>
                    limit.HasValue ? trail.Name.Substring(0, limit.Value) : trail.Name));
                builder.CloseComponent();
            })));

        Assert.Equal("Pine ", Row(cut, "1").QuerySelector("td")!.TextContent);
    }

    [Fact]
    public void Render_ShouldShowTheNewField_WhenAColumnsFieldNamesAnotherMember()
    {
        RenderFragment Columns(Expression<Func<Trail, object?>> field) => builder =>
        {
            builder.OpenComponent<TbColumn<Trail, object?>>(0);
            builder.AddAttribute(1, nameof(TbColumn<Trail, object?>.Id), "shown");
            builder.AddAttribute(2, nameof(TbColumn<Trail, object?>.Field), field);
            builder.CloseComponent();
        };
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.KeySelector, trail => trail.Id)
            .Add(grid => grid.ChildContent, Columns(trail => trail.Name)));

        cut.Render(parameters => parameters.Add(grid => grid.ChildContent, Columns(trail => trail.Id)));

        Assert.Equal("1", Row(cut, "1").QuerySelector("td")!.TextContent);
    }

    [Fact]
    public void Render_ShouldShowTheNewField_WhenAColumnsFieldReachesOneMemberDeeper()
    {
        RenderFragment Columns(Expression<Func<Spot, object?>> field) => builder =>
        {
            builder.OpenComponent<TbColumn<Spot, object?>>(0);
            builder.AddAttribute(1, nameof(TbColumn<Spot, object?>.Id), "shown");
            builder.AddAttribute(2, nameof(TbColumn<Spot, object?>.Field), field);
            builder.CloseComponent();
        };
        Spot[] spots = [new(1, "Fern Gully", new(2, "Coast", null))];
        var cut = Render<TbDataGrid<Spot>>(parameters => parameters.Add(grid => grid.Items, spots)
            .Add(grid => grid.AriaLabel, "Spots").Add(grid => grid.KeySelector, spot => spot.Id)
            .Add(grid => grid.ChildContent, Columns(spot => spot.Name)));

        cut.Render(parameters => parameters.Add(grid => grid.ChildContent, Columns(spot => spot.Parent!.Name)));

        Assert.Equal("Coast", cut.Find("tbody tr[data-part=row] td").TextContent);
    }

    [Fact]
    public void Render_ShouldStopRendering_WhenAColumnReadsAnObjectMadeAnewOnEveryRender()
    {
        RenderFragment columns = builder =>
        {
            var holder = new Holder("Name");
            builder.OpenComponent<TbColumn<Trail, object?>>(0);
            builder.AddAttribute(1, nameof(TbColumn<Trail, object?>.Id), "name");
            builder.AddAttribute(2, nameof(TbColumn<Trail, object?>.Field),
                (Expression<Func<Trail, object?>>)(trail => holder.Equals(trail) ? null : trail.Name));
            builder.CloseComponent();
        };
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.KeySelector, trail => trail.Id)
            .Add(grid => grid.ChildContent, columns));

        cut.Render(parameters => parameters.Add(grid => grid.Striped, true));

        Assert.InRange(cut.RenderCount, 1, 8);
        Assert.Equal("Pine Hollow", Row(cut, "1").QuerySelector("td")!.TextContent);
    }

    [Fact]
    public async Task ScrollTo_ShouldScrollNothing_WhenTheRowWasOnAnotherProviderPage()
    {
        var cut = RenderProvided(request =>
            Task.FromResult(new GridResult<Trail>([.. Trails.Skip(request.StartIndex).Take(2)], Trails.Count)));
        cut.Find("nav [data-part=next]").Click();

        await cut.InvokeAsync(() => cut.Instance.ScrollToAsync(Trails.First(trail => trail.Id == 1)));

        Assert.Empty(Services.GetRequiredService<FakeBrowserService>().ScrolledTo);
    }

    [Fact]
    public void Page_ShouldSayItMovedToTheLastPage_WhenTheItemsShrinkBelowTheCurrentOne()
    {
        var page = 3;
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.Page, 3).Add(grid => grid.PageChanged, (int changed) => page = changed));

        cut.Render(parameters => parameters.Add(grid => grid.Items, Trails.Take(3).ToList()));

        Assert.Equal(2, page);
        Assert.Equal(["Cedar Flats"], Names(cut));
    }

    [Fact]
    public void Sort_ShouldOrderTheRowsTurnThemAroundAndStop_WhenAHeaderIsClickedThreeTimes()
    {
        var cut = RenderTrails();

        cut.Find("th[data-column=Name] button").Click();
        Assert.Equal("ascending", cut.Find("th[data-column=Name]").GetAttribute("aria-sort"));
        Assert.Equal(["Cedar Flats", "Eagle Ridge", "Fern Gully", "Lake Camp", "Pine Hollow"], Names(cut));
        cut.Find("th[data-column=Name] button").Click();
        Assert.Equal("descending", cut.Find("th[data-column=Name]").GetAttribute("aria-sort"));
        Assert.Equal("Pine Hollow", Names(cut)[0]);
        cut.Find("th[data-column=Name] button").Click();

        Assert.Null(cut.Find("th[data-column=Name]").GetAttribute("aria-sort"));
        Assert.Equal(Trails.Select(trail => trail.Name), Names(cut));
    }

    [Fact]
    public async Task Sort_ShouldMarkTheTableBusy_WhenTheSortsChangedHandlerIsStillWaiting()
    {
        var gate = new TaskCompletionSource();
        var rows = new TaskCompletionSource<GridResult<Trail>>();
        var cut = RenderProvided(request => request.Sorts.Count == 0
                ? Task.FromResult(new GridResult<Trail>(Trails, Trails.Count)) : rows.Task,
            parameters => parameters.Add(grid => grid.SortsChanged, (IReadOnlyList<GridSort> _) => gate.Task));

        var click = cut.Find("th[data-column=Name] button").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("table").GetAttribute("aria-busy")));
        gate.SetResult();
        rows.SetResult(new GridResult<Trail>(Trails, Trails.Count));
        await click;
        cut.WaitForAssertion(() => Assert.Null(cut.Find("table").GetAttribute("aria-busy")));
    }

    [Fact]
    public async Task Page_ShouldMarkTheTableBusy_WhenThePageChangedHandlerIsStillWaiting()
    {
        var gate = new TaskCompletionSource();
        var rows = new TaskCompletionSource<GridResult<Trail>>();
        var cut = RenderProvided(request => request.StartIndex == 0
                ? Task.FromResult(new GridResult<Trail>([.. Trails.Take(2)], Trails.Count)) : rows.Task,
            parameters => parameters.Add(grid => grid.PageChanged, (int _) => gate.Task));

        var click = cut.Find("nav [data-part=next]").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("table").GetAttribute("aria-busy")));
        gate.SetResult();
        rows.SetResult(new GridResult<Trail>([.. Trails.Skip(2).Take(2)], Trails.Count));
        await click;
        cut.WaitForAssertion(() => Assert.Null(cut.Find("table").GetAttribute("aria-busy")));
    }

    [Fact]
    public void Sort_ShouldBreakTiesWithASecondColumnAndSayItsPlace_WhenShiftClicked()
    {
        IReadOnlyList<GridSort> sorts = [];
        Trail[] trails = [new(1, "B", 2, new(2026, 1, 1)), new(2, "A", 2, new(2026, 1, 2)), new(3, "C", 1, default)];
        var cut = RenderTrails(trails, parameters => parameters
            .Add(grid => grid.SortsChanged, (IReadOnlyList<GridSort> changed) => sorts = changed));

        cut.Find("th[data-column=LengthKm] button").Click();
        cut.Find("th[data-column=Name] button").Click(new MouseEventArgs { ShiftKey = true });

        Assert.Equal([new GridSort("LengthKm", SortDirection.Ascending), new GridSort("Name", SortDirection.Ascending)],
            sorts);
        Assert.Equal(["C", "A", "B"], Names(cut));
        Assert.Null(cut.Find("th[data-column=Name]").GetAttribute("aria-sort"));
        Assert.Contains("sort 2 of 2, ascending", cut.Find("th[data-column=Name] button").TextContent);
    }

    [Fact]
    public void Sort_ShouldSayHowTheRowsAreSorted_WhenAHeaderIsClicked()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderTrails();

        cut.Find("th[data-column=Name] button").Click();
        announcer.WaitForAssertion(() =>
            Assert.Equal("Sorted by Name, ascending.", announcer.Find("[role=status] p").TextContent));
        cut.Find("th[data-column=Name] button").Click();

        announcer.WaitForAssertion(() =>
            Assert.Equal("Sorted by Name, descending.", announcer.FindAll("[role=status] p")[^1].TextContent));
    }

    [Fact]
    public void Page_ShouldShowThePagesRowsAndRange_WhenPagedAndMovedToAnotherPage()
    {
        var page = 1;
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.PageChanged, (int changed) => page = changed));
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Names(cut));
        Assert.Equal("1–2 of 5", cut.Find("[data-part=summary]").TextContent.Trim());

        cut.Find("nav[aria-label='Pages of Trails'] [data-part=next]").Click();

        Assert.Equal(2, page);
        Assert.Equal(["Cedar Flats", "Fern Gully"], Names(cut));
        Assert.Equal("3–4 of 5", cut.Find("[data-part=summary]").TextContent.Trim());
        cut.Find("nav[aria-label='Pages of Trails'] [data-part=next]").Click();

        Assert.Equal(["Lake Camp"], Names(cut));
        Assert.Equal("5–5 of 5", cut.Find("[data-part=summary]").TextContent.Trim());
    }

    [Fact]
    public void Pager_ShouldReadOutTheRowsShown_WhenItMovesToAnotherPage()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2));

        cut.Find("nav[aria-label='Pages of Trails'] [data-part=next]").Click();

        host.WaitForAssertion(() => Assert.Equal(["3–4 of 5"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task Pager_ShouldReadOutOnlyThePageItLandsOn_WhenASecondMoveOvertakesTheFirstsLoad()
    {
        var host = Render<AnnouncerHost>();
        List<TaskCompletionSource<GridResult<Trail>>> loads = [];
        var cut = RenderProvided((request, _) =>
        {
            if (request.StartIndex == 0)
            {
                return Task.FromResult(new GridResult<Trail>([.. Trails.Take(2)], 10));
            }

            loads.Add(new TaskCompletionSource<GridResult<Trail>>());
            return loads[^1].Task;
        });
        var next = () => cut.Find("nav[aria-label='Pages of Trails'] [data-part=next]").ClickAsync(new());
        var first = next();
        var second = next();

        await cut.InvokeAsync(() => loads[0].SetResult(new GridResult<Trail>([.. Trails.Skip(2).Take(2)], 10)));
        await cut.InvokeAsync(() => loads[1].SetResult(new GridResult<Trail>([.. Trails.Skip(4)], 10)));
        await Task.WhenAll(first, second);

        host.WaitForAssertion(() => Assert.Equal(["5–6 of 10"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public async Task PageSize_ShouldReadOutTheRowsShown_WhenAnotherIsChosen()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.PageSizes, [2, 3]));

        await cut.Tb().Select("Rows per page").ChooseAsync("3");

        host.WaitForAssertion(() => Assert.Equal(["1–3 of 5"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public void Page_ShouldReadNothingOut_WhenTheAppMovesThePage()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2));

        cut.Render(parameters => parameters.Add(grid => grid.Page, 2));

        Assert.Equal("3–4 of 5", cut.Find("[data-part=summary]").TextContent.Trim());
        Assert.Empty(host.FindAll("[role=status] p"));
    }

    [Fact]
    public void Pager_ShouldShowFirstAndLastAndTheAppsRangeText_WhenTheGridAsks()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.ShowFirstLast, true)
            .Add(grid => grid.Labels, new DataGridLabels { Range = "Trails {0} to {1} of {2}" }));
        Assert.Equal("Trails 1 to 2 of 5", cut.Find("[data-part=summary]").TextContent.Trim());

        cut.Find("nav[aria-label='Pages of Trails'] [data-part=last]").Click();

        Assert.Equal(["Lake Camp"], Names(cut));
        Assert.Equal("Trails 5 to 5 of 5", cut.Find("[data-part=summary]").TextContent.Trim());
        Assert.NotNull(cut.Find("nav[aria-label='Pages of Trails'] [data-part=first]"));
    }

    [Fact]
    public void Pager_ShouldLeaveOutFirstAndLast_WhenNotAsked()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2));

        Assert.Empty(cut.FindAll("nav[aria-label='Pages of Trails'] :is([data-part=first], [data-part=last])"));
    }

    [Fact]
    public async Task PageSize_ShouldShowThatManyRowsFromTheFirstPage_WhenAnotherIsChosen()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.PageSizes, [2, 3]));
        cut.Find("nav[aria-label='Pages of Trails'] [data-part=next]").Click();

        await cut.Tb().Select("Rows per page").ChooseAsync("3");

        Assert.Equal(["Pine Hollow", "Eagle Ridge", "Cedar Flats"], Names(cut));
        Assert.Equal("1–3 of 5", cut.Find("[data-part=summary]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldSortByTheGivenSorts_WhenTheyNameALaterColumn()
    {
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.Sorts, [new GridSort("LengthKm", SortDirection.Ascending)])
            .Add(grid => grid.PageSize, 2));

        Assert.Equal(["Cedar Flats", "Fern Gully"], Names(cut));
        Assert.Equal("ascending", cut.Find("th[data-column=LengthKm]").GetAttribute("aria-sort"));
    }

    [Fact]
    public void Sort_ShouldGoBackToTheFirstPage_WhenThePagedRowsAreSorted()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.Page, 3));

        cut.Find("th[data-column=Name] button").Click();

        Assert.Equal(["Cedar Flats", "Eagle Ridge"], Names(cut));
    }

    [Fact]
    public void Select_ShouldSelectRowsAndTheWholePage_WhenTheirCheckboxesChange()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple).Add(grid => grid.PageSize, 2)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));

        Row(cut, "1").QuerySelector("input")!.Change(true);
        Assert.Equal([1], selected.Select(trail => trail.Id));
        Assert.NotNull(cut.Find("[data-part=select-all]").GetAttribute("data-mixed"));
        Assert.Equal("Select Pine Hollow", Row(cut, "1").QuerySelector("input")!.GetAttribute("aria-label"));
        cut.Find("[data-part=select-all]").Change(true);
        Assert.Equal([1, 2], selected.Select(trail => trail.Id));
        cut.Find("[data-part=select-all]").Change(false);

        Assert.Empty(selected);
    }

    [Fact]
    public async Task SelectAll_ShouldReadOutHowManyRowsAreSelected_WhenEveryRowIsChosen()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple));

        await cut.Find("table").TriggerEventAsync("ontbselectall", EventArgs.Empty);

        host.WaitForAssertion(() => Assert.Equal(["5 selected"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Fact]
    public void SelectAllBox_ShouldReadOutHowManyRowsAreSelected_WhenItSelectsAndUnselectsThePage()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple).Add(grid => grid.PageSize, 2));

        cut.Find("[data-part=select-all]").Change(true);
        cut.Find("[data-part=select-all]").Change(false);

        host.WaitForAssertion(() => Assert.Equal(["2 selected", "0 selected"],
            host.FindAll("[role=status] p").Select(p => p.TextContent)));
    }

    [Theory]
    [InlineData(SelectionMode.Multiple)]
    [InlineData(SelectionMode.Single)]
    public void Select_ShouldReadNothingOut_WhenOneRowChanges(SelectionMode mode)
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.SelectionMode, mode));

        Row(cut, "1").QuerySelector("input")!.Change(true);
        Row(cut, "2").QuerySelector("input")!.Change(true);

        Assert.True(Row(cut, "2").HasAttribute("data-selected"));
        Assert.Empty(host.FindAll("[role=status] p"));
    }

    [Fact]
    public async Task SelectAll_ShouldKeepEveryRowSelected_WhenRaisedTwice()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));

        await cut.Find("table").TriggerEventAsync("ontbselectall", EventArgs.Empty);
        await cut.Find("table").TriggerEventAsync("ontbselectall", EventArgs.Empty);

        Assert.Equal(Trails.Count, selected.Count);
    }

    [Fact]
    public async Task Select_ShouldTakeAFoundCheckboxTwice_WhenAnotherRowWasSelectedFirst()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));
        var first = Row(cut, "1").QuerySelector("input")!;
        var second = Row(cut, "2").QuerySelector("input")!;

        await first.ChangeAsync(new ChangeEventArgs { Value = true });
        await second.ChangeAsync(new ChangeEventArgs { Value = true });
        await second.ChangeAsync(new ChangeEventArgs { Value = false });

        Assert.Equal([1], selected.Select(trail => trail.Id));
    }

    [Fact]
    public async Task Select_ShouldChooseTheNewItem_WhenTheParentPassedANewOneWithTheSameKey()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));
        var box = Row(cut, "1").QuerySelector("input")!;
        var renamed = Trails[0] with { Name = "Pine Hollow Loop" };

        cut.Render(parameters => parameters.Add(grid => grid.Items, [renamed, .. Trails.Skip(1)]));
        await box.ChangeAsync(new ChangeEventArgs { Value = true });

        Assert.Same(renamed, Assert.Single(selected));
    }

    [Fact]
    public async Task ShiftClick_ShouldAddTheRowAndKeepItSelected_WhenTheParentSetTheSelectionSinceTheLastChoice()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));
        await Row(cut, "1").TriggerEventAsync("ontbrowclick", new RowClickEventArgs());

        cut.Render(parameters => parameters.Add(grid => grid.SelectedItems, new List<Trail> { Trails[1] }));
        await Row(cut, "2").TriggerEventAsync("ontbrowclick", new RowClickEventArgs { ShiftKey = true });
        Assert.Equal([2], selected.Select(trail => trail.Id));

        await Row(cut, "3").TriggerEventAsync("ontbrowclick", new RowClickEventArgs { ShiftKey = true });
        Assert.Equal([2, 3], selected.Select(trail => trail.Id).Order());
    }

    [Fact]
    public async Task ShiftClick_ShouldSelectTheRange_WhenTheParentStoresACopyOfTheSelection()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));
        await Row(cut, "1").TriggerEventAsync("ontbrowclick", new RowClickEventArgs());

        cut.Render(parameters => parameters.Add(grid => grid.SelectedItems, selected.ToList()));
        await Row(cut, "3").TriggerEventAsync("ontbrowclick", new RowClickEventArgs { ShiftKey = true });

        Assert.Equal([1, 2, 3], selected.Select(trail => trail.Id).Order());
    }

    [Fact]
    public async Task ShiftClick_ShouldNotBringBackRows_WhenTheHeadersBoxClearedThem()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));
        foreach (var trail in Trails)
        {
            await Row(cut, $"{trail.Id}").TriggerEventAsync("ontbrowclick", new RowClickEventArgs());
        }

        cut.Find("[data-part=select-all]").Change(false);
        Assert.Empty(selected);

        await Row(cut, "3").TriggerEventAsync("ontbrowclick", new RowClickEventArgs { ShiftKey = true });

        Assert.Equal([3], selected.Select(trail => trail.Id));
    }

    [Fact]
    public async Task Extend_ShouldStartFromTheRowItLeft_WhenTheChosenRowHasBeenFilteredAway()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));
        await Row(cut, "1").TriggerEventAsync("ontbrowclick", new RowClickEventArgs());
        cut.Render(parameters => parameters.Add(grid => grid.Items, Trails.Skip(1).ToList()));

        await Row(cut, "3").TriggerEventAsync("ontbrowextend", new RowExtendEventArgs { From = "2" });

        Assert.Equal([1, 2, 3], selected.Select(trail => trail.Id).Order());
    }

    [Fact]
    public async Task ShiftClick_ShouldKeepEveryRowSelected_WhenTheyWereAllSelectedTogether()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));
        await Row(cut, "1").TriggerEventAsync("ontbrowclick", new RowClickEventArgs());
        await cut.Find("table").TriggerEventAsync("ontbselectall", EventArgs.Empty);

        await Row(cut, "3").TriggerEventAsync("ontbrowclick", new RowClickEventArgs { ShiftKey = true });

        Assert.Equal(Trails.Count, selected.Count);
    }

    [Fact]
    public async Task ShiftClick_ShouldSelectTheRange_WhenARowWasChosenBefore()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));
        await Row(cut, "1").TriggerEventAsync("ontbrowclick", new RowClickEventArgs());

        await Row(cut, "3").TriggerEventAsync("ontbrowclick", new RowClickEventArgs { ShiftKey = true });

        Assert.Equal([1, 2, 3], selected.Select(trail => trail.Id).Order());
    }

    [Fact]
    public void Select_ShouldKeepTheOtherRows_WhenOneOfSeveralSelectedRowsIsUnchecked()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));

        Row(cut, "1").QuerySelector("input")!.Change(true);
        Row(cut, "2").QuerySelector("input")!.Change(true);
        Row(cut, "1").QuerySelector("input")!.Change(false);

        Assert.Equal([2], selected.Select(trail => trail.Id));
    }

    [Fact]
    public async Task RowClick_ShouldSelectTheRowAndSayItWasClicked_WhenTheBrowserReportsAClick()
    {
        Trail? clicked = null;
        Trail? selected = null;
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Single)
            .Add(grid => grid.OnRowClick, (Trail trail) => clicked = trail)
            .Add(grid => grid.SelectedItemChanged, (Trail? trail) => selected = trail));

        await ClickAsync(Row(cut, "3"));

        Assert.Equal(3, clicked?.Id);
        Assert.Equal(3, selected?.Id);
        Assert.Equal("radio", Row(cut, "3").QuerySelector("input")!.GetAttribute("type"));
        Assert.NotNull(Row(cut, "3").GetAttribute("data-selected"));
    }

    [Fact]
    public async Task SelectionFollowsFocus_ShouldSelectTheRowFocusComesInto_WhenSetOnASingleSelectionGrid()
    {
        Trail? selected = null;
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Single).Add(grid => grid.SelectionFollowsFocus, true)
            .Add(grid => grid.SelectedItemChanged, (Trail? trail) => selected = trail));

        await Row(cut, "3").TriggerEventAsync("ontbrowfocus", new EventArgs());

        Assert.True(cut.Find("table").HasAttribute("data-selection-follows-focus"));
        Assert.Equal(3, selected?.Id);
        Assert.NotNull(Row(cut, "3").GetAttribute("data-selected"));
    }

    [Theory]
    [InlineData(SelectionMode.Single, false)]
    [InlineData(SelectionMode.Multiple, true)]
    public void SelectionFollowsFocus_ShouldLeaveTheScriptOff_WhenNotSetOrTheGridSelectsSeveralRows(
        SelectionMode mode, bool follows)
    {
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, mode).Add(grid => grid.SelectionFollowsFocus, follows));

        Assert.False(cut.Find("table").HasAttribute("data-selection-follows-focus"));
    }

    [Fact]
    public async Task RowClick_ShouldLeaveTheClickToTheControl_WhenItLandsOnAControlInTheRow()
    {
        Trail? clicked = null;
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Single)
            .Add(grid => grid.OnRowClick, (Trail trail) => clicked = trail));

        await ClickAsync(Row(cut, "3"), ignored: true);

        Assert.Null(clicked);
        Assert.Null(Row(cut, "3").GetAttribute("data-selected"));
    }

    [Fact]
    public async Task Select_ShouldKeepTheRow_WhenOnlySelectedItemIsBoundAndPassedBack()
    {
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Single));

        await ClickAsync(Row(cut, "3"));
        cut.Render(parameters => parameters.Add(grid => grid.SelectedItem, Trails[2]));

        Assert.NotNull(Row(cut, "3").GetAttribute("data-selected"));
    }

    [Fact]
    public void Select_ShouldFollowTheKey_WhenTheItemsAreReplacedByNewInstances()
    {
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple).Add(grid => grid.SelectedItems, [Trails[1]]));

        cut.Render(parameters => parameters.Add(grid => grid.Items, Trails.Select(trail => trail with { }).ToList()));

        Assert.NotNull(Row(cut, "2").GetAttribute("data-selected"));
    }

    [Fact]
    public async Task DataProvider_ShouldAskForThePageAndSortsOnce_WhenParametersAreSetAgainWithoutAChange()
    {
        var requests = new List<GridRequest>();
        var cut = RenderProvided(request =>
        {
            requests.Add(request);
            return Task.FromResult(new GridResult<Trail>([.. Trails.Skip(request.StartIndex).Take(2)], Trails.Count));
        });
        cut.Render(parameters => parameters.Add(grid => grid.Striped, true));

        cut.Find("th[data-column=Name] button").Click();
        await cut.InvokeAsync(() => cut.Instance.RefreshAsync());

        Assert.Equal([new(0, 2, []), new(0, 2, [new("Name", SortDirection.Ascending)]),
            new(0, 2, [new("Name", SortDirection.Ascending)])], requests, new RequestComparer());
        Assert.Equal("1–2 of 5", cut.Find("[data-part=summary]").TextContent.Trim());
    }

    [Fact]
    public void DataProvider_ShouldBeToldThePageAndItsSize_WhenTheGridHasAPager()
    {
        var requests = new List<GridRequest>();
        var cut = RenderProvided(request =>
        {
            requests.Add(request);
            return Task.FromResult(new GridResult<Trail>([.. Trails.Skip(request.StartIndex).Take(2)], Trails.Count));
        });

        cut.Render(parameters => parameters.Add(grid => grid.Page, 3));

        Assert.Equal([(1, 2), (3, 2)], requests.Select(request => (request.Page, request.PageSize)));
    }

    [Fact]
    public void Loading_ShouldShowTheMessageAndNoBar_WhenThereAreNoRowsYet()
    {
        var cut = RenderTrails([], configure: parameters => parameters.Add(grid => grid.Loading, true));

        Assert.Equal("Loading…", cut.Find("[data-part=loading]").TextContent.Trim());
        Assert.DoesNotContain("tb-data-grid--reloading", cut.Find("[data-part=grid]").ClassList);
    }

    [Fact]
    public void LoadingContent_ShouldTakeTheMessagesPlaceButKeepItForScreenReaders_WhenThereAreNoRowsYet()
    {
        var cut = RenderTrails([], configure: parameters => parameters.Add(grid => grid.Loading, true)
            .Add(grid => grid.LoadingContent, (RenderFragment)(builder =>
                builder.AddMarkupContent(0, "<div class=\"skeleton-row\"></div>"))));

        var cell = cut.Find("[data-part=loading] td");
        Assert.Single(cell.QuerySelectorAll("[aria-hidden=true] > .skeleton-row"));
        Assert.Equal("Loading…", cell.QuerySelector(".tb-visually-hidden")!.TextContent);
        Assert.Equal("Loading…", cell.TextContent.Trim());
    }

    [Fact]
    public void ToolbarContent_ShouldShowTheBarWithItBeforeTheBuiltInControls_WhenGiven()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.ToolbarContent,
            (RenderFragment)(builder => builder.AddContent(0, "Trails"))));
        var withExport = RenderTrails(configure: parameters => parameters.Add(grid => grid.Exportable, true)
            .Add(grid => grid.ToolbarContent, (RenderFragment)(builder => builder.AddContent(0, "Trails"))));

        Assert.Equal("Trails", cut.Find("[data-part=toolbar] > [data-part=toolbar-content]").TextContent);
        Assert.Equal(["toolbar-content", "export"], withExport.Find("[data-part=toolbar]").Children
            .Select(child => child.GetAttribute("data-part")));
    }

    [Fact]
    public void Loading_ShouldShowTheBarAndKeepTheRows_WhenRowsReload()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.Loading, true));

        Assert.Contains("tb-data-grid--reloading", cut.Find("[data-part=grid]").ClassList);
        Assert.Equal(Trails.Count, cut.FindAll("[data-part=row]").Count);
        Assert.Empty(cut.FindAll("[data-part=loading]"));
        Assert.Equal("true", cut.Find("table").GetAttribute("aria-busy"));
        cut.Render(parameters => parameters.Add(grid => grid.Loading, false));

        Assert.DoesNotContain("tb-data-grid--reloading", cut.Find("[data-part=grid]").ClassList);
    }

    [Fact]
    public void DataProvider_ShouldCancelTheLastRequest_WhenANewOneStartsFirst()
    {
        var tokens = new List<CancellationToken>();
        var cut = RenderProvided((_, cancel) =>
        {
            tokens.Add(cancel);
            return tokens.Count == 1 ? new TaskCompletionSource<GridResult<Trail>>().Task
                : Task.FromResult(new GridResult<Trail>(Trails, Trails.Count));
        });
        Assert.Equal("true", cut.Find("table").GetAttribute("aria-busy"));
        Assert.Equal("Loading…", cut.Find("[data-part=loading]").TextContent.Trim());

        cut.Find("th[data-column=Name] button").Click();

        Assert.True(tokens[0].IsCancellationRequested);
        Assert.Null(cut.Find("table").GetAttribute("aria-busy"));
    }

    [Fact]
    public async Task DataProvider_ShouldIgnoreAReplacedLoadsFailure_WhenItEndsAfterTheNewerLoad()
    {
        var first = new TaskCompletionSource<GridResult<Trail>>();
        var failures = new List<Exception>();
        var calls = 0;
        var cut = RenderProvided((_, _) => ++calls == 1 ? first.Task
                : Task.FromResult(new GridResult<Trail>([.. Trails.Take(2)], Trails.Count)),
            parameters => parameters.Add(grid => grid.OnLoadFailed, (Exception error) => failures.Add(error)));
        cut.Find("th[data-column=Name] button").Click();

        // The replaced load ends with a provider's own error for the cancel.
        await cut.InvokeAsync(() => first.SetException(new InvalidOperationException("Cancelled upstream")));

        Assert.Empty(failures);
        Assert.Empty(cut.FindAll("[data-part=failed]"));
        Assert.Equal(2, cut.FindAll("tr[data-part=row]").Count);
    }

    [Fact]
    public void DataProvider_ShouldOfferToTryAgainAndRaiseTheFailure_WhenALoadFails()
    {
        Exception? failure = null;
        var fail = true;
        var cut = RenderProvided(_ => fail ? throw new InvalidOperationException("Down")
                : Task.FromResult(new GridResult<Trail>(Trails, Trails.Count)),
            parameters => parameters.Add(grid => grid.OnLoadFailed, (Exception error) => failure = error));
        Assert.Equal("Down", failure?.Message);
        fail = false;

        cut.Find("[data-part=failed] button").Click();

        Assert.Equal(5, cut.FindAll("tr[data-part=row]").Count);
    }

    [Fact]
    public void FailedContent_ShouldShowTheExceptionAndRetry_WhenALoadFails()
    {
        var announcer = Render<AnnouncerHost>();
        var fail = true;
        var cut = RenderProvided(_ => fail ? throw new InvalidOperationException("Down")
                : Task.FromResult(new GridResult<Trail>(Trails, Trails.Count)),
            parameters => parameters.Add(grid => grid.FailedContent, (RenderFragment<GridLoadFailure>)(failure =>
                builder =>
                {
                    builder.OpenElement(0, "button");
                    builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, failure.RetryAsync));
                    builder.AddContent(2, failure.Exception.Message);
                    builder.CloseElement();
                })));
        Assert.Equal("Down", cut.Find("[data-part=failed]").TextContent.Trim());
        announcer.WaitForAssertion(() =>
            Assert.Equal("Couldn't load the rows.", announcer.Find("[role=status] p").TextContent));
        fail = false;

        cut.Find("[data-part=failed] button").Click();

        Assert.Equal(5, cut.FindAll("tr[data-part=row]").Count);
    }

    [Fact]
    public async Task RefreshAsync_ShouldLoadTheGivenPageInOneRequest_WhenGivenAPage()
    {
        var starts = new List<int>();
        var pages = new List<int>();
        IRenderedComponent<TbDataGrid<Trail>>? cut = null;
        // PageChanged renders the new page back into the grid, as @bind-Page does.
        cut = RenderProvided(request =>
        {
            starts.Add(request.StartIndex);
            return Task.FromResult(new GridResult<Trail>([.. Trails.Skip(request.StartIndex).Take(2)], Trails.Count));
        }, parameters => parameters.Add(grid => grid.Page, 3).Add(grid => grid.PageChanged, (int page) =>
        {
            pages.Add(page);
            cut!.Render(parameters => parameters.Add(grid => grid.Page, page));
        }));
        starts.Clear();

        await cut.InvokeAsync(() => cut.Instance.RefreshAsync(1));

        Assert.Equal([0], starts);
        Assert.Equal([1], pages);
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], Names(cut));
    }

    [Fact]
    public async Task RefreshAsync_ShouldShowTheLastPageAndSaySoOnce_WhenAProviderAnswersAtOnceForAPagePastIt()
    {
        var pages = new List<int>();
        var cut = RenderProvided(request => Task.FromResult(
                new GridResult<Trail>([.. Trails.Skip(request.StartIndex).Take(2)], Trails.Count)),
            parameters => parameters.Add(grid => grid.PageChanged, (int page) => pages.Add(page)));

        await cut.InvokeAsync(() => cut.Instance.RefreshAsync(9));

        Assert.Equal([3], pages);
        Assert.Equal(["Lake Camp"], Names(cut));
    }

    [Fact]
    public async Task RefreshAsync_ShouldShowTheLastPageAndSaySoOnce_WhenGivenAPagePastIt()
    {
        var pages = new List<int>();
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.PageChanged, (int page) => pages.Add(page)));

        await cut.InvokeAsync(() => cut.Instance.RefreshAsync(9));

        Assert.Equal([3], pages);
        Assert.Equal(["Lake Camp"], Names(cut));
    }

    [Fact]
    public async Task RefreshAsync_ShouldShowTheGivenPage_WhenItemsAddedInPlaceMakeIt()
    {
        var pages = new List<int>();
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.PageChanged, (int page) => pages.Add(page)));
        trails.AddRange([new(6, "Summit Gate", 4.2, new(2026, 9, 1)), new(7, "Waterfall Spur", 2.3, new(2026, 9, 2))]);

        await cut.InvokeAsync(() => cut.Instance.RefreshAsync(4));

        Assert.Equal([4], pages);
        Assert.Equal(["Waterfall Spur"], Names(cut));
    }

    [Fact]
    public async Task RefreshAsync_ShouldShowTheLastPageAndSayNothing_WhenItemsRemovedInPlaceLeaveItThere()
    {
        var pages = new List<int>();
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, parameters => parameters.Add(grid => grid.PageSize, 2).Add(grid => grid.Page, 2)
            .Add(grid => grid.PageChanged, (int page) => pages.Add(page)));
        trails.RemoveRange(3, 2);

        await cut.InvokeAsync(() => cut.Instance.RefreshAsync(5));

        Assert.Empty(pages);
        Assert.Equal(["Cedar Flats"], Names(cut));
    }

    [Fact]
    public void DataProvider_ShouldSayTheLoadFailed_WhenALoadFails()
    {
        var announcer = Render<AnnouncerHost>();

        RenderProvided(_ => throw new InvalidOperationException("Down"));

        announcer.WaitForAssertion(() =>
            Assert.Equal("Couldn't load the rows.", announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public void DataProvider_ShouldSayThereIsNothingToShow_WhenALoadFindsNoRows()
    {
        var announcer = Render<AnnouncerHost>();

        RenderProvided(_ => Task.FromResult(new GridResult<Trail>([], 0)));

        announcer.WaitForAssertion(() =>
            Assert.Equal("Nothing to show.", announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public void DataProvider_ShouldSayNothing_WhenALoadFindsRows()
    {
        var announcer = Render<AnnouncerHost>();

        RenderProvided(_ => Task.FromResult(new GridResult<Trail>(Trails, Trails.Count)));

        Assert.Empty(announcer.FindAll("[role=status] p"));
    }

    [Fact]
    public void Render_ShouldShowTheEmptyContent_WhenThereAreNoRows()
    {
        var cut = RenderTrails([], parameters => parameters
            .Add(grid => grid.EmptyContent, (RenderFragment)(builder => builder.AddContent(0, "No trails yet."))));

        Assert.Equal("No trails yet.", cut.Find("[data-part=empty] td").TextContent.Trim());
        Assert.Equal("3", cut.Find("[data-part=empty] td").GetAttribute("colspan"));
    }

    [Fact]
    public async Task ScrollTo_ShouldGoToTheRowsPageAndScrollToIt_WhenItIsOnAnotherPage()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2));

        await cut.InvokeAsync(() => cut.Instance.ScrollToAsync(Trails.First(trail => trail.Id == 5)));

        Assert.Equal(["Lake Camp"], Names(cut));
        Assert.Single(Services.GetRequiredService<FakeBrowserService>().ScrolledTo);
    }

    [Fact]
    public void Render_ShouldDrawACellTemplateAndAHeaderOfItsOwn_WhenAColumnHasThem()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters
            .Add(grid => grid.Items, Trails).Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.KeySelector, trail => trail.Id).Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTemplateColumn<Trail>>(0);
                builder.AddAttribute(1, nameof(TbTemplateColumn<Trail>.Id), "plan");
                builder.AddAttribute(2, nameof(TbTemplateColumn<Trail>.Header),
                    (RenderFragment)(header => header.AddContent(0, "Plan it")));
                builder.AddAttribute(3, nameof(TbTemplateColumn<Trail>.CellTemplate),
                    (RenderFragment<Trail>)(trail => cell =>
                    cell.AddMarkupContent(0, $"<button>Plan {trail.Name}</button>")));
                builder.CloseComponent();
            })));

        Assert.Equal("Plan it", cut.Find("th").TextContent.Trim());
        Assert.Equal("Plan Cedar Flats", Row(cut, "3").QuerySelector("button")!.TextContent);
    }

    [Fact]
    public void Sort_ShouldAddToTheSorts_WhenTheKeyHasShiftButItsClickDoesnt()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.KeySelector, trail => trail.Id)
            .AddChildContent(Columns));
        cut.FindAll("[data-part=sort]")[0].Click();

        var next = cut.FindAll("[data-part=sort]")[1];
        next.KeyDown(new KeyboardEventArgs { Key = "Enter", ShiftKey = true });
        cut.FindAll("[data-part=sort]")[1].Click(new MouseEventArgs { Detail = 0 });

        Assert.Equal(2, cut.FindAll(".tb-data-grid__sort-order").Count);
    }

    [Fact]
    public void ScrollBox_ShouldStartAsANamedTabStop_WhenTheGridHasAHeight()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.Height, "10rem")
            .Add(grid => grid.KeySelector, trail => trail.Id).AddChildContent(Columns));

        var scroll = cut.Find("[data-part=scroll]");

        Assert.Equal("0", scroll.GetAttribute("tabindex"));
        Assert.Equal("region", scroll.GetAttribute("role"));
        Assert.Equal("Trails", scroll.GetAttribute("aria-label"));
    }

    [Fact]
    public void ScrollBox_ShouldStartAsANamedTabStopWithNoMaximum_WhenTheGridFills()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.Fill, true)
            .Add(grid => grid.KeySelector, trail => trail.Id).AddChildContent(Columns));

        var scroll = cut.Find("[data-part=scroll]");

        Assert.Equal(("0", "region", null), (scroll.GetAttribute("tabindex"), scroll.GetAttribute("role"),
            scroll.GetAttribute("style")));
        Assert.Superset(new HashSet<string> { "tb-data-grid--fill", "tb-data-grid--scrolls" },
            cut.Find("[data-part=grid]").ClassList.ToHashSet());
    }

    [Fact]
    public void ScrollBox_ShouldStartAsATabStopWithNoRegion_WhenTheGridHasNoName()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.Height, "10rem").Add(grid => grid.KeySelector, trail => trail.Id).AddChildContent(Columns));

        var scroll = cut.Find("[data-part=scroll]");

        Assert.Equal("0", scroll.GetAttribute("tabindex"));
        Assert.False(scroll.HasAttribute("role"));
    }

    [Fact]
    public void ScrollBox_ShouldNotStartAsATabStop_WhenCellNavigationScrollsIt()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.Height, "10rem")
            .Add(grid => grid.CellNavigation, true).Add(grid => grid.KeySelector, trail => trail.Id)
            .AddChildContent(Columns));

        Assert.False(cut.Find("[data-part=scroll]").HasAttribute("tabindex"));
    }

    [Fact]
    public void Sort_ShouldReplaceTheSorts_WhenAPointerClicksAfterAKeyWasLetGoElsewhere()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.KeySelector, trail => trail.Id)
            .AddChildContent(Columns));
        cut.FindAll("[data-part=sort]")[0].Click();

        cut.FindAll("[data-part=sort]")[1].KeyDown(new KeyboardEventArgs { Key = " ", ShiftKey = true });
        cut.FindAll("[data-part=sort]")[1].Click(new MouseEventArgs { Detail = 1 });

        Assert.Empty(cut.FindAll(".tb-data-grid__sort-order"));
    }

    [Fact]
    public void ScrollBox_ShouldNotStartAsATabStop_WhenTheGridHasNoHeight()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, Trails)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.KeySelector, trail => trail.Id)
            .AddChildContent(Columns));

        Assert.False(cut.Find("[data-part=scroll]").HasAttribute("tabindex"));
    }

    // The browser reports a row's clicks through its tbrowclick event, saying whether the row should ignore them.
    private static Task ClickAsync(IElement row, bool ignored = false) =>
        row.TriggerEventAsync("ontbrowclick", new RowClickEventArgs { Ignored = ignored });

    [Fact]
    public void Sort_ShouldSortTheItemsOnce_WhenTheParentRendersAgainAndARowIsSelected()
    {
        var sorted = 0;
        IReadOnlyCollection<Trail> selected = [];
        RenderFragment columns = builder =>
        {
            Columns(builder);
            builder.OpenComponent<TbTemplateColumn<Trail>>(10);
            builder.AddAttribute(11, nameof(TbTemplateColumn<Trail>.Id), "length");
            builder.AddAttribute(12, nameof(TbTemplateColumn<Trail>.Sortable), true);
            builder.AddAttribute(13, nameof(TbTemplateColumn<Trail>.SortBy), (Func<Trail, object?>)(trail =>
            {
                sorted++;
                return trail.LengthKm;
            }));
            builder.CloseComponent();
        };
        var cut = RenderTrails(columns: columns, configure: parameters => parameters
            .Add(grid => grid.Sorts, [new GridSort("length", SortDirection.Ascending)])
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));

        cut.Render(parameters => parameters.Add(grid => grid.Striped, true));
        Row(cut, "2").QuerySelector("input")!.Change(true);
        cut.Render(parameters => parameters.Add(grid => grid.SelectedItems, selected));

        Assert.Equal(Trails.Count, sorted);
        Assert.Equal(["Cedar Flats", "Fern Gully", "Pine Hollow", "Lake Camp", "Eagle Ridge"], Names(cut));
    }

    [Fact]
    public void Select_ShouldDrawOnlyTheSelectedRowAgain_WhenTheParentPassesTheSelectionBack()
    {
        var drawn = new List<int>();
        IReadOnlyCollection<Trail> selected = [];
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<TbTemplateColumn<Trail>>(0);
            builder.AddAttribute(1, nameof(TbTemplateColumn<Trail>.Id), "name");
            builder.AddAttribute(2, nameof(TbTemplateColumn<Trail>.CellTemplate),
                (RenderFragment<Trail>)(trail => cell =>
            {
                drawn.Add(trail.Id);
                cell.AddContent(0, trail.Name);
            }));
            builder.CloseComponent();
        };
        var cut = RenderTrails(columns: columns, configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));
        drawn.Clear();

        Row(cut, "3").QuerySelector("input")!.Change(true);
        cut.Render(parameters => parameters.Add(grid => grid.SelectedItems, selected));

        Assert.Equal([3], drawn);
        Assert.NotNull(Row(cut, "3").GetAttribute("data-selected"));
    }

    [Fact]
    public async Task RenderRows_ShouldDrawTheCellsAgain_WhenWhatTheyShowChanged()
    {
        var editing = 0;
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<TbTemplateColumn<Trail>>(0);
            builder.AddAttribute(1, nameof(TbTemplateColumn<Trail>.Id), "name");
            builder.AddAttribute(2, nameof(TbTemplateColumn<Trail>.CellTemplate),
                (RenderFragment<Trail>)(trail => cell =>
                cell.AddContent(0, trail.Id == editing ? "Editing" : trail.Name)));
            builder.CloseComponent();
        };
        var cut = RenderTrails(columns: columns);

        editing = 2;
        await cut.InvokeAsync(cut.Instance.RenderRows);

        Assert.Equal("Editing", Row(cut, "2").QuerySelector("td")!.TextContent);
        Assert.Equal("Pine Hollow", Row(cut, "1").QuerySelector("td")!.TextContent);
    }

    [Theory]
    [InlineData(true, "Cancel")]
    [InlineData(false, "Pine Hollow")]
    public void RowsVersion_ShouldDrawEveryRowAgainOnlyWhenItChanges_WhenTheParentRenders(bool changed,
        string expected)
    {
        var canCancel = false;
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<TbTemplateColumn<Trail>>(0);
            builder.AddAttribute(1, nameof(TbTemplateColumn<Trail>.Id), "name");
            builder.AddAttribute(2, nameof(TbTemplateColumn<Trail>.CellTemplate),
                (RenderFragment<Trail>)(trail => cell =>
                cell.AddContent(0, canCancel ? "Cancel" : trail.Name)));
            builder.CloseComponent();
        };
        var cut = RenderTrails(columns: columns,
            configure: parameters => parameters.Add(grid => grid.RowsVersion, false));

        canCancel = true;
        cut.Render(parameters => parameters.Add(grid => grid.RowsVersion, changed));

        Assert.Equal(expected, Row(cut, "1").QuerySelector("td")!.TextContent);
    }

    [Fact]
    public void RowClass_ShouldRedrawTheRowsWhoseClassChanged_WhenWhatItReadsFromOutsideTheItemChanges()
    {
        var current = 1;
        var cut = RenderTrails(configure: parameters =>
            parameters.Add(grid => grid.RowClass, trail => trail.Id == current ? "is-current" : null));

        current = 2;
        cut.Render();

        Assert.DoesNotContain("is-current", Row(cut, "1").ClassList);
        Assert.Contains("is-current", Row(cut, "2").ClassList);
    }

    [Fact]
    public void RowLabel_ShouldRenameTheRowsWhoseLabelChanged_WhenWhatItReadsFromOutsideTheItemChanges()
    {
        var suffix = "";
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.SelectionMode,
            SelectionMode.Multiple).Add(grid => grid.RowLabel, trail => trail.Name + suffix));

        suffix = " (closed)";
        cut.Render();

        Assert.Equal("Select Pine Hollow (closed)",
            Row(cut, "1").QuerySelector("[data-part=select] input")!.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Items_ShouldShowChangesMadeInPlace_WhenRefreshed()
    {
        List<Shelter> shelters = [new(1, "Pine Hut"), new(2, "Ridge Hut")];
        var cut = Render<TbDataGrid<Shelter>>(parameters => parameters.Add(grid => grid.Items, shelters)
            .Add(grid => grid.AriaLabel, "Shelters").Add(grid => grid.KeySelector, shelter => shelter.Id)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Shelter, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Shelter, object?>.Field),
                    (Expression<Func<Shelter, object?>>)(shelter => shelter.Name));
                builder.CloseComponent();
            })));
        shelters[0].Name = "Pine Lodge";
        shelters.Add(new(3, "Lake Hut"));

        cut.Render(parameters => parameters.Add(grid => grid.Striped, true));
        Assert.Equal(["Pine Hut", "Ridge Hut"], cut.FindAll("tr[data-part=row] td").Select(cell => cell.TextContent));
        await cut.InvokeAsync(cut.Instance.RefreshAsync);

        Assert.Equal(["Pine Lodge", "Ridge Hut", "Lake Hut"],
            cut.FindAll("tr[data-part=row] td").Select(cell => cell.TextContent));
    }

    [Fact]
    public async Task RowVersion_ShouldDrawAndSortChangesMadeInPlace_WhenTheParentRendersAgain()
    {
        List<Shelter> huts = [new(1, "Pine Hut"), new(2, "Ridge Hut")];
        var cut = Render<TbDataGrid<Shelter>>(parameters => parameters.Add(grid => grid.Items, huts)
            .Add(grid => grid.AriaLabel, "Huts").Add(grid => grid.KeySelector, hut => hut.Id)
            .Add(grid => grid.RowVersion, hut => hut.Version)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Shelter, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Shelter, object?>.Field),
                    (Expression<Func<Shelter, object?>>)(hut => hut.Name));
                builder.AddAttribute(2, nameof(TbColumn<Shelter, object?>.Sortable), true);
                builder.CloseComponent();
            })));
        await cut.Tb().Grid("Huts").SortAsync("Name");
        huts[0].Name = "Zion Hut";
        huts[0].Version++;

        cut.Render(parameters => parameters.Add(grid => grid.Striped, true));

        Assert.Equal(["Ridge Hut", "Zion Hut"], cut.FindAll("tr[data-part=row] td").Select(cell => cell.TextContent));
    }

    [Fact]
    public void Sort_ShouldSortTheItemsOnce_WhenTheParentPassesTheSortsBack()
    {
        var sorted = 0;
        IReadOnlyList<GridSort> sorts = [];
        var cut = RenderTrails(columns: builder =>
        {
            builder.OpenComponent<TbTemplateColumn<Trail>>(0);
            builder.AddAttribute(1, nameof(TbTemplateColumn<Trail>.Id), "length");
            builder.AddAttribute(2, nameof(TbTemplateColumn<Trail>.Sortable), true);
            builder.AddAttribute(3, nameof(TbTemplateColumn<Trail>.SortBy), (Func<Trail, object?>)(trail =>
            {
                sorted++;
                return trail.LengthKm;
            }));
            builder.CloseComponent();
        }, configure: parameters => parameters
            .Add(grid => grid.SortsChanged, (IReadOnlyList<GridSort> changed) => sorts = changed));

        cut.Find("th[data-column=length] button").Click();
        cut.Render(parameters => parameters.Add(grid => grid.Sorts, [.. sorts]));

        Assert.Equal(Trails.Count, sorted);
    }

    [Fact]
    public void Render_ShouldDrawEditedItems_WhenTheParentPassesANewCollection()
    {
        List<Shelter> shelters = [new(1, "Pine Hut"), new(2, "Ridge Hut")];
        var cut = Render<TbDataGrid<Shelter>>(parameters => parameters.Add(grid => grid.Items, shelters)
            .Add(grid => grid.AriaLabel, "Shelters").Add(grid => grid.KeySelector, shelter => shelter.Id)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Shelter, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Shelter, object?>.Field),
                    (Expression<Func<Shelter, object?>>)(shelter => shelter.Name));
                builder.CloseComponent();
            })));
        shelters[0].Name = "Pine Lodge";

        cut.Render(parameters => parameters.Add(grid => grid.Items, [.. shelters]));

        Assert.Equal(["Pine Lodge", "Ridge Hut"], cut.FindAll("tr[data-part=row] td").Select(cell => cell.TextContent));
    }

    [Fact]
    public void Render_ShouldDrawARowAgain_WhenItsItemIsReplaced()
    {
        var cut = RenderTrails();

        cut.Render(parameters => parameters.Add(grid => grid.Items,
            [Trails[0] with { Name = "Pine Hollow Loop" }, .. Trails.Skip(1)]));

        Assert.Equal("Pine Hollow Loop", Names(cut)[0]);
    }

    [Fact]
    public void Render_ShouldDropAColumnsCells_WhenTheColumnIsRemoved()
    {
        var showLength = true;
        var cut = RenderTrails(columns: builder =>
        {
            Columns(builder);
            if (showLength)
            {
                builder.OpenComponent<TbColumn<Trail, object?>>(10);
                builder.AddAttribute(11, nameof(TbColumn<Trail, object?>.Id), "length");
                builder.AddAttribute(12, nameof(TbColumn<Trail, object?>.Field),
                    (Expression<Func<Trail, object?>>)(trail => trail.LengthKm));
                builder.CloseComponent();
            }
        });

        showLength = false;
        cut.Render(parameters => parameters.Add(grid => grid.Striped, true));

        Assert.Empty(cut.FindAll("td[data-column=length]"));
    }

    [Fact]
    public void Render_ShouldGiveEveryRowACheckbox_WhenSelectionIsTurnedOn()
    {
        var cut = RenderTrails();

        cut.Render(parameters => parameters.Add(grid => grid.SelectionMode, SelectionMode.Multiple));

        Assert.Equal(Trails.Count, cut.FindAll("tr[data-part=row] input[type=checkbox]").Count);
    }

    [Fact]
    public void RowMove_ShouldTellTheScriptToWaitForReordering_WhenRowsCanMoveFromTheStart()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/data-grid.js");
        module.SetupModule("createDataGrid", _ => true).Mode = JSRuntimeMode.Loose;
        List<Trail> trails = [.. Trails];

        var cut = RenderTrails(trails, parameters => parameters
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails)));

        cut.WaitForAssertion(() => Assert.Equal(true, module.Invocations["createDataGrid"].Single().Arguments[1]));
    }

    [Fact]
    public void RowMove_ShouldMarkTheGridUnreadyUntilRowsCanMove_WhenOnMoveIsAddedLater()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/data-grid.js");
        var script = module.SetupModule("createDataGrid", _ => true);
        script.SetupVoid("setReady", _ => true).SetVoidResult();
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails);
        cut.WaitForAssertion(() => Assert.Equal(false, module.Invocations["createDataGrid"].Single().Arguments[1]));

        cut.Render(parameters => parameters
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails)));

        cut.WaitForAssertion(() => Assert.Equal([false, true],
            script.Invocations["setReady"].Select(call => (bool)call.Arguments[0]!)));
    }

    [Fact]
    public void RowMove_ShouldDrawAndStartNoMenuForItsHandles_WhenALongGridRenders()
    {
        List<Trail> trails = [.. Enumerable.Range(1, 500).Select(id => new Trail(id, $"Trail {id}", id, default))];

        var cut = RenderTrails(trails, parameters => parameters
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails)));

        Assert.Equal(500, cut.FindAll("[data-part=handle] > [data-part=trigger]").Count);
        Assert.Empty(cut.FindAll("[data-part=handle] [role=menu]"));
        Assert.Empty(JSInterop.Invocations["createMenu"]);
    }

    [Fact]
    public async Task RowMove_ShouldMoveAmongAllTheItemsAndFollowTheRowToItsPage_WhenAHandleKeyIsPressed()
    {
        List<Trail> trails = [.. Trails];
        var announcer = Render<AnnouncerHost>();
        var cut = RenderTrails(trails, parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails)));
        Assert.Equal("Move Pine Hollow", cut.Find("[data-part=handle] > [data-part=trigger]")
            .GetAttribute("aria-label"));

        await cut.InvokeAsync(() => MoveEvents().OnKey("1", "End"));

        Assert.Equal("Pine Hollow", trails[^1].Name);
        Assert.Equal(["Pine Hollow"], Names(cut));
        announcer.WaitForAssertion(() => Assert.Equal("Pine Hollow moved to position 5 of 5.",
            announcer.FindAll("[role=status] p").Last().TextContent));
    }

    [Fact]
    public async Task RowMove_ShouldCountAmongAllTheItems_WhenTheRowIsOnALaterPage()
    {
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.Page, 2).Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails)));

        await cut.InvokeAsync(() => MoveEvents().OnKey("4", "Home"));

        Assert.Equal("Fern Gully", trails[0].Name);
        Assert.Equal(["Fern Gully", "Pine Hollow"], Names(cut));
    }

    [Fact]
    public async Task RowMove_ShouldAskFirstAndLeaveTheOrder_WhenTheMoveIsRefused()
    {
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, parameters => parameters
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails))
            .Add(grid => grid.CanMove, move => Task.FromResult(move.To == 0
                ? MoveCheck.Refuse("Pine Hollow stays first.") : MoveCheck.Allow)));

        var refused = await cut.InvokeAsync(() => MoveEvents().OnDragOver("3", "1", before: true));
        await cut.InvokeAsync(() => MoveEvents().OnDrop("3", "1", before: true));
        await cut.InvokeAsync(() => MoveEvents().OnDrop("1", "3", before: false));

        Assert.False(refused.Allowed);
        Assert.Equal(["Eagle Ridge", "Cedar Flats", "Pine Hollow", "Fern Gully", "Lake Camp"], Names(cut));
    }

    [Fact]
    public async Task RowMove_ShouldCountARefusalButNoFailure_WhenCanMoveRefusesInAGridWithATelemetryName()
    {
        using var telemetry = this.CollectTelemetry();
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, parameters => parameters.Add(grid => grid.TelemetryName, "trail-grid")
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails))
            .Add(grid => grid.CanMove, _ => Task.FromResult(MoveCheck.Refuse("Pine Hollow stays first."))));

        await cut.InvokeAsync(() => MoveEvents().OnDrop("3", "1", before: true));

        Assert.Equal(["refuse"], telemetry.Used("trail-grid").Select(use => use.Action));
        Assert.Empty(telemetry.Failed("trail-grid"));
    }

    [Fact]
    public async Task RowMove_ShouldAskAndMoveOnce_WhenAKeyComesAgainWhileCanMoveRuns()
    {
        List<Trail> trails = [.. Trails];
        var asks = 0;
        var held = new TaskCompletionSource<MoveCheck>();
        var cut = RenderTrails(trails, parameters => parameters
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails))
            .Add(grid => grid.CanMove, _ =>
            {
                asks++;
                return held.Task;
            }));

        var first = cut.InvokeAsync(() => MoveEvents().OnKey("1", "ArrowDown"));
        var second = cut.InvokeAsync(() => MoveEvents().OnKey("1", "ArrowDown"));
        await cut.InvokeAsync(() => held.SetResult(MoveCheck.Allow));
        await Task.WhenAll(first, second);

        Assert.Equal(1, asks);
        Assert.Equal(["Eagle Ridge", "Pine Hollow", "Cedar Flats", "Fern Gully", "Lake Camp"], Names(cut));
    }

    [Fact]
    public async Task RowMove_ShouldTurnOffTheMenusMovesCanMoveRefuses_WhenItOpens()
    {
        using var telemetry = this.CollectTelemetry();
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, parameters => parameters.Add(grid => grid.PageSize, 2).Add(grid => grid.Page, 2)
            .Add(grid => grid.TelemetryName, "trail-grid")
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails))
            .Add(grid => grid.CanMove, move => Task.FromResult(move.To == 0
                ? MoveCheck.Refuse("Pine Hollow stays first.") : MoveCheck.Allow)));

        await OpenMoveMenuAsync(cut, "4");

        // Fern Gully is fourth of all five rows, so only Move to start goes to the first place.
        Assert.Equal([null, null, "true", null], MovesTurnedOff(cut, "4"));
        Assert.DoesNotContain("refuse", telemetry.Used("trail-grid").Select(use => use.Action));
    }

    [Fact]
    public async Task RowMove_ShouldForgetWhatCanMoveRefused_WhenTheMenuCloses()
    {
        List<Trail> trails = [.. Trails];
        var answer = Task.FromResult(MoveCheck.Refuse("The order is locked."));
        var cut = RenderTrails(trails, parameters => parameters
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails))
            .Add(grid => grid.CanMove, _ => answer));
        var events = await OpenMoveMenuAsync(cut, "2");
        Assert.Equal(["true", "true", "true", "true"], MovesTurnedOff(cut, "2"));
        await cut.InvokeAsync(() => events.OnToggle(false));

        // The next opening waits for the app, so only an answer kept from before could turn a move off meanwhile.
        var pending = new TaskCompletionSource<MoveCheck>();
        answer = pending.Task;
        var opening = cut.InvokeAsync(() => events.OnToggle(true));

        Assert.Equal([null, null, null, null], MovesTurnedOff(cut, "2"));
        pending.SetResult(MoveCheck.Allow);
        await opening;
    }

    [Fact]
    public async Task MoveRowAsync_ShouldThrowAndMoveNothing_WhenCanMoveRefusesTheMove()
    {
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, parameters => parameters
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails))
            .Add(grid => grid.CanMove, _ => Task.FromResult(MoveCheck.Refuse("The order is locked."))));
        var grid = cut.Tb().Grid("Trails");

        await Assert.ThrowsAsync<InvalidOperationException>(() => grid.MoveRowAsync("Pine Hollow", 1));

        Assert.Equal(Trails, trails);
    }

    [Fact]
    public async Task MoveRowAsync_ShouldThrowAndKeepTheStepsMadeBefore_WhenCanMoveRefusesALaterStep()
    {
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, parameters => parameters
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails))
            .Add(grid => grid.CanMove, move => Task.FromResult(move.To == 2
                ? MoveCheck.Refuse("Cedar Flats stays third.") : MoveCheck.Allow)));
        var grid = cut.Tb().Grid("Trails");

        await Assert.ThrowsAsync<InvalidOperationException>(() => grid.MoveRowAsync("Pine Hollow", 2));

        Assert.Equal(["Eagle Ridge", "Pine Hollow", "Cedar Flats", "Fern Gully", "Lake Camp"], Names(cut));
    }

    // Opens the row's move menu as its script would, and returns the menu's events.
    private async Task<MenuEvents> OpenMoveMenuAsync(IRenderedComponent<TbDataGrid<Trail>> cut, string key)
    {
        Row(cut, key).QuerySelector("[data-part=handle] [aria-haspopup=menu]")!.TriggerEvent("onpointerenter", new());
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;
        await cut.InvokeAsync(() => events.OnToggle(true));
        return events;
    }

    // Each of Move up, Move down, Move to start and Move to end in the row's handle menu: "true" when turned off.
    private static IEnumerable<string?> MovesTurnedOff(IRenderedComponent<TbDataGrid<Trail>> cut, string key) =>
        Row(cut, key).QuerySelectorAll("[role=menuitem]").Select(item => item.GetAttribute("aria-disabled"));

    [Fact]
    public async Task RowMove_ShouldTurnTheHandlesOffAndSayWhy_WhenTheGridIsSorted()
    {
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, parameters => parameters
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails))
            .Add(grid => grid.Sorts, [new GridSort("Name", SortDirection.Ascending)]));

        await cut.InvokeAsync(() => MoveEvents().OnKey("1", "ArrowDown"));

        Assert.Equal(Trails.Count, cut.FindAll("[data-part=handle]").Count);
        Assert.All(cut.FindAll("[data-part=handle] [aria-haspopup=menu]"),
            trigger => Assert.Equal("true", trigger.GetAttribute("aria-disabled")));
        Assert.Equal("Rows can't move while they're sorted, filtered or grouped.",
            cut.Find("[data-part=handle] [data-part=reason]").TextContent);
        Assert.Equal(Trails, trails);
    }

    [Fact]
    public async Task RowMove_ShouldKeepTheColumnAndTurnTheHandlesOffAndOn_WhenTheGridIsSortedAndUnsortedWhileShown()
    {
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, parameters => parameters
            .Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails)));
        var sort = cut.Find("th[data-column=Name] [data-part=sort]");

        await sort.ClickAsync(new());
        Assert.Single(cut.FindAll("[data-part=order]"));
        Assert.All(cut.FindAll("[data-part=handle] [aria-haspopup=menu]"),
            trigger => Assert.Equal("true", trigger.GetAttribute("aria-disabled")));
        Assert.All(cut.FindAll("tr[data-part=row]"), row =>
            Assert.Equal(cut.FindAll("thead th").Count, row.QuerySelectorAll("td").Length));
        await cut.Find("th[data-column=Name] [data-part=sort]").ClickAsync(new());
        await cut.Find("th[data-column=Name] [data-part=sort]").ClickAsync(new());

        Assert.Equal(Trails.Count, cut.FindAll("[data-part=handle]").Count);
        Assert.Empty(cut.FindAll("[data-part=handle] [aria-haspopup=menu][aria-disabled=true]"));
        Assert.Single(cut.FindAll("[data-part=order]"));
    }

    [Fact]
    public void Render_ShouldMovePinnedColumnsToTheirSides_WhenColumnsArePinned()
    {
        var cut = RenderTrails(columns: PinnedColumns(ColumnPin.End, ColumnPin.None, ColumnPin.Start));

        var headers = cut.FindAll("thead tr:first-child th");
        Assert.Equal(["LastHiked", "LengthKm", "Name"], headers.Select(header => header.GetAttribute("data-column")));
        Assert.Equal(["start", null, "end"], headers.Select(header => header.GetAttribute("data-pinned")));
        Assert.Equal("width: 9rem; inset-inline-start: var(--_tb-data-grid-pin-0, 0px)",
            headers[0].GetAttribute("style"));
        Assert.Null(headers[1].GetAttribute("style"));
        var cells = Row(cut, "1").QuerySelectorAll("td");
        Assert.Equal(["LastHiked", "LengthKm", "Name"], cells.Select(cell => cell.GetAttribute("data-column")));
        Assert.Equal(["start", null, "end"], cells.Select(cell => cell.GetAttribute("data-pinned")));
        Assert.Equal("inset-inline-end: var(--_tb-data-grid-pin-end-0, 0px)", cells[2].GetAttribute("style"));
    }

    [Fact]
    public void Render_ShouldPinTheOrderAndSelectionColumnsFirst_WhenAColumnIsPinnedAtTheStart()
    {
        List<Trail> trails = [.. Trails];
        var cut = RenderTrails(trails, parameters => parameters.Add(grid => grid.SelectionMode,
            SelectionMode.Multiple).Add(grid => grid.OnMove, (SortableMove<Trail> move) => move.ApplyTo(trails)),
            PinnedColumns(ColumnPin.Start, ColumnPin.Start, ColumnPin.None));

        var styles = Enumerable.Range(0, 4).Select(slot => $"inset-inline-start: var(--_tb-data-grid-pin-{slot}, 0px)");
        Assert.All(cut.FindAll("tr"), row =>
        {
            var cells = row.Children;
            Assert.Equal(["start", "start", "start", "start", null],
                cells.Select(cell => cell.GetAttribute("data-pinned")));
            // Name is text, so its header also has a min-inline-size, ahead of the pin's inset.
            var name = cells[2].ClassList.Contains("tb-data-grid__header") ? "min-inline-size: 8rem; " : "";
            Assert.Equal(styles.Select((style, at) => at == 2 ? name + style : style),
                cells.Take(4).Select(cell => cell.GetAttribute("style")));
        });
    }

    [Fact]
    public void Render_ShouldKeepADateOnOneLine_WhenAColumnHoldsDates()
    {
        var cut = RenderTrails();

        Assert.Contains("tb-data-grid__cell--nowrap", cut.Find("td[data-column=LastHiked]").ClassList);
        Assert.DoesNotContain("tb-data-grid__cell--nowrap", cut.Find("td[data-column=Name]").ClassList);
    }

    [Fact]
    public void Render_ShouldCountEndPinsFromTheEndAndLeaveTheSelectionColumnUnpinned_WhenOnlyEndIsPinned()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.SelectionMode,
            SelectionMode.Single), columns: PinnedColumns(ColumnPin.None, ColumnPin.End, ColumnPin.End));

        var cells = Row(cut, "1").Children;
        Assert.Equal([null, null, "end", "end"], cells.Select(cell => cell.GetAttribute("data-pinned")));
        Assert.Equal([null, null, "inset-inline-end: var(--_tb-data-grid-pin-end-1, 0px)",
            "inset-inline-end: var(--_tb-data-grid-pin-end-0, 0px)"], cells.Select(cell => cell.GetAttribute("style")));
    }

    [Fact]
    public void Render_ShouldMoveTheColumnInEveryRow_WhenItIsPinnedAfterTheFirstRender()
    {
        var cut = RenderTrails(columns: PinnedColumns(ColumnPin.None, ColumnPin.None, ColumnPin.None));

        cut.Render(parameters => parameters.Add(grid => grid.ChildContent,
            PinnedColumns(ColumnPin.None, ColumnPin.Start, ColumnPin.None)));

        Assert.Equal(["LengthKm", "Name", "LastHiked"],
            Row(cut, "1").QuerySelectorAll("td").Select(cell => cell.GetAttribute("data-column")));
        Assert.Equal("start", Row(cut, "1").QuerySelector("td[data-column=LengthKm]")!.GetAttribute("data-pinned"));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("10rem", 2)]
    public void Virtualize_ShouldThrow_WhenGivenNoHeightOrAPageSize(string? height, int? pageSize)
    {
        var error = Assert.Throws<InvalidOperationException>(() => RenderTrails(configure: parameters => parameters
            .Add(grid => grid.Virtualize, true).Add(grid => grid.Height, height).Add(grid => grid.PageSize, pageSize)));

        Assert.Contains("Height", error.Message);
    }

    [Fact]
    public void Virtualize_ShouldCountEveryRow_WhenTheGridFillsInsteadOfHavingAHeight()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.Virtualize, true)
            .Add(grid => grid.Fill, true));

        Assert.Equal("6", cut.Find("table").GetAttribute("aria-rowcount"));
    }

    [Fact]
    public void Paged_ShouldCountEveryRowAndNumberThePagesRowsAmongThem_WhenOnALaterPage()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.Page, 2));

        Assert.Equal("6", cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Equal("1", cut.Find("thead tr").GetAttribute("aria-rowindex"));
        Assert.Equal(["4", "5"],
            cut.FindAll("tbody tr[data-part=row]").Select(row => row.GetAttribute("aria-rowindex")));
    }

    [Fact]
    public async Task Paged_ShouldNumberTheRowsAgain_WhenASortMovesThemOnThePage()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 5));

        await cut.Tb().Grid("Trails").SortAsync("Name");

        Assert.Equal(["Cedar Flats", "Eagle Ridge", "Fern Gully", "Lake Camp", "Pine Hollow"], Names(cut));
        Assert.Equal(["2", "3", "4", "5", "6"], cut.FindAll("tbody tr[data-part=row]")
            .Select(row => row.GetAttribute("aria-rowindex")));
    }

    [Fact]
    public void Paged_ShouldLeaveRowNumbersToThePageOrder_WhenRowsHaveDetails()
    {
        RenderFragment<Trail> detail = trail => builder => builder.AddContent(0, trail.Name);
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.DetailTemplate, detail));

        Assert.Null(cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Empty(cut.FindAll("tr[aria-rowindex]"));
    }

    [Fact]
    public void Virtualize_ShouldCountEveryRowAndPlaceEachDrawnOne_WhenItemsAreHeld()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.Virtualize, true)
            .Add(grid => grid.Height, "10rem").Add(grid => grid.Striped, true)
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple));

        Assert.Equal("6", cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Equal("2", Row(cut, "1").GetAttribute("aria-rowindex"));
        Assert.Equal("3", Row(cut, "2").GetAttribute("aria-rowindex"));
        Assert.DoesNotContain("tb-data-grid__row--stripe", Row(cut, "1").ClassList);
        Assert.Contains("tb-data-grid__row--stripe", Row(cut, "2").ClassList);
        Assert.Single(cut.FindAll("[data-part=select-all]"));
    }

    [Fact]
    public void Virtualize_ShouldOfferNoBoxThatSelectsEveryRow_WhenAProviderLoadsThem()
    {
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.DataProvider, (_, _) => Task.FromResult(new GridResult<Trail>(Trails, Trails.Count)))
            .Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "10rem")
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple).Add(grid => grid.ChildContent, Columns));

        Assert.Empty(cut.FindAll("[data-part=select-all]"));
        Assert.Equal("Select", cut.Find("th[data-part=select]").TextContent.Trim());
    }

    [Fact]
    public async Task Virtualize_ShouldAskTheProviderAgainSorted_WhenAColumnIsSorted()
    {
        List<GridRequest> requests = [];
        var cut = RenderVirtualProvided((request, _) =>
        {
            requests.Add(request);
            return Task.FromResult(new GridResult<Trail>([.. Trails.Skip(request.StartIndex)], Trails.Count));
        });
        cut.WaitForAssertion(() => Assert.Equal("Pine Hollow", Names(cut).FirstOrDefault()));

        await cut.Find("th[data-column=Name] [data-part=sort]").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.Equal([new GridSort("Name", SortDirection.Ascending)], requests[^1].Sorts));
        Assert.Equal(0, requests[^1].StartIndex);
    }

    [Fact]
    public void Virtualize_ShouldOfferToTryAgain_WhenTheProviderFails()
    {
        Exception? failed = null;
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.DataProvider, (_, _) => Task.FromException<GridResult<Trail>>(new IOException("Down")))
            .Add(grid => grid.OnLoadFailed, (Exception exception) => failed = exception)
            .Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "10rem")
            .Add(grid => grid.ChildContent, Columns));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-part=failed]")));
        Assert.IsType<IOException>(failed);
        Assert.Null(cut.Find("table").GetAttribute("aria-busy"));
    }

    [Fact]
    public async Task Virtualize_ShouldKeepTheNewerRows_WhenAnOlderLoadFinishesLast()
    {
        List<TaskCompletionSource<GridResult<Trail>>> loads = [];
        var cut = RenderVirtualProvided((_, _) =>
        {
            loads.Add(new());
            return loads[^1].Task;
        });
        cut.WaitForAssertion(() => Assert.Single(loads));
        // The sort doesn't finish until its rows load, so it's awaited after they arrive.
        var sorting = cut.Find("th[data-column=Name] [data-part=sort]").ClickAsync(new());
        cut.WaitForAssertion(() => Assert.Equal(2, loads.Count));

        await cut.InvokeAsync(() => loads[1].SetResult(new(Trails, Trails.Count)));
        await sorting;
        cut.WaitForAssertion(() => Assert.Equal(Trails.Count, Names(cut).Count));
        await cut.InvokeAsync(() => loads[0].SetResult(new([], 0)));

        Assert.Empty(cut.FindAll("[data-part=empty]"));
        Assert.Equal("6", cut.Find("table").GetAttribute("aria-rowcount"));
    }

    [Fact]
    public void Virtualize_ShouldShowNoEmptyRow_WhenALoadReturnsNoRowsButCountsSome()
    {
        var cut = RenderVirtualProvided((_, _) => Task.FromResult(new GridResult<Trail>([], Trails.Count)));

        cut.WaitForAssertion(() => Assert.Equal("6", cut.Find("table").GetAttribute("aria-rowcount")));
        Assert.Empty(cut.FindAll("[data-part=empty]"));
    }

    [Fact]
    public void Virtualize_ShouldSayThereIsNothingToShow_WhenTheFirstLoadFindsNoRows()
    {
        var announcer = Render<AnnouncerHost>();

        var cut = RenderVirtualProvided((_, _) => Task.FromResult(new GridResult<Trail>([], 0)));

        announcer.WaitForAssertion(() =>
            Assert.Equal("Nothing to show.", announcer.Find("[role=status] p").TextContent));
        Assert.NotNull(cut.Find("[data-part=empty]"));
    }

    [Fact]
    public void CellNavigation_ShouldMakeTheTableAGridWhoseRowsSayIfSelected_WhenOn()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.CellNavigation, true)
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple).Add(grid => grid.SelectedItems, [Trails[1]]));

        Assert.Equal("grid", cut.Find("table").GetAttribute("role"));
        Assert.Equal("true", cut.Find("table").GetAttribute("aria-multiselectable"));
        Assert.Equal("false", Row(cut, "1").GetAttribute("aria-selected"));
        Assert.Equal("true", Row(cut, "2").GetAttribute("aria-selected"));
    }

    [Fact]
    public void CellNavigation_ShouldTakeSelectionOffTheRows_WhenTurnedOff()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.CellNavigation, true)
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple).Add(grid => grid.SelectedItems, [Trails[1]]));

        cut.Render(parameters => parameters.Add(grid => grid.CellNavigation, false));

        Assert.Null(Row(cut, "2").GetAttribute("aria-selected"));
    }

    [Fact]
    public void CellNavigation_ShouldLeaveAPlainTable_WhenOff()
    {
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple).Add(grid => grid.SelectedItems, [Trails[1]]));

        Assert.Null(cut.Find("table").GetAttribute("role"));
        Assert.Null(cut.Find("table").GetAttribute("aria-multiselectable"));
        Assert.Null(Row(cut, "2").GetAttribute("aria-selected"));
    }

    [Fact]
    public void Render_ShouldWriteYesNoAndEnumNamesInWords_WhenGivenNoFormat()
    {
        var cut = RenderCamps(null, new Camp(1, Season.AllYear, true, Amenities.Water | Amenities.FirePit, null),
            new Camp(2, Season.Summer, false, Amenities.None, false));

        Assert.Equal(["All year", "Yes", "Fire pit, Water", ""], CellsOf(cut, "1"));
        Assert.Equal(["Summer", "No", "None", "No"], CellsOf(cut, "2"));
    }

    [Fact]
    public void Render_ShouldWriteTheEnumsOwnName_WhenGivenFormatG()
    {
        var cut = RenderCamps("G", new Camp(1, Season.AllYear, true, Amenities.FirePit, null));

        Assert.Equal("AllYear", CellsOf(cut, "1")[0]);
    }

    private IRenderedComponent<TbDataGrid<Camp>> RenderCamps(string? seasonFormat, params Camp[] camps) =>
        Render<TbDataGrid<Camp>>(parameters => parameters.Add(grid => grid.Items, camps)
            .Add(grid => grid.AriaLabel, "Camps").Add(grid => grid.KeySelector, camp => camp.Id)
            .AddChildContent<TbColumn<Camp, object?>>(column => column.Add(season => season.Field, camp => camp.Season)
                .Add(season => season.Format, seasonFormat))
            .AddChildContent<TbColumn<Camp, object?>>(column => column.Add(water => water.Field, camp => camp.Water))
            .AddChildContent<TbColumn<Camp, object?>>(column => column.Add(amenities => amenities.Field,
                camp => camp.Amenities))
            .AddChildContent<TbColumn<Camp, object?>>(column => column.Add(shade => shade.Field, camp => camp.Shade)));

    private static List<string> CellsOf(IRenderedComponent<TbDataGrid<Camp>> cut, string key) =>
        [.. cut.FindAll($"tr[data-key='{key}'] td").Select(cell => cell.TextContent.Trim())];

    private SortableEvents MoveEvents() =>
        ((DotNetObjectReference<SortableEvents>)JSInterop.Invocations["attachSortable"].Single().Arguments[1]!).Value;

    private static List<string> Names(IRenderedComponent<TbDataGrid<Trail>> cut) =>
        [.. cut.FindAll("tr[data-part=row] td[data-column=Name]").Select(cell => cell.TextContent)];

    private static IElement Row(IRenderedComponent<TbDataGrid<Trail>> cut, string key) =>
        cut.Find($"tr[data-part=row][data-key='{key}']");

    [Fact]
    public void Render_ShouldLinkTheSortHeadersAndPagesToTheStateEachShows_WhenGivenAStateHref()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.Sorts, [new GridSort("Name", SortDirection.Ascending)])
            .Add(grid => grid.StateHref, state => "?" + string.Join('&', state.ToQueryParameters()
                .Where(pair => pair.Value is not null).Select(pair => $"{pair.Key}={pair.Value}"))));

        Assert.Equal(["?sort=-Name&size=2", "?sort=LengthKm&size=2"],
            cut.FindAll("a[data-part=sort]").Take(2).Select(link => link.GetAttribute("href")));
        Assert.Contains(cut.FindAll("a"), link => link.GetAttribute("href") == "?sort=Name&page=2&size=2");
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public async Task Click_ShouldSortOnlyOnAPlainClick_WhenTheSortHeaderIsALink(bool shift, bool ctrl, bool alt)
    {
        IReadOnlyList<GridSort>? sorted = null;
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.StateHref, _ => "?view")
            .Add(grid => grid.SortsChanged, (IReadOnlyList<GridSort> sorts) => sorted = sorts));

        await cut.Find("a[data-part=sort]").ClickAsync(new MouseEventArgs
        {
            Detail = 1, ShiftKey = shift, CtrlKey = ctrl, AltKey = alt,
        });

        Assert.Equal(shift || ctrl || alt ? null : [new GridSort("Name", SortDirection.Ascending)], sorted);
    }

    [Fact]
    public async Task Change_ShouldTakeTheAddressToTheNewPageSize_WhenTheGridHasAStateHref()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.PageSize, 2)
            .Add(grid => grid.PageSizes, [2, 5])
            .Add(grid => grid.StateHref, state => $"/trails?size={state.PageSize}"));

        await cut.InvokeAsync(() => cut.FindComponent<TbSelect<int>>().Instance.ValueChanged.InvokeAsync(5));

        Assert.EndsWith("/trails?size=5", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void Select_ShouldReportTheReloadedItems_WhenTheRowsLoadAgainAfterARowWasSelected()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));
        Row(cut, "1").QuerySelector("input")!.Change(true);
        List<Trail> reloaded = [.. Trails.Select(trail => trail with { Name = $"{trail.Name} (reloaded)" })];

        cut.Render(parameters => parameters.Add(grid => grid.Items, reloaded));
        Row(cut, "2").QuerySelector("input")!.Change(true);

        Assert.Equal([reloaded[0], reloaded[1]], selected);
    }

    [Fact]
    public async Task ShiftClick_ShouldKeepTheReloadedItems_WhenTheRowsLoadAgainDuringARange()
    {
        IReadOnlyCollection<Trail> selected = [];
        var cut = RenderTrails(configure: parameters => parameters
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> changed) => selected = changed));
        Row(cut, "3").QuerySelector("input")!.Change(true);
        Row(cut, "1").QuerySelector("input")!.Change(true);
        List<Trail> reloaded = [.. Trails.Select(trail => trail with { Name = $"{trail.Name} (reloaded)" })];

        cut.Render(parameters => parameters.Add(grid => grid.Items, reloaded));
        await Row(cut, "2").TriggerEventAsync("ontbrowclick", new RowClickEventArgs { ShiftKey = true });

        Assert.All(selected, trail => Assert.EndsWith("(reloaded)", trail.Name));
        Assert.Contains(selected, trail => trail.Id == 3);
    }

    [Fact]
    public void Rows_ShouldCarryAContextKeyThatMapsBackToTheirItem_WhenRendered()
    {
        var cut = RenderTrails();

        var row = cut.FindAll("[data-part=row]")[1];
        var found = cut.Instance.TryGetItem(row.GetAttribute("data-context-key"), out var trail);

        Assert.Equal(row.GetAttribute("data-key"), row.GetAttribute("data-context-key"));
        Assert.True(found);
        Assert.Equal("Eagle Ridge", trail!.Name);
        Assert.False(cut.Instance.TryGetItem(null, out _));
        Assert.False(cut.Instance.TryGetItem("gone", out _));
    }

    [Fact]
    public void RowAttributes_ShouldReachEachRowButLeaveTheGridsOwnAttributes_WhenGiven()
    {
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.RowAttributes, trail =>
            new Dictionary<string, object> { ["id"] = $"trail-{trail.Id}", ["data-part"] = "mine" }));

        var row = cut.FindAll("[data-part=row]")[0];

        Assert.Equal("trail-1", row.GetAttribute("id"));
        Assert.Equal(Trails.Count, cut.FindAll("[data-part=row]").Count);
    }

    [Fact]
    public void RowAttributes_ShouldRedrawTheRow_WhenWhatItReadsFromOutsideTheItemChanges()
    {
        var current = 1;
        var cut = RenderTrails(configure: parameters => parameters.Add(grid => grid.RowAttributes, trail =>
            new Dictionary<string, object>
            {
                ["data-current"] = trail.Id == current ? "yes" : "no", ["data-selected"] = "",
            }));

        current = 2;
        cut.Render(parameters => parameters.Add(grid => grid.Loading, false));

        var rows = cut.FindAll("[data-part=row]");
        Assert.Equal(("no", "yes"), (rows[0].GetAttribute("data-current"), rows[1].GetAttribute("data-current")));
        Assert.Null(rows[0].GetAttribute("data-selected"));
    }

    private IRenderedComponent<TbDataGrid<Trail>> RenderTrails(IReadOnlyList<Trail>? trails = null,
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Trail>>>? configure = null,
        RenderFragment? columns = null) =>
        Render<TbDataGrid<Trail>>(parameters =>
        {
            parameters.Add(grid => grid.Items, trails ?? Trails).Add(grid => grid.AriaLabel, "Trails")
                .Add(grid => grid.KeySelector, trail => trail.Id)
                .Add(grid => grid.ChildContent, columns ?? Columns);
            configure?.Invoke(parameters);
        });

    private IRenderedComponent<TbDataGrid<Trail>> RenderProvided(Func<GridRequest, Task<GridResult<Trail>>> load,
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Trail>>>? configure = null) =>
        RenderProvided((request, _) => load(request), configure);

    private IRenderedComponent<TbDataGrid<Trail>> RenderProvided(
        Func<GridRequest, CancellationToken, Task<GridResult<Trail>>> load,
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Trail>>>? configure = null) =>
        Render<TbDataGrid<Trail>>(parameters =>
        {
            parameters.Add(grid => grid.DataProvider, load).Add(grid => grid.AriaLabel, "Trails")
                .Add(grid => grid.PageSize, 2).Add(grid => grid.ChildContent, (RenderFragment)Columns);
            configure?.Invoke(parameters);
        });

    private IRenderedComponent<TbDataGrid<Trail>> RenderVirtualProvided(
        Func<GridRequest, CancellationToken, Task<GridResult<Trail>>> load) =>
        Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.DataProvider, load).Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "10rem")
            .Add(grid => grid.ChildContent, Columns));

    private static void Columns(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbColumn<Trail, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Trail, object?>.Field),
            (Expression<Func<Trail, object?>>)(trail => trail.Name));
        builder.AddAttribute(2, nameof(TbColumn<Trail, object?>.Sortable), true);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Trail, object?>>(3);
        builder.AddAttribute(4, nameof(TbColumn<Trail, object?>.Field),
            (Expression<Func<Trail, object?>>)(trail => trail.LengthKm));
        builder.AddAttribute(5, nameof(TbColumn<Trail, object?>.Sortable), true);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Trail, object?>>(6);
        builder.AddAttribute(7, nameof(TbColumn<Trail, object?>.Field),
            (Expression<Func<Trail, object?>>)(trail => trail.LastHiked));
        builder.AddAttribute(8, nameof(TbColumn<Trail, object?>.Format), "d");
        builder.CloseComponent();
    }

    // Name, which is filterable, then LengthKm and LastHiked, each pinned as given.
    private static RenderFragment PinnedColumns(ColumnPin name, ColumnPin length, ColumnPin hiked) => builder =>
    {
        builder.OpenComponent<TbColumn<Trail, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Trail, object?>.Field),
            (Expression<Func<Trail, object?>>)(trail => trail.Name));
        builder.AddAttribute(2, nameof(TbColumn<Trail, object?>.Filterable), true);
        builder.AddAttribute(3, nameof(TbColumn<Trail, object?>.Pinned), name);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Trail, object?>>(4);
        builder.AddAttribute(5, nameof(TbColumn<Trail, object?>.Field),
            (Expression<Func<Trail, object?>>)(trail => trail.LengthKm));
        builder.AddAttribute(6, nameof(TbColumn<Trail, object?>.Pinned), length);
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Trail, object?>>(7);
        builder.AddAttribute(8, nameof(TbColumn<Trail, object?>.Field),
            (Expression<Func<Trail, object?>>)(trail => trail.LastHiked));
        builder.AddAttribute(9, nameof(TbColumn<Trail, object?>.Width), "9rem");
        builder.AddAttribute(10, nameof(TbColumn<Trail, object?>.Pinned), hiked);
        builder.CloseComponent();
    };

    // Requests hold lists, which records compare by reference, so their sorts are compared one by one.
    private sealed class RequestComparer : IEqualityComparer<GridRequest>
    {
        public bool Equals(GridRequest? x, GridRequest? y) => x is not null && y is not null
            && x.StartIndex == y.StartIndex && x.Count == y.Count && x.Sorts.SequenceEqual(y.Sorts);

        public int GetHashCode(GridRequest request) => request.StartIndex;
    }
}
