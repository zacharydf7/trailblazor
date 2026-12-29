using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

// A component's Tone shows only as a class, such as tb-chip--danger.
internal static class Tones
{
    public static async Task<Tone> OfAsync(ILocator element, string block) => await OrNoneAsync(element, block)
        ?? throw new InvalidOperationException($"The element has no {block} tone class.");

    public static async Task<Tone?> OrNoneAsync(ILocator element, string block)
    {
        var classes = (await element.GetAttributeAsync("class") ?? "").Split(' ');
        return Enum.GetValues<Tone>().Select(tone => (Tone?)tone)
            .FirstOrDefault(tone => classes.Contains($"{block}--{tone.ToString()!.ToLowerInvariant()}"));
    }
}
