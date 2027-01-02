using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Internal.Events;

namespace Trailblazor.Testing;

/// <summary>A <c>TbDataGrid</c>, found by its table's accessible name or its element. The row helpers take a
/// <see cref="GridRowMatch"/>: a plain string finds the row with a cell whose text is exactly that, and a match can
/// also name a column or a key. Columns are found by their header's title.</summary>
public sealed class TbGridDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbGridDriver(Func<string, IReadOnlyList<IElement>> findAll, Func<IElement> find, ScriptCalls scripts) =>
        (_findAll, _find, _scripts) = (findAll, find, scripts);

    /// <summary>The grid, around its toolbar, table and pager.</summary>
    public IElement Element => _find().Closest("[data-part=grid]")!;

    /// <summary>The rows the grid shows on its current page, each as its data cells' texts, in the order of
    /// <see cref="Columns"/>. Leaves out a row being added until it's saved; that row is in <see cref="NewRow"/>.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<string>> Rows => Texts(OwnRows);

    /// <summary>How many rows the grid shows on its current page, leaving out a row being added.</summary>
    public int RowCount => _find().QuerySelectorAll(OwnRows).Length;

    /// <summary>The rows the grid's <c>PinnedTopItems</c> pin above its other rows, each as its data cells' texts, in
    /// the order of <see cref="Columns"/>. <see cref="Rows"/> leaves them out.</summary>
    public IReadOnlyList<IReadOnlyList<string>> PinnedTopRows => Texts(":scope > thead > tr[data-part=pinned-row]");

    /// <summary>The rows the grid's <c>PinnedBottomItems</c> pin below its other rows, each as its data cells' texts,
    /// in the order of <see cref="Columns"/>. <see cref="Rows"/> leaves them out.</summary>
    public IReadOnlyList<IReadOnlyList<string>> PinnedBottomRows => Texts(":scope > tfoot > tr[data-part=pinned-row]");
    /// <summary>Waits until the grid shows these rows, each as its data cells' texts, as <see cref="Rows"/> reads them,
    /// such as once a search or a load has finished. Throws once bUnit's wait times out, naming the rows last read.
    /// </summary>
    public Task ExpectRowsAsync(params string[][] rows) => Retry.UntilAsync(_scripts, () => Rows,
        shown => shown.Count == rows.Length && shown.Zip(rows).All(pair => pair.First.SequenceEqual(pair.Second)),
        "the rows", Retry.Rows(rows), Retry.Rows);

    /// <summary>Waits until the grid shows this many rows, as <see cref="RowCount"/> reads them. Throws once bUnit's
    /// wait times out, naming the count last read.</summary>
    public Task ExpectRowCountAsync(int count) => Retry.UntilAsync(_scripts, () => RowCount, shown => shown == count,
        "the row count", $"{count}", shown => $"{shown}");

    /// <summary>The selected rows the grid shows on its current page, each as its data cells' texts, in the order of
    /// <see cref="Columns"/>.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Selected => Texts($"{OwnRows}[data-selected]");

    /// <summary>Whether the grid is loading rows, as it marks with <c>aria-busy</c>.</summary>
    public bool IsBusy => _find().GetAttribute("aria-busy") == "true";

    /// <summary>Waits until the grid has loaded its rows, such as from a <c>DataProvider</c> that answers later.
    /// </summary>
    public async Task WaitForRowsAsync()
    {
        // Read once first, so a grid that isn't there fails with its own message rather than inside bUnit's wait.
        if (IsBusy)
        {
            await _scripts.WaitForAsync(() => !IsBusy);
        }
    }

    // A grid nested in a detail row has its own rows, headers, totals and pager, so selectors reach this grid's parts
    // with :scope > from its own table or root. A row being added is left out, since it isn't an item yet.
    private const string OwnRows = ":scope > tbody > tr[data-part=row]:not([data-new])";

    // A merged cell reads in each row it spans, so the rows read as they would unmerged.
    private IReadOnlyList<IReadOnlyList<string>> Texts(string rows)
    {
        var keys = _find().QuerySelectorAll(":scope > thead > tr > th[data-column]")
            .Select(header => header.GetAttribute("data-column")!).ToList();
        return [.. _find().QuerySelectorAll(rows).Select(row => (IReadOnlyList<string>)[.. keys
            .Select(key => CellIn(row, key)).OfType<IElement>().Select(cell => cell.TextContent.Trim())])];
    }

    // A row's cell in a column, or, in a row a merged cell covers, the merged cell from the row above where it starts.
    private static IElement? CellIn(IElement row, string key)
    {
        for (var (above, gap) = (row, 0); above is not null; gap++)
        {
            if (above.Children.FirstOrDefault(cell => cell.LocalName == "td"
                && cell.GetAttribute("data-column") == key) is { } cell)
            {
                return gap == 0 || int.TryParse(cell.GetAttribute("rowspan"), out var span) && span > gap ? cell : null;
            }

            above = above.PreviousElementSibling is { } previous && previous.GetAttribute("data-part") == "row"
                ? previous : null;
        }

        return null;
    }

    /// <summary>The row with a cell whose text is exactly this.</summary>
    public IElement Row(string cell) => RowOf(cell);

    /// <summary>The row whose cell under the column with this title has exactly this text, such as
    /// <c>Row("City", "Oslo")</c> for one of two rows that share a value in another column.</summary>
    public IElement Row(string column, string text) => RowOf(GridRowMatch.Cell(column, text));

    /// <summary>The row whose <c>data-key</c> is this, the text of its <c>KeySelector</c> key, such as
    /// <c>"1042"</c>.</summary>
    public IElement RowByKey(string key) => RowOf(GridRowMatch.Key(key));

    // The one row the match finds among the grid's own rows, not those of a grid in a row's details.
    private IElement RowOf(GridRowMatch row)
    {
        var rows = Matching(row);
        return rows.Count == 1 ? rows[0]
            : throw new InvalidOperationException(rows.Count == 0 ? $"No row has {row}."
                : $"{rows.Count} rows have {row}; match it by a column's cell or by its key.");
    }

    private List<IElement> Matching(GridRowMatch row)
    {
        var id = row.Column is { } column ? Header(column).GetAttribute("data-column") : null;
        return [.. _find().QuerySelectorAll(":scope > tbody > tr[data-part=row]").Where(found => row.KeyText is { } key
            ? found.GetAttribute("data-key") == key
            : found.Children.Any(cell => (id is null || cell.GetAttribute("data-column") == id)
                && cell.TextContent.Trim() == row.Text))];
    }

    // bUnit draws only some rows of a virtualized grid, so the walk asks its Virtualize for the rows from the top and
    // then from each place down, as the grid's script does while the rows scroll, until a row the match finds is drawn.
    // A grid that doesn't count its rows isn't walked.
    private async Task ShowRowAsync(GridRowMatch row)
    {
        var table = _find();
        if (!int.TryParse(table.GetAttribute("aria-rowcount"), out var count) || count < 0 || Matching(row).Count > 0)
        {
            return;
        }

        // A virtualized grid's rows being added sit in a body of their own above the rows it walks.
        var above = table.QuerySelectorAll(
            ":scope > thead > tr[aria-rowindex], :scope > tbody[data-part=new-rows] > tr[aria-rowindex]").Length;
        var end = count - table.QuerySelectorAll(":scope > tfoot > tr[aria-rowindex]").Length - above;
        // Each row not drawn adds its height to a spacer, whose style, or an attribute from .NET 11, gives the total.
        var drawn = table.QuerySelectorAll(Walked + "[aria-rowindex]").Length;
        var spacers = table.QuerySelectorAll(Walked + ":not([aria-rowindex]):not([data-part])")
            .Select(spacer => spacer.GetAttribute("data-blazor-virtualize-reserved-height")
                ?? System.Text.RegularExpressions.Regex.Match(spacer.GetAttribute("style") ?? "",
                    @"height:\s*([\d.]+)px").Groups[1].Value)
            .Sum(height => float.TryParse(height, CultureInfo.InvariantCulture, out var pixels) ? pixels : 0);
        if (end <= drawn || spacers <= 0)
        {
            return;
        }

        var height = spacers / (end - drawn);
        foreach (var scroll in _scripts.VirtualizeScrolls())
        {
            await ShowFromAsync(scroll, 0);
            for (var place = LastDrawn(); place < end; place = LastDrawn())
            {
                if (Matching(row).Count > 0)
                {
                    return;
                }

                // The Virtualize also draws at least the three rows above the first one in view.
                await ShowFromAsync(scroll, (place + 3) * height);
                // Another grid's Virtualize leaves this grid's rows where they were, so that Virtualize is scrolled
                // back to its top.
                if (LastDrawn() <= place)
                {
                    await scroll(0);
                    break;
                }
            }

            if (Matching(row).Count > 0)
            {
                return;
            }
        }

        int LastDrawn() => _find().QuerySelectorAll(Walked + "[aria-rowindex]")
            .Select(line => int.Parse(line.GetAttribute("aria-rowindex")!, CultureInfo.InvariantCulture))
            .DefaultIfEmpty(above).Max() - above;
    }

    private const string Walked = ":scope > tbody:not([data-part=new-rows]) > tr";

    private async Task ShowFromAsync(Func<float, Task> scroll, float spacerSize)
    {
        await scroll(spacerSize);
        if (_find().QuerySelector(":scope > tbody > tr[data-part=placeholder]") is not null)
        {
            await _scripts.WaitForAsync(
                () => _find().QuerySelector(":scope > tbody > tr[data-part=placeholder]") is null);
        }
    }

    /// <summary>The cell under the column with this title in the row <paramref name="row"/> matches. In a row a merged
    /// cell covers, that's the merged cell.</summary>
    public IElement Cell(GridRowMatch row, string column) =>
        CellIn(RowOf(row), Header(column).GetAttribute("data-column")!)
        ?? throw new InvalidOperationException($"The row with {row} has no cell under \"{column}\".");

    /// <summary>Presses the Delete button of the row <paramref name="row"/> matches, as a user does, and returns once
    /// the grid has run <c>OnRowDelete</c> or, in a grid that edits in batches, once it has marked the row deleted,
    /// restored a row already marked, or removed a row added and not yet saved. Throws when the grid offers no Delete
    /// button, which takes an <c>OnRowDelete</c> or, in a grid that edits in batches, <c>Deletable</c> and an
    /// <c>OnBatchSave</c>, or when <c>RowDeletable</c> returns false for the row.</summary>
    public async Task DeleteRowAsync(GridRowMatch row)
    {
        await ShowRowAsync(row);
        await (RowOf(row).QuerySelector(DeleteButton)
            ?? throw new InvalidOperationException($"The row with {row} has no Delete button. The grid needs an "
                + "OnRowDelete or, in a batch grid, Deletable and an OnBatchSave, and its RowDeletable, if it has one, "
                + "must return true for the row.")).ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private const string DeleteButton = ":scope > td > [data-part=delete]";

    /// <summary>Whether the row <paramref name="row"/> matches has a Delete button. False when the grid's
    /// <c>RowDeletable</c> returns false for it, or the grid deletes no rows.</summary>
    public bool IsDeletable(GridRowMatch row) => RowOf(row).QuerySelector(DeleteButton) is not null;

    /// <summary>Whether the user can edit the cell under <paramref name="column"/> in the row <paramref name="row"/>
    /// matches. False when the grid's <c>RowEditable</c> returns false for the row, or the column isn't
    /// <c>Editable</c>.</summary>
    public bool IsEditable(GridRowMatch row, string column) => Cell(row, column).HasAttribute("data-editable");

    /// <summary>Whether the user can select the row <paramref name="row"/> matches. False when the grid's
    /// <c>RowSelectable</c> returns false for it, or the grid's rows can't be selected.</summary>
    public bool IsSelectable(GridRowMatch row) =>
        RowOf(row).QuerySelector("[data-part=select] input") is { } box && !box.HasAttribute("disabled");

    /// <summary>Chooses the action labeled <paramref name="label"/> in the row <paramref name="row"/> matches, as a
    /// user does, wherever its <c>TbActionColumn</c> shows it: it clicks the action's button or, when the action is in
    /// the row's More actions menu, chooses it there. bUnit has no layout, so there every action shows as a button.
    /// Throws when the row shows no action with that label, or when the action is off or loading for the row.</summary>
    public async Task ChooseRowActionAsync(GridRowMatch row, string label)
    {
        await ShowRowAsync(row);
        var button = Actions(row).SelectMany(group => group.QuerySelectorAll(":scope > .tb-button"))
            .FirstOrDefault(button => IsLabeled(button, label));
        if (button is not null)
        {
            ThrowIfOff(button);
            await button.ClickAsync(new MouseEventArgs { Detail = 1 });
            return;
        }

        var menus = Triggers(row).Count();
        for (var index = 0; index < menus; index++)
        {
            // The menu draws its items once a pointer or focus reaches its button.
            var at = index;
            var trigger = await TbMenuDriver.DrawnAsync(() => Triggers(row).ElementAt(at));
            var item = _findAll($"[id='{trigger.GetAttribute("aria-controls")}'] [role=menuitem]")
                .FirstOrDefault(item => IsLabeled(item, label));
            if (item is not null)
            {
                ThrowIfOff(item);
                await TbMenuDriver.ClickAsync(trigger, item);
                return;
            }
        }

        throw new InvalidOperationException($"The row with {row} shows no action labeled \"{label}\".");

        void ThrowIfOff(IElement action)
        {
            if (action.HasAttribute("data-loading"))
            {
                throw new InvalidOperationException($"The action \"{label}\" is loading for the row with {row}.");
            }

            if (action.HasAttribute("data-disabled"))
            {
                throw new InvalidOperationException($"The action \"{label}\" is off for the row with {row}.");
            }
        }
    }

    /// <summary>The actions of the row <paramref name="row"/> matches, in the order its <c>TbActionColumn</c> shows
    /// them, its buttons and then its More actions menu, each with the label it shows, whether it is off or loading, and
    /// its <c>DisabledReason</c>. bUnit has no layout, so there every action shows as a button.</summary>
    public async Task<IReadOnlyList<RowActionInfo>> RowActionsAsync(GridRowMatch row)
    {
        await ShowRowAsync(row);
        var found = Actions(row).SelectMany(group => group.QuerySelectorAll(":scope > .tb-button")).Select(Info)
            .ToList();
        var menus = Triggers(row).Count();
        for (var index = 0; index < menus; index++)
        {
            var at = index;
            var trigger = await TbMenuDriver.DrawnAsync(() => Triggers(row).ElementAt(at));
            found.AddRange(_findAll($"[id='{trigger.GetAttribute("aria-controls")}'] [role=menuitem]").Select(Info));
        }

        return found;

        static RowActionInfo Info(IElement action) => new(LabelOf(action) ?? "", action.HasAttribute("data-disabled"),
            action.HasAttribute("data-loading"))
        {
            // A button holds the reason beside its label, and a menu's item shows it as its description.
            DisabledReason = action.QuerySelector("[data-part=reason], [data-part=description]")?.TextContent,
        };
    }

    private IEnumerable<IElement> Actions(GridRowMatch row) =>
        RowOf(row).QuerySelectorAll(":scope > td > [data-part=actions]");

    private IEnumerable<IElement> Triggers(GridRowMatch row) =>
        Actions(row).Select(group => group.QuerySelector("[aria-haspopup=menu]")).OfType<IElement>();

    // An action is found by the label it shows or, while it loads, by its Label, which data-loading holds.
    private static bool IsLabeled(IElement action, string label) =>
        LabelOf(action) == label || action.GetAttribute("data-loading") == label;

    private static string? LabelOf(IElement action) =>
        Choices.Collapse(action.QuerySelector("[data-part=label]")?.TextContent);

    /// <summary>Types this text into the search field of a grid with <c>ShowSearch</c> and commits it, as pressing
    /// Enter does, so it applies without waiting for typing to pause. An empty text clears the search. Throws when the
    /// grid has no search field.</summary>
    public async Task SearchAsync(string text)
    {
        var input = _find().Closest("[data-part=grid]")?.QuerySelector(":scope > [data-part=toolbar] "
            + "[data-part=search] input") ?? throw new InvalidOperationException(
            "The grid has no search field; set ShowSearch to add one.");
        // Send the text as an input and then as a change, the way typing and then pressing Enter would.
        await input.InputAsync(new ChangeEventArgs { Value = text });
        await input.ChangeAsync(new ChangeEventArgs { Value = text });
    }

    /// <summary>Presses the Add row button of a grid with a <c>NewItem</c>, whose <c>EditMode</c> is <c>Row</c> or
    /// <c>Form</c> and that has an <c>OnRowAdd</c>, or is <c>Batch</c> and has an <c>OnBatchSave</c>, and returns once
    /// the new row is open, in <see cref="NewRow"/>, or in a grid whose <c>EditMode</c> is <c>Form</c>, in the form's
    /// dialog. Throws when the grid offers no Add row button.</summary>
    public async Task AddRowAsync() => await (_find().Closest("[data-part=grid]")
        ?.QuerySelector(":scope > [data-part=toolbar] [data-part=add-row]")
        ?? throw new InvalidOperationException("The grid offers no Add row button; give it a NewItem, an editable "
            + "column, and either an EditMode of Row or Form with an OnRowAdd, or an EditMode of Batch with an "
            + "OnBatchSave."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>The row the user is adding, at the top of the rows, with a field for each editable cell and the row's
    /// Save and Cancel buttons; in a grid that edits in batches, the newest row added. A grid whose <c>EditMode</c> is
    /// <c>Form</c> opens its new row in the form's dialog instead. Throws when no row is being added.</summary>
    public IElement NewRow => _find().QuerySelector(":scope > tbody > tr[data-new]")
        ?? throw new InvalidOperationException("The grid isn't adding a row in its rows; call AddRowAsync first. "
            + "A grid that edits in a form opens its new row in the form's dialog.");

    /// <summary>Pastes this text at the cell under <paramref name="column"/> in the row <paramref name="row"/>
    /// matches, as Ctrl+V does. Tabs separate the cells and line breaks the rows, as a
    /// spreadsheet copies them. With a range of cells selected, the paste starts at the range's first cell, and one
    /// value fills the range. A grid whose <c>EditMode</c> is <c>Cell</c> takes a single value into that cell and
    /// saves it through <c>OnCellEdit</c> as a typed value. Throws when the grid doesn't take pasted cells; only a grid that
    /// edits in batches or a cell at a time does.</summary>
    public async Task PasteAsync(GridRowMatch row, string column, string text)
    {
        var table = _find();
        if (!table.HasAttribute("data-paste"))
        {
            throw new InvalidOperationException("The grid doesn't take pasted cells; set its EditMode to Batch or "
                + "Cell and give it an editable column.");
        }

        await ShowRowAsync(row);
        var cell = Cell(row, column);
        await _find().TriggerEventAsync("ontbcellspaste", new CellsPasteEventArgs
        {
            Row = cell.ParentElement!.GetAttribute("data-key"),
            Column = cell.GetAttribute("data-column"),
            Text = text,
        });
    }

    /// <summary>Selects the cells from the one under <paramref name="fromColumn"/> in the row <paramref name="fromRow"/>
    /// to the one under <paramref name="toColumn"/> in the row <paramref name="toRow"/>, as a drag across them does.
    /// Throws when the grid's <c>CellSelection</c> is off.</summary>
    public async Task SelectCellsAsync(GridRowMatch fromRow, string fromColumn, GridRowMatch toRow, string toColumn)
    {
        var table = _find();
        if (!table.HasAttribute("data-cell-selection"))
        {
            throw new InvalidOperationException("The grid doesn't select cells; set its CellSelection.");
        }

        // Walking to the second row can leave the first one undrawn, so the first cell's place is read before walking
        // on.
        await ShowRowAsync(fromRow);
        var from = Cell(fromRow, fromColumn);
        var (fromKey, fromId) = (from.ParentElement!.GetAttribute("data-key"), from.GetAttribute("data-column"));
        await ShowRowAsync(toRow);
        var to = Cell(toRow, toColumn);
        await _find().TriggerEventAsync("ontbcellrange", new CellRangeEventArgs
        {
            FromRow = fromKey,
            FromColumn = fromId,
            ToRow = to.ParentElement!.GetAttribute("data-key"),
            ToColumn = to.GetAttribute("data-column"),
        });
    }

    /// <summary>The text of the selected range's cells, row by row, as Ctrl+C copies them; empty without a range.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<string>> SelectedCells =>
        _find().Closest("[data-part=grid]")?.QuerySelector(":scope > [data-part=copy]") is { } copy
            ? [.. copy.QuerySelectorAll("tr").Select(row => (IReadOnlyList<string>)
                [.. row.QuerySelectorAll("td").Select(cell => cell.TextContent)])]
            : [];

    /// <summary>Undoes the last typed edit, paste or fill down of a grid whose <c>EditMode</c> is <c>Batch</c>, as
    /// Ctrl+Z does. Does nothing when there is nothing to undo. Throws when the grid doesn't edit in batches, or when a
    /// cell's edit is open, since the keys then go to its field; save or cancel the edit first.</summary>
    public async Task UndoAsync() => await BatchTable().TriggerEventAsync("ontbcellsundo", EventArgs.Empty);

    /// <summary>Redoes the last change <see cref="UndoAsync"/> or Ctrl+Z undid, as Ctrl+Y does. Does nothing when there
    /// is nothing to redo. Throws when the grid doesn't edit in batches, or when a cell's edit is open.</summary>
    public async Task RedoAsync() => await BatchTable().TriggerEventAsync("ontbcellsredo", EventArgs.Empty);

    /// <summary>Fills the selected range of cells down from its first row, as Ctrl+D does, in a grid whose
    /// <c>EditMode</c> is <c>Batch</c>. Select the range first with <see cref="SelectCellsAsync"/>. Throws when the
    /// grid doesn't edit in batches, no range is selected, or a cell's edit is open.</summary>
    public async Task FillDownAsync()
    {
        var table = BatchTable();
        if (!table.HasAttribute("data-cell-range"))
        {
            throw new InvalidOperationException("The grid has no range of cells selected; select one with "
                + "SelectCellsAsync first.");
        }

        await table.TriggerEventAsync("ontbcellsfill", EventArgs.Empty);
    }

    private IElement BatchTable()
    {
        var table = _find();
        if (!table.HasAttribute("data-batch"))
        {
            throw new InvalidOperationException("The grid doesn't edit in batches; set its EditMode to Batch.");
        }

        return table.QuerySelector(":scope > tbody > tr > td > [data-part=editor]") is null ? table
            : throw new InvalidOperationException("A cell's edit is open, and the keys would go to its field; save "
                + "or cancel the edit first.");
    }

    /// <summary>Sorts the rows by this column alone, ascending or descending, clicking its header until it shows that
    /// order.</summary>
    public async Task SortAsync(string column, bool descending = false)
    {
        var wanted = descending ? "descending" : "ascending";
        // A plain click sorts by the column alone; after that it reverses the order, then stops sorting by the column.
        for (var clicks = 0; clicks < 4; clicks++)
        {
            var header = Header(column);
            if (header.GetAttribute("aria-sort") == wanted
                && _find().QuerySelector(":scope > thead [data-part=sort-order]") is null)
            {
                return;
            }

            await (header.QuerySelector("[data-part=sort]") ?? throw new InvalidOperationException(
                $"The \"{column}\" column can't be sorted; make it Sortable.")).ClickAsync(new MouseEventArgs());
        }

        throw new InvalidOperationException($"The \"{column}\" column didn't sort {wanted}.");
    }

    /// <summary>The page the grid shows, counting from 1; 1 when its pager shows no page buttons, or it has no pager.
    /// </summary>
    public int Page => Element.QuerySelector(":scope > [data-part=pager] nav") is { } pages
        ? int.Parse(pages.GetAttribute("data-page")!, CultureInfo.InvariantCulture) : 1;

    /// <summary>The pager's summary of the rows shown, such as "1–10 of 42", or null when the grid has no pager.
    /// </summary>
    public string? RangeText =>
        Element.QuerySelector(":scope > [data-part=pager] > [data-part=summary]")?.TextContent.Trim();

    /// <summary>Goes to this page with the grid's pager, as <see cref="TbPaginationDriver.GoToPageAsync"/> does.
    /// </summary>
    public async Task GoToPageAsync(int number)
    {
        var pager = new TbPaginationDriver(() =>
            _find().Closest("[data-part=grid]")?.QuerySelector(":scope > [data-part=pager] nav")
            ?? throw new InvalidOperationException(
                "The grid shows no page buttons; it needs a PageSize and more than one page of rows."));
        await pager.GoToPageAsync(number);
    }

    /// <summary>Clicks the row this matches, as the browser reports a click on a plain cell away from the row's
    /// controls: the grid raises <c>OnRowClick</c> and, with <c>RowClickSelects</c>, selects it.</summary>
    public async Task ClickRowAsync(GridRowMatch row)
    {
        await ShowRowAsync(row);
        await RowOf(row).TriggerEventAsync("ontbrowclick", new RowClickEventArgs());
    }

    /// <summary>Clicks the Save changes button of a grid whose <c>EditMode</c> is <c>Batch</c>. Throws when the grid
    /// holds no changes or doesn't edit in batches; an edit still open doesn't count as a change until it ends.
    /// </summary>
    public async Task SaveChangesAsync() =>
        await BatchButton("save-changes").ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Clicks the Discard changes button of a grid whose <c>EditMode</c> is <c>Batch</c>. Throws when the grid
    /// holds no changes or doesn't edit in batches; an edit still open doesn't count as a change until it ends.
    /// </summary>
    public async Task DiscardChangesAsync() =>
        await BatchButton("discard-changes").ClickAsync(new MouseEventArgs { Detail = 1 });

    private IElement BatchButton(string part)
    {
        var button = _find().Closest("[data-part=grid]")?.QuerySelector($":scope > [data-part=batch-bar] [data-part={part}]")
            ?? throw new InvalidOperationException("The grid has no batch bar; set its EditMode to Batch.");
        return button.GetAttribute("aria-disabled") == "true"
            ? throw new InvalidOperationException("The grid holds no changes.") : button;
    }

    /// <summary>Opens the cell under <paramref name="column"/> in the row <paramref name="row"/> matches, as a
    /// double-click does, unless it's open already; runs <paramref name="fill"/> with the
    /// helpers scoped to the cell's field, which is named for its column, such as
    /// <c>cell =&gt; cell.NumberField("Length (km)").EnterAsync("12")</c>; then presses Enter in the field and returns
    /// once the grid has saved the edit, through <c>OnCellEdit</c> or, in a row or form edit, <c>OnRowEdit</c>, or
    /// shown why it can't. A grid that edits in batches keeps the edit as a change. Throws when the cell isn't
    /// editable.</summary>
    public async Task EditCellAsync(GridRowMatch row, string column, Func<TrailblazorMarkup, Task> fill) =>
        await EndCellEditAsync(row, column, fill, "Enter");

    /// <summary>Opens the cell under <paramref name="column"/> in the row <paramref name="row"/> matches, as
    /// <see cref="EditCellAsync"/> does, and runs <paramref name="fill"/>, but then presses
    /// Escape, so the edit closes and the cell keeps its value. In a row or form edit, Escape cancels the whole row's
    /// edit. Throws when the cell isn't editable.</summary>
    public async Task CancelCellEditAsync(GridRowMatch row, string column, Func<TrailblazorMarkup, Task> fill) =>
        await EndCellEditAsync(row, column, fill, "Escape");

    private async Task EndCellEditAsync(GridRowMatch row, string column, Func<TrailblazorMarkup, Task> fill, string key)
    {
        await ShowRowAsync(row);
        var cell = Cell(row, column);
        if (!cell.HasAttribute("data-editable"))
        {
            throw new InvalidOperationException(
                $"The \"{column}\" cell of the row with {row} can't be edited. Its column must be Editable, and the "
                    + "grid's RowEditable, if it has one, must return true for the row.");
        }

        var (rowKey, id) = (cell.ParentElement!.GetAttribute("data-key")!, cell.GetAttribute("data-column")!);
        if (Editor(rowKey, id) is null)
        {
            await cell.DoubleClickAsync(new MouseEventArgs { Detail = 2 });
        }

        var editor = Editor(rowKey, id) ?? throw new InvalidOperationException(
            $"The \"{column}\" cell of the row with {row} didn't open for editing.");
        await fill(new TrailblazorMarkup(selector => (Editor(rowKey, id) ?? editor).QuerySelectorAll(selector).ToList(),
            _scripts));
        // A choice from a select saves a cell's edit as it's made, which leaves nothing to press the key in.
        if (Editor(rowKey, id) is { } open)
        {
            await open.TriggerEventAsync("ontbeditkey", new GridEditKeyEventArgs { Key = key });
        }
    }

    // A cell's field is in its cell, or in a grid that edits in a form, in the form.
    private IElement? Editor(string rowKey, string column) =>
        KeyedRow(rowKey)?.QuerySelector($":scope > td[data-column=\"{column}\"] > [data-part=editor]")
        ?? InForm($"[data-part=form] > [data-column=\"{column}\"] > [data-part=editor]");

    private IElement? KeyedRow(string key) => _find().QuerySelectorAll(":scope > tbody > tr[data-part=row]")
        .FirstOrDefault(row => row.GetAttribute("data-key") == key);

    /// <summary>In a grid whose <c>EditMode</c> is <c>Row</c> or <c>Form</c>, opens the row <paramref name="row"/>
    /// matches for editing, as a double-click on its first editable cell does, unless it's open already. The edit it
    /// returns finds the row's fields, named for their columns, with <c>Tb()</c>, and saves or
    /// cancels the row. Throws when the row has no editable cell, or the grid edits cells one at a time; edit those
    /// with <see cref="EditCellAsync"/>.</summary>
    public async Task<TbGridRowEditDriver> EditRowAsync(GridRowMatch row)
    {
        await ShowRowAsync(row);
        var rowKey = RowOf(row).GetAttribute("data-key")!;
        var cell = KeyedRow(rowKey)!.QuerySelector(":scope > td[data-editable]")
            ?? throw new InvalidOperationException($"The row with {row} has no editable cell. At least one column "
                + "must be Editable, and the grid's RowEditable, if it has one, must return true for the row.");
        if (RowEdit(rowKey) is null && Form() is null)
        {
            await cell.DoubleClickAsync(new MouseEventArgs { Detail = 2 });
        }

        if (RowEdit(rowKey) is not null)
        {
            return new(() => KeyedRow(rowKey), () => RowEdit(rowKey)?.QuerySelector(":scope > [data-part=row-save]"),
                () => RowEdit(rowKey)?.QuerySelector(":scope > [data-part=row-cancel]"), _scripts);
        }

        if (Form() is not null)
        {
            return new(Form, () => InForm("[data-part=form-save]"), () => InForm("[data-part=form-cancel]"), _scripts);
        }

        var id = cell.GetAttribute("data-column")!;
        await (Editor(rowKey, id)?.TriggerEventAsync("ontbeditkey", new GridEditKeyEventArgs { Key = "Escape" })
            ?? Task.CompletedTask);
        throw new InvalidOperationException("The grid edits one cell at a time; edit it with EditCellAsync, or set "
            + "its EditMode to Row or Form.");
    }

    private IElement? RowEdit(string rowKey) =>
        KeyedRow(rowKey)?.QuerySelector(":scope > td > [data-part=row-actions]");

    private IElement? Form() => InForm("[data-part=form]");

    private IElement? InForm(string selector) =>
        _find().Closest("[data-part=grid]")?.QuerySelector($":scope > dialog {selector}");

    /// <summary>Opens the tree grid row this matches, with its button, so its child rows
    /// show. A row already open stays open.</summary>
    public async Task ExpandAsync(GridRowMatch row) => await SetExpandedAsync(row, true);

    /// <summary>Closes the tree grid row this matches, with its button, so its child rows
    /// hide. A row already closed stays closed.</summary>
    public async Task CollapseAsync(GridRowMatch row) => await SetExpandedAsync(row, false);

    /// <summary>Opens the group headed by the last of these names, such as <c>"Region: North ridge"</c>, with its
    /// button, so its rows show, and returns once a <c>DataProvider</c> that groups the rows has given them. Name the
    /// groups it sits in first, outermost first, when its heading shows under more than one. A group already open
    /// stays open.</summary>
    public async Task ExpandGroupAsync(params string[] path) => await SetGroupOpenAsync(path, true);

    /// <summary>Closes the group headed by the last of these names, such as <c>"Region: North ridge"</c>, with its
    /// button, so its rows hide. Name the groups it sits in first, outermost first, when its heading shows under more
    /// than one. A group already closed stays closed.</summary>
    public async Task CollapseGroupAsync(params string[] path) => await SetGroupOpenAsync(path, false);

    // A heading is found by its name and those of the headings above it, level by level.
    private Task SetGroupOpenAsync(string[] path, bool open)
    {
        List<IElement> toggles = [];
        List<string> above = [];
        foreach (var row in _find().QuerySelectorAll(":scope > tbody > tr[data-part=group]"))
        {
            var level = int.Parse(row.GetAttribute("data-level")!, CultureInfo.InvariantCulture);
            above.RemoveRange(Math.Min(level - 1, above.Count), above.Count - Math.Min(level - 1, above.Count));
            var toggle = row.QuerySelector("[data-part=group-toggle]")!;
            above.Add(toggle.QuerySelector(":scope > span:not([aria-hidden])") is { } name ? Choices.NameOf(name) : "");
            if (above.Count >= path.Length && above.Skip(above.Count - path.Length).SequenceEqual(path))
            {
                toggles.Add(toggle);
            }
        }

        var named = string.Join(" > ", path);
        var found = toggles.Count == 1 ? toggles[0] : throw new InvalidOperationException(toggles.Count == 0
            ? $"No group is headed \"{named}\"."
            : $"{toggles.Count} groups are headed \"{named}\"; name the groups it sits in first.");
        return found.GetAttribute("aria-expanded") == (open ? "true" : "false") ? Task.CompletedTask
            : found.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private async Task SetExpandedAsync(GridRowMatch row, bool expanded)
    {
        await ShowRowAsync(row);
        var found = RowOf(row);
        var toggle = found.QuerySelector("[data-part=tree-toggle]") ?? throw new InvalidOperationException(
            found.QuerySelector(DetailToggle) is null
                ? $"The row with {row} has no child rows to show; a tree grid's row needs children from its "
                    + "ChildrenSelector or LoadChildren."
                : $"The row with {row} has details rather than child rows; use ExpandDetailsAsync and "
                    + "CollapseDetailsAsync.");
        if (found.GetAttribute("aria-expanded") != (expanded ? "true" : "false"))
        {
            await toggle.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    private const string DetailToggle = ":scope > td > [data-part=detail-toggle]";

    /// <summary>Opens the details of the row this matches, with the row's button, as a user does. Details already open
    /// stay open. Throws for a grid without a <c>DetailTemplate</c>.</summary>
    public Task ExpandDetailsAsync(GridRowMatch row) => SetDetailsExpandedAsync(row, true);

    /// <summary>Closes the details of the row this matches, with the row's button. Details already closed stay closed.
    /// Throws for a grid without a <c>DetailTemplate</c>.</summary>
    public Task CollapseDetailsAsync(GridRowMatch row) => SetDetailsExpandedAsync(row, false);

    /// <summary>Whether the details of the row this matches are open. Throws for a grid without a <c>DetailTemplate</c>.
    /// </summary>
    public bool IsShowingDetails(GridRowMatch row) =>
        DetailToggleOf(row).GetAttribute("aria-expanded") == "true";

    /// <summary>The open details of the row this matches. To find components inside, pass them to
    /// <see cref="TrailblazorMarkup.Within"/>:
    /// <c>cut.Tb().Within(() =&gt; cut.Tb().Grid("Trails").Details("Cedar Flats")).Grid("Stages")</c>. Throws while
    /// they're closed; open them with <see cref="ExpandDetailsAsync"/>.</summary>
    public IElement Details(GridRowMatch row) =>
        DetailToggleOf(row).GetAttribute("aria-controls") is { } id
            ? _find().QuerySelector($":scope > tbody > tr[id='{id}'] > td")!
            : throw new InvalidOperationException($"The details of the row with {row} are closed; open them with "
                + "ExpandDetailsAsync.");

    private IElement DetailToggleOf(GridRowMatch row) => RowOf(row).QuerySelector(DetailToggle)
        ?? throw new InvalidOperationException("The grid's rows have no details; give it a DetailTemplate.");

    private async Task SetDetailsExpandedAsync(GridRowMatch row, bool expanded)
    {
        await ShowRowAsync(row);
        if (IsShowingDetails(row) != expanded)
        {
            await DetailToggleOf(row).ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Moves the row <paramref name="row"/> matches to <paramref name="index"/> among all the rows, on every
    /// page, through its handle's menu as a user would: Move to start or Move to end for the first or last place, else
    /// Move up or Move down a place at a time, so <c>CanMove</c> and <c>OnMove</c> see each step, and a step the app
    /// doesn't make ends the move. The row must be on the page shown, and the grid shows the page it lands on. Throws
    /// when the rows can't move, <paramref name="index"/> is past the last row, or the menu has a step turned off, as
    /// it is for a move <c>CanMove</c> refuses; the steps made before it are kept.</summary>
    public async Task MoveRowAsync(GridRowMatch row, int index)
    {
        await ShowRowAsync(row);
        await HandleMenu.MoveAsync(_scripts,
            () => MovableRow(row).Children.First(cell => cell.ClassList.Contains("tb-data-grid__handle"))
                .FirstElementChild!,
            () => int.Parse(MovableRow(row).GetAttribute("data-index")!, CultureInfo.InvariantCulture),
            int.Parse(_find().GetAttribute("data-count") ?? "0", CultureInfo.InvariantCulture), index, row.Name);
    }

    private IElement MovableRow(GridRowMatch match) => RowOf(match) is var row && row.HasAttribute("data-index") ? row
        : throw new InvalidOperationException("The grid's rows can't move: it needs an OnMove and in-memory Items, "
            + "and mustn't be sorted, filtered or grouped. A tree grid's rows move with OnTreeMove and the tree "
            + "helpers, such as DragRowIntoAsync and MoveRowInAsync.");

    /// <summary>Drags the row <paramref name="row"/> matches by its handle onto the top half of the row
    /// <paramref name="target"/> matches, to move it just before that row, reporting the drag and the drop as the
    /// grid's script would. In a tree grid it drops on the row's top edge, which goes before the row or where the
    /// grid's <c>TreeMovePositions</c> and <c>TreeRowMovePositions</c> send that edge. Both rows must be on the page
    /// shown, and the grid needs a name no other grid or sortable list shares, by which the drag reaches its script.
    /// </summary>
    public async Task DragRowBeforeAsync(GridRowMatch row, GridRowMatch target) =>
        await DragRowAsync(row, target, TreeMovePosition.Before);

    /// <summary>Drags the row <paramref name="row"/> matches by its handle onto the bottom half of the row
    /// <paramref name="target"/> matches, to move it just after that row, reporting the drag and the drop as the
    /// grid's script would. In a tree grid it drops on the row's bottom edge, which goes after the row, above the
    /// first child of an open row, or where the grid's <c>TreeMovePositions</c> and <c>TreeRowMovePositions</c> send
    /// that edge. Both rows must be on the page shown.</summary>
    public async Task DragRowAfterAsync(GridRowMatch row, GridRowMatch target) =>
        await DragRowAsync(row, target, TreeMovePosition.After);

    /// <summary>Drags the tree grid row <paramref name="row"/> matches by its handle onto the middle of the row
    /// <paramref name="target"/> matches, to move it into that row, or where the grid's <c>TreeMovePositions</c> and
    /// <c>TreeRowMovePositions</c> send the middle, reporting the drag and the drop as the grid's script would. Both
    /// rows must be showing. Throws for a grid that isn't a tree grid with an <c>OnTreeMove</c>.</summary>
    public async Task DragRowIntoAsync(GridRowMatch row, GridRowMatch target) =>
        await DragRowAsync(row, target, TreeMovePosition.Inside);

    /// <summary>Moves the tree grid row <paramref name="row"/> matches up past its neighbor, choosing Move up from its
    /// handle's menu as a user would. Throws when the rows can't move, or the menu doesn't offer the move or has it
    /// turned off.</summary>
    public Task MoveRowUpAsync(GridRowMatch row) => MoveTreeRowAsync(row, "up");

    /// <summary>Moves the tree grid row <paramref name="row"/> matches down past its neighbor, from its handle's menu,
    /// as <see cref="MoveRowUpAsync"/> does.</summary>
    public Task MoveRowDownAsync(GridRowMatch row) => MoveTreeRowAsync(row, "down");

    /// <summary>Moves the tree grid row <paramref name="row"/> matches into the row above it, from its handle's menu,
    /// as <see cref="MoveRowUpAsync"/> does.</summary>
    public Task MoveRowInAsync(GridRowMatch row) => MoveTreeRowAsync(row, "in");

    /// <summary>Moves the tree grid row <paramref name="row"/> matches out of its parent, from its handle's menu, as
    /// <see cref="MoveRowUpAsync"/> does.</summary>
    public Task MoveRowOutAsync(GridRowMatch row) => MoveTreeRowAsync(row, "out");

    /// <summary>Moves the row <paramref name="row"/> matches to the end of the list labeled <paramref name="list"/> in
    /// the grid's <c>MoveGroup</c>, a sortable list, another grid or a tree view, through the row's handle's menu as a
    /// user would. The row must be on the page shown. Throws when the rows can't move or no other list in the group has
    /// that label.</summary>
    public async Task MoveRowToListAsync(GridRowMatch row, string list)
    {
        await ShowRowAsync(row);
        var trigger = await TbMenuDriver.DrawnAsync(() => HandleMenu.TriggerOf(HandleOf(MovableRow(row)), row.Name));
        var menu = trigger.ParentElement!;
        var choice = menu.QuerySelectorAll("[role=menuitem][data-list]")
            .FirstOrDefault(choice => Choices.Collapse(choice.GetAttribute("data-list")) == list)
            ?? throw new InvalidOperationException($"The row with {row} can't move to \"{list}\": no other list in the "
                + "grid's group has that label.");
        await TbMenuDriver.ClickAsync(trigger, choice);
    }

    /// <summary>Drags the row <paramref name="row"/> matches by its handle into the list labeled
    /// <paramref name="list"/> in the grid's <c>MoveGroup</c>, a sortable list, another grid or a tree view, onto the
    /// first half of the item <paramref name="before"/> (in a grid, the row with a cell that reads it; in a tree view,
    /// onto the top edge of the row with that text) to land just before it, or past that list's last item when
    /// <paramref name="before"/> is null, reporting the drag and the drop as the grid's script would. The row must be
    /// on the page shown. Throws when this grid's rows or the other list can't take part in the move, when no other
    /// list in the group has that label, or when the item <paramref name="before"/> isn't there.</summary>
    public async Task DragRowToListAsync(GridRowMatch row, string list, string? before = null)
    {
        await ShowRowAsync(row);
        var source = MovableRow(row);
        HandleMenu.TriggerOf(HandleOf(source), row.Name);
        await GroupLists.DragAsync(_scripts, _findAll, source.ParentElement!, source, row.Name, list, before);
    }

    // The menu's items are found by their data-move, whatever the app's labels call them. The menu opens first, as it
    // does for a user, so the moves CanTreeMove refuses turn off. Without a script to close it after an earlier choice,
    // it closes before it opens again.
    private async Task MoveTreeRowAsync(GridRowMatch row, string step)
    {
        await ShowRowAsync(row);
        await TbMenuDriver.ToggleAsync(_scripts, FindTrigger, false);
        await TbMenuDriver.ToggleAsync(_scripts, FindTrigger, true);
        var menu = HandleOf(TreeMovableRow(row));
        var trigger = HandleMenu.Trigger(menu);
        var choice = menu.QuerySelectorAll("[role=menuitem]").FirstOrDefault(item => item.GetAttribute("data-move")
            == step) ?? throw new InvalidOperationException($"The handle of the row with {row} doesn't offer that "
                + "move, which the grid's TreeMovePositions doesn't allow.");
        await TbMenuDriver.ClickAsync(trigger, choice);

        IElement FindTrigger() => HandleMenu.TriggerOf(HandleOf(TreeMovableRow(row)), row.Name);
    }

    // The places a tree grid with an OnTreeMove lets its rows move to, or null for any other grid.
    private string? TreePlaces() =>
        _find().QuerySelector(":scope > tbody[data-move-positions]")?.GetAttribute("data-move-positions");

    private IElement TreeMovableRow(GridRowMatch match) =>
        TreePlaces() is not null && RowOf(match) is var row
            && row.QuerySelector(":scope > td > [data-part=handle]") is not null ? row
            : throw new InvalidOperationException("The tree grid's rows can't move: it needs an OnTreeMove and a "
                + "ChildrenSelector, and mustn't be sorted.");

    private static IElement HandleOf(IElement row) =>
        row.Children.First(cell => cell.ClassList.Contains("tb-data-grid__handle")).FirstElementChild!;

    private async Task DragRowAsync(GridRowMatch row, GridRowMatch target, TreeMovePosition gesture)
    {
        await ShowRowAsync(row);
        // A row that doesn't exist throws its own error here, before the walk to the target.
        _ = RowOf(row);
        await ShowRowAsync(target);
        if (Matching(row).Count == 0)
        {
            throw new InvalidOperationException($"The grid can't draw the rows with {row} and {target} together, so "
                + "one can't be dragged onto the other.");
        }

        var name = _find().GetAttribute("aria-label");
        if (gesture == TreeMovePosition.Inside || TreePlaces() is not null)
        {
            var (moving, under) = (TreeMovableRow(row), RowOf(target));
            HandleMenu.TriggerOf(HandleOf(moving), row.Name);
            if (under != moving && TreeDrops.Place([.. _find().QuerySelectorAll(OwnRows)], under, gesture,
                TreePlaces()) is { } drop && drop.Row != moving)
            {
                await Drag.DropInTreeAsync(_scripts, name, moving, drop.Row, drop.Position);
            }

            return;
        }

        var (source, onto) = (MovableRow(row), MovableRow(target));
        HandleMenu.TriggerOf(HandleOf(source), row.Name);
        await Drag.DropAsync(_scripts, name, source, onto, gesture == TreeMovePosition.Before);
    }


    /// <summary>Selects the row this matches, with its checkbox or radio button, unless it is selected already. Throws
    /// when <c>RowSelectable</c> returns false for the row.</summary>
    public async Task SelectAsync(GridRowMatch row)
    {
        await ShowRowAsync(row);
        var found = RowOf(row);
        var box = found.QuerySelector("[data-part=select] input")
            ?? throw new InvalidOperationException("The grid's rows can't be selected; set its SelectionMode.");
        if (!found.HasAttribute("data-selected"))
        {
            ThrowIfFixed(box, row);
            await box.ChangeAsync(new ChangeEventArgs());
        }
    }

    private static void ThrowIfFixed(IElement box, GridRowMatch row)
    {
        if (box.HasAttribute("disabled"))
        {
            throw new InvalidOperationException($"The row with {row} can't be selected or unselected: the grid's "
                + "RowSelectable returns false for it.");
        }
    }

    /// <summary>Unselects the row this matches, with its checkbox, if it's selected. Throws when
    /// <c>RowSelectable</c> returns false for the row.</summary>
    public async Task UnselectAsync(GridRowMatch row)
    {
        await ShowRowAsync(row);
        var found = RowOf(row);
        var box = found.QuerySelector("[data-part=select] input[type=checkbox]")
            ?? throw new InvalidOperationException("The grid's rows can't be unselected; set its SelectionMode to "
                + "Multiple.");
        if (found.HasAttribute("data-selected"))
        {
            ThrowIfFixed(box, row);
            await box.ChangeAsync(new ChangeEventArgs());
        }
    }

    /// <summary>Checks the header's checkbox, unless it's checked already, as a user does: it selects every row on the
    /// page, or every row that matches when the grid binds <c>AllMatching</c> or sets <c>SelectAllPages</c>. Throws
    /// when no row can be selected, or when the grid has no such checkbox, which takes <c>SelectionMode.Multiple</c>
    /// and, with a <c>DataProvider</c> and <c>Virtualize</c>, <c>AllMatching</c>.</summary>
    public async Task SelectAllAsync()
    {
        var box = _find().QuerySelector(":scope > thead [data-part=select-all]")
            ?? throw new InvalidOperationException("The grid has no checkbox that selects every row; set its "
                + "SelectionMode to Multiple, and with a DataProvider and Virtualize, bind AllMatching.");
        if (box.HasAttribute("disabled"))
        {
            throw new InvalidOperationException("The header's checkbox is disabled: the grid shows no rows, or "
                + "RowSelectable returns false for all of them.");
        }

        if (!box.HasAttribute("checked"))
        {
            await box.ChangeAsync(new ChangeEventArgs { Value = true });
        }
    }

    /// <summary>Filters the column with this title by this text. In the filter row, it types the text and commits it,
    /// as pressing Enter does, so a text filter applies without waiting for typing to pause; in a filter menu, it types
    /// the text as the value and applies the menu. For a text or number filter; choose a row's choice filter with
    /// <c>cut.Tb().Select("Filter Status")</c>, a list filter's choices with <see cref="FilterChoicesAsync"/>, or a
    /// date column's range with <see cref="FilterDatesAsync"/>.</summary>
    public async Task FilterAsync(string column, string text)
    {
        if (Menu(column) is not null)
        {
            await RemoveSecondConditionAsync(column);
            await EnterAsync(ValueInput(column) ?? throw new InvalidOperationException(
                $"The \"{column}\" column's filter takes no typed value."), text);
            await ApplyAsync(column);
            return;
        }

        var input = FilterCell(column).QuerySelector("input")
            ?? throw new InvalidOperationException($"The \"{column}\" column has no filter; make it Filterable.");
        if (input.Matches("input[type=number], input[role=spinbutton]"))
        {
            await new TbNumberFieldDriver(() => input).EnterAsync(text);
            return;
        }

        // Send the text as an input and then as a change, the way typing and then pressing Enter would.
        await input.InputAsync(new ChangeEventArgs { Value = text });
        await input.ChangeAsync(new ChangeEventArgs { Value = text });
    }

    /// <summary>In the filter menu of the column with this title, chooses the condition with this name, such as
    /// "At least", types the text as the value, unless the condition takes none, and applies the menu. A second
    /// condition the menu holds is removed first.</summary>
    public async Task FilterAsync(string column, string condition, string text)
    {
        RequireConditions(column);
        await RemoveSecondConditionAsync(column);
        await SetConditionAsync(column, 0, condition, text);
        await ApplyAsync(column);
    }

    /// <summary>In the filter menu of the column with this title, chooses the range condition with this name, such as
    /// "Between", types the range's start and end, and applies the menu. A second condition the menu holds is removed
    /// first.</summary>
    public async Task FilterAsync(string column, string condition, string from, string to)
    {
        RequireConditions(column);
        await RemoveSecondConditionAsync(column);
        await SetConditionAsync(column, 0, condition, from);
        await EnterAsync(Condition(column, 0).QuerySelectorAll(ValueSelector).ElementAtOrDefault(1)
            ?? throw new InvalidOperationException($"The \"{condition}\" condition takes no range."), to);
        await ApplyAsync(column);
    }

    /// <summary>In the filter menu of the column with this title, sets two conditions, each named as the menu shows
    /// it and with its value unless it takes none, joins them by And or Or, and applies the menu.</summary>
    public async Task FilterAsync(string column, string condition, string text, FilterJoin join,
        string secondCondition, string secondText)
    {
        RequireConditions(column);
        if (Menu(column)!.QuerySelector("[data-part=filter-add-condition]") is { } add)
        {
            await add.ClickAsync(new MouseEventArgs { Detail = 1 });
        }

        await SetConditionAsync(column, 0, condition, text);
        await Menu(column)!.QuerySelectorAll("[data-part=filter-join] input[type=radio]")[join == FilterJoin.Or ? 1 : 0]
            .ChangeAsync(new ChangeEventArgs());
        await SetConditionAsync(column, 1, secondCondition, secondText);
        await ApplyAsync(column);
    }

    private async Task RemoveSecondConditionAsync(string column)
    {
        if (Menu(column)!.QuerySelector("[data-part=filter-remove-condition]") is { } remove)
        {
            await remove.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    private void RequireConditions(string column)
    {
        var menu = Menu(column) ?? throw new InvalidOperationException(
            $"The \"{column}\" column has no filter menu; set the grid's FilterMode to Menu.");
        if (menu.QuerySelector("[role=combobox]") is null)
        {
            throw new InvalidOperationException($"The \"{column}\" column's filter has no conditions; use "
                + "FilterAsync(column, text) or FilterChoicesAsync.");
        }
    }

    // Found on each use: choosing a condition renders the menu again, without a value field if it takes none.
    private async Task SetConditionAsync(string column, int index, string condition, string text)
    {
        await new TbSelectDriver(() => Condition(column, index).QuerySelector("[role=combobox]")!, _findAll, _scripts)
            .ChooseAsync(condition);
        if (Condition(column, index).QuerySelector(ValueSelector) is { } input)
        {
            await EnterAsync(input, text);
        }
    }

    private IElement Condition(string column, int index) =>
        Menu(column)!.QuerySelectorAll("[data-part=filter-condition]")[index];

    /// <summary>Leaves exactly these choices picked in the list filter of the column with this title, naming each as
    /// the filter shows it; pass none to clear the filter. Works with the filter row's multiple select and with a
    /// filter menu's checkboxes, such as a date column's Blank, and then applies the menu. A date column's range stays
    /// as it is, unless the choices include Not blank, which clears it.</summary>
    public async Task FilterChoicesAsync(string column, params string[] choices)
    {
        if (Menu(column) is null)
        {
            var cell = FilterCell(column);
            if (!IsList(cell))
            {
                throw NotAList(column);
            }

            if (cell.QuerySelector("[data-part=clear]") is { } clear)
            {
                await clear.ClickAsync(new MouseEventArgs { Detail = 1 });
            }

            if (choices.Length > 0)
            {
                await new TbSelectDriver(() => FilterCell(column).QuerySelector("[role=combobox]")!, _findAll, _scripts)
                    .ChooseAsync(choices);
            }

            return;
        }

        var names = Menu(column)!.QuerySelectorAll("input[type=checkbox]")
            .Select(box => Choices.NameOf(box.Closest("label")!)).ToList();
        if (names.Count == 0)
        {
            throw new InvalidOperationException(
                $"The \"{column}\" column's filter isn't a list; give the column FilterChoices.");
        }

        if (choices.FirstOrDefault(choice => !names.Contains(choice)) is { } missing)
        {
            throw new InvalidOperationException($"The \"{column}\" column's filter has no choice \"{missing}\".");
        }

        foreach (var name in names)
        {
            // Each change renders the menu again, so the box is found afresh.
            var box = Menu(column)!.QuerySelectorAll("input[type=checkbox]")
                .Single(other => Choices.NameOf(other.Closest("label")!) == name);
            if (box.HasAttribute("checked") != choices.Contains(name))
            {
                await box.ChangeAsync(new ChangeEventArgs { Value = choices.Contains(name) });
            }
        }

        await ApplyAsync(column);
    }

    /// <summary>Filters the date column with this title to the dates from <paramref name="from"/> to
    /// <paramref name="to"/>, both included; null leaves that end open, and two nulls clear the range. In the filter
    /// row it types the dates, and in a filter menu it applies the menu too. A checked Blank stays, and a checked Not
    /// blank gives way to the range.</summary>
    public async Task FilterDatesAsync(string column, DateOnly? from, DateOnly? to)
    {
        // Each date typed renders the filter again, so the range is found afresh.
        IElement? Range() => (Menu(column) ?? FilterCell(column)).QuerySelector(".tb-date-range__boxes");
        if (Range() is null)
        {
            throw new InvalidOperationException($"The \"{column}\" column has no date range filter. Make a date column "
                + "Filterable; for another kind of column, use FilterAsync or FilterChoicesAsync.");
        }

        await new TbDateRangePickerDriver(() => Range()!, _scripts).ChooseAsync(from, to);
        if (Menu(column) is not null)
        {
            await ApplyAsync(column);
        }
    }

    private const string ValueSelector =
        "[data-part=input]:not([role=combobox]):not([type=checkbox]):not([type=radio])";

    /// <summary>The columns' titles, in the order they show.</summary>
    public IReadOnlyList<string> Columns => _find().QuerySelectorAll(":scope > thead > tr > th[data-title]")
        .Select(header => header.GetAttribute("data-title")!).ToList();

    /// <summary>The text of the totals row's cell under the column with this title, such as <c>"Sum 42.1"</c>, or
    /// null when the column shows no total.</summary>
    public string? Total(string column)
    {
        var key = Header(column).GetAttribute("data-column");
        return TotalText(_find().QuerySelector($":scope > tfoot > [data-part=totals] > td[data-column=\"{key}\"]"));
    }

    /// <summary>The text of each open group's totals cell under the column with this title, in the order the groups
    /// show, with null for a group that shows no total there. The grid shows these rows with <c>GroupTotals</c>.
    /// </summary>
    public IReadOnlyList<string?> GroupTotals(string column)
    {
        var key = Header(column).GetAttribute("data-column");
        return [.. _find().QuerySelectorAll(
            $":scope > tbody > [data-part=group-totals] > td[data-column=\"{key}\"]").Select(TotalText)];
    }

    // The row's name for screen readers isn't part of the total.
    private static string? TotalText(IElement? cell)
    {
        var shown = (IElement?)cell?.Clone();
        shown?.QuerySelector("[data-part=totals-name]")?.Remove();
        var text = shown?.TextContent;
        return string.IsNullOrWhiteSpace(text) ? null
            : string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Resizes the column with this title to this many pixels, as the grid's script reports a drag of its
    /// header's edge. bUnit has no layout, so the other columns keep only the widths the grid already gave them, and
    /// the column's <c>MinWidth</c>, which the browser measures, doesn't apply.</summary>
    public async Task ResizeColumnAsync(string column, double width)
    {
        var header = ResizableHeader(column);
        var widths = KeptWidths();
        widths[header.GetAttribute("data-column")!] = width;
        await _find().TriggerEventAsync("ontbcolumnwidths", new ColumnWidthsEventArgs { Widths = widths });
    }

    /// <summary>Resizes the column with this title as the keys do: Alt+R on its header, Right this many times, or Left
    /// as many for a negative number, then Enter. Each step is 16 pixels. bUnit has no layout, so the columns start
    /// from the widths the grid already gave them, or 0, and the column's <c>MinWidth</c>, which the browser measures,
    /// doesn't apply.</summary>
    public async Task ResizeColumnWithKeysAsync(string column, int steps)
    {
        var key = ResizableHeader(column).GetAttribute("data-column")!;
        var widths = KeptWidths();
        widths.TryAdd(key, 0);
        await _find().TriggerEventAsync("ontbcolumnkeyresize",
            new ColumnKeyResizeEventArgs { Column = key, Action = "start", Widths = widths });
        for (var step = 0; step < Math.Abs(steps); step++)
        {
            await _find().TriggerEventAsync("ontbcolumnkeyresize",
                new ColumnKeyResizeEventArgs { Column = key, Action = steps > 0 ? "right" : "left" });
        }

        await _find().TriggerEventAsync("ontbcolumnkeyresize",
            new ColumnKeyResizeEventArgs { Column = key, Action = "keep" });
    }

    private IElement ResizableHeader(string column)
    {
        var header = Header(column);
        return header.QuerySelector("[data-part=resize]") is not null ? header
            : throw new InvalidOperationException($"The \"{column}\" column can't be resized; set the grid's "
                + "ResizableColumns and leave the column's Resizable on.");
    }

    private Dictionary<string, double> KeptWidths() => _find()
        .QuerySelectorAll(":scope > thead > tr > th[data-width]")
        .ToDictionary(other => other.GetAttribute("data-column")!,
            other => double.Parse(other.GetAttribute("data-width")!, CultureInfo.InvariantCulture));

    private IElement Header(string column) => _find().QuerySelectorAll(":scope > thead > tr > th")
        .FirstOrDefault(header => header.GetAttribute("data-title") == column)
        ?? throw new InvalidOperationException($"No column is titled \"{column}\".");

    private IElement? Menu(string column) => Header(column).QuerySelector("[data-part=filter-menu]");

    private IElement FilterCell(string column) =>
        _find().QuerySelector(
            $":scope > thead [data-part=filter][data-column=\"{Header(column).GetAttribute("data-column")}\"]")
        ?? throw new InvalidOperationException($"The \"{column}\" column has no filter; make it Filterable.");

    // The first condition's value, or the only value a menu without conditions has.
    private IElement? ValueInput(string column) =>
        Menu(column)!.QuerySelector($"[data-part=filter-condition] {ValueSelector}")
        ?? Menu(column)!.QuerySelector(ValueSelector);

    // A row's list filter is a multiple select; an enum's or a bool's is a select of one.
    private static bool IsList(IElement cell) =>
        cell.QuerySelector("[role=combobox]")?.GetAttribute("aria-controls") is { } list
        && cell.QuerySelector($"[id='{list}'][aria-multiselectable=true]") is not null;

    private static InvalidOperationException NotAList(string column) => new($"The \"{column}\" column's filter "
        + "isn't a list; give the column FilterChoices, or set the grid's FilterMode to Menu for an enum or bool.");

    private Task ApplyAsync(string column) => (Menu(column)!.QuerySelector("[data-part=filter-apply]")
        ?? throw new InvalidOperationException(
            $"The \"{column}\" column's filter is a template; use the controls it draws."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });

    // A text field that updates as the user types takes input; the rest commit on change.
    private static Task EnterAsync(IElement input, string text) =>
        input.Matches("input[type=number], input[role=spinbutton]")
            ? new TbNumberFieldDriver(() => input).EnterAsync(text)
            : input.HasAttribute("blazor:oninput") ? input.InputAsync(new ChangeEventArgs { Value = text })
            : input.ChangeAsync(new ChangeEventArgs { Value = text });
}
