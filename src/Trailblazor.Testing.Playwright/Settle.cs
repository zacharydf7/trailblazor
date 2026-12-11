using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

// Waits until a page looks as it will stay, so screenshots of it match from one run to the next.
internal static class Settle
{
    // Starts counting the page's changes, once per page; each settle starts its quiet count afresh.
    private const string Watch = """
        () => {
            if (!window.tbSettle) {
                window.tbSettle = { changes: 0 };
                new MutationObserver(() => window.tbSettle.changes++).observe(document.documentElement,
                    { subtree: true, childList: true, attributes: true, characterData: true });
            }

            window.tbSettle.seen = -1;
            window.tbSettle.quiet = 0;
        }
        """;

    // Checked on each animation frame. An animation that repeats forever never ends, so only those that end count. A
    // tooltip or hover popover the pointer has left is marked data-hiding until its hide delay ends, and a busy Firefox
    // can tell the page the pointer left a few frames late, so nothing may still be hovered.
    private const string Settled = """
        () => {
            const state = window.tbSettle;
            state.quiet = state.changes === state.seen ? state.quiet + 1 : 0;
            state.seen = state.changes;
            const moving = document.getAnimations().some(animation => animation.playState === 'running'
                && animation.effect?.getComputedTiming().endTime !== Infinity);
            return document.fonts.status === 'loaded' && !document.querySelector('[data-leaving], [data-hiding], :hover')
                && !moving && state.quiet >= 2;
        }
        """;

    public static async Task PageAsync(ILocator scope)
    {
        // Moving the pointer away can end a hover that fades or close a tooltip, so it goes before the wait.
        await scope.Page.Mouse.MoveAsync(-1, -1);
        await using var root = await Scope.Document(scope).ElementHandleAsync();
        var frame = await root.OwnerFrameAsync() ?? scope.Page.MainFrame;
        await frame.EvaluateAsync(Watch);
        await frame.WaitForFunctionAsync(Settled);
    }

    public static async Task<byte[]> ScreenshotAsync(ILocator locator, LocatorScreenshotOptions? options)
    {
        await PageAsync(locator);
        var shot = options is null ? new LocatorScreenshotOptions() : new LocatorScreenshotOptions(options);
        shot.Animations ??= ScreenshotAnimations.Disabled;
        return await locator.ScreenshotAsync(shot);
    }
}
