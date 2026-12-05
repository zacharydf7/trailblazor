namespace Trailblazor;

/// <summary>Where items sit on the cross axis of a <see cref="TbStack"/> or a <see cref="TbGrid"/>.</summary>
public enum Align
{
    /// <summary>At the start of the cross axis.</summary>
    Start,

    /// <summary>In the middle of the cross axis.</summary>
    Center,

    /// <summary>At the end of the cross axis.</summary>
    End,

    /// <summary>Stretched to fill the cross axis.</summary>
    Stretch,

    /// <summary>Lined up on the baseline of their first line of text.</summary>
    Baseline,
}
