using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

internal static class PointerDrag
{
    // A short move from the source's middle starts the drag, which can scroll the page, so the target is measured after
    // it. The drop lands at a fraction of the target's height, in line with its middle or, when alongSource is set,
    // with the source, for a target wider than the view; when sideways is set, it lands at a fraction of the target's
    // width from its left edge, halfway down. Unless sideways is set, dropX, when given, picks where across the target
    // it lands. Just before the release, landing reads whether the drop will land anywhere, which the drag returns.
    public static async Task<bool> DragAsync(IPage page, LocatorBoundingBoxResult from,
        Func<Task<LocatorBoundingBoxResult>> to, float at, bool alongSource = false, Func<Task<bool>>? landing = null,
        bool sideways = false, Func<LocatorBoundingBoxResult, float>? dropX = null)
    {
        var x = from.X + from.Width / 2;
        await page.Mouse.MoveAsync(x, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, from.Y + from.Height / 2 + 8, new() { Steps = 2 });
        var end = await to();
        var (endX, endY) = sideways ? (end.X + end.Width * at, end.Y + end.Height / 2)
            : (dropX?.Invoke(end) ?? (alongSource ? x : end.X + end.Width / 2), end.Y + end.Height * at);
        await page.Mouse.MoveAsync(endX, endY, new() { Steps = 10 });
        var lands = landing is null || await landing();
        await page.Mouse.UpAsync();
        return lands;
    }
}
