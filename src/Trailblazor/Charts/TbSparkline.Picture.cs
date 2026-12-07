namespace Trailblazor;

public partial class TbSparkline<TValue>
{
    // How far the drawing stays in from the picture's edges, so a line along one is drawn in full.
    private const double PictureInset = 1;

    /// <summary>The sparkline as a standalone SVG picture, for a report, an email or a slide, drawn to fill it in the
    /// color the page shows now, light or dark and in the current palette, on the surface's color. The picture's
    /// <c>title</c> is the sparkline's <see cref="AriaLabel"/>, and it has no <c>desc</c>. Right to left, it runs from
    /// the right, as the sparkline does. It needs an interactive page, since the browser resolves the colors and the
    /// direction. <paramref name="width"/> and <paramref name="height"/> are in pixels, from 1 to 4096; a size outside
    /// that throws an <see cref="ArgumentOutOfRangeException"/>.</summary>
    /// <param name="width">How wide the picture is, in pixels, from 1 to 4096.</param>
    /// <param name="height">How high the picture is, in pixels, from 1 to 4096.</param>
    /// <exception cref="ArgumentOutOfRangeException">The width or the height is below 1 or above 4096.</exception>
    public async Task<string> ToSvgAsync(int width, int height)
    {
        ChartSvg.CheckSize(width, height);
        var color = Color ?? (Tone is { } tone ? ChartSvg.ToneColor(tone) : ChartSvg.Slot(0));
        var style = await ChartSvg.StyleAsync(Modules, _picture, [ChartSvg.Surface, color]);
        var svg = new ChartSvg(width, height, style, Name, null);
        var drawing = Draw();
        var (left, top) = (PictureInset, PictureInset);
        var (across, down) = (Math.Max(0, width - PictureInset * 2), Math.Max(0, height - PictureInset * 2));
        foreach (var bar in drawing.Bars)
        {
            svg.Element("rect", ("x", left + bar.X * across), ("y", top + bar.Y * down), ("width", bar.Width * across),
                ("height", bar.Height * down), ("fill", svg.Color(color)));
        }

        if (drawing.Area.Length > 0)
        {
            svg.Element("path", ("d", ChartSvg.ScalePath(drawing.Area, left, top, across, down)),
                ("fill", svg.Color(color)), ("fill-opacity", 0.2));
        }

        if (drawing.Line.Length > 0)
        {
            svg.Element("path", ("d", ChartSvg.ScalePath(drawing.Line, left, top, across, down)), ("fill", "none"),
                ("stroke", svg.Color(color)), ("stroke-width", 1.5), ("stroke-linejoin", "round"),
                ("stroke-linecap", "round"));
        }

        return svg.ToString();
    }

    /// <summary>The picture <see cref="ToSvgAsync"/> writes, as a PNG image that the browser draws.
    /// <paramref name="width"/> and <paramref name="height"/> are in pixels, from 1 to 4096; a size outside that throws
    /// an <see cref="ArgumentOutOfRangeException"/>.</summary>
    /// <param name="width">How wide the image is, in pixels, from 1 to 4096.</param>
    /// <param name="height">How high the image is, in pixels, from 1 to 4096.</param>
    /// <exception cref="ArgumentOutOfRangeException">The width or the height is below 1 or above 4096.</exception>
    /// <exception cref="InvalidOperationException">The PNG is larger than the 20 MB the sparkline reads.</exception>
    public async Task<byte[]> ToPngAsync(int width, int height) =>
        await ChartSvg.ToPngAsync(Modules, await ToSvgAsync(width, height), width, height);
}
