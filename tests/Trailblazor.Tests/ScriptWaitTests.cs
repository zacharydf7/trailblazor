using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Tests.Components;

namespace Trailblazor.Tests;

// A script that attaches late has bUnit's one-second wait to do so, so these run with no other test taking the threads.
[Collection(nameof(Timed))]
public class ScriptWaitTests : BunitContext
{
    public ScriptWaitTests() => this.AddTrailblazor();

    [Fact]
    public void Dialog_ShouldWaitForItsScript_WhenItAttachesAfterAnAwait()
    {
        var token = Xunit.TestContext.Current.CancellationToken;
        // The dialog's module arrives late, so its script attaches in a later step than the render that shows it.
        var arrival = new TaskCompletionSource();
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, "dialog.js", arrival.Task));
        var host = Render<DialogHost>();
        _ = host.InvokeAsync(() => Services.GetRequiredService<IDialogService>().ConfirmAsync("Late", "Still there?"));
        host.WaitForElement("dialog[data-part=dialog]");
        _ = Task.Run(async () =>
        {
            await Task.Delay(100, token);
            arrival.SetResult();
        }, token);

        var state = host.Tb().Dialog("Late").WindowState;

        Assert.Equal(DialogWindowState.Normal, state);
    }

    [Fact]
    public async Task Tree_ShouldWaitForItsScript_WhenItAttachesAfterAnAwait()
    {
        var token = Xunit.TestContext.Current.CancellationToken;
        // RenameAsync has to look up the tree's script before it calls into the renderer, or the wait would block the
        // late attach.
        var arrival = new TaskCompletionSource();
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, "tree-view.js", arrival.Task));
        string? renamed = null;
        var cut = Render<TbTreeView<string, string>>(parameters => parameters.Add(tree => tree.AriaLabel, "Places")
            .Add(tree => tree.Items, ["North", "South"]).Add(tree => tree.KeySelector, place => place)
            .Add(tree => tree.ItemRenamable, _ => true)
            .Add(tree => tree.OnRename, (TreeRename<string> rename) => renamed = rename.Text));
        _ = Task.Run(async () =>
        {
            await Task.Delay(100, token);
            arrival.SetResult();
        }, token);

        await cut.Tb().Tree("Places").RenameAsync(["South"], "Southlands");

        Assert.Equal("Southlands", renamed);
    }

    [Fact]
    public async Task Tree_ShouldFocusTheRowOnceItsScriptArrives_WhenScrolledToOnASlowConnection()
    {
        var arrival = new TaskCompletionSource();
        var cut = RenderTreeWithAScriptHeld("tree-view.js", arrival.Task);
        var scroll = cut.InvokeAsync(() => cut.Instance.ScrollToAsync("South", focus: true));
        JSInterop.VerifyInvoke("rememberFocus");
        VerifyNoFocus();

        arrival.SetResult();

        await scroll.WaitAsync(BunitContext.DefaultWaitTimeout, Xunit.TestContext.Current.CancellationToken);
        JSInterop.VerifyInvoke("focusUnlessMoved");
    }

    [Fact]
    public async Task Tree_ShouldEndTheScrollWithoutFocus_WhenItIsDisposedBeforeItsScriptArrives()
    {
        var arrival = new TaskCompletionSource();
        var cut = RenderTreeWithAScriptHeld("tree-view.js", arrival.Task);
        var scroll = cut.InvokeAsync(() => cut.Instance.ScrollToAsync("South", focus: true));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        await scroll.WaitAsync(BunitContext.DefaultWaitTimeout, Xunit.TestContext.Current.CancellationToken);
        arrival.SetResult();
        await cut.InvokeAsync(() => { });
        VerifyNoFocus();
    }

    [Fact]
    public async Task Tree_ShouldLeaveFocusOnTheRowClicked_WhenItsScriptArrivesAfterTheClick()
    {
        var arrival = new TaskCompletionSource();
        var cut = RenderTreeWithAScriptHeld("tree-view.js", arrival.Task);
        var scroll = cut.InvokeAsync(() => cut.Instance.ScrollToAsync("South", focus: true));
        await cut.Find("[role=treeitem][data-text=North]").ClickAsync(new());

        arrival.SetResult();

        await scroll.WaitAsync(BunitContext.DefaultWaitTimeout, Xunit.TestContext.Current.CancellationToken);
        VerifyNoFocus();
    }

    [Fact]
    public async Task Tree_ShouldEndTheScroll_WhenItIsAlreadyDisposed()
    {
        var tree = RenderTreeWithAScriptHeld("tree-view.js", Task.CompletedTask).Instance;
        await DisposeComponentsAsync();

        var scroll = Renderer.Dispatcher.InvokeAsync(() => tree.ScrollToAsync("South"));

        await scroll.WaitAsync(BunitContext.DefaultWaitTimeout, Xunit.TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Tree_ShouldFocusTheRowWithoutWaitingForTheScroll_WhenTheScrollIsSlow()
    {
        var arrival = new TaskCompletionSource();
        Services.AddScoped<IBrowserService, BrowserService>();
        var cut = RenderTreeWithAScriptHeld("browser.js", arrival.Task);

        var scroll = cut.InvokeAsync(() => cut.Instance.ScrollToAsync("South", focus: true));

        JSInterop.VerifyFocusAsyncInvoke();
        // An arrow key pressed meanwhile counts, and the next one moves on from it.
        var events = ((DotNetObjectReference<TreeViewEvents>)JSInterop.Invocations["createTreeView"].Single()
            .Arguments[1]!).Value;
        await cut.InvokeAsync(() => events.OnFocus("North"));
        cut.Render();
        Assert.Equal("0", cut.Find("[role=treeitem][data-text=North]").GetAttribute("tabindex"));
        Assert.False(scroll.IsCompleted);
        arrival.SetResult();
        await scroll.WaitAsync(BunitContext.DefaultWaitTimeout, Xunit.TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task VirtualList_ShouldNotScroll_WhenItIsDisposedWhileTheBrowserNotesTheFocus()
    {
        var arrival = new TaskCompletionSource();
        var handle = JSInterop.SetupModule("./_content/Trailblazor/virtual-list.js")
            .SetupModule("createVirtualList", _ => true);
        handle.Mode = JSRuntimeMode.Loose;
        var opening = handle.SetupVoid("scrollToIndex", call => (int)call.Arguments[0]! == 1);
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, "focus-scope.js", arrival.Task));
        var cut = Render<TbVirtualList<string>>(parameters => parameters.Add(list => list.AriaLabel, "Places")
            .Add(list => list.Items, ["North", "South", "East"]).Add(list => list.InitialIndex, 1)
            .Add(list => list.ChildContent, place => place));
        cut.WaitForAssertion(() => Assert.Single(opening.Invocations));
        var scroll = cut.InvokeAsync(() => cut.Instance.ScrollToAsync(2, focus: true));
        opening.SetVoidResult();

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        arrival.SetResult();

        await scroll.WaitAsync(BunitContext.DefaultWaitTimeout, Xunit.TestContext.Current.CancellationToken);
        await cut.InvokeAsync(() => { });
        Assert.Single(handle.Invocations["scrollToIndex"]);
    }

    private void VerifyNoFocus()
    {
        JSInterop.VerifyNotInvoke("Blazor._internal.domWrapper.focus");
        JSInterop.VerifyNotInvoke("focusUnlessMoved");
    }

    private IRenderedComponent<TbTreeView<string, string>> RenderTreeWithAScriptHeld(string script, Task arrival)
    {
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, script, arrival));
        return Render<TbTreeView<string, string>>(parameters => parameters.Add(tree => tree.AriaLabel, "Places")
            .Add(tree => tree.Items, ["North", "South"]).Add(tree => tree.KeySelector, place => place));
    }

    [Fact]
    public async Task Popover_ShouldWaitForItsScript_WhenABoundOpenAttachesItLate()
    {
        var token = Xunit.TestContext.Current.CancellationToken;
        var arrival = new TaskCompletionSource();
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, "popover.js", arrival.Task));
        var states = new List<bool>();
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters")
            .Add(popover => popover.OpenChanged, (bool open) => states.Add(open)));
        _ = Task.Run(async () =>
        {
            await Task.Delay(100, token);
            arrival.SetResult();
        }, token);

        await cut.Tb().Popover("Filters").OpenAsync();

        Assert.Equal([true], states);
    }

    [Fact]
    public async Task Overlay_ShouldWaitForItsScript_WhenCloseOnClickAttachesItLate()
    {
        var token = Xunit.TestContext.Current.CancellationToken;
        var arrival = new TaskCompletionSource();
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, "dismissable-layer.js", arrival.Task));
        var closed = false;
        var cut = Render<TbOverlay>(parameters => parameters.Add(overlay => overlay.Open, true)
            .Add(overlay => overlay.CloseOnClick, true).AddUnmatched("aria-label", "Cover")
            .Add(overlay => overlay.OpenChanged, (bool open) => closed = !open));
        _ = Task.Run(async () =>
        {
            await Task.Delay(100, token);
            arrival.SetResult();
        }, token);

        await cut.Tb().Overlay("Cover").PressEscapeAsync();

        Assert.True(closed);
    }

    [Fact]
    public void Overlay_ShouldMakeOneLayer_WhenItRendersAgainBeforeItsScriptArrives()
    {
        var arrival = new TaskCompletionSource();
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, "dismissable-layer.js", arrival.Task));
        var cut = Render<TbOverlay>(parameters => parameters.Add(overlay => overlay.Open, true)
            .Add(overlay => overlay.CloseOnClick, true));

        cut.Render();
        cut.Render();
        arrival.SetResult();

        cut.WaitForAssertion(() => JSInterop.VerifyInvoke("createDismissableLayer", calledTimes: 1));
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Chip_ShouldBeRemoved_WhenTheScriptThatMovesFocusCantBeLoaded(bool timedOut)
    {
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, "chip-group.js", Task.FromException(
            timedOut ? new TaskCanceledException() : new JSException("Failed to fetch the module."))));
        var removed = 0;
        var cut = Render<TbChipGroup>(parameters => parameters.Add(group => group.AriaLabel, "Tags")
            .AddChildContent<TbChip>(chip => chip.AddChildContent("Muddy").Add(tag => tag.OnRemove, () => removed++)));

        await cut.Tb().Chip("Muddy").RemoveAsync();

        Assert.Equal(1, removed);
    }

    [Fact]
    public async Task Popover_ShouldNotWait_WhenNothingListensForItsToggles()
    {
        // The script never attaches, so a wait would take bUnit's whole timeout.
        var never = new TaskCompletionSource().Task;
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, "popover.js", never));
        var cut = Render<TbPopover>(parameters => parameters.Add(popover => popover.Label, "Filters"));
        var waited = System.Diagnostics.Stopwatch.StartNew();

        await cut.Tb().Popover("Filters").OpenAsync();

        Assert.True(waited.Elapsed < BunitContext.DefaultWaitTimeout / 2);
    }

    [Fact]
    public async Task DataGrid_ShouldScrollToTheRowOnceItsScriptAttaches_WhenAskedToBefore()
    {
        var arrival = new TaskCompletionSource();
        var grid = JSInterop.SetupModule("./_content/Trailblazor/data-grid.js").SetupModule("createDataGrid", _ => true);
        grid.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, "data-grid.js", arrival.Task));
        var cut = RenderVirtualGrid();

        var scroll = cut.InvokeAsync(() => cut.Instance.ScrollToAsync("South"));
        Assert.False(scroll.IsCompleted);
        arrival.SetResult();
        await scroll;

        Assert.Equal(1, grid.Invocations["scrollToRow"].Single().Arguments[1]);
    }

    [Fact]
    public async Task DataGrid_ShouldEndTheWaitToScroll_WhenItIsDisposedBeforeItsScriptAttaches()
    {
        var never = new TaskCompletionSource().Task;
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, "data-grid.js", never));
        var cut = RenderVirtualGrid();
        var scroll = cut.InvokeAsync(() => cut.Instance.ScrollToAsync("South"));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        await scroll.WaitAsync(BunitContext.DefaultWaitTimeout, Xunit.TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task DataGrid_ShouldEndTheWaitToScroll_WhenTheCircuitIsGoneBeforeItsScriptAttaches()
    {
        var arrival = new TaskCompletionSource();
        Services.AddSingleton<IJSRuntime>(new LateModule(JSInterop.JSRuntime, "data-grid.js", arrival.Task));
        var cut = RenderVirtualGrid();
        var scroll = cut.InvokeAsync(() => cut.Instance.ScrollToAsync("South"));

        arrival.SetException(new JSDisconnectedException("The circuit is gone."));

        await scroll.WaitAsync(BunitContext.DefaultWaitTimeout, Xunit.TestContext.Current.CancellationToken);
    }

    private IRenderedComponent<TbDataGrid<string>> RenderVirtualGrid() =>
        Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Places")
            .Add(grid => grid.Items, ["North", "South"]).Add(grid => grid.KeySelector, place => place)
            .Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "20rem"));

    // Holds a component's module import until the arrival completes.
    private sealed class LateModule(IJSRuntime inner, string module, Task arrival) : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args)
        {
            if (identifier == "import" && args?[0] as string == $"./_content/Trailblazor/{module}")
            {
                await arrival;
            }

            return await inner.InvokeAsync<TValue>(identifier, cancellationToken, args);
        }
    }
}
