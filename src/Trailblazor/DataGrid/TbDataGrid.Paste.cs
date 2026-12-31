using System.Globalization;
using Trailblazor.Internal.Events;

namespace Trailblazor;

public partial class TbDataGrid<TItem>
{
    // A batch grid keeps pasted cells as changes, saved with the rest; a grid that edits a cell at a time saves the one
    // pasted into as a typed edit.
    private bool CanPaste => EditMode is GridEditMode.Batch or GridEditMode.Cell && _shownColumns.Any(CanPasteInto);

    private bool CanPasteInto(TbColumnBase<TItem> column) => CanEdit(column) && column.Editor != ColumnEditor.Custom;

    private bool CanPasteInto(TItem row) => CanEditRow(row) && !IsDeleted(KeyOf(row));

    private Task OnCellsPastedAsync(CellsPasteEventArgs args) => AnsweredAsync(() =>
    {
        return EditMode == GridEditMode.Cell ? PasteIntoCellAsync(args) : PasteAsync(args);
    });

    // One value goes into the cell, which opens with it and saves as if it were typed there, so a value that fails a
    // check, or that OnCellEdit turns down, leaves the edit open showing why.
    private async Task PasteIntoCellAsync(CellsPasteEventArgs args)
    {
        if (EndOf(args.Row, args.Column) is not { } focused || string.IsNullOrEmpty(args.Text)
            || _shownColumns.FirstOrDefault(column => column.Key == focused.Column) is not { } column
            || !CanPasteInto(column))
        {
            return;
        }

        if (TabSeparated.Read(args.Text) is not [[var text]])
        {
            Announcer.Assertive(Format(Labels.PasteRejected, TbStrings.DataGridPasteRejected,
                Text(Labels.PasteOneCell, TbStrings.DataGridPasteOneCell)));
            return;
        }

        if (!TryReadPasted(column, text, out var value))
        {
            Announcer.Assertive(Format(Labels.PasteRejected, TbStrings.DataGridPasteRejected,
                Format(Labels.EditInvalid, TbStrings.DataGridEditInvalid, column.Heading)));
            return;
        }

        // An edit open elsewhere that can't be saved stays open, and the paste is dropped.
        await StartEditAsync(focused.Row, column);
        if (_edit is not { } edit || !Equals(edit.Key, focused.Row) || edit.Start != column)
        {
            return;
        }

        edit.StartCell.Value = value;
        Telemetry.Used(TelemetryName, "paste");
        if (await SaveEditAsync(refocus: true))
        {
            Announcer.Polite(Format(Labels.Pasted, TbStrings.DataGridPasted, 1));
        }
    }

    // Nothing is kept unless every pasted cell reads as its column's value and passes the column's checks. A paste that
    // lands on no cell it can change, such as on a read-only column, does nothing.
    private async Task PasteAsync(CellsPasteEventArgs args)
    {
        if (!CanPaste || EndOf(args.Row, args.Column) is not { } focused || string.IsNullOrEmpty(args.Text)
            || PasteTargets(TabSeparated.Read(args.Text), focused) is not { Count: > 0 } targets)
        {
            return;
        }

        var (refused, kept) = await KeepCellsAsync(() => ReadPasted(targets));
        if (refused is not null)
        {
            Announcer.Assertive(Format(Labels.PasteRejected, TbStrings.DataGridPasteRejected, refused));
        }
        else if (kept > 0)
        {
            Telemetry.Used(TelemetryName, "paste");
            Announcer.Polite(Format(Labels.Pasted, TbStrings.DataGridPasted, kept));
        }
    }

    private (string? Refused, List<(TItem Row, TbColumnBase<TItem> Column, object? Value)> Cells) ReadPasted(
        List<(TItem Row, TbColumnBase<TItem> Column, string Text)> targets)
    {
        List<(TItem Row, TbColumnBase<TItem> Column, object? Value)> pasted = [];
        foreach (var (row, column, text) in targets)
        {
            object? value = null;
            var error = !TryReadPasted(column, text, out var read)
                ? Format(Labels.EditInvalid, TbStrings.DataGridEditInvalid, column.Heading)
                : CheckEdit(row, new CellEdit(column, read), out value);
            if (error is not null)
            {
                return (error, []);
            }

            pasted.Add((row, column, value));
        }

        return (null, pasted);
    }

    // Keeps pasted or filled cells as changes once .NET 11's async annotations accept them all, and returns why they
    // were refused, or how many were kept: none once the changes are discarded. A paste or fill waits for an edit or
    // another one asked for before it, and only then reads its cells. A cell the user edits meanwhile keeps its newer
    // value, and a row marked deleted keeps its own.
    private async Task<(string? Refused, int Kept)> KeepCellsAsync(
        Func<(string? Refused, List<(TItem Row, TbColumnBase<TItem> Column, object? Value)> Cells)> read)
    {
        var stop = _changeChecks.Token;
        if (_edit?.Saving is { IsCompleted: false } saving)
        {
            await saving;
        }

        HashSet<(object Key, string Column)> edited = [];
        _editedMeanwhile.Add(edited);
        await _cellsCheck.WaitAsync();
        try
        {
            var (refused, cells) = read();
            refused ??= await AnnotationErrorOfAsync(cells, stop);
            if (stop.IsCancellationRequested)
            {
                return (null, 0);
            }

            if (refused is not null)
            {
                return (refused, 0);
            }

            var kept = cells.Where(cell => CanPasteInto(cell.Row)
                && !edited.Contains((KeyOf(cell.Row), cell.Column.Key))).ToList();
            KeepStep(kept.Select(cell => (KeyOf(cell.Row), cell.Row, cell.Column, cell.Value)));
            // Rows can have been loaded again, or an edit opened, meanwhile.
            TakeReloadedItems(_rows);
            if (_edit is { } edit)
            {
                RestartUntouchedCells(edit);
            }

            _editVersion++;
            _rowVersion++;
            return (null, kept.Count);
        }
        finally
        {
            _editedMeanwhile.Remove(edited);
            _cellsCheck.Release();
        }
    }

    private Task OnFillDownAsync() => AnsweredAsync(FillDownAsync);

    // The range's first row is copied down its other rows, each value checked as a typed one is, into the cells a paste
    // could change. Nothing is kept unless every cell passes.
    private async Task FillDownAsync()
    {
        List<TItem> rows = [.. _rows.Where(row => _rangeRows.Contains(KeyOf(row)))];
        if (EditMode != GridEditMode.Batch || rows is not [var first, _, ..])
        {
            return;
        }

        List<TbColumnBase<TItem>> columns = [.. _shownColumns
            .Where(column => _rangeColumns.Contains(column.Key) && CanPasteInto(column))];
        var (refused, kept) = await KeepCellsAsync(() => ReadFilled(first, rows.Skip(1), columns));
        if (refused is not null)
        {
            Announcer.Assertive(Format(Labels.FillRejected, TbStrings.DataGridFillRejected, refused));
        }
        else if (kept > 0)
        {
            Telemetry.Used(TelemetryName, "fill_down");
            Announcer.Polite(Format(Labels.Filled, TbStrings.DataGridFilled, kept));
        }
    }

    private (string? Refused, List<(TItem Row, TbColumnBase<TItem> Column, object? Value)> Cells) ReadFilled(
        TItem first, IEnumerable<TItem> rows, List<TbColumnBase<TItem>> columns)
    {
        var sources = columns.ConvertAll(column => (Column: column, Value: ChangeOf(KeyOf(first), column) is { } change
            ? change.Value : column.ValueOf(first)));
        List<(TItem Row, TbColumnBase<TItem> Column, object? Value)> filled = [];
        foreach (var row in rows.Where(CanPasteInto))
        {
            foreach (var (column, source) in sources)
            {
                if (CheckEdit(row, new CellEdit(column, source), out var value) is { } error)
                {
                    return (error, []);
                }

                filled.Add((row, column, value));
            }
        }

        return (null, filled);
    }

    // Each pasted value with the cell it lands in. One value pasted over a range fills it; otherwise the values run from
    // the range's first cell, or the cell in focus, and stop at the last row and column shown. A cell that can't be
    // edited, that edits with a template, or whose row can't be edited or is marked deleted keeps its value.
    private List<(TItem Row, TbColumnBase<TItem> Column, string Text)> PasteTargets(List<List<string>> values,
        (object Row, string Column) focused)
    {
        if (HasRange && values is [[var only]])
        {
            return [.. _rows.Where(row => _rangeRows.Contains(KeyOf(row)) && CanPasteInto(row))
                .SelectMany(row => _shownColumns
                .Where(column => _rangeColumns.Contains(column.Key) && CanPasteInto(column))
                .Select(column => (row, column, only)))];
        }

        var top = HasRange ? _rows.FindIndex(row => _rangeRows.Contains(KeyOf(row)))
            : _rows.FindIndex(row => Equals(KeyOf(row), focused.Row));
        var left = HasRange ? _shownColumns.FindIndex(column => _rangeColumns.Contains(column.Key))
            : _shownColumns.FindIndex(column => column.Key == focused.Column);
        List<(TItem, TbColumnBase<TItem>, string)> targets = [];
        for (var down = 0; top >= 0 && down < values.Count && top + down < _rows.Count; down++)
        {
            for (var across = 0; left >= 0 && across < values[down].Count && left + across < _shownColumns.Count;
                across++)
            {
                if (_shownColumns[left + across] is var column && CanPasteInto(column)
                    && CanPasteInto(_rows[top + down]))
                {
                    targets.Add((_rows[top + down], column, values[down][across]));
                }
            }
        }

        return targets;
    }

    // Pasted text read as the column's editor reads it, in the current culture and with the column's Format, so text
    // copied from the grid pastes back; a moment with no offset is in the zone the grid shows. A blank cell clears the
    // value.
    private bool TryReadPasted(TbColumnBase<TItem> column, string text, out object? value)
    {
        value = null;
        if (column.Editor == ColumnEditor.Text)
        {
            value = text;
            return true;
        }

        text = text.Trim();
        if (text.Length == 0)
        {
            return true;
        }

        var culture = CultureInfo.CurrentCulture;
        var format = column.Format is { Length: > 1 } custom ? custom : null;
        switch (column.Editor)
        {
            case ColumnEditor.Number when decimal.TryParse(text, NumberStyles.Number | NumberStyles.AllowCurrencySymbol,
                culture, out var number):
                value = number;
                return true;
            case ColumnEditor.Choice when column.Choices.FirstOrDefault(choice =>
                string.Equals(choice.Label, text, StringComparison.CurrentCultureIgnoreCase)
                || string.Equals(choice.Value.ToString(), text, StringComparison.OrdinalIgnoreCase)) is
                { Value: { } choice }:
                value = choice;
                return true;
            case ColumnEditor.YesNo:
                value = string.Equals(text, column.TextOf(true), StringComparison.CurrentCultureIgnoreCase) ? true
                    : string.Equals(text, column.TextOf(false), StringComparison.CurrentCultureIgnoreCase) ? false
                    : bool.TryParse(text, out var yes) ? yes : null;
                return value is not null;
            case ColumnEditor.Date when CalendarDates.TryReadDate(text,
                format ?? culture.DateTimeFormat.ShortDatePattern, culture, out var day):
                value = day;
                return true;
            case ColumnEditor.Time when TimeList.TryRead(text, culture, out var time):
                value = time;
                return true;
            case ColumnEditor.DateAndTime when TryReadMoment(text, format, culture, out var moment):
                value = moment;
                return true;
            case ColumnEditor.DateAndTimeWithOffset when TryReadMoment(text, format, culture, out var moment):
                value = moment.Kind == DateTimeKind.Unspecified
                    ? WallTime.ToInstant(moment, ShownTimeZone)
                    : DateTimeOffset.Parse(text, culture);
                return true;
            default:
                return false;
        }
    }

    private static bool TryReadMoment(string text, string? format, CultureInfo culture, out DateTime moment) =>
        format is not null && DateTime.TryParseExact(text, format, culture, DateTimeStyles.None, out moment)
        || DateTime.TryParse(text, culture, DateTimeStyles.None, out moment);
}
