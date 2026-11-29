using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>Stands in for the browser's clipboard, which a test browser writes to only with permission, and for its
/// eyedropper, which a test can't answer, so a test can read what the app copied and set the color the user picks with
/// <c>page.Tb().Browser</c>, as a bUnit test does with <c>FakeBrowserService</c>.</summary>
public static class FakeBrowser
{
    // What the page records lives in window.trailblazorFakeBrowser until the page loads again. A page that isn't
    // secure has no clipboard, so the fake gives it one.
    private const string Script = """
        (() => {
            const fake = window.trailblazorFakeBrowser = { copied: [], pickedColor: null };
            if (!navigator.clipboard) {
                Object.defineProperty(navigator, 'clipboard', { value: {}, configurable: true });
            }
            navigator.clipboard.writeText = async text => { fake.copied.push(String(text)); };
            navigator.clipboard.write = async items => {
                for (const item of items) {
                    if (item.types.includes('text/plain')) {
                        fake.copied.push(await (await item.getType('text/plain')).text());
                    }
                }
            };
            window.EyeDropper = class {
                async open() {
                    if (fake.pickedColor === null) {
                        throw new DOMException('The user canceled the eyedropper.', 'AbortError');
                    }
                    return { sRGBHex: fake.pickedColor };
                }
            };
        })();
        """;

    /// <summary>Replaces this page's clipboard, in every browser, with one that keeps the text the app copies for
    /// <see cref="TbBrowserLocator.CopiedAsync"/>, so copying needs no permission, and gives every browser an
    /// eyedropper that picks the color <see cref="TbBrowserLocator.SetPickedColorAsync"/> sets. Call it before the
    /// page opens the app, or reload the page after. What the page copied, and the color set, are forgotten when it
    /// loads again.</summary>
    public static Task UseFakeBrowserAsync(this IPage page) => InitScript.AddAsync(page, Script);
}
