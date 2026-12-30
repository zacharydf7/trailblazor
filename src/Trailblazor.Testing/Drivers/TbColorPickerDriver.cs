using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbColorPicker</c>, found by its label.</summary>
public sealed partial class TbColorPickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbColorPickerDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The color the field holds, as it was given or last committed, such as <c>#rrggbb</c>, or <c>null</c>
    /// when it holds none. Text typed but not yet committed doesn't count. On a static page, the field is a plain input,
    /// so this reads the color it was rendered with.</summary>
    public string? Value
    {
        get
        {
            var input = _find();
            if (input.HasAttribute("data-static") || input.HasAttribute("data-prerender"))
            {
                return input.GetAttribute("value") is { Length: > 0 } text ? text : null;
            }

            return input.GetAttribute("data-value");
        }
    }

    /// <summary>Types the color, as <c>#rrggbb</c>, or <c>#rrggbbaa</c> for a field with <c>Alpha</c>, and commits it,
    /// as typing it and pressing Enter does. On a static page the field is a plain input that posts with its form, so
    /// this throws, as it does for a disabled or read-only field.</summary>
    public async Task ChooseAsync(string color)
    {
        if (!HexColor().IsMatch(color))
        {
            throw new ArgumentException($"Pass the color as #rrggbb or #rrggbbaa, not {color}.", nameof(color));
        }

        var input = _find();
        Typing.ThrowIfLocked(input, "a color");
        if (input.HasAttribute("data-static") || input.HasAttribute("data-prerender"))
        {
            throw new InvalidOperationException("A color picker on a static page is a plain input that posts with its "
                + "form; render it on an interactive page to choose a color.");
        }

        await input.ChangeAsync(new ChangeEventArgs { Value = color });
    }

    /// <summary>Clears the field with its clear button, as a user does. A color picker that isn't <c>Clearable</c>,
    /// holds no color, or is read-only or disabled has no clear button, so this throws, as it does on a static page.
    /// </summary>
    public async Task ClearAsync()
    {
        var clear = _find().Closest(".tb-field")?.QuerySelector("[data-part=clear]") ?? throw new
            InvalidOperationException("The color picker has no clear button; make it Clearable, choose a color first, and "
                + "leave it editable.");
        await clear.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    [System.Text.RegularExpressions.GeneratedRegex("^#(?:[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")]
    private static partial System.Text.RegularExpressions.Regex HexColor();
}
