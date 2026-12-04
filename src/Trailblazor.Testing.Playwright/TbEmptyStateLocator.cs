using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbEmptyState</c>, found by its title or as the only one: what's missing, or a result page, with what
/// to do next.</summary>
public sealed class TbEmptyStateLocator(ILocator scope, string? title)
{
    /// <summary>The empty state.</summary>
    public ILocator Element => title is null ? scope.Locator(".tb-empty-state") : scope.Locator(".tb-empty-state")
        .Filter(new()
        {
            Has = scope.Page.Locator(":scope > [data-part=title]").Filter(new()
            {
                HasTextRegex = new($@"^\s*{Regex.Escape(title)}\s*$"),
            }),
        });

    /// <summary>The title it shows: its <c>Title</c>, or its <c>Status</c>'s. Waits for the empty state to show.
    /// </summary>
    public async Task<string> TitleAsync() => await Element.EvaluateAsync<string>(
        "state => state.querySelector(':scope > [data-part=title]').textContent.replace(/\\s+/g, ' ').trim()");

    /// <summary>The text under the title, its <c>Description</c> or <c>ChildContent</c>, or an empty string without
    /// either. Waits for the empty state to show.</summary>
    public async Task<string> DescriptionAsync() => await Element.EvaluateAsync<string>("""
        state => (state.querySelector(':scope > [data-part=description]')?.textContent ?? '')
            .replace(/\s+/g, ' ').trim()
        """);
}
