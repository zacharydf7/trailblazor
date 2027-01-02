using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging.Abstractions;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// A tree grid whose rows load their children the first time they open.
public class TbDataGridLazyTreeTests : BunitContext
{
    public TbDataGridLazyTreeTests()
    {
        this.AddTrailblazor();
    }

    public sealed record Folder(int Id, string Name);

    private static readonly Folder Docs = new(1, "Docs");
    private static readonly Folder Photos = new(5, "Photos");
    private static readonly Folder Music = new(7, "Music");

    private static readonly Dictionary<int, Folder[]> Children = new()
    {
        [1] = [new(2, "Notes"), new(3, "Plans")],
        [5] = [],
    };

    private readonly List<Folder> _asked = [];

    private IRenderedComponent<TbDataGrid<Folder>> RenderFolders(
        Func<Folder, CancellationToken, Task<IEnumerable<Folder>>>? load = null,
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Folder>>>? configure = null) =>
        Render<TbDataGrid<Folder>>(parameters =>
        {
            parameters.Add(grid => grid.Items, [Docs, Photos, Music]).Add(grid => grid.AriaLabel, "Folders")
                .Add(grid => grid.KeySelector, folder => folder.Id)
                .Add(grid => grid.LoadChildren, load ?? ((folder, _) =>
                {
                    _asked.Add(folder);
                    return Task.FromResult<IEnumerable<Folder>>(Children[folder.Id]);
                }))
                .Add(grid => grid.HasChildren, folder => folder != Music)
                .AddChildContent<TbColumn<Folder, object?>>(column => column.Add(name => name.Field,
                    folder => folder.Name)
                    .Add(name => name.Filterable, true));
            configure?.Invoke(parameters);
        });

    private static List<string> Lines(IRenderedComponent<TbDataGrid<Folder>> cut) =>
        [.. cut.FindAll("tbody tr[data-part=row]").Select(row =>
            $"{row.GetAttribute("aria-level")} {row.QuerySelector("td[data-column=Name]")!.TextContent.Trim()}")];

    private static AngleSharp.Dom.IElement Row(IRenderedComponent<TbDataGrid<Folder>> cut, int id) =>
        cut.Find($"tbody tr[data-key='{id}']");

    private static Task ToggleAsync(IRenderedComponent<TbDataGrid<Folder>> cut, int id) =>
        Row(cut, id).QuerySelector("[data-part=tree-toggle]")!.ClickAsync(new());

    [Fact]
    public async Task Toggle_ShouldLoadAndShowTheChildren_WhenAnUnloadedRowOpens()
    {
        var cut = RenderFolders();

        await ToggleAsync(cut, 1);

        Assert.Equal([Docs], _asked);
        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut));
        Assert.Equal("true", Row(cut, 1).GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Render_ShouldShowAButtonOnlyOnRowsThatMayHaveChildren_WhenNoneHaveLoaded()
    {
        var cut = RenderFolders();

        Assert.Equal(("false", "false", null), (Row(cut, 1).GetAttribute("aria-expanded"),
            Row(cut, 5).GetAttribute("aria-expanded"), Row(cut, 7).GetAttribute("aria-expanded")));
        Assert.Empty(Row(cut, 7).QuerySelectorAll("[data-part=tree-toggle]"));
    }

    [Fact]
    public async Task Toggle_ShouldDropTheButton_WhenTheRowTurnsOutToHaveNoChildren()
    {
        var cut = RenderFolders();

        await ToggleAsync(cut, 5);

        Assert.Null(Row(cut, 5).GetAttribute("aria-expanded"));
        Assert.Empty(Row(cut, 5).QuerySelectorAll("[data-part=tree-toggle]"));
    }

    [Fact]
    public async Task Toggle_ShouldKeepTheLoadedChildren_WhenTheRowOpensAgain()
    {
        var cut = RenderFolders();
        await ToggleAsync(cut, 1);
        await ToggleAsync(cut, 1);

        await ToggleAsync(cut, 1);

        Assert.Equal([Docs], _asked);
        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task Toggle_ShouldCancelTheLoadAndMarkTheRowBusyMeanwhile_WhenTheRowClosesFirst()
    {
        var waiting = new TaskCompletionSource<IEnumerable<Folder>>();
        CancellationToken token = default;
        var cut = RenderFolders((_, cancel) =>
        {
            token = cancel;
            return waiting.Task;
        });
        var opening = ToggleAsync(cut, 1);
        Assert.Equal("true", Row(cut, 1).GetAttribute("aria-busy"));
        Assert.NotNull(Row(cut, 1).QuerySelector("[data-part=tree-toggle] .tb-data-grid__tree-spinner"));

        await ToggleAsync(cut, 1);
        waiting.SetResult(Children[1]);
        await opening;

        Assert.True(token.IsCancellationRequested);
        Assert.Equal(["1 Docs", "1 Photos", "1 Music"], Lines(cut));
        Assert.Null(Row(cut, 1).GetAttribute("aria-busy"));
    }

    [Fact]
    public async Task Toggle_ShouldCloseTheRowAndSaySo_WhenTheLoadFails()
    {
        var host = Render<AnnouncerHost>();
        using var telemetry = this.CollectTelemetry();
        var failures = new List<Exception>();
        var tries = 0;
        var cut = RenderFolders((folder, _) => ++tries == 1
                ? Task.FromException<IEnumerable<Folder>>(new InvalidOperationException("offline"))
                : Task.FromResult<IEnumerable<Folder>>(Children[folder.Id]),
            parameters => parameters.Add(grid => grid.OnLoadFailed, (Exception failure) => failures.Add(failure))
                .Add(grid => grid.TelemetryName, "folders"));

        await ToggleAsync(cut, 1);

        Assert.Equal("offline", Assert.Single(failures).Message);
        Assert.Equal("failed", Assert.Single(telemetry.Loads("folders")).Outcome);
        Assert.Equal("false", Row(cut, 1).GetAttribute("aria-expanded"));
        host.WaitForAssertion(() => Assert.NotEmpty(host.Find("[role=status]").TextContent.Trim()));
        await ToggleAsync(cut, 1);
        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task Toggle_ShouldTakeTheChildFromAnotherOpenRow_WhenItMovedBetweenTheirLoads()
    {
        var children = new Dictionary<int, Folder[]>(Children);
        Exception? failure = null;
        IReadOnlyCollection<Folder>? open = null;
        var cut = RenderFolders((folder, _) => Task.FromResult<IEnumerable<Folder>>(children[folder.Id]), parameters =>
            parameters.Add(grid => grid.OnLoadFailed, (Exception exception) => failure = exception)
                .Add(grid => grid.ExpandedParentsChanged, rows => open = [.. rows]));
        await ToggleAsync(cut, 1);
        (children[1], children[5]) = ([new(3, "Plans")], [new(2, "Notes")]);

        await ToggleAsync(cut, 5);

        Assert.Null(failure);
        Assert.Equal(["1 Docs", "2 Plans", "1 Photos", "2 Notes", "1 Music"], Lines(cut));
        Assert.Equal([1, 5], open?.Select(folder => folder.Id));
    }

    [Fact]
    public async Task Toggle_ShouldShowTheChild_WhenItMovedFromARowThatIsClosed()
    {
        var children = new Dictionary<int, Folder[]>(Children);
        Exception? failure = null;
        var cut = RenderFolders((folder, _) => Task.FromResult<IEnumerable<Folder>>(children[folder.Id]), parameters =>
            parameters.Add(grid => grid.OnLoadFailed, (Exception exception) => failure = exception));
        await ToggleAsync(cut, 1);
        await ToggleAsync(cut, 1);
        (children[1], children[5]) = ([new(3, "Plans")], [new(2, "Notes")]);

        await ToggleAsync(cut, 5);
        await ToggleAsync(cut, 1);

        Assert.Null(failure);
        Assert.Equal(["1 Docs", "2 Plans", "1 Photos", "2 Notes", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task Toggle_ShouldShowTheChild_WhenItMovedFromAnOpenRowInsideAClosedOne()
    {
        var children = new Dictionary<int, Folder[]>(Children) { [3] = [new(4, "Sketch")] };
        Exception? failure = null;
        IReadOnlyCollection<Folder>? open = null;
        var cut = RenderFolders((folder, _) => Task.FromResult<IEnumerable<Folder>>(children[folder.Id]), parameters =>
            parameters.Add(grid => grid.OnLoadFailed, (Exception exception) => failure = exception)
                .Add(grid => grid.ExpandedParentsChanged, rows => open = [.. rows]));
        await ToggleAsync(cut, 1);
        await ToggleAsync(cut, 3);
        await ToggleAsync(cut, 1);
        (children[3], children[5]) = ([], [new(4, "Sketch")]);

        await ToggleAsync(cut, 5);
        Assert.Equal([5], open?.Select(folder => folder.Id));
        await ToggleAsync(cut, 1);

        Assert.Null(failure);
        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "2 Sketch", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task Toggle_ShouldTakeTheChild_WhenItMovedFromARowThatFiltersShowOpen()
    {
        var children = new Dictionary<int, Folder[]>(Children);
        Exception? failure = null;
        var cut = RenderFolders((folder, _) => Task.FromResult<IEnumerable<Folder>>(children[folder.Id]), parameters =>
            parameters.Add(grid => grid.OnLoadFailed, (Exception exception) => failure = exception));
        await ToggleAsync(cut, 1);
        await ToggleAsync(cut, 1);
        await cut.Tb().Grid("Folders").FilterAsync("Name", "o");
        Assert.Equal(["1 Docs", "2 Notes", "1 Photos"], Lines(cut));
        (children[1], children[5]) = ([new(3, "Plans")], [new(2, "Notes")]);

        await ToggleAsync(cut, 5);

        Assert.Null(failure);
        Assert.Equal(["1 Docs", "1 Photos", "2 Notes"], Lines(cut));
    }

    [Fact]
    public async Task Toggle_ShouldFailTheLoad_WhenAChildIsARowAboveIt()
    {
        var children = new Dictionary<int, Folder[]>(Children) { [3] = [new(4, "Sketch")], [4] = [new(3, "Plans")] };
        Exception? failure = null;
        var cut = RenderFolders((folder, _) => Task.FromResult<IEnumerable<Folder>>(children[folder.Id]), parameters =>
            parameters.Add(grid => grid.OnLoadFailed, (Exception exception) => failure = exception));
        await ToggleAsync(cut, 1);
        await ToggleAsync(cut, 3);

        await ToggleAsync(cut, 4);

        Assert.Contains("the same key (3)", failure?.Message);
        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "3 Sketch", "1 Photos", "1 Music"], Lines(cut));
        Assert.Equal("false", Row(cut, 4).GetAttribute("aria-expanded"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(8)]
    public async Task ReloadChildrenAsync_ShouldLeaveEveryRowAsItWas_WhenAChildHasTheSameKeyAsAnotherRow(int key)
    {
        var children = new Dictionary<int, Folder[]>(Children) { [5] = [new(6, "Lake")] };
        List<Exception> failures = [];
        var opened = 0;
        var cut = RenderFolders((folder, _) => Task.FromResult<IEnumerable<Folder>>(children[folder.Id]), parameters =>
            parameters.Add(grid => grid.OnLoadFailed, (Exception failure) => failures.Add(failure))
                .Add(grid => grid.ExpandedParentsChanged, _ => opened++));
        await ToggleAsync(cut, 1);
        await ToggleAsync(cut, 5);
        opened = 0;
        // Lake moved here, and the last one clashes with Docs itself, a top row or the child before it.
        children[1] = [new(6, "Lake"), new(8, "Budget"), new(key, "Clash")];

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(Docs));

        Assert.Contains($"the same key ({key})", Assert.Single(failures).Message);
        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "2 Lake", "1 Music"], Lines(cut));
        Assert.Equal(0, opened);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReloadChildrenAsync_ShouldLeaveEveryRowAsItWas_WhenTheAppsSortThrowsForAChild(bool loaded)
    {
        var children = new Dictionary<int, Folder[]>(Children);
        List<Exception> failures = [];
        var cut = RenderFolders((folder, _) => Task.FromResult<IEnumerable<Folder>>(children[folder.Id]), parameters =>
            parameters.Add(grid => grid.OnLoadFailed, (Exception failure) => failures.Add(failure))
                .Add(grid => grid.Sorts, [new GridSort("Id", SortDirection.Ascending)])
                .AddChildContent<TbColumn<Folder, object?>>(column => column.Add(id => id.Field, folder => folder.Id)
                    .Add(id => id.Sortable, true).Add(id => id.SortBy, folder => folder.Id == 9 ? throw new InvalidOperationException("No size")
                        : folder.Id)));
        if (loaded)
        {
            await ToggleAsync(cut, 1);
        }

        children[1] = [new(8, "Budget"), new(9, "Scan")];

        await (loaded ? cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(Docs)) : ToggleAsync(cut, 1));

        Assert.Equal("No size", Assert.Single(failures).Message);
        Assert.Equal(["1 Docs", .. loaded ? new[] { "2 Notes", "2 Plans" } : [], "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldLeaveTheRowOpen_WhenItIsOpenInsideAClosedOne()
    {
        var children = new Dictionary<int, Folder[]>(Children) { [3] = [new(4, "Sketch")] };
        var cut = RenderFolders((folder, _) => Task.FromResult<IEnumerable<Folder>>(children[folder.Id]));
        await ToggleAsync(cut, 1);
        await ToggleAsync(cut, 3);
        await ToggleAsync(cut, 1);
        children[3] = [new(4, "Sketch"), new(8, "Budget")];

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(Children[1][1]));
        await ToggleAsync(cut, 1);

        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "3 Sketch", "3 Budget", "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldLoadTheChildren_WhenTheRowIsOnAnotherPageOfAProviders()
    {
        var children = new Dictionary<int, Folder[]>(Children);
        var cut = RenderFolders((folder, _) => Task.FromResult<IEnumerable<Folder>>(children[folder.Id]));
        cut.Render(parameters => parameters.Add(grid => grid.Items, null).Add(grid => grid.PageSize, 1)
            .Add(grid => grid.DataProvider, (request, _) => Task.FromResult(
                new GridResult<Folder>([new[] { Docs, Photos }[request.StartIndex]], 2))));
        await ToggleAsync(cut, 1);
        await cut.Tb().Grid("Folders").GoToPageAsync(2);
        children[1] = [new(8, "Budget")];

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(Docs));
        await cut.Tb().Grid("Folders").GoToPageAsync(1);

        Assert.Equal(["1 Docs", "2 Budget"], Lines(cut));
    }

    [Fact]
    public async Task Toggle_ShouldLetTheChildrenLoadAgain_WhenTheRowClosesWhileFiltersApply()
    {
        var gate = new TaskCompletionSource();
        var children = new Dictionary<int, Folder[]>(Children);
        var cut = RenderFolders(async (folder, cancel) =>
        {
            _asked.Add(folder);
            await (_asked.Count == 2 ? gate.Task.WaitAsync(cancel) : Task.CompletedTask);
            return children[folder.Id];
        }, parameters => parameters.Add(grid => grid.Filters, [new GridFilter("Name", FilterOperator.Contains, "o")]));
        await ToggleAsync(cut, 1);
        children[1] = [new(8, "Canyon")];
        var reloading = cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(Docs));
        await ToggleAsync(cut, 1);

        gate.SetResult();
        await reloading;
        await ToggleAsync(cut, 1);

        Assert.Equal(["1 Docs", "2 Canyon", "1 Photos"], Lines(cut));
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldShowWhatTheServerHolds_WhenRowsAreOpenAmongTheChildren()
    {
        var children = new Dictionary<int, Folder[]>(Children) { [3] = [new(4, "Sketch")] };
        IReadOnlyCollection<Folder>? selected = null;
        var cut = RenderFolders((folder, _) => Task.FromResult<IEnumerable<Folder>>(children[folder.Id]), parameters =>
            parameters.Add(grid => grid.SelectionMode, SelectionMode.Multiple)
                .Add(grid => grid.SelectedItemsChanged, items => selected = items));
        await ToggleAsync(cut, 1);
        await ToggleAsync(cut, 3);
        await cut.Tb().Grid("Folders").SelectAsync("Plans");
        children[1] = [new(3, "Final plans"), new(8, "Budget")];

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(Docs));
        await cut.Tb().Grid("Folders").SelectAsync("Budget");

        Assert.Equal(["1 Docs", "2 Final plans", "3 Sketch", "2 Budget", "1 Photos", "1 Music"], Lines(cut));
        Assert.Equal(["Final plans", "Budget"], selected?.Select(folder => folder.Name));
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldKeepTheOldChildren_WhenTheLoadFails()
    {
        var host = Render<AnnouncerHost>();
        var failures = new List<Exception>();
        var tries = 0;
        var cut = RenderFolders((folder, _) => ++tries == 1 ? Task.FromResult<IEnumerable<Folder>>(Children[folder.Id])
                : Task.FromException<IEnumerable<Folder>>(new InvalidOperationException("offline")),
            parameters => parameters.Add(grid => grid.OnLoadFailed, (Exception failure) => failures.Add(failure)));
        await ToggleAsync(cut, 1);

        await cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(Docs));

        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut));
        Assert.Equal("offline", Assert.Single(failures).Message);
        host.WaitForAssertion(() => Assert.NotEmpty(host.Find("[role=status]").TextContent.Trim()));
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldLoadOnlyForRowsThatHaveLoaded_WhenCalledForEveryRow()
    {
        var cut = RenderFolders();
        await ToggleAsync(cut, 1);
        await ToggleAsync(cut, 1);

        await cut.InvokeAsync(() => Task.WhenAll(new[] { Docs, Photos, Music }.Select(cut.Instance.ReloadChildrenAsync)));

        Assert.Equal([Docs, Docs], _asked);
        Assert.Equal(["1 Docs", "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task ReloadChildrenAsync_ShouldLoadAgainOnOpening_WhenTheRowClosesMeanwhile()
    {
        var children = new Dictionary<int, Folder[]>(Children);
        var cut = RenderFolders(async (folder, cancel) =>
        {
            _asked.Add(folder);
            await (_asked.Count == 2 ? Task.Delay(Timeout.Infinite, cancel) : Task.CompletedTask);
            return children[folder.Id];
        });
        await ToggleAsync(cut, 1);
        children[1] = [new(8, "Budget")];

        var reloading = cut.InvokeAsync(() => cut.Instance.ReloadChildrenAsync(Docs));
        await ToggleAsync(cut, 1);
        await reloading;
        await ToggleAsync(cut, 1);

        Assert.Equal(["1 Docs", "2 Budget", "1 Photos", "1 Music"], Lines(cut));
    }

    [Theory]
    [InlineData(GridEditMode.Cell)]
    [InlineData(GridEditMode.Batch)]
    public async Task Delete_ShouldTakeAwayALoadedChild_WhenTheAppDeletesIt(GridEditMode mode)
    {
        var children = new Dictionary<int, Folder[]>(Children);
        void Delete(Folder deleted) => children[1] = [.. children[1].Where(folder => folder != deleted)];
        var cut = RenderFolders((folder, _) => Task.FromResult<IEnumerable<Folder>>(children[folder.Id]), parameters =>
        {
            parameters.Add(grid => grid.EditMode, mode);
            if (mode == GridEditMode.Cell)
            {
                parameters.Add(grid => grid.OnRowDelete, (GridRowDelete<Folder> row) => Delete(row.Item));
            }
            else
            {
                parameters.Add(grid => grid.Deletable, true).Add(grid => grid.OnBatchSave,
                    (GridBatchEdit<Folder> batch) => batch.Deleted.ToList().ForEach(Delete));
            }
        });
        var grid = cut.Tb().Grid("Folders");
        await ToggleAsync(cut, 1);

        await grid.DeleteRowAsync("Notes");
        if (mode == GridEditMode.Batch)
        {
            await grid.SaveChangesAsync();
        }

        Assert.Equal(["1 Docs", "2 Plans", "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task SaveChangesAsync_ShouldNotLoadForADeletedRow_WhenItsChildIsDeletedWithIt()
    {
        var children = new Dictionary<int, Folder[]>(Children) { [3] = [new(4, "Sketch")] };
        var cut = RenderFolders((folder, _) =>
        {
            _asked.Add(folder);
            return Task.FromResult<IEnumerable<Folder>>(children[folder.Id]);
        }, parameters => parameters.Add(grid => grid.EditMode, GridEditMode.Batch).Add(grid => grid.Deletable, true)
            .Add(grid => grid.OnBatchSave, (GridBatchEdit<Folder> _) => children[1] = [Children[1][0]]));
        var grid = cut.Tb().Grid("Folders");
        await ToggleAsync(cut, 1);
        await ToggleAsync(cut, 3);
        await grid.DeleteRowAsync("Sketch");
        await grid.DeleteRowAsync("Plans");
        _asked.Clear();

        await grid.SaveChangesAsync();

        Assert.Equal([Docs], _asked);
        Assert.Equal(["1 Docs", "2 Notes", "1 Photos", "1 Music"], Lines(cut));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(7)]
    public async Task Toggle_ShouldCloseTheRow_WhenAChildHasTheSameKeyAsAnotherRow(int key)
    {
        var cut = RenderFolders((_, _) => Task.FromResult<IEnumerable<Folder>>([new(2, "Notes"), new(key, "Plans")]));

        await ToggleAsync(cut, 1);

        Assert.Equal(["1 Docs", "1 Photos", "1 Music"], Lines(cut));
        Assert.Equal("false", Row(cut, 1).GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task Items_ShouldWinOverLoadedChildren_WhenAChildBecomesATopRow()
    {
        IReadOnlyCollection<Folder>? open = null;
        var cut = RenderFolders(configure: parameters => parameters
            .Add(grid => grid.ExpandedParentsChanged, rows => open = [.. rows]));
        await ToggleAsync(cut, 1);

        cut.Render(parameters => parameters.Add(grid => grid.Items, [Docs, Children[1][0], Music]));

        Assert.Equal(["1 Docs", "1 Notes", "1 Music"], Lines(cut));
        Assert.Empty(open!);
    }

    [Fact]
    public void ExpandedParents_ShouldLoadTheChildren_WhenTheAppOpensAnUnloadedRow()
    {
        var cut = RenderFolders(configure: parameters => parameters.Add(grid => grid.ExpandedParents, [Docs]));

        cut.WaitForAssertion(() => Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut)));
        Assert.Equal([Docs], _asked);
    }

    [Fact]
    public async Task Toggle_ShouldStartANewLoad_WhenTheRowOpensAgainBeforeItsCanceledLoadEnds()
    {
        List<TaskCompletionSource<IEnumerable<Folder>>> loads = [];
        var cut = RenderFolders((_, _) =>
        {
            loads.Add(new());
            return loads[^1].Task;
        });
        var first = ToggleAsync(cut, 1);
        await ToggleAsync(cut, 1);
        var again = ToggleAsync(cut, 1);

        // A loader may finish a canceled load anyway; its children are dropped and the row loads again.
        loads[0].SetResult([new(9, "Stale")]);
        await first;
        cut.WaitForAssertion(() => Assert.Equal(2, loads.Count));
        loads[1].SetResult(Children[1]);
        await again;

        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task Filter_ShouldLeaveAnUnloadedRowClosedUntilItOpens_WhenFiltersApply()
    {
        var cut = RenderFolders();
        var grid = cut.Tb().Grid("Folders");
        await grid.FilterAsync("Name", "o");
        Assert.Equal("false", Row(cut, 1).GetAttribute("aria-expanded"));

        await ToggleAsync(cut, 1);

        Assert.Equal(["1 Docs", "2 Notes", "1 Photos"], Lines(cut));
    }

    [Fact]
    public async Task Toggle_ShouldCloseTheRow_WhenTheLoadFailsWhileFiltersApply()
    {
        var cut = RenderFolders((_, _) => Task.FromException<IEnumerable<Folder>>(new InvalidOperationException()));
        await cut.Tb().Grid("Folders").FilterAsync("Name", "o");

        await ToggleAsync(cut, 1);

        Assert.Equal("false", Row(cut, 1).GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task ExpandAsync_ShouldReturnOnceTheChildrenHaveLoaded_WhenTheyLoadSlowly()
    {
        var cut = RenderFolders(async (folder, cancel) =>
        {
            await Task.Delay(50, cancel);
            return Children[folder.Id];
        });

        await cut.Tb().Grid("Folders").ExpandAsync("Docs");

        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public void ExpandedParents_ShouldCancelTheLoad_WhenTheAppClosesALoadingRow()
    {
        CancellationToken token = default;
        var cut = RenderFolders((_, cancel) =>
        {
            token = cancel;
            return new TaskCompletionSource<IEnumerable<Folder>>().Task;
        }, parameters => parameters.Add(grid => grid.ExpandedParents, [Docs]));

        cut.Render(parameters => parameters.Add(grid => grid.ExpandedParents, []));

        Assert.True(token.IsCancellationRequested);
    }

    [Fact]
    public async Task ExpandAsync_ShouldWaitForTheChildren_WhenTheAppDrawsTheGridAgainFirst()
    {
        IRenderedComponent<TbDataGrid<Folder>>? cut = null;
        cut = RenderFolders(async (folder, cancel) =>
        {
            _asked.Add(folder);
            await Task.Delay(50, cancel);
            return Children[folder.Id];
        }, parameters => parameters.Add(grid => grid.ExpandedParentsChanged, async (IReadOnlyCollection<Folder> open) =>
        {
            // As @bind-ExpandedParents does, the new rows come back to the grid before the toggle goes on.
            await Task.Yield();
            cut!.Render(again => again.Add(grid => grid.ExpandedParents, open));
        }));

        await cut.Tb().Grid("Folders").ExpandAsync("Docs");

        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "1 Photos", "1 Music"], Lines(cut));
        Assert.Equal([Docs], _asked);
    }

    [Fact]
    public async Task Dispose_ShouldCancelTheLoad_WhenTheGridGoesWhileChildrenLoad()
    {
        CancellationToken token = default;
        var cut = RenderFolders((_, cancel) =>
        {
            token = cancel;
            return new TaskCompletionSource<IEnumerable<Folder>>().Task;
        });
        _ = ToggleAsync(cut, 1);

        await DisposeComponentsAsync();

        Assert.True(token.IsCancellationRequested);
    }

    [Fact]
    public async Task Render_ShouldShowTheChildrenOfRowsTheAppOpens_WhenRenderedStatically()
    {
        await using var renderer = new HtmlRenderer(Services, NullLoggerFactory.Instance);
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<TbColumn<Folder, object?>>(0);
            builder.AddComponentParameter(1, nameof(TbColumn<Folder, object?>.Field),
                (System.Linq.Expressions.Expression<Func<Folder, object?>>)(folder => folder.Name));
            builder.CloseComponent();
        };
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(TbDataGrid<Folder>.Items)] = new[] { Docs, Photos },
            [nameof(TbDataGrid<Folder>.AriaLabel)] = "Folders",
            [nameof(TbDataGrid<Folder>.KeySelector)] = (Func<Folder, object>)(folder => folder.Id),
            [nameof(TbDataGrid<Folder>.ExpandedParents)] = new[] { Docs },
            [nameof(TbDataGrid<Folder>.LoadChildren)] = (Func<Folder, CancellationToken, Task<IEnumerable<Folder>>>)(
                async (folder, cancel) =>
                {
                    await Task.Delay(20, cancel);
                    return Children[folder.Id];
                }),
            [nameof(TbDataGrid<Folder>.ChildContent)] = columns,
        });

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<TbDataGrid<Folder>>(parameters)).ToHtmlString());

        Assert.Contains("Plans", html);
    }

    [Fact]
    public void Render_ShouldThrow_WhenBothChildrenSelectorAndLoadChildrenAreSet()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => RenderFolders(configure: parameters =>
            parameters.Add(grid => grid.ChildrenSelector, _ => null)));

        Assert.Contains("not both", failure.Message);
    }
}
