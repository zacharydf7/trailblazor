namespace Trailblazor;

/// <summary>How a <see cref="RichTextParagraph"/>'s lines line up. Start and End follow the paragraph's
/// <see cref="RichTextParagraph.Direction"/>, or the direction of the element the text is shown in when it has none,
/// so in right-to-left text Start is the right edge.</summary>
public enum RichTextAlignment
{
    /// <summary>Lines start at the text's start edge: the left in left-to-right text. Written as nothing at all.
    /// </summary>
    Start,

    /// <summary>Lines are centered, written as <c>data-tb-align="center"</c>.</summary>
    Center,

    /// <summary>Lines end at the text's end edge: the right in left-to-right text. Written as
    /// <c>data-tb-align="end"</c>.</summary>
    End,

    /// <summary>Every line but the last stretches to both edges. Written as <c>data-tb-align="justify"</c>.</summary>
    Justify,
}
