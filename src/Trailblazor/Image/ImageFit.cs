namespace Trailblazor;

/// <summary>How an image fills the box its width and height give it, as CSS <c>object-fit</c> does.</summary>
public enum ImageFit
{
    /// <summary>Stretched to fill the box, out of proportion if need be.</summary>
    Fill,

    /// <summary>As large as fits whole in the box, in proportion, with space left over.</summary>
    Contain,

    /// <summary>Filling the box in proportion, cropped where it overflows.</summary>
    Cover,

    /// <summary>Like <see cref="Contain"/>, but never larger than the image's own size.</summary>
    ScaleDown,

    /// <summary>At the image's own size, cropped by the box.</summary>
    None,
}
