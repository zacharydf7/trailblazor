using AngleSharp.Dom;

namespace Trailblazor.Testing;

// A control a user can't change: disabled, inside a disabled fieldset, or read-only by attribute or by ARIA.
internal static class Locks
{
    internal static bool IsLocked(IElement control) => control.HasAttribute("disabled")
        || control.HasAttribute("readonly") || control.Closest("fieldset[disabled]") is not null
        || control.GetAttribute("aria-readonly") == "true";
}
