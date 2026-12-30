namespace Trailblazor;

/// <summary>The kinds of block rich text can have besides plain paragraphs. Combine them with <c>|</c> to say which a
/// document may keep; a block that isn't allowed gives way to an allowed block around it or a plain paragraph.
/// </summary>
[Flags]
public enum RichTextBlocks
{
    /// <summary>Plain paragraphs only.</summary>
    None = 0,

    /// <summary>Headings, at three levels.</summary>
    Headings = 1,

    /// <summary>Block quotes.</summary>
    Quotes = 2,

    /// <summary>Bulleted lists.</summary>
    BulletedLists = 4,

    /// <summary>Numbered lists.</summary>
    NumberedLists = 8,

    /// <summary>Horizontal rules between paragraphs. Without this, rules are dropped.</summary>
    Rules = 16,

    /// <summary>Images between paragraphs. Without this, images are dropped. Unlike the other blocks, it's off by
    /// default, since an app needs somewhere to store the images.</summary>
    Images = 32,

    /// <summary>Tables of text cells. Without this, each cell reads as a paragraph. Like images, it's off by default.
    /// </summary>
    Tables = 64,

    /// <summary>Page breaks between paragraphs, for text that is printed or exported as pages. Without this, page
    /// breaks are dropped. Like tables, it's off by default.</summary>
    PageBreaks = 128,

    /// <summary>Blocks of code, which keep their lines and spaces and hold no formats. Without this, a block of code
    /// reads as a paragraph. Like tables, they're off by default, and a <see cref="TbRichTextEditor"/> can't edit them.
    /// </summary>
    CodeBlocks = 256,
}
