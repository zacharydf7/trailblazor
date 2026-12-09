using AngleSharp.Dom;

namespace Trailblazor.Testing;

// A user can't type into a read-only or disabled field, so the drivers that type refuse it too.
internal static class Typing
{
    internal static void ThrowIfLocked(IElement input, string what)
    {
        if (Locks.IsLocked(input))
        {
            throw new InvalidOperationException(
                $"This field is read-only or disabled, so {what} can't be typed into it.");
        }
    }

    // The trigger and text at the end of what is typed, found as the scripts find them before the caret.
    internal static MentionQuery? MentionAt(string text, string triggers)
    {
        for (var start = text.Length - 1; start >= 0 && text.Length - start <= 50; start--)
        {
            if (char.IsWhiteSpace(text[start]))
            {
                return null;
            }

            if (triggers.Contains(text[start]) && (start == 0 || char.IsWhiteSpace(text[start - 1])
                || "([{\"'".Contains(text[start - 1])))
            {
                return new MentionQuery(text[start].ToString(), text[(start + 1)..]);
            }
        }

        return null;
    }
}
