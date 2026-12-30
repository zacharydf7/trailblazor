using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor;

// The buttons of dialog content written in C#, as a <TbButton> would be in markup.
internal static class DialogButtons
{
    public static void Add(RenderTreeBuilder builder, int sequence, object receiver, string text, Variant variant,
        Tone tone, Func<Task> onClick, string? part = null, IReadOnlyDictionary<string, object>? attributes = null,
        bool loading = false)
    {
        builder.OpenComponent<TbButton>(sequence);
        builder.AddMultipleAttributes(sequence, attributes);
        builder.AddComponentParameter(sequence + 1, nameof(TbButton.Variant), variant);
        builder.AddComponentParameter(sequence + 2, nameof(TbButton.Tone), tone);
        builder.AddComponentParameter(sequence + 3, nameof(TbButton.OnClick),
            EventCallback.Factory.Create<MouseEventArgs>(receiver, onClick));
        builder.AddComponentParameter(sequence + 4, nameof(TbButton.ChildContent),
            (RenderFragment)(content => content.AddContent(0, text)));
        builder.AddAttribute(sequence + 5, "data-part", part);
        builder.AddComponentParameter(sequence + 6, nameof(TbButton.Loading), loading);
        builder.CloseComponent();
    }
}
