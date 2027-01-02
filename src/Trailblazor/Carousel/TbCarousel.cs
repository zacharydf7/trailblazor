using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A set of slides shown one at a time, or a few side by side, such as trail photos, with previous and next
/// buttons, a button for each slide, swiping and, with <see cref="AutoPlayInterval"/>, slides that turn by themselves.
/// </summary>
public partial class TbCarousel
{
    /// <summary>A label this carousel's use is counted under, such as <c>"featured-trails"</c>, so the app can count
    /// how often people see it and turn its slides through the <c>Trailblazor</c> meter. Controls that share a label
    /// count together; a control without one isn't counted. It names what the control does, never the user.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    private ControlTelemetry Telemetry => field ??= new(Services, GetType());

    private static readonly Icon PreviousIcon = BuiltInIcons.ChevronStart with { MirrorsInRightToLeft = true };
    private static readonly Icon NextIcon = BuiltInIcons.ChevronEnd with { MirrorsInRightToLeft = true };
    private string SlidesId => field ??= $"tb-carousel-{ElementIds.For(Services).Next()}-slides";
    private readonly List<TbCarouselSlide> _slides = [];
    private readonly MarkupOrder<TbCarouselSlide> _order = new(slide => slide.Element);
    private ElementReference _section;
    private int _current;
    private int _lastIndex;
    // A new ActiveIndex, until the render it came in is done and its slides are in the page's order. It already allows
    // for the slides that come and go in that render, so they don't move it.
    private int? _givenIndex;
    // The place the app last gave or was told. When slides that came or went leave the shown one elsewhere, it's told.
    private int _knownIndex;
    private int _commits;
    private bool _stopped;
    private bool _hovered;
    private bool _focused;
    private bool _attaching;
    // Set when the script reports that motion isn't reduced; from then on, a turn moves the slides rather than
    // swapping them.
    private bool _moves;
    // While a move runs, the position it moves from; the slides it moves out of view stay drawn until the script says
    // the move has ended.
    private int? _leaving;
    private bool _back;
    private int _move;
    // Set once the script has checked for reduced motion; the slides turn only after that.
    private IJSObjectReference? _handle;
    private DotNetObjectReference<CarouselEvents>? _events;
    private ITimer? _timer;
    private TimeSpan _timerInterval;
    private bool _disposed;
    private bool _shown;
    private readonly ItemHandlers<int, Func<MouseEventArgs, Task>> _goTo;

    /// <summary>Creates the carousel.</summary>
    public TbCarousel() => _goTo = new(index => args => PickAsync(index, args));

    /// <summary>Names the carousel for screen readers, such as "Trail photos". Required.</summary>
    [Parameter, EditorRequired]
    public string AriaLabel { get; set; } = "";

    /// <summary>The carousel's <see cref="TbCarouselSlide"/>s.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The shown slide's position, from 0, or with <see cref="SlidesPerView"/>, the first shown slide's.
    /// Bind it with <c>@bind-ActiveIndex</c>.</summary>
    [Parameter]
    public int ActiveIndex { get; set; }

    /// <summary>Raised when another slide is shown.</summary>
    [Parameter]
    public EventCallback<int> ActiveIndexChanged { get; set; }

    /// <summary>Moves from the last slide to the first, and back, instead of stopping at the ends. On by default.
    /// </summary>
    [Parameter]
    public bool Loop { get; set; } = true;

    /// <summary>How often the carousel turns to the next slide by itself. Setting it adds a button that stops and
    /// starts the turning. It pauses while the pointer is over the carousel or focus is in it, stops when keyboard focus
    /// lands anywhere in it, and starts stopped for someone who asks for reduced motion or when the app sets
    /// <see cref="CarouselSettings.AutoPlay"/> to false.</summary>
    [Parameter]
    public TimeSpan? AutoPlayInterval { get; set; }

    /// <summary>Shows a button for each slide under the slides, or with <see cref="SlidesPerView"/>, for each place
    /// the first shown slide can take. On by default.</summary>
    [Parameter]
    public bool ShowPicker { get; set; } = true;

    /// <summary>How many slides show side by side: 1 or more, and 1 by default; less throws. Each turn still moves by
    /// one slide, <see cref="ActiveIndex"/> is the first shown slide's position, and the picker has a button for each
    /// place it can take. With more than one, a turn slides the row, even when <see cref="Transition"/> is
    /// <see cref="CarouselTransition.Fade"/>. It's a fixed count; for fewer on a narrow screen, the app changes it.
    /// </summary>
    [Parameter]
    public int SlidesPerView { get; set; } = 1;

    /// <summary>Lets a finger or pen swipe the slides toward the start of the line for the next one and toward the end
    /// for the previous one, mirrored in right-to-left text. Up and down drags still scroll the page. On by default;
    /// turn it off when the slides hold sideways gestures of their own, such as a map.</summary>
    [Parameter]
    public bool Swipeable { get; set; } = true;

    /// <summary>Replaces the previous button's chevron. The button keeps its name, <c>Labels.Previous</c>, so content
    /// that shows words should match it.</summary>
    [Parameter]
    public RenderFragment? PreviousContent { get; set; }

    /// <summary>Replaces the next button's chevron. The button keeps its name, <c>Labels.Next</c>, so content that
    /// shows words should match it.</summary>
    [Parameter]
    public RenderFragment? NextContent { get; set; }

    /// <summary>Replaces the dot drawn in each of the picker's buttons with content such as a thumbnail, given the
    /// button's position from 0. The button keeps its name, such as "Slide 2", and is marked <c>aria-current</c> while
    /// its slide shows.</summary>
    [Parameter]
    public RenderFragment<int>? PickTemplate { get; set; }

    /// <summary>How the slides move when the carousel turns. <see cref="CarouselTransition.Slide"/> by default; set
    /// <see cref="CarouselTransition.None"/> for an instant turn. The <c>--tb-carousel-duration</c> token sets how long
    /// a move takes.</summary>
    [Parameter]
    public CarouselTransition Transition { get; set; }

    /// <summary>Replaces the words the carousel says to screen readers.</summary>
    [Parameter]
    public CarouselLabels Labels { get; set; } = new();

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private TimeProvider Time { get; set; } = default!;

    // The places the first shown slide can take.
    private int Positions => Math.Max(_slides.Count - SlidesPerView + 1, 1);

    private int Current => InRange(Ordering ? _current : _givenIndex ?? _current);

    private int InRange(int index) => Math.Clamp(index, 0, Positions - 1);

    // While the page is asked where a late slide sits, the slide that was showing stays.
    private bool Ordering => _order.Unknown && _shown;

    [Inject]
    private IOptions<TrailblazorOptions> Options { get; set; } = default!;

    private bool AutoPlaying => AutoPlayInterval is not null && _handle is not null && !_disposed && !_stopped
        && !_hovered && !_focused && Positions > 1;

    // Auto-play waits out a move, so each interval starts once the slide has arrived.
    private bool Rotating => AutoPlaying && _leaving is null;

    // The script pauses slides that turn by themselves, ends each move between slides and hears swipes.
    private bool NeedsScript => AutoPlayInterval is not null || Transition != CarouselTransition.None || Swipeable;

    // Several slides in a row always slide, since a fade has no single slide to swap.
    private string MoveName => Transition == CarouselTransition.Fade && SlidesPerView == 1 ? "fade" : "slide";

    // A row of several slides shifts by as many slides as the move takes out of view.
    private string? SlidesStyle => SlidesPerView == 1 ? null : $"--_tb-carousel-per-view: {SlidesPerView}; "
        + $"--_tb-carousel-steps: {Math.Min(SlidesPerView, Math.Abs(Current - (_leaving ?? Current)))}";

    private string Text(string? given, string key) => given ?? Localizer[key];

    private string PreviousName => Text(Labels.Previous, TbStrings.CarouselPrevious);

    private string NextName => Text(Labels.Next, TbStrings.CarouselNext);

    private bool AtStart => !Loop && Current == 0;

    private bool AtEnd => !Loop && Current == Positions - 1;

    private string RotationLabel => _stopped ? Text(Labels.Start, TbStrings.CarouselStart)
        : Text(Labels.Stop, TbStrings.CarouselStop);

    private static string Format(string format, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, format, args);

    internal void Add(TbCarouselSlide slide)
    {
        _order.Add(_slides, slide);
        StateHasChanged();
    }

    // The shown slide stays shown, in its new place, unless the app gave the place to show. The first render shows a
    // place, not a slide.
    private async Task OrderSlidesAsync(bool firstRender)
    {
        var ordered = await _order.AskAsync(Modules, _slides);
        if (ordered is not null)
        {
            var shown = _slides[InRange(_current)];
            _slides.Clear();
            _slides.AddRange(ordered);
            _leaving = null;
            _current = InRange(firstRender ? _current : _slides.IndexOf(shown));
            StateHasChanged();
        }

        if (_givenIndex is not null && !Ordering)
        {
            TakeGivenIndex();
            StateHasChanged();
        }
    }

    private void TakeGivenIndex()
    {
        if (_givenIndex is not null && _slides.Count > 0 && !Ordering)
        {
            _current = _knownIndex = Current;
            _givenIndex = null;
        }
    }

    // The shown slide stays shown when another goes; when it goes itself, the one after it, or else the last, shows.
    internal void Remove(TbCarouselSlide slide)
    {
        var at = _slides.IndexOf(slide);
        if (at < 0 || _disposed)
        {
            return;
        }

        var shown = InRange(_current);
        _slides.RemoveAt(at);
        _leaving = null;
        _current = InRange(at < shown ? shown - 1 : shown);
        StateHasChanged();
    }

    internal bool IsShown(TbCarouselSlide slide) => InView(_slides.IndexOf(slide), Current);

    internal bool IsLeaving(TbCarouselSlide slide) =>
        _leaving is { } leaving && InView(_slides.IndexOf(slide), leaving);

    private bool InView(int index, int position) => index >= position && index < position + SlidesPerView;

    internal string SlideName(TbCarouselSlide slide) => Format(Text(Labels.SlideOf, TbStrings.CarouselSlideOf),
        _slides.IndexOf(slide) + 1, _slides.Count);

    /// <inheritdoc />
    protected override void OnInitialized() => _stopped = !Options.Value.Carousels.AutoPlay;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(AriaLabel))
        {
            throw new InvalidOperationException($"{nameof(TbCarousel)} needs an {nameof(AriaLabel)}.");
        }

        if (SlidesPerView < 1)
        {
            throw new InvalidOperationException($"{nameof(TbCarousel)}'s {nameof(SlidesPerView)} must be 1 or more.");
        }

        // A new ActiveIndex from the parent shows that slide at once and ends any move. An index the carousel
        // reported itself, which a bound parent passes back, changes nothing.
        TakeGivenIndex();
        if (ActiveIndex != _lastIndex)
        {
            _lastIndex = ActiveIndex;
            if (ActiveIndex != (_givenIndex ?? _current))
            {
                _leaving = null;
                _givenIndex = ActiveIndex;
            }
        }
        else if (_slides.Count > 0 && _current != InRange(_current))
        {
            // A place the carousel had that's now past the last one, such as after SlidesPerView grows, becomes the
            // last place, and the parent hears of it.
            _leaving = null;
            _current = InRange(_current);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        Telemetry.Rendered(TelemetryName);
        TakeGivenIndex();
        _shown = true;
        if (Ordering)
        {
            await OrderSlidesAsync(firstRender);
        }

        if (_current != _knownIndex && _slides.Count > 0 && !Ordering && !_disposed)
        {
            _knownIndex = _current;
            await ActiveIndexChanged.InvokeAsync(_current);
        }

        if (NeedsScript && !_attaching && RendererInfo.IsInteractive)
        {
            await AttachAsync();
        }

        UpdateTimer();
    }

    // Runs the first time the carousel needs its script, for AutoPlayInterval, a transition or swiping, which needn't
    // be on the first render.
    private async Task AttachAsync()
    {
        _attaching = true;
        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/carousel.js");
            if (_disposed)
            {
                return;
            }

            _events = DotNetObjectReference.Create(
                new CarouselEvents(DispatchExceptionAsync, OnFocusEnter, OnFocusLeave, OnMoveEnd));
            var handle = await module.InvokeAsync<IJSObjectReference?>("createCarousel", _section, _events);
            if (handle is null)
            {
                return;
            }

            // Focus or the stop button may have stopped the slides while this was awaited.
            var reduced = await handle.InvokeAsync<bool>("prefersReducedMotion");
            _stopped |= reduced;
            _moves = !reduced;
            if (_disposed)
            {
                await handle.DisposeHandleAsync();
                return;
            }

            _handle = handle;
        }
        catch (JSDisconnectedException)
        {
            return;
        }

        StateHasChanged();
    }

    private Task StepAsync(int by, MouseEventArgs args)
    {
        if (Positions > 1)
        {
            Telemetry.Clicked(TelemetryName, args, by < 0 ? "show_previous" : "show_next");
        }

        return GoToAsync(Current + by);
    }

    private async Task GoToAsync(int index)
    {
        if (_slides.Count == 0)
        {
            return;
        }

        var next = Loop ? (index % Positions + Positions) % Positions : Math.Clamp(index, 0, Positions - 1);
        if (next == Current)
        {
            return;
        }

        // A turn during a move replaces it: the slide that was arriving moves out, and the one leaving goes at once.
        // Wrapping keeps the direction of the button pressed, so Next from the last slide moves forward; a row of
        // several slides can't show both its ends at once, so it slides back along itself instead.
        if (_moves && Transition != CarouselTransition.None)
        {
            _leaving = Current;
            _back = (SlidesPerView == 1 ? index : next) < Current;
            _move++;
        }

        _current = _knownIndex = next;
        _givenIndex = null;
        await ActiveIndexChanged.InvokeAsync(next);
        StateHasChanged();
    }

    // Counts a pick that moves the slides once ActiveIndexChanged has run, so a test can wait for the app's answer.
    private async Task PickAsync(int index, MouseEventArgs args)
    {
        if (index == Current)
        {
            return;
        }

        Telemetry.Clicked(TelemetryName, args, "pick");
        try
        {
            await GoToAsync(index);
        }
        finally
        {
            _commits++;
        }
    }

    // Starting the slides again also lifts the pause for focus already in the carousel, since the user asked for them.
    private void ToggleRotation()
    {
        _stopped = !_stopped;
        _focused = false;
    }

    // Keyboard focus anywhere in it stops the slides until the user starts them again; focus from a pointer only
    // pauses them.
    private void OnFocusEnter(bool fromKeyboard)
    {
        _focused = true;
        _stopped |= fromKeyboard;
        StateHasChanged();
    }

    private void OnFocusLeave()
    {
        _focused = false;
        StateHasChanged();
    }

    // Only the latest move's end hides the slide it moved out; a move a later turn replaced has nothing to finish.
    private void OnMoveEnd(int move)
    {
        if (move == _move && _leaving is not null)
        {
            _leaving = null;
            StateHasChanged();
        }
    }

    // The timer runs only while the slides should turn, and starts over after each pause or a new interval.
    private void UpdateTimer()
    {
        if (!Rotating || _timerInterval != AutoPlayInterval)
        {
            _timer?.Dispose();
            _timer = null;
        }

        if (Rotating && _timer is null)
        {
            _timerInterval = AutoPlayInterval!.Value;
            ITimer? timer = null;
            timer = _timer = Time.CreateTimer(_ => _ = InvokeAsync(() => TurnFromTimerAsync(timer)), null,
                _timerInterval, _timerInterval);
        }
    }

    // Runs outside any event handler, so it hands a failing ActiveIndexChanged to the renderer.
    private async Task TurnFromTimerAsync(ITimer? timer)
    {
        // A tick that fired before a pause, a new interval or disposal can run after it, so it checks it still counts.
        if (timer != _timer || _timerInterval != AutoPlayInterval || !Rotating)
        {
            return;
        }

        try
        {
            await GoToAsync(Current + 1);
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        _timer?.Dispose();
        _timer = null;
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _events?.Dispose();
    }
}
