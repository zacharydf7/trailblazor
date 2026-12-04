using AngleSharp.Dom;

namespace Trailblazor.Testing;

// A tab's or accordion item's error describes its button rather than naming it, so it's found through aria-describedby.
internal static class ShownError
{
    public static string? Of(IElement button, Func<string, IReadOnlyList<IElement>> findAll) =>
        (button.GetAttribute("aria-describedby") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(id => findAll($"[id='{id}'][data-part=error]")).FirstOrDefault()?.TextContent;
}
