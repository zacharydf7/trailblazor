using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;

namespace Trailblazor;

internal sealed class DialogService(IOptions<TrailblazorOptions> trailblazorOptions, ITbLocalizer localizer,
    TimeProvider time, Telemetry telemetry, ElementIds ids, ILogger<DialogService>? logger = null,
    IJSRuntime? js = null, NavigationManager? navigation = null) : IDialogService
{
    // An app can open dialogs off the dispatcher, such as from a hub handler, while the host renders them, so the list
    // is replaced rather than changed.
    private readonly Lock _lock = new();
    // Follows a handler through its awaits, so a dialog it opens can be told from others.
    private static readonly AsyncLocal<object?> Handler = new();
    private ImmutableList<DialogReference> _open = [];
    private int _answered;

    public IReadOnlyList<DialogReference> OpenDialogs => _open;

    public bool HasOpenDialogs => _open.Any(dialog => !dialog.IsClosing);

    internal HostCheck Hosts { get; } = new("A dialog", time, logger, js, navigation);

    internal static object MarkHandler() => Handler.Value = new();

    internal bool HasDialogFrom(object handler) => _open.Any(dialog => dialog.Handler == handler);

    // A modal makes the rest of the page inert, so toasts and announcements go inside the topmost one.
    public DialogReference? TopmostModal => _open.LastOrDefault(dialog => dialog.IsBlocking && !dialog.IsClosing);

    // Raised when a dialog opens, closes, or starts or stops blocking the page, so the hosts re-render.
    public event Action? Changed;

    // The closed dialogs the app has answered, which the host renders for the testing helpers: one from the service
    // once its result is set, since its caller can't be watched, and a TbDialog once its OpenChanged has finished.
    internal int Answered => _answered;

    internal void CountAnswer()
    {
        Interlocked.Increment(ref _answered);
        Changed?.Invoke();
    }

    public DialogReference<TResult> Show<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog, TResult>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<TResult>
    {
        RequireTitle<TResult>(typeof(TDialog), title);
        var values = new DialogParameters<TDialog>();
        parameters?.Invoke(values);
        return Open<TResult>(title, typeof(TDialog), values.Values, options ?? new(), isAlert: false);
    }

    public Task<DialogResult<TResult>> ShowAsync<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog, TResult>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<TResult> => Show<TDialog, TResult>(title, parameters, options).Result;

    public DialogReference<bool> Show<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<bool> => Show<TDialog, bool>(title, parameters, options);

    public async Task<bool> ShowAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TDialog>(
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<bool> => IsYes(await Show<TDialog>(title, parameters, options).Result);

    public DialogReference<TResult> ShowDynamic<TResult>(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type dialog, string? title = null,
        IReadOnlyDictionary<string, object?>? parameters = null, DialogOptions? options = null)
    {
        if (dialog.IsAbstract || !typeof(TbDialogContent<TResult>).IsAssignableFrom(dialog))
        {
            throw new ArgumentException($"{dialog.Name} isn't a TbDialogContent<{typeof(TResult).Name}>.",
                nameof(dialog));
        }

        RequireTitle<TResult>(dialog, title);

        // Blazor matches parameter names without regard to case, and finds a wrong name or value only as it renders.
        foreach (var (name, value) in parameters ?? ImmutableDictionary<string, object?>.Empty)
        {
            var property = dialog.GetProperty(name,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (property?.IsDefined(typeof(ParameterAttribute)) != true)
            {
                throw new ArgumentException($"{dialog.Name} has no parameter named {name}.", nameof(parameters));
            }

            var type = property.PropertyType;
            var fits = value is null ? !type.IsValueType || Nullable.GetUnderlyingType(type) is not null
                : type.IsInstanceOfType(value);
            if (!fits)
            {
                throw new ArgumentException($"{dialog.Name}'s {property.Name} takes a {type.Name}.",
                    nameof(parameters));
            }
        }

        var values = parameters is null ? [] : new Dictionary<string, object?>(parameters);
        return Open<TResult>(title, dialog, values, options ?? new(), isAlert: false);
    }

    public Task<DialogResult<TResult>> ShowDynamicAsync<TResult>(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type dialog, string? title = null,
        IReadOnlyDictionary<string, object?>? parameters = null, DialogOptions? options = null) =>
        ShowDynamic<TResult>(dialog, title, parameters, options).Result;

    public async Task<bool> ConfirmAsync(string title, string message, string? confirmText = null,
        string? cancelText = null, Tone tone = Tone.Primary, string? telemetryName = null,
        DialogOptions? options = null) =>
        IsYes(await OpenConfirm(title, Message(message), confirmText, cancelText, tone, telemetryName, options).Result);

    public async Task<bool> ConfirmAsync(string title, RenderFragment message, string? confirmText = null,
        string? cancelText = null, Tone tone = Tone.Primary, string? telemetryName = null,
        DialogOptions? options = null) =>
        IsYes(await OpenConfirm(title, Message(message), confirmText, cancelText, tone, telemetryName, options).Result);

    public async Task<bool?> AskAsync(string title, string message, string confirmText, string denyText,
        string? cancelText = null, Tone tone = Tone.Primary, string? telemetryName = null,
        DialogOptions? options = null) =>
        AnswerOf(await OpenAsk(title, Message(message), confirmText, denyText, cancelText, tone, telemetryName,
            options).Result);

    public async Task<bool?> AskAsync(string title, RenderFragment message, string confirmText, string denyText,
        string? cancelText = null, Tone tone = Tone.Primary, string? telemetryName = null,
        DialogOptions? options = null) =>
        AnswerOf(await OpenAsk(title, Message(message), confirmText, denyText, cancelText, tone, telemetryName,
            options).Result);

    // A three-way question: yes closes with true, no with false, and cancel leaves no answer.
    internal static bool? AnswerOf(DialogResult<bool> answer) => answer.Confirmed ? answer.Value : null;

    // A confirm, or a dialog with no result, closed with false says no, as one that is canceled does.
    internal static bool IsYes(DialogResult<bool> answer) => answer.Confirmed && answer.Value;

    public async Task AlertAsync(string title, string message, string? okText = null, Tone tone = Tone.Info,
        string? telemetryName = null, DialogOptions? options = null) =>
        await OpenAlert(title, Message(message), okText, tone, telemetryName, options).Result;

    public async Task AlertAsync(string title, RenderFragment message, string? okText = null, Tone tone = Tone.Info,
        string? telemetryName = null, DialogOptions? options = null) =>
        await OpenAlert(title, Message(message), okText, tone, telemetryName, options).Result;

    // A message box's message goes to its dialog as text or as content.
    internal static Dictionary<string, object?> Message(string message) =>
        new() { [nameof(ConfirmDialog.Message)] = message };

    internal static Dictionary<string, object?> Message(RenderFragment message) =>
        new() { [nameof(ConfirmDialog.Content)] = message };

    public Task<string?> PromptAsync(string title, string label, string? initial = null,
        Func<string, string?>? validate = null, string? confirmText = null, string? cancelText = null,
        string? telemetryName = null, DialogOptions? options = null) =>
        PromptAsync(title, label, initial, AtOnce(validate), confirmText, cancelText, telemetryName, options);

    public async Task<string?> PromptAsync(string title, string label, string? initial,
        Func<string, CancellationToken, Task<string?>> validateAsync, string? confirmText = null,
        string? cancelText = null, string? telemetryName = null, DialogOptions? options = null) =>
        (await OpenPrompt(title, label, initial, validateAsync, confirmText, cancelText, telemetryName, options)
            .Result).Value;

    // Wraps a check that answers at once as one that returns a task.
    internal static Func<string, CancellationToken, Task<string?>> AtOnce(Func<string, string?>? validate) =>
        (text, _) => Task.FromResult(validate?.Invoke(text));

    internal DialogReference<string> OpenPrompt(string title, string label, string? initial,
        Func<string, CancellationToken, Task<string?>> validate, string? confirmText, string? cancelText,
        string? telemetryName, DialogOptions? options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        var parameters = new Dictionary<string, object?>
        {
            [nameof(PromptDialog.Label)] = label,
            [nameof(PromptDialog.Initial)] = initial,
            [nameof(PromptDialog.Validate)] = validate,
            [nameof(PromptDialog.ConfirmText)] = confirmText ?? localizer[TbStrings.DialogConfirm],
            [nameof(PromptDialog.CancelText)] = cancelText ?? localizer[TbStrings.DialogCancel],
        };
        return Open<string>(title, typeof(PromptDialog), parameters, AnswerOptions(options, telemetryName),
            isAlert: false);
    }

    // The dialogs behind ConfirmAsync, AskAsync and AlertAsync, which FakeDialogService records and answers.
    internal DialogReference<bool> OpenConfirm(string title, Dictionary<string, object?> message, string? confirmText,
        string? cancelText, Tone tone, string? telemetryName, DialogOptions? options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        var parameters = new Dictionary<string, object?>(message)
        {
            [nameof(ConfirmDialog.ConfirmText)] = confirmText ?? localizer[TbStrings.DialogConfirm],
            [nameof(ConfirmDialog.CancelText)] = cancelText ?? localizer[TbStrings.DialogCancel],
            [nameof(ConfirmDialog.Tone)] = tone,
        };
        return Open<bool>(title, typeof(ConfirmDialog), parameters, MessageBoxOptions(options, telemetryName),
            isAlert: true);
    }

    internal DialogReference<bool> OpenAsk(string title, Dictionary<string, object?> message, string confirmText,
        string denyText, string? cancelText, Tone tone, string? telemetryName, DialogOptions? options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(confirmText);
        ArgumentException.ThrowIfNullOrWhiteSpace(denyText);
        message[nameof(ConfirmDialog.DenyText)] = denyText;
        return OpenConfirm(title, message, confirmText, cancelText, tone, telemetryName, options);
    }

    internal DialogReference<bool> OpenAlert(string title, Dictionary<string, object?> message, string? okText,
        Tone tone, string? telemetryName, DialogOptions? options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        var parameters = new Dictionary<string, object?>(message)
        {
            [nameof(ConfirmDialog.ConfirmText)] = okText ?? localizer[TbStrings.DialogConfirm],
            [nameof(ConfirmDialog.Tone)] = tone,
            [nameof(ConfirmDialog.ShowIcon)] = true,
        };
        return Open<bool>(title, typeof(ConfirmDialog), parameters, MessageBoxOptions(options, telemetryName),
            isAlert: true);
    }

    // Small, and a click that misses the dialog shouldn't answer it, unless the options say otherwise.
    private static DialogOptions AnswerOptions(DialogOptions? options, string? telemetryName) =>
        (options ?? new()) with
        {
            Size = options?.Size ?? DialogSize.Small,
            DismissOnBackdrop = options?.DismissOnBackdrop ?? false,
            TelemetryName = telemetryName ?? options?.TelemetryName,
        };

    // An alert dialog's buttons are its answers, so a message box has no header close button unless the options ask.
    private static DialogOptions MessageBoxOptions(DialogOptions? options, string? telemetryName) =>
        AnswerOptions(options, telemetryName) with { CloseButton = options?.CloseButton ?? false };

    public async Task CloseAllAsync()
    {
        foreach (var dialog in Enumerable.Reverse(_open))
        {
            await dialog.CancelAsync();
        }
    }

    // Skips TbDialogs in markup (no ContentType): they leave with their page or stay with their layout.
    internal async Task CloseForNavigationAsync(string location)
    {
        foreach (var dialog in Enumerable.Reverse(_open).Where(dialog => dialog.ContentType is not null
            && dialog.Options.CloseOnNavigation == true && LeftItsPage(dialog, location)))
        {
            await dialog.CancelAsync();
        }
    }

    // The new page renders, and may open a dialog of its own, before the host hears of the navigation.
    private static bool LeftItsPage(DialogReference dialog, string location) => dialog.OpenedOn is { } openedOn
        && !string.Equals(TbNavLink.PathOf(openedOn), TbNavLink.PathOf(location), StringComparison.OrdinalIgnoreCase);

    // A TbDialog in markup renders its own frame where it is, so the host leaves it out.
    internal DialogReference<bool> OpenInPlace(string title, DialogOptions options) =>
        Open<bool>(title, null, new Dictionary<string, object?>(), options, isAlert: false);

    private DialogOptions Settled(DialogOptions options)
    {
        var settings = trailblazorOptions.Value.Dialogs;
        // The app's width and height would override a size the options chose, so they apply only when the options set
        // no size or width, which keeps them off message boxes and drawers.
        var sized = options.Size is not null || options.Width is not null;
        return options with
        {
            DismissOnEscape = options.DismissOnEscape ?? settings.DismissOnEscape,
            DismissOnBackdrop = options.DismissOnBackdrop ?? settings.DismissOnBackdrop,
            CloseOnNavigation = options.CloseOnNavigation ?? settings.CloseOnNavigation,
            TopLayer = options.TopLayer ?? settings.TopLayer,
            Size = options.Size ?? settings.Size,
            Width = sized ? options.Width : settings.Width,
            Height = options.Height ?? (sized ? null : settings.Height),
            CloseButton = options.CloseButton ?? settings.CloseButton,
        };
    }

    // Read before the content exists, so a dialog opened without a title fails at once rather than opening unnamed.
    private static void RequireTitle<TResult>(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicProperties)] Type dialog, string? title)
    {
        var defaultTitle = dialog.GetProperty(TbDialogContent<TResult>.DefaultTitleName,
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (string.IsNullOrWhiteSpace(title) && defaultTitle?.DeclaringType == typeof(TbDialogContent<TResult>))
        {
            throw new ArgumentException($"Give {dialog.Name} a title, or override its DefaultTitle.", nameof(title));
        }
    }

    // Until the page is interactive, a TbDialog with an id renders closed for the browser to open; the service doesn't
    // track it, since only an interactive page can close what the service opens.
    internal DialogReference<bool> Closed(string title, DialogOptions options) =>
        new(title, Settled(options), null, new Dictionary<string, object?>(), isAlert: false, CloseAsync) { Ids = ids };

    private DialogReference<TResult> Open<TResult>(
        string? title, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type? component,
        IReadOnlyDictionary<string, object?> parameters, DialogOptions options, bool isAlert)
    {
        var dialog = new DialogReference<TResult>(title, Settled(options), component, parameters, isAlert, CloseAsync)
        {
            Ids = ids,
            OpenedAt = time.GetTimestamp(),
            OpenedOn = navigation?.Uri,
            Handler = Handler.Value,
        };
        dialog.BlockingChanged += () => Changed?.Invoke();
        lock (_lock)
        {
            _open = _open.Add(dialog);
        }

        // A TbDialog in markup renders itself, so only the dialogs the host renders need one.
        if (component is not null)
        {
            Hosts.Shown();
        }

        if (options.TelemetryName is { } name)
        {
            telemetry.ControlShown(name, ComponentOf(dialog));
        }

        Changed?.Invoke();
        return dialog;
    }

    // A dialog is named by its label, and its component by its content's type, never by its title.
    private void CountClose(DialogReference dialog, bool confirmed, object? value)
    {
        if (dialog.Options.TelemetryName is not { } name)
        {
            return;
        }

        // A question's deny button closes it confirmed with false, so a dashboard can tell it from yes.
        var denied = value is false && dialog.Parameters.ContainsKey(nameof(ConfirmDialog.DenyText));
        var outcome = denied ? "denied" : confirmed ? "confirmed" : dialog.DismissedBy switch
        {
            DialogDismissReason.Escape => "closed_by_escape",
            DialogDismissReason.Backdrop => "closed_by_backdrop",
            DialogDismissReason.CloseButton => "closed_by_button",
            _ => "canceled",
        };
        telemetry.DialogClosed(name, ComponentOf(dialog), outcome, time.GetElapsedTime(dialog.OpenedAt));
    }

    internal static Type ComponentOf(DialogReference dialog) => dialog.ContentType ?? typeof(TbDialog);

    private async Task CloseAsync(DialogReference dialog, bool confirmed, object? value)
    {
        lock (_lock)
        {
            if (!_open.Contains(dialog) || dialog.IsClosing)
            {
                return;
            }

            dialog.IsClosing = true;
        }

        // The page takes input while the dialog fades out, so its toasts and announcements go back to the page now.
        Changed?.Invoke();
        try
        {
            if (dialog.CloseInBrowserAsync is { } closeInBrowser)
            {
                await closeInBrowser();
            }
        }
        finally
        {
            lock (_lock)
            {
                _open = _open.Remove(dialog);
            }

            Changed?.Invoke();
            CountClose(dialog, confirmed, value);
            dialog.Complete(confirmed, value);
            if (dialog.ContentType is not null)
            {
                CountAnswer();
            }
        }
    }
}
