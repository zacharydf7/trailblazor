using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

internal sealed class BrowserService(JsModuleLoader modules, TimeProvider time, ILogger<BrowserService>? logger = null)
    : IBrowserService, IDisposable
{
    // How long a file may go without the browser reading more of it.
    private static readonly TimeSpan StallLimit = TimeSpan.FromMinutes(1);

    // Ends calls that wait for the user once the circuit is gone. Blazor Server would otherwise cancel them after a
    // minute, however long the user takes.
    private readonly CancellationTokenSource _gone = new();

    public async Task<bool> CopyTextAsync(string text) =>
        await (await ImportAsync()).InvokeAsync<bool>("copyText", text);

    public async Task DownloadAsync(Stream content, string fileName, string? contentType = null)
    {
        using var stream = new DotNetStreamReference(content, leaveOpen: true);
        var module = await ImportAsync();
        await SendAsync(content, cancel => module.InvokeVoidAsync("download", cancel, stream, fileName, contentType));
    }

    public Task<bool> SaveAsync(Stream content, string fileName, string? contentType = null) =>
        SaveAsync(content, fileName, new SaveFileOptions { ContentType = contentType });

    public async Task<bool> SaveAsync(Stream content, string fileName, SaveFileOptions options)
    {
        using var stream = new DotNetStreamReference(content, leaveOpen: true);
        return await (await ImportAsync()).InvokeAsync<bool>("save", _gone.Token, stream, fileName,
            options.ContentType, options.Types, options.ExcludeAcceptAll);
    }

    public async Task<bool> CanPickFolderAsync() => await (await ImportAsync()).InvokeAsync<bool>("canPickFolder");

    public async Task<IBrowserFolder?> PickFolderAsync()
    {
        var handle = await (await ImportAsync()).InvokeAsync<IJSObjectReference?>("pickFolder", _gone.Token);
        return handle is null ? null : new BrowserFolder(this, handle, await handle.InvokeAsync<string>("getName"));
    }

    public async Task<bool> CanPickColorAsync() => await (await ImportAsync()).InvokeAsync<bool>("canPickColor");

    public async Task<string?> PickColorAsync() =>
        await (await ImportAsync()).InvokeAsync<string?>("pickColor", _gone.Token);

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

    public void Dispose()
    {
        _gone.Cancel();
        _gone.Dispose();
    }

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

    // Waits for a call that sends a file while the browser goes on reading it. A connection lost on the way takes the
    // browser's answer with it, even if the circuit comes back. A stream that can't tell how far it's read is waited
    // for until the circuit is gone.
    private async Task SendAsync(Stream content, Func<CancellationToken, ValueTask> call)
    {
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(_gone.Token);
        var sending = call(ended.Token).AsTask();
        var read = -1L;
        while (true)
        {
            try
            {
                await sending.WaitAsync(StallLimit, time);
                return;
            }
            catch (TimeoutException) when (!sending.IsCompleted)
            {
                if (content.CanSeek && content.Position == read)
                {
                    await ended.CancelAsync();
                    throw;
                }

                read = content.CanSeek ? content.Position : read;
            }
        }
    }

    // The app's callback belongs to no component, so its failure has no renderer to go to and is logged instead.
    private Task LogFailure(Exception exception)
    {
        logger?.BrowserCallbackFailed(exception);
        return Task.CompletedTask;
    }

    private Task<IJSObjectReference> ImportAsync() => modules.ImportOnceAsync("./_content/Trailblazor/browser.js");

    private sealed class BrowserFolder(BrowserService service, IJSObjectReference handle, string name) : IBrowserFolder
    {
        public string Name => name;

        public async Task SaveAsync(Stream content, string fileName)
        {
            FolderFileName.Check(fileName);
            using var stream = new DotNetStreamReference(content, leaveOpen: true);
            await service.SendAsync(content, cancel => handle.InvokeVoidAsync("save", cancel, stream, fileName));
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
