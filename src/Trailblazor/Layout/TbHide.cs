using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

/// <summary>Hides its content while the window is below or from a breakpoint's width. Inside an element with the
/// <c>tb-own-breakpoints</c> class, it goes by that element's width instead. The stylesheet alone decides, so
/// the right content shows on a static page, and on a prerendered one before it's interactive. Hidden content still
/// renders and reaches the browser; to leave it out, use a <see cref="TbMediaQuery"/>.</summary>
public sealed class TbHide : TbComponentBase
{
    /// <summary>Hides the content while the window is narrower than this breakpoint, such as
    /// <see cref="Breakpoint.Md"/> for below 768px. With <see cref="Breakpoint.Xs"/>, it hides nothing.</summary>
    [Parameter]
    public Breakpoint? Below { get; set; }

    /// <summary>Hides the content while the window is at least as wide as this breakpoint, such as
    /// <see cref="Breakpoint.Md"/> for 768px and wider. With <see cref="Below"/>, it shows only between the two.
    /// <see cref="Breakpoint.Xs"/> hides it at every width, so it isn't rendered at all.</summary>
    [Parameter]
    public Breakpoint? From { get; set; }

    /// <summary>The content to hide. Its elements lay out as if the wrapper weren't there, so they still lay out as
    /// items of a stack, grid or toolbar around it.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "div");
        builder.AddMultipleAttributes(1, AdditionalAttributes);
        builder.AddAttribute(2, "class", ClassNames.Join("tb-hide", HideClass("below", Below), HideClass("from", From),
            Class));
        builder.AddAttribute(3, "style", Style);
        if (From is not Breakpoint.Xs)
        {
            builder.AddContent(4, ChildContent);
        }

        builder.CloseElement();
    }

    // The tb-hide-below-* and tb-hide-from-* utilities, which have no Xs: nothing is narrower than it.
    private static string? HideClass(string side, Breakpoint? breakpoint) => breakpoint is null or Breakpoint.Xs
        ? null
        : $"tb-hide-{side}-{breakpoint.Value.ToString().ToLowerInvariant()}";
}
