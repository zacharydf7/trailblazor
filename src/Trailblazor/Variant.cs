namespace Trailblazor;

/// <summary>How strongly a control is drawn: a solid fill, an outline, a tinted fill, or text alone.</summary>
public enum Variant
{
    /// <summary>A solid fill in the tone's color, for the main action.</summary>
    Filled,

    /// <summary>A border in the tone's color on a clear background.</summary>
    Outlined,

    /// <summary>A pale fill in the tone's color.</summary>
    Soft,

    /// <summary>The tone's color on the text alone, with no fill or border.</summary>
    Text,
}
