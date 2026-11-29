using System.Globalization;
using System.Net;
using System.Text;

namespace Trailblazor;

/// <summary>A signature from a <see cref="TbSignaturePad"/>: the strokes drawn on it, in a space <see cref="Width"/>
/// wide and <see cref="SpaceHeight"/> high, whatever size the pad is shown at, or the name typed instead. Two signatures
/// are equal when their strokes, names and spaces are.</summary>
/// <param name="Strokes">Each stroke, in the order drawn.</param>
/// <param name="TypedName">The name typed instead of drawing, or null when the signature is drawn.</param>
public sealed record Signature(IReadOnlyList<SignatureStroke> Strokes, string? TypedName = null)
{
    /// <summary>How wide the space the strokes are drawn in is, for every signature.</summary>
    public const double Width = 600;

    /// <summary>The default <see cref="SpaceHeight"/>: how high the space the strokes are drawn in is unless the pad's
    /// <see cref="TbSignaturePad.SpaceHeight"/> gives another.</summary>
    public const double Height = 200;

    /// <summary>How high the space the strokes are drawn in is, beside its <see cref="Width"/> of 600, which sets the
    /// signature's shape: 200 (<see cref="Height"/>, the default) is 3:1, 300 is 2:1 and 600 is square. Must be
    /// positive. A signature with none, such as JSON stored without one, has the default.</summary>
    public double SpaceHeight
    {
        get;
        init => field = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(SpaceHeight), value,
            "A signature's space must be higher than 0.");
    } = Height;

    // The pen a signature is drawn with unless the app gives another.
    internal const string DefaultColor = "#000";
    internal const double DefaultStrokeWidth = 3;

    /// <summary>A signature with nothing drawn or typed.</summary>
    public static Signature Empty { get; } = new([]);

    /// <summary>Whether nothing is drawn and no name is typed.</summary>
    public bool IsEmpty => Strokes.Count == 0 && string.IsNullOrWhiteSpace(TypedName);

    /// <summary>The signature as an SVG image of its whole space, 600 wide and <see cref="SpaceHeight"/> high: the
    /// strokes as round-ended lines, or the typed name in a handwriting-style font.</summary>
    /// <param name="color">The color to draw in, as a plain CSS color such as <c>#1F3A93</c>, since a theme token or
    /// gradient means nothing outside the page. Defaults to black.</param>
    /// <param name="strokeWidth">How wide the strokes are, a positive number in the signature's space. Defaults to 3.
    /// </param>
    /// <param name="background">The color behind the signature, as a plain CSS color. Left null, it's transparent.
    /// </param>
    public string ToSvg(string color = DefaultColor, double strokeWidth = DefaultStrokeWidth, string? background = null)
    {
        var svg = new StringBuilder().Append(CultureInfo.InvariantCulture,
                $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {Width} {SpaceHeight}\" width=\"{Width}\" ")
            .Append(CultureInfo.InvariantCulture, $"height=\"{SpaceHeight}\">");
        if (!string.IsNullOrWhiteSpace(background))
        {
            svg.Append(CultureInfo.InvariantCulture,
                $"<rect width=\"{Width}\" height=\"{SpaceHeight}\" fill=\"{WebUtility.HtmlEncode(background)}\"/>");
        }

        var paint = WebUtility.HtmlEncode(color);
        if (!string.IsNullOrWhiteSpace(TypedName))
        {
            // The baseline sits 20 under the middle, so the name's letters look centered.
            svg.Append(CultureInfo.InvariantCulture, $"<text x=\"{Width / 2}\" y=\"{SpaceHeight / 2 + 20}\" ")
                .Append("text-anchor=\"middle\" ")
                .Append(CultureInfo.InvariantCulture, $"font-family=\"cursive\" font-size=\"48\" fill=\"{paint}\">")
                .Append(WebUtility.HtmlEncode(TypedName.Trim())).Append("</text>");
        }
        else
        {
            foreach (var stroke in Strokes)
            {
                svg.Append(CultureInfo.InvariantCulture, $"<path d=\"{stroke.PathData}\" fill=\"none\" stroke=\"{paint}\" ")
                    .Append(CultureInfo.InvariantCulture, $"stroke-width=\"{strokeWidth}\" stroke-linecap=\"round\" ")
                    .Append("stroke-linejoin=\"round\"/>");
            }
        }

        return svg.Append("</svg>").ToString();
    }

    /// <summary>Whether the other signature has the same strokes, point by point, the same typed name and the same
    /// space.</summary>
    public bool Equals(Signature? other) => other is not null && TypedName == other.TypedName
        && SpaceHeight == other.SpaceHeight && Strokes.SequenceEqual(other.Strokes);

    /// <summary>A hash code that equal signatures share.</summary>
    public override int GetHashCode() => HashCode.Combine(TypedName, Strokes.Count);
}

/// <summary>One stroke of a <see cref="Signature"/>: the points the pointer passed through while pressed. Two strokes are
/// equal when their points are.</summary>
/// <param name="Points">Each point, in the order drawn.</param>
public sealed record SignatureStroke(IReadOnlyList<SignaturePoint> Points)
{
    /// <summary>The stroke as SVG path data; a single point draws a dot.</summary>
    public string PathData
    {
        get
        {
            if (Points.Count == 0)
            {
                return "";
            }

            var path = new StringBuilder().Append(CultureInfo.InvariantCulture, $"M{N(Points[0].X)} {N(Points[0].Y)}");
            foreach (var point in Points.Count == 1 ? Points : Points.Skip(1))
            {
                path.Append(CultureInfo.InvariantCulture, $" L{N(point.X)} {N(point.Y)}");
            }

            return path.ToString();
        }
    }

    private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    /// <summary>Whether the other stroke has the same points, in the same order.</summary>
    public bool Equals(SignatureStroke? other) => other is not null && Points.SequenceEqual(other.Points);

    /// <summary>A hash code that equal strokes share.</summary>
    public override int GetHashCode() => Points.Count;
}

/// <summary>A point of a <see cref="SignatureStroke"/>, in the signature's space.</summary>
/// <param name="X">How far from the left, from 0 to <see cref="Signature.Width"/>.</param>
/// <param name="Y">How far from the top, from 0 to the signature's <see cref="Signature.SpaceHeight"/>.</param>
public readonly record struct SignaturePoint(double X, double Y);
