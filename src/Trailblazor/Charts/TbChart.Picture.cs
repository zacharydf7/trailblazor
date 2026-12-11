namespace Trailblazor;

public partial class TbChart<TItem>
{
    private static readonly double PictureLine = ChartSvg.TextSize * ChartSvg.Leading;

    /// <summary>The chart as a standalone SVG picture, for a report, an email or a slide: its title, legend, axes,
    /// marks, values on marks and reference lines and bands, as text and shapes in the colors the page shows now, light
    /// or dark and in the current palette. Hidden series are left out, and a zoomed chart shows its view. The picture
    /// names the page's fonts, and a web font the page loads is drawn only where it is installed; elsewhere the next
    /// font in the list is. The picture's <c>title</c> is the chart's <see cref="Title"/>, or else its
    /// <see cref="AriaLabel"/>, and its <c>desc</c> is what screen readers hear for the drawing, such as "Bar chart:
    /// Rescues". Right to left, the picture is mirrored as the chart is: the marks run from the right, the labels
    /// up the plot's side are at its right, and the text stays upright. It needs an interactive page, since the browser
    /// resolves the colors and the direction. <paramref name="width"/> and <paramref name="height"/> are in pixels,
    /// from 1 to 4096; a size outside that throws an <see cref="ArgumentOutOfRangeException"/>.</summary>
    /// <param name="width">How wide the picture is, in pixels, from 1 to 4096.</param>
    /// <param name="height">How high the picture is, in pixels, from 1 to 4096.</param>
    /// <exception cref="ArgumentOutOfRangeException">The width or the height is below 1 or above 4096.</exception>
    public async Task<string> ToSvgAsync(int width, int height)
    {
        ChartSvg.CheckSize(width, height);
        var style = await ChartSvg.StyleAsync(Modules, _plot,
            [.. ChartSvg.ThemeColors, .. _parts.Select(part => part.Color).OfType<string>()]);
        var plan = Plan();
        var svg = new ChartSvg(width, height, style, Title ?? AriaLabel, Summary());
        DrawPicture(svg, plan);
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

    // From the top: the title, the legend, the axes' titles, the plot with the value axis's labels beside it, the
    // labels along its base, and the title under them.
    private void DrawPicture(ChartSvg svg, ChartPlan plan)
    {
        var top = svg.Title(Title);
        if (_parts.Count > 1 && _parts.Any(part => !part.IsHidden))
        {
            top = PictureLegend(svg, top) + ChartSvg.Gap;
        }

        if (plan.Places.Count == 0 || _parts.Count == 0 || plan.Series.All(one => one.Hidden))
        {
            var message = plan.Places.Count == 0 || _parts.Count == 0 ? Labels.Empty ?? Localizer[TbStrings.ChartEmpty]
                : Labels.AllHidden ?? Localizer[TbStrings.ChartAllHidden];
            svg.Message(top, message);
            return;
        }

        List<(double At, string Text, int Stride)> values = [.. ValueLabels(plan.ValueTicks)];
        List<(double At, string Text, int Stride)> names = [.. plan.Labels];
        var (side, below) = Horizontal ? (names, values) : (values, names);
        var twoAxes = plan.OppositeTicks is not null;
        List<(double At, string Text, int Stride)> opposite = twoAxes ? [.. ValueLabels(plan.OppositeTicks!)] : [];
        var onMarks = ValueLabelsOnMarks(plan);
        var longestValue = onMarks.Count == 0 ? 0
            : onMarks.Max(label => ChartSvg.TextWidth(label.Text, ChartSvg.TextSize)) + ChartSvg.Gap / 2;

        if (twoAxes && !Horizontal)
        {
            PictureAxisTitle(svg, ChartSvg.Margin, top, false, Axes.Y!.Title!, "start");
            PictureAxisTitle(svg, svg.Width - ChartSvg.Margin, top, true, Axes.Opposite!.Title!, "end");
            top += PictureLine + ChartSvg.Gap / 2;
        }
        else if ((Horizontal ? Axes.X?.Title : Axes.Y?.Title) is { } sideTitle)
        {
            svg.Label(ChartSvg.Margin, top + PictureLine / 2, sideTitle, ChartSvg.TextSize, ChartSvg.Muted,
                middle: true);
            top += PictureLine + ChartSvg.Gap / 2;
        }

        if (twoAxes && Horizontal)
        {
            PictureAxisTitle(svg, svg.Width / 2, top, true, Axes.Opposite!.Title!, "middle");
            top += PictureLine * 2 + ChartSvg.Gap / 2;
        }

        // Room for the labels of the marks that reach the plot's ends, as the chart keeps, or else for the top half of
        // the label at the plot's top.
        var (aboveRoom, belowRoom) = Horizontal ? (0d, 0d)
            : (onMarks.Any(label => label.Side != ValueSide.Middle) ? PictureLine : 0,
                onMarks.Any(label => label.Side == ValueSide.Below) ? PictureLine : 0);
        top += Math.Max(aboveRoom, PictureLine / 2);
        var bottom = svg.Height - ChartSvg.Margin;
        if ((Horizontal ? Axes.Y?.Title : Axes.X?.Title) is { } baseTitle)
        {
            if (Horizontal && twoAxes)
            {
                PictureAxisTitle(svg, svg.Width / 2, bottom - PictureLine, false, baseTitle, "middle");
            }
            else
            {
                svg.Label(svg.Width / 2, bottom - PictureLine / 2, baseTitle, ChartSvg.TextSize, ChartSvg.Muted,
                    "middle", middle: true);
            }

            bottom -= PictureLine + ChartSvg.Gap / 2;
        }

        bottom -= PictureLine + ChartSvg.Gap / 2 + belowRoom;
        var sideWidth = side.Count == 0 ? 0 : side.Max(label => ChartSvg.TextWidth(label.Text, ChartSvg.TextSize));
        // A horizontal chart's names have up to two fifths of the picture's width, and a longer one is cut short.
        sideWidth = Horizontal ? Math.Min(sideWidth, (svg.Width - ChartSvg.Margin * 2) * 0.4) : sideWidth;
        var labelsEnd = ChartSvg.Margin + sideWidth;
        var left = labelsEnd + ChartSvg.Gap;
        var right = svg.Width - ChartSvg.Margin;
        if (twoAxes && !Horizontal)
        {
            right -= opposite.Count == 0 ? 0
                : opposite.Max(label => ChartSvg.TextWidth(label.Text, ChartSvg.TextSize)) + ChartSvg.Gap;
        }

        if (Horizontal)
        {
            left += onMarks.Any(label => label.Side == ValueSide.Below) ? longestValue : 0;
            right -= onMarks.Any(label => label.Side == ValueSide.Above) ? longestValue : 0;
        }

        var plot = new PicturePlot(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        DrawPictureMarks(svg, plan, plot);
        DrawPictureValues(svg, onMarks, plot);
        DrawPictureReferences(svg, plan, plot);

        // The labels up the plot's side, along its base, and of a second value axis.
        var sideStride = Horizontal ? PictureStride(side, plot.Height, PictureLine) : 1;
        foreach (var label in side.Where(label => label.Stride >= sideStride))
        {
            svg.Label(labelsEnd, plot.Y(label.At), ChartSvg.Fit(label.Text, sideWidth, ChartSvg.TextSize),
                ChartSvg.TextSize, ChartSvg.Muted, "end", middle: true);
        }

        PictureRow(svg, below, plot, plot.Top + plot.Height + belowRoom + ChartSvg.Gap / 2 + ChartSvg.TextSize);
        if (twoAxes && Horizontal)
        {
            PictureRow(svg, opposite, plot, plot.Top - ChartSvg.Gap / 2);
        }
        else if (twoAxes)
        {
            foreach (var label in opposite)
            {
                svg.Label(right + ChartSvg.Gap, plot.Y(label.At), label.Text, ChartSvg.TextSize, ChartSvg.Muted,
                    middle: true);
            }
        }
    }

    // The plot's box in the picture, in pixels, with a share of the plot from its left or top as a place in it.
    private readonly record struct PicturePlot(double Left, double Top, double Width, double Height)
    {
        public double X(double share) => Left + share * Width;

        public double Y(double share) => Top + share * Height;
    }

    // The grid, the reference bands, the series and the reference lines, in the order the chart draws them.
    private void DrawPictureMarks(ChartSvg svg, ChartPlan plan, PicturePlot plot)
    {
        var tones = ItemTones(plan, plan.Places.Count <= MostMarkers);
        var surface = svg.Color(ChartSvg.Surface);
        foreach (var tick in plan.ValueTicks)
        {
            var (from, to) = (Turn(0, tick.Y), Turn(1, tick.Y));
            svg.Element("line", ("x1", plot.X(from.X)), ("y1", plot.Y(from.Y)), ("x2", plot.X(to.X)),
                ("y2", plot.Y(to.Y)), ("stroke", svg.Color(tick.Zero ? "var(--tb-border-strong)"
                    : "var(--tb-border-subtle)")), ("stroke-width", 1d));
        }

        var references = PlaceReferences(plan);
        foreach (var band in references.Where(one => one.Band && one.Drawn))
        {
            var box = Box(band);
            svg.Element("rect", ("x", plot.X(box.X)), ("y", plot.Y(box.Y)), ("width", box.Width * plot.Width),
                ("height", box.Height * plot.Height), ("fill", svg.Color(ReferenceColor(band.Reference))),
                ("fill-opacity", 0.14));
        }

        for (var index = 0; index < _parts.Count; index++)
        {
            if (_parts[index].Filled && !plan.Series[index].Hidden)
            {
                svg.Element("path", ("d", ChartSvg.ScalePath(plan.Series[index].Fill, plot.Left, plot.Top, plot.Width,
                    plot.Height)), ("fill", svg.Color(SeriesColor(index))), ("fill-opacity", 0.2));
            }
        }

        for (var index = 0; index < _parts.Count; index++)
        {
            var drawn = plan.Series[index];
            for (var place = 0; place < drawn.Marks.Count && drawn.Bars && !drawn.Hidden; place++)
            {
                if (drawn.Marks[place] is { } bar)
                {
                    PictureBar(svg, plot, bar, tones[index]?[place] is { } tone ? ChartSvg.ToneColor(tone) : null,
                        index);
                }
            }
        }

        // A bar inside a stack ends where the next one starts, and a line in the surface's color parts them.
        foreach (var bar in plan.Series.SelectMany(drawn => drawn.Marks).OfType<ChartBar>()
            .Where(bar => bar is { End: ChartBarEnd.None, Height: > 0 }))
        {
            var end = bar.Up ? bar.Y : bar.Y + bar.Height;
            var (from, to) = (Turn(bar.X, end), Turn(bar.X + bar.Width, end));
            svg.Element("line", ("x1", plot.X(from.X)), ("y1", plot.Y(from.Y)), ("x2", plot.X(to.X)),
                ("y2", plot.Y(to.Y)), ("stroke", surface), ("stroke-width", 2d));
        }

        for (var index = 0; index < _parts.Count; index++)
        {
            var drawn = plan.Series[index];
            if (!drawn.Bars && !drawn.Hidden && !_parts[index].Dots)
            {
                svg.Element("path", ("d", ChartSvg.ScalePath(drawn.Path, plot.Left, plot.Top, plot.Width,
                    plot.Height)), ("fill", "none"), ("stroke", svg.Color(SeriesColor(index))), ("stroke-width", 2d),
                    ("stroke-linejoin", "round"), ("stroke-linecap", "round"),
                    ("stroke-dasharray", IsRepeat(index) ? "6 4" : null));
            }
        }

        for (var index = 0; index < _parts.Count; index++)
        {
            var drawn = plan.Series[index];
            var dots = _parts[index].Dots;
            if (drawn.Hidden || drawn.Bars || !(dots || (_parts[index].HasMarkers ?? plan.Places.Count <= MostMarkers)))
            {
                continue;
            }

            for (var place = 0; place < drawn.Points.Count; place++)
            {
                if (drawn.Points[place] is { } at)
                {
                    var tone = tones[index]?[place];
                    PictureDot(svg, dots ? ShapeOf(index) : 0, plot.X(at.X), plot.Y(at.Y),
                        tone is { } own ? ChartSvg.ToneColor(own) : SeriesColor(index),
                        tone is null && IsRepeat(index));
                }
            }
        }

        foreach (var line in references.Where(one => !one.Band && one.Drawn))
        {
            var (from, to) = Ends(line);
            svg.Element("line", ("x1", plot.X(from.X)), ("y1", plot.Y(from.Y)), ("x2", plot.X(to.X)),
                ("y2", plot.Y(to.Y)), ("stroke", svg.Color(ReferenceColor(line.Reference))), ("stroke-width", 1.5),
                ("stroke-dasharray", "5 3"));
        }
    }

    // A bar, with the end that shows its value rounded as the chart rounds it.
    private void PictureBar(ChartSvg svg, PicturePlot plot, ChartBar bar, string? tone, int index)
    {
        var box = Box(bar);
        var (x, y, width, height) = (plot.X(box.X), plot.Y(box.Y), box.Width * plot.Width, box.Height * plot.Height);
        var round = Math.Min(4, Math.Min(width, height) / 2);
        var (topLeft, topRight, bottomRight, bottomLeft) = (bar.End, Horizontal) switch
        {
            (ChartBarEnd.Top, false) => (round, round, 0d, 0d),
            (ChartBarEnd.Bottom, false) => (0d, 0d, round, round),
            (ChartBarEnd.Top, true) => (0d, round, round, 0d),
            (ChartBarEnd.Bottom, true) => (round, 0d, 0d, round),
            _ => (0d, 0d, 0d, 0d),
        };
        var repeat = tone is null && IsRepeat(index);
        var color = svg.Color(tone ?? SeriesColor(index));
        svg.Element("path", ("d", ChartSvg.RoundedBox(x, y, width, height, topLeft, topRight, bottomRight, bottomLeft)),
            ("fill", repeat ? svg.Color(ChartSvg.Tint(SeriesColor(index))) : color),
            ("stroke", repeat ? color : null), ("stroke-width", repeat ? 2d : null));
    }

    // A scatter series' mark, or a line's marker, centered on its spot: a circle, a square, a diamond or a ring.
    private static void PictureDot(ChartSvg svg, int shape, double x, double y, string css, bool repeat)
    {
        var (color, surface) = (svg.Color(css), svg.Color(ChartSvg.Surface));
        var (fill, stroke) = repeat ? (svg.Color(ChartSvg.Tint(css)), color) : (color, surface);
        switch (shape % 4)
        {
            case 1 or 2:
                svg.Element("rect", ("x", x - 4), ("y", y - 4), ("width", 8d), ("height", 8d), ("fill", fill),
                    ("stroke", stroke), ("stroke-width", 2d),
                    ("transform", shape % 4 == 2 ? FormattableString.Invariant($"rotate(45 {x:0.##} {y:0.##})")
                        : null));
                break;
            case 3:
                svg.Element("circle", ("cx", x), ("cy", y), ("r", 3d), ("fill", surface), ("stroke", color),
                    ("stroke-width", 2d), ("stroke-dasharray", repeat ? "2 2" : null));
                break;
            default:
                svg.Element("circle", ("cx", x), ("cy", y), ("r", 4d), ("fill", fill), ("stroke", stroke),
                    ("stroke-width", 2d));
                break;
        }
    }

    // Each value written on its mark, as the chart writes it: a series' labels show only while its marks leave
    // room for its longest one, and a label in a stack only while its bar is as long as it and a line of text thick.
    private void DrawPictureValues(ChartSvg svg, List<ValueLabel> labels, PicturePlot plot)
    {
        var letter = ChartSvg.TextWidth("0", ChartSvg.TextSize);
        foreach (var label in labels)
        {
            var width = ChartSvg.TextWidth(label.Text, ChartSvg.TextSize);
            var (along, across) = Horizontal ? (plot.Height, plot.Width) : (plot.Width, plot.Height);
            var fits = label.Side == ValueSide.Middle
                ? label.Wide * along >= (Horizontal ? PictureLine : width)
                    && label.High * across >= (Horizontal ? width : PictureLine)
                : Horizontal ? label.Wide * along >= PictureLine : label.Wide * along >= label.Chars * letter;
            if (!fits)
            {
                continue;
            }

            var (x, y) = Turn(label.X, label.Y);
            var (left, top) = (plot.X(x), plot.Y(y));
            var gap = ChartSvg.Gap / 2;
            switch (label.Side, Horizontal)
            {
                case (ValueSide.Middle, _):
                    svg.Label(left, top, label.Text, ChartSvg.TextSize, ChartSvg.Text, "middle", middle: true);
                    break;
                case (ValueSide.Above, true):
                    svg.Label(left + gap, top, label.Text, ChartSvg.TextSize, ChartSvg.Text, middle: true);
                    break;
                case (ValueSide.Below, true):
                    svg.Label(left - gap, top, label.Text, ChartSvg.TextSize, ChartSvg.Text, "end", middle: true);
                    break;
                case (ValueSide.Below, false):
                    svg.Label(left, top + gap + ChartSvg.TextSize, label.Text, ChartSvg.TextSize, ChartSvg.Text,
                        "middle");
                    break;
                default:
                    // A point's label is clear of its marker, and one on the plot's edge starts or ends there.
                    var anchor = ValueEdge(label) switch { "start" => "start", "end" => "end", _ => "middle" };
                    svg.Label(left, top - (label.Side == ValueSide.Point ? gap * 2 : gap), label.Text,
                        ChartSvg.TextSize, ChartSvg.Text, anchor);
                    break;
            }
        }
    }

    // Each drawn reference's text on a patch of the surface's color: at the plot's end over a line that runs across
    // it, or under one near the plot's top and inside a band; beside one that runs up it, at the plot's bottom for a
    // line and its top for a band.
    private void DrawPictureReferences(ChartSvg svg, ChartPlan plan, PicturePlot plot)
    {
        foreach (var placed in PlaceReferences(plan).Where(one => one.Drawn))
        {
            var text = ChartSvg.Fit(placed.PlotText, plot.Width - ChartSvg.Gap, ChartSvg.TextSize);
            var width = ChartSvg.TextWidth(text, ChartSvg.TextSize) + ChartSvg.Gap;
            double x, y;
            if (!RunsUp(placed))
            {
                x = plot.Left + plot.Width - width;
                y = plot.Y(Top(placed)) - (TextUnder(placed) ? 0 : PictureLine);
            }
            else
            {
                var (from, to) = placed.Band ? (Box(placed).X, Box(placed).X + Box(placed).Width)
                    : (Ends(placed).From.X, Ends(placed).From.X);
                x = placed.Low > 0.5 ? plot.X(to) - width : plot.X(from);
                y = placed.Band ? plot.Top : plot.Top + plot.Height - PictureLine;
            }

            svg.Element("rect", ("x", x), ("y", y), ("width", width), ("height", PictureLine),
                ("fill", svg.Color(ChartSvg.Surface)), ("fill-opacity", 0.85));
            svg.Label(x + ChartSvg.Gap / 2, y + PictureLine / 2, text, ChartSvg.TextSize, ChartSvg.Text, middle: true);
        }
    }

    // The legend: each shown series' key and name, in rows as wide as the picture.
    private double PictureLegend(ChartSvg svg, double top)
    {
        var (x, y) = (ChartSvg.Margin, top);
        for (var index = 0; index < _parts.Count; index++)
        {
            if (_parts[index].IsHidden)
            {
                continue;
            }

            var keyWidth = KeyWidth(index);
            var width = keyWidth + ChartSvg.Gap / 2 + ChartSvg.TextWidth(_parts[index].Name, ChartSvg.TextSize);
            if (x > ChartSvg.Margin && x + width > svg.Width - ChartSvg.Margin)
            {
                (x, y) = (ChartSvg.Margin, y + PictureLine + ChartSvg.Gap / 2);
            }

            PictureKey(svg, index, x, y + (PictureLine - 12) / 2);
            svg.Label(x + keyWidth + ChartSvg.Gap / 2, y + PictureLine / 2, _parts[index].Name, ChartSvg.TextSize,
                ChartSvg.Text, middle: true);
            x += width + ChartSvg.Gap * 2;
        }

        return y + PictureLine;
    }

    // How wide a series' key is: a bar's or a dot's is a 12 pixel square, and a line's is twice as wide.
    private double KeyWidth(int index) => _parts[index].Bars || _parts[index].Dots ? 12 : 24;

    // A series' key, drawn as its marks are, in a box 12 high whose top left is at x, y.
    private void PictureKey(ChartSvg svg, int index, double x, double y)
    {
        var part = _parts[index];
        var (css, repeat) = (SeriesColor(index), IsRepeat(index));
        var color = svg.Color(css);
        if (part.Dots)
        {
            PictureDot(svg, ShapeOf(index), x + 6, y + 6, css, repeat);
        }
        else if (part.Bars)
        {
            svg.Element("rect", ("x", x + 1), ("y", y + 1), ("width", 10d), ("height", 10d),
                ("fill", repeat ? svg.Color(ChartSvg.Tint(css)) : color), ("stroke", repeat ? color : null),
                ("stroke-width", repeat ? 2d : null));
        }
        else
        {
            var lineY = part.Filled ? y + 3 : y + 6;
            if (part.Filled)
            {
                svg.Element("rect", ("x", x + 1), ("y", y + 3), ("width", 22d), ("height", 9d), ("fill", color),
                    ("fill-opacity", 0.2));
            }

            svg.Element("line", ("x1", x + 1), ("y1", lineY), ("x2", x + 23), ("y2", lineY), ("stroke", color),
                ("stroke-width", 2d), ("stroke-linecap", "round"), ("stroke-dasharray", repeat ? "6 4" : null));
        }
    }

    // A value axis's title with the keys of the shown series that read against it, so they aren't told by color
    // alone, as a chart with two value axes writes it.
    private void PictureAxisTitle(ChartSvg svg, double x, double top, bool opposite, string title, string anchor)
    {
        List<int> keyed = [.. Enumerable.Range(0, _parts.Count)
            .Where(index => !_parts[index].IsHidden && _parts[index].OnOppositeAxis == opposite)];
        var keysWidth = keyed.Sum(index => KeyWidth(index) + ChartSvg.Gap / 2);
        var width = keysWidth + ChartSvg.TextWidth(title, ChartSvg.TextSize);
        var start = anchor switch { "end" => x - width, "middle" => x - width / 2, _ => x };
        foreach (var index in keyed)
        {
            PictureKey(svg, index, start, top + (PictureLine - 12) / 2);
            start += KeyWidth(index) + ChartSvg.Gap / 2;
        }

        svg.Label(start, top + PictureLine / 2, title, ChartSvg.TextSize, ChartSvg.Muted, middle: true);
    }

    // A row of labels along the plot, thinned evenly as the chart thins them so that none run together. A label on
    // the plot's edge starts or ends there instead of centering on it, and one centered on its mark is left out when
    // half of it is wider than the room between its mark and either end of the plot.
    private static void PictureRow(ChartSvg svg, List<(double At, string Text, int Stride)> labels, PicturePlot plot,
        double baseline)
    {
        var room = labels.Count == 0 ? 0
            : labels.Max(label => ChartSvg.TextWidth(label.Text, ChartSvg.TextSize)) + ChartSvg.Gap;
        var stride = PictureStride(labels, plot.Width, room);
        foreach (var label in labels.Where(label => label.Stride >= stride))
        {
            var anchor = label.At <= 0 ? "start" : label.At >= 1 ? "end" : "middle";
            var half = ChartSvg.TextWidth(label.Text, ChartSvg.TextSize) / 2;
            if (anchor == "middle" && Math.Min(label.At, 1 - label.At) * plot.Width < half)
            {
                continue;
            }

            svg.Label(plot.X(label.At), baseline, label.Text, ChartSvg.TextSize, ChartSvg.Muted, anchor);
        }
    }

    // The fewest places apart, a power of two, that labels can be shown at and still each have this much room.
    private static int PictureStride(List<(double At, string Text, int Stride)> labels, double length, double room)
    {
        if (labels.Count < 2)
        {
            return 1;
        }

        var gap = labels.Zip(labels.Skip(1), (one, next) => Math.Abs(next.At - one.At)).Min() * length;
        var stride = 1;
        while (stride < labels.Count && stride * gap < room)
        {
            stride *= 2;
        }

        return stride;
    }

    // A series' color as CSS: its own, its tone's, or the one its position gives it.
    private string SeriesColor(int index) => _parts[index] switch
    {
        { Color: { } color } => color,
        { Tone: { } tone } => ChartSvg.ToneColor(tone),
        _ => ChartSvg.Slot(index),
    };

    private static string ReferenceColor(TbChartReference reference) =>
        reference.Tone is { } tone ? ChartSvg.ToneColor(tone) : ChartSvg.Muted;
}
