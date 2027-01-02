using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Renders the toasts shown through the service. TbRoot puts one in the layout and each modal dialog has its own,
// because a modal makes everything outside it inert; only the topmost modal's host shows toasts. C#, so it can stay
// internal.
internal sealed class ToastHost : ComponentBase, IAsyncDisposable
{
    // As long as the CSS fade, --tb-motion-duration-normal; reduced motion makes the fade instant, not this wait.
    private static readonly TimeSpan LeaveTime = TimeSpan.FromMilliseconds(200);

    // Crossing the gap between two toasts leaves the toaster for a moment, which mustn't start the timers again.
    private static readonly TimeSpan ResumeDelay = TimeSpan.FromMilliseconds(150);

    // What the toaster shows, in order: the open toasts and the closed ones still fading out.
    private readonly List<ToastReference> _shown = [];
    private readonly Dictionary<ToastReference, ITimer> _leaving = [];
    private ElementReference _element;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<ToasterEvents>? _events;
    private bool _paused;
    private bool _hadToasts;
    private ITimer? _resuming;
    private bool _disposed;

    // The modal dialog this host sits in, or null for the one in TbRoot.
    [Parameter]
    public DialogReference? Dialog { get; set; }

    [Inject]
    private ToastService Toasts { get; set; } = default!;

    [Inject]
    private DialogService Dialogs { get; set; } = default!;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private TimeProvider Time { get; set; } = default!;

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    private bool IsActive => Dialogs.TopmostModal == Dialog;

    protected override void OnInitialized()
    {
        Toasts.Hosts.Attach();
        Toasts.Changed += OnChanged;
        Dialogs.Changed += OnChanged;
    }

    protected override void OnParametersSet() => Reconcile();

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // A manual popover sits in the top layer, above the page and any dialog opened before it.
        builder.OpenElement(0, "section");
        builder.AddAttribute(1, "popover", "manual");
        builder.AddAttribute(2, "aria-label", Localizer[TbStrings.ToastRegion]);
        builder.AddAttribute(3, "aria-keyshortcuts", "F8");
        builder.AddAttribute(4, "data-part", "toaster");
        builder.AddAttribute(5, "class", "tb-toaster");
        builder.AddAttribute(6, "data-commits", RendererInfo.IsInteractive ? Toasts.ActionsRun : null);
        // Marks the one host that shows toasts, for the testing helpers.
        builder.AddAttribute(8, "data-active", IsActive ? "" : null);
        builder.AddElementReferenceCapture(9, element => _element = element);
        // A list for each position in use, the top ones first, so Tab and screen readers go down the window.
        foreach (var list in _shown.GroupBy(PositionOf).OrderBy(list => list.Key))
        {
            builder.OpenElement(10, "ol");
            builder.SetKey(list.Key);
            builder.AddAttribute(11, "class",
                ClassNames.Join("tb-toaster__list", ClassNames.Modifier("tb-toaster__list", list.Key)));
            // In the order they were shown, newest first in the markup too with NewestFirst, so Tab and screen readers
            // meet the toasts in the order they show, even one an update moved here.
            foreach (var toast in Toasts.Settings.NewestFirst ? list.OrderByDescending(toast => toast.Order)
                : list.OrderBy(toast => toast.Order))
            {
                builder.OpenComponent<ToastFrame>(12);
                builder.SetKey(toast);
                builder.AddComponentParameter(13, nameof(ToastFrame.Toast), toast);
                builder.AddComponentParameter(14, nameof(ToastFrame.Leaving), _leaving.ContainsKey(toast));
                builder.AddComponentParameter(15, nameof(ToastFrame.Paused), _paused);
                builder.CloseComponent();
            }

            builder.CloseElement();
        }

        builder.CloseElement();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            if (firstRender)
            {
                var module = await Modules.ImportAsync("./_content/Trailblazor/toaster.js");
                if (_disposed)
                {
                    return;
                }

                _events = DotNetObjectReference.Create(new ToasterEvents(DispatchExceptionAsync, OnPauseAsync));
                var handle = await module.InvokeAsync<IJSObjectReference?>("attachToaster", _element, _events);
                if (handle is null)
                {
                    return;
                }

                if (_disposed)
                {
                    await handle.DisposeHandleAsync();
                    return;
                }

                _handle = handle;
            }

            // Every dialog renders the toaster, but its script has work only while a toast shows, and once more after
            // the last one goes.
            var hasToasts = _shown.Count > 0;
            if (_handle is not null && (hasToasts || _hadToasts))
            {
                _hadToasts = hasToasts;
                await _handle.InvokeVoidAsync("sync");
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the toaster went with it.
        }
    }

    private Task OnPauseAsync(bool paused) => InvokeAsync(() =>
    {
        _resuming?.Dispose();
        _resuming = null;
        if (paused)
        {
            _paused = true;
            StateHasChanged();
            return;
        }

        ITimer? resuming = null;
        resuming = _resuming = Time.CreateTimer(_ => InvokeAsync(() =>
        {
            // A pause that arrived while this was queued canceled it.
            if (_resuming == resuming)
            {
                _resuming = null;
                _paused = false;
                StateHasChanged();
            }
        }), null, ResumeDelay, Timeout.InfiniteTimeSpan);
    });

    private void OnChanged() => InvokeAsync(() =>
    {
        Reconcile();
        StateHasChanged();
    });

    // A closed toast fades out where it was. One still open that moves to a modal's toaster goes at once.
    private void Reconcile()
    {
        List<ToastReference> open = IsActive ? [.. Toasts.Toasts.GroupBy(PositionOf).SelectMany(Showing)] : [];
        foreach (var toast in _shown.Where(toast => !open.Contains(toast) && !_leaving.ContainsKey(toast)).ToList())
        {
            if (toast.IsOpen)
            {
                _shown.Remove(toast);
            }
            else
            {
                _leaving[toast] = Time.CreateTimer(_ => InvokeAsync(() => Remove(toast)), null, LeaveTime,
                    Timeout.InfiniteTimeSpan);
            }
        }

        _shown.AddRange(open.Except(_shown));
    }

    // The oldest toasts show, and later ones wait. An urgent one waits only for other urgent ones, and one already on
    // screen stays, even when an update makes it less urgent or a modal's toaster takes over from the page's.
    private List<ToastReference> Showing(IEnumerable<ToastReference> toasts)
    {
        var (showing, max) = (new List<ToastReference>(), Toasts.Settings.MaxVisible);
        foreach (var toast in toasts.OrderByDescending(toast => toast.HasShown))
        {
            if (toast.HasShown || showing.Count < max || toast.IsUrgent && showing.Count(other => other.IsUrgent) < max)
            {
                toast.HasShown = true;
                showing.Add(toast);
            }
        }

        return showing;
    }

    private ToastPosition PositionOf(ToastReference toast) => toast.Options.Position ?? Toasts.Settings.Position;

    private void Remove(ToastReference toast)
    {
        if (_leaving.Remove(toast, out var timer))
        {
            timer.Dispose();
            _shown.Remove(toast);
            StateHasChanged();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        _resuming?.Dispose();
        foreach (var timer in _leaving.Values)
        {
            timer.Dispose();
        }

        Toasts.Hosts.Detach();
        Toasts.Changed -= OnChanged;
        Dialogs.Changed -= OnChanged;
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _events?.Dispose();
    }
}
