using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbText</c>, found by its whole text.</summary>
public sealed class TbTextLocator(ILocator scope, string text)
{
    private const string FullText = "xpath=./*[@data-part='full-text']";

    /// <summary>The text's element.</summary>
    public ILocator Element => scope.Locator(".tb-text").Filter(new()
    {
        Has = scope.Page.Locator(FullText, new() { HasTextRegex = Lookup.Whole(text) }),
    }).Or(scope.Locator(".tb-text").Filter(new()
    {
        HasNot = scope.Page.Locator(FullText),
        HasTextRegex = Lookup.Whole(text),
    }));

    /// <summary>The text's <c>Tone</c>, the color of what it means, or null without one.</summary>
    public Task<Tone?> ToneAsync() => Tones.OrNoneAsync(Element, "tb-text");

    /// <summary>Whether the text shows in the quieter color of <c>Muted</c>, which a <c>Tone</c> takes the place of.
    /// </summary>
    public Task<bool> IsMutedAsync() => Element.EvaluateAsync<bool>(
        "text => text.classList.contains('tb-text--muted')");

    /// <summary>Whether the text is cut off, by <c>MaxLength</c> as it renders, or by <c>MaxLines</c> with
    /// <c>ShowFullText</c> or a middle cut once its script has measured its box. On an interactive page this waits for
    /// the first measurement; after the box or the text changes, wait for <c>data-cut</c> with <c>Expect</c>
    /// instead.</summary>
    public async Task<bool> IsCutAsync()
    {
        if (await Element.GetAttributeAsync("data-measures") is not null)
        {
            await Assertions.Expect(Element).ToHaveAttributeAsync("data-ready", "");
        }

        return await Element.GetAttributeAsync("data-cut") is not null;
    }

    /// <summary>The text as it shows: cut to <c>MaxLength</c>, cut in the middle to fit its box once its script has
    /// measured it, or whole.</summary>
    public async Task<string> ShownTextAsync()
    {
        if (await Element.GetAttributeAsync("data-measures") is not null)
        {
            await Assertions.Expect(Element).ToHaveAttributeAsync("data-ready", "");
        }

        return await Element.EvaluateAsync<string>("""
            text => (text.hasAttribute('data-middle-shown') ? text.querySelector(':scope > [data-part=middle]')
                : text.querySelector(':scope > [data-part=shortened]')
                    ?? text.querySelector(':scope > [data-part=full-text]') ?? text)
                .textContent.trim().replace(/\s+/g, ' ')
            """);
    }

    /// <summary>The whole text, which screen readers read and which the tooltip shows when the text is cut off.
    /// </summary>
    public async Task<string> FullTextAsync() => string.Join(' ',
        (await Element.EvaluateAsync<string>(
            "text => (text.querySelector(':scope > [data-part=full-text]') ?? text).textContent"))
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
