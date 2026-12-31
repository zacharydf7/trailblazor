using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Trailblazor.Primitives;

// Modules live as long as the circuit or app, so they are never disposed one by one.
internal sealed class JsModuleLoader(IJSRuntime jsRuntime, TimeProvider? time = null,
    ILogger<JsModuleLoader>? logger = null) : IDisposable
{
    private readonly Dictionary<string, Task<IJSObjectReference>> _modules = [];

    // Chrome before 156 and Firefox before 155 keep a failed fetch until the page reloads, so each further try of a
    // script has an address of its own.
    private readonly Dictionary<string, int> _failures = [];
    private readonly CancellationTokenSource _ended = new();

    // For a component's own script. A script that can't be loaded would otherwise end the circuit, so it's tried again
    // until it arrives, and the component waits as it does on a slow connection.
    public Task<IJSObjectReference> ImportAsync(string path)
    {
        if (!_modules.TryGetValue(path, out var module))
        {
            _modules[path] = module = ImportUntilLoadedAsync(path);
        }

        return module;
    }

    // For a call that should fail rather than wait, such as a chart's ToPngAsync: throws when the script can't be loaded.
    public async Task<IJSObjectReference> ImportOnceAsync(string path)
    {
        if (_modules.TryGetValue(path, out var loaded) && loaded.IsCompletedSuccessfully)
        {
            return await loaded;
        }

        var failures = _failures.GetValueOrDefault(path);
        try
        {
            var module = await jsRuntime.InvokeAsync<IJSObjectReference>("import",
                failures == 0 ? path : $"{path}?retry={failures}");
            _modules[path] = Task.FromResult(module);
            return module;
        }
        catch (JSException)
        {
            _failures[path] = failures + 1;
            throw;
        }
    }

    public void Dispose() => _ended.Cancel();

    private async Task<IJSObjectReference> ImportUntilLoadedAsync(string path)
    {
        for (var seconds = 1; ; seconds = Math.Min(seconds * 2, 60))
        {
            try
            {
                return await ImportOnceAsync(path);
            }
            // A call to the browser that gets no answer within its time limit is canceled.
            catch (Exception exception) when (exception is JSException or OperationCanceledException)
            {
                // The call of a script still on its way when the circuit ends fails too, and says nothing of the script.
                if (seconds == 1 && !_ended.IsCancellationRequested)
                {
                    logger?.ScriptNotLoaded(exception, path);
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(seconds), time ?? TimeProvider.System, _ended.Token);
        }
    }
}
