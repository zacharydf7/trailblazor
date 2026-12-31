namespace Trailblazor;

/// <summary>App-wide settings, passed to <c>AddTrailblazor(options => ...)</c>.</summary>
public sealed class TrailblazorOptions
{
    /// <summary>The theme and palette a page starts with, and whether the user's choice is remembered.</summary>
    public ThemeSettings Theme { get; } = new();

    /// <summary>Where toasts appear, how many show at once, and how long they stay.</summary>
    public ToastSettings Toasts { get; } = new();

    /// <summary>Defaults for dialogs whose own options leave a setting unset.</summary>
    public DialogSettings Dialogs { get; } = new();

    /// <summary>When fields check their values, whether they show their validation status, and its icons.</summary>
    public FieldSettings Fields { get; } = new();

    /// <summary>How long tooltips wait before they appear and disappear.</summary>
    public TooltipSettings Tooltips { get; } = new();

    /// <summary>Whether carousels with an <c>AutoPlayInterval</c> start turning their slides by themselves.</summary>
    public CarouselSettings Carousels { get; } = new();

    /// <summary>Whether buttons count as busy while their click is still running.</summary>
    public ButtonSettings Buttons { get; } = new();

    /// <summary>How long a busy state, such as a button's spinner, waits before it shows, and how long it then stays.
    /// </summary>
    public BusySettings Busy { get; } = new();

    /// <summary>The time zone dates and times show in, and the abbreviations a timestamp shows for it.</summary>
    public TimeSettings Times { get; } = new();

    /// <summary>Whether the components report what people see and use through the <c>Trailblazor</c> meter.</summary>
    public TelemetrySettings Telemetry { get; } = new();

    /// <summary>Whether <see cref="TbStyles"/> links <c>trailblazor.bundle.css</c>, one stylesheet with every
    /// component's styles, in place of <c>trailblazor.css</c>. Defaults to false: the data grid, charts, dock manager,
    /// rich text editor, scheduler and tabs then link stylesheets of their own, so a page loads their styles only when
    /// it shows one. When true, they link none. In an app with a <c>.Client</c> project, set it in both projects. In a
    /// standalone WebAssembly app, also link <c>trailblazor.bundle.css</c> in place of <c>trailblazor.css</c> in
    /// index.html.</summary>
    public bool BundleStyles { get; set; }

    /// <summary>Whether a page warns in the browser's console about another stylesheet from the same origin, such as a
    /// CSS reset, whose rules outside a cascade layer override Trailblazor's on every element or on buttons, labels,
    /// legends or headings. A page checks once it's interactive, or once Trailblazor's script has started on a page
    /// rendered as static SSR. Defaults to true; turn it off once the warning is dealt with, or when a stylesheet
    /// overrides them on purpose.</summary>
    public bool WarnAboutUnlayeredStyles { get; set; } = true;

    /// <summary>Whether a page warns in the browser's console about a <c>--tb-</c> name, such as a misspelled
    /// <c>--tb-color-boder</c>, that isn't one of Trailblazor's tokens and that the app's stylesheets or inline
    /// styles set without reading, or read without setting. A name the app both sets and reads counts as its own. A
    /// page checks at the same time as it does for <see cref="WarnAboutUnlayeredStyles"/>. Defaults to true; set it to
    /// <c>builder.Environment.IsDevelopment()</c> to warn only in Development.</summary>
    public bool WarnAboutUnknownTokens { get; set; } = true;

    /// <summary>Whether a palette built from <see cref="Palette.Seeds"/> logs a warning, once per app, for each pair of
    /// its colors under the WCAG contrast minimum. Defaults to true; set it to
    /// <c>builder.Environment.IsDevelopment()</c> to warn only in Development.</summary>
    public bool WarnAboutContrast { get; set; } = true;

    /// <summary>Whether a component logs a warning, once per app, for each attribute whose name starts with a capital
    /// letter, as a parameter's does, and is neither one of its parameters nor HTML, such as a misspelled <c>Lable</c>.
    /// Analyzer rule TB018 reports the same in a build that runs analyzers. Defaults to true; set it to
    /// <c>builder.Environment.IsDevelopment()</c> to warn only in Development.</summary>
    public bool WarnAboutUnknownAttributes { get; set; } = true;

    /// <summary>Whether a component logs a warning, once per app, for each callback a page sets on it that can't run,
    /// such as <c>OnClick</c>, because the page renders statically. The callbacks of a <see cref="TbForm"/> that a
    /// post raises, a <c>@bind-Value</c>, whose value the form can post, and <c>OnLoadFailed</c>, which a load on the
    /// server can raise, aren't reported. Defaults to true; set it to <c>builder.Environment.IsDevelopment()</c> to
    /// warn only in Development.</summary>
    public bool WarnAboutStaticCallbacks { get; set; } = true;

    /// <summary>Text for built-in strings in place of the English, by the keys in <see cref="TbStrings"/>, for the
    /// default <see cref="TbLocalizer"/> and for <see cref="TbResourceLocalizer"/>, which also reads a counted key's
    /// forms here, such as <c>FileUpload.Chosen#one</c>. An app that registers its own <see cref="ITbLocalizer"/>
    /// applies them itself.</summary>
    public IDictionary<string, string> Strings { get; } = new Dictionary<string, string>();

    /// <summary>Takes out the waits that slow a test down or make it depend on timing: tooltips show and hide at once,
    /// toasts without a <c>Duration</c> of their own stay until they're dismissed, and carousels start with their
    /// slides stopped. Transitions still run, so a test can still watch one end. Call it in a test's
    /// <c>AddTrailblazor(options => options.UseTestDefaults())</c>. It overwrites these settings, so change any of
    /// them after the call.</summary>
    public void UseTestDefaults()
    {
        Tooltips.ShowDelay = TimeSpan.Zero;
        Tooltips.HideDelay = TimeSpan.Zero;
        Toasts.Duration = null;
        Carousels.AutoPlay = false;
    }
}
