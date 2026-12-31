using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor;

/// <summary>An error boundary in the theme's colors: it shows its <c>ChildContent</c> until a component inside it
/// throws, and then a message with a Retry button in its place, or the app's <c>ErrorContent</c>. Use it where you
/// would use Blazor's <see cref="ErrorBoundary"/>.</summary>
public partial class TbErrorBoundary
{
    private bool _showingError;

    /// <summary>CSS classes added to the message's root element while it shows.</summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>Inline styles added to the message's root element while it shows.</summary>
    [Parameter]
    public string? Style { get; set; }

    /// <summary>Any other attributes, such as <c>id</c> or <c>aria-*</c>, added to the message's root element while it
    /// shows.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <summary>Whether the message has a Retry button, which calls <c>Recover()</c> to show the content again. On by
    /// default; turn it off where trying again can't help, and say what to do in
    /// <see cref="ErrorBoundaryLabels.Message"/>. The button shows only once the page is interactive.</summary>
    [Parameter]
    public bool ShowRetry { get; set; } = true;

    /// <summary>Raised once the content has rendered again after Retry or <c>Recover()</c>. The button that was pressed
    /// is gone with the message, so this is where the app moves focus into the content, such as to its heading. Content
    /// that fails as it renders raises nothing; content that fails later, such as after an await, can still show the
    /// message again after this.</summary>
    [Parameter]
    public EventCallback OnRecovered { get; set; }

    /// <summary>The words it shows, in place of the app's text for the <see cref="TbStrings"/> keys.</summary>
    [Parameter]
    public ErrorBoundaryLabels Labels { get; set; } = new();

    /// <summary>A label this boundary is counted under, such as <c>"trail-report"</c>, through the <c>Trailblazor</c>
    /// meter: in <c>trailblazor.control.shown</c> when it first renders, <c>trailblazor.control.failed</c> with the
    /// exception's type for each error it catches, and <c>trailblazor.control.used</c> for each retry. The exception's
    /// message is never recorded.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IErrorBoundaryLogger Logger { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    private ControlTelemetry Telemetry => field ??= new(Services, GetType());

    private bool ShowsRetry => ShowRetry && RendererInfo.IsInteractive;

    private string MessageText => Labels.Message ?? Localizer[TbStrings.ErrorBoundaryMessage];

    private string RetryText => Labels.Retry ?? Localizer[TbStrings.ErrorBoundaryRetry];

    /// <inheritdoc />
    protected override void OnParametersSet() => AttributeCheck.Check(Services, this, AdditionalAttributes);

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        Telemetry.Rendered(TelemetryName);
        if (_showingError && CurrentException is null)
        {
            _showingError = false;
            await OnRecovered.InvokeAsync();
        }
    }

    /// <inheritdoc />
    protected override Task OnErrorAsync(Exception exception)
    {
        _showingError = true;
        Telemetry.Failed(TelemetryName, "render", exception);
        return Logger.LogErrorAsync(exception).AsTask();
    }

    private void Retry(MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "retry");
        Recover();
    }
}
