using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// The colors, the font and the direction a chart's picture is drawn with, as the page shows them: each CSS color the
// picture asked for, such as "var(--tb-chart-series-1)", with what it resolved to in the page's theme and palette.
internal sealed record ChartStyle(IReadOnlyDictionary<string, string> Colors, string Font, bool RightToLeft);

// A chart written as one standalone SVG picture, in pixels, for an app to save or to turn into a PNG. A custom
// property means nothing outside the page, so the browser resolves every color first, and text widths are estimated,
// since nothing is measured. Right to left, the picture is its left-to-right layout mirrored, as the stylesheet mirrors
// the chart: its shapes are in groups flipped side to side, and its text is upright at the mirrored place, where
// direction="rtl" puts a text's start at its right end.
internal sealed class ChartSvg
{
    // The largest picture on either side: 4096 by 4096 is the largest canvas every browser draws a PNG on.
    public const int MaxSize = 4096;

    public const double Margin = 16;
    public const double TitleSize = 16;
    public const double TextSize = 12;

    // The room between the picture's rows, and between a label and what it names.
    public const double Gap = 8;

    // The height of a line of text, as a share of its size.
    public const double Leading = 1.4;

    public const string Surface = "var(--tb-color-surface)";
    public const string Text = "var(--tb-color-text)";
    public const string Muted = "var(--tb-color-text-muted)";

    private const string Script = "./_content/Trailblazor/chart-picture.js";

    // On Blazor Server the browser could send anything, so the server caps the PNG well above what a chart makes.
    private const long MaxPngSize = 20_000_000;

    // About how wide a letter is, as a share of the text's size, a little wide so that labels don't run together.
    private const double LetterWidth = 0.6;

    // A series past the eighth is a tint of its color inside an outline of it.
    private const int RepeatTint = 30;

    private readonly StringBuilder _svg = new();
    private readonly ChartStyle _style;
    private bool _flipped;

    public ChartSvg(int width, int height, ChartStyle style, string? title, string? description)
    {
        (Width, Height, _style) = (width, height, style);
        _svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" ")
            .Append(CultureInfo.InvariantCulture, $"height=\"{height}\" viewBox=\"0 0 {width} {height}\" ")
            .Append(CultureInfo.InvariantCulture, $"font-family=\"{Encode(style.Font)}\"")
            .Append(style.RightToLeft ? " direction=\"rtl\">" : ">");
        if (!string.IsNullOrWhiteSpace(title))
        {
            _svg.Append("<title>").Append(Encode(title)).Append("</title>");
        }

        if (!string.IsNullOrWhiteSpace(description))
        {
            _svg.Append("<desc>").Append(Encode(description)).Append("</desc>");
        }

        Element("rect", ("width", width), ("height", height), ("fill", Color(Surface)));
    }

    public double Width { get; }

    public double Height { get; }

    // The CSS colors every picture may use, besides a series' own Color: the surface, the text, the grid lines, the
    // eight series colors with their tints, and the tones' colors.
    public static IEnumerable<string> ThemeColors => [Surface, Text, Muted, "var(--tb-border-subtle)",
        "var(--tb-border-strong)", .. Enumerable.Range(0, 8).SelectMany(slot => new[] { Slot(slot), Tint(Slot(slot)) }),
        .. Enum.GetValues<Tone>().Select(ToneColor)];

    // The color of the eighth series or before, from 0 for the first.
    public static string Slot(int slot) => $"var(--tb-chart-series-{slot % 8 + 1})";

    public static string ToneColor(Tone tone) => $"var(--tb-color-{tone.ToString().ToLowerInvariant()}-text)";

    public static string Tint(string color) => $"color-mix(in srgb, {color} {RepeatTint}%, {Surface})";

    // Throws for a picture with no pixels, or larger than a browser draws.
    public static void CheckSize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, MaxSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, MaxSize);
    }

    // Asks the browser for each color as the element shows it, and for the element's font and direction.
    public static async Task<ChartStyle> StyleAsync(JsModuleLoader modules, ElementReference element,
        IEnumerable<string> colors)
    {
        var module = await modules.ImportOnceAsync(Script);
        var resolved = await module.InvokeAsync<Dictionary<string, string>?>("resolveColors", element,
            colors.Distinct().ToArray());
        var font = await module.InvokeAsync<string?>("fontFamily", element);
        var direction = await module.InvokeAsync<string?>("direction", element);
        return new(resolved ?? [], string.IsNullOrWhiteSpace(font) ? "sans-serif" : font, direction == "rtl");
    }

    // The browser draws the picture on a canvas of its size and returns the canvas as a PNG.
    public static async Task<byte[]> ToPngAsync(JsModuleLoader modules, string svg, int width, int height)
    {
        var module = await modules.ImportOnceAsync(Script);
        try
        {
            return await module.InvokeBlobAsync("toPng", MaxPngSize, CancellationToken.None, svg, width, height);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new InvalidOperationException(
                $"The chart's PNG is larger than the {MaxPngSize:N0} bytes the chart reads.", exception);
        }
    }

    // A color the browser resolved, or the CSS as given when it resolved none.
    public string Color(string css) => _style.Colors.TryGetValue(css, out var resolved) ? resolved : css;

    public static double TextWidth(string text, double size) => text.Length * size * LetterWidth;

    // The text, cut short with an ellipsis when it is wider than the room.
    public static string Fit(string text, double room, double size)
    {
        if (TextWidth(text, size) <= room)
        {
            return text;
        }

        var letters = (int)(room / (size * LetterWidth)) - 1;
        return letters <= 0 ? "" : string.Concat(text.AsSpan(0, letters), "…");
    }

    // An element with no content. A null attribute is left out, and a number is written in pixels to a hundredth.
    public void Element(string name, params (string Name, object? Value)[] attributes)
    {
        Flip(true);
        _svg.Append('<').Append(name);
        Attributes(attributes);
        _svg.Append("/>");
    }

    // A line of text whose baseline is at y, or whose middle is when `middle` is set.
    public void Label(double x, double y, string text, double size, string color, string anchor = "start",
        bool middle = false, bool bold = false)
    {
        Flip(false);
        _svg.Append("<text");
        Attributes([("x", _style.RightToLeft ? Width - x : x), ("y", y), ("dy", middle ? "0.35em" : null),
            ("font-size", size), ("font-weight", bold ? "600" : null),
            ("text-anchor", anchor == "start" ? null : anchor), ("fill", Color(color))]);
        _svg.Append('>').Append(Encode(text)).Append("</text>");
    }

    // The picture's title in bold at its top left, if it has one; returns where what comes under it starts.
    public double Title(string? title)
    {
        if (title is null)
        {
            return Margin;
        }

        Label(Margin, Margin + TitleSize, title, TitleSize, Text, bold: true);
        return Margin + TitleSize * Leading + Gap;
    }

    // A message, such as the chart's empty text, centered in the room under top.
    public void Message(double top, string message) =>
        Label(Width / 2, (top + Height) / 2, message, TextSize, Muted, "middle", middle: true);

    // A group of shapes. Text never goes inside one: right to left, a label closes the flip group first, and that </g>
    // would close this group instead.
    public void Open(string name, params (string Name, object? Value)[] attributes)
    {
        Flip(true);
        _svg.Append('<').Append(name);
        Attributes(attributes);
        _svg.Append('>');
    }

    public void Close(string name) => _svg.Append("</").Append(name).Append('>');

    // A rectangle with each corner rounded by its own radius, clockwise from the top left; 0 leaves one square.
    public static string RoundedBox(double x, double y, double width, double height, double topLeft, double topRight,
        double bottomRight, double bottomLeft) => string.Create(CultureInfo.InvariantCulture,
        $"M{N(x + topLeft)} {N(y)}H{N(x + width - topRight)}A{N(topRight)} {N(topRight)} 0 0 1 {N(x + width)} "
        + $"{N(y + topRight)}V{N(y + height - bottomRight)}A{N(bottomRight)} {N(bottomRight)} 0 0 1 "
        + $"{N(x + width - bottomRight)} {N(y + height)}H{N(x + bottomLeft)}A{N(bottomLeft)} {N(bottomLeft)} 0 0 1 "
        + $"{N(x)} {N(y + height - bottomLeft)}V{N(y + topLeft)}A{N(topLeft)} {N(topLeft)} 0 0 1 {N(x + topLeft)} "
        + $"{N(y)}Z");

    // Path data on ChartPath's 10,000 grid, rescaled to pixels: a stroke stretched with the grid would be stretched
    // too, and not every program that opens an SVG prevents that. ChartPath writes only M, L, H, V, C and Z, so a
    // number's command and its position after it say whether it runs across or down, and only an upper-case command's
    // numbers are points that need the plot's offset.
    public static string ScalePath(string path, double left, double top, double width, double height)
    {
        var (scaleX, scaleY) = (width / ChartPath.Grid, height / ChartPath.Grid);
        var scaled = new StringBuilder();
        var (command, place, at) = ('M', 0, 0);
        while (at < path.Length)
        {
            if (char.IsLetter(path[at]))
            {
                (command, place) = (path[at], 0);
                scaled.Append(path[at++]);
                continue;
            }

            var end = at + 1;
            while (end < path.Length && (char.IsDigit(path[end]) || path[end] == '.'))
            {
                end++;
            }

            var number = double.Parse(path.AsSpan(at, end - at), CultureInfo.InvariantCulture);
            var across = command is 'H' or 'h' || (command is not ('V' or 'v') && place % 2 == 0);
            var offset = char.IsUpper(command) ? (across ? left : top) : 0;
            scaled.Append(place > 0 ? " " : "").Append(N(number * (across ? scaleX : scaleY) + offset));
            (place, at) = (place + 1, end);
            while (at < path.Length && path[at] == ' ')
            {
                at++;
            }
        }

        return scaled.ToString();
    }

    public override string ToString() =>
        new StringBuilder().Append(_svg).Append(_flipped ? "</g>" : "").Append("</svg>").ToString();

    // Right to left, opens a group that flips the shapes after it side to side, or closes it before text.
    private void Flip(bool shapes)
    {
        if (_style.RightToLeft && shapes != _flipped)
        {
            _svg.Append(shapes ? $"<g transform=\"matrix(-1 0 0 1 {N(Width)} 0)\">" : "</g>");
            _flipped = shapes;
        }
    }

    private void Attributes((string Name, object? Value)[] attributes)
    {
        foreach (var (name, value) in attributes)
        {
            var text = value switch
            {
                null => null,
                double number => N(number),
                int number => number.ToString(CultureInfo.InvariantCulture),
                _ => Encode(value.ToString() ?? ""),
            };
            if (text is not null)
            {
                _svg.Append(' ').Append(name).Append("=\"").Append(text).Append('"');
            }
        }
    }

    // Adding zero turns a rounded "-0" into "0".
    private static string N(double value) => (Math.Round(value, 2) + 0d).ToString(CultureInfo.InvariantCulture);

    private static string Encode(string text) => WebUtility.HtmlEncode(text);
}
