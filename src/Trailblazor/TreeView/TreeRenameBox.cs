using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor;

// The text box a tree row's label turns into while it's renamed. It keeps what is typed itself, so typing draws only
// the box. Enter saves, Escape cancels and leaving the box saves; the tree's script keeps Enter and Escape from a form
// or dialog around the tree. C#, so it can stay internal.
internal sealed class TreeRenameBox : ComponentBase
{
    private string _text = "";

    [Parameter, EditorRequired]
    public string Text { get; set; } = "";

    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    [Parameter]
    public string? Error { get; set; }

    [Parameter, EditorRequired]
    public string ErrorId { get; set; } = "";

    // Saves the text, keeping focus on the row when it's true, as after Enter.
    [Parameter, EditorRequired]
    public Func<string, bool, Task> OnSave { get; set; } = default!;

    [Parameter, EditorRequired]
    public Func<Task> OnCancel { get; set; } = default!;

    public static RenderFragment Render(string text, string label, string? error, string errorId,
        Func<string, bool, Task> onSave, Func<Task> onCancel) => builder =>
        {
            builder.OpenComponent<TreeRenameBox>(0);
            builder.AddComponentParameter(1, nameof(Text), text);
            builder.AddComponentParameter(2, nameof(Label), label);
            builder.AddComponentParameter(3, nameof(Error), error);
            builder.AddComponentParameter(4, nameof(ErrorId), errorId);
            builder.AddComponentParameter(5, nameof(OnSave), onSave);
            builder.AddComponentParameter(6, nameof(OnCancel), onCancel);
            builder.CloseComponent();
        };

    protected override void OnInitialized() => _text = Text;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // Clicks in the box stay with it, so they don't select or open the row.
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "class", "tb-tree__rename");
        builder.AddEventStopPropagationAttribute(2, "onclick", true);
        builder.AddEventStopPropagationAttribute(3, "ondblclick", true);
        builder.OpenElement(4, "input");
        builder.AddAttribute(5, "type", "text");
        builder.AddAttribute(6, "data-part", "rename");
        builder.AddAttribute(7, "class", "tb-tree__rename-input tb-free-text");
        builder.AddAttribute(8, "aria-label", Label);
        builder.AddAttribute(9, "autocomplete", "off");
        builder.AddAttribute(10, "aria-invalid", Error is null ? null : "true");
        builder.AddAttribute(11, "aria-describedby", Error is null ? null : ErrorId);
        // The box starts with the row's text and is never written again, so a render can't undo what is being typed.
        builder.AddAttribute(12, "value", Text);
        builder.AddAttribute(13, "oninput", EventCallback.Factory.Create<ChangeEventArgs>(this,
            args => _text = args.Value as string ?? ""));
        builder.AddAttribute(14, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, OnKeyDownAsync));
        builder.AddAttribute(15, "onblur", EventCallback.Factory.Create<FocusEventArgs>(this,
            () => OnSave(_text, false)));
        builder.CloseElement();
        if (Error is not null)
        {
            builder.OpenElement(16, "span");
            builder.AddAttribute(17, "id", ErrorId);
            builder.AddAttribute(18, "data-part", "rename-error");
            builder.AddAttribute(19, "class", "tb-tree__rename-error");
            builder.AddContent(20, Error);
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private Task OnKeyDownAsync(KeyboardEventArgs args) => args.IsComposing ? Task.CompletedTask : args.Key switch
    {
        "Enter" => OnSave(_text, true),
        "Escape" => OnCancel(),
        _ => Task.CompletedTask,
    };
}
