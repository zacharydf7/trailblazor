using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>The base for a dialog's content when the dialog has no result, such as one that only informs. Open it with
/// <see cref="IDialogService.ShowAsync{TDialog}"/>, which returns whether it was confirmed. Close it with
/// <c>Dialog.ConfirmAsync()</c> to confirm or <c>Dialog.CancelAsync()</c> to cancel. Its markup becomes the dialog's
/// body; put the buttons in a <see cref="TbDialogActions"/>.</summary>
public abstract class TbDialogContent : TbDialogContent<bool>
{
    // A dialog with no result has no value to close with, so its reference offers ConfirmAsync in place of CloseAsync.
    /// <summary>The open dialog, so the content can close it, with <c>Dialog.ConfirmAsync()</c> or
    /// <c>Dialog.CancelAsync()</c>, and change it while it's open, as in <c>Dialog.Size = DialogSize.Large</c>.
    /// </summary>
    protected new DialogReference Dialog => base.Dialog;
}

/// <summary>The base for a dialog's content that closes with a <typeparamref name="TResult"/>, opened with
/// <see cref="IDialogService.ShowAsync{TDialog, TResult}"/>. Its markup becomes the dialog's body; put the buttons in a
/// <see cref="TbDialogActions"/>. For a dialog with no result, inherit <see cref="TbDialogContent"/>, whose
/// <c>Dialog</c> closes with <c>ConfirmAsync()</c>. One that closes with a <see cref="bool"/> opens with
/// <see cref="IDialogService.ShowAsync{TDialog}"/> too, which returns it.</summary>
public abstract class TbDialogContent<TResult> : ComponentBase
{
    private DialogReference? _dialog;

    // The user's dismissals go to the content, so the hook is wired up as the content arrives.
    [CascadingParameter]
    private DialogReference? CascadedDialog
    {
        get => _dialog;
        set
        {
            _dialog = value;
            if (value is not null)
            {
                value.Dismiss = reason => OnDismissAsync(reason).AsTask();
                value.SetDefaultTitle(() => DefaultTitle);
            }
        }
    }

    // One member rather than one per action or setting, so the names an app gives its own handlers and markup, such
    // as CloseDialogAsync or Size.Large, stay free.
    /// <summary>The open dialog, so the content can close it, with <c>Dialog.CloseAsync(value)</c> or
    /// <c>Dialog.CancelAsync()</c>, and change it while it's open: set its <see cref="DialogReference.Size"/>,
    /// <see cref="DialogReference.Width"/>, <see cref="DialogReference.Modal"/>,
    /// <see cref="DialogReference.Position"/>, <see cref="DialogReference.WindowState"/>,
    /// <see cref="DialogReference.ShowHeader"/>,
    /// <see cref="DialogReference.CloseButton"/>, <see cref="DialogReference.Minimizable"/>,
    /// <see cref="DialogReference.Maximizable"/>, <see cref="DialogReference.Draggable"/> or
    /// <see cref="DialogReference.Resizable"/>, as in <c>Dialog.Size = DialogSize.Large</c>.</summary>
    protected DialogReference<TResult> Dialog => _dialog as DialogReference<TResult>
        ?? throw new InvalidOperationException($"Open {GetType().Name} with {nameof(IDialogService)}.");

    /// <summary>The title the dialog takes when it's opened without one, which names it for screen readers and shows in
    /// its header. Override it in a dialog that always has the same title, so callers can leave the title out. Opening
    /// a dialog without a title throws unless its content overrides this, and the dialog throws as it renders if the
    /// override returns a blank title.</summary>
    protected virtual string DefaultTitle => "";

    internal const string DefaultTitleName = nameof(DefaultTitle);

    /// <summary>Called when the user presses Escape, clicks the backdrop or presses the close button, and cancels the
    /// dialog unless overridden. Override it to send these through the dialog's own cancel, such as one that asks
    /// about unsaved changes first; the dialog stays open unless the override closes it. Closing from code doesn't call
    /// it.
    /// </summary>
    // A ValueTask, since C# would let an override of a Task return a Task<bool> that nothing reads.
    protected virtual ValueTask OnDismissAsync(DialogDismissReason reason) => new(Dialog.CancelAsync());
}
