namespace Trailblazor;

/// <summary>How a dialog opened through <see cref="IDialogService"/> behaves. Each call passes its own.</summary>
public sealed record DialogOptions
{
    /// <summary>Blocks the rest of the page and keeps focus inside the dialog. On by default; false leaves the page
    /// usable. An open dialog can change it through <see cref="DialogReference.Modal"/>.</summary>
    public bool Modal { get; init; } = true;

    /// <summary>Lets Escape cancel the dialog. Left unset, it follows <see cref="DialogSettings.DismissOnEscape"/>.
    /// </summary>
    public bool? DismissOnEscape { get; init; }

    /// <summary>Lets a click outside a modal dialog cancel it. Left unset, it follows
    /// <see cref="DialogSettings.DismissOnBackdrop"/>.</summary>
    public bool? DismissOnBackdrop { get; init; }

    /// <summary>Cancels the dialog when the app goes to another page without reloading, by a link, from code or
    /// with the browser's Back button, since the dialog's host is in the layout and would keep it open over the new
    /// page. The dialog is canceled as from code, without asking whether it may be dismissed. Only a change of the
    /// address's path counts: a new query string or fragment is the same page. False keeps the dialog open, as for a
    /// tool window. Left unset, it follows <see cref="DialogSettings.CloseOnNavigation"/>.
    /// A <see cref="TbDialog"/> in a page's markup isn't closed this way: it leaves with its page, or stays with
    /// its layout. Code that awaits the result keeps running after its page has gone, and a dialog it opens then
    /// appears on the new page and stays. So before opening another dialog because this one wasn't confirmed, check
    /// that the page is still there, such as with a flag the page's Dispose sets.</summary>
    public bool? CloseOnNavigation { get; init; }

    /// <summary>Opens the dialog in the browser's top layer, above everything on the page. False keeps it on the page,
    /// below popups that other libraries add to the page's body, such as an editor's menus or a date picker, so they
    /// can be used from inside it. Left unset, it follows <see cref="DialogSettings.TopLayer"/>.</summary>
    public bool? TopLayer { get; init; }

    /// <summary>CSS selectors for parts of the page the dialog makes inert while it's open, such as an editor's menu,
    /// toolbar and side panels beside the document a non-modal dialog works on. Only elements that match as it opens
    /// are blocked, and one that holds the dialog or sits inside it is left usable. They're freed before focus goes
    /// back, as the dialog closes. An entry that isn't a valid selector stops the dialog from opening, with an error
    /// quoting the selectors.</summary>
    public IReadOnlyList<string> BlockedRegions { get; init; } = [];

    /// <summary>How wide the dialog grows. Left unset, it follows <see cref="DialogSettings.Size"/>, which defaults to
    /// <see cref="DialogSize.Medium"/>.</summary>
    public DialogSize? Size { get; init; }

    /// <summary>The widest the dialog grows, as a CSS length such as <c>40rem</c>, for a width between the steps of
    /// <see cref="Size"/>. It takes the place of the size, except with <see cref="DialogSize.Fit"/>, where it caps the
    /// content's width. The dialog is still never wider than the window, and a size set later replaces it.</summary>
    public string? Width { get; init; }

    /// <summary>How tall the dialog is, as a CSS length such as <c>30rem</c>, so content that fills, such as a data
    /// grid with <c>Fill</c> under a row of filters, has a height to take. Left unset, it follows
    /// <see cref="DialogSettings.Height"/>, and without that the dialog grows with its content. The dialog is still
    /// never taller than the window. A full, maximized or minimized dialog, a drawer, and a dialog the user has
    /// resized ignore it.</summary>
    public string? Height { get; init; }

    /// <summary>Where the dialog sits in the window. Defaults to <see cref="DialogPosition.Center"/>.</summary>
    public DialogPosition Position { get; init; } = DialogPosition.Center;

    /// <summary>What gets focus when the dialog opens. An element marked <c>autofocus</c> takes precedence. Defaults
    /// to <see cref="DialogFocus.FirstField"/>.</summary>
    public DialogFocus InitialFocus { get; init; } = DialogFocus.FirstField;

    /// <summary>Shows the header with the title. On by default; without it, the title is still the dialog's accessible
    /// name.</summary>
    public bool ShowHeader { get; init; } = true;

    /// <summary>Shows a close button in the header, which cancels the dialog. Left unset, it follows
    /// <see cref="DialogSettings.CloseButton"/>, except on a message box, which has none.</summary>
    public bool? CloseButton { get; init; }

    /// <summary>Shows a button in the header that collapses the dialog to its header, in a tray along the bottom-end
    /// edge. A <see cref="Modal"/> dialog leaves the page usable while it is minimized, and blocks it again once
    /// restored.</summary>
    public bool Minimizable { get; init; }

    /// <summary>Shows a button in the header that makes the dialog fill the window.</summary>
    public bool Maximizable { get; init; }

    /// <summary>Whether the dialog opens at its own size, minimized or maximized. Opening it minimized needs
    /// <see cref="Minimizable"/> and the header. Defaults to <see cref="DialogWindowState.Normal"/>.</summary>
    public DialogWindowState WindowState { get; init; }

    /// <summary>Lets the user move a dialog that isn't <see cref="Modal"/> by dragging its header, or with the arrow
    /// keys on the move button the header gains.</summary>
    public bool Draggable { get; init; }

    /// <summary>Lets the user resize a dialog that isn't <see cref="Modal"/> by dragging the grip in its bottom-end
    /// corner, or with the arrow keys on the grip.</summary>
    public bool Resizable { get; init; }

    /// <summary>Extra CSS classes for the dialog and its inner parts.</summary>
    public DialogClasses? Classes { get; init; }

    /// <summary>Extra attributes, such as an <c>id</c>, for the header's minimize, maximize and close buttons.
    /// </summary>
    public DialogWindowButtonAttributes? WindowButtonAttributes { get; init; }

    /// <summary>Extra attributes, such as an <c>id</c>, for the buttons that answer a confirm, question, alert or
    /// prompt. Other dialogs' buttons are the app's own.</summary>
    public DialogAnswerButtonAttributes? AnswerButtonAttributes { get; init; }

    /// <summary>The words the header's buttons and the Move and Resize menus show and say to screen readers. Each one
    /// left null uses the app's text.</summary>
    public DialogLabels? Labels { get; init; }

    /// <summary>A label the dialog's use is counted under, such as <c>"delete-trail"</c>, through the
    /// <c>Trailblazor</c> meter: shown each time it opens, and counted in <c>trailblazor.dialog.closed</c> and
    /// <c>trailblazor.dialog.duration</c> with how it closed: <c>confirmed</c>, <c>denied</c> (the deny button of
    /// <c>IDialogService.AskAsync</c>), <c>canceled</c>, <c>closed_by_escape</c>, <c>closed_by_backdrop</c> or
    /// <c>closed_by_button</c>. Its title and result are never recorded. It names the dialog, never the user.</summary>
    public string? TelemetryName { get; init; }
}
