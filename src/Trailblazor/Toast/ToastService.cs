using System.Collections.Immutable;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;

namespace Trailblazor;

internal sealed class ToastService(IOptions<TrailblazorOptions> trailblazorOptions, IAnnouncer announcer,
    ITbLocalizer localizer, TimeProvider time, Telemetry telemetry, ILogger<ToastService>? logger = null,
    IJSRuntime? js = null, NavigationManager? navigation = null) : IToastService
{
    // An app can show toasts off the dispatcher, such as from a hub handler, while the hosts render them, so the list
    // is replaced rather than changed.
    private readonly Lock _lock = new();
    private ImmutableList<ToastReference> _toasts = [];
    private long _shownCount;

    public IReadOnlyList<ToastReference> Toasts => _toasts;

    internal HostCheck Hosts { get; } = new("A toast", time, logger, js, navigation);

    public ToastSettings Settings => trailblazorOptions.Value.Toasts;

    public bool StayOpen
    {
        get;
        set
        {
            lock (_lock)
            {
                if (field == value)
                {
                    return;
                }

                field = value;
                _toasts.ForEach(toast => toast.Restart(LifetimeOf(toast.Tone, toast.Options)));
            }

            Changed?.Invoke();
        }
    }

    // Raised when a toast opens, changes or closes, an action finishes, or StayOpen changes, so the hosts and the app
    // re-render.
    public event Action? Changed;

    // The toast actions that have finished running, which the hosts show as data-commits for tests to wait on. An
    // action runs after its toast has closed, and can outlast the toast's fade.
    internal int ActionsRun { get; private set; }

    internal void ActionRan()
    {
        ActionsRun++;
        Changed?.Invoke();
    }

    public ToastReference Show(string message, Tone tone = Tone.Neutral, ToastOptions? options = null)
    {
        options ??= new();
        ToastReference toast;
        bool added;
        lock (_lock)
        {
            var existing = options.Key is { } key ? _toasts.Find(open => open.Options.Key == key) : null;
            toast = existing
                ?? new ToastReference(this, ++_shownCount, message, tone, options, LifetimeOf(tone, options));
            added = existing is null;
            if (added)
            {
                _toasts = _toasts.Add(toast);
            }
        }

        if (!added)
        {
            Update(toast, message, tone, options);
            return toast;
        }

        Hosts.Shown();
        if (options.TelemetryName is { } name)
        {
            telemetry.ToastShown(name);
        }

        Announce(message, tone, options);
        Changed?.Invoke();
        return toast;
    }

    public void Update(ToastReference toast, string message, Tone tone, ToastOptions? options)
    {
        options ??= new();
        lock (_lock)
        {
            if (!_toasts.Contains(toast))
            {
                return;
            }

            toast.Set(message, tone, options, LifetimeOf(tone, options));
        }

        Announce(message, tone, options);
        Changed?.Invoke();
    }

    public void Close(ToastReference toast, ToastCloseReason reason)
    {
        bool removed;
        lock (_lock)
        {
            var before = _toasts;
            _toasts = _toasts.Remove(toast);
            removed = _toasts != before;
        }

        if (removed)
        {
            CountClose(toast, reason);
            toast.Finish(reason);
            Changed?.Invoke();
        }
    }

    public void DismissAll()
    {
        ImmutableList<ToastReference> closing;
        lock (_lock)
        {
            (closing, _toasts) = (_toasts, []);
        }

        if (closing.Count == 0)
        {
            return;
        }

        closing.ForEach(toast =>
        {
            CountClose(toast, ToastCloseReason.App);
            toast.Finish(ToastCloseReason.App);
        });
        Changed?.Invoke();
    }

    private void CountClose(ToastReference toast, ToastCloseReason reason)
    {
        if (toast.Options.TelemetryName is { } name)
        {
            telemetry.ToastClosed(name, reason switch
            {
                ToastCloseReason.TimedOut => "timed_out",
                ToastCloseReason.CloseButton => "closed_by_button",
                ToastCloseReason.Action => "action_taken",
                _ => "closed_by_app",
            });
        }
    }

    private TimeSpan? LifetimeOf(Tone tone, ToastOptions options) => options switch
    {
        _ when StayOpen => null,
        { StayOpen: true } => null,
        { Duration: { } duration } => duration,
        // An action mustn't time out before the user reaches it (WCAG 2.2.1).
        { Actions.Length: > 0 } => null,
        _ when tone is Tone.Danger => null,
        _ => Settings.Duration,
    };

    // The title comes first, as it shows, so "Upload failed. The file is too large." reads as one message. The names
    // of the actions follow, with the key that reaches them.
    private void Announce(string message, Tone tone, ToastOptions options)
    {
        var text = Sentences(options.Title?.Trim(), message);
        text = options.Actions switch
        {
            [var first, var second] => Sentences(text, string.Format(CultureInfo.CurrentCulture,
                localizer[TbStrings.ToastActionsAvailable], first.Text, second.Text)),
            [var only] => Sentences(text, string.Format(CultureInfo.CurrentCulture,
                localizer[TbStrings.ToastActionAvailable], only.Text)),
            _ => text,
        };

        if (tone is Tone.Danger or Tone.Warning)
        {
            announcer.Assertive(text);
        }
        else
        {
            announcer.Polite(text);
        }
    }

    private static string Sentences(string? first, string second) => string.IsNullOrEmpty(first) ? second
        : first[^1] is '.' or '!' or '?' ? $"{first} {second}" : $"{first}. {second}";
}
