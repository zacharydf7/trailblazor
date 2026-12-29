using AngleSharp.Dom;

namespace Trailblazor.Testing;

// A component's Tone shows only as a class, such as tb-chip--danger.
internal static class Tones
{
    internal static Tone Of(IElement element, string block) =>
        OrNone(element, block) ?? throw new InvalidOperationException($"The element has no {block} tone class.");

    internal static Tone? OrNone(IElement element, string block) => Enum.GetValues<Tone>().Select(tone => (Tone?)tone)
        .FirstOrDefault(tone => element.ClassList.Contains($"{block}--{tone.ToString()!.ToLowerInvariant()}"));
}
