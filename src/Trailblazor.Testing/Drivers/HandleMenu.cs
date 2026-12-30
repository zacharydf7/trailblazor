using AngleSharp.Dom;

namespace Trailblazor.Testing;

// Moves an item or a row through its handle's menu, whose items are Move up, Move down, Move to start and Move to end
// in that order, so they're found by place, whatever the app's labels call them.
internal static class HandleMenu
{
    internal static IElement Trigger(IElement menu) => menu.QuerySelector("[aria-haspopup=menu]")!;

    // Finds the handle's menu button, and throws when its list is disabled.
    internal static IElement TriggerOf(IElement menu, string name)
    {
        var trigger = Trigger(menu);
        return IsLocked(trigger)
            ? throw new InvalidOperationException($"\"{name}\" can't move, because its list is disabled.")
            : trigger;
    }

    internal static bool IsLocked(IElement trigger) =>
        trigger.HasAttribute("disabled") || trigger.GetAttribute("aria-disabled") == "true";

    // The menu opens before each step, as it does for a user, so the moves CanMove refuses turn off. bUnit runs no
    // script to close the menu after a choice, so the helper closes it before opening it again.
    internal static async Task MoveAsync(ScriptCalls scripts, Func<IElement> handle, Func<int> place, int count,
        int index, string name)
    {
        // A grid whose rows can't move has no count, so finding the row first throws the reason, not an out-of-range
        // index.
        var from = place();
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
        while (from != index)
        {
            await TbMenuDriver.ToggleAsync(scripts, () => TriggerOf(handle(), name), false);
            await TbMenuDriver.ToggleAsync(scripts, () => TriggerOf(handle(), name), true);
            var menu = handle();
            var trigger = TriggerOf(menu, name);

            var step = index == 0 ? 2 : index == count - 1 ? 3 : index < from ? 0 : 1;
            await TbMenuDriver.ClickAsync(trigger, menu.QuerySelectorAll("[role=menuitem]")[step]);
            // Move to start or Move to end lands the item in one step, and a long list may not draw it there, so its
            // place isn't read again.
            if (step >= 2)
            {
                return;
            }

            var now = place();
            if (now == from)
            {
                return;
            }

            from = now;
        }
    }
}
