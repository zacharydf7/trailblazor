namespace Trailblazor;

// A batch grid's cell changes the user can undo and redo, a step for each typed edit, paste or fill down. A new step
// drops the steps undone before it, as in a spreadsheet.
internal sealed class GridEditHistory<TItem>
{
    private readonly List<IReadOnlyList<GridCellStep<TItem>>> _done = [];
    private readonly List<IReadOnlyList<GridCellStep<TItem>>> _undone = [];

    public void Add(IReadOnlyList<GridCellStep<TItem>> step)
    {
        if (step.Count > 0)
        {
            _done.Add(step);
            _undone.Clear();
        }
    }

    public IReadOnlyList<GridCellStep<TItem>>? Undo() => Move(_done, _undone);

    public IReadOnlyList<GridCellStep<TItem>>? Redo() => Move(_undone, _done);

    // How many steps are done, which a batch save notes as it sends the changes.
    public int DoneCount => _done.Count;

    public void Clear()
    {
        _done.Clear();
        _undone.Clear();
    }

    // A save takes the first steps, those done before it sent the changes; steps made while it ran stay to undo.
    public void DropSaved(int count)
    {
        _done.RemoveRange(0, count);
        _undone.Clear();
    }

    public IEnumerable<object> Keys => _done.Concat(_undone).SelectMany(step => step).Select(cell => cell.Key);

    // Rows that load again hold new items with the same keys, so each step takes its row's new item.
    public void TakeReloaded(IReadOnlyDictionary<object, TItem> loaded)
    {
        foreach (var steps in (List<IReadOnlyList<GridCellStep<TItem>>>[])[_done, _undone])
        {
            for (var at = 0; at < steps.Count; at++)
            {
                steps[at] = [.. steps[at].Select(cell =>
                    loaded.TryGetValue(cell.Key, out var item) ? cell with { Item = item } : cell)];
            }
        }
    }

    // A row removed from the batch, such as an added row, takes its cells out of every step; a step left with no cells
    // goes.
    public void Forget(object key)
    {
        foreach (var steps in (List<IReadOnlyList<GridCellStep<TItem>>>[])[_done, _undone])
        {
            for (var at = steps.Count - 1; at >= 0; at--)
            {
                steps[at] = [.. steps[at].Where(cell => !Equals(cell.Key, key))];
                if (steps[at].Count == 0)
                {
                    steps.RemoveAt(at);
                }
            }
        }
    }

    private static IReadOnlyList<GridCellStep<TItem>>? Move(List<IReadOnlyList<GridCellStep<TItem>>> from,
        List<IReadOnlyList<GridCellStep<TItem>>> to)
    {
        if (from.Count == 0)
        {
            return null;
        }

        var step = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(step);
        return step;
    }
}

// One cell of a step: the value it showed before the step and the value the step kept.
internal sealed record GridCellStep<TItem>(object Key, TItem Item, TbColumnBase<TItem> Column, object? Before,
    object? After);
