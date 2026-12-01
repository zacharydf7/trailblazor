using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace Trailblazor.Benchmarks;

// Renders a component to HTML as a server does before the page turns interactive, with Blazor's own renderer.
public sealed class StaticRenderer : IAsyncDisposable
{
    private readonly ServiceProvider _services;

    public StaticRenderer()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<NavigationManager, Page>();
        services.AddSingleton<IJSRuntime, NoScripts>();
        services.AddTrailblazor();
        _services = services.BuildServiceProvider();
    }

    // A scope and renderer for each render, as for each request, so nothing one render keeps makes the next cheaper.
    public async Task<string> RenderAsync<TComponent>(Dictionary<string, object?> parameters)
        where TComponent : IComponent
    {
        await using var scope = _services.CreateAsyncScope();
        await using var renderer = new HtmlRenderer(scope.ServiceProvider, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<TComponent>(ParameterView.FromDictionary(parameters))).ToHtmlString());
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();

    private sealed class Page : NavigationManager
    {
        public Page() => Initialize("https://localhost/", "https://localhost/hikes");
    }

    // Scripts run only after the first render, which a static render never reaches.
    private sealed class NoScripts : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            ValueTask.FromResult(default(TValue)!);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args) => ValueTask.FromResult(default(TValue)!);
    }
}
