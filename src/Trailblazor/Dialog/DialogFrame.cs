using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// One open dialog: the native <dialog> with its header and the dialog's own content. C#, so it can stay internal.
internal sealed class DialogFrame : ComponentBase, IAsyncDisposable
{
    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    private string Id => field ??= $"tb-dialog-{ElementIds.For(Services).Next()}";
    private ElementReference _element;
    private DotNetObjectReference<DialogFrame>? _self;
    private IJSObjectReference? _handle;
    private AnnouncerHost? _announcer;
    private DialogWindowState _windowState;
    private bool _blocking;
    private DialogPosition _position;
    private DialogSize _size;
    private bool _resized;
    private bool _widened;
    private string? _openingWidth;
    private bool _disposed;

    [Parameter, EditorRequired]
    public DialogReference Dialog { get; set; } = default!;

    // The content of a TbDialog written in markup, which renders it where it is, and its attributes for the dialog.
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Parameter]
    public string? Class { get; set; }

    [Parameter]
    public string? Style { get; set; }

    [Parameter]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IOptions<TrailblazorOptions> Settings { get; set; } = default!;

    internal string TitleId => $"{Id}-title";

    // A modal can't be moved or resized: it already blocks the page, so there's nothing to uncover.
    private bool Draggable => Dialog.Draggable && !Dialog.IsBlocking;

    private bool Resizable => Dialog.Resizable && !Dialog.IsBlocking;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var options = Dialog.Options;
        builder.OpenElement(0, "dialog");
        builder.AddMultipleAttributes(1, AdditionalAttributes);
        // Before the page is interactive the browser opens and closes the dialog, so it's told what may dismiss it.
        // closedby has no backdrop-only value, so a dialog that Escape can't dismiss ignores the backdrop too.
        builder.AddAttribute(2, "closedby", RendererInfo.IsInteractive ? null
            : options.DismissOnEscape != true ? "none" : options.DismissOnBackdrop == true ? "any" : "closerequest");
        builder.AddAttribute(3, "data-part", "dialog");
        builder.AddAttribute(4, "aria-labelledby", TitleId);
        builder.AddAttribute(5, "tabindex", "-1");
        var height = string.IsNullOrWhiteSpace(options.Height) ? null : options.Height;
        builder.AddAttribute(6, "style", Styles.Join(
            string.IsNullOrWhiteSpace(_openingWidth) ? null : $"--_tb-dialog-width: {_openingWidth}",
            height is null ? null : $"--_tb-dialog-height: {height}", Style));
        builder.AddAttribute(7, "class", ClassNames.Join("tb-dialog", SizeClass(Dialog.Size),
            PositionClass(Dialog.Position), height is null ? null : "tb-dialog--height",
            Draggable ? "tb-dialog--draggable" : null, Resizable ? "tb-dialog--resizable" : null,
            options.Classes?.Dialog, Class));
        builder.AddAttribute(8, "role", Dialog.IsAlert ? "alertdialog" : null);
        builder.AddAttribute(9, "aria-describedby", Dialog.IsAlert || Dialog.Described ? Dialog.DescriptionId : null);
        // Not data-commits, which a control inside the dialog would find as its own count.
        builder.AddAttribute(10, "data-window-commits", RendererInfo.IsInteractive ? Dialog.WindowStateCommits : null);
        // Not aria-busy, which would hold back a status inside the dialog, such as one that says it's saving.
        builder.AddAttribute(11, "data-busy", Dialog.Busy);
        builder.AddElementReferenceCapture(12, element => _element = element);
        builder.OpenComponent<DialogHeader>(13);
        builder.AddComponentParameter(14, nameof(DialogHeader.Dialog), Dialog);
        builder.AddComponentParameter(15, nameof(DialogHeader.TitleId), TitleId);
        builder.AddComponentParameter(16, nameof(DialogHeader.DialogId), AdditionalAttributes?.GetValueOrDefault("id"));
        builder.CloseComponent();

        builder.OpenElement(30, "div");
        builder.AddAttribute(31, "data-part", "body");
        builder.AddAttribute(32, "class", ClassNames.Join("tb-dialog__body", options.Classes?.Body));
        builder.OpenComponent<CascadingValue<DialogReference>>(33);
        builder.AddComponentParameter(34, "Value", Dialog);
        builder.AddComponentParameter(35, "IsFixed", true);
        builder.AddComponentParameter(36, "ChildContent", Dialog.ContentType is null ? OutsideSteps : (RenderFragment)(
            content =>
            {
                content.OpenComponent<DialogContent>(0);
                content.AddComponentParameter(1, nameof(DialogContent.Dialog), Dialog);
                content.CloseComponent();
            }));
        builder.CloseComponent();
        builder.CloseElement();
        if (Dialog.IsBlocking)
        {
            builder.OpenComponent<ToastHost>(37);
            builder.AddComponentParameter(38, nameof(ToastHost.Dialog), Dialog);
            builder.CloseComponent();
            builder.OpenComponent<AnnouncerHost>(39);
            builder.AddComponentParameter(40, nameof(AnnouncerHost.Dialog), Dialog);
            builder.AddComponentReferenceCapture(41, host => _announcer = (AnnouncerHost)host);
            builder.CloseComponent();
        }

        if (Resizable)
        {
            DialogMenus.AddResize(builder, 42, Dialog, Localizer);
        }

        builder.CloseElement();
    }

    // A form in a dialog isn't part of the step the dialog is declared in, so Next doesn't check it and Enter in it
    // doesn't press Next.
    private void OutsideSteps(RenderTreeBuilder builder)
    {
        builder.OpenComponent<CascadingValue<TbStep?>>(0);
        builder.AddComponentParameter(1, "Value", null);
        builder.AddComponentParameter(2, "IsFixed", true);
        builder.AddComponentParameter(3, "ChildContent", ChildContent);
        builder.CloseComponent();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/dialog.js");
            if (_disposed)
            {
                return;
            }

            _self = DotNetObjectReference.Create(this);
            // Read now, since the content may change them as it first renders.
            _blocking = Dialog.IsBlocking;
            _windowState = Dialog.WindowState;
            var handle = await module.InvokeAsync<IJSObjectReference?>("openDialog", _element, _self, Dialog.Options,
                Settings.Value.Dialogs.OutsidePopups, _blocking, WindowStateName(_windowState));
            if (handle is not null)
            {
                if (_disposed)
                {
                    await handle.DisposeHandleAsync();
                    return;
                }

                _handle = handle;
                Dialog.CloseInBrowserAsync = CloseInBrowserAsync;
                // The dialog may have changed while the script loaded, and a new size replaces a custom width.
                await ApplyStateAsync();
                if (_resized)
                {
                    await handle.InvokeVoidAsync("resizeTo", SizeClass(_size), SizeClass(_size));
                }

                // A size set later clears the width, so this leaves whichever was set last.
                if (_widened)
                {
                    await handle.InvokeVoidAsync("setWidth", Dialog.Width);
                }
            }

            // The open dialog joins the accessibility tree with the next frame, so its live regions wait for that.
            if (_announcer is not null)
            {
                // A hidden tab draws no frames, so this waits as long as it takes rather than timing out.
                await module.InvokeVoidAsync("nextFrame", Timeout.InfiniteTimeSpan, _element);
                _announcer.Show();
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the dialog went with it.
        }
    }

    protected override void OnInitialized()
    {
        _position = Dialog.Position;
        _size = Dialog.Size;
        Dialog.Changed += OnChanged;
        Dialog.MoveRequested += OnMoveRequested;
        Dialog.ResizeRequested += OnResizeRequested;
        Dialog.WidthRequested += OnWidthRequested;
        _openingWidth = Dialog.Width;
    }

    // The browser closed the dialog by itself, so there is nothing left to ask.
    [JSInvokable]
    public Task Cancel() => ScriptListener.RunAsync(Dialog.CancelAsync, DispatchExceptionAsync);

    // Called from the script, so a failing CanDismiss goes to the renderer instead of the browser's console.
    [JSInvokable]
    public Task Dismiss(DialogDismissReason reason) =>
        ScriptListener.RunAsync(() => Dialog.DismissAsync(reason), DispatchExceptionAsync);

    private void OnChanged() => InvokeAsync(() =>
    {
        StateHasChanged();
        return ApplyStateAsync();
    });

    // Only the script can switch the dialog between modal and non-modal or move it to and from the tray.
    private async Task ApplyStateAsync()
    {
        if (_handle is null || (Dialog.WindowState == _windowState && Dialog.IsBlocking == _blocking))
        {
            return;
        }

        var turnsModal = Dialog.IsBlocking && !_blocking;
        _windowState = Dialog.WindowState;
        _blocking = Dialog.IsBlocking;
        try
        {
            // Turning modal waits for a frame, which a hidden tab doesn't draw, so it has no time limit.
            await _handle.InvokeVoidAsync("setState", Timeout.InfiniteTimeSpan,
                [WindowStateName(_windowState), _blocking]);
            if (turnsModal)
            {
                _announcer?.Show();
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the dialog went with it.
        }
    }

    // The class to replace is the one set last, so the field changes before the call, ready for a choice made
    // meanwhile. The markup renders the new class too, for a change made before the script is ready.
    private void OnMoveRequested(DialogPosition position)
    {
        var from = PositionClass(_position);
        _position = position;
        InvokeAsync(() =>
        {
            StateHasChanged();
            return CallAsync("moveTo", from, PositionClass(position));
        });
    }

    private void OnResizeRequested(DialogSize size)
    {
        var from = SizeClass(_size);
        _size = size;
        _resized = true;
        InvokeAsync(() =>
        {
            // A size replaces the width, and until the script is called the width lives only in the markup.
            if (_self is null)
            {
                _openingWidth = null;
            }

            StateHasChanged();
            return CallAsync("resizeTo", from, SizeClass(size));
        });
    }

    // Once the script is called the markup keeps its width, since a new style would drop what the script set on it.
    private void OnWidthRequested(string? width)
    {
        _widened = true;
        InvokeAsync(() =>
        {
            if (_self is null)
            {
                _openingWidth = width;
                StateHasChanged();
            }

            return CallAsync("setWidth", width);
        });
    }

    private async Task CallAsync(string method, params object?[] args)
    {
        if (_handle is null)
        {
            return;
        }

        try
        {
            await _handle.InvokeVoidAsync(method, args);
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the dialog went with it.
        }
    }

    private static string PositionClass(DialogPosition position) =>
        ClassNames.Modifier("tb-dialog", "position", position);

    private static string SizeClass(DialogSize size) => ClassNames.Modifier("tb-dialog", size);

    private static string WindowStateName(DialogWindowState state) => state.ToString().ToLowerInvariant();

    private async Task CloseInBrowserAsync()
    {
        try
        {
            await _handle!.InvokeVoidAsync("close");
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the dialog went with it.
        }
    }

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        Dialog.Changed -= OnChanged;
        Dialog.MoveRequested -= OnMoveRequested;
        Dialog.ResizeRequested -= OnResizeRequested;
        Dialog.WidthRequested -= OnWidthRequested;
        Dialog.CloseInBrowserAsync = null;
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _self?.Dispose();
    }
}
