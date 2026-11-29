using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>Stands in for the browser's clipboard, which a test browser writes to only with permission, so a test can
/// read what the app copied with <c>page.Tb().Browser</c>, as a bUnit test reads <c>FakeBrowserService</c>.</summary>
public static class FakeBrowser
{
    // What the page records lives in window.trailblazorFakeBrowser until the page loads again. A page that isn't
    // secure has no clipboard, so the fake gives it one.
    private const string Script = """
        (() => {
            const fake = window.trailblazorFakeBrowser = { copied: [] };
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
        })();
        """;

    /// <summary>Replaces this page's clipboard, in every browser, with one that keeps the text the app copies for
    /// <see cref="TbBrowserLocator.CopiedAsync"/>, so copying needs no permission. Call it before the page opens the
    /// app, or reload the page after. What the page copied is forgotten when it loads again.</summary>
    public static Task UseFakeBrowserAsync(this IPage page) => InitScript.AddAsync(page, Script);
}
