using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>Records the dialogs a component opens, and answers its confirms, alerts and prompts when told to, for
/// bUnit. <c>AddTrailblazor()</c> registers it as the <see cref="IDialogService"/>; get it from <c>Services</c>.
/// Dialogs open as they otherwise would, so a rendered <see cref="TbRoot"/> shows them, and each stays open until the
/// test, the component or a click in it closes it, or, with a rendered <see cref="TbRoot"/>, the test navigates to
/// another page.</summary>
public sealed class FakeDialogService : IDialogService, IDisposable
{
    private readonly DialogService _dialogs;
    private readonly ITimer _answerTimer;
    private TimeoutException? _unanswered;
    private readonly Lock _lock = new();
    private ImmutableList<DialogReference> _opened = [];
    private ImmutableDictionary<Type, Func<DialogReference, Task>> _answers =
        ImmutableDictionary<Type, Func<DialogReference, Task>>.Empty;

    internal FakeDialogService(DialogService dialogs, TimeProvider time)
    {
        _dialogs = dialogs;
        _dialogs.Changed += RestartAnswerTimer;
        _answerTimer = time.CreateTimer(_ => FailOpenDialogs(), null, Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
    }

    /// <summary>Every dialog opened through <see cref="IDialogService"/>, oldest first, closed ones included; a
    /// <see cref="TbDialog"/> written in markup opens itself and isn't here. <c>Message</c>, from
    /// <see cref="DialogReferenceExtensions"/>, reads a confirm's or alert's message.</summary>
    public IReadOnlyList<DialogReference> Opened
    {
        get
        {
            RestartAnswerTimer();
            return _opened;
        }
    }

    /// <summary>How long a dialog may go unanswered: 10 seconds unless set, or no limit with
    /// <see cref="Timeout.InfiniteTimeSpan"/> or in a debugger. After that, the code that awaits the dialog throws a
    /// <see cref="TimeoutException"/> that names it, so a test that forgot to answer one fails instead of hanging.
    /// Disposing the test context throws it too, since bUnit doesn't pass on what a click's handler throws after an
    /// await. The time is real, whatever <see cref="TimeProvider"/> the test uses, and starts again whenever a dialog
    /// opens or closes, or the test uses a <c>Tb()</c> helper, reads <see cref="Opened"/> or calls a <c>Last</c> or
    /// <see cref="LastConfirm"/>.</summary>
    public TimeSpan AnswerTimeout
    {
        get;
        set
        {
            field = value;
            RestartAnswerTimer();
        }
    } = TimeSpan.FromSeconds(10);

    /// <summary>Answers each confirm, question and alert as it opens, so a click that awaits one finishes: true
    /// confirms, false cancels a confirm and denies a question from <c>AskAsync</c>, and null leaves it open, as when
    /// this isn't set. An alert closes on either answer. To cancel a question, call <c>CancelAsync</c> on the reference
    /// <see cref="LastConfirm"/> returns.</summary>
    public Func<DialogReference, bool?>? Answer { get; set; }

    /// <summary>Answers each prompt as it opens, so a click that awaits one finishes: the text it returns submits, as
    /// if typed and confirmed, and null cancels. A text the prompt's check refuses throws an
    /// <see cref="InvalidOperationException"/> that includes the check's message. Leave it unset to answer through
    /// the dialog, as a user would.</summary>
    public Func<DialogReference, string?>? AnswerPrompt { get; set; }

    /// <inheritdoc />
    public IReadOnlyList<DialogReference> OpenDialogs => _dialogs.OpenDialogs;

    /// <inheritdoc />
    public bool HasOpenDialogs => _dialogs.HasOpenDialogs;

    /// <summary>Closes each <typeparamref name="TDialog"/> with <paramref name="result"/> as it opens, so a click that
    /// awaits one finishes, as <see cref="Answer"/> does for confirms and alerts. A dialog with no result is a
    /// <c>TbDialogContent&lt;bool&gt;</c>, so <c>AnswerWith&lt;TDialog, bool&gt;(true)</c> confirms it, and with false
    /// <see cref="ShowAsync{TDialog}"/> returns false. A later answer for the same dialog type replaces this one.
    /// </summary>
    public void AnswerWith<TDialog, TResult>(TResult result) where TDialog : TbDialogContent<TResult> =>
        SetAnswer(typeof(TDialog), dialog => ((DialogReference<TResult>)dialog).CloseAsync(result));

    /// <summary>Cancels each <typeparamref name="TDialog"/> as it opens, as clicking Cancel would, so a click that
    /// awaits one finishes. A later answer for the same dialog type replaces this one.</summary>
    public void AnswerWithCancel<TDialog, TResult>() where TDialog : TbDialogContent<TResult> =>
        SetAnswer(typeof(TDialog), dialog => dialog.CancelAsync());

    /// <summary>Cancels each <typeparamref name="TDialog"/>, a dialog with no result, as it opens, as clicking Cancel
    /// would. A later answer for the same dialog type replaces this one.</summary>
    public void AnswerWithCancel<TDialog>() where TDialog : TbDialogContent<bool> => AnswerWithCancel<TDialog, bool>();

    /// <summary>Confirms each <typeparamref name="TDialog"/>, a dialog with no result, as it opens, as its
    /// <c>ConfirmAsync()</c> would, so <see cref="ShowAsync{TDialog}"/> returns true. A later answer for the same
    /// dialog type replaces this one.</summary>
    public void AnswerWithConfirm<TDialog>() where TDialog : TbDialogContent<bool> => AnswerWith<TDialog, bool>(true);

    /// <summary>The last <typeparamref name="TDialog"/> opened, to check its title and parameters and close it. A title
    /// from the content's <c>DefaultTitle</c> is there only once a rendered <see cref="TbRoot"/> shows the dialog.
    /// </summary>
    /// <exception cref="InvalidOperationException">No <typeparamref name="TDialog"/> was opened.</exception>
    public DialogReference<TResult> Last<TDialog, TResult>() where TDialog : TbDialogContent<TResult> =>
        Opened.OfType<DialogReference<TResult>>().LastOrDefault(dialog => dialog.ContentType == typeof(TDialog))
            ?? throw new InvalidOperationException($"No {typeof(TDialog).Name} was opened.");

    /// <summary>The last <typeparamref name="TDialog"/> opened, a dialog with no result, to check its title and
    /// parameters and close it: <see cref="ShowAsync{TDialog}"/> returns true after <c>ConfirmAsync()</c> or
    /// <c>CloseAsync(true)</c>, and false after <c>CancelAsync()</c> or <c>CloseAsync(false)</c>. A title from the
    /// content's <c>DefaultTitle</c> is there only once a rendered <see cref="TbRoot"/> shows the dialog.</summary>
    /// <exception cref="InvalidOperationException">No <typeparamref name="TDialog"/> was opened.</exception>
    public DialogReference<bool> Last<TDialog>() where TDialog : TbDialogContent<bool> => Last<TDialog, bool>();

    /// <summary>The last confirm, question or alert opened, to check its title and message and answer it:
    /// <c>ConfirmAsync()</c> or <c>CloseAsync(true)</c> says yes, and <c>CancelAsync()</c> or
    /// <c>CloseAsync(false)</c> says no, except that for a question from <c>AskAsync</c>, <c>CloseAsync(false)</c>
    /// denies it and <c>CancelAsync()</c> cancels it. An alert closes on any of them.</summary>
    /// <exception cref="InvalidOperationException">No confirm, question or alert was opened.</exception>
    public DialogReference<bool> LastConfirm() =>
        Opened.OfType<DialogReference<bool>>().LastOrDefault(dialog => dialog.ContentType == typeof(ConfirmDialog))
            ?? throw new InvalidOperationException("No confirm, question or alert was opened.");

    // The overloads differ in their type parameter count, so no call is ambiguous.
#pragma warning disable RS0026
    /// <inheritdoc />
    public DialogReference<TResult> Show<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog, TResult>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<TResult> => Record(_dialogs.Show<TDialog, TResult>(title, parameters, options));

    /// <inheritdoc />
    public Task<DialogResult<TResult>> ShowAsync<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog, TResult>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<TResult> => Show<TDialog, TResult>(title, parameters, options).Result;

    /// <inheritdoc />
    public DialogReference<bool> Show<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<bool> => Show<TDialog, bool>(title, parameters, options);

    /// <inheritdoc />
    public async Task<bool> ShowAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<bool> =>
        DialogService.IsYes(await Show<TDialog>(title, parameters, options).Result);
#pragma warning restore RS0026

    /// <inheritdoc />
    public DialogReference<TResult> ShowDynamic<TResult>(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type dialog, string? title = null,
        IReadOnlyDictionary<string, object?>? parameters = null, DialogOptions? options = null) =>
        Record(_dialogs.ShowDynamic<TResult>(dialog, title, parameters, options));

    /// <inheritdoc />
    public Task<DialogResult<TResult>> ShowDynamicAsync<TResult>(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type dialog, string? title = null,
        IReadOnlyDictionary<string, object?>? parameters = null, DialogOptions? options = null) =>
        ShowDynamic<TResult>(dialog, title, parameters, options).Result;

    // The overloads differ in the message's type, so no call is ambiguous.
#pragma warning disable RS0026
    /// <inheritdoc />
    public Task<bool> ConfirmAsync(string title, string message, string? confirmText = null,
        string? cancelText = null, Tone tone = Tone.Primary, string? telemetryName = null,
        DialogOptions? options = null) =>
        ConfirmCoreAsync(title, DialogService.Message(message), confirmText, cancelText, tone, telemetryName, options);

    /// <inheritdoc />
    public Task<bool> ConfirmAsync(string title, RenderFragment message, string? confirmText = null,
        string? cancelText = null, Tone tone = Tone.Primary, string? telemetryName = null,
        DialogOptions? options = null) =>
        ConfirmCoreAsync(title, DialogService.Message(message), confirmText, cancelText, tone, telemetryName, options);

    /// <inheritdoc />
    public Task<bool?> AskAsync(string title, string message, string confirmText, string denyText,
        string? cancelText = null, Tone tone = Tone.Primary, string? telemetryName = null,
        DialogOptions? options = null) =>
        AskCoreAsync(title, DialogService.Message(message), confirmText, denyText, cancelText, tone, telemetryName,
            options);

    /// <inheritdoc />
    public Task<bool?> AskAsync(string title, RenderFragment message, string confirmText, string denyText,
        string? cancelText = null, Tone tone = Tone.Primary, string? telemetryName = null,
        DialogOptions? options = null) =>
        AskCoreAsync(title, DialogService.Message(message), confirmText, denyText, cancelText, tone, telemetryName,
            options);

    /// <inheritdoc />
    public Task AlertAsync(string title, string message, string? okText = null, Tone tone = Tone.Info,
        string? telemetryName = null, DialogOptions? options = null) =>
        AlertCoreAsync(title, DialogService.Message(message), okText, tone, telemetryName, options);

    /// <inheritdoc />
    public Task AlertAsync(string title, RenderFragment message, string? okText = null, Tone tone = Tone.Info,
        string? telemetryName = null, DialogOptions? options = null) =>
        AlertCoreAsync(title, DialogService.Message(message), okText, tone, telemetryName, options);
#pragma warning restore RS0026

    // The overloads differ in the check's parameters, so only a call that passes a bare null for it is ambiguous.
#pragma warning disable RS0026
    /// <inheritdoc />
    public Task<string?> PromptAsync(string title, string label, string? initial = null,
        Func<string, string?>? validate = null, string? confirmText = null, string? cancelText = null,
        string? telemetryName = null, DialogOptions? options = null) =>
        PromptAsync(title, label, initial, DialogService.AtOnce(validate), confirmText, cancelText, telemetryName,
            options);

    /// <inheritdoc />
    public async Task<string?> PromptAsync(string title, string label, string? initial,
        Func<string, CancellationToken, Task<string?>> validateAsync, string? confirmText = null,
        string? cancelText = null, string? telemetryName = null, DialogOptions? options = null)
    {
        var dialog = Record(_dialogs.OpenPrompt(title, label, initial, validateAsync, confirmText, cancelText,
            telemetryName, options));
        if (AnswerPrompt is { } answer)
        {
            if (answer(dialog) is not { } text)
            {
                await dialog.CancelAsync();
            }
            else if (await validateAsync(text, CancellationToken.None) is { } refused
                && !string.IsNullOrWhiteSpace(refused))
            {
                throw new InvalidOperationException($"The prompt \"{title}\" refuses \"{text}\": {refused}");
            }
            else
            {
                await dialog.CloseAsync(text);
            }
        }

        return (await dialog.Result).Value;
    }
#pragma warning restore RS0026

    /// <inheritdoc />
    public Task CloseAllAsync() => _dialogs.CloseAllAsync();

    void IDisposable.Dispose()
    {
        _dialogs.Changed -= RestartAnswerTimer;
        _answerTimer.Dispose();
        if (_unanswered is not null)
        {
            throw _unanswered;
        }
    }

    internal void RestartAnswerTimer() => _answerTimer.Change(AnswerTimeout, Timeout.InfiniteTimeSpan);

    private void FailOpenDialogs()
    {
        if (Debugger.IsAttached)
        {
            return;
        }

        foreach (var dialog in _opened.Intersect(_dialogs.OpenDialogs))
        {
            var unanswered = new TimeoutException(Unanswered(dialog));
            if (dialog.Fail(unanswered))
            {
                _unanswered = unanswered;
            }
        }
    }

    private string Unanswered(DialogReference dialog)
    {
        var type = dialog.ContentType!.Name;
        var name = string.IsNullOrWhiteSpace(dialog.GivenTitle) ? type : $"\"{dialog.GivenTitle}\"";
        var answer = dialog.ContentType == typeof(ConfirmDialog)
            ? $"Set {nameof(FakeDialogService)}.{nameof(Answer)} before it opens, or find it with "
                + $"{nameof(LastConfirm)}() and close it."
            : dialog.ContentType == typeof(PromptDialog)
            ? $"Set {nameof(FakeDialogService)}.{nameof(AnswerPrompt)} before it opens."
            : $"Call {nameof(FakeDialogService)}.{nameof(AnswerWith)} for {type} before it opens, or find it with "
                + $"{nameof(Last)} and close it.";
        return $"The dialog {name} has waited {AnswerTimeout.TotalSeconds:0.###} seconds for the test to answer it. "
            + $"{answer} If the test needs longer, set {nameof(AnswerTimeout)}.";
    }

    // An app can open a dialog off the dispatcher, as the real service allows, while a test reads Opened.
    private DialogReference<TResult> Record<TResult>(DialogReference<TResult> dialog)
    {
        Func<DialogReference, Task>? answer = null;
        lock (_lock)
        {
            _opened = _opened.Add(dialog);
            if (dialog.ContentType is { } content)
            {
                _answers.TryGetValue(content, out answer);
            }
        }

        RestartAnswerTimer();
        // The dialog's result is set even if closing fails, so the caller awaiting it finishes either way; a close that
        // has already failed throws here, as one for a confirm does.
        if (answer?.Invoke(dialog) is { IsFaulted: true } failed)
        {
            failed.GetAwaiter().GetResult();
        }

        return dialog;
    }

    private void SetAnswer(Type dialog, Func<DialogReference, Task> answer)
    {
        lock (_lock)
        {
            _answers = _answers.SetItem(dialog, answer);
        }
    }

    // The confirms and alerts, whose message is text or content.
    private async Task<bool> ConfirmCoreAsync(string title, Dictionary<string, object?> message, string? confirmText,
        string? cancelText, Tone tone, string? telemetryName, DialogOptions? options)
    {
        var dialog = Record(
            _dialogs.OpenConfirm(title, message, confirmText, cancelText, tone, telemetryName, options));
        await AnswerAsync(dialog);
        return DialogService.IsYes(await dialog.Result);
    }

    private async Task<bool?> AskCoreAsync(string title, Dictionary<string, object?> message, string confirmText,
        string denyText, string? cancelText, Tone tone, string? telemetryName, DialogOptions? options)
    {
        var dialog = Record(_dialogs.OpenAsk(title, message, confirmText, denyText, cancelText, tone, telemetryName,
            options));
        if (Answer?.Invoke(dialog) is { } answer)
        {
            await dialog.CloseAsync(answer);
        }

        return DialogService.AnswerOf(await dialog.Result);
    }

    private async Task AlertCoreAsync(string title, Dictionary<string, object?> message, string? okText, Tone tone,
        string? telemetryName, DialogOptions? options)
    {
        var dialog = Record(_dialogs.OpenAlert(title, message, okText, tone, telemetryName, options));
        await AnswerAsync(dialog);
        await dialog.Result;
    }

    private Task AnswerAsync(DialogReference<bool> dialog) => Answer?.Invoke(dialog) switch
    {
        true => dialog.CloseAsync(true),
        false => dialog.CancelAsync(),
        null => Task.CompletedTask,
    };
}
