using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

internal sealed class BrowserService(JsModuleLoader modules, ILogger<BrowserService>? logger = null)
    : IBrowserService
{
    public async Task<bool> CopyTextAsync(string text) =>
        await (await ImportAsync()).InvokeAsync<bool>("copyText", text);

    public async Task DownloadAsync(Stream content, string fileName, string? contentType = null)
    {
        using var stream = new DotNetStreamReference(content, leaveOpen: true);
        await (await ImportAsync()).InvokeVoidAsync("download", stream, fileName, contentType);
    }

    public Task<bool> SaveAsync(Stream content, string fileName, string? contentType = null) =>
        SaveAsync(content, fileName, new SaveFileOptions { ContentType = contentType });

    public async Task<bool> SaveAsync(Stream content, string fileName, SaveFileOptions options)
    {
        using var stream = new DotNetStreamReference(content, leaveOpen: true);
        return await (await ImportAsync()).InvokeAsync<bool>("save", stream, fileName, options.ContentType,
            options.Types, options.ExcludeAcceptAll);
    }

    public async Task<bool> CanPickFolderAsync() => await (await ImportAsync()).InvokeAsync<bool>("canPickFolder");

    public async Task<IBrowserFolder?> PickFolderAsync()
    {
        var handle = await (await ImportAsync()).InvokeAsync<IJSObjectReference?>("pickFolder");
        return handle is null ? null : new BrowserFolder(handle, await handle.InvokeAsync<string>("getName"));
    }

    public async Task<bool> CanPickColorAsync() => await (await ImportAsync()).InvokeAsync<bool>("canPickColor");

    public async Task<string?> PickColorAsync() => await (await ImportAsync()).InvokeAsync<string?>("pickColor");

    public async Task ScrollIntoViewAsync(ElementReference element, ScrollAlignment alignment = ScrollAlignment.Nearest,
        bool smooth = false) =>
        await (await ImportAsync()).InvokeVoidAsync("scrollIntoView", element, alignment.ToString().ToLowerInvariant(),
            smooth);

    public async Task<bool> ScrollToAsync(string selector, ScrollAlignment alignment = ScrollAlignment.Start,
        bool smooth = false) =>
        await (await ImportAsync()).InvokeAsync<bool>("scrollTo", selector, alignment.ToString().ToLowerInvariant(),
            smooth);

    public async Task ScrollToTopAsync(ElementReference? container = null, bool smooth = false) =>
        await (await ImportAsync()).InvokeVoidAsync("scrollToTop", container, smooth);

    public async Task<IAsyncDisposable> LockScrollAsync() =>
        new Observation(await (await ImportAsync()).InvokeAsync<IJSObjectReference>("lockScroll", OnServer));

    public async Task<TimeZoneInfo?> GetTimeZoneAsync() =>
        TimeZoneInfo.TryFindSystemTimeZoneById(await (await ImportAsync()).InvokeAsync<string>("getTimeZone"),
            out var zone) ? zone : null;

    public async Task<Viewport> GetViewportAsync() => await (await ImportAsync()).InvokeAsync<Viewport>("getViewport");

    public Task<IAsyncDisposable> ObserveViewportAsync(Func<Viewport, Task> onChange) =>
        ObserveAsync("observeViewport", onChange);

    public Task<IAsyncDisposable> ObserveBreakpointAsync(Func<Breakpoint, Task> onChange) =>
        ObserveAsync("observeBreakpoint", onChange, Viewport.MinWidths);

    public Task<IAsyncDisposable> ObserveMediaQueryAsync(string query, Func<bool, Task> onChange) =>
        ObserveAsync("observeMediaQuery", onChange, query);

    // Once a server circuit is gone, the script stops what that circuit asked for.
    private static bool OnServer => !OperatingSystem.IsBrowser();

    private async Task<IAsyncDisposable> ObserveAsync<T>(string function, Func<T, Task> onChange, params object[] args)
    {
        var listener = DotNetObjectReference.Create(new BrowserListener<T>(LogFailure, onChange));
        try
        {
            var handle = await (await ImportAsync()).InvokeAsync<IJSObjectReference>(function,
                [listener, .. args, OnServer]);
            return new Observation(handle, listener);
        }
        catch
        {
            listener.Dispose();
            throw;
        }
    }

    // The app's callback belongs to no component, so its failure has no renderer to go to and is logged instead.
    private Task LogFailure(Exception exception)
    {
        logger?.BrowserCallbackFailed(exception);
        return Task.CompletedTask;
    }

    private Task<IJSObjectReference> ImportAsync() => modules.ImportOnceAsync("./_content/Trailblazor/browser.js");

    private sealed class BrowserFolder(IJSObjectReference handle, string name) : IBrowserFolder
    {
        public string Name => name;

        public async Task SaveAsync(Stream content, string fileName)
        {
            FolderFileName.Check(fileName);
            using var stream = new DotNetStreamReference(content, leaveOpen: true);
            await handle.InvokeVoidAsync("save", stream, fileName);
        }

        public ValueTask DisposeAsync() => handle.DisposeHandleAsync();
    }

    private sealed class Observation(IJSObjectReference handle, IDisposable? listener = null) : IAsyncDisposable
    {
        private bool _disposed;

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            await handle.DisposeHandleAsync();
            listener?.Dispose();
        }
    }
}

// Hears the browser report a change, so the service needn't expose [JSInvokable] methods.
internal sealed class BrowserListener<T>(Func<Exception, Task> onException, Func<T, Task> onChange)
    : ScriptListener(onException)
{
    [JSInvokable]
    public Task OnChange(T value) => Run(() => onChange(value));
}
