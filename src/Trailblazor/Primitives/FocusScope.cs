using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Trailblazor.Primitives;

internal sealed class FocusScope : IAsyncDisposable
{
    private const string ModulePath = "./_content/Trailblazor/focus-scope.js";

    private readonly IJSObjectReference _handle;
    private bool _disposed;

    private FocusScope(IJSObjectReference handle) => _handle = handle;

    // Null when the container left the page before the script could start.
    public static async Task<FocusScope?> CreateAsync(JsModuleLoader modules, ElementReference container,
        FocusScopeOptions options)
    {
        var module = await modules.ImportAsync(ModulePath);
        var handle = await module.InvokeAsync<IJSObjectReference?>("createFocusScope", container, options);
        return handle is null ? null : new FocusScope(handle);
    }

    // Notes what has focus as the app asks a component to take it, for FocusUnlessMovedAsync once its script loads.
    public static async Task RememberFocusAsync(JsModuleLoader modules, ElementReference root) =>
        await (await modules.ImportAsync(ModulePath)).InvokeVoidAsync("rememberFocus", root);

    // Focuses the target, unless the user has gone on to another control since RememberFocusAsync was called.
    public static async Task FocusUnlessMovedAsync(JsModuleLoader modules, ElementReference root,
        ElementReference target) =>
        await (await modules.ImportAsync(ModulePath)).InvokeVoidAsync("focusUnlessMoved", root, target);

    public ValueTask FocusMarkedIfUnmovedAsync() => _handle.InvokeVoidAsync("focusMarkedIfUnmoved");

    public ValueTask SetTrappedAsync(bool trapped) => _handle.InvokeVoidAsync("setTrapped", trapped);

    public ValueTask NoteFocusAsync() => _handle.InvokeVoidAsync("noteFocus");

    public ValueTask HoldEndedAsync() => _handle.InvokeVoidAsync("holdEnded");

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _handle.DisposeHandleAsync();
    }
}
