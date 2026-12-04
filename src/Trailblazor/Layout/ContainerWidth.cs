namespace Trailblazor;

/// <summary>The widest a <see cref="TbContainer"/> grows. The named widths match the breakpoint tokens.</summary>
public enum ContainerWidth
{
    /// <summary>Up to the small breakpoint, 640px by default.</summary>
    Small,

    /// <summary>Up to the medium breakpoint, 768px by default.</summary>
    Medium,

    /// <summary>Up to the large breakpoint, 1024px by default.</summary>
    Large,

    /// <summary>Up to the extra-large breakpoint, 1280px by default.</summary>
    ExtraLarge,

    /// <summary>As wide as its parent, with no limit.</summary>
    Full,
}
