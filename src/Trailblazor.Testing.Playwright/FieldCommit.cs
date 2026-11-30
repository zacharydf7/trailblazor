using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

internal static class FieldCommit
{
    // Leaving a field commits what was typed, but in a data grid's cell or row edit, or an in-place editor that saves
    // on blur, it would also save the edit, so there the field's change event commits it and focus stays put.
    public static Task LeaveAsync(ILocator input) => input.EvaluateAsync("""
        input => input.closest('[data-tb-focus-root=edit]')
            ? input.dispatchEvent(new Event('change', { bubbles: true }))
            : input.blur()
        """);
}
