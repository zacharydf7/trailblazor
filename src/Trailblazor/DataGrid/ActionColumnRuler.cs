using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// An action column's hidden copy of its actions in the header. It sets how wide the column can grow and shrink, and its
// script measures it once for all the rows, never each row. A component, so it can attach the script once the header
// shows it; C#, so it can stay internal.
internal sealed class ActionColumnRuler : ComponentBase, IAsyncDisposable
{
    private ElementReference _ruler;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<ActionFitListener>? _listener;
    private int _measured;
    private int _shown;
    private bool _disposed;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Parameter, EditorRequired]
    public RenderFragment Content { get; set; } = default!;

    // Changes when the actions do, so the script measures them again.
    [Parameter]
    public int Version { get; set; }

    // Takes a measure and says whether the rows show it; one taken before the ruler drew the column's actions isn't.
    [Parameter, EditorRequired]
    public Func<ActionMeasure, bool> OnMeasure { get; set; } = default!;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "data-part", "actions-ruler");
        builder.AddAttribute(2, "class", "tb-data-grid__actions-ruler");
        builder.AddAttribute(3, "aria-hidden", "true");
        builder.AddAttribute(4, "inert", true);
        // The last measure the rows show, beside the one the script last took, so a test can tell the rows caught up.
        builder.AddAttribute(5, "data-shown", _shown);
        builder.AddElementReferenceCapture(6, element => _ruler = element);
        builder.AddContent(7, Content);
        builder.CloseElement();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            if (firstRender)
            {
                var module = await Modules.ImportAsync("./_content/Trailblazor/action-column.js");
                if (_disposed)
                {
                    return;
                }

                _listener = DotNetObjectReference.Create(new ActionFitListener(DispatchExceptionAsync, Measured));
                _handle = await module.InvokeAsync<IJSObjectReference?>("attachActionColumn", _ruler, _listener);
                if (_handle is not null && _disposed)
                {
                    await _handle.DisposeHandleAsync();
                    _handle = null;
                }
            }

            // The actions join after the ruler first draws, and may change while the script attaches.
            if (_handle is not null && _measured != Version)
            {
                _measured = Version;
                await _handle.InvokeVoidAsync("measure");
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the grid went with it.
        }
    }

    private void Measured(ActionMeasure measure)
    {
        if (OnMeasure(measure))
        {
            _shown = measure.Sequence;
            StateHasChanged();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _listener?.Dispose();
    }
}

// The ruler's widths and the room in a row, in CSS pixels, numbered so the page can tell which one the rows show.
// Widths holds one for each action, in the column's order, at its widest look.
internal sealed record ActionMeasure(int Sequence, double[] Widths, double More, double Gap, double Room);

// Hears the script's measures, so the ruler needn't expose a [JSInvokable] method.
internal sealed class ActionFitListener(Func<Exception, Task> onException, Action<ActionMeasure> onMeasure)
    : ScriptListener(onException)
{
    [JSInvokable]
    public Task OnMeasure(int sequence, double[] widths, double more, double gap, double room) =>
        Run(() => onMeasure(new ActionMeasure(sequence, widths, more, gap, room)));
}
