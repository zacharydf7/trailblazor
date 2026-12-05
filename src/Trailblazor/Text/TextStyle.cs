namespace Trailblazor;

/// <summary>The typographic style of a <see cref="TbText"/>, independent of the element it renders.</summary>
public enum TextStyle
{
    /// <summary>The largest, boldest text, for a page's hero; it grows with the window.</summary>
    Display,

    /// <summary>A large semibold heading, such as a page title.</summary>
    Headline,

    /// <summary>A semibold heading for a section or card.</summary>
    Title,

    /// <summary>Medium-weight text a little larger than the body, under a title.</summary>
    Subtitle,

    /// <summary>Running text at the base size.</summary>
    Body,

    /// <summary>Running text a step smaller than the body.</summary>
    BodySmall,

    /// <summary>Small medium-weight text that names a control or value.</summary>
    Label,

    /// <summary>The smallest text, for notes and fine print.</summary>
    Caption,

    /// <summary>Takes its size, weight and line height from the element around it, as plain text does, for text inside
    /// something with a size of its own, such as a tab, a button or a grid's cell.</summary>
    Inherit,
}
