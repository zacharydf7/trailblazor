using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

internal static class InitScript
{
    // Playwright later changed AddInitScriptAsync's return type, so a direct call compiled against this package's
    // minimum version throws MissingMethodException on newer ones; reflection works on both.
    public static Task AddAsync(IPage page, string script)
    {
        var add = typeof(IPage).GetMethod(nameof(IPage.AddInitScriptAsync), [typeof(string), typeof(string)])!;
        return (Task)add.Invoke(page, [script, null])!;
    }
}
