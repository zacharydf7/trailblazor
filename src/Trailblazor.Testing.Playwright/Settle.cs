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
                new MutationObserver(records => {
                    window.tbSettle.changes++;
                    window.tbSettle.last = records.at(-1);
                }).observe(document.documentElement,
                    { subtree: true, childList: true, attributes: true, characterData: true });
            }

            window.tbSettle.seen = -1;
            window.tbSettle.quiet = 0;
            window.tbSettle.last = null;
            window.tbSettle.checkedAt = performance.now();
            window.tbSettle.holding = [];
        }
        """;

    // Checked on each animation frame. It keeps a list of what the page is still waiting for, which a timeout's message
    // gives. An animation that repeats forever never ends, so only those that end count. A tooltip or hover popover the
    // pointer has left is marked data-hiding until its hide delay ends, and a busy Firefox can tell the page the
    // pointer left a few frames late, so nothing may still be hovered.
    private const string Settled = """
        () => {
            const state = window.tbSettle;
            state.quiet = state.changes === state.seen ? state.quiet + 1 : 0;
            state.seen = state.changes;
            state.checkedAt = performance.now();
            const tag = element => {
                const attributes = ['id', 'class', 'data-part', 'aria-label'].filter(name => element.hasAttribute(name))
                    .map(name => ` ${name}="${element.getAttribute(name)}"`);
                return `<${element.localName}${attributes.join('')}>`;
            };
            const holding = [];
            if (document.fonts.status !== 'loaded') {
                const fonts = [...document.fonts].filter(font => font.status === 'loading').map(font => font.family);
                holding.push(`a web font is loading (${[...new Set(fonts)].join(', ')})`);
            }

            for (const element of document.querySelectorAll('[data-leaving]')) {
                holding.push(`${tag(element)} is fading out (data-leaving)`);
            }

            for (const element of document.querySelectorAll('[data-hiding]')) {
                holding.push(`${tag(element)} is waiting to hide (data-hiding)`);
            }

            // An element's ancestors are hovered with it, and so is the control of a hovered label.
            for (const element of document.querySelectorAll(':hover')) {
                if (!element.querySelector(':hover')) {
                    holding.push(`${tag(element)} still shows as hovered`);
                }
            }

            for (const animation of document.getAnimations()) {
                if (animation.playState === 'running' && animation.effect?.getComputedTiming().endTime !== Infinity) {
                    const name = animation.animationName ?? animation.transitionProperty ?? animation.id;
                    const place = animation.effect?.target ? ` on ${tag(animation.effect.target)}` : '';
                    holding.push(`an animation${name ? ` (${name})` : ''} is running${place}`);
                }
            }

            if (state.quiet < 2 && !state.last) {
                holding.push('the page has drawn too few frames to tell');
            } else if (state.quiet < 2) {
                const { type, attributeName, target } = state.last;
                const element = target.nodeType === Node.ELEMENT_NODE ? target : target.parentElement;
                const what = type === 'attributes' ? `${attributeName} on` : 'the content of';
                holding.push(`the page keeps changing${element ? ` (last change: ${what} ${tag(element)})` : ''}`);
            }

            state.holding = holding;
            return holding.length === 0;
        }
        """;

    private const string OnlyHovered = """
        () => window.tbSettle.holding.length > 0
            && window.tbSettle.holding.every(reason => reason.endsWith('still shows as hovered'))
        """;

    // What failed the last check, unless the page has stopped drawing frames, and so stopped being checked.
    private const string Holding = """
        () => {
            const { holding, checkedAt } = window.tbSettle;
            const seconds = Math.floor((performance.now() - checkedAt) / 1000);
            return seconds < 2 ? holding : [`the page hasn't drawn a frame for ${seconds} seconds`];
        }
        """;

    public static async Task PageAsync(ILocator scope)
    {
        // Moving the pointer away can end a hover that fades or close a tooltip, so it goes before the wait.
        await scope.Page.Mouse.MoveAsync(-1, -1);
        await using var root = await Scope.Document(scope).ElementHandleAsync();
        var frame = await root.OwnerFrameAsync() ?? scope.Page.MainFrame;
        await frame.EvaluateAsync(Watch);
        try
        {
            var settled = frame.WaitForFunctionAsync(Settled);
            var moved = false;
            // Firefox can keep an element hovered after the pointer has left, until the pointer moves over the page again.
            while (await Task.WhenAny(settled, Task.Delay(500)) != settled)
            {
                if (await frame.EvaluateAsync<bool>(OnlyHovered))
                {
                    await scope.Page.Mouse.MoveAsync(0, 0);
                    await scope.Page.Mouse.MoveAsync(-1, -1);
                    moved = true;
                }
            }

            await settled;
            if (moved)
            {
                // The page may have settled just before the last move, which can change it again.
                await frame.WaitForFunctionAsync(Settled);
            }
        }
        catch (TimeoutException error)
        {
            var holding = await frame.EvaluateAsync<string[]>(Holding);
            throw new TimeoutException($"{error.Message} The page didn't settle: {string.Join("; ", holding)}.", error);
        }
    }

    public static async Task<byte[]> ScreenshotAsync(ILocator locator, LocatorScreenshotOptions? options)
    {
        await PageAsync(locator);
        var shot = options is null ? new LocatorScreenshotOptions() : new LocatorScreenshotOptions(options);
        shot.Animations ??= ScreenshotAnimations.Disabled;
        return await locator.ScreenshotAsync(shot);
    }
}
