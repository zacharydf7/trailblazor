using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor;

// What the popups of the date pickers share.
internal static class CalendarPopup
{
    // The ready-made choices beside the calendar.
    public static RenderFragment Presets<TPreset>(object picker, string name, IReadOnlyList<TPreset> presets,
        Func<TPreset, string> label, Func<TPreset, bool> isDisabled, Func<TPreset, Task> choose) => builder =>
    {
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "role", "group");
        builder.AddAttribute(2, "aria-label", name);
        builder.AddAttribute(3, "data-part", "presets");
        builder.AddAttribute(4, "class", "tb-date-range__presets");
        foreach (var preset in presets)
        {
            builder.OpenComponent<TbButton>(5);
            builder.AddComponentParameter(6, nameof(TbButton.Variant), Variant.Text);
            builder.AddComponentParameter(7, nameof(TbButton.Size), Size.Small);
            builder.AddComponentParameter(8, nameof(TbButton.Disabled), isDisabled(preset));
            builder.AddComponentParameter(9, nameof(TbButton.OnClick),
                EventCallback.Factory.Create<MouseEventArgs>(picker, () => choose(preset)));
            builder.AddComponentParameter(10, nameof(TbButton.ChildContent),
                (RenderFragment)(text => text.AddContent(0, label(preset))));
            builder.AddAttribute(11, "data-part", "preset");
            builder.CloseComponent();
        }

        builder.CloseElement();
    };
}
