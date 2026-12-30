using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Rows the user can't select, edit or delete, as the grid's RowSelectable, RowEditable and RowDeletable say.
public class TbDataGridRowRulesTests : BunitContext
{
    private readonly List<Invoice> _invoices =
        [new(1, "Pine", 40, false), new(2, "Cedar", 60, true), new(3, "Fern", 55, false), new(4, "Ridge", 30, false)];

    private IReadOnlyCollection<Invoice> _selected = [];
    private GridBatchEdit<Invoice>? _saved;

    public TbDataGridRowRulesTests()
    {
        this.AddTrailblazor();
    }

    public sealed class Invoice(int id, string site, int amount, bool posted)
    {
        public int Id { get; } = id;

        public string Site { get; } = site;

        public int Amount { get; set; } = amount;

        public bool Posted { get; set; } = posted;
    }

    private IRenderedComponent<TbDataGrid<Invoice>> RenderInvoices(
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Invoice>>>? more = null)
    {
        return Render<TbDataGrid<Invoice>>(parameters =>
        {
            parameters.Add(grid => grid.Items, _invoices).Add(grid => grid.AriaLabel, "Invoices")
                .Add(grid => grid.KeySelector, invoice => invoice.Id)
                .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Invoice> items) => _selected = items)
                .Add(grid => grid.OnBatchSave, (GridBatchEdit<Invoice> batch) => _saved = batch)
                .AddChildContent<TbColumn<Invoice, object?>>(column => column.Add(site => site.Field,
                    invoice => invoice.Site))
                .AddChildContent<TbColumn<Invoice, object?>>(column => column.Add(amount => amount.Field,
                    invoice => invoice.Amount).Add(amount => amount.Editable, true));
            more?.Invoke(parameters);
        });
    }

    private IRenderedComponent<TbDataGrid<Invoice>> RenderSelectable(SelectionMode mode = SelectionMode.Multiple) =>
        RenderInvoices(parameters => parameters.Add(grid => grid.SelectionMode, mode)
            .Add(grid => grid.RowSelectable, invoice => !invoice.Posted));

    private static bool HeaderBox(IRenderedComponent<TbDataGrid<Invoice>> cut) =>
        cut.Find("[data-part=select-all]").HasAttribute("checked");

    [Fact]
    public async Task SelectAll_ShouldPassOverTheRowAndCountTheRest_WhenItCannotBeSelected()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderSelectable();
        var grid = cut.Tb().Grid("Invoices");

        await grid.SelectAllAsync();

        Assert.Equal([1, 3, 4], _selected.Select(invoice => invoice.Id));
        Assert.True(HeaderBox(cut));
        host.WaitForAssertion(() => Assert.Contains("3 selected", host.Find("[role=status]").TextContent));
        Assert.False(grid.IsSelectable("Cedar"));
        Assert.True(grid.IsSelectable("Fern"));
        Assert.Null(grid.Row("Cedar").GetAttribute("aria-selected"));

        await cut.Find("[data-part=select-all]").ChangeAsync(new ChangeEventArgs { Value = false });

        Assert.Empty(_selected);
    }

    [Theory]
    [InlineData(SelectionMode.Single)]
    [InlineData(SelectionMode.Multiple)]
    public async Task Click_ShouldLeaveTheSelectionAlone_WhenTheRowCannotBeSelected(SelectionMode mode)
    {
        var cut = RenderSelectable(mode);
        var grid = cut.Tb().Grid("Invoices");
        await grid.SelectAsync("Pine");

        await grid.Row("Cedar").TriggerEventAsync("ontbrowclick", new RowClickEventArgs());

        Assert.Equal([1], _selected.Select(invoice => invoice.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => grid.SelectAsync("Cedar"));
    }

    [Fact]
    public async Task ShiftClick_ShouldPassOverTheRow_WhenTheRangeHoldsOneThatCannotBeSelected()
    {
        var cut = RenderSelectable();
        var grid = cut.Tb().Grid("Invoices");
        await grid.Row("Pine").TriggerEventAsync("ontbrowclick", new RowClickEventArgs());

        await grid.Row("Fern").TriggerEventAsync("ontbrowclick", new RowClickEventArgs { ShiftKey = true });

        Assert.Equal([1, 3], _selected.Select(invoice => invoice.Id));
    }

    [Fact]
    public async Task SelectAll_ShouldLeaveTheAppsOwnRowSelected_WhenTheUserCannotSelectIt()
    {
        var cut = RenderInvoices(parameters => parameters.Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.RowSelectable, invoice => !invoice.Posted)
            .Add(grid => grid.SelectedItems, [_invoices[1]]));
        var grid = cut.Tb().Grid("Invoices");
        Assert.False(HeaderBox(cut));

        await grid.SelectAllAsync();
        Assert.Equal([1, 2, 3, 4], _selected.Select(invoice => invoice.Id).Order());
        await cut.Find("[data-part=select-all]").ChangeAsync(new ChangeEventArgs { Value = false });

        Assert.Equal([2], _selected.Select(invoice => invoice.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => grid.UnselectAsync("Cedar"));
    }

    [Fact]
    public async Task SelectAll_ShouldBeOff_WhenNoRowCanBeSelected()
    {
        var cut = RenderInvoices(parameters => parameters.Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.RowSelectable, _ => false));

        Assert.True(cut.Find("[data-part=select-all]").HasAttribute("disabled"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Grid("Invoices").SelectAllAsync());
    }

    [Fact]
    public async Task ExportCsv_ShouldLeaveTheRowOut_WhenEveryMatchingRowIsSelected()
    {
        GridSelection? matching = null;
        var cut = Render<TbDataGrid<Invoice>>(parameters => parameters.Add(grid => grid.AriaLabel, "Invoices")
            .Add(grid => grid.DataProvider,
                (_, _) => Task.FromResult(new GridResult<Invoice>(_invoices, _invoices.Count)))
            .Add(grid => grid.KeySelector, invoice => invoice.Id)
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.RowSelectable, invoice => !invoice.Posted)
            .Add(grid => grid.AllMatchingChanged, (GridSelection? selection) => matching = selection)
            .AddChildContent<TbColumn<Invoice, object?>>(column => column.Add(site => site.Field,
                invoice => invoice.Site)));
        var grid = cut.Tb().Grid("Invoices");

        await grid.SelectAllAsync();

        Assert.NotNull(matching);
        Assert.Equal(["Pine", "Fern", "Ridge"], grid.Selected.Select(cells => cells[^1]));
        var csv = await cut.InvokeAsync(() => cut.Instance.ExportCsvAsync(GridExportRows.Selected));
        Assert.DoesNotContain("Cedar", csv);
        Assert.Contains("Ridge", csv);
    }

    [Fact]
    public void Render_ShouldFollowTheRules_WhenARowChangesInPlace()
    {
        var cut = RenderInvoices(parameters => parameters.Add(grid => grid.EditMode, GridEditMode.Batch)
            .Add(grid => grid.Deletable, true).Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.RowSelectable, invoice => !invoice.Posted)
            .Add(grid => grid.RowEditable, invoice => !invoice.Posted)
            .Add(grid => grid.RowDeletable, invoice => !invoice.Posted));
        var grid = cut.Tb().Grid("Invoices");
        Assert.True(grid.IsSelectable("Pine") && grid.IsEditable("Pine", "Amount") && grid.IsDeletable("Pine"));

        _invoices[0].Posted = true;
        cut.Render();

        Assert.False(grid.IsSelectable("Pine"));
        Assert.False(grid.IsEditable("Pine", "Amount"));
        Assert.False(grid.IsDeletable("Pine"));
    }

    [Fact]
    public async Task Edit_ShouldNotOpen_WhenTheRowCannotBeEdited()
    {
        var cut = RenderInvoices(parameters => parameters.Add(grid => grid.RowEditable, invoice => !invoice.Posted));
        var grid = cut.Tb().Grid("Invoices");

        Assert.False(grid.IsEditable("Cedar", "Amount"));
        Assert.True(grid.IsEditable("Pine", "Amount"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => grid.EditCellAsync("Cedar", "Amount",
            _ => Task.CompletedTask));
        await cut.InvokeAsync(() => cut.Instance.StartEditAsync(_invoices[1]));
        Assert.Empty(cut.FindAll("[data-part=editor]"));

        await cut.InvokeAsync(() => cut.Instance.StartEditAsync(_invoices[0]));
        Assert.Single(cut.FindAll("[data-part=editor]"));
    }

    [Fact]
    public async Task PasteAndFill_ShouldLeaveTheRowAsItIs_WhenItCannotBeEdited()
    {
        var cut = RenderInvoices(parameters => parameters.Add(grid => grid.EditMode, GridEditMode.Batch)
            .Add(grid => grid.CellSelection, true).Add(grid => grid.RowEditable, invoice => !invoice.Posted));
        var grid = cut.Tb().Grid("Invoices");

        await grid.PasteAsync("Pine", "Amount", "10\n20\n30");
        await cut.InvokeAsync(cut.Instance.SaveChangesAsync);
        Assert.Equal(["1 10", "3 30"], _saved!.Changes.Select(change => $"{change.Item.Id} {change.Value}"));

        await grid.SelectCellsAsync("Pine", "Amount", "Ridge", "Amount");
        await grid.FillDownAsync();
        await cut.InvokeAsync(cut.Instance.SaveChangesAsync);
        Assert.Equal([3, 4], _saved!.Changes.Select(change => change.Item.Id));

        await grid.SelectCellsAsync("Pine", "Amount", "Fern", "Amount");
        await grid.PasteAsync("Pine", "Amount", "70");
        await cut.InvokeAsync(cut.Instance.SaveChangesAsync);
        Assert.Equal([1, 3], _saved!.Changes.Select(change => change.Item.Id));
    }

    // Cedar and Birch have no button. Cedar takes Pine's place, so Fern below is nearest. Birch takes Ridge's, so Fern
    // above is nearer than Elm below. Oak is the last row, so Elm above is nearest.
    [Theory]
    [InlineData("Pine", "Fern")]
    [InlineData("Ridge", "Fern")]
    [InlineData("Oak", "Elm")]
    public async Task Delete_ShouldHaveNoButtonAndGiveFocusToTheNearestOne_WhenTheNextRowCannotBeDeleted(
        string deleted, string focused)
    {
        _invoices.AddRange([new(5, "Birch", 20, true), new(6, "Elm", 20, false), new(7, "Oak", 20, false)]);
        var cut = Render<TbDataGrid<Invoice>>(parameters => parameters.Add(grid => grid.Items, _invoices)
            .Add(grid => grid.AriaLabel, "Invoices").Add(grid => grid.KeySelector, invoice => invoice.Id)
            .Add(grid => grid.RowDeletable, invoice => !invoice.Posted)
            .Add(grid => grid.OnRowDelete, (GridRowDelete<Invoice> delete) => _invoices.Remove(delete.Item))
            .AddChildContent<TbColumn<Invoice, object?>>(column => column.Add(site => site.Field,
                invoice => invoice.Site)));
        var grid = cut.Tb().Grid("Invoices");
        Assert.False(grid.IsDeletable("Cedar"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => grid.DeleteRowAsync("Cedar"));

        await grid.DeleteRowAsync(deleted);

        var nearest = grid.Row(focused).GetAttribute("data-key");
        cut.WaitForAssertion(() => Assert.Equal(nearest, Assert.Single(JSInterop.Invocations["focusDelete"]).Arguments[0]));
    }

    [Fact]
    public async Task Delete_ShouldKeepTheButtonThatRestoresTheRow_WhenAMarkedRowCanNoLongerBeDeleted()
    {
        var cut = RenderInvoices(parameters => parameters.Add(grid => grid.EditMode, GridEditMode.Batch)
            .Add(grid => grid.Deletable, true).Add(grid => grid.RowDeletable, invoice => !invoice.Posted));
        var grid = cut.Tb().Grid("Invoices");
        await grid.DeleteRowAsync("Pine");

        _invoices[0].Posted = true;
        cut.Render();
        Assert.True(grid.IsDeletable("Pine"));
        await grid.DeleteRowAsync("Pine");

        Assert.False(grid.IsDeletable("Pine"));
        Assert.False(cut.Instance.HasChanges);
    }
}
