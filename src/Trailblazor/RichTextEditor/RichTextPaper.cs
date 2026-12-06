namespace Trailblazor;

/// <summary>The paper size of a <see cref="RichTextPageSetup"/>, given upright;
/// <see cref="RichTextPageSetup.Landscape"/> turns it on its side.</summary>
public enum RichTextPaper
{
    /// <summary>US Letter, 8.5 by 11 inches.</summary>
    Letter,

    /// <summary>US Legal, 8.5 by 14 inches.</summary>
    Legal,

    /// <summary>ISO A4, 210 by 297 millimeters.</summary>
    A4,

    /// <summary>ISO A5, 148 by 210 millimeters.</summary>
    A5,
}
