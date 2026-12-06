using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>The only <c>TbErrorBoundary</c> in the scope that shows its message, which it does once it has caught an
/// error. Scope a <see cref="TrailblazorPage"/> to tell several apart.</summary>
public sealed class TbErrorBoundaryLocator(ILocator scope)
{
    /// <summary>The message's alert.</summary>
    public ILocator Element => scope.Locator(".tb-error-boundary");

    /// <summary>The message it shows, such as "Something went wrong.", with runs of whitespace collapsed. Waits for the
    /// message to show.</summary>
    public Task<string> MessageAsync() => Notices.MessageAsync(Element);

    /// <summary>Presses Retry once the page is interactive, which shows the content again, or the message again if
    /// the content throws again, and waits until the boundary has handled the press. The boundary's <c>OnRecovered</c>
    /// runs once the content has rendered again, so wait for what it does with <c>Expect</c>. Throws on a static page,
    /// where Retry doesn't show, and when <c>ShowRetry</c> is off.</summary>
    public async Task RetryAsync()
    {
        if (await Element.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException("On a static page the error boundary shows no Retry button; render the "
                + "page interactively to retry.");
        }

        // A prerendered message has no Retry button until the page is interactive.
        await Assertions.Expect(Element).ToHaveAttributeAsync("data-ready", "");
        var retry = Element.Locator("[data-part=retry]");
        if (await retry.CountAsync() == 0)
        {
            throw new InvalidOperationException("The error boundary's message has no Retry button; ShowRetry is off.");
        }

        // The button's own helper waits until its OnClick has run, which removes the button with the message.
        await new TbButtonLocator(Element, (await retry.TextContentAsync())!.Trim()).ClickAsync();
    }
}
