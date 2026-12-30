namespace Trailblazor;

/// <summary>What a <see cref="RichTextDocument"/> may keep when it reads HTML: its formats, its kinds of block, the
/// URL schemes its links and images may use, and whether it keeps mentions, alignment, direction and language. A
/// format it doesn't allow is dropped while its text stays, a block it doesn't allow gives way to an allowed block
/// around it or a plain paragraph, a rule, image or page break it doesn't allow is dropped, a mention it doesn't allow
/// is plain text, an alignment it doesn't allow leaves the paragraph aligned to the start, and a direction or language
/// it doesn't allow leaves the paragraph following the element it's shown in.</summary>
public sealed record RichTextSchema
{
    /// <summary>Every format and every block but images, tables, page breaks and blocks of code, links that use
    /// <c>http</c>, <c>https</c>, <c>mailto</c> or <c>tel</c>, no mentions, no alignment, no direction and no language.
    /// </summary>
    public static RichTextSchema Default { get; } = new();

    /// <summary>The formats to keep. Without <see cref="RichTextFormats.Link"/>, every link becomes plain text.
    /// Defaults to all of them.</summary>
    public RichTextFormats Formats { get; init; } = RichTextHtmlReader.AllFormats;

    /// <summary>The kinds of block to keep. Defaults to all of them but <see cref="RichTextBlocks.Images"/>,
    /// <see cref="RichTextBlocks.Tables"/>, <see cref="RichTextBlocks.PageBreaks"/> and
    /// <see cref="RichTextBlocks.CodeBlocks"/>.</summary>
    public RichTextBlocks Blocks { get; init; } = RichTextHtmlReader.AllBlocks;

    /// <summary>The URL schemes a link may use, such as <c>https</c>. A relative URL, which has no scheme, is always
    /// allowed. A link with any other scheme becomes plain text, and so does one to <c>javascript:</c> or
    /// <c>vbscript:</c> even when listed here, since following it would run script.</summary>
    public IReadOnlyList<string> LinkSchemes { get; init; } = ["http", "https", "mailto", "tel"];

    /// <summary>The URL schemes an image's source may use, when <see cref="Blocks"/> has
    /// <see cref="RichTextBlocks.Images"/>. A relative URL, which has no scheme, is always allowed. An image with any
    /// other scheme is dropped, and so is one with a <c>javascript:</c> or <c>vbscript:</c> source even when listed
    /// here. Defaults to <c>https</c> and <c>http</c>.</summary>
    public IReadOnlyList<string> ImageSchemes { get; init; } = ["https", "http"];

    /// <summary>Whether to keep mentions: a <c>span</c> with a <c>data-mention</c> attribute then reads as one run
    /// that is a <see cref="Mention"/>, and otherwise as its text. Defaults to false, since other editors write that
    /// attribute too, with ids of their own.</summary>
    public bool Mentions { get; init; }

    /// <summary>Whether to keep how paragraphs are aligned, as <see cref="RichTextParagraph.Alignment"/>. Defaults to
    /// false, which leaves every paragraph aligned to the start.</summary>
    public bool Alignment { get; init; }

    /// <summary>Whether to keep which way paragraphs run, as <see cref="RichTextParagraph.Direction"/>, from
    /// <c>dir</c> or the <c>direction</c> style of the paragraph or a block around it. Defaults to false, which
    /// leaves every paragraph <see cref="RichTextDirection.Auto"/>.</summary>
    public bool Direction { get; init; }

    /// <summary>Whether to keep the language each paragraph, list item and table cell is in, as
    /// <see cref="RichTextParagraph.Language"/>, and the language of each run in another one, as
    /// <see cref="RichTextRun.Language"/>. A paragraph takes its own language or that of a block around it, such as a
    /// list, a list item or a table, and with neither, the language all its letters are in, from <c>lang</c> on the
    /// nearest element around them, such as the <c>span</c> Word writes around a paragraph in another language. Text
    /// whose language differs from its paragraph's keeps its own, such as a <c>span</c> Word writes around a word in
    /// another language. <c>xml:lang</c> counts on an element without <c>lang</c>. An empty or malformed tag means no
    /// language, even inside an element that has one, though text in a paragraph with a language then takes the
    /// paragraph's. <c>lang</c> on <c>html</c> or <c>body</c>, the source document's own language, isn't read.
    /// Defaults to false, which leaves every paragraph and run without a language.</summary>
    public bool Language { get; init; }

    /// <summary>The names of the app's own marks to keep, each a <see cref="RichTextMark"/>'s name. A mark's element,
    /// or a <c>span</c> with its name in <c>data-tb-mark</c>, reads as text with that mark when the name is listed
    /// here, and as its text alone otherwise. Defaults to none.</summary>
    /// <exception cref="ArgumentException">A name isn't one a <see cref="RichTextMark"/> can have.</exception>
    public IReadOnlyList<string> Marks
    {
        get;
        init => field = value.All(RichTextMark.IsName) ? value
            : throw new ArgumentException("Each mark must be a name a RichTextMark can have.", nameof(value));
    } = [];

    /// <summary>The names of the app's own kinds of block to keep, each a <see cref="RichTextBlock"/>'s name. A
    /// <c>p</c> with the name in <c>data-tb-block</c> reads as a block of that kind when the name is listed here,
    /// and as a plain paragraph otherwise. Defaults to none.</summary>
    /// <exception cref="ArgumentException">A name isn't one a <see cref="RichTextBlock"/> can have.</exception>
    public IReadOnlyList<string> CustomBlocks
    {
        get;
        init => field = value.All(RichTextBlock.IsName) ? value
            : throw new ArgumentException("Each block must be a name a RichTextBlock can have.", nameof(value));
    } = [];

    /// <summary>Whether this schema keeps the same formats, blocks, link schemes, image schemes, mentions, marks,
    /// blocks of the app's own, alignment, direction and language as another, with the schemes, the marks and those
    /// blocks listed in the same order; schemes compare without regard to case.</summary>
    /// <param name="other">The schema to compare with.</param>
    public bool Equals(RichTextSchema? other) => other is not null && Formats == other.Formats
        && Blocks == other.Blocks && LinkSchemes.SequenceEqual(other.LinkSchemes, StringComparer.OrdinalIgnoreCase)
        && ImageSchemes.SequenceEqual(other.ImageSchemes, StringComparer.OrdinalIgnoreCase)
        && Mentions == other.Mentions && Marks.SequenceEqual(other.Marks, StringComparer.Ordinal)
        && CustomBlocks.SequenceEqual(other.CustomBlocks, StringComparer.Ordinal) && Alignment == other.Alignment
        && Direction == other.Direction && Language == other.Language;

    /// <summary>A hash code that equal schemas share.</summary>
    public override int GetHashCode() =>
        HashCode.Combine(Formats, Blocks, LinkSchemes.Count, ImageSchemes.Count, Mentions, Marks.Count,
            CustomBlocks.Count, (Alignment, Direction, Language));

    internal bool AllowsLink(string url) => Allows(LinkSchemes, url);

    internal bool AllowsImage(string url) => Allows(ImageSchemes, url);

    private static bool Allows(IReadOnlyList<string> schemes, string url) => SchemeOf(url) switch
    {
        null => true,
        "" => false,
        var scheme => schemes.Contains(scheme, StringComparer.OrdinalIgnoreCase) && !RunsScript(scheme),
    };

    internal static bool RunsScript(string? scheme) =>
        scheme is not null && (scheme.Equals("javascript", StringComparison.OrdinalIgnoreCase)
            || scheme.Equals("vbscript", StringComparison.OrdinalIgnoreCase));

    // As a browser reads a URL: without the tabs and line breaks inside it or the spaces and controls around it.
    internal static string? CleanLink(string? url)
    {
        var cleaned = url?.Replace("\t", "").Replace("\n", "").Replace("\r", "")
            .Trim(Enumerable.Range(0, 33).Select(code => (char)code).ToArray());
        return string.IsNullOrEmpty(cleaned) ? null : cleaned;
    }

    // Null for a relative URL (no ":" before any "/", "?" or "#"); "" when what precedes the ":" isn't a valid scheme.
    internal static string? SchemeOf(string url)
    {
        var colon = url.IndexOf(':');
        var path = url.IndexOfAny(['/', '?', '#']);
        if (colon < 0 || (path >= 0 && path < colon))
        {
            return null;
        }

        var scheme = url[..colon];
        return scheme.Length > 0 && char.IsAsciiLetter(scheme[0])
            && scheme.All(character => char.IsAsciiLetterOrDigit(character) || character is '+' or '-' or '.')
            ? scheme
            : "";
    }
}
