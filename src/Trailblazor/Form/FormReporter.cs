using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// Renders nothing. After an edit the form re-renders it, so the report waits for the edit's render batch; if that batch
// renders the form too, only one of them reports.
internal sealed class FormReporter : ComponentBase, IDisposable
{
    // Set while a report is queued; it completes once the report has run.
    private TaskCompletionSource? _queued;

    [Parameter, EditorRequired]
    public TbForm Form { get; set; } = default!;

    // Returns once the queued report has run, the app's callbacks included.
    internal Task Queue()
    {
        // A synchronous render can report, and clear _queued, before StateHasChanged returns.
        var queued = _queued ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        StateHasChanged();
        return queued.Task;
    }

    // It renders with the form too, but reports only when an edit queued it.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_queued is not { } queued)
        {
            return;
        }

        _queued = null;
        try
        {
            await Form.ReportIfStaleAsync();
        }
        finally
        {
            queued.TrySetResult();
        }
    }

    // A form that leaves the page before its report runs lets the edits waiting on it end.
    public void Dispose() => _queued?.TrySetResult();
}
