namespace Trailblazor;

/// <summary>A control's size. Every size keeps at least a 24 by 24 px target, including in compact density.</summary>
public enum Size
{
    /// <summary>Smaller than usual, for dense layouts.</summary>
    Small,

    /// <summary>The usual size.</summary>
    Medium,

    /// <summary>Larger than usual, for prominent actions or touch.</summary>
    Large,
}
