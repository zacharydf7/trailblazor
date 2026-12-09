using AngleSharp.Dom;

namespace Trailblazor.Testing;

internal static class PopoverTriggers
{
    // The trigger of the popover or popconfirm with this name, which a user can't open when it's disabled.
    internal static IElement Find(Func<string, IReadOnlyList<IElement>> findAll, string name, string kind,
        bool refuseDisabled)
    {
        var triggers = findAll("[data-part=trigger][aria-haspopup=dialog]")
            .Where(trigger => Choices.NameOf(trigger) == name).ToList();
        var trigger = triggers.Count == 1 ? triggers[0] : throw new InvalidOperationException(triggers.Count == 0
            ? $"No {kind}'s trigger is named \"{name}\"."
            : $"{triggers.Count} {kind}s' triggers are named \"{name}\".");
        if (refuseDisabled && (trigger.HasAttribute("disabled") || trigger.GetAttribute("aria-disabled") == "true"))
        {
            throw new InvalidOperationException($"The {kind} \"{name}\" is disabled.");
        }

        return trigger;
    }
}
