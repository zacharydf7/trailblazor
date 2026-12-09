using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

// The dialog behind IDialogService.ConfirmAsync, AskAsync with a deny button, and, with no cancel button, AlertAsync.
// C#, so it can stay internal.
internal sealed class ConfirmDialog : TbDialogContent<bool>
{
    [Parameter]
    public string Message { get; set; } = "";

    // Rich content in place of the message.
    [Parameter]
    public RenderFragment? Content { get; set; }

    [Parameter]
    public string? DenyText { get; set; }

    [Parameter]
    public string ConfirmText { get; set; } = "";

    [Parameter]
    public string? CancelText { get; set; }

    [Parameter]
    public Tone Tone { get; set; } = Tone.Primary;

    [Parameter]
    public bool ShowIcon { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "tb-dialog__message");
        if (ShowIcon && BuiltInIcons.ForTone(Tone) is { } icon)
        {
            builder.OpenComponent<TbIcon>(2);
            builder.AddComponentParameter(3, nameof(TbIcon.Icon), icon);
            builder.AddComponentParameter(4, nameof(TbIcon.Tone), Tone);
            builder.AddAttribute(5, "data-part", "icon");
            builder.CloseComponent();
        }

        if (Content is not null)
        {
            builder.OpenElement(6, "div");
            builder.AddAttribute(7, "id", Dialog.DescriptionId);
            builder.AddAttribute(8, "data-part", "message");
            builder.OpenComponent<FieldHost>(9);
            builder.AddComponentParameter(10, nameof(FieldHost.ChildContent), Content);
            builder.CloseComponent();
            builder.CloseElement();
        }
        else
        {
            builder.OpenComponent<TbText>(10);
            builder.AddAttribute(11, "id", Dialog.DescriptionId);
            builder.AddComponentParameter(12, nameof(TbText.ChildContent),
                (RenderFragment)(text => text.AddContent(0, Message)));
            builder.CloseComponent();
        }

        builder.CloseElement();
        builder.OpenComponent<TbDialogActions>(13);
        builder.AddComponentParameter(14, nameof(TbDialogActions.ChildContent), (RenderFragment)(actions =>
        {
            var attributes = Dialog.Options.AnswerButtonAttributes;
            // Beside a deny button, cancel steps back as a text button, so the two answers stand out.
            if (CancelText is not null)
            {
                DialogButtons.Add(actions, 0, this, CancelText, DenyText is null ? Variant.Outlined : Variant.Text,
                    Tone.Neutral, Dialog.CancelAsync, attributes: attributes?.Cancel);
            }

            if (DenyText is not null)
            {
                DialogButtons.Add(actions, 10, this, DenyText, Variant.Outlined, Tone, () => Dialog.CloseAsync(false),
                    attributes: attributes?.Deny);
            }

            DialogButtons.Add(actions, 20, this, ConfirmText, Variant.Filled, Tone, () => Dialog.CloseAsync(true),
                attributes: attributes?.Confirm);
        }));
        builder.CloseComponent();
    }
}
