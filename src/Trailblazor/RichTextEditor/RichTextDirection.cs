namespace Trailblazor;

/// <summary>Which way a <see cref="RichTextParagraph"/>'s text runs, which also decides which side its start and end
/// alignment are on.</summary>
public enum RichTextDirection
{
    /// <summary>The paragraph has no direction of its own and follows the element it's shown in, from <c>dir</c> on
    /// the page or a parent element. Written as nothing at all. A rich text editor that allows directions shows such a
    /// paragraph with <c>dir="auto"</c>, so it runs the way its first letter does.</summary>
    Auto,

    /// <summary>Left to right, as in English, written as <c>dir="ltr"</c>.</summary>
    LeftToRight,

    /// <summary>Right to left, as in Arabic and Hebrew, written as <c>dir="rtl"</c>.</summary>
    RightToLeft,
}
