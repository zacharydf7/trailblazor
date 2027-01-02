using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace Trailblazor;

public partial class TbDataGrid<TItem>
{
    private const string CsvType = "text/csv";
    private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string PdfType = "application/pdf";

    private readonly CancellationTokenSource _exporting = new();

    // Whether the Export menu downloads only the selected rows, which it offers while some are.
    private bool _exportSelected;

    /// <summary>Adds an Export menu to the bar above the rows. It downloads the rows the filters leave, from every
    /// page, as a CSV file, an Excel workbook or a PDF with the content <see cref="ExportCsvAsync"/>,
    /// <see cref="ExportExcelAsync"/> and <see cref="ExportPdfAsync"/> return. While rows are selected, it also offers
    /// "Selected rows only" (<see cref="DataGridLabels.ExportSelected"/>), which limits the download to those rows, as
    /// <see cref="GridExportRows.Selected"/> gives them. An export that fails reads
    /// "Couldn't export the rows.", or <see cref="DataGridLabels.ExportFailed"/>, and leaves the rows shown as they
    /// were; when its <see cref="DataProvider"/> failed, it also raises <see cref="OnLoadFailed"/>.</summary>
    [Parameter]
    public bool Exportable { get; set; }

    /// <summary>The name, without its extension, of the file the Export menu downloads. Defaults to the grid's
    /// <see cref="AriaLabel"/>, or "Export" without one. Characters a file name can't hold become hyphens.</summary>
    [Parameter]
    public string? ExportFileName { get; set; }

    /// <summary>Whether exports include the rows <see cref="PinnedTopItems"/> pins, before the other rows, and those
    /// <see cref="PinnedBottomItems"/> pins, after them and before any totals. Off by default. They still don't join a
    /// group or add to the totals, and an export of <see cref="GridExportRows.Selected"/> rows leaves them out, since
    /// they can't be selected.</summary>
    [Parameter]
    public bool ExportPinnedRows { get; set; }

    /// <summary>The rows as CSV text, one line for the headings and one for each row, with each cell's text as the
    /// grid shows it. Only columns with a <see cref="TbColumn{TItem, TValue}.Field"/> or an
    /// <see cref="TbColumnBase{TItem}.ExportBy"/> are exported, and text a spreadsheet would run as a formula, such as
    /// "=SUM(A1:A9)", gets an apostrophe in front. With <see cref="GridExportRows.Shown"/>, rows grouped by
    /// <see cref="Groups"/> come group by group, as they show. A grid with a <see cref="DataProvider"/> asks it for
    /// every row, except for <see cref="GridExportRows.Selected"/>.</summary>
    /// <param name="rows">Whether to export the rows and columns as shown, every one, or the selected rows.</param>
    public async Task<string> ExportCsvAsync(GridExportRows rows = GridExportRows.Shown)
    {
        var (columns, items) = await ExportedAsync(rows);
        return CsvOf(columns, items, rows);
    }

    /// <summary>The rows as an Excel workbook (.xlsx) of one sheet, with a bold header row that stays in view. Numbers,
    /// dates and yes-or-no values stay values a spreadsheet can sum and sort; other cells hold the grid's text. A
    /// column's numeric <see cref="TbColumnBase{TItem}.Format"/>, such as <c>"N2"</c>, <c>"P0"</c> or <c>"C"</c>,
    /// becomes its number format, and other formats leave it General. A column the user resized, or whose
    /// <see cref="TbColumnBase{TItem}.Width"/> is in px or rem, keeps that width. The totals of columns with an
    /// aggregate end the sheet in bold, without each group's. Only
    /// columns with a <see cref="TbColumn{TItem, TValue}.Field"/> or an <see cref="TbColumnBase{TItem}.ExportBy"/> are
    /// exported, shown rows grouped by <see cref="Groups"/> come group by group, and a grid with a
    /// <see cref="DataProvider"/> asks it for every row, except for <see cref="GridExportRows.Selected"/>.</summary>
    /// <param name="rows">Whether to export the rows and columns as shown, every one, or the selected rows.</param>
    public async Task<byte[]> ExportExcelAsync(GridExportRows rows = GridExportRows.Shown)
    {
        var (columns, items) = await ExportedAsync(rows);
        return ExcelOf(columns, items, rows);
    }

    /// <summary>The rows as a PDF of landscape A4 pages that repeat the export's name (<see cref="ExportFileName"/>, or
    /// else the grid's <see cref="AriaLabel"/>) and the headings. With <see cref="GridExportRows.Shown"/>, rows grouped
    /// by <see cref="Groups"/> come under a heading for each group, with their totals when <see cref="GroupTotals"/> is
    /// set. The totals of columns with an aggregate come last, each with its aggregate's name as the grid shows it.
    /// Only columns with a <see cref="TbColumn{TItem, TValue}.Field"/> or an <see cref="TbColumnBase{TItem}.ExportBy"/>
    /// are exported, and a grid with a <see cref="DataProvider"/> asks it for every row, except for
    /// <see cref="GridExportRows.Selected"/>. Text too wide for its column is cut short with an ellipsis, and since the
    /// PDF uses the standard Helvetica font rather than embedding one, characters outside Western European alphabets
    /// show as question marks.</summary>
    /// <param name="rows">Whether to export the rows and columns as shown, every one, or the selected rows.</param>
    public async Task<byte[]> ExportPdfAsync(GridExportRows rows = GridExportRows.Shown)
    {
        var (columns, items) = await ExportedAsync(rows);
        return PdfOf(columns, items, rows);
    }

    private string CsvOf(List<TbColumnBase<TItem>> columns, IReadOnlyList<TItem> items, GridExportRows rows) =>
        CsvExport.Write(columns.Select(column => column.ExportHeading), CellsOf(columns, WithPinned(items, rows)));

    private byte[] ExcelOf(List<TbColumnBase<TItem>> columns, IReadOnlyList<TItem> items, GridExportRows rows) =>
        XlsxExport.Write(ExportName, [.. columns.Select(column => column.ExportHeading)],
            [.. columns.Select(column => new XlsxColumn(ExcelFormatOf(column.Format), KnownPixelsOf(column)))],
            CellsOf(columns, WithPinned(items, rows)),
            columns.Any(column => column.HasTotal) ? ExcelTotalsOf(columns, items) : null);

    private bool ExportsPinned(GridExportRows rows) => ExportPinnedRows && rows != GridExportRows.Selected;

    private IReadOnlyList<TItem> WithPinned(IReadOnlyList<TItem> items, GridExportRows rows) =>
        ExportsPinned(rows) ? [.. PinnedTopItems ?? [], .. items, .. PinnedBottomItems ?? []] : items;

    private static string? ExcelFormatOf(string? format) => XlsxExport.NumberFormatOf(format, CultureInfo.CurrentCulture);

    // A total is written as a value, not text, so a spreadsheet can use it, in the format the grid writes it with; the
    // first column names the row unless it has a total.
    private List<XlsxTotal> ExcelTotalsOf(List<TbColumnBase<TItem>> columns, IReadOnlyList<TItem> items)
    {
        var totals = TotalsOf(items);
        var name = Text(Labels.Totals, TbStrings.DataGridTotals);
        return [.. columns.Select((column, at) =>
        {
            var total = column.InShownZone(totals.GetValueOrDefault(column.Key));
            return total is null && at == 0 ? new XlsxTotal(new ExportCell(name, name), null)
                : new XlsxTotal(new ExportCell(total, column.TotalTextOf(total)), ExcelFormatOf(column.TotalFormatOf(total)));
        })];
    }

    private byte[] PdfOf(List<TbColumnBase<TItem>> columns, IReadOnlyList<TItem> items, GridExportRows rows) =>
        PdfExport.Write(ExportFileName ?? AriaLabel ?? "Export", [.. columns.Select(column => column.ExportHeading)],
            [.. PdfLinesOf(columns, items, rows == GridExportRows.Shown, ExportsPinned(rows))]);

    // Shown rows come under their groups' headings, as the grid shows them, and every export ends with its totals.
    private IEnumerable<PdfLine> PdfLinesOf(List<TbColumnBase<TItem>> columns, IReadOnlyList<TItem> items, bool shown,
        bool pinned)
    {
        List<TbColumnBase<TItem>> groups = shown && !IsTree ? [.. AppliedGroups] : [];
        IEnumerable<PdfLine> RowsOf(IEnumerable<TItem> rows) =>
            rows.Select(item => new PdfRow([.. CellsOf(columns, [item]).Single()]));
        IEnumerable<PdfLine> Lines(IEnumerable<TItem> rows, int level)
        {
            if (level == groups.Count)
            {
                return RowsOf(rows);
            }

            var column = groups[level];
            return GroupsOf(rows, column).SelectMany(group =>
            {
                var name = GroupName(column.ExportHeading, column.TextOf(column.GroupValueOf(group.First())));
                var count = Format(Labels.GroupCount, TbStrings.DataGridGroupCount, group.Count());
                var heading = new PdfGroup(level + 1, $"{name} · {count}");
                var lines = Lines(group, level + 1).Prepend(heading);
                return GroupTotals && columns.Any(one => one.HasTotal)
                    ? lines.Append(PdfTotalsOf(columns, [.. group],
                        Format(Labels.GroupTotals, TbStrings.DataGridGroupTotals, name)))
                    : lines;
            });
        }

        var lines = Lines(items, 0);
        if (pinned)
        {
            lines = RowsOf(PinnedTopItems ?? []).Concat(lines).Concat(RowsOf(PinnedBottomItems ?? []));
        }

        return columns.Any(column => column.HasTotal)
            ? lines.Append(PdfTotalsOf(columns, items, Text(Labels.Totals, TbStrings.DataGridTotals))) : lines;
    }

    // The first column names the line, before its own total if it has one, and each total carries its aggregate's
    // name as the grid shows it.
    private PdfTotals PdfTotalsOf(List<TbColumnBase<TItem>> columns, IReadOnlyList<TItem> items, string name)
    {
        var totals = TotalsOf(items);
        return new([.. columns.Select((column, at) =>
        {
            var total = totals.GetValueOrDefault(column.Key);
            var text = column.HasTotal ? column.TotalTextOf(total) : null;
            if (text is not null && total is not null && column.AggregateBy is null
                && column.Aggregate != ColumnAggregate.None)
            {
                text = $"{AggregateLabel(column.Aggregate)} {text}";
            }

            return at > 0 ? new ExportCell(total, text) : new ExportCell(null, text is null ? name : $"{name} {text}");
        })]);
    }

    // A fixed set, not Path.GetInvalidFileNameChars(), which follows the server's system rather than the user's.
    private string ExportName => string.Concat((ExportFileName ?? AriaLabel ?? "Export")
        .Select(letter => char.IsControl(letter) || "\\/:*?\"<>|".Contains(letter) ? '-' : letter));

    private static IEnumerable<IEnumerable<ExportCell>> CellsOf(List<TbColumnBase<TItem>> columns,
        IReadOnlyList<TItem> items) =>
        items.Select(item => columns.Select(column =>
        {
            var value = column.InShownZone(column.ExportValueOf(item));
            return new ExportCell(value, column.TextOf(value));
        }));

    private async Task<(List<TbColumnBase<TItem>> Columns, IReadOnlyList<TItem> Items)> ExportedAsync(
        GridExportRows rows)
    {
        var shown = rows == GridExportRows.Shown;
        List<TbColumnBase<TItem>> columns =
            [.. (rows == GridExportRows.All ? _arrangedColumns : _shownColumns).Where(column => column.Exported)];
        // Every matching row the user selected is asked for, since most of them aren't loaded.
        if (rows == GridExportRows.Selected && _allMatching is { } all)
        {
            var matching = await DataProvider!(all.Request with { Sorts = [.. _sorts] }, _exporting.Token);
            return (columns, [.. matching.Items.Where(IsSelected)]);
        }

        if (rows == GridExportRows.Selected)
        {
            return (columns, DataProvider is not null ? [.. _selection.Values]
                : IsTree ? [.. Flattened(TreeOf(Matcher(false), [])).Where(IsSelected)]
                : [.. Arranged(filtered: false).Where(IsSelected)]);
        }

        // A tree grid exports the rows it has, including those LoadChildren has loaded.
        if (IsTree && DataProvider is null)
        {
            return (columns, [.. Flattened(TreeOf(Matcher(shown), []))]);
        }

        if (DataProvider is null)
        {
            List<TItem> arranged = [.. Arranged(filtered: shown)];
            return (columns, shown ? [.. GroupedOrder(arranged, AppliedGroups.ToList(), 0)] : arranged);
        }

        TypeFilters();
        var request = new GridRequest(0, null, [.. _sorts])
        {
            Filters = shown ? [.. _filters] : [],
            Search = shown ? SearchOrNull : null,
            SearchColumns = shown ? SearchedKeys : [],
            Query = shown ? _query : null,
        };
        IReadOnlyList<TItem> exported = (await DataProvider(request, _exporting.Token)).Items;
        // The rows a provider groups come grouped as the grid shows them.
        return (columns, IsTree ? [.. Flattened(TreeOf(_ => true, [], [.. exported]))]
            : shown && ProvidesGroups ? [.. GroupedOrder(exported, AppliedGroups.ToList(), 0)] : exported);
    }

    // The grid reports a failed export itself and keeps the rows shown; only a provider failure raises OnLoadFailed.
    private async Task ExportFromMenuAsync(ExportFormat format, MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, format switch
        {
            ExportFormat.Excel => "export_excel",
            ExportFormat.Pdf => "export_pdf",
            _ => "export_csv",
        });
        List<TbColumnBase<TItem>> columns;
        IReadOnlyList<TItem> items;
        var rows = _exportSelected && HasSelection ? GridExportRows.Selected : GridExportRows.Shown;
        try
        {
            (columns, items) = await ExportedAsync(rows);
        }
        catch (Exception) when (_exporting.IsCancellationRequested)
        {
            // The grid went away while it was loading the rows, so whatever the provider threw goes unreported.
            return;
        }
        catch (Exception exception)
        {
            ReportExportFailure(exception);
            if (DataProvider is not null)
            {
                await OnLoadFailed.InvokeAsync(exception);
            }

            return;
        }

        try
        {
            var (content, extension, type) = format switch
            {
                ExportFormat.Excel => (ExcelOf(columns, items, rows), "xlsx", ExcelType),
                ExportFormat.Pdf => (PdfOf(columns, items, rows), "pdf", PdfType),
                _ => ([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(CsvOf(columns, items, rows))],
                    "csv", CsvType),
            };
            using var stream = new MemoryStream(content);
            await Browser.DownloadAsync(stream, $"{ExportName}.{extension}", type);
        }
        catch (Exception exception) when (exception is JSDisconnectedException
            || exception is OperationCanceledException && _exporting.IsCancellationRequested)
        {
            // The circuit is gone, so nobody is left to tell.
        }
        catch (Exception exception)
        {
            ReportExportFailure(exception);
        }
    }

    private void ReportExportFailure(Exception exception)
    {
        Announcer.Polite(Text(Labels.ExportFailed, TbStrings.DataGridExportFailed));
        Telemetry.Failed(TelemetryName, AriaLabel, "export", exception);
    }

    private enum ExportFormat
    {
        Csv,
        Excel,
        Pdf,
    }
}
