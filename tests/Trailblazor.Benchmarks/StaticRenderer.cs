using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace Trailblazor.Benchmarks;

// Renders a component to HTML with Blazor's own renderer, as a server does for a static page, or with interactive, as
// the first render of an interactive one.
public sealed class StaticRenderer : IAsyncDisposable
{
    private readonly ServiceProvider _services;
    private readonly bool _interactive;

    public StaticRenderer(bool interactive = false)
    {
        _interactive = interactive;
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
        await using var renderer = new PageRenderer(scope.ServiceProvider, _interactive);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = renderer.BeginRenderingComponent(typeof(TComponent), ParameterView.FromDictionary(parameters));
            await root.QuiescenceTask;
            return root.ToHtmlString();
        });
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();

    private sealed class PageRenderer(IServiceProvider services, bool interactive)
        : StaticHtmlRenderer(services, NullLoggerFactory.Instance)
    {
        protected override RendererInfo RendererInfo { get; } = new(interactive ? "Server" : "Static", interactive);
    }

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
