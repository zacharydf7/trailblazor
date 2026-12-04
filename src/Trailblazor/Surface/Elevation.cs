namespace Trailblazor;

/// <summary>How far a <see cref="TbSurface"/> appears to sit above the page.</summary>
public enum Elevation
{
    /// <summary>Flat on the page, with no shadow.</summary>
    None,

    /// <summary>Slightly raised, with a small shadow.</summary>
    Low,

    /// <summary>Raised, with a medium shadow and the raised surface color.</summary>
    Medium,

    /// <summary>Raised furthest, with a large shadow and the raised surface color.</summary>
    High,
}
