using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Trailblazor;

// Tells the developer, once for each of a page's handlers, about a callback set on a static page, where no event
// reaches .NET.
internal sealed class StaticCallbackCheck(IOptions<TrailblazorOptions> options,
    ILogger<StaticCallbackCheck>? logger = null)
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private readonly ConcurrentDictionary<(Type Page, string Callback, MethodInfo Handler), bool> _warned = new();

    // Ask this before RendererInfo, which throws in a bUnit test that doesn't set one.
    public static bool HasCallback(ParameterView parameters)
    {
        foreach (var parameter in parameters)
        {
            if (IsCallback(parameter.Value))
            {
                return true;
            }
        }

        return false;
    }

    public void Check(ComponentBase component, ParameterView parameters)
    {
        if (!options.Value.WarnAboutStaticCallbacks)
        {
            return;
        }

        foreach (var parameter in parameters)
        {
            // A component hands the app's callback on to one inside it, so only the first to get it is named.
            if (IsCallback(parameter.Value) && !RunsAnyway(component, parameter.Name, parameters)
                && Handler(parameter.Value) is var (page, handler)
                && _warned.TryAdd((page, parameter.Name, handler), true))
            {
                logger?.StaticCallback(page.Name, parameter.Name, Telemetry.NameOf(component.GetType()));
            }
        }
    }

    private static bool IsCallback(object? value) => value is EventCallback
        || (value?.GetType() is { IsGenericType: true } type
            && type.GetGenericTypeDefinition() == typeof(EventCallback<>));

    // OnLoadFailed can run while the server renders, and posting a static form checks and submits it, which raises all
    // its callbacks but OnReset, and sets the values bound in it.
    private static bool RunsAnyway(ComponentBase component, string callback, ParameterView parameters) =>
        callback is nameof(TbAsyncContent.OnLoadFailed)
        || (component is TbForm && callback is not nameof(TbForm.OnReset))
        || (callback is "ValueChanged" && parameters.TryGetValue<object>("ValueExpression", out _));

    // The app's component that handles a callback, and its method, or null for one of Trailblazor's own, which an app's
    // component built on one of Trailblazor's has too. Blazor doesn't make either public.
    [UnconditionalSuppressMessage("Trimming", "IL2075",
        Justification = "Blazor's own code keeps both fields. Without them the app only misses a warning.")]
    private static (Type Page, MethodInfo Handler)? Handler(object callback)
    {
        var type = callback.GetType();
        return type.GetField("Receiver", Hidden)?.GetValue(callback)?.GetType() is { } page
            && type.GetField("Delegate", Hidden)?.GetValue(callback) is Delegate handler
            && !IsOwn(page) && !IsOwn(handler.Method.DeclaringType)
                ? (page, handler.Method) : null;
    }

    private static bool IsOwn(Type? type) => type?.Namespace is "Trailblazor" or "Trailblazor.PdfViewer";
}
