using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>Writes the CSS of a palette built from its <see cref="Palette.Seeds"/>, as <see cref="TbThemeHead"/> does
/// for the palettes in <see cref="TrailblazorOptions.Theme"/>. Use it for a palette the app learns as it runs, such as a
/// customer's brand, or in a standalone WebAssembly app, which has no <see cref="TbThemeHead"/>. The palette colors
/// the page when it's the page's palette, and any element whose <c>data-tb-palette</c> names it. A palette without
/// seeds writes nothing.</summary>
public partial class TbPaletteStyle
{
    private Palette? _built;
    private string? _css;

    /// <summary>The palette to write, by its <see cref="Palette.Name"/> and <see cref="Palette.Seeds"/>.</summary>
    [Parameter, EditorRequired]
    public Palette Palette { get; set; } = default!;

    /// <summary>The nonce the page's Content Security Policy allows, put on the style so the policy needn't allow
    /// inline <c>&lt;style&gt;</c> elements. See the Content Security Policy guide.</summary>
    [Parameter]
    public string? Nonce { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Palette != _built)
        {
            _built = Palette;
            _css = Palette.Seeds is null ? null : SeededPalette.Build(Palette).ToCss();
        }
    }
}
