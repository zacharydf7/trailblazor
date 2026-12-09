using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// The warning mark of a tab or accordion header with an error, which shows the error in a tooltip on hover, and on
// keyboard focus of the header around it. Screen readers already hear the error as the header's description, so the
// tooltip doesn't describe the header again.
internal static class ErrorMark
{
    public static RenderFragment For(string text) => builder =>
    {
        // tooltip.js shows a data-holder-focus anchor's tooltip when the focusable element around it takes focus.
        builder.OpenComponent<TbTooltip>(0);
        builder.AddComponentParameter(1, nameof(TbTooltip.Text), text);
        builder.AddComponentParameter(2, nameof(TbTooltip.Describes), false);
        builder.AddComponentParameter(3, nameof(TbTooltip.Class), "tb-error-mark");
        builder.AddAttribute(4, "data-holder-focus", "");
        builder.AddComponentParameter(5, nameof(TbTooltip.ChildContent), (RenderFragment)(icon =>
        {
            icon.OpenComponent<TbIcon>(0);
            icon.AddComponentParameter(1, nameof(TbIcon.Icon), BuiltInIcons.Warning);
            icon.AddComponentParameter(2, nameof(TbIcon.Size), Size.Small);
            icon.AddAttribute(3, "data-part", "error-icon");
            icon.CloseComponent();
        }));
        builder.CloseComponent();
    };
}
