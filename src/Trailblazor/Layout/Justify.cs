namespace Trailblazor;

/// <summary>How a <see cref="TbStack"/> distributes its items along its main axis.</summary>
public enum Justify
{
    /// <summary>Packed at the start.</summary>
    Start,

    /// <summary>Packed in the middle.</summary>
    Center,

    /// <summary>Packed at the end.</summary>
    End,

    /// <summary>Spread out, with the first and last items at the edges.</summary>
    SpaceBetween,

    /// <summary>Spread out, with half a gap before the first item and after the last.</summary>
    SpaceAround,

    /// <summary>Spread out, with equal gaps between the items and at the edges.</summary>
    SpaceEvenly,
}
