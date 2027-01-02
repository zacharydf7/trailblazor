#if NET11_0_OR_GREATER
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Internal.Events;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Only .NET 11 has async annotations, so CI's dotnet11 job is the one that runs these.
public class TbDataGridAsyncAnnotationsTests : BunitContext
{
    private const string Taken = "That name is taken.";

    private readonly NameChecks _checks = new();
    private readonly List<string> _saved = [];
    private readonly List<Hut> _huts = [new() { Id = 1, Name = "Ridge" }, new() { Id = 2, Name = "Lake" }];

    public TbDataGridAsyncAnnotationsTests()
    {
        // "Checking…" is read out after this, so a slow run never hears it.
        this.AddTrailblazor(options => options.Busy.ShowDelay = TimeSpan.FromMinutes(1));
        Services.AddSingleton(_checks);
    }

    private sealed class Hut
    {
        public int Id { get; set; }

        [FreeName]
        public string? Name { get; set; }

        public int Beds { get; set; } = 4;
    }

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    [Theory]
    [InlineData(GridEditMode.Cell, true)]
    [InlineData(GridEditMode.Cell, false)]
    [InlineData(GridEditMode.Row, true)]
    [InlineData(GridEditMode.Row, false)]
    [InlineData(GridEditMode.Form, true)]
    [InlineData(GridEditMode.Form, false)]
    [InlineData(GridEditMode.Batch, true)]
    [InlineData(GridEditMode.Batch, false)]
    public async Task Edit_ShouldSaveOnlyOnceTheValuePasses_WhenItsColumnHasAnAsyncAnnotation(GridEditMode mode,
        bool free)
    {
        var cut = RenderHuts(mode);

        var edit = EditNameAsync(cut, "Summit");

        Assert.Equal("true", cut.Find("[data-part=editor] input").GetAttribute("aria-busy"));
        Assert.Contains("Checking…", cut.Find("[data-part=editor]").TextContent);
        Assert.Equal((0, "Ridge"), (_saved.Count, _huts[0].Name));
        _checks.Answer(free);
        await Finish(edit);
        Assert.Equal(free ? 0 : 1, cut.FindAll("[data-part=editor] input").Count(input =>
            input.GetAttribute("value") == "Summit"));
        if (!free)
        {
            Assert.Equal(Taken, Name(cut).Error);
            Assert.Null(cut.Find("[data-part=editor] input").GetAttribute("aria-busy"));
        }

        if (free && mode == GridEditMode.Batch)
        {
            await cut.InvokeAsync(cut.Instance.SaveChangesAsync);
        }

        Assert.Equal(free ? ["1 Summit"] : [], _saved);
    }

    [Fact]
    public async Task Edit_ShouldAskAgainOnTheNextEnter_WhenAnAsyncAnnotationThrows()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderHuts(GridEditMode.Cell);
        cut.Render(parameters => parameters.Add(grid => grid.Labels, new() { EditCheckFailed = "{0} not checked" }));
        var edit = EditNameAsync(cut, "Summit");

        _checks.Fail();
        await Finish(edit);

        Assert.Equal(("Name not checked", 0), (Name(cut).Error, _saved.Count));
        Assert.Single(telemetry.Failed("huts", "validate"));
        edit = EditNameAsync(cut, "Summit");
        _checks.Answer(free: true);
        await Finish(edit);
        Assert.Equal(["1 Summit"], _saved);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Edit_ShouldStayOpenForTheNextEnter_WhenMoreIsTypedWhileItIsChecked(bool free)
    {
        var cut = RenderHuts(GridEditMode.Cell);
        var edit = EditNameAsync(cut, "Summit");

        await Name(cut).EnterAsync("Summit h");
        _checks.Answer(free);
        await Finish(edit);

        Assert.Equal(("Summit h", null, 0), (Name(cut).Text, Name(cut).Error, _saved.Count));
        Assert.Null(cut.Find("[data-part=editor] input").GetAttribute("aria-busy"));
        edit = EditNameAsync(cut, "Summit hut");
        _checks.Answer(free: true, "Summit hut");
        await Finish(edit);
        Assert.Equal(["1 Summit hut"], _saved);
    }

    [Theory, InlineData("Enter"), InlineData("Focus")]
    public async Task Edit_ShouldAskAboutTheNewValue_WhenItIsSubmittedWhileTheOldOneIsChecked(string submit)
    {
        var cut = RenderHuts(GridEditMode.Cell);
        var edit = EditNameAsync(cut, "Summit");

        await Name(cut).EnterAsync("Peak");
        var second = submit == "Enter" ? PressEnterAsync(cut) : LeaveAsync(cut.Find("[data-part=editor]"));
        _checks.Answer(free: false, "Summit");
        _checks.Answer(free: true, "Peak");

        await Finish(Task.WhenAll(edit, second));
        Assert.Equal(["1 Peak"], _saved);
        Assert.Empty(Announcer.Polite);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task RowEdit_ShouldFocusTheFieldToFixOnlyWhileFocusIsInTheRow_WhenItsCheckFails(bool leaves)
    {
        var cut = RenderHuts(GridEditMode.Row);
        await Grid(cut).EditRowAsync("Ridge");
        await Name(cut).EnterAsync("Lake");
        var enter = PressEnterAsync(cut);

        var leave = leaves ? LeaveAsync(cut.Find("tr[data-key='1']")) : Task.CompletedTask;
        _checks.Answer(free: false);
        await Finish(Task.WhenAll(enter, leave));

        Assert.Equal(Taken, Name(cut).Error);
        Assert.Equal(leaves ? 0 : 1, JSInterop.Invocations.Count(call => call.Identifier == "focusFirstError"));
    }

    [Theory, InlineData("Taken"), InlineData("Free"), InlineData("Fails")]
    public async Task Edit_ShouldKeepTheItemsValue_WhenItIsCanceledJustAsTheAnswerComes(string answer)
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderHuts(GridEditMode.Cell);
        _checks.AnswerAtOnce = () =>
        {
            _ = cut.Instance.CancelEditAsync();
            return answer == "Fails" ? throw new HttpRequestException("Offline.") : answer == "Free";
        };

        await Finish(EditNameAsync(cut, "Summit"));

        Assert.Equal(("Ridge", 0), (_huts[0].Name, _saved.Count));
        Assert.Empty(cut.FindAll("[data-part=editor]"));
        Assert.Empty(telemetry.Failed("huts", "validate"));
    }

    [Fact]
    public async Task Edit_ShouldAddAnUntouchedRow_WhenFocusLeavesWhileItsSaveIsChecked()
    {
        var cut = RenderHuts(GridEditMode.Row);
        await Grid(cut).AddRowAsync();
        var save = cut.Find("[data-part=row-save]").ClickAsync(new());

        var leave = LeaveAsync(cut.Find("tr[data-new]"));
        _checks.Answer(free: true, "New hut");
        await Finish(Task.WhenAll(save, leave));

        Assert.Equal(["Added New hut 4"], _saved);
    }

    [Fact]
    public async Task Edit_ShouldSaveTheNewItemsOtherValues_WhenTheAppReplacesTheItemWhileItIsChecked()
    {
        object? beds = null;
        var cut = RenderHuts(GridEditMode.Row);
        cut.Render(parameters => parameters.Add(grid => grid.Items, null)
            .Add(grid => grid.DataProvider, (_, _) => Task.FromResult(new GridResult<Hut>(_huts, _huts.Count)))
            .Add(grid => grid.OnRowEdit, edit => beds = edit.Values["Beds"]));
        await Grid(cut).EditRowAsync("Ridge");
        await Name(cut).EnterAsync("Summit");
        var save = cut.Find("[data-part=row-save]").ClickAsync(new());

        await cut.InvokeAsync(() => cut.Instance.ReplaceItem(new() { Id = 1, Name = "Ridge", Beds = 5 }));
        _checks.Answer(free: true, "Summit");
        _checks.Answer(free: true, "Summit");
        await Finish(save);

        Assert.Equal(5m, Convert.ToDecimal(beds));
    }

    [Theory, InlineData("Escape"), InlineData("Discard"), InlineData("Dispose")]
    public async Task Edit_ShouldKeepTheItemsValue_WhenItEndsWhileAnAsyncAnnotationIsAsked(string end)
    {
        _checks.IgnoresCancellation = true;
        var cut = RenderHuts(end == "Discard" ? GridEditMode.Batch : GridEditMode.Cell);
        var edit = EditNameAsync(cut, "Summit");

        await (end switch
        {
            "Escape" => cut.InvokeAsync(cut.Instance.CancelEditAsync),
            "Discard" => cut.InvokeAsync(cut.Instance.DiscardChangesAsync),
            _ => DisposeComponentsAsync(),
        });
        await Finish(edit);

        Assert.Equal(("Ridge", 0), (_huts[0].Name, _saved.Count));
        if (end != "Dispose")
        {
            Assert.Empty(cut.FindAll("[data-part=editor]"));
            Assert.Empty(cut.FindAll("[data-part=batch-bar] [aria-disabled=false]"));
        }
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Paste_ShouldKeepTheCellsOnlyOnceTheyAllPass_WhenTheirColumnHasAnAsyncAnnotation(bool free)
    {
        var cut = RenderHuts(GridEditMode.Batch);

        var paste = Grid(cut).PasteAsync("Ridge", "Name", "Summit\t6\nPeak\t8");

        Assert.Equal("true", cut.Find("table").GetAttribute("aria-busy"));
        Assert.Contains("tb-data-grid--reloading", cut.Find("[data-part=grid]").ClassList);
        Assert.Equal(["Summit"], _checks.Waiting);
        _checks.Answer(free: true, "Summit");
        _checks.Answer(free, "Peak");
        await Finish(paste);
        Assert.Null(cut.Find("table").GetAttribute("aria-busy"));
        Assert.Equal(free ? ["Summit", "Peak"] : ["Ridge", "Lake"], Names(cut));
        Assert.Equal(free ? ["Cells pasted: 4"] : [$"Nothing was pasted: {Taken}"],
            free ? Announcer.Polite : Announcer.Assertive);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task FillDown_ShouldKeepTheCellsOnlyOnceTheyPass_WhenTheirColumnHasAnAsyncAnnotation(bool free)
    {
        var cut = RenderHuts(GridEditMode.Batch);
        await Grid(cut).SelectCellsAsync("Ridge", "Name", "Lake", "Name");

        var fill = Grid(cut).FillDownAsync();
        _checks.Answer(free);
        await Finish(fill);

        Assert.Equal(free ? ["Ridge", "Ridge"] : ["Ridge", "Lake"], Names(cut));
    }

    [Fact]
    public async Task FillDown_ShouldCopyThePastedValue_WhenAPasteIntoItsFirstRowIsStillChecked()
    {
        var cut = RenderHuts(GridEditMode.Batch);
        var paste = Grid(cut).PasteAsync("Ridge", "Name", "Summit");
        await Grid(cut).SelectCellsAsync("Ridge", "Name", "Lake", "Name");

        var fill = Grid(cut).FillDownAsync();
        _checks.Answer(free: true, "Summit");
        _checks.Answer(free: true, "Summit");
        await Finish(Task.WhenAll(paste, fill));

        Assert.Equal(["Summit", "Summit"], Names(cut));
    }

    [Fact]
    public async Task Paste_ShouldLeaveOutARowMarkedDeletedMeanwhile_WhenAnAsyncAnnotationIsAsked()
    {
        var cut = RenderHuts(GridEditMode.Batch);
        var paste = Grid(cut).PasteAsync("Ridge", "Name", "Summit\nPeak");

        await Grid(cut).DeleteRowAsync("Lake");
        _checks.Answer(free: true, "Summit");
        _checks.Answer(free: true, "Peak");
        await Finish(paste);

        Assert.Equal(["Summit", "Lake"], Names(cut));
        Assert.Equal("Cells pasted: 1", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task Paste_ShouldLeaveOutCellsEditedMeanwhile_WhenAnAsyncAnnotationIsAsked()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderHuts(GridEditMode.Batch);
        var paste = Grid(cut).PasteAsync("Ridge", "Name", "Summit\t6");
        await Grid(cut).EditCellAsync("Ridge", "Beds", cell => cell.NumberField("Beds").EnterAsync("9"));

        // Undoing the newer edit would put back a value the paste is about to replace.
        await Grid(cut).UndoAsync();
        _checks.Answer(free: true, "Summit");
        await Finish(paste);

        Assert.Equal(["Summit", "9"], Grid(cut).Rows[0].Take(2));
        Assert.Equal(["Cells pasted: 1"], Announcer.Polite);
        paste = Grid(cut).PasteAsync("Summit", "Name", "Peak");
        await Grid(cut).DeleteRowAsync("Summit");
        _checks.Answer(free: true, "Peak");
        await Finish(paste);
        Assert.Single(telemetry.Used("huts", "paste"));
    }

    [Fact]
    public async Task Paste_ShouldLeaveOutCellsEditedMeanwhile_WhenItWaitsForTheOneBefore()
    {
        var cut = RenderHuts(GridEditMode.Batch);
        var first = Grid(cut).PasteAsync("Lake", "Name", "Summit");
        var second = Grid(cut).PasteAsync("Ridge", "Beds", "6");

        await Grid(cut).EditCellAsync("Ridge", "Beds", cell => cell.NumberField("Beds").EnterAsync("9"));
        _checks.Answer(free: true);
        await Finish(Task.WhenAll(first, second));

        Assert.Equal(("9", "Summit"), (Grid(cut).Rows[0][1], Grid(cut).Rows[1][0]));
    }

    [Fact]
    public async Task Paste_ShouldReplaceTheEditedValue_WhenTheEditBeforeItIsStillChecked()
    {
        var cut = RenderHuts(GridEditMode.Batch);
        var edit = EditNameAsync(cut, "Peak");

        var paste = Grid(cut).PasteAsync(GridRowMatch.Key("1"), "Name", "Summit");
        _checks.Answer(free: true, "Peak");
        _checks.Answer(free: true, "Summit");
        await Finish(Task.WhenAll(edit, paste));

        Assert.Equal(["Summit", "Lake"], Names(cut));
    }

    [Fact]
    public async Task Paste_ShouldShowItsValueInAnUntouchedEdit_WhenTheCellIsOpenedWhileItIsChecked()
    {
        var cut = RenderHuts(GridEditMode.Batch);
        var paste = Grid(cut).PasteAsync("Ridge", "Name", "Summit");
        await cut.Find("td[data-column=Name]").DoubleClickAsync(new());

        _checks.Answer(free: true);
        await Finish(paste);
        Assert.Equal("Summit", Name(cut).Text);
        await Finish(LeaveAsync(cut.Find("[data-part=editor]")));

        // Leaving the edit saves nothing, so the value isn't checked again.
        Assert.Equal(1, _checks.Asked);
        Assert.Equal(["Summit", "Lake"], Names(cut));
    }

    [Fact]
    public async Task Paste_ShouldWaitForTheOneBefore_WhenAnAsyncAnnotationIsAsked()
    {
        var cut = RenderHuts(GridEditMode.Batch);
        var first = Grid(cut).PasteAsync("Ridge", "Name", "Summit\nPeak");

        var second = Grid(cut).PasteAsync("Ridge", "Name", "Pass");
        var save = cut.InvokeAsync(cut.Instance.SaveChangesAsync);
        _checks.Answer(free: true, "Summit");
        _checks.Answer(free: true, "Peak");
        _checks.Answer(free: true, "Pass");
        await Finish(Task.WhenAll(first, second, save));

        Assert.Equal(["1 Pass", "2 Peak"], _saved);
    }

    [Fact]
    public async Task Discard_ShouldAnnounceNoRefusal_WhenItComesJustAsTheAnswerDoes()
    {
        var cut = RenderHuts(GridEditMode.Batch);
        _checks.AnswerAtOnce = () =>
        {
            _ = cut.Instance.DiscardChangesAsync();
            return false;
        };

        await Finish(Grid(cut).PasteAsync("Ridge", "Name", "Summit\nPeak"));

        Assert.Equal(["Ridge", "Lake"], Names(cut));
        Assert.Empty(Announcer.Assertive);
    }

    [Theory, InlineData("Paste"), InlineData("Save")]
    public async Task Discard_ShouldEndWhatWaitsForAnAnswer_WhenAnAsyncAnnotationIsAsked(string waiting)
    {
        _checks.IgnoresCancellation = true;
        var cut = RenderHuts(GridEditMode.Batch);
        Task task;
        if (waiting == "Paste")
        {
            task = Grid(cut).PasteAsync("Ridge", "Name", "Summit");
        }
        else
        {
            await AddHutAsync(cut);
            task = cut.InvokeAsync(cut.Instance.SaveChangesAsync);
        }

        Assert.Single(_checks.Waiting);
        await cut.InvokeAsync(cut.Instance.DiscardChangesAsync);
        await Finish(task);

        Assert.Equal(["Ridge", "Lake"], Names(cut));
        Assert.Empty(_saved);
        Assert.Empty(Announcer.Assertive);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task SaveChanges_ShouldAskAboutAnAddedRowsUntouchedCells_WhenTheyHaveAnAsyncAnnotation(bool free)
    {
        var cut = RenderHuts(GridEditMode.Batch);
        await AddHutAsync(cut);

        var save = cut.InvokeAsync(cut.Instance.SaveChangesAsync);
        _checks.Answer(free, "New hut");
        await Finish(save);

        Assert.Equal(free ? ["Added New hut 9"] : [], _saved);
        Assert.Equal(free ? [] : [Taken], Announcer.Assertive);
    }

    [Fact]
    public async Task SaveChanges_ShouldSendTheReloadedItems_WhenAnAddedRowWasRefusedWhileTheyLoaded()
    {
        List<Hut> sent = [];
        var cut = RenderHuts(GridEditMode.Batch);
        await Grid(cut).EditCellAsync("Ridge", "Beds", cell => cell.NumberField("Beds").EnterAsync("6"));
        await AddHutAsync(cut);
        var save = cut.InvokeAsync(cut.Instance.SaveChangesAsync);

        List<Hut> reloaded = [new() { Id = 1, Name = "Ridge" }, new() { Id = 2, Name = "Lake" }];
        cut.Render(parameters => parameters.Add(grid => grid.Items, reloaded).Add(grid => grid.OnBatchSave,
            (GridBatchEdit<Hut> batch) => sent.AddRange(batch.Changes.Select(change => change.Item))));
        _checks.Answer(free: false);
        await Finish(save);
        save = cut.InvokeAsync(cut.Instance.SaveChangesAsync);
        _checks.Answer(free: true);
        await Finish(save);

        Assert.Contains(reloaded[0], sent);
    }

    // The row's name stays as NewItem gave it.
    private static async Task AddHutAsync(IRenderedComponent<TbDataGrid<Hut>> cut)
    {
        await Grid(cut).AddRowAsync();
        await cut.InvokeAsync(cut.Instance.CancelEditAsync);
        await cut.Find("tr[data-new] td[data-column=Beds]").DoubleClickAsync(new());
        await cut.Tb().NumberField("Beds").EnterAsync("9");
        await PressEnterAsync(cut);
    }

    private static Task PressEnterAsync(IRenderedComponent<TbDataGrid<Hut>> cut) =>
        cut.Find("[data-part=editor]").TriggerEventAsync("ontbeditkey", new GridEditKeyEventArgs { Key = "Enter" });

    private static Task LeaveAsync(AngleSharp.Dom.IElement edited) => edited.TriggerEventAsync("ontbfocusleave",
        new FieldFocusEventArgs { CrossesField = true, CrossesEdit = true });

    private static Task EditNameAsync(IRenderedComponent<TbDataGrid<Hut>> cut, string name) =>
        Grid(cut).EditCellAsync(GridRowMatch.Key("1"), "Name", cell => cell.TextField("Name").EnterAsync(name));

    private static TbGridDriver Grid(IRenderedComponent<TbDataGrid<Hut>> cut) => cut.Tb().Grid("Huts");

    private static IEnumerable<string> Names(IRenderedComponent<TbDataGrid<Hut>> cut) =>
        Grid(cut).Rows.Select(row => row[0]);

    private static TbTextFieldDriver Name(IRenderedComponent<TbDataGrid<Hut>> cut) => cut.Tb().TextField("Name");

    private static Task Finish(Task task) =>
        task.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

    private IRenderedComponent<TbDataGrid<Hut>> RenderHuts(GridEditMode mode) =>
        Render<TbDataGrid<Hut>>(parameters => parameters.Add(grid => grid.Items, _huts)
            .Add(grid => grid.AriaLabel, "Huts").Add(grid => grid.TelemetryName, "huts")
            .Add(grid => grid.KeySelector, hut => hut.Id).Add(grid => grid.EditMode, mode)
            .Add(grid => grid.CellSelection, true).Add(grid => grid.Deletable, mode == GridEditMode.Batch)
            .Add(grid => grid.NewItem, () => new Hut { Id = 3, Name = "New hut" })
            .Add(grid => grid.OnCellEdit, edit => _saved.Add($"{edit.Item.Id} {edit.Value}"))
            .Add(grid => grid.OnRowEdit, edit => _saved.Add($"{edit.Item.Id} {edit.Values["Name"]}"))
            .Add(grid => grid.OnRowAdd, edit => _saved.Add($"Added {edit.Item.Name} {edit.Item.Beds}"))
            .Add(grid => grid.OnBatchSave, (GridBatchEdit<Hut> batch) => _saved.AddRange(
            [
                .. batch.Changes.Where(change => !batch.Added.Contains(change.Item))
                    .Select(change => $"{change.Item.Id} {change.Value}"),
                .. batch.Added.Select(hut => $"Added {hut.Name} {hut.Beds}"),
            ]))
            .AddChildContent<TbColumn<Hut, object?>>(column => column.Add(name => name.Field, hut => hut.Name)
                .Add(name => name.Editable, true))
            .AddChildContent<TbColumn<Hut, object?>>(column => column.Add(beds => beds.Field, hut => hut.Beds)
                .Add(beds => beds.Editable, true)));
}
#endif
