using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Trailblazor.Docs.Shared;

// Mounts each example's demo as its frame nears the view, through demos.js. The site registers it; without it, as in
// the bUnit tests and when the Markdown is written, every demo mounts with its page.
public sealed class DemoMounting(IJSRuntime js) : IAsyncDisposable
{
    private readonly Dictionary<string, Action> _waiting = [];
    private Task<IJSObjectReference>? _module;
    private DotNetObjectReference<DemoMounting>? _self;
    private int _count;

    // Calls show once the frame nears the view, and returns the id that stops the watch.
    public async Task<string> WatchAsync(ElementReference frame, Action show)
    {
        var id = (++_count).ToString(System.Globalization.CultureInfo.InvariantCulture);
        _waiting[id] = show;
        _self ??= DotNetObjectReference.Create(this);
        await (await Module()).InvokeVoidAsync("watch", frame, id, _self);
        return id;
    }

    public async Task UnwatchAsync(ElementReference frame, string id)
    {
        _waiting.Remove(id);
        await (await Module()).InvokeVoidAsync("unwatch", frame);
    }

    /// <summary>Mounts the demos of the frames with these ids, which have neared the view.</summary>
    [JSInvokable]
    public void Show(string[] ids)
    {
        foreach (var id in ids)
        {
            if (_waiting.Remove(id, out var show))
            {
                show();
            }
        }
    }

    private Task<IJSObjectReference> Module() =>
        _module ??= js.InvokeAsync<IJSObjectReference>("import", "./js/demos.js").AsTask();

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await (await _module).DisposeAsync();
        }

        _self?.Dispose();
    }
}
