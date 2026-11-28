namespace Trailblazor;

/// <summary>Where a field's text sits in its box. Start and End follow the text's direction, so End is on the left in
/// a right-to-left page.</summary>
public enum TextAlign
{
    /// <summary>At the start of the line, the usual place for text.</summary>
    Start,

    /// <summary>In the middle.</summary>
    Center,

    /// <summary>At the end of the line, so the digits of amounts line up.</summary>
    End,
}
