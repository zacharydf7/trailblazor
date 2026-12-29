using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbBadge</c>, found by its <c>Label</c> or the name of the button or link it marks, or as the only one:
/// a count or a dot, on its own or on the content it marks.</summary>
public sealed class TbBadgeLocator(ILocator scope, string? name)
{
    /// <summary>The badge's host, around the content it marks and the badge itself.</summary>
    public ILocator Element => name is null ? Hosts : Hosts.Filter(new()
    {
        Has = scope.Page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true })
            .Or(scope.Page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true })),
    }).Or(Hosts.Filter(new()
    {
        Has = scope.Page.Locator(":scope > [data-part=badge] > .tb-visually-hidden").Filter(new()
        {
            HasTextRegex = new($@"^{Regex.Escape(name)}$"),
        }),
    }));

    private ILocator Hosts => scope.Locator(".tb-badge-host");

    private ILocator Badge => Element.Locator(":scope > [data-part=badge]");

    /// <summary>Whether the badge shows: it hides while <c>Visible</c> is off, or its count is 0 without
    /// <c>ShowZero</c>. Waits for the host to be on the page.</summary>
    public async Task<bool> IsShownAsync()
    {
        await Element.WaitForAsync(new() { State = WaitForSelectorState.Attached });
        return await Badge.CountAsync() > 0;
    }

    /// <summary>The badge's <c>Tone</c>, the color of what it means, or null for a badge that doesn't show.</summary>
    public async Task<Tone?> ToneAsync() => await IsShownAsync() ? await Tones.OfAsync(Badge, "tb-badge") : null;

    /// <summary>The badge's <c>Count</c>, even past its <c>Max</c>, or null for a dot or a badge that doesn't show.
    /// </summary>
    public async Task<int?> CountAsync() => await IsShownAsync()
        && await Badge.GetAttributeAsync("data-count") is { Length: > 0 } count
        ? int.Parse(count, CultureInfo.InvariantCulture) : null;

    /// <summary>The count as it shows, such as "99+" past its <c>Max</c>, or an empty string for a dot or a badge that
    /// doesn't show.</summary>
    public async Task<string> TextAsync() => await IsShownAsync() ? await Badge.EvaluateAsync<string>(
        "badge => (badge.querySelector(':scope > [data-part=count]')?.textContent ?? '').replace(/\\s+/g, ' ').trim()")
        : "";

    /// <summary>The <c>Label</c> screen readers hear in place of the count, or null without one.</summary>
    public async Task<string?> LabelAsync() => await IsShownAsync() ? await Badge.EvaluateAsync<string?>(
        "badge => badge.querySelector(':scope > .tb-visually-hidden')?.textContent ?? null") : null;
}
