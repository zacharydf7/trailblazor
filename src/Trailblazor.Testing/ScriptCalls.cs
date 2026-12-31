using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Trailblazor.Testing;

// Calls the .NET object a component handed its script, as the script would, for what only a script sees, such as
// where a drag drops.
internal sealed class ScriptCalls(IServiceProvider services, Func<Func<Task>, Task> invoke,
    Func<Func<bool>, Task> waitFor, Func<IEnumerable<IRenderedComponent<InputFile>>> inputFiles,
    Func<IEnumerable<TbRichTextEditor>> richTextEditors, Action render)
{
    private static readonly ConditionalWeakTable<IServiceProvider, Dictionary<string, string>> TypedBy = new();

    // What a test typed in each select's box, by combobox id, for the filter the browser runs and bUnit doesn't.
    public Dictionary<string, string> Typed => TypedBy.GetOrCreateValue(services);

    // The drag events of the sortable list or grid with this accessible name, among those still in use.
    public SortableEvents Sortable(string? name) => Attached(() =>
    {
        var events = Js.Invocations["attachSortable"]
            .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<SortableEvents>)
            .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
            .Where(handed => handed.Name() == name).Distinct().ToList();
        return events.Count <= 1 ? events.SingleOrDefault() : throw new InvalidOperationException(
            $"{events.Count} sortable lists or grids are named \"{name}\"; give each its own name to drag in it.");
    }, "The component's script hasn't attached, as it does once the component renders interactively.");

    // The key events of the tree with this accessible name, among those still in use.
    public TreeViewEvents Tree(string? name) => Attached(() =>
    {
        var events = Js.Invocations["createTreeView"]
            .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<TreeViewEvents>)
            .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
            .Where(handed => handed.Name() == name).Distinct().ToList();
        return events.Count <= 1 ? events.SingleOrDefault() : throw new InvalidOperationException(
            $"{events.Count} trees are named \"{name}\"; give each its own name to rename in it.");
    }, "The tree's script hasn't attached, as it does once the tree renders interactively.");

    // The grid events of the scheduler with this accessible name, among those still in use.
    public SchedulerEvents Scheduler(string? name) => Attached(() =>
    {
        var events = Js.Invocations["attachScheduler"]
            .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<SchedulerEvents>)
            .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
            .Where(handed => handed.Name() == name).Distinct().ToList();
        return events.Count <= 1 ? events.SingleOrDefault() : throw new InvalidOperationException(
            $"{events.Count} schedulers are named \"{name}\"; give each its own name to select in it.");
    }, "The scheduler's script hasn't attached, as it does once the scheduler renders interactively.");

    // The callback the tabs script reports to for the tabs that hold the tab with this element id.
    public TabOrder Tabs(string tabId) => Attached(() => Js.Invocations["attachTabs"]
        .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<TabOrder>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(order => order.Holds(tabId)),
        "The tabs' script hasn't attached, as it does once the tabs render interactively.");

    // The open dialog element's frame, as handed to the dialog script, which calls it back when Escape is pressed.
    public DialogFrame Dialog(IElement dialog) => Attached(() => Js.Invocations["openDialog"]
        .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<DialogFrame>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .FirstOrDefault(frame => frame.TitleId == dialog.GetAttribute("aria-labelledby")),
        "The dialog's script hasn't attached, as it does once the dialog renders interactively.");

    // The events the menu script calls back for the menu or context menu with this list id.
    public MenuEvents Menu(string? listId) => Attached(() => AttachedMenu(listId),
        "The menu's script hasn't attached, as it does once the menu renders interactively.");

    // Clicks an item of the open menu with this list id. As in a browser, the menu closes once the item's handler has
    // started, without waiting for it, and reports the close even when the handler removed the menu.
    public async Task CloseMenuAfterAsync(string? listId, Func<Task> click)
    {
        var events = Menu(listId);
        var choosing = click();
        await InvokeAsync(() => events.OnToggle(false));
        await choosing;
    }

    private MenuEvents? AttachedMenu(string? listId) => Js.Invocations["createMenu"]
        .Concat(Js.Invocations["createContextMenu"])
        .Select(call => call.Arguments.OfType<DotNetObjectReference<MenuEvents>>().SingleOrDefault())
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(events => events.ListId == listId);

    // What the chart script tells the chart whose plot has this id, as a point is activated.
    public ChartEvents Chart(string? plotId) => Attached(() => Js.Invocations["attachChart"]
        .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<ChartEvents>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(events => events.PlotId == plotId),
        "The chart's script hasn't attached, as it does once the chart renders interactively.");

    // The reports the splitter script sends for the splitter that holds the pane with this id, as its panes resize.
    public SplitterReport Splitter(string pane) => Attached(() => Js.Invocations["attachSplitter"]
        .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<SplitterReport>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(report => report.Holds(pane)),
        "The splitter's script hasn't attached, as it does once the splitter renders interactively.");

    // The reports the dock script sends for the dock that holds the tab with this element id.
    public DockReport Dock(string tab) => Attached(() => Js.Invocations["attachDock"]
        .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<DockReport>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(report => report.Holds(tab)),
        "The dock's script hasn't attached, as it does once the dock renders interactively.");

    // The events the popover script calls back for the panel with this id, which a popover has only when a bound Open
    // or its telemetry has to hear it open and close. Read it through Attached, on the renderer's dispatcher.
    public PopoverEvents? Popover(string panelId) => Js.Invocations["createPopover"]
        .Select(call => call.Arguments.ElementAtOrDefault(4) as DotNetObjectReference<PopoverEvents>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(events => events.PanelId == panelId);

    // Tells the date field whose calendar panel has this id that the calendar opened or closed. A date range picker has
    // a script of its own, and the other date fields a popover's.
    public async Task ToggleCalendarAsync(string panelId, bool open)
    {
        var toggle = Attached<Func<bool, Task>>(() => Popover(panelId) is { } popover ? popover.OnToggle
            : Js.Invocations["createDateRangePicker"]
                .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<DateRangePickerEvents>)
                .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
                .LastOrDefault(events => events.PanelId == panelId) is { } range ? range.OnToggle : null,
            "The field's script hasn't attached, as it does once the field renders interactively.");
        await InvokeAsync(() => toggle(open));
    }

    // The toggle the select script calls back for the select whose combobox has this id, as its list opens and closes.
    public SelectToggle Select(string? comboboxId) => Attached(() => Js.Invocations["createSelect"]
        .Select(call => call.Arguments.ElementAtOrDefault(2) as DotNetObjectReference<SelectToggle>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(toggle => toggle.ComboboxId == comboboxId),
        "The select's script hasn't attached, as it does once the select renders interactively.");

    // The events the cascader script calls back for the cascader whose text box has this id, as its lists open and close.
    public CascaderEvents Cascader(string? inputId) => Attached(() => Js.Invocations["createCascader"]
        .Select(call => call.Arguments.ElementAtOrDefault(2) as DotNetObjectReference<CascaderEvents>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(events => events.InputId == inputId),
        "The cascader's script hasn't attached, as it does once the cascader renders interactively.");

    // The dismissable layer made for this element, which the layer script calls back when Escape is pressed, or null
    // when the component made none. Read it through Attached, on the renderer's dispatcher.
    public Trailblazor.Primitives.DismissableLayer? Layer(IElement element) => Js.Invocations["createDismissableLayer"]
        .Where(call => call.Arguments.ElementAtOrDefault(0) is ElementReference reference
            && reference.Id == element.GetAttribute("blazor:elementReference"))
        .Select(call =>
            call.Arguments.ElementAtOrDefault(2) as DotNetObjectReference<Trailblazor.Primitives.DismissableLayer>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value).LastOrDefault();

    // What the text script reports for this text, whose box it measures. bUnit's markup loses the element's reference
    // once the text re-renders with other attributes, so then it falls back to the only text being measured.
    public TextCut Text(IElement text)
    {
        var id = text.GetAttribute("blazor:elementReference");
        return Attached(() =>
        {
            var live = Js.Invocations["watchTextCut"]
                .Where(call => string.IsNullOrEmpty(id)
                    || (call.Arguments.ElementAtOrDefault(0) is ElementReference reference && reference.Id == id))
                .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<TextCut>)
                .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value).Distinct()
                .ToList();
            return live.Count <= 1 ? live.SingleOrDefault() : throw new InvalidOperationException("Several texts are "
                + "measured and this one has re-rendered, so its script can't be found. Call SetCutAsync on this "
                + "text before it re-renders.");
        }, "The text's script measures its box only with MaxLines and ShowFullText, once the text renders "
            + "interactively.");
    }
    // The events the mention script calls back for this field's input, as a trigger is typed and a suggestion chosen.
    public MentionInputEvents MentionInput(IElement input) => Attached(() => Js.Invocations["createMentionInput"]
        .Select(call => call.Arguments.ElementAtOrDefault(2) as DotNetObjectReference<MentionInputEvents>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(events => events.InputId == input.Id),
        "The mention input's script hasn't attached, as it does once the field renders interactively.");

    // The events the rich text editor's script calls back as a trigger is typed in this editor and a suggestion chosen.
    public MentionInputEvents RichTextMentions(IElement editor) => Attached(() => Js.Invocations["setMentions"]
        .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<MentionInputEvents>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(events => events.InputId == editor.Id),
        "The editor suggests no mentions: it needs MentionTriggers and a MentionSearch or MentionItems, and its "
            + "script attaches once it renders interactively.");

    // The HTML a rich text editor handed this script function to put in during the call, or null when it handed none.
    public async Task<string?> RichTextInsertAsync(Func<Task> call, string identifier = "insertCommand")
    {
        var before = Js.Invocations[identifier].Count;
        await InvokeAsync(call);
        return Js.Invocations[identifier].Skip(before).Select(put => put.Arguments[0] as string).LastOrDefault();
    }

    // The events the chat script calls back for the chat whose feed has this id, as the reader nears its top.
    public ChatEvents Chat(string feedId) => Attached(() => Js.Invocations["createChat"]
        .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<ChatEvents>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(events => events.FeedId == feedId),
        "The chat's script hasn't attached, as it does once the chat renders interactively.");

    // The events the speech recognition script calls back for this dictation button, matched by its id.
    public SpeechToTextEvents SpeechToText(IElement button) => Attached(() => Js.Invocations["attachSpeechToText"]
        .Select(call => call.Arguments.ElementAtOrDefault(1) as DotNetObjectReference<SpeechToTextEvents>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(events => events.ButtonId == button.Id),
        "The dictation button's script hasn't attached, as it does once the button renders interactively.");

    // A link goes to its address, as in a browser, unless it opens in a new tab and leaves this page where it is.
    public void Follow(IElement action)
    {
        if (action.LocalName == "a" && action.GetAttribute("href") is { } href
            && action.GetAttribute("target") != "_blank")
        {
            services.GetRequiredService<NavigationManager>().NavigateTo(href);
        }
    }

    // Whether the rich text editor with this editing area id hands a paste to the app's TransformPaste.
    public bool RichTextTransformsPaste(string id) =>
        richTextEditors().Single(editor => editor.Shown.Id == id).TransformPaste is not null;

    // The canonical HTML the script of the rich text editor with this editing area id holds.
    public string RichTextHtml(string id) => richTextEditors().Select(editor => editor.Shown)
        .Single(shown => shown.Id == id).Html;

    // The file input with this id, which the browser hands the files a user picks or drops.
    public IRenderedComponent<InputFile> InputFile(string id) => inputFiles()
        .SingleOrDefault(input => input.Instance.AdditionalAttributes?.TryGetValue("id", out var given) == true
            && Equals(given, id))
        ?? throw new InvalidOperationException("The file input isn't in the rendered component.");

    // A component hands what a script's call throws to the renderer, unless an error boundary took it. bUnit keeps
    // such a failure and throws it as the component next renders, so that render is made here: the test gets the
    // failure where it made the call, once. A failure after an earlier one arrives in a new task.
    public async Task InvokeAsync(Func<Task> work)
    {
        var renderer = services.GetRequiredService<BunitContext>().Renderer;
        var before = renderer.UnhandledException;
        var failedBefore = before.IsCompleted;
        await invoke(work);
        var after = renderer.UnhandledException;
        if (after.IsCompleted && (!failedBefore || !ReferenceEquals(after, before)))
        {
            render();
            ExceptionDispatchInfo.Capture(await after).Throw();
        }
    }

    public Task WaitForAsync(Func<bool> done) => waitFor(done);

    // For each Virtualize still in use, a call that reports the spacer above its rows, this many pixels tall, as
    // scrolled into view, as its script does. The callbacks are Blazor's internal type, so the method is found by the
    // name the script calls. A separation of 0 between the spacers keeps the Virtualize's own row height. bUnit's
    // markup doesn't say which grid each one draws for.
    public IReadOnlyList<Func<float, Task>> VirtualizeScrolls()
    {
        List<Func<float, Task>> scrolls = [];
        foreach (var handed in Js.Invocations["Blazor._internal.Virtualize.init"]
            .Select(call => call.Arguments.ElementAtOrDefault(0)).OfType<object>().Distinct())
        {
            if (Live(() => handed.GetType().GetProperty("Value")!.GetValue(handed)) is not { } callbacks)
            {
                continue;
            }

            var scrolled = callbacks.GetType().GetMethod("OnSpacerBeforeVisible")!;
            // From .NET 11 the script also says why the spacer is in view, and 0 is a user's scroll.
            object[] reason = scrolled.GetParameters().Length > 3 ? [0] : [];
            scrolls.Add(spacerSize => InvokeAsync(() =>
            {
                scrolled.Invoke(callbacks, [spacerSize, 0f, 1_000_000_000f, .. reason]);
                return Task.CompletedTask;
            }));
        }

        return scrolls;
    }

    private static object? Live(Func<object?> read)
    {
        try
        {
            return read();
        }
        catch (System.Reflection.TargetInvocationException error) when (error.InnerException is ObjectDisposedException)
        {
            return null;
        }
    }

    // Runs a move of a recurring event and answers the scheduler's question of which events it changes, as a user
    // choosing the scope and pressing OK would. An app's own IDialogService that answers by itself leaves nothing to
    // answer.
    public async Task AnswerScopeAsync(RecurrenceScope scope, Func<Task> move)
    {
        var asked = new TaskCompletionSource<DialogReference<RecurrenceScope>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChanged()
        {
            if (Dialogs.OpenDialogs.OfType<DialogReference<RecurrenceScope>>()
                .LastOrDefault(dialog => dialog.ContentType == typeof(SchedulerScopeDialog)) is { } question)
            {
                asked.TrySetResult(question);
            }
        }

        Dialogs.Changed += OnChanged;
        try
        {
            var moving = InvokeAsync(move);
            Task first;
            try
            {
                first = await Task.WhenAny(asked.Task, moving).WaitAsync(BunitContext.DefaultWaitTimeout);
            }
            catch (TimeoutException)
            {
                throw new TimeoutException(SchedulerMarks.NotAsked);
            }

            if (first == asked.Task)
            {
                await invoke(() => asked.Task.Result.CloseAsync(scope));
            }

            await moving.WaitAsync(BunitContext.DefaultWaitTimeout);
        }
        finally
        {
            Dialogs.Changed -= OnChanged;
        }
    }

    // The closed dialogs the app has answered, as TbRoot's dialog host counts them for the Playwright helpers.
    public int AnsweredDialogs => Dialogs.Answered;

    // A TbDialog's answer is counted after its OpenChanged, which may render nothing, so this listens to the service
    // rather than waiting for a render.
    public async Task WaitForAnswerAsync(int answered)
    {
        var counted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChanged()
        {
            if (Dialogs.Answered > answered)
            {
                counted.TrySetResult();
            }
        }

        Dialogs.Changed += OnChanged;
        try
        {
            OnChanged();
            await counted.Task.WaitAsync(BunitContext.DefaultWaitTimeout);
        }
        catch (TimeoutException)
        {
            throw new TimeoutException("The app didn't finish answering the dialog before the wait timed out.");
        }
        finally
        {
            Dialogs.Changed -= OnChanged;
        }
    }

    // The text the press copied through the kit's fake browser service, or null when it copied nothing or the app
    // registered its own browser service.
    public async Task<string?> CopiedByAsync(Func<Task> press)
    {
        var browser = services.GetService<IBrowserService>() as FakeBrowserService;
        var before = browser?.Copied.Count ?? 0;
        await press();
        return browser is not null && browser.Copied.Count > before ? browser.Copied[^1] : null;
    }

    // A script attaches in the after-render step, which can follow the render a test waited for and causes no render
    // itself, so retry the lookup on the renderer's dispatcher, where calls are recorded, until bUnit's wait timeout.
    public T Attached<T>(Func<T?> find, string missing)
        where T : class
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            T? found = null;
            invoke(() =>
            {
                found = find();
                return Task.CompletedTask;
            }).GetAwaiter().GetResult();
            if (found is not null)
            {
                return found;
            }
            if (waited.Elapsed >= BunitContext.DefaultWaitTimeout)
            {
                throw new InvalidOperationException(missing);
            }
            Thread.Sleep(10);
        }
    }

    private DialogService Dialogs => services.GetRequiredService<DialogService>();

    private BunitJSInterop Js => services.GetService<BunitJSInterop>() ?? throw new InvalidOperationException(
        "Call AddTrailblazor on the test's BunitContext before rendering.");

    // A component disposes its reference when it goes, after which reading it throws.
    private static bool IsLive<T>(DotNetObjectReference<T> handed)
        where T : class
    {
        try
        {
            _ = handed.Value;
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }
}
