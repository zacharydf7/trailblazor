using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

// A tab's or accordion item's error describes its button rather than naming it, so it's found through aria-describedby.
internal static class ShownError
{
    public static async Task<string?> OfAsync(ILocator button)
    {
        var ids = (await button.GetAttributeAsync("aria-describedby") ?? "").Split(' ',
            StringSplitOptions.RemoveEmptyEntries);
        foreach (var id in ids)
        {
            var error = Scope.Document(button).Locator($"[id='{id}'][data-part=error]");
            if (await error.CountAsync() > 0)
            {
                return await error.TextContentAsync();
            }
        }

        return null;
    }
}
