using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;
using Trailblazor.Primitives;

namespace Trailblazor;

// The menu a context menu's area opens, and the script that opens it. A TbContextMenu puts it inside its area; a part
// that can't hold a menu, such as a tab list, has it beside itself. Either way the area is marked tb-context-menu and
// hands its openings to Open.
internal sealed class ContextMenuList : ComponentBase, IAsyncDisposable
{
    private ElementReference _menu;
    private MenuCommits? _commits;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<MenuEvents>? _events;
    private ContextMenuContext _context = new();
    private int _request;
    private bool _open;
    // The opens and closes the script reported whose OpenChanged has finished, shown as data-open-commits.
    private int _openCommits;
    private bool _disposed;

    // Read once the area has rendered, since a reference taken during that render is still empty.
    [Parameter, EditorRequired]
    public Func<ElementReference> Area { get; set; } = null!;

    [Parameter]
    public RenderFragment<ContextMenuContext>? Items { get; set; }

    [Parameter]
    public string? AriaLabel { get; set; }

    [Parameter]
    public Size ItemSize { get; set; } = Size.Medium;

    [Parameter]
    public MenuClasses? Classes { get; set; }

    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    // Set when the menu is outside its area. It then counts as an area of its own, so a right-click on the menu opens
    // no context menu around it.
    [Parameter]
    public bool Outside { get; set; }

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    private string MenuId => field ??= $"tb-context-menu-{ElementIds.For(Services).Next()}-list";

    private MenuCommits Commits => _commits ??= new(() => _ = InvokeAsync(StateHasChanged));

    // Razor only finds public components by tag.
    internal static RenderFragment For(Action<ContextMenuList> capture, Func<ElementReference> area,
        RenderFragment<ContextMenuContext>? items, string? ariaLabel, bool outside = false, Size itemSize = Size.Medium,
        MenuClasses? classes = null, EventCallback<bool> openChanged = default) => builder =>
    {
        builder.OpenComponent<ContextMenuList>(0);
        builder.AddComponentParameter(1, nameof(Area), area);
        builder.AddComponentParameter(2, nameof(Items), items);
        builder.AddComponentParameter(3, nameof(AriaLabel), ariaLabel);
        builder.AddComponentParameter(4, nameof(Outside), outside);
        builder.AddComponentParameter(5, nameof(ItemSize), itemSize);
        builder.AddComponentParameter(6, nameof(Classes), classes);
        builder.AddComponentParameter(7, nameof(OpenChanged), openChanged);
        builder.AddComponentReferenceCapture(8, list => capture((ContextMenuList)list));
        builder.CloseComponent();
    };

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "id", MenuId);
        builder.AddAttribute(2, "popover", "manual");
        builder.AddAttribute(3, "role", "menu");
        builder.AddAttribute(4, "aria-label", AriaLabel);
        builder.AddAttribute(5, "data-part", "menu");
        // data-open is set in the render that draws the items as the menu opens, and data-key and data-request name the
        // key and request those items were drawn for.
        builder.AddAttribute(6, "data-key", _context.Key ?? "");
        builder.AddAttribute(7, "data-request", _request);
        builder.AddAttribute(8, "data-open", _open ? "" : null);
        builder.AddAttribute(9, "data-commits", RendererInfo.IsInteractive ? Commits.Count : null);
        builder.AddAttribute(10, "data-open-commits", RendererInfo.IsInteractive ? _openCommits : null);
        builder.AddAttribute(11, "class", ClassNames.Join(Outside ? "tb-context-menu" : null, "tb-menu__list",
            ClassNames.Modifier("tb-menu__list", ItemSize), Classes?.Menu));
        builder.AddElementReferenceCapture(12, menu => _menu = menu);
        builder.OpenComponent<CascadingValue<MenuCommits>>(13);
        builder.AddComponentParameter(14, nameof(CascadingValue<MenuCommits>.Value), Commits);
        builder.AddComponentParameter(15, nameof(CascadingValue<MenuCommits>.IsFixed), true);
        builder.AddComponentParameter(16, nameof(CascadingValue<MenuCommits>.ChildContent), (RenderFragment)(styled =>
        {
            styled.OpenComponent<CascadingValue<MenuClasses?>>(0);
            styled.AddComponentParameter(1, nameof(CascadingValue<MenuClasses?>.Value), Classes);
            styled.AddComponentParameter(2, nameof(CascadingValue<MenuClasses?>.ChildContent), Items?.Invoke(_context));
            styled.CloseComponent();
        }));
        builder.CloseComponent();
        builder.CloseElement();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/menu.js");
            if (_disposed)
            {
                return;
            }

            _events = DotNetObjectReference.Create(new MenuEvents(DispatchExceptionAsync, OnToggleAsync, MenuId));
            var handle = await module.InvokeAsync<IJSObjectReference?>("createContextMenu", Area(), _menu, _events);
            if (handle is not null && _disposed)
            {
                await handle.DisposeHandleAsync();
                return;
            }

            _handle = handle;
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the menu went with it.
        }
    }

    // The script asks for the items of another key before it shows the menu, and shows it once they're drawn.
    internal void Open(ContextMenuOpenEventArgs args)
    {
        _context = new() { Key = args.Key is { Length: > 0 } key ? key : null };
        _request = args.Request;
        StateHasChanged();
    }

    // The menu is drawn again each time it opens, so items that depend on state changed since the page last rendered
    // are up to date.
    private async Task OnToggleAsync(bool open)
    {
        var changed = open != _open;
        _open = open;
        StateHasChanged();
        // Counted in finally, after the app's callback, since that render shows the menu open before it runs.
        try
        {
            if (changed)
            {
                await OpenChanged.InvokeAsync(open);
            }
        }
        finally
        {
            _openCommits++;
            StateHasChanged();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _events?.Dispose();
    }
}
