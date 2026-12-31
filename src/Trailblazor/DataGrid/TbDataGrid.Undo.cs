namespace Trailblazor;

public partial class TbDataGrid<TItem>
{
    // Rows marked deleted and rows added keep their own Delete button to take that back, so only cell values are steps.
    private readonly GridEditHistory<TItem> _history = new();

    // Keeps each checked value as a change, all of them one step the user can undo.
    private void KeepStep(IEnumerable<(object Key, TItem Item, TbColumnBase<TItem> Column, object? Value)> cells)
    {
        List<GridCellStep<TItem>> step = [];
        foreach (var (key, item, column, value) in cells)
        {
            var before = ChangeOf(key, column) is { } change ? change.Value : column.ValueOf(item);
            if (!Equals(before, value))
            {
                step.Add(new(key, item, column, before, value));
            }

            KeepChange(key, item, column, value);
        }

        _history.Add(step);
    }

    private Task OnUndoAsync() => AnsweredAsync(() => StepAsync(undo: true));

    private Task OnRedoAsync() => AnsweredAsync(() => StepAsync(undo: false));

    // An edit still open, a paste being checked or a save on its way holds cells the step could change, so until it's
    // done the keys do nothing. A value the step puts back that equals the item's own drops the change, as editing it
    // back does.
    private Task StepAsync(bool undo)
    {
        if (_edit is not null || _batchSave is { IsCompleted: false } || _cellsCheck.CurrentCount == 0
            || (undo ? _history.Undo() : _history.Redo()) is not { } step)
        {
            return Task.CompletedTask;
        }

        foreach (var cell in step)
        {
            KeepChange(cell.Key, cell.Item, cell.Column, undo ? cell.Before : cell.After);
        }

        _rowVersion++;
        Telemetry.Used(TelemetryName, undo ? "undo" : "redo");
        Announcer.Polite(step is [var only]
            ? Format(undo ? Labels.Undid : Labels.Redid, undo ? TbStrings.DataGridUndid : TbStrings.DataGridRedid,
                only.Column.Heading, IsAdded(only.Key) ? AddedLabelOf(only.Key) : LabelOf(only.Item))
            : Format(undo ? Labels.UndidCells : Labels.RedidCells,
                undo ? TbStrings.DataGridUndidCells : TbStrings.DataGridRedidCells, step.Count));
        return Task.CompletedTask;
    }
}
