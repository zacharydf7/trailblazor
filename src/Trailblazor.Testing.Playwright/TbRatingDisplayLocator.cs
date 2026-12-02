using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>The only <c>TbRatingDisplay</c> in the scope: stars that show a rating, such as 4.3 out of 5. Scope a
/// <see cref="TrailblazorPage"/> to tell several apart.</summary>
public sealed class TbRatingDisplayLocator(ILocator scope)
{
    /// <summary>The rating display.</summary>
    public ILocator Element => scope.Locator(".tb-rating-display");

    /// <summary>The rating the stars show, rounded to a tenth and kept between 0 and the number of stars, such as 4.3.
    /// Waits for the display to show.</summary>
    public async Task<double> ValueAsync() =>
        double.Parse((await Element.GetAttributeAsync("data-value"))!, CultureInfo.InvariantCulture);

    /// <summary>How many stars there are. Waits for the display to show.</summary>
    public async Task<int> MaxAsync() =>
        await Element.EvaluateAsync<int>("display => display.querySelectorAll('[data-part=star]').length");

    /// <summary>What shows after the stars, the value and the <c>End</c> content a space apart, such as
    /// "4.3 (128 reviews)", or an empty string without either. Waits for the display to show.</summary>
    public async Task<string> TextAsync() => await Element.EvaluateAsync<string>("""
        display => [...display.children].filter(part => part.matches('[data-part=value], [data-part=end]'))
            .map(part => part.textContent.replace(/\s+/g, ' ').trim()).filter(text => text).join(' ')
        """);
}
