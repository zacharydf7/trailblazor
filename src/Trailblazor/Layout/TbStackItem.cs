using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

/// <summary>An item in a <see cref="TbStack"/> that can take the room the others leave, such as a search field in a
/// row of buttons.</summary>
public sealed class TbStackItem : TbComponentBase
{
    /// <summary>Makes the item take the room the stack's other items leave: the rest of a row's width, or the rest of
    /// a column's height when the stack has a height of its own. It can also shrink below its content's width, so a
    /// long value is cut off rather than pushing the row wider, except in a stack that wraps, where the row wraps
    /// first.</summary>
    [Parameter]
    public bool Grow { get; set; }

    /// <summary>The element to render, such as <see cref="LayoutElement.Li"/> in a stack rendered as a list.
    /// Defaults to <see cref="LayoutElement.Div"/>.</summary>
    [Parameter]
    public LayoutElement As { get; set; }

    /// <summary>The item's content.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, LayoutElements.Tag(As));
        builder.AddAttribute(1, "role", LayoutElements.Role(As));
        builder.AddMultipleAttributes(2, AdditionalAttributes);
        builder.AddAttribute(3, "class", ClassNames.Join("tb-stack-item", Grow ? "tb-stack-item--grow" : null, Class));
        builder.AddAttribute(4, "style", Style);
        builder.AddContent(5, ChildContent);
        builder.CloseElement();
    }
}
