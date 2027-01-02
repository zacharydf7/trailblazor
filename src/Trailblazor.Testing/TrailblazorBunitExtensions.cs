using System.Reflection;
using System.Runtime.CompilerServices;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Trailblazor.Testing;

/// <summary>bUnit setup for testing components built with Trailblazor.</summary>
public static class TrailblazorBunitExtensions
{
    // A page has one TbRoot, so a test does too, however many dialogs it opens.
    private static readonly ConditionalWeakTable<BunitContext, IRenderedComponent<TbRoot>> Roots = new();

    /// <summary>Registers Trailblazor's services and answers its JavaScript modules, so components render and respond
    /// to clicks in bUnit with no JSInterop setup. Calls into the modules return defaults, which Trailblazor's
    /// components take to mean the browser part isn't there. <see cref="IBrowserService"/> is a
    /// <see cref="FakeBrowserService"/>, to check and steer from the test; <see cref="IDialogService"/> is a
    /// <see cref="FakeDialogService"/>, which records the dialogs opened; <see cref="IAnnouncer"/> is a
    /// <see cref="FakeAnnouncer"/>, which records what was said to screen readers; and <see cref="IThemeService"/> is a
    /// <see cref="FakeThemeService"/>, which lets the test switch the device between light and dark. The ids that tie
    /// a component's parts together count from 0 in each test context, so markup repeats between runs. A module or
    /// service set up by the test itself still wins. Components render as on an interactive page: the renderer becomes
    /// an interactive Server one when the first component is created, unless the test has called
    /// <c>SetRendererInfo</c> itself, as it does to test what a static page shows; that call starts the services, so
    /// make it after the test registers its own services. The interactive default is a component factory, so clearing
    /// <c>ComponentFactories</c> removes it. Call this before rendering, since bUnit takes no new services once one
    /// has been resolved.</summary>
    public static BunitContext AddTrailblazor(this BunitContext context, Action<TrailblazorOptions>? configure = null)
    {
        context.Services.TryAddSingleton<FakeBrowserService>();
        context.Services.TryAddSingleton<IBrowserService>(provider => provider.GetRequiredService<FakeBrowserService>());
        context.Services.TryAddScoped(provider =>
            new FakeDialogService(provider.GetRequiredService<DialogService>(), TimeProvider.System));
        context.Services.TryAddScoped<IDialogService>(provider => provider.GetRequiredService<FakeDialogService>());
        context.Services.TryAddScoped(provider => new FakeAnnouncer(provider.GetRequiredService<Announcer>()));
        context.Services.TryAddScoped<IAnnouncer>(provider => provider.GetRequiredService<FakeAnnouncer>());
        context.Services.TryAddScoped(provider => new FakeThemeService(provider.GetRequiredService<ThemeService>()));
        context.Services.TryAddScoped<IThemeService>(provider => provider.GetRequiredService<FakeThemeService>());
        context.Services.TryAddSingleton(new ElementIds(counts: true));
        context.Services.AddTrailblazor(configure);
        // The drivers find what a component handed its script, such as a list's drag events, among the recorded JS
        // interop calls.
        context.Services.TryAddSingleton(context.JSInterop);
        var modules = context.JSInterop.SetupModule(
            invocation => invocation.Arguments.FirstOrDefault() is string path
                && path.StartsWith("./_content/Trailblazor/", StringComparison.Ordinal),
            isCatchAllHandler: true);
        modules.Mode = JSRuntimeMode.Loose;
        // Showing a dialog, toast or announcement with no TbRoot calls console.warn, so plan for that call.
        context.JSInterop.SetupVoid("console.warn");
        // On .NET 11, Virtualize asks this when its items change, and bUnit doesn't answer it. Nothing scrolls here.
        context.JSInterop.Setup<bool>("Blazor._internal.Virtualize.isFollowingTop", _ => true).SetResult(false);
        context.ComponentFactories.Add(new InteractiveByDefault(context));
        return context;
    }

    // The overloads differ in their type parameter count, so no call is ambiguous.
#pragma warning disable RS0026
    /// <summary>Opens a dialog for a test as a page would: renders a <see cref="TbRoot"/> to host it, opens
    /// <typeparamref name="TDialog"/> through <see cref="IDialogService"/>, and returns both. Find what the dialog
    /// shows through its <see cref="TestDialog{TDialog, TResult}.Root"/> or
    /// <see cref="TestDialog{TDialog, TResult}.Content"/>, and close it or await its result through its
    /// <see cref="TestDialog{TDialog, TResult}.Reference"/>. Call <see cref="AddTrailblazor"/> first, and leave the
    /// renderer interactive, since dialogs open only in interactive sessions. Later calls in the same test use the same
    /// <see cref="TbRoot"/>. A test that renders a <see cref="TbRoot"/> of its own, such as one beside the page it
    /// tests, calls <c>ShowDialogAsync</c> on that root instead.</summary>
    /// <exception cref="InvalidOperationException">The test has rendered a <see cref="TbRoot"/> of its own, in which
    /// the dialog would also show.</exception>
    public static Task<TestDialog<TDialog, TResult>> ShowDialogAsync<TDialog, TResult>(this BunitContext context,
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<TResult> => RootOf(context, "call ShowDialogAsync on it instead")
        .ShowDialogAsync<TDialog, TResult>(title, parameters, options);

    /// <summary>Renders a <see cref="TbRoot"/> and then a page, as the app's layout does, for a test of a page that
    /// opens dialogs or toasts: <c>var (root, page) = this.RenderWithRoot&lt;TrailsPage&gt;();</c>. Find the page's own
    /// parts through <c>Page</c>, and the dialogs and toasts it opens through <c>Root</c>. Call
    /// <see cref="AddTrailblazor"/> first. Later calls in the same test, and <c>this.ShowDialogAsync</c>, use the same
    /// <see cref="TbRoot"/>.</summary>
    /// <exception cref="InvalidOperationException">The test, or the page itself, has rendered another
    /// <see cref="TbRoot"/>, in which the dialogs would also show.</exception>
    public static (IRenderedComponent<TbRoot> Root, IRenderedComponent<TPage> Page) RenderWithRoot<TPage>(
        this BunitContext context, Action<ComponentParameterCollectionBuilder<TPage>>? parameters = null)
        where TPage : IComponent
    {
        const string Otherwise = "render the page with Render";
        var root = RootOf(context, Otherwise);
        var page = context.Render(parameters ?? (_ => { }));
        return context.Services.GetRequiredService<DialogService>().Hosts.Count > 1
            ? throw AnotherRoot("The test or the page", Otherwise) : (root, page);
    }

    // The root these helpers render for the test, once.
    private static IRenderedComponent<TbRoot> RootOf(BunitContext context, string otherwise)
    {
        if (Roots.TryGetValue(context, out var root) && !root.IsDisposed)
        {
            return root;
        }

        if (context.Services.GetRequiredService<DialogService>().Hosts.Count > 0)
        {
            throw AnotherRoot("The test", otherwise);
        }

        root = context.Render<TbRoot>();
        Roots.AddOrUpdate(context, root);
        return root;
    }

    private static InvalidOperationException AnotherRoot(string who, string otherwise) => new(
        $"{who} has rendered a TbRoot of its own, so {otherwise}. Otherwise a dialog would show in both roots.");

    /// <summary>Opens a dialog in a <see cref="TbRoot"/> the test rendered itself, such as one beside the page it
    /// tests, as <c>this.ShowDialogAsync</c> does in the root it renders for you.</summary>
    /// <exception cref="InvalidOperationException">The test has rendered another <see cref="TbRoot"/>, in which the
    /// dialog would also show.</exception>
    public static async Task<TestDialog<TDialog, TResult>> ShowDialogAsync<TDialog, TResult>(
        this IRenderedComponent<TbRoot> root, string? title = null,
        Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<TResult>
    {
        if (root.Services.GetRequiredService<DialogService>().Hosts.Count > 1)
        {
            throw new InvalidOperationException("The test has rendered another TbRoot too, so the dialog would show "
                + "in both roots. Render one TbRoot per test.");
        }

        var dialogs = root.Services.GetRequiredService<IDialogService>();
        var reference = await root.InvokeAsync(() => dialogs.Show<TDialog, TResult>(title, parameters, options));
        return new(root, reference);
    }

    /// <summary>Opens a dialog with no result in a <see cref="TbRoot"/> the test rendered itself.</summary>
    public static Task<TestDialog<TDialog, bool>> ShowDialogAsync<TDialog>(this IRenderedComponent<TbRoot> root,
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<bool> => root.ShowDialogAsync<TDialog, bool>(title, parameters, options);

    /// <summary>Opens a dialog with no result for a test, as <c>ShowDialogAsync&lt;TDialog, TResult&gt;</c> does.
    /// </summary>
    public static Task<TestDialog<TDialog, bool>> ShowDialogAsync<TDialog>(this BunitContext context,
        string? title = null, Action<DialogParameters<TDialog>>? parameters = null, DialogOptions? options = null)
        where TDialog : TbDialogContent<bool> => context.ShowDialogAsync<TDialog, bool>(title, parameters, options);
#pragma warning restore RS0026

    /// <summary>Starts recording what Trailblazor's components report in this test, so a test can check that a
    /// button counted as used or a grid traced its load. Call it after <see cref="AddTrailblazor"/> and the test's own
    /// services, since it reads the services, and before rendering, since it hears only what is reported from then on.
    /// Dispose of the recorder, as with <c>using var</c>, to stop listening.</summary>
    public static TelemetryRecorder CollectTelemetry(this BunitContext context) => new(context);

    /// <summary>Renders a <see cref="TbTreeItem{TItem}"/>, or a component of the app's that renders one, inside a
    /// real <see cref="TbTreeView{TItem, TKey}"/>, since an item works only inside a tree. Find its row with
    /// <c>Tb().Tree().Item(text)</c> on what this returns, and set the tree's own parameters, such as
    /// <c>Checkable</c>, with <paramref name="tree"/>.</summary>
    public static IRenderedComponent<TbTreeView<TItem, TKey>> RenderTreeItem<TItem, TKey>(this BunitContext context,
        RenderFragment item, Action<ComponentParameterCollectionBuilder<TbTreeView<TItem, TKey>>>? tree = null)
        where TKey : notnull => context.Render<TbTreeView<TItem, TKey>>(parameters =>
        {
            tree?.Invoke(parameters);
            parameters.AddChildContent(item);
        });

    // The overloads differ in their type parameter count, so no call is ambiguous.
#pragma warning disable RS0026
    /// <summary>Renders a component of the app's that renders a <see cref="TbTreeItem{TItem}"/>, with these
    /// parameters, inside a real <see cref="TbTreeView{TItem, TKey}"/>, as the overload that takes a
    /// <see cref="RenderFragment"/> does.</summary>
    public static IRenderedComponent<TbTreeView<TItem, TKey>> RenderTreeItem<TItem, TKey, TComponent>(
        this BunitContext context, Action<ComponentParameterCollectionBuilder<TComponent>> item,
        Action<ComponentParameterCollectionBuilder<TbTreeView<TItem, TKey>>>? tree = null)
        where TKey : notnull where TComponent : IComponent => context.Render<TbTreeView<TItem, TKey>>(parameters =>
        {
            tree?.Invoke(parameters);
            parameters.AddChildContent(item);
        });
#pragma warning restore RS0026

    // bUnit consults its factories as it creates each component, after the services are fixed; this one creates none.
    private sealed class InteractiveByDefault(BunitContext context) : IComponentFactory
    {
        // A renderer exposes its RendererInfo to subclasses only, so whether the test set one is read this way.
        private static readonly PropertyInfo RendererInfoProperty =
            typeof(Renderer).GetProperty(nameof(RendererInfo), BindingFlags.Instance | BindingFlags.NonPublic)!;

        private bool _checked;

        public bool CanCreate(Type componentType)
        {
            if (!_checked)
            {
                _checked = true;
                try
                {
                    RendererInfoProperty.GetValue(context.Renderer);
                }
                catch (TargetInvocationException exception)
                    when (exception.InnerException is MissingRendererInfoException)
                {
                    context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
                }
            }

            return false;
        }

        public IComponent Create(Type componentType) => throw new NotSupportedException();
    }
}
