using AngleSharp.Dom;

namespace Trailblazor.Testing;

/// <summary>A <c>TbText</c>, found by its whole text.</summary>
public sealed class TbTextDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;
    private TextCut? _cut;

    internal TbTextDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The text.</summary>
    public IElement Element => _find();

    /// <summary>The text's <c>Tone</c>, the color of what it means, or null without one.</summary>
    public Tone? Tone => Tones.OrNone(_find(), "tb-text");

    /// <summary>Whether the text shows in the quieter color of <c>Muted</c>, which a <c>Tone</c> takes the place of.
    /// </summary>
    public bool IsMuted => _find().ClassList.Contains("tb-text--muted");

    /// <summary>Whether <c>MaxLength</c>, or <c>MaxLines</c> with <c>ShowFullText</c>, cuts the text off.
    /// <c>MaxLength</c> cuts it as it renders. Only a browser can measure whether <c>MaxLines</c> does, so in bUnit it is
    /// cut once <see cref="SetCutAsync"/> says so.</summary>
    public bool IsCut => _find().HasAttribute("data-cut");

    /// <summary>The whole text, which screen readers read and which the tooltip shows when the text is cut off.
    /// </summary>
    public string FullText => FullTextOf(_find());

    /// <summary>The text as it shows: cut to <c>MaxLength</c>, at the end or in the middle, or whole. Only a browser
    /// fits a middle cut to its box, so in bUnit this reads the <c>MaxLength</c> cut or the whole text.</summary>
    public string ShownText => _find().QuerySelector(":scope > [data-part=shortened]")?.TextContent ?? FullText;

    /// <summary>Tells text with <c>MaxLines</c> and <c>ShowFullText</c> whether its box cuts it off, as its script does
    /// in a browser whenever the box or the text changes.</summary>
    public async Task SetCutAsync(bool cut)
    {
        var events = _cut ??= _scripts.Text(_find());
        await _scripts.InvokeAsync(() => events.OnCut(cut, false));
    }

    // Read as a browser shows it, with the markup's line breaks and indents as single spaces. Text that is never cut
    // has no part of its own for the whole text.
    internal static string FullTextOf(IElement text) => string.Join(' ',
        (text.QuerySelector(":scope > [data-part=full-text]") ?? text).TextContent
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
