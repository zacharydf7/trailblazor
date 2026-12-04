namespace Trailblazor;

/// <summary>The HTML element a <see cref="TbText"/> renders, which sets its meaning for assistive technology.</summary>
public enum TextElement
{
    /// <summary>A paragraph, <c>&lt;p&gt;</c>.</summary>
    P,

    /// <summary>Inline text with no meaning of its own, <c>&lt;span&gt;</c>.</summary>
    Span,

    /// <summary>A block with no meaning of its own, <c>&lt;div&gt;</c>.</summary>
    Div,

    /// <summary>A form label, <c>&lt;label&gt;</c>.</summary>
    Label,

    /// <summary>A top-level heading, <c>&lt;h1&gt;</c>.</summary>
    H1,

    /// <summary>A second-level heading, <c>&lt;h2&gt;</c>.</summary>
    H2,

    /// <summary>A third-level heading, <c>&lt;h3&gt;</c>.</summary>
    H3,

    /// <summary>A fourth-level heading, <c>&lt;h4&gt;</c>.</summary>
    H4,

    /// <summary>A fifth-level heading, <c>&lt;h5&gt;</c>.</summary>
    H5,

    /// <summary>A sixth-level heading, <c>&lt;h6&gt;</c>.</summary>
    H6,
}
