using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears the device switch between light and dark while the root is on the page, so the theme's IsDark follows it.
internal sealed class ThemeWatch : ComponentBase, IAsyncDisposable
{
    private DotNetObjectReference<BrowserListener<bool>>? _listener;
    private IJSObjectReference? _handle;
    private bool _disposed;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private ThemeService Theme { get; set; } = default!;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || !RendererInfo.IsInteractive)
        {
            return;
        }

        try
        {
            var module = await Modules.ImportAsync(ThemeService.Module);
            if (_disposed)
            {
                return;
            }

            _listener = DotNetObjectReference.Create(new BrowserListener<bool>(DispatchExceptionAsync, dark =>
            {
                Theme.SetDeviceDark(dark);
                return Task.CompletedTask;
            }));
            _handle = await module.InvokeAsync<IJSObjectReference>("watch", _listener,
                !OperatingSystem.IsBrowser());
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
