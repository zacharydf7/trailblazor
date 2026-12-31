using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor;

/// <summary>Replaces what the dialog's header shows with the app's own content, such as a title bar with its own
/// buttons. Put it anywhere in the dialog's content. It renders in the header, so it still shows while the dialog is
/// minimized, and dragging it moves a draggable dialog, whose Move button stays for the keyboard. The header's own
/// title, window buttons and close button give way to it, so the app renders the controls it needs, such as one that
/// sets <see cref="DialogReference.WindowState"/> back to normal. The title still names the dialog. When
/// <see cref="DialogOptions.ShowHeader"/> is false, it shows nothing.</summary>
public sealed class TbDialogHeader : ComponentBase, IDisposable
{
    [CascadingParameter]
    private DialogReference? Dialog { get; set; }

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    /// <summary>What the header shows.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Raised with the dialog's new <see cref="DialogReference.WindowState"/> each time it changes, so the
    /// header can show the controls for it, such as a Restore button while the dialog is minimized. The component
    /// that sets it renders again afterward, as with any <see cref="EventCallback"/>.</summary>
    [Parameter]
    public EventCallback<DialogWindowState> WindowStateChanged { get; set; }

    private DialogReference Reference => Dialog
        ?? throw new InvalidOperationException($"Put {nameof(TbDialogHeader)} inside a dialog.");

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (AssignedRenderMode is null && StaticCallbackCheck.HasCallback(parameters) && !RendererInfo.IsInteractive)
        {
            Services.GetService<StaticCallbackCheck>()?.Check(this, parameters);
        }

        return base.SetParametersAsync(parameters);
    }

    /// <inheritdoc />
    protected override void OnInitialized() => Reference.WindowStateAnswered += OnWindowStateChanged;

    /// <inheritdoc />
    protected override void OnParametersSet() => Reference.Fill(Reference.CustomHeader, this, ChildContent);

    // The dialog's event can fire off Blazor's dispatcher, so the callback goes through InvokeAsync.
    private async Task OnWindowStateChanged(DialogWindowState state)
    {
        try
        {
            await InvokeAsync(() => WindowStateChanged.InvokeAsync(state));
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // Unsubscribe first: emptying the header restores a minimized dialog, and that restore shouldn't be reported.
        Dialog?.WindowStateAnswered -= OnWindowStateChanged;
        Dialog?.Empty(Dialog.CustomHeader, this);
    }
}
