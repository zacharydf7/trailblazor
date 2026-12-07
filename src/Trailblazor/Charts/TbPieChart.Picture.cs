namespace Trailblazor;

public partial class TbPieChart<TItem>
{
    // The room between the pie and its legend.
    private const double LegendGap = 24;

    // How wide a donut's middle is, as a share of the pie's width: what the stylesheet's 22% inset leaves.
    private const double CenterWidth = 0.56;

    /// <summary>The chart as a standalone SVG picture, for a report, an email or a slide: its title, its slices and a
    /// legend beside them with each slice's label and share, in the colors the page shows now, light or dark and in the
    /// current palette. A donut's middle has its <see cref="CenterText"/>, and leaves out
    /// <see cref="ChildContent"/>, since a picture can't carry markup. The picture names the page's fonts, and a web
    /// font the page loads is drawn only where it is installed; elsewhere the next font in the list is. The picture's
    /// <c>title</c> is the chart's <see cref="Title"/>, or else its <see cref="AriaLabel"/>, and its <c>desc</c> is
    /// what screen readers hear for the drawing, such as "Pie chart: Done, Failed". Right to left, the picture is
    /// mirrored as the chart is, its slices running counterclockwise with the legend at the left. It needs an
    /// interactive page, since the browser resolves the colors and the direction. <paramref name="width"/> and
    /// <paramref name="height"/> are in pixels, from 1 to 4096; a size outside that throws an
    /// <see cref="ArgumentOutOfRangeException"/>.</summary>
    /// <param name="width">How wide the picture is, in pixels, from 1 to 4096.</param>
    /// <param name="height">How high the picture is, in pixels, from 1 to 4096.</param>
    /// <exception cref="ArgumentOutOfRangeException">The width or the height is below 1 or above 4096.</exception>
    public async Task<string> ToSvgAsync(int width, int height)
    {
        ChartSvg.CheckSize(width, height);
        var style = await ChartSvg.StyleAsync(Modules, _plot, ChartSvg.ThemeColors);
        var rows = Rows();
        var svg = new ChartSvg(width, height, style, Title ?? AriaLabel, Summary(rows));
        DrawPicture(svg, rows);
        return svg.ToString();
    }

    /// <summary>The picture <see cref="ToSvgAsync"/> writes, as a PNG image that the browser draws. Its text is in an
    /// installed font: a web font the page loads with <c>@font-face</c> isn't drawn, and the next font in the list is.
    /// <paramref name="width"/> and <paramref name="height"/> are in pixels, from 1 to 4096; a size outside that throws
    /// an <see cref="ArgumentOutOfRangeException"/>.</summary>
    /// <param name="width">How wide the image is, in pixels, from 1 to 4096.</param>
    /// <param name="height">How high the image is, in pixels, from 1 to 4096.</param>
    /// <exception cref="ArgumentOutOfRangeException">The width or the height is below 1 or above 4096.</exception>
    /// <exception cref="InvalidOperationException">The PNG is larger than the 20 MB the chart reads.</exception>
    public async Task<byte[]> ToPngAsync(int width, int height) =>
        await ChartSvg.ToPngAsync(Modules, await ToSvgAsync(width, height), width, height);

    // The title, then the pie with its legend beside it, the two centered in the room under the title.
    private void DrawPicture(ChartSvg svg, List<Row> rows)
    {
        var line = ChartSvg.TextSize * ChartSvg.Leading;
        var top = svg.Title(Title);

        List<int> shown = [.. Enumerable.Range(0, rows.Count).Where(place => rows[place].Slice is not null)];
        if (shown.Count == 0)
        {
            svg.Message(top, Labels.Empty ?? Localizer[TbStrings.ChartEmpty]);
            return;
        }

        var legendWidth = shown.Max(place => 12 + ChartSvg.Gap
            + ChartSvg.TextWidth($"{rows[place].Label} {rows[place].Share}", ChartSvg.TextSize));
        var (roomWidth, roomHeight) = (svg.Width - ChartSvg.Margin * 2, svg.Height - top - ChartSvg.Margin);
        var diameter = Math.Max(0, Math.Min(roomHeight, roomWidth - legendWidth - LegendGap));
        var left = ChartSvg.Margin + Math.Max(0, (roomWidth - diameter - LegendGap - legendWidth) / 2);
        var scale = diameter / ChartArc.Box;
        if (diameter > 0)
        {
            // The slices are drawn in the pie's box and scaled to the picture, with a stroke 2 pixels wide.
            svg.Open("g", ("transform", FormattableString.Invariant(
                $"translate({left:0.##} {top + (roomHeight - diameter) / 2:0.##}) scale({scale:0.####})")));
            foreach (var place in shown)
            {
                var (color, repeat) = (svg.Color(SliceColor(place, rows[place])), IsRepeat(place, rows[place]));
                svg.Element("path", ("d", rows[place].Slice!.Path),
                    ("fill", repeat ? svg.Color(ChartSvg.Tint(ChartSvg.Slot(place))) : color),
                    ("stroke", repeat ? color : svg.Color(ChartSvg.Surface)), ("stroke-width", 2 / scale),
                    ("stroke-linejoin", "round"));
            }

            svg.Close("g");
            if (Donut && CenterText is not null)
            {
                DrawCenter(svg, left + diameter / 2, top + roomHeight / 2, diameter * CenterWidth);
            }
        }

        var legendLeft = left + diameter + LegendGap;
        var y = top + Math.Max(0, (roomHeight - shown.Count * line) / 2);
        foreach (var place in shown)
        {
            var (color, repeat) = (svg.Color(SliceColor(place, rows[place])), IsRepeat(place, rows[place]));
            svg.Element("rect", ("x", legendLeft + 1), ("y", y + (line - 12) / 2 + 1), ("width", 10d),
                ("height", 10d), ("fill", repeat ? svg.Color(ChartSvg.Tint(ChartSvg.Slot(place))) : color),
                ("stroke", repeat ? color : null), ("stroke-width", repeat ? 2d : null));
            var label = rows[place].Label;
            var x = legendLeft + 12 + ChartSvg.Gap;
            svg.Label(x, y + line / 2, label, ChartSvg.TextSize, ChartSvg.Text, middle: true);
            svg.Label(x + ChartSvg.TextWidth(label + " ", ChartSvg.TextSize), y + line / 2, rows[place].Share,
                ChartSvg.TextSize, ChartSvg.Muted, middle: true);
            y += line;
        }
    }

    // A donut's words, each line centered, the first larger and in bold, the lines together centered on the pie's.
    private void DrawCenter(ChartSvg svg, double x, double middle, double room)
    {
        var lines = CenterLines();
        var y = middle - (ChartSvg.TitleSize + (lines.Length - 1) * ChartSvg.TextSize) * ChartSvg.Leading / 2;
        for (var line = 0; line < lines.Length; line++)
        {
            var size = line == 0 ? ChartSvg.TitleSize : ChartSvg.TextSize;
            svg.Label(x, y + size * ChartSvg.Leading / 2, ChartSvg.Fit(lines[line], room, size), size, ChartSvg.Text,
                "middle", middle: true, bold: line == 0);
            y += size * ChartSvg.Leading;
        }
    }

    // A slice's color as CSS: its tone's, or the one its item's place gives it.
    private static string SliceColor(int place, Row row) =>
        row.Tone is { } tone ? ChartSvg.ToneColor(tone) : ChartSvg.Slot(place);
}
