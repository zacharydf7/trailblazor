using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor;

// One visible toast and its timer, which pauses while the toaster pauses every toast, and while focus is on it even
// where the toaster's script doesn't run. C#, so it can stay internal.
internal sealed class ToastFrame : ComponentBase, IDisposable
{
    private ITimer? _timer;
    private long _startedAt;
    private TimeSpan? _remaining;
    private int _version = -1;
    private bool _focused;

    [Parameter, EditorRequired]
    public ToastReference Toast { get; set; } = default!;

    // A closed toast stays for a moment while it fades, out of reach of the pointer and screen readers.
    [Parameter]
    public bool Leaving { get; set; }

    // The pointer or focus is on the toaster, or the page is hidden.
    [Parameter]
    public bool Paused { get; set; }

    [Inject]
    private ToastService Toasts { get; set; } = default!;

    [Inject]
    private TimeProvider Time { get; set; } = default!;

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    protected override void OnParametersSet()
    {
        // New content or a new lifetime gets the full time again.
        if (Toast.Version != _version)
        {
            _version = Toast.Version;
            _timer?.Dispose();
            _timer = null;
            _remaining = Toast.Lifetime;
        }

        Hold();
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "li");
        builder.AddAttribute(1, "data-part", "toast");
        builder.AddAttribute(2, "class", ClassNames.Join("tb-toast", ClassNames.Modifier("tb-toast", Toast.Tone),
            Toast.Options.Filled ?? Toasts.Settings.Filled ? "tb-toast--filled" : null));
        builder.AddAttribute(3, "data-leaving", Leaving ? "" : null);
        builder.AddAttribute(4, "inert", Leaving);
        // F8 and the testing helpers find the newest toast by it, since each position has a list of its own.
        builder.AddAttribute(5, "data-order", Toast.Order);
        builder.AddAttribute(7, "onfocusin",
            EventCallback.Factory.Create<FocusEventArgs>(this, () => Hold(focused: true)));
        builder.AddAttribute(8, "onfocusout",
            EventCallback.Factory.Create<FocusEventArgs>(this, () => Hold(focused: false)));
        if (Icon is { } icon)
        {
            builder.OpenComponent<TbIcon>(9);
            builder.AddComponentParameter(10, nameof(TbIcon.Icon), icon);
            builder.AddAttribute(11, "data-part", "icon");
            builder.AddAttribute(12, "class", "tb-toast__icon");
            builder.CloseComponent();
        }

        builder.OpenElement(13, "div");
        builder.AddAttribute(14, "class", ClassNames.Join("tb-toast__body",
            ClickedAction is null ? null : "tb-toast__body--clickable"));
        if (ClickedAction is { } clicked)
        {
            builder.AddAttribute(15, "onclick",
                EventCallback.Factory.Create<MouseEventArgs>(this, () => RunAsync(clicked)));
        }

        if (Toast.Options.Title is { } title && !string.IsNullOrWhiteSpace(title))
        {
            builder.OpenElement(16, "div");
            builder.AddAttribute(17, "data-part", "title");
            builder.AddAttribute(18, "class", "tb-toast__title");
            builder.AddContent(19, title);
            builder.CloseElement();
        }

        builder.OpenElement(20, "div");
        builder.AddAttribute(21, "data-part", "message");
        builder.AddAttribute(22, "class", "tb-toast__message");
        if (Toast.Options.Content is { } content)
        {
            builder.OpenComponent<FieldHost>(23);
            builder.AddComponentParameter(24, nameof(FieldHost.ChildContent), content);
            builder.CloseComponent();
        }
        else
        {
            builder.AddContent(24, Toast.Message);
        }

        builder.CloseElement();
        // Two buttons beside the message would leave it little room, so they go under it.
        var actions = Toast.Options.Actions;
        if (actions is [var first, var second])
        {
            builder.OpenElement(25, "div");
            builder.AddAttribute(26, "class", "tb-toast__actions");
            builder.AddEventStopPropagationAttribute(27, "onclick", true);
            builder.AddContent(28, Button(first));
            builder.AddContent(29, Button(second));
            builder.CloseElement();
        }

        builder.CloseElement();
        if (actions is [var only])
        {
            builder.AddContent(30, Button(only));
        }

        builder.OpenComponent<TbIconButton>(31);
        builder.AddComponentParameter(32, nameof(TbIconButton.Icon), BuiltInIcons.Close);
        builder.AddComponentParameter(33, nameof(TbIconButton.AriaLabel), Localizer[TbStrings.ToastDismiss]);
        builder.AddComponentParameter(34, nameof(TbIconButton.Size), Size.Small);
        builder.AddComponentParameter(35, nameof(TbIconButton.OnClick), EventCallback.Factory.Create<MouseEventArgs>(
            this, () => Toasts.Close(Toast, ToastCloseReason.CloseButton)));
        builder.AddAttribute(36, "data-part", "close");
        builder.CloseComponent();
        builder.CloseElement();
    }

    private RenderFragment Button(ToastAction action) => builder =>
    {
        builder.OpenComponent<TbButton>(0);
        builder.AddComponentParameter(1, nameof(TbButton.Variant), Variant.Text);
        builder.AddComponentParameter(2, nameof(TbButton.Size), Size.Small);
        builder.AddComponentParameter(3, nameof(TbButton.OnClick),
            EventCallback.Factory.Create<MouseEventArgs>(this, () => RunAsync(action)));
        builder.AddComponentParameter(4, nameof(TbButton.ChildContent),
            (RenderFragment)(text => text.AddContent(0, action.Text)));
        builder.AddAttribute(5, "data-part", "action");
        builder.CloseComponent();
    };

    // The action a click on the message runs, when the toast asks for that and has one.
    private ToastAction? ClickedAction => Toast.Options.ClickRunsAction ? Toast.Options.Action : null;

    // The tone's icon unless the toast names its own or none.
    private Icon? Icon => !Toast.Options.ShowIcon ? null : Toast.Options.Icon ?? BuiltInIcons.ForTone(Toast.Tone);

    private void Hold(bool? focused = null)
    {
        _focused = focused ?? _focused;
        if (_focused || Paused)
        {
            Pause();
        }
        else
        {
            Resume();
        }
    }

    private void Pause()
    {
        if (_timer is null)
        {
            return;
        }

        _timer.Dispose();
        _timer = null;
        _remaining -= Time.GetElapsedTime(_startedAt);
    }

    private void Resume()
    {
        // Static rendering has no circuit to close the toast on later.
        if (_timer is not null || _remaining is not { } remaining || !RendererInfo.IsInteractive)
        {
            return;
        }

        _startedAt = Time.GetTimestamp();
        _timer = Time.CreateTimer(_ => InvokeAsync(() => Toasts.Close(Toast, ToastCloseReason.TimedOut)), null,
            remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero, Timeout.InfiniteTimeSpan);
    }

    private async Task RunAsync(ToastAction action)
    {
        Toasts.Close(Toast, ToastCloseReason.Action);
        try
        {
            await action.OnClick.InvokeAsync();
        }
        finally
        {
            Toasts.ActionRan();
        }
    }

    public void Dispose() => _timer?.Dispose();
}
