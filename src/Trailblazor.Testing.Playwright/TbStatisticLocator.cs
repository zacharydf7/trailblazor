using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbStatistic</c>, found by its <c>Label</c>, such as "Revenue": its value and the change against an
/// earlier period.</summary>
public sealed class TbStatisticLocator(ILocator scope, string label)
{
    /// <summary>The statistic.</summary>
    public ILocator Element => scope.Locator(".tb-statistic").Filter(new()
    {
        Has = scope.Page.Locator(":scope > [data-part=label]").Filter(new()
        {
            HasTextRegex = new($@"^\s*{Regex.Escape(label)}\s*$"),
        }),
    });

    /// <summary>The value as it shows, with what sits before and after it a space apart, such as "42.2 km", or an
    /// empty string while there is no value, which shows a dash, or while it loads. Waits for the statistic to show.
    /// </summary>
    // The dash, a skeleton and the words screen readers hear in place of a value aren't shown text.
    public async Task<string> ValueAsync() => await Element.EvaluateAsync<string>("""
        statistic => [...statistic.querySelector(':scope > [data-part=value]').children]
            .filter(part => !part.matches('[aria-hidden=true], .tb-visually-hidden'))
            .map(part => part.textContent.replace(/\s+/g, ' ').trim()).filter(text => text).join(' ')
        """);

    /// <summary>The change as screen readers hear it, with its direction in words, such as "up 12% from last month",
    /// or an empty string without a change or while it loads. Waits for the statistic to show.</summary>
    public async Task<string> DeltaAsync() => await Element.EvaluateAsync<string>("""
        statistic => (statistic.querySelector(':scope > [data-part=delta] > .tb-visually-hidden')?.textContent ?? '')
            .replace(/\s+/g, ' ').trim()
        """);

    /// <summary>Whether it is loading, which shows skeletons in place of the value and the change.</summary>
    public async Task<bool> IsBusyAsync() => await Element.GetAttributeAsync("aria-busy") == "true";
}
