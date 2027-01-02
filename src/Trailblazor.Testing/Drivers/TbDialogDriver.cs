using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>An open dialog, found by its title: a <c>TbDialog</c> or <c>TbDrawer</c>, or one from
/// <c>IDialogService</c> such as a confirm.</summary>
public sealed class TbDialogDriver
{
    private readonly string? _title;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbDialogDriver(string? title, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_title, _findAll, _scripts) = (title, findAll, scripts);

    /// <summary>The dialog, while it's open.</summary>
    public IElement Element => Find();

    /// <summary>Waits up to <c>BunitContext.DefaultWaitTimeout</c> for the open dialog's script to attach, then
    /// returns the dialog, to find what it shows. A dialog on a static page opens and closes in the browser, so
    /// this throws for one, as it does when no dialog with the title is open.</summary>
    public async Task<IElement> WaitForAsync()
    {
        var dialog = Find();
        _scripts.Dialog(dialog);
        return dialog;
    }

    /// <summary>Waits until the app has closed the dialog, as it does once a save it started has finished. Returns at
    /// once when the dialog isn't open.</summary>
    public async Task WaitForClosedAsync() => await _scripts.WaitForAsync(() => !IsOpen);

    /// <summary>The dialog's title, which names it, read from the open dialog.</summary>
    public string Title => TitleOf(Find())!;

    /// <summary>Whether the dialog is open. A dialog on a static page opens and closes in the browser, so this throws
    /// for one.</summary>
    public bool IsOpen => Matching().Count > 0;

    /// <summary>Whether the dialog shows at its own size, minimized to its header or maximized to fill the window.
    /// </summary>
    public DialogWindowState WindowState => _scripts.Dialog(Find()).Dialog.WindowState;

    /// <summary>Whether the dialog is busy, such as while it saves, so the user can't dismiss it.</summary>
    public bool IsBusy => Find().HasAttribute("data-busy");

    /// <summary>Minimizes the dialog with its Minimize button, unless it's minimized already. Throws for a dialog
    /// without the button, which shows only when the dialog is <c>Minimizable</c>.</summary>
    public Task MinimizeAsync() => SetWindowStateAsync(DialogWindowState.Minimized, "minimize");

    /// <summary>Maximizes the dialog with its Maximize button, unless it's maximized already. Throws for a dialog
    /// without the button, which shows only when the dialog is <c>Maximizable</c>.</summary>
    public Task MaximizeAsync() => SetWindowStateAsync(DialogWindowState.Maximized, "maximize");

    /// <summary>Brings a minimized or maximized dialog back to its own size with its Restore button. Does nothing for
    /// a dialog at its own size.</summary>
    public async Task RestoreAsync() => await SetWindowStateAsync(DialogWindowState.Normal,
        WindowState == DialogWindowState.Minimized ? "minimize" : "maximize");

    /// <summary>Clicks the dialog's button with this name, such as a confirm's <c>Delete</c> or a form's <c>Save</c>.
    /// When the click closes the dialog, this waits for a <c>TbDialog</c>'s or <c>TbDrawer</c>'s <c>OpenChanged</c> to
    /// finish. Throws for a busy or disabled button, which a user can't click.</summary>
    public async Task ChooseAsync(string button)
    {
        var dialog = _scripts.Dialog(Find()).Dialog;
        var buttons = Find().QuerySelectorAll("button").Where(found => Choices.NameOf(found) == button).ToList();
        if (buttons is not [var only])
        {
            throw new InvalidOperationException($"Expected one button named \"{button}\" in the dialog, found "
                + $"{buttons.Count}.");
        }

        TbButtonDriver.ThrowIfOff(only);
        await ClickAndWaitAsync(dialog, only);
    }

    /// <summary>Clicks the close button in the dialog's header, whatever its label says, and waits for a
    /// <c>TbDialog</c>'s or <c>TbDrawer</c>'s <c>OpenChanged</c> to finish. Throws for a dialog without the button, and
    /// for a busy one, which the button can't close.</summary>
    public async Task CloseAsync()
    {
        var button = Find().QuerySelector(":scope > [data-part=header] [data-part=close]")
            ?? throw new InvalidOperationException("This dialog has no Close button.");
        ThrowIfBusy();
        await ClickAndWaitAsync(_scripts.Dialog(Find()).Dialog, button);
    }

    private async Task ClickAndWaitAsync(DialogReference dialog, IElement button)
    {
        var answered = _scripts.AnsweredDialogs;
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        await AnsweredAsync(dialog, answered);
    }

    /// <summary>Dismisses the dialog with Escape, as a keyboard user does, and waits for a <c>TbDialog</c>'s or
    /// <c>TbDrawer</c>'s <c>OpenChanged</c> to finish. This throws for a dialog whose options don't let Escape dismiss
    /// it, and for a busy one.</summary>
    public async Task CancelAsync()
    {
        var frame = _scripts.Dialog(Find());
        if (frame.Dialog.Options.DismissOnEscape != true)
        {
            throw new InvalidOperationException("This dialog's options don't let Escape dismiss it.");
        }

        ThrowIfBusy();

        var answered = _scripts.AnsweredDialogs;
        await _scripts.InvokeAsync(() => frame.Dismiss(DialogDismissReason.Escape));
        await AnsweredAsync(frame.Dialog, answered);
    }

    private void ThrowIfBusy()
    {
        if (IsBusy)
        {
            throw new InvalidOperationException("This dialog is busy, so the user can't dismiss it. Wait for the app "
                + "to finish, or press Escape yourself to check that it stays open.");
        }
    }

    // The header's Minimize and Maximize buttons each toggle between their state and the dialog's own size.
    private async Task SetWindowStateAsync(DialogWindowState state, string part)
    {
        if (WindowState == state)
        {
            return;
        }

        var button = Find().QuerySelector($":scope > [data-part=header] [data-part={part}]")
            ?? throw new InvalidOperationException($"This dialog has no {char.ToUpperInvariant(part[0])}{part[1..]} "
                + "button.");
        var dialog = _scripts.Dialog(Find()).Dialog;
        var counted = dialog.WindowStateCommits;
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        await _scripts.WaitForAsync(() => dialog.WindowStateCommits > counted);
    }

    // A dialog that stays open, or that its content kept open, has no answer to wait for.
    private Task AnsweredAsync(DialogReference dialog, int answered) =>
        dialog.IsClosing ? _scripts.WaitForAnswerAsync(answered) : Task.CompletedTask;

    internal IElement Find()
    {
        var dialogs = Matching();
        return dialogs.Count == 1 ? dialogs[0] : throw new InvalidOperationException(dialogs.Count == 0
            ? _title is null ? "No dialog is in the markup." : $"No dialog titled \"{_title}\" is in the markup."
            : _title is null ? $"{dialogs.Count} dialogs are open; give the title of the one to use."
            : $"{dialogs.Count} dialogs are titled \"{_title}\"; give each its own title.");
    }

    // A static page's dialog has the browser open and close it.
    private List<IElement> Matching()
    {
        var dialogs = _findAll("dialog[data-part=dialog]")
            .Where(dialog => _title is null || TitleOf(dialog) == _title).ToList();
        if (dialogs.Any(dialog => dialog.HasAttribute("closedby")))
        {
            throw new InvalidOperationException("A dialog on a static page opens and closes in the browser; test it in "
                + "Playwright.");
        }

        return dialogs;
    }

    // Named as a browser names it, so a title of markup on several lines reads as one line of words.
    private string? TitleOf(IElement dialog) =>
        _findAll($"[id='{dialog.GetAttribute("aria-labelledby")}']").SingleOrDefault() is { } title
            ? Choices.NameOf(title) : null;
}
