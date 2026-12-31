using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Trailblazor;

/// <summary>Renders its <see cref="ChildContent"/> while a CSS media query or a breakpoint range matches and its
/// <see cref="NotMatchedContent"/> while it doesn't, and tells the app whether it matches. Only the browser knows, so
/// until the page is interactive it renders what <see cref="InitialMatches"/> assumes, or nothing. To hide content
/// with no script, use a <see cref="TbHide"/>.</summary>
public sealed class TbMediaQuery : ComponentBase, IAsyncDisposable
{
    private (string? Query, Breakpoint? From, Breakpoint? Below) _observed;
    private IAsyncDisposable? _observation;
    // Counts the observations started, so a report from one the component has since replaced is ignored.
    private int _version;
    private bool? _matches;
    private bool _disposed;

    [Inject]
    private IBrowserService Browser { get; set; } = null!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    /// <summary>A CSS media query, such as <c>"(hover: none)"</c>, <c>"(orientation: portrait)"</c> or
    /// <c>"(prefers-reduced-motion: reduce)"</c>. A query the browser can't parse never matches. Give it, or
    /// <see cref="Below"/>, <see cref="From"/> or both, but not a query and a breakpoint together.</summary>
    [Parameter]
    public string? Query { get; set; }

    /// <summary>Matches while the window is narrower than this breakpoint, such as <see cref="Breakpoint.Md"/> for
    /// below 768px, the same width a <see cref="TbHide"/> hides at.</summary>
    [Parameter]
    public Breakpoint? Below { get; set; }

    /// <summary>Matches while the window is at least as wide as this breakpoint, such as <see cref="Breakpoint.Md"/>
    /// for 768px and wider. With <see cref="Below"/>, it matches only between the two.</summary>
    [Parameter]
    public Breakpoint? From { get; set; }

    /// <summary>Whether the query matches, as the browser last said; false until it has. Bind it with
    /// <c>@bind-Matches</c> to use it in C#, such as to set another component's parameter. The browser sets it, so a
    /// value the app gives is ignored.</summary>
    [Parameter]
    public bool Matches { get; set; }

    /// <summary>Raised when the browser first says whether the query matches, and each time that changes.</summary>
    [Parameter]
    public EventCallback<bool> MatchesChanged { get; set; }

    /// <summary>Whether to assume the query matches before the browser says: on a prerendered page until it's
    /// interactive, and on a static page, which never is. Null, the default, renders nothing until then.
    /// </summary>
    [Parameter]
    public bool? InitialMatches { get; set; }

    /// <summary>What to render while the query matches. The content that doesn't show isn't rendered.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>What to render while the query doesn't match.</summary>
    [Parameter]
    public RenderFragment? NotMatchedContent { get; set; }

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (AssignedRenderMode is null && StaticCallbackCheck.HasCallback(parameters) && !RendererInfo.IsInteractive)
        {
            Services.GetService<StaticCallbackCheck>()?.Check(this, parameters);
        }

        return base.SetParametersAsync(parameters);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Query) == (Below is null && From is null))
        {
            throw new InvalidOperationException($"{nameof(TbMediaQuery)} needs a {nameof(Query)}, or a "
                + $"{nameof(Below)} or {nameof(From)} breakpoint, but not both.");
        }
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder) =>
        builder.AddContent(0, (_matches ?? InitialMatches) switch
        {
            true => ChildContent,
            false => NotMatchedContent,
            null => null,
        });

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        (string? Query, Breakpoint? From, Breakpoint? Below) wanted =
            (string.IsNullOrWhiteSpace(Query) ? null : Query, From, Below);
        if (_disposed || wanted == _observed)
        {
            return;
        }

        _observed = wanted;
        var version = ++_version;
        try
        {
            if (_observation is { } previous)
            {
                _observation = null;
                await previous.DisposeAsync();
            }

            var observation = wanted.Query is { } query
                ? await Browser.ObserveMediaQueryAsync(query, matches => OnChangeAsync(version, matches))
                : await Browser.ObserveBreakpointAsync(window =>
                    OnChangeAsync(version, InRange(window, wanted.From, wanted.Below)));
            if (_disposed || version != _version)
            {
                await observation.DisposeAsync();
                return;
            }

            _observation = observation;
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the component with it.
        }
    }

    private static bool InRange(Breakpoint window, Breakpoint? from, Breakpoint? below) =>
        (from is null || window >= from) && (below is null || window < below);

    private Task OnChangeAsync(int version, bool matches) => InvokeAsync(async () =>
    {
        if (_disposed || version != _version || matches == _matches)
        {
            return;
        }

        try
        {
            _matches = matches;
            Matches = matches;
            StateHasChanged();
            await MatchesChanged.InvokeAsync(matches);
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    });

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        try
        {
            if (_observation is not null)
            {
                await _observation.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the browser stopped watching with it.
        }
    }
}
