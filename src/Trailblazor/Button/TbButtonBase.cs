using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Trailblazor;

/// <summary>What <see cref="TbButton"/> and <see cref="TbIconButton"/> share.</summary>
public abstract partial class TbButtonBase : TbComponentBase, IDisposable
{
    private ElementReference _element;
    // How many clicks the button has finished handling; the Playwright driver waits for it to change.
    private int _clicks;
    private ControlTelemetry? _telemetry;
    private bool _hearsForms;
    private bool _givenVariant;
    private bool _givenTone;
    private bool _givenSize;
    // Whether a click's OnClick task is still running, whether its spinner shows, and since when.
    private bool _running;
    // Cancels later clicks' own actions while one runs; see BlockLaterClicksAsync.
    private bool _blocking;
    private bool _busyShown;
    private DateTimeOffset _busyShownAt;
    private ITimer? _busyTimer;
    // What marks the dialogs the running OnClick opens, and whether one is open.
    private DialogService? _dialogs;
    private object? _handler;
    private bool _behindDialog;
    // When the running cooldown ends, its announcement, and the timer for its next second.
    private DateTimeOffset? _coolingUntil;
    private AnnouncementHandle? _coolingSpoken;
    private ITimer? _cooldownTimer;
    private DateTimeOffset? _availableTime;
    private string CooldownId => field ??= $"tb-button-cooldown-{ElementIds.For(Services).Next()}";
    private string ReasonId => field ??= $"tb-button-reason-{ElementIds.For(Services).Next()}";

    /// <summary>How strongly the button is drawn.</summary>
    [Parameter]
    public Variant Variant { get; set; }

    /// <summary>The button's meaning, which sets its color.</summary>
    [Parameter]
    public Tone Tone { get; set; }

    /// <summary>The button's size. Defaults to <see cref="Trailblazor.Size.Medium"/>.</summary>
    [Parameter]
    public Size Size { get; set; } = Size.Medium;

    /// <summary>Turns the button off: it can't be clicked, and unless <see cref="FocusableWhenDisabled"/> is set it
    /// can't be focused either.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Keeps a disabled button in the tab order, marked <c>aria-disabled</c>, so it can still show a tooltip,
    /// and a keyboard user can still find it and learn why it is off.</summary>
    [Parameter]
    public bool FocusableWhenDisabled { get; set; }

    /// <summary>Why the button is off, shown in a tooltip on hover, keyboard focus and a press, and read as its
    /// description. It applies only while the button is off, so it can stay set when the button turns on. While it
    /// applies, the button stays a tab stop, as with <see cref="FocusableWhenDisabled"/>, and a press only shows the
    /// reason.</summary>
    [Parameter]
    public string? DisabledReason { get; set; }

    /// <summary>Shows a busy spinner and ignores clicks, but keeps the button focusable so focus isn't lost while
    /// the work runs. A submit button shows the same while the <see cref="TbForm"/> it submits handles a submit: the
    /// one its <c>form</c> attribute names, or else the one around it, unless the form's <c>ShowSubmitting</c> is
    /// off. On a <see cref="TbButton"/> without a start icon the spinner covers the label, so a label the app changes
    /// to "Saving" doesn't show; set <see cref="TbButton.LoadingLabel"/> instead.</summary>
    [Parameter]
    public bool Loading { get; set; }

    /// <summary>The address the button goes to, which makes it a link drawn as a button.</summary>
    [Parameter]
    public string? Href { get; set; }

    /// <summary>With an <see cref="Href"/>, opens the address in a new tab, and tells screen reader users that it does.
    /// </summary>
    [Parameter]
    public bool NewTab { get; set; }

    /// <summary>What screen readers hear after the name of a button that opens a new tab. Defaults to the app's text for
    /// <see cref="TbStrings.NewTabHint"/>, "opens in a new tab" in English.</summary>
    [Parameter]
    public string? NewTabHint { get; set; }

    /// <summary>When <see cref="Href"/> is set, loads the address as a whole new page rather than letting Blazor swap in
    /// its content, as <see cref="TbLink.ForceLoad"/> does. Use it for a page outside the app or one that must start
    /// afresh, such as signing in or out. The new page starts loading as the button is clicked, so on an interactive
    /// page its <see cref="OnClick"/> and its use under <see cref="TelemetryName"/> may not finish before the old page
    /// goes away. A busy button doesn't load the page.</summary>
    [Parameter]
    public bool ForceLoad { get; set; }

    /// <summary>Whether a toggle button is on. Bind it with <c>@bind-Pressed</c> to make the button a toggle, which
    /// screen readers announce as pressed or not. A button with an <see cref="Href"/> can't be a toggle.</summary>
    [Parameter]
    public bool Pressed { get; set; }

    /// <summary>Raised when the user turns a toggle button on or off.</summary>
    [Parameter]
    public EventCallback<bool> PressedChanged { get; set; }

    /// <summary>Shows a toggle button as partly on, like Bold over text that is only partly bold. Screen readers
    /// announce it as mixed. A press turns it on and raises <see cref="PressedChanged"/> with true; the app then sets
    /// this again from what the button now acts on.</summary>
    [Parameter]
    public bool Mixed { get; set; }

    /// <summary>How a toggle button shows that it's pressed. <see cref="Trailblazor.PressedLook.Quiet"/> suits a
    /// <see cref="Trailblazor.Variant.Text"/> toggle among other content, such as on a tree row.</summary>
    [Parameter]
    public PressedLook PressedLook { get; set; }

    /// <summary>What the button does inside a form. Defaults to <see cref="ButtonType.Button"/>. A submit or reset
    /// button turns off with the <see cref="TbForm"/> its <c>form</c> attribute names, wherever the button is, or else
    /// with the form around it, and a submit button shows busy while that form submits.</summary>
    [Parameter]
    public ButtonType Type { get; set; } = ButtonType.Button;

    /// <summary>Raised when the button is clicked, unless it is disabled or loading, its last click is still running,
    /// or it is a submit button whose form is handling a submit. Await the work in it, so the button stays busy until
    /// the work is done.</summary>
    [Parameter]
    public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>Whether the button counts as busy while the task its <see cref="OnClick"/> returned is still running:
    /// it ignores clicks, stays focusable, and after a moment shows its spinner, as with <see cref="Loading"/>. While a
    /// dialog that <see cref="OnClick"/> opened with <see cref="IDialogService"/> is open, no spinner shows. Toggle
    /// buttons and links are never busy this way. On a <see cref="TbButton"/>, <see cref="TbButton.LoadingLabel"/> sets
    /// what it says while it's busy. Defaults to the app's <see cref="ButtonSettings.BusyWhileRunning"/>, which
    /// defaults to true.</summary>
    [Parameter]
    public bool? BusyWhileRunning { get; set; }

    // A TbButton's Cooldown, AvailableAt and words; the other buttons have no text to show the seconds after.
    private protected virtual TimeSpan? CooldownLength => null;

    private protected virtual DateTimeOffset? AvailableTime => null;

    private protected virtual string CooldownWords(int seconds) => "";

    /// <summary>A label this button's use is counted under, such as <c>"export-csv"</c>, so the app can count how often
    /// people see it and use it through the <c>Trailblazor</c> meter. Controls that share a label count together; a
    /// control without one isn't counted. It names what the button does, never the user, and must never hold a
    /// credential.
    /// </summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [CascadingParameter]
    private TbButtonGroup? Group { get; set; }

    [CascadingParameter(Name = TbForm.DisabledCascade)]
    private bool FormDisabled { get; set; }

    [CascadingParameter(Name = TbForm.SubmittingCascade)]
    private FormSubmitting FormSubmitting { get; set; }

    [Inject]
    private protected IServiceProvider Services { get; set; } = default!;

    private protected Variant ShownVariant => TbButtonGroup.Choose(_givenVariant, Variant, Group?.Variant);

    private protected Tone ShownTone => TbButtonGroup.Choose(_givenTone, Tone, Group?.Tone);

    private protected Size ShownSize => TbButtonGroup.Choose(_givenSize, Size, Group?.Size);

    private bool Off => Disabled || Group?.Disabled == true
        || (OwnForm(FormDisabled, form => form.Disabled) && Type is ButtonType.Submit or ButtonType.Reset);

    private FormSubmitting Submitting => Type is ButtonType.Submit ? OwnForm(FormSubmitting, form => form.Submitting)
        : FormSubmitting.No;

    private protected bool Busy => Loading || _busyShown || Submitting is FormSubmitting.Busy;

    // Ignores clicks without showing busy: before a click's spinner shows, or behind a dialog.
    private bool RunsQuietly => !Busy && (_running || Submitting is FormSubmitting.BehindDialog);

    private bool Ignores => Busy || RunsQuietly;

    private bool Cooling => _coolingUntil is not null;

    // The browser times a click by data-clicks, which only an interactive button shows, and a click on a button that's
    // off or cooling down runs no handler.
    private string? TimedName => !RendererInfo.IsInteractive || Off || Cooling ? null : Telemetry.Timed(TelemetryName);

    // A timer can fire a few milliseconds early, which mustn't round a second up to the one before.
    private static readonly TimeSpan TickLeeway = TimeSpan.FromMilliseconds(50);

    private static readonly TimeSpan LongestWait = TimeSpan.FromDays(1);

    // The whole seconds left of the cooldown, counting a part second as one.
    private protected int? CooldownLeft => _coolingUntil is { } until
        ? Math.Max(1, (int)Math.Ceiling((until - Time.GetUtcNow() - TickLeeway).TotalSeconds))
        : null;

    private string? DescribedBy => ClassNames.Joined([Theirs("aria-describedby") as string,
        Cooling ? CooldownId : null, ShowsReason ? ReasonId : null], " ");

    // The reason shows while the button is off, and keeps the button a tab stop so the reason can be reached.
    private protected bool ShowsReason => Off && !string.IsNullOrWhiteSpace(DisabledReason);

    private bool KeepsFocus => FocusableWhenDisabled || ShowsReason;

    [CascadingParameter]
    private ReasonTooltip? OuterReasonTooltip { get; set; }

    // The button's own tooltip shows the reason, unless a tooltip around it already does.
    private protected bool TipsReason => ShowsReason && OuterReasonTooltip is null;

    // The name the reason's tooltip shows above the reason, for a button whose name shows only in a tooltip.
    private protected virtual string? TipName => null;

    // A button can render without AddTrailblazor, so its reason's tooltip then falls back to the default delays.
    private TooltipSettings Tooltips => Services.GetService<IOptions<TrailblazorOptions>>()?.Value.Tooltips ?? new();

    private static string Milliseconds(TimeSpan delay) =>
        delay.TotalMilliseconds.ToString(CultureInfo.InvariantCulture);

    private TrailblazorOptions Options => Services.GetRequiredService<IOptions<TrailblazorOptions>>().Value;

    private TimeProvider Time => Services.GetService<TimeProvider>() ?? TimeProvider.System;

    private bool RunsBusy => !Toggles && Href is null && (BusyWhileRunning ?? Options.Buttons.BusyWhileRunning);

    private string? FormId => Theirs("form") as string;

    private FormRegistry? Registry => field ??= Services.GetService<FormRegistry>();

    private T OwnForm<T>(T around, Func<TbForm, T> named) where T : struct =>
        FormId is not { } id ? around : Registry?.Find(id) is { } form ? named(form) : default;

    private ControlTelemetry Telemetry => _telemetry ??= new(Services, GetType());

    private string TypeAttribute => Type.ToString().ToLowerInvariant();

    private bool Toggles => PressedChanged.HasDelegate;

    // What made the last press, for a component that counts its own toggle, since PressedChanged can't say.
    internal string? PressedBy { get; private set; }

    private bool CancelsClicks => Inert || _blocking || Submitting is FormSubmitting.BehindDialog;

    // Still focusable, but nothing happens when it is pressed.
    private bool Inert => Busy || Cooling || (Off && KeepsFocus);

    private int? Clicks => RendererInfo.IsInteractive ? _clicks : null;

    private protected bool IsStatic => AssignedRenderMode is null && !RendererInfo.IsInteractive;

    private string? StaticMark => IsStatic ? "" : null;

    private string RootClass(string? extra) => ClassNames.Join("tb-button",
        ClassNames.Modifier("tb-button", ShownVariant), ClassNames.Modifier("tb-button", ShownTone),
        ClassNames.Modifier("tb-button", ShownSize), PressedLook == PressedLook.Quiet ? "tb-button--quiet" : null,
        TipsReason ? "tb-button--reason" : null, extra, Class);

    // An aria-label takes the place of the button's text, hidden text included, so the new-tab hint goes in it too.
    private protected string WithNewTabHint(string label) =>
        label + NewTabLink.HintText(NewTab && Href is not null, NewTabHint, Services);

    private object? Theirs(string attribute) => AdditionalAttributes?.GetValueOrDefault(attribute);

    /// <summary>Moves focus to the button.</summary>
    /// <param name="preventScroll">Whether to keep the page from scrolling the button into view.</param>
    public ValueTask FocusAsync(bool preventScroll = false) => _element.FocusAsync(preventScroll);

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        // A group fills in only the settings the button wasn't given.
        _givenVariant = parameters.TryGetValue<Variant>(nameof(Variant), out _);
        _givenTone = parameters.TryGetValue<Tone>(nameof(Tone), out _);
        _givenSize = parameters.TryGetValue<Size>(nameof(Size), out _);
        return base.SetParametersAsync(parameters);
    }

    /// <inheritdoc />
    protected override void OnInitialized() => FollowAvailableTime(announce: false);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        FollowAvailableTime(announce: true);
        // Only a button that names a form hears the forms change, so a page of plain buttons costs nothing.
        if ((FormId is not null) != _hearsForms && Registry is { } registry)
        {
            _hearsForms = !_hearsForms;
            if (_hearsForms)
            {
                registry.Changed += OnFormChanged;
            }
            else
            {
                registry.Changed -= OnFormChanged;
            }
        }

        if (Href is not null && Toggles)
        {
            throw new InvalidOperationException("A button with an Href is a link, which can't be a toggle.");
        }
    }

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender) => Telemetry.Rendered(TelemetryName);

    /// <inheritdoc />
    public void Dispose()
    {
        StopBusyTimer();
        _cooldownTimer?.Dispose();
        _dialogs?.Changed -= OnDialogsChanged;
        if (_hearsForms)
        {
            Registry!.Changed -= OnFormChanged;
        }
    }

    private void OnFormChanged(string id)
    {
        if (id == FormId)
        {
            _ = InvokeAsync(StateHasChanged);
        }
    }

    private async Task OnClickAsync(MouseEventArgs args)
    {
        try
        {
            await HandleClickAsync(args);
        }
        finally
        {
            _clicks++;
            StateHasChanged();
        }
    }

    private async Task HandleClickAsync(MouseEventArgs args)
    {
        if (Off || Cooling)
        {
            if (ShowsReason)
            {
                // How often people press a button that's off is worth knowing.
                Telemetry.Clicked(TelemetryName, args, "press_off");
            }

            return;
        }

        if (Ignores)
        {
            // Many of these point to a slow handler.
            Telemetry.Clicked(TelemetryName, args, "ignore_busy");
            return;
        }

        Telemetry.Clicked(TelemetryName, args);

        if (Toggles)
        {
            PressedBy = ControlTelemetry.InputOf(args);
            Pressed = Mixed || !Pressed;
            await PressedChanged.InvokeAsync(Pressed);
        }

        if (!RunsBusy)
        {
            await Telemetry.InvokeAsync(TelemetryName, "click", OnClick, args);
            CoolDown();
            return;
        }

        _running = true;
        _handler = DialogService.MarkHandler();
        // A button works without AddTrailblazor.
        _dialogs ??= Services.GetService<DialogService>();
        _dialogs?.Changed += OnDialogsChanged;
        _ = BlockLaterClicksAsync();
        SetBusyTimer(ShowBusy, Options.Busy.ShowDelay);
        try
        {
            await Telemetry.InvokeAsync(TelemetryName, "click", OnClick, args);
            CoolDown();
        }
        finally
        {
            _running = false;
            _blocking = false;
            _dialogs?.Changed -= OnDialogsChanged;
            _handler = null;
            _behindDialog = false;
            var left = _busyShownAt + Options.Busy.Minimum - Time.GetUtcNow();
            if (_busyShown && left > TimeSpan.Zero && !Cooling)
            {
                SetBusyTimer(HideBusy, left);
            }
            else
            {
                StopBusyTimer();
                _busyShown = false;
            }
        }
    }

    private void OnDialogsChanged() => _ = InvokeAsync(() =>
    {
        var behind = _handler is not null && _dialogs!.HasDialogFrom(_handler);
        if (behind == _behindDialog)
        {
            return;
        }

        _behindDialog = behind;
        _busyShown = false;
        StopBusyTimer();
        if (!behind)
        {
            SetBusyTimer(ShowBusy, Options.Busy.ShowDelay);
        }

        StateHasChanged();
    });

    // This click's own action, such as submitting the form, runs once its handler returns, and in WebAssembly a render
    // inside the click would come first; so later clicks are cancelled from the next task on, not from this one.
    private async Task BlockLaterClicksAsync()
    {
        await Task.Yield();
        if (_running)
        {
            _blocking = true;
            StateHasChanged();
        }
    }

    private void StopBusyTimer()
    {
        _busyTimer?.Dispose();
        _busyTimer = null;
    }

    private void SetBusyTimer(Action then, TimeSpan after)
    {
        _busyTimer?.Dispose();
        ITimer? timer = null;
        // A callback that runs after its timer was disposed or replaced does nothing, so it queues no late work.
        timer = Time.CreateTimer(_ =>
        {
            if (_busyTimer == timer)
            {
                _ = InvokeAsync(() =>
                {
                    if (_busyTimer == timer)
                    {
                        then();
                        StateHasChanged();
                    }
                });
            }
        }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        // Started only once it's the current timer, so a callback that fires at once still runs.
        _busyTimer = timer;
        timer.Change(after, Timeout.InfiniteTimeSpan);
    }

    private void ShowBusy()
    {
        if (_running)
        {
            (_busyShown, _busyShownAt) = (true, Time.GetUtcNow());
        }
    }

    private void HideBusy() => _busyShown = false;

    private bool NeverCools => Toggles || Href is not null;

    private void CoolDown()
    {
        var now = Time.GetUtcNow();
        // While it lies ahead, the app's AvailableAt decides.
        if (CooldownLength is { } length && length > TimeSpan.Zero && !NeverCools && !(AvailableTime > now))
        {
            CoolDownUntil(now + length, announce: true);
        }
    }

    private void FollowAvailableTime(bool announce)
    {
        // A static page can't count down, so its button would stay off.
        if (AvailableTime == _availableTime || NeverCools || StaticMark is not null)
        {
            return;
        }

        var now = Time.GetUtcNow();
        var ahead = _availableTime > now;
        _availableTime = AvailableTime;
        if (_availableTime is { } until && until > now)
        {
            CoolDownUntil(until, announce);
        }
        else if (ahead)
        {
            _coolingUntil = null;
        }
    }

    private void CoolDownUntil(DateTimeOffset until, bool announce)
    {
        _coolingUntil = until;
        if (announce)
        {
            var announcer = Services.GetRequiredService<IAnnouncer>();
            // An OnClick that sets AvailableAt renders only after the Cooldown has started, so this replaces its words.
            if (_coolingSpoken is not null)
            {
                announcer.Withdraw(_coolingSpoken);
            }

            _coolingSpoken = announcer.Polite(CooldownWords(CooldownLeft!.Value));
        }

        if (RendererInfo.IsInteractive)
        {
            _cooldownTimer ??= Time.CreateTimer(_ => _ = InvokeAsync(CountDown), null, Timeout.InfiniteTimeSpan,
                Timeout.InfiniteTimeSpan);
            WaitForNextSecond(until);
        }
    }

    private void CountDown()
    {
        if (_coolingUntil is not { } until)
        {
            return;
        }

        if (until <= Time.GetUtcNow())
        {
            _coolingUntil = null;
        }
        else
        {
            WaitForNextSecond(until);
        }

        StateHasChanged();
    }

    private void WaitForNextSecond(DateTimeOffset until)
    {
        var wait = until - Time.GetUtcNow() - TimeSpan.FromSeconds(CooldownLeft!.Value - 1);
        // A time decades ahead has more seconds than an int holds, so its wait isn't a second but longer than a timer's.
        _cooldownTimer!.Change(wait < LongestWait ? wait : LongestWait, Timeout.InfiniteTimeSpan);
    }
}
