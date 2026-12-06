namespace Trailblazor;

public partial class TbDataGrid<TItem>
{
    // The rows each merged cell covers, its own row first, by the row and column it starts in. A cell that a merged cell
    // above covers maps to no rows; a cell that merges nothing isn't listed.
    private Dictionary<(object Row, string Column), object[]> _spans = [];

    // Each row's merged and covered cells, in the order of the columns, so a row draws again when they change.
    private Dictionary<object, string> _spanShapes = [];

    private bool _mergesRows;

    // Virtualize draws only some rows and a tree nests them, while stacked rows and rows dragged into a new order each
    // need every cell of their own.
    private bool MergesRows => !Virtualize && !IsTree && !Stacks && !CanReorder && _shownColumns.Any(Merges);

    // Each row's value in a column the user edits stays in reach of a double-click, a paste and a fill.
    private bool Merges(TbColumnBase<TItem> column) => column.SpansRows && !CanEdit(column);

    // Rows merge again on each render, since a value can change in place, as when a cell is edited.
    private void ArrangeSpans()
    {
        if (MergesRows != _mergesRows)
        {
            _mergesRows = !_mergesRows;
            // Every cell gives its column's place while cells merge, so every row draws again.
            _rowVersion++;
        }

        _spans = [];
        _spanShapes = [];
        if (!_mergesRows)
        {
            return;
        }

        List<TbColumnBase<TItem>> columns = [.. _shownColumns.Where(Merges)];
        foreach (var column in columns)
        {
            List<object> run = [];
            object? shared = null;
            foreach (var line in _lines)
            {
                var key = line.IsRow ? KeyOf(line.Item) : null;
                var value = key is null ? null : column.ValueOf(line.Item);
                var joins = key is not null && value is not null && !IsDeleted(key) && RowEditOf(key) is null;
                if (run.Count > 0 && joins && Equals(value, shared))
                {
                    run.Add(key!);
                }
                else
                {
                    Merge(run, column);
                    run = joins ? [key!] : [];
                    shared = value;
                }

                // A row's details come between it and the next row, which a merged cell can't reach across.
                if (key is not null && HasDetails && IsExpanded(line.Item))
                {
                    Merge(run, column);
                    run = [];
                }
            }

            Merge(run, column);
        }

        foreach (var key in _spans.Keys.Select(cell => cell.Row).Distinct())
        {
            _spanShapes[key] = string.Join(",",
                columns.Select(column => _spans.TryGetValue((key, column.Key), out var rows) ? rows.Length : 1));
        }
    }

    private void Merge(List<object> run, TbColumnBase<TItem> column)
    {
        if (run.Count < 2)
        {
            return;
        }

        _spans[(run[0], column.Key)] = [.. run];
        foreach (var covered in run.Skip(1))
        {
            _spans[(covered, column.Key)] = [];
        }
    }

    // The rows the cell merges, its own first, none when a merged cell above covers it, or null when it merges nothing.
    private object[]? MergedRowsOf(object key, TbColumnBase<TItem> column) =>
        _spans.GetValueOrDefault((key, column.Key));
}
