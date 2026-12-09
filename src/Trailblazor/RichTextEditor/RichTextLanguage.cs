namespace Trailblazor;

/// <summary>A language a <see cref="TbRichTextEditor"/>'s Language menu offers, given in
/// <see cref="TbRichTextEditor.Languages"/>.</summary>
public sealed class RichTextLanguage
{
    /// <summary>Creates a language.</summary>
    /// <param name="tag">The language's BCP 47 tag, such as <c>fr</c> or <c>ar-SA</c>, written as the <c>lang</c> of
    /// text in this language.</param>
    /// <param name="name">The language's name in the menu, such as "French".</param>
    /// <exception cref="ArgumentException">The tag isn't well formed.</exception>
    public RichTextLanguage(string tag, string name)
    {
        ArgumentNullException.ThrowIfNull(tag);
        Tag = RichTextParagraph.LanguageTag(tag) ?? throw new ArgumentException(
            $"\"{tag}\" isn't a well-formed language tag, such as \"ar\" or \"fr-CA\".", nameof(tag));
        Name = name ?? throw new ArgumentNullException(nameof(name));
    }

    /// <summary>The language's BCP 47 tag, in the usual case, such as <c>ar-SA</c> for <c>AR-sa</c>.</summary>
    public string Tag { get; }

    /// <summary>The language's name in the menu.</summary>
    public string Name { get; }
}
