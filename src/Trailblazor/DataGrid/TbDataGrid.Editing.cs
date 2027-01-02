using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;

namespace Trailblazor;

public partial class TbDataGrid<TItem>
{
    private GridEdit? _edit;
    // The key of the row the user is adding, which no item's key equals.
    private static readonly object NewRowKey = new();
    private TbButton? _addButton;
    private int _editVersion;
    // A batch grid's changes by row key and column, in the order first made, then why the app last turned them down,
    // and the save in flight with the cells it sent.
    private readonly OrderedDictionary<(object Key, string Column), GridCellEdit<TItem>> _changes = [];
    // The rows a batch grid holds as deleted until the changes are saved, by key, in the order they were deleted.
    private readonly OrderedDictionary<object, TItem> _deleted = [];
    // The rows the user added to a batch grid, each under a key of its own, in the order they were added.
    private readonly OrderedDictionary<object, TItem> _added = [];
    private string? _batchError;
    private Task? _batchSave;
    private HashSet<(object Key, string Column)> _sending = [];
    private HashSet<object> _sendingAdded = [];
    // Counts each finished try at saving an edit, whether it was taken or refused, once the app's handler has run, and
    // each cancel, so a test can wait.
    private int _editsEnded;
    // Canceled when the changes are discarded, so .NET 11's async annotations stop checking pasted, filled and added
    // cells.
    private CancellationTokenSource _changeChecks = new();
    // Held while those annotations check a paste or a fill, so the next one and a save of the changes wait their turn.
    private readonly SemaphoreSlim _cellsCheck = new(1, 1);

    // For each paste or fill still waiting, the cells edited since.
    private readonly List<HashSet<(object Key, string Column)>> _editedMeanwhile = [];
    // The saves still running, which the grid shows as data-saving, so a test's helpers leave the rows to it until then.
    private int _saving;

    /// <summary>Starts an edit in this item's row from code, such as an app's own Edit button, as a double-click on one
    /// of its cells does. <paramref name="columnId"/> names the cell to start in by its column's <c>Id</c> or field
    /// path, and without one the first editable column is used. An edit already open is saved first, and stays open
    /// when it can't be. An item the grid isn't showing, such as one filtered out, isn't edited, and neither is one
    /// <see cref="RowEditable"/> returns false for.</summary>
    /// <exception cref="ArgumentException">No shown, editable column has this id.</exception>
    /// <exception cref="InvalidOperationException">No shown column is editable.</exception>
    public async Task StartEditAsync(TItem item, string? columnId = null)
    {
        var editable = _shownColumns.Where(CanEdit).ToList();
        if (editable.Count == 0)
        {
            throw new InvalidOperationException("The grid shows no editable column.");
        }

        var column = columnId is null ? editable[0] : editable.FirstOrDefault(shown => shown.Key == columnId)
            ?? throw new ArgumentException($"No shown, editable column has the id \"{columnId}\".", nameof(columnId));
        await StartEditAsync(KeyOf(item), column);
        StateHasChanged();
    }

    // An edit already open is saved before another starts, and stays open when it can't be. In row mode an edit covers
    // every editable cell of the row, starting in the one asked for.
    private async Task StartEditAsync(object key, TbColumnBase<TItem> column)
    {
        if (IsDeleted(key))
        {
            return;
        }

        if (_edit is { } open && (Equals(open.Key, key) && (EditsRows || open.Start == column)
                || !await SaveEditAsync(refocus: false)))
        {
            return;
        }

        // The save just made may have replaced the row's item, or filtered or sorted the row out of view.
        var at = _rows.FindIndex(row => Equals(KeyOf(row), key));
        if (at < 0 && !_added.ContainsKey(key))
        {
            return;
        }

        if (at >= 0 && !CanEditRow(_rows[at]))
        {
            return;
        }

        var item = at >= 0 ? _rows[at] : _added[key];
        var columns = EditsRows ? _shownColumns.Where(CanEdit) : [column];
        _edit = new(item, key, column, [.. columns.Select(editable =>
            new CellEdit(editable, ValueToEdit(key, item, editable)))]);
        _editVersion++;
    }

    private object? ValueToEdit(object key, TItem item, TbColumnBase<TItem> column) =>
        ChangeOf(key, column) is { } change ? change.Value : column.ValueOf(item);

    // A new row opens at the top, editing every cell with an editor, once an edit already open is saved.
    private async Task AddRowAsync()
    {
        if (!await SaveEditAsync(refocus: false))
        {
            return;
        }

        var item = NewItem!();
        var columns = _shownColumns.Where(column => column.Editor != ColumnEditor.None).ToList();
        // A batch grid keeps the new row as a change, and its first cell opens for editing.
        if (EditMode == GridEditMode.Batch)
        {
            var key = new object();
            _added[key] = item;
            _rowVersion++;
            Telemetry.Used(TelemetryName, "add");
            await StartEditAsync(key, columns[0]);
            return;
        }

        _edit = new(item, NewRowKey, columns[0], [.. columns.Select(column => new CellEdit(column,
            column.ValueOf(item)))]);
        _editVersion++;
    }

    // A select takes Enter to open its list, so choosing from it saves a cell's edit; a row's edit is saved whole.
    private Task ChooseAsync(CellEdit cell, string? choice)
    {
        cell.Value = choice;
        return !EditsRows ? SaveEditAsync(refocus: true) : Task.CompletedTask;
    }

    // A key the field used, such as Enter opening a select's list or Escape closing it, leaves the edit open.
    private async Task OnEditKeyAsync(GridEditKeyEventArgs args)
    {
        if (args.Handled)
        {
            return;
        }

        if (args is { Key: "Enter", IsComposing: false })
        {
            await SaveEditAsync(refocus: true);
        }
        else if (args is { Key: "Escape", IsComposing: false })
        {
            await CancelEditAsync();
        }
    }

    // Enter on a row's Save or Cancel button clicks it, so only Escape is handled here.
    private Task OnRowActionKeyAsync(GridEditKeyEventArgs args) =>
        args is { Key: "Escape", Handled: false } ? CancelEditAsync() : Task.CompletedTask;

    // A field removed as the next edit opens reports focus leaving too, and that mustn't save the new edit.
    private Func<FieldFocusEventArgs, Task> LeftHandler(GridEdit edit) => args => OnEditLeftAsync(edit, args);

    private static Func<FieldFocusEventArgs, Task> FocusHandler(GridEdit edit, CellEdit cell) => _ =>
    {
        edit.Focused = cell.Column;
        return Task.CompletedTask;
    };

    // A new row left untouched is dropped, so a click elsewhere doesn't add a row the user never filled in. One the
    // user has already pressed Save on is saved.
    private async Task OnEditLeftAsync(GridEdit edit, FieldFocusEventArgs args)
    {
        if (args.CrossesEdit && _edit == edit && IsNew(edit.Key) && edit.Untouched
            && edit.Saving is not { IsCompleted: false })
        {
            EndEdit();
        }
        else if (args.CrossesEdit && _edit == edit)
        {
            await SaveEditAsync(refocus: false);
        }
    }

    // A value that fails a check keeps the edit open, showing why; one that passes goes to the app, or onto the item,
    // and the rows are shown again, sorted and filtered with it. The edit stays open until the app has taken it, so a
    // handler that sets an error loses nothing typed. A save already on its way, such as to a server, is waited for
    // rather than started again.
    private Task<bool> SaveEditAsync(bool refocus)
    {
        if (_edit is not { } edit)
        {
            return Task.FromResult(true);
        }

        edit.MovesFocus = refocus;
        foreach (var cell in edit.Cells)
        {
            cell.Submitted = cell.Value;
        }

        if (edit.Saving is { IsCompleted: false } saving)
        {
            return saving;
        }

        return edit.Saving = EndedAsync(SaveAsync(edit));
    }

    private async Task<bool> EndedAsync(Task<bool> save)
    {
        _saving++;
        try
        {
            return await save;
        }
        finally
        {
            _saving--;
            _editsEnded++;
            StateHasChanged();
        }
    }

    // A row is saved only when every one of its cells passes its checks. One the user only looked at just closes.
    private async Task<bool> SaveAsync(GridEdit edit)
    {
        edit.Error = null;
        if (edit.Untouched && !IsNew(edit.Key) && !IsAdded(edit.Key))
        {
            EndEdit();
            if (edit.MovesFocus)
            {
                await FocusCellAsync(edit);
            }

            return true;
        }

        if (await CheckAsync(edit) is not { } values)
        {
            return false;
        }

        if (edit.Cells.FirstOrDefault(cell => cell.Error is not null) is { } wrong)
        {
            RenderEdit();
            if (EditsRows)
            {
                await FocusErrorAsync(edit, wrong);
            }

            return false;
        }

        if (EditMode == GridEditMode.Batch)
        {
            KeepChanges(edit, values);
            Telemetry.Used(TelemetryName, "edit");
            if (edit.MovesFocus)
            {
                await FocusCellAsync(edit);
            }

            return true;
        }

        if (await RejectionOfAsync(edit, values) is { } rejected)
        {
            if (EditsRows)
            {
                edit.Error = rejected;
                Announcer.Assertive(rejected);
            }
            else
            {
                edit.StartCell.Error = rejected;
            }

            RenderEdit();
            return false;
        }

        var adding = IsNew(edit.Key);
        if (!HasEditHandler && !adding)
        {
            foreach (var (cell, value) in values)
            {
                cell.Column.SetValue(edit.Item, value);
            }
        }

        // The user may have canceled this edit while it was being saved, and opened another.
        if (_edit == edit)
        {
            EndEdit();
        }

        Telemetry.Used(TelemetryName, adding ? "add" : "edit");
        var refresh = RefreshAsync();
        if (!refresh.IsCompleted)
        {
            // The cell takes focus now rather than once the rows have loaded, so a move the user makes meanwhile stays.
            StateHasChanged();
            if (_handle is not null && !_disposed && edit.MovesFocus)
            {
                edit.ActionsAtEnd = await _handle.InvokeAsync<int>("userActions");
            }
        }

        await refresh;
        if (adding)
        {
            // An app that adds the row to a new list passes it with its next render, which a removed grid never gets.
            if (!_disposed)
            {
                await NextRenderAsync();
            }

            Announcer.Polite(IsFilteredOut(edit.Item)
                ? Text(Labels.RowAddedHidden, TbStrings.DataGridRowAddedHidden)
                : Text(Labels.RowAdded, TbStrings.DataGridRowAdded));
        }

        if (edit.MovesFocus)
        {
            await FocusCellAsync(edit);
        }

        return true;
    }

    // A batch grid keeps each checked value as a change, over a paste or fill still waiting.
    private void KeepChanges(GridEdit edit, Dictionary<CellEdit, object?> values)
    {
        foreach (var edited in _editedMeanwhile)
        {
            edited.UnionWith(edit.Cells.Where(cell => !cell.Untouched).Select(cell => (edit.Key, cell.Column.Key)));
        }

        var item = _rows.FirstOrDefault(row => Equals(KeyOf(row), edit.Key)) ?? edit.Item;
        KeepStep(values.Select(pair => (edit.Key, item, pair.Key.Column, pair.Value)));
        EndEdit();
        _rowVersion++;
    }

    // A value edited back to the item's own drops the change, unless the cell is still being saved, since the save is
    // about to change the item.
    private void KeepChange(object rowKey, TItem item, TbColumnBase<TItem> column, object? value)
    {
        var key = (rowKey, column.Key);
        if (Equals(value, column.ValueOf(item)) && !_sending.Contains(key))
        {
            _changes.Remove(key);
        }
        else
        {
            _changes[key] = new(item, column.Key, value);
        }
    }

    private GridCellEdit<TItem>? ChangeOf(object key, TbColumnBase<TItem> column) =>
        _changes.GetValueOrDefault((key, column.Key));

    /// <summary>Saves the changes of a grid whose <see cref="EditMode"/> is <see cref="GridEditMode.Batch"/>, as its
    /// Save changes button does: an edit still open is saved into them first, then <see cref="OnBatchSave"/> gets them
    /// all (without a handler, each value is set on its item), and the rows are shown again. If that edit fails its
    /// check, nothing is saved. A handler that sets <see cref="GridBatchEdit{TItem}.Error"/> keeps the changes and
    /// shows why. A save already on its way is waited for rather than started again.</summary>
    public Task SaveChangesAsync() => _batchSave is { IsCompleted: false } saving ? saving : _batchSave = SaveBatchAsync();

    private Task SaveBatchAsync() => AnsweredAsync(SaveBatchCoreAsync);

    private async Task SaveBatchCoreAsync()
    {
        if (!await SaveEditAsync(refocus: false))
        {
            return;
        }

        await _cellsCheck.WaitAsync();
        _cellsCheck.Release();
        if (!HasChanges)
        {
            return;
        }

        var sent = _changes.Where(pair => !IsDeleted(pair.Key.Key)).ToList();
        var deleted = _deleted.ToList();
        var added = _added.ToList();
        var batch = new GridBatchEdit<TItem>([.. sent.Select(pair => pair.Value)])
        {
            Deleted = [.. deleted.Select(pair => pair.Value)],
            Added = [.. added.Select(pair => pair.Value)],
        };
        _sending = [.. sent.Select(pair => pair.Key)];
        _sendingAdded = [.. added.Select(pair => pair.Key)];
        var savedSteps = _history.DoneCount;
        try
        {
            var stop = _changeChecks.Token;
            batch.Error = await AddedErrorAsync(added, stop);
            if (stop.IsCancellationRequested)
            {
                return;
            }

            _batchError = null;
            if (batch.Error is null)
            {
                await SendAsync(batch, sent);
            }
        }
        finally
        {
            _sending = [];
            _sendingAdded = [];
        }

        if (batch.Error is { } error)
        {
            // The refused changes stay, so swap in any items reloaded while they were on their way.
            TakeReloadedItems(_rows);
            _batchError = error;
            Announcer.Assertive(error);
            return;
        }

        // Changes made while the batch was on its way stay for the next save, and so do their steps.
        _history.DropSaved(savedSteps);
        foreach (var (key, change) in sent)
        {
            if (ReferenceEquals(_changes.GetValueOrDefault(key), change))
            {
                _changes.Remove(key);
            }
        }

        foreach (var (key, _) in deleted)
        {
            _deleted.Remove(key);
            foreach (var change in _changes.Keys.Where(change => Equals(change.Key, key)).ToList())
            {
                _changes.Remove(change);
            }
        }

        // An added row's changes made while its save was on its way move onto the saved row, for the next save; their
        // steps name the row's old key, so they go.
        foreach (var (key, item) in added)
        {
            _added.Remove(key);
            _history.Forget(key);
            foreach (var (change, edit) in _changes.Where(pair => Equals(pair.Key.Key, key)).ToList())
            {
                _changes.Remove(change);
                _changes[(KeyOf(item), change.Column)] = edit;
            }
        }

        Announcer.Polite(Text(Labels.ChangesSaved, TbStrings.DataGridChangesSaved));
        // A parent that was deleted too, or sits under a row that was, has no children to load.
        var parents = deleted.Where(pair => _parentOf.ContainsKey(pair.Key)).Select(pair => _parentOf[pair.Key])
            .DistinctBy(KeyOf).Where(parent => !deleted.Exists(pair => IsWithin(parent, pair.Value))).ToList();
        await RefreshAsync();
        await Task.WhenAll(parents.Select(ReloadParentAsync));
    }

    // As with a row edit's new row, each value typed into an added row is set on its item where the grid can.
    private async Task SendAsync(GridBatchEdit<TItem> batch,
        List<KeyValuePair<(object Key, string Column), GridCellEdit<TItem>>> sent)
    {
        foreach (var (key, change) in sent.Where(pair => IsAdded(pair.Key.Key)))
        {
            if (_columns.FirstOrDefault(column => column.Key == key.Column) is { CanSet: true } column)
            {
                column.SetValue(change.Item, change.Value);
            }
        }

        if (OnBatchSave.HasDelegate)
        {
            await OnBatchSave.InvokeAsync(batch);
            return;
        }

        foreach (var change in batch.Changes)
        {
            _columns.First(column => column.Key == change.Column).SetValue(change.Item, change.Value);
        }
    }

    // An added row's cells the user never opened are checked too, as a row edit checks its new row.
    private async Task<string?> AddedErrorAsync(List<KeyValuePair<object, TItem>> added, CancellationToken stop)
    {
        List<(TItem Item, TbColumnBase<TItem> Column, object? Value)> cells = [];
        foreach (var (key, item) in added)
        {
            foreach (var column in _shownColumns.Where(column => CanEdit(column) && ChangeOf(key, column) is null))
            {
                if (CheckEdit(item, new CellEdit(column, column.ValueOf(item)), out var value) is { } invalid)
                {
                    return invalid;
                }

                cells.Add((item, column, value));
            }
        }

        return await AnnotationErrorOfAsync(cells, stop);
    }

    /// <summary>Drops the changes of a grid whose <see cref="EditMode"/> is <see cref="GridEditMode.Batch"/>, and any
    /// edit still open, as its Discard changes button does, so every cell shows its item's value again and every row
    /// marked deleted is restored.</summary>
    public Task DiscardChangesAsync()
    {
        EndEdit();
        _changeChecks.Cancel();
        _changeChecks = new();
        _changes.Clear();
        _deleted.Clear();
        _added.Clear();
        _history.Clear();
        _batchError = null;
        RenderRows();
        return Task.CompletedTask;
    }

    private async Task SaveChangesFromBarAsync(MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "save_changes");
        await SaveChangesAsync();
    }

    private Task DiscardChangesFromBarAsync(MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "discard_changes");
        return DiscardChangesAsync();
    }

    private void RenderEdit()
    {
        _editVersion++;
        StateHasChanged();
    }

    // The cells the user hasn't changed show their row's values again, which have changed under the edit.
    private void RestartUntouchedCells(GridEdit edit)
    {
        foreach (var cell in edit.Cells.Where(cell => cell.Untouched))
        {
            cell.Start(ValueToEdit(edit.Key, edit.Item, cell.Column));
        }
    }

    private void EndEdit()
    {
        _edit?.Ended.Cancel();
        _edit = null;
        _editVersion++;
    }

    // Each cell's value in its field's type, with the reason on the cell for any that was refused. While .NET 11's
    // async annotations are asked, the user can end the edit, or type on and leave it open for the next Enter; both
    // return null. A value submitted meanwhile is asked about in its turn.
    private async Task<Dictionary<CellEdit, object?>?> CheckAsync(GridEdit edit)
    {
        var values = CheckCells(edit);
        while (edit.Cells.Any(cell => cell.Column.Waits) && !edit.HasErrors)
        {
            var asked = edit.Submitted;
            if (await AnswersAsync(edit, values) is not { } answers
                || !edit.Cells.Select(cell => cell.Value).SequenceEqual(edit.Submitted))
            {
                return null;
            }

            values = CheckCells(edit);
            if (edit.Submitted.SequenceEqual(asked))
            {
                foreach (var (cell, error) in answers)
                {
                    cell.Error ??= error;
                }

                break;
            }
        }

        return values;
    }

    // What the async annotations say about each value, or null when the edit ends first.
    private async Task<Dictionary<CellEdit, string?>?> AnswersAsync(GridEdit edit,
        Dictionary<CellEdit, object?> values)
    {
        Dictionary<CellEdit, string?> answers = [];
        edit.Check = new();
        RenderEdit();
        foreach (var cell in edit.Cells.Where(cell => cell.Column.Waits))
        {
            answers[cell] = await AnnotationErrorOfAsync(cell.Column, edit.Item, values[cell], edit.Ended.Token);
            if (edit.Ended.IsCancellationRequested)
            {
                return null;
            }
        }

        edit.Check = null;
        RenderEdit();
        return answers;
    }

    private Dictionary<CellEdit, object?> CheckCells(GridEdit edit)
    {
        Dictionary<CellEdit, object?> values = [];
        foreach (var cell in edit.Cells)
        {
            cell.Error = CheckEdit(edit.Item, cell, out var value);
            values[cell] = value;
        }

        return values;
    }

    // An annotation that throws, such as when its server can't be reached, leaves the value unchecked, so it's refused.
    // Once canceled, there's no message, even if the answer came just before.
    private async Task<string?> AnnotationErrorOfAsync(TbColumnBase<TItem> column, TItem item, object? value,
        CancellationToken token)
    {
        string? error;
        try
        {
            error = await column.AnnotationErrorOfAsync(item, value, Options.Fields, Services, token);
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception)
        {
            Telemetry.Failed(TelemetryName, AriaLabel, "validate", exception);
            error = Format(Labels.EditCheckFailed, TbStrings.FieldCheckFailed, column.Heading);
        }

        return token.IsCancellationRequested ? null : error;
    }

    // The first message about several cells' values, or null when they all pass or the changes are discarded.
    private async Task<string?> AnnotationErrorOfAsync(
        IEnumerable<(TItem Item, TbColumnBase<TItem> Column, object? Value)> cells, CancellationToken token)
    {
        foreach (var (item, column, value) in cells.Where(cell => cell.Column.Waits)
            .TakeWhile(_ => !token.IsCancellationRequested))
        {
            if (await AnnotationErrorOfAsync(column, item, value, token) is { } error)
            {
                return error;
            }
        }

        return null;
    }

    // The app's handler takes the edit, or turns it down with an error.
    private async Task<string?> RejectionOfAsync(GridEdit edit, Dictionary<CellEdit, object?> values)
    {
        var adding = IsNew(edit.Key);
        if (adding)
        {
            foreach (var (cell, value) in values.Where(pair => pair.Key.Column.CanSet))
            {
                cell.Column.SetValue(edit.Item, value);
            }
        }
        else if (!HasEditHandler)
        {
            return null;
        }

        if (EditsRows)
        {
            var row = new GridRowEdit<TItem>(edit.Item,
                values.ToDictionary(pair => pair.Key.Column.Key, pair => pair.Value));
            await (adding ? OnRowAdd : OnRowEdit).InvokeAsync(row);
            return row.Error;
        }

        var change = new GridCellEdit<TItem>(edit.Item, edit.Start.Key, values[edit.StartCell]);
        await OnCellEdit.InvokeAsync(change);
        return change.Error;
    }

    /// <summary>Cancels the open edit, as Escape does: the values stay as they were, and focus goes back to the cell. A
    /// new row the user is adding is dropped, and focus goes to the Add row button. In <see cref="GridEditMode.Cell"/>,
    /// focus leaving the cell saves the edit, so a control outside the cell that takes focus saves the edit before this
    /// method can cancel it; call this from code that leaves focus where it is, or use <see cref="GridEditMode.Row"/>,
    /// whose rows have their own Cancel button.</summary>
    public async Task CancelEditAsync()
    {
        if (_edit is not { } edit)
        {
            return;
        }

        EndEdit();
        edit.MovesFocus = false;
        _editsEnded++;
        if (!IsNew(edit.Key))
        {
            await FocusCellAsync(edit);
        }
        else if (_addButton is not null)
        {
            await NextRenderAsync();
            await _addButton.FocusAsync();
        }
    }

    // Whether the grid holds this item and its filters, search or query leave it out. A provider's grid can't know.
    private bool IsFilteredOut(TItem item)
    {
        if (Items is null || !Filtering)
        {
            return false;
        }

        var (key, matches) = (KeyOf(item), Matcher(filtered: true));
        return Items.Any(held => Equals(KeyOf(held), key) && !matches(held));
    }

    // Focus goes back to the cell once its field is gone, unless another edit has opened since.
    private async Task FocusCellAsync(GridEdit edit)
    {
        await NextRenderAsync();
        if (_edit is null && IsNew(edit.Key))
        {
            // If the user moved on while the rows loaded, focus and the grid's page both stay where they are.
            if (_handle is not null && await _handle.InvokeAsync<bool>("hasMovedOn", edit.ActionsAtEnd))
            {
                return;
            }

            if (IsFilteredOut(edit.Item) && _addButton is not null)
            {
                await _addButton.FocusAsync();
                return;
            }

            // The saved row can be on another page, in a closed group or, in a virtualized grid, not drawn yet.
            if (Virtualize || (Items is not null && PlaceOf(_lines, KeyOf(edit.Item)) < 0))
            {
                await ScrollToAsync(edit.Item);
            }
        }

        if (_handle is not null && _edit is null)
        {
            // A new row from a row edit is found by its item's key once saved; any other row keeps its own key.
            await _handle.InvokeVoidAsync("focusCell", IsNew(edit.Key) ? IdOf(edit.Item) : _ids.IdOf(edit.Key),
                edit.Start.Key, true, edit.ActionsAtEnd);
        }
    }

    // When focus leaves the row, even while its values are being checked, it stays where the user moved it.
    private async Task FocusErrorAsync(GridEdit edit, CellEdit cell)
    {
        await NextRenderAsync();
        if (edit.MovesFocus)
        {
            var form = await Modules.ImportAsync("./_content/Trailblazor/form.js");
            await form.InvokeVoidAsync("focusFirstError", EditorId(cell));
        }
    }

    // A value the field can't hold, such as a fraction for a whole number, or no value for a field that can't be
    // null, fails before the column's own checks.
    private string? CheckEdit(TItem item, CellEdit cell, out object? value)
    {
        value = null;
        // A picker keeps its last value while it holds text it couldn't read, so the edit stays open until that text
        // is fixed.
        if (cell.Field is { HasParseError: true })
        {
            return Format(Labels.EditInvalid, TbStrings.DataGridEditInvalid, cell.Column.Heading);
        }

        if (cell.Column.HoldsWholeNumbers && cell.Value is decimal number && number != decimal.Truncate(number))
        {
            return Format(Labels.EditInvalid, TbStrings.DataGridEditInvalid, cell.Column.Heading);
        }

        try
        {
            value = cell.Column.ConvertForField(cell.Value);
        }
        catch (OverflowException)
        {
            return Format(Labels.EditInvalid, TbStrings.DataGridEditInvalid, cell.Column.Heading);
        }

        if (value is null && !cell.Column.AcceptsNull)
        {
            return Format(Labels.EditRequired, TbStrings.FieldRequired, cell.Column.Heading);
        }

        return cell.Column.AnnotationErrorOf(item, value, Options.Fields, Services)
            ?? cell.Column.ValidationErrorOf(item, value);
    }

    // A template that shows its value draws again as the value changes.
    private RenderFragment? EditTemplateOf(GridEdit edit, CellEdit cell) => cell.Column.EditTemplateOf(edit.Item,
        cell.Value, cell.Error, value =>
        {
            cell.Value = value;
            cell.SetByTemplate = true;
            _editVersion++;
            StateHasChanged();
        }, () => SaveEditAsync(refocus: true), CancelEditAsync);

    private bool CanDelete => EditMode == GridEditMode.Batch ? Deletable && OnBatchSave.HasDelegate
        : OnRowDelete.HasDelegate;

    private bool IsDeleted(object key) => _deleted.ContainsKey(key);

    private bool CanEditRow(TItem item) => RowEditable?.Invoke(item) != false;

    // A row a batch grid holds as deleted keeps its button, which restores it.
    private bool CanDeleteRow(TItem item) => RowDeletable?.Invoke(item) != false || IsDeleted(KeyOf(item));

    private bool CanAdd => NewItem is not null
        && _shownColumns.Any(column => column.Editor != ColumnEditor.None)
        && (EditsRows ? OnRowAdd.HasDelegate
            : EditMode == GridEditMode.Batch && OnBatchSave.HasDelegate);

    private bool IsAdded(object key) => _added.ContainsKey(key);

    private GridEdit? Adding => _edit is { } edit && IsNew(edit.Key) ? edit : null;

    private GridEdit? AddingInRow => EditMode == GridEditMode.Row ? Adding : null;

    private bool EditsRows => EditMode is GridEditMode.Row or GridEditMode.Form;

    private string? FieldLabel(CellEdit cell) => EditMode == GridEditMode.Form ? cell.Column.Heading : null;

    private string? CellLabel(CellEdit cell) => EditMode == GridEditMode.Form ? null : cell.Column.Heading;

    private string FormTitle => _formEdit is not { } edit ? ""
        : IsNew(edit.Key) ? Text(Labels.AddRow, TbStrings.DataGridAddRow)
        : Format(Labels.EditRow, TbStrings.DataGridEditRow, LabelOf(edit.Item));

    // The form's last edit, which it shows until it has faded out.
    private GridEdit? _formEdit;

    private string EditorId(CellEdit cell) => $"{ChangedId}-editor-{cell.Column.Key}";

    private string FormLabelId(CellEdit cell) => $"{ChangedId}-form-{cell.Column.Key}";

    // Closing the form, as with Escape or its close button, cancels the edit.
    private Task FormOpenChangedAsync(bool open) => open ? Task.CompletedTask : CancelEditAsync();

    private static bool IsNew(object key) => ReferenceEquals(key, NewRowKey);

    // What is being edited: one cell, or in row mode every editable cell of a row, starting in one.
    private sealed class GridEdit(TItem item, object key, TbColumnBase<TItem> start, IReadOnlyList<CellEdit> cells)
    {
        public TItem Item { get; set; } = item;

        public object Key { get; } = key;

        public TbColumnBase<TItem> Start { get; } = start;

        // The column of the field that last had focus, which a grid that draws only the columns in view keeps drawn.
        public TbColumnBase<TItem> Focused { get; set; } = start;

        public IReadOnlyList<CellEdit> Cells { get; } = cells;

        public CellEdit StartCell => Cells.First(cell => cell.Column == Start);

        public Task<bool>? Saving { get; set; }

        // Whether focus goes to the cell once the edit is saved, or to a field that fails its check: yes after Enter or
        // Save, no once focus has left the edit or the user has canceled it.
        public bool MovesFocus { get; set; }

        // How often the user had pressed or typed when it ended, if the rows were still loading again then. A higher
        // count once they have loaded shows that the user went on meanwhile.
        public int? ActionsAtEnd { get; set; }

        public List<object?> Submitted => [.. Cells.Select(cell => cell.Submitted)];

        // Whether .NET 11's async annotations are checking its cells. Ending the edit stops them.
        public EditCheck? Check { get; set; }

        public CancellationTokenSource Ended { get; } = new();

        public string? Error { get; set; }

        public CellEdit? CellOf(TbColumnBase<TItem> column) => Cells.FirstOrDefault(cell => cell.Column == column);

        public bool Untouched => Cells.All(cell => cell.Untouched);

        public bool HasErrors => Cells.Any(cell => cell.Error is not null);
    }

    // A cell being edited, and the value its field holds so far.
    private sealed class CellEdit(TbColumnBase<TItem> column, object? value)
    {
        public TbColumnBase<TItem> Column { get; } = column;

        public object? Value { get; set; } = value;

        private object? Initial { get; set; } = value;

        public bool Untouched => !SetByTemplate && HoldsInitial && Field is not { HasParseError: true };

        // A number or choice comes back from its field in the field's own type, so one put back is compared as shown.
        private bool HoldsInitial => Equals(Value, Initial) || Column.Editor switch
        {
            ColumnEditor.Number => NumberOf(Value) is { } number && number == NumberOf(Initial),
            ColumnEditor.Choice => Value?.ToString() == Initial?.ToString(),
            _ => false,
        };

        // A template may change a list in place and set the same one, which would compare as equal.
        public bool SetByTemplate { get; set; }

        // The value the last Enter, Save or focus leaving asked to save.
        public object? Submitted { get; set; }

        public string? Error { get; set; }

        // The field a date or time cell edits in, which says whether it holds text it couldn't read.
        public IFormField? Field { get; set; }

        // Also gives a save already on its way the value.
        public void Start(object? value) => Value = Initial = Submitted = value;
    }

    // A deleted row's own changes aren't saved, and an added row counts once, however many of its cells changed.
    private int ChangeCount => _changes.Keys.Count(key => !_deleted.ContainsKey(key.Key) && !IsAdded(key.Key))
        + _deleted.Count + _added.Count;

    private bool HasEditHandler => EditMode switch
    {
        GridEditMode.Row or GridEditMode.Form => OnRowEdit.HasDelegate,
        GridEditMode.Batch => OnBatchSave.HasDelegate,
        _ => OnCellEdit.HasDelegate,
    };

    // An added row that is deleted goes at once, with what was typed into it, since nothing has been saved. Focus goes
    // to the row in its place: the next added row, or the one before at the end, then the first row, then Add row.
    private async Task RemoveAddedAsync(object key, MouseEventArgs args)
    {
        // A row already on its way to the app is saved with the batch, so it stays.
        if (_sendingAdded.Contains(key))
        {
            return;
        }

        List<object> shown = [.. _added.Keys.Reverse()];
        var at = shown.IndexOf(key);
        shown.RemoveAt(at);
        _added.Remove(key);
        foreach (var change in _changes.Keys.Where(change => Equals(change.Key, key)).ToList())
        {
            _changes.Remove(change);
        }

        _history.Forget(key);
        if (_edit is { } open && Equals(open.Key, key))
        {
            EndEdit();
        }

        _rowVersion++;
        Telemetry.Clicked(TelemetryName, args, "delete");
        Announcer.Polite(Text(Labels.NewRowRemoved, TbStrings.DataGridNewRowRemoved));
        await NextRenderAsync();
        var column = _shownColumns.FirstOrDefault()?.Key;
        if (_handle is not null && shown.Count > 0)
        {
            await _handle.InvokeVoidAsync("focusCell", _ids.IdOf(shown[Math.Min(at, shown.Count - 1)]), column);
        }
        else if (_handle is not null && _rows.Count > 0)
        {
            await _handle.InvokeVoidAsync("focusCell", IdOf(_rows[0]), column);
        }
        else if (_addButton is not null)
        {
            await _addButton.FocusAsync();
        }
    }

    // A batch grid keeps a delete as a change until the changes are saved or discarded, and a second press restores
    // the row. An edit of the row is dropped, since its cells can't be edited while it's deleted.
    private Task ToggleDeletedAsync(TItem item, MouseEventArgs args)
    {
        var key = KeyOf(item);
        var label = LabelOf(item);
        if (_deleted.Remove(key))
        {
            Telemetry.Clicked(TelemetryName, args, "undo_delete");
            Announcer.Polite(Format(Labels.RowRestored, TbStrings.DataGridRowRestored, label));
        }
        else
        {
            if (_edit is { } open && Equals(open.Key, key))
            {
                EndEdit();
            }

            _deleted[key] = item;
            Telemetry.Clicked(TelemetryName, args, "delete");
            Announcer.Polite(Format(Labels.RowMarkedDeleted, TbStrings.DataGridRowMarkedDeleted, label));
        }

        _rowVersion++;
        return Task.CompletedTask;
    }
}
