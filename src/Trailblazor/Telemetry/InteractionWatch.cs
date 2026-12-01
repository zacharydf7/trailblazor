using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Has the browser time clicks on labeled controls, when the app turns TimeInteractions on, and records the batches of
// times it sends. TbRoot renders it, so on Interactive Server the batches come over the root's circuit.
internal sealed class InteractionWatch : ComponentBase, IAsyncDisposable
{
    private DotNetObjectReference<BrowserListener<InteractionTime[]>>? _listener;
    private IJSObjectReference? _handle;
    private bool _disposed;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private IOptions<TrailblazorOptions> Options { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || !RendererInfo.IsInteractive
            || Options.Value.Telemetry is not { Enabled: true, TimeInteractions: true }
            || Services.GetService<Telemetry>() is not { } telemetry)
        {
            return;
        }

        var renderMode = RendererInfo.Name.ToLowerInvariant();
        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/interaction-timing.js");
            if (_disposed)
            {
                return;
            }

            _listener = DotNetObjectReference.Create(new BrowserListener<InteractionTime[]>(DispatchExceptionAsync,
                times =>
                {
                    foreach (var time in times)
                    {
                        telemetry.InteractionFinished(time.Name, time.Keyboard,
                            TimeSpan.FromMilliseconds(time.Milliseconds), renderMode);
                    }

                    return Task.CompletedTask;
                }));
            _handle = await module.InvokeAsync<IJSObjectReference>("watch", _listener,
                Telemetry.LongestInteraction.TotalMilliseconds);
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the page with it.
        }

        // Disposed while the script was starting, so it stops at once, before its listener goes.
        if (_disposed && _handle is not null)
        {
            await _handle.DisposeHandleAsync();
            _listener?.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _listener?.Dispose();
    }
}

// A click the browser timed: the control's TelemetryName, whether the keyboard made it, and how long it took.
internal readonly record struct InteractionTime(string Name, bool Keyboard, double Milliseconds);
