using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>Opens dialogs from code. Register it with <c>AddTrailblazor()</c> and put one <see cref="TbRoot"/> in the
/// layout to host the dialogs.</summary>
public interface IDialogService
{
    /// <summary>The open dialogs, oldest first; the last one is on top. A closing dialog stays in the list, with
    /// <see cref="DialogReference.IsClosing"/> set, until it has faded out.</summary>
    IReadOnlyList<DialogReference> OpenDialogs { get; }

    /// <summary>Whether a dialog is open, not counting one that is closing. For a script that checks without knowing
    /// the dialogs' markup, <see cref="TbRoot"/> renders the number of those dialogs, closing ones left out, as
    /// <c>data-tb-open-dialogs</c> on a hidden element on the page.</summary>
    bool HasOpenDialogs { get; }

    // The overloads differ in their type parameter count, so no call is ambiguous.
#pragma warning disable RS0026
    /// <summary>Opens <typeparamref name="TDialog"/> and returns at once, with a reference that closes, renames or
    /// updates it, and whose <see cref="DialogReference{TResult}.Result"/> finishes when it closes. Leave out the title
    /// for a dialog whose content overrides <c>DefaultTitle</c>.</summary>
    /// <exception cref="ArgumentException">There's no title, and the content doesn't override <c>DefaultTitle</c>.
    /// </exception>
    DialogReference<TResult> Show<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog, TResult>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<TResult>;

    /// <summary>Opens <typeparamref name="TDialog"/> and waits until it closes.</summary>
    Task<DialogResult<TResult>> ShowAsync<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog, TResult>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<TResult>;

    /// <summary>Opens <typeparamref name="TDialog"/>, a dialog with no result or a <see cref="bool"/> result, and
    /// returns at once, as <see cref="Show{TDialog, TResult}"/> does. Close it as confirmed with
    /// <see cref="DialogReference.ConfirmAsync"/>, or cancel it with <see cref="DialogReference.CancelAsync"/>.
    /// </summary>
    DialogReference<bool> Show<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<bool>;

    /// <summary>Opens <typeparamref name="TDialog"/>, a dialog with no result or a <see cref="bool"/> result, waits
    /// until it closes, and returns whether it was confirmed. Closing it with <c>CloseAsync(false)</c> returns false, as
    /// canceling it does.</summary>
    Task<bool> ShowAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<bool>;
#pragma warning restore RS0026

    /// <summary>Opens a dialog whose content type is chosen at run time, such as from a list, and returns at once, as
    /// <see cref="Show{TDialog, TResult}"/> does. <paramref name="dialog"/> must be a
    /// <see cref="TbDialogContent{TResult}"/>, and <paramref name="parameters"/> are its parameters by name.</summary>
    /// <exception cref="ArgumentException"><paramref name="dialog"/> isn't a <see cref="TbDialogContent{TResult}"/>
    /// that can be created, there's no title and it doesn't override <c>DefaultTitle</c>, or a name in
    /// <paramref name="parameters"/> isn't one of its parameters or its value doesn't fit the parameter's type.
    /// </exception>
    DialogReference<TResult> ShowDynamic<TResult>(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type dialog, string? title = null,
        IReadOnlyDictionary<string, object?>? parameters = null, DialogOptions? options = null);

    /// <summary>Opens a dialog whose content type is chosen at run time and waits until it closes. See
    /// <see cref="ShowDynamic{TResult}"/>.</summary>
    Task<DialogResult<TResult>> ShowDynamicAsync<TResult>(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type dialog, string? title = null,
        IReadOnlyDictionary<string, object?>? parameters = null, DialogOptions? options = null);

    // The overloads differ in the message's type, so no call is ambiguous.
#pragma warning disable RS0026
    /// <summary>Asks a yes-or-no question and returns true only when the answer is yes: false when it is canceled, or
    /// closed from code with false. The buttons say the app's text for <see cref="TbStrings.DialogConfirm"/> and
    /// <see cref="TbStrings.DialogCancel"/>, "OK" and "Cancel" in English, unless <paramref name="confirmText"/> and
    /// <paramref name="cancelText"/> say otherwise. With a <paramref name="telemetryName"/>, it counts as
    /// <see cref="DialogOptions.TelemetryName"/> describes, in place of the options' own. <paramref name="options"/>
    /// work as for any dialog, to size it, place it or keep Escape from canceling it. Unless they say otherwise, it's
    /// small, has no close button in its header, and a click outside it doesn't answer it.</summary>
    /// <exception cref="ArgumentException"><paramref name="title"/> is blank.</exception>
    Task<bool> ConfirmAsync(string title, string message, string? confirmText = null, string? cancelText = null,
        Tone tone = Tone.Primary, string? telemetryName = null, DialogOptions? options = null);

    /// <summary>Asks a yes-or-no question whose message is rich content, such as a record's name in bold or a list of
    /// what will be deleted, and returns true only when the answer is yes. Otherwise it works as the overload with a
    /// text message does; the content describes the dialog to screen readers, so leave controls such as buttons and
    /// links out of it.</summary>
    /// <exception cref="ArgumentException"><paramref name="title"/> is blank.</exception>
    Task<bool> ConfirmAsync(string title, RenderFragment message, string? confirmText = null,
        string? cancelText = null, Tone tone = Tone.Primary, string? telemetryName = null,
        DialogOptions? options = null);

    /// <summary>Asks a question with three answers, such as "Save", "Don't save" and "Cancel" when closing with unsaved
    /// changes, and returns true for <paramref name="confirmText"/>, false for <paramref name="denyText"/>, and null
    /// when it's canceled. The cancel button says the app's text for <see cref="TbStrings.DialogCancel"/> unless
    /// <paramref name="cancelText"/> says otherwise. <paramref name="telemetryName"/> and <paramref name="options"/>
    /// work as for <see cref="ConfirmAsync(string, string, string?, string?, Tone, string?, DialogOptions?)"/>, and
    /// the deny button counts as <c>denied</c>.</summary>
    /// <exception cref="ArgumentException"><paramref name="title"/>, <paramref name="confirmText"/> or
    /// <paramref name="denyText"/> is blank.</exception>
    Task<bool?> AskAsync(string title, string message, string confirmText, string denyText, string? cancelText = null,
        Tone tone = Tone.Primary, string? telemetryName = null, DialogOptions? options = null);

    /// <summary>Asks a question with three answers, with the message as rich content, such as the name of the record
    /// with unsaved changes in bold. Otherwise it works as the overload with a text message does; the content describes
    /// the dialog to screen readers, so leave controls such as buttons and links out of it.</summary>
    /// <exception cref="ArgumentException"><paramref name="title"/>, <paramref name="confirmText"/> or
    /// <paramref name="denyText"/> is blank.</exception>
    Task<bool?> AskAsync(string title, RenderFragment message, string confirmText, string denyText,
        string? cancelText = null, Tone tone = Tone.Primary, string? telemetryName = null,
        DialogOptions? options = null);

    /// <summary>Tells the user something with one button, the app's text for <see cref="TbStrings.DialogConfirm"/>
    /// ("OK") unless <paramref name="okText"/> says otherwise, and the tone's icon. Finishes when it closes. With a
    /// <paramref name="telemetryName"/>, it counts as <see cref="DialogOptions.TelemetryName"/> describes, in place of
    /// the options' own. <paramref name="options"/> work as for any dialog, to size it, place it or keep Escape from
    /// closing it. Unless they say otherwise, it's small, has no close button in its header, and a click outside it
    /// doesn't close it.</summary>
    /// <exception cref="ArgumentException"><paramref name="title"/> is blank.</exception>
    Task AlertAsync(string title, string message, string? okText = null, Tone tone = Tone.Info,
        string? telemetryName = null, DialogOptions? options = null);

    /// <summary>Tells the user something with one button, with the message as rich content, such as a list. Otherwise
    /// it works as the overload with a text message does; the content describes the dialog to screen readers, so leave
    /// controls such as buttons and links out of it.</summary>
    /// <exception cref="ArgumentException"><paramref name="title"/> is blank.</exception>
    Task AlertAsync(string title, RenderFragment message, string? okText = null, Tone tone = Tone.Info,
        string? telemetryName = null, DialogOptions? options = null);
#pragma warning restore RS0026

    // The overloads differ in the check's parameters, so only a call that passes a bare null for it is ambiguous.
#pragma warning disable RS0026

    /// <summary>Asks for one line of text in a field named <paramref name="label"/>, starting from
    /// <paramref name="initial"/>, and returns the text, or null when it's canceled. Enter or the confirm button
    /// passes the text to <paramref name="validate"/>, when given; it returns a message to show under the field, which
    /// keeps the dialog open, or null or a blank message to accept the text. The buttons say the app's text for
    /// <see cref="TbStrings.DialogConfirm"/> and <see cref="TbStrings.DialogCancel"/>, "OK" and "Cancel" in English,
    /// unless
    /// <paramref name="confirmText"/> and <paramref name="cancelText"/> say otherwise. With a
    /// <paramref name="telemetryName"/>, it counts as <see cref="DialogOptions.TelemetryName"/> describes, in place of
    /// the options' own. <paramref name="options"/> work as for any dialog. Unless they say otherwise, it's small and
    /// a click outside it doesn't answer it.</summary>
    /// <exception cref="ArgumentException"><paramref name="title"/> or <paramref name="label"/> is blank.</exception>
    Task<string?> PromptAsync(string title, string label, string? initial = null,
        Func<string, string?>? validate = null, string? confirmText = null, string? cancelText = null,
        string? telemetryName = null, DialogOptions? options = null);

    /// <summary>Asks for one line of text with a check that takes time, such as asking a server whether a name is
    /// taken. Enter or the confirm button runs <paramref name="validateAsync"/>, and the confirm button is busy until
    /// it finishes. The token is canceled when the user edits the text or cancels the prompt meanwhile, and the check's
    /// answer is then ignored. Otherwise it works as the overload whose check answers at once does.</summary>
    /// <exception cref="ArgumentException"><paramref name="title"/> or <paramref name="label"/> is blank.</exception>
    Task<string?> PromptAsync(string title, string label, string? initial,
        Func<string, CancellationToken, Task<string?>> validateAsync, string? confirmText = null,
        string? cancelText = null, string? telemetryName = null, DialogOptions? options = null);
#pragma warning restore RS0026

    /// <summary>Cancels every open dialog, newest first, without asking them.</summary>
    Task CloseAllAsync();
}
