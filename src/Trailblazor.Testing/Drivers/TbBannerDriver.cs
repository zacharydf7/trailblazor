using AngleSharp.Dom;

namespace Trailblazor.Testing;

/// <summary>A <c>TbBanner</c>, found by its name.</summary>
public sealed class TbBannerDriver
{
    private readonly Func<IElement> _find;

    internal TbBannerDriver(Func<IElement> find) => _find = find;

    /// <summary>The banner.</summary>
    public IElement Element => _find();

    /// <summary>The banner's <c>Tone</c>, the color of what it means.</summary>
    public Tone Tone => Tones.Of(_find(), "tb-banner");

    /// <summary>The banner's message, without its title, with runs of whitespace collapsed.</summary>
    public string Text => Notices.Message(_find());

    /// <summary>Presses the close button, which raises <c>OnClose</c>. Only a banner with an <c>OnClose</c> has the
    /// button, so this throws for one without, and on a static page, where the button does nothing.</summary>
    public async Task CloseAsync() => await Notices.CloseAsync(_find());
}
