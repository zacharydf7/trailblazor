using System.Globalization;
using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>A <c>TbRatingDisplay</c>: stars that show a rating, such as 4.3 out of 5.</summary>
public sealed class TbRatingDisplayDriver
{
    private readonly Func<IElement> _find;

    internal TbRatingDisplayDriver(Func<IElement> find) => _find = find;

    /// <summary>The rating display.</summary>
    public IElement Element => _find();

    /// <summary>The rating the stars show, rounded to a tenth and kept between 0 and <see cref="Max"/>, such as 4.3.
    /// </summary>
    public double Value => double.Parse(_find().GetAttribute("data-value")!, CultureInfo.InvariantCulture);

    /// <summary>How many stars there are.</summary>
    public int Max => _find().QuerySelectorAll("[data-part=star]").Length;

    /// <summary>What shows after the stars, the value and the <c>End</c> content a space apart, such as
    /// "4.3 (128 reviews)", or an empty string without either.</summary>
    public string Text => string.Join(' ', _find().Children
        .Where(part => part.GetAttribute("data-part") is "value" or "end")
        .Select(part => Notices.Collapsed(part.TextContent)).Where(text => text.Length > 0));
}
