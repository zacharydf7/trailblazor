using AngleSharp.Dom;

namespace Trailblazor.Testing;

/// <summary>A <c>TbAlert</c>, found by its text.</summary>
public sealed class TbAlertDriver
{
    private readonly Func<IElement> _find;

    internal TbAlertDriver(Func<IElement> find) => _find = find;

    /// <summary>The alert.</summary>
    public IElement Element => _find();

    /// <summary>The alert's <c>Tone</c>, the color of what it means.</summary>
    public Tone Tone => Tones.Of(_find(), "tb-alert");

    /// <summary>The alert's message, without its title, with runs of whitespace collapsed.</summary>
    public string Text => Notices.Message(_find());

    /// <summary>Presses the close button, which raises <c>OnClose</c>. Only an alert with an <c>OnClose</c> has the
    /// button, so this throws for one without, and on a static page, where the button does nothing.</summary>
    public async Task CloseAsync() => await Notices.CloseAsync(_find());
}
