using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Trailblazor.Testing;

// Renders a component as a static page does, up to where a browser would take over, with the test context's services,
// cascading values and stubs. bUnit's own renderer goes on to OnAfterRender, where a component may call its script.
internal sealed class StaticPage(BunitContext context, FakeTimeProvider time)
    : StaticHtmlRenderer(context.Services, NullLoggerFactory.Instance)
{
    private readonly Dictionary<IComponent, IComponentRenderMode> _modes = [];

    public Task<string> RenderAsync(Type component, Dictionary<string, object> values) =>
        Dispatcher.InvokeAsync(async () =>
        {
            var wrapped = context.RenderTree.Wrap(builder =>
            {
                builder.OpenComponent(0, component);
                builder.AddMultipleAttributes(1, values);
                builder.CloseComponent();
            });
            var page = BeginRenderingComponent(typeof(LayoutView), ParameterView.FromDictionary(
                new Dictionary<string, object?> { [nameof(LayoutView.ChildContent)] = wrapped }));
            // The server waits for what the page loads. A load may wait on the clock, so the clock moves on meanwhile.
            for (var second = 0; !page.QuiescenceTask.IsCompleted; second++)
            {
                if (second == 600)
                {
                    throw new TimeoutException("It was still loading after 10 minutes on the test's clock.");
                }

                time.Advance(TimeSpan.FromSeconds(1));
                await Task.Delay(1);
            }

            await page.QuiescenceTask;
            return page.ToHtmlString();
        });

    // As the server prerenders it: a component with a render mode renders once here, unless it turns prerendering off.
    protected override IComponent ResolveComponentForRenderMode(Type componentType, int? parentComponentId,
        IComponentActivator componentActivator, IComponentRenderMode renderMode)
    {
        IComponent component = renderMode is InteractiveServerRenderMode { Prerender: false }
            or InteractiveWebAssemblyRenderMode { Prerender: false } or InteractiveAutoRenderMode { Prerender: false }
            ? new NotPrerendered() : componentActivator.CreateInstance(componentType);
        _modes[component] = renderMode;
        return component;
    }

    // The nearest mode around a component, which it reads as its AssignedRenderMode.
    protected override IComponentRenderMode? GetComponentRenderMode(IComponent component)
    {
        // Blazor's server and bUnit find the mode through the parents this way too, so it stays possible.
#pragma warning disable BL0006
        var state = GetComponentState(component);
#pragma warning restore BL0006
        for (; state is not null; state = state.ParentComponentState)
        {
            if (_modes.TryGetValue(state.Component, out var mode))
            {
                return mode;
            }
        }

        return null;
    }

    private sealed class NotPrerendered : IComponent
    {
        public void Attach(RenderHandle renderHandle)
        {
        }

        public Task SetParametersAsync(ParameterView parameters) => Task.CompletedTask;
    }

    // Blazor's renderer asks this for each component, as bUnit's asks the context's factories.
    internal sealed class Activator(IServiceProvider services, ComponentFactoryCollection stubs) : IComponentActivator
    {
        public IComponent CreateInstance(Type componentType) =>
            stubs.LastOrDefault(stub => stub.CanCreate(componentType))?.Create(componentType)
            ?? (IComponent)ActivatorUtilities.CreateInstance(services, componentType);
    }
}
