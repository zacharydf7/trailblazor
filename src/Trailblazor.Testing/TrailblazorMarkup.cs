using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;

namespace Trailblazor.Testing;

/// <summary>bUnit helpers that find Trailblazor components by their labels and names, as a user would, mostly with the
/// same names as the Playwright helpers in Trailblazor.Testing.Playwright.</summary>
public static class TrailblazorMarkupExtensions
{
    /// <summary>The Trailblazor components in this rendered markup.</summary>
    public static TrailblazorMarkup Tb<TComponent>(this IRenderedComponent<TComponent> rendered)
        where TComponent : IComponent
    {
        var dialogs = rendered.Services.GetService<FakeDialogService>();
        return new(FindAll, new ScriptCalls(rendered.Services, rendered.InvokeAsync,
            done => rendered.WaitForStateAsync(done), () => ((IRenderedComponent<IComponent>)rendered)
                .FindComponents<ListeningInputFile>().Select(input => (IRenderedComponent<InputFile>)input),
            // FindComponents leaves out the rendered component itself, which may be the editor.
            () => ((IRenderedComponent<IComponent>)rendered).FindComponents<TbRichTextEditor>()
                .Select(editor => editor.Instance).Append(rendered.Instance as TbRichTextEditor)
                .OfType<TbRichTextEditor>(), () => rendered.Render()));

        IReadOnlyList<IElement> FindAll(string selector)
        {
            // The test is using the page, and maybe a dialog on it, so an open dialog gets more time.
            dialogs?.RestartAnswerTimer();
            return rendered.FindAll(selector);
        }
    }
}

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

    // The events the menu script calls back for the menu that opens the list with this id.
    public MenuEvents Menu(string? listId) => Attached(() => Js.Invocations["createMenu"]
        .Select(call => call.Arguments.ElementAtOrDefault(3) as DotNetObjectReference<MenuEvents>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(events => events.ListId == listId),
        "The menu's script hasn't attached, as it does once the menu renders interactively.");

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

    // The toggle the select script calls back for the select whose combobox has this id, as its list opens and closes.
    public SelectToggle Select(string? comboboxId) => Attached(() => Js.Invocations["createSelect"]
        .Select(call => call.Arguments.ElementAtOrDefault(2) as DotNetObjectReference<SelectToggle>)
        .Where(handed => handed is not null && IsLive(handed)).Select(handed => handed!.Value)
        .LastOrDefault(toggle => toggle.ComboboxId == comboboxId),
        "The select's script hasn't attached, as it does once the select renders interactively.");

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
            scrolls.Add(spacerSize => InvokeAsync(() =>
            {
                scrolled.Invoke(callbacks, [spacerSize, 0f, 1_000_000_000f]);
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

/// <summary>What every field's driver reads: the messages the field shows and whether it's marked invalid.</summary>
public abstract class TbFieldDriver
{
    private readonly Func<IElement> _control;

    private protected TbFieldDriver(Func<IElement> control) => _control = control;

    /// <summary>Whether the field is turned off, by its own <c>Disabled</c> or its form's.</summary>
    public bool IsDisabled => Element.HasAttribute("data-disabled");

    /// <summary>Whether the field is read-only, by its own <c>ReadOnly</c> or its form's.</summary>
    public bool IsReadOnly => Element.HasAttribute("data-readonly");

    /// <summary>Whether the field is required, by its <c>Required</c> or a <c>[Required]</c> on its model property that
    /// rejects an empty value.</summary>
    public bool IsRequired => Element.HasAttribute("data-required");

    /// <summary>The field's root, around its label, control and messages. Its <c>data-disabled</c>,
    /// <c>data-readonly</c> and <c>data-required</c> say its state, whatever parts it has. </summary>
    public IElement Element => _control().Closest("[data-commits]")!;

    /// <summary>The field's label, as its helper finds it: the label's text without a required field's asterisk, or
    /// the field's <c>AriaLabel</c> when it shows no label.</summary>
    // A group's legend holds its info button beside the label's text.
    public string Label => Element.QuerySelector("[data-part=label]") is { } label
        ? Choices.NameOf(label.LocalName == "legend" ? label.QuerySelector(":scope > span") ?? label : label)
        : Choices.NameOf(_control());

    /// <summary>The field's first error message, such as "Name is required.", or null when it shows none.</summary>
    public string? Error => Errors.FirstOrDefault();

    /// <summary>The error messages the field shows, in order.</summary>
    public IReadOnlyList<string> Errors
    {
        get
        {
            // The control names the field's error, or each box of a date range names the messages about it.
            var control = _control();
            var top = control;
            while (top.ParentElement is { } parent)
            {
                top = parent;
            }

            IEnumerable<IElement> described = control.HasAttribute("aria-describedby") ? [control]
                : control.QuerySelectorAll("[aria-describedby]");
            var ids = described.SelectMany(element => element.GetAttribute("aria-describedby")!
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToHashSet();
            return top.QuerySelectorAll("[data-part=error] > [data-part=message]")
                .Where(message => ids.Contains(message.Id ?? "") || ids.Contains(message.ParentElement!.Id ?? ""))
                .Select(message => message.TextContent.Trim()).ToList();
        }
    }

    /// <summary>Whether the field's control, or a part of it such as a date range's end, is marked invalid through
    /// <c>aria-invalid</c>, which screen readers announce.</summary>
    public bool IsInvalid => _control() is var control
        && (control.GetAttribute("aria-invalid") == "true" || control.QuerySelector("[aria-invalid=true]") is not null);

    /// <summary>Moves focus out of the field, as tabbing away does. That raises its <c>OnBlur</c>, checks the field where
    /// <c>ValidateOn</c> is <c>Blur</c> and, when a markdown editor, a mention input or a rich text editor with
    /// <c>UpdateOnInput</c> has a <c>TelemetryName</c>, commits what the user typed, which counts as one <c>change</c>.
    /// Does nothing when the field does none of these.</summary>
    public async Task LeaveAsync()
    {
        // The field's own root hears that focus left, and only where something acts on it; a grid's editor or row has
        // another. Focus going nowhere leaves the grid's edit around the field too, as a blur does.
        if (Root() is { } checkedRoot && checkedRoot.HasAttribute("blazor:ontbleave"))
        {
            await checkedRoot.TriggerEventAsync("ontbleave", EventArgs.Empty);
        }

        // Last, since leaving a grid's edit can close it, and the field with it.
        if (Root() is { } root && root.HasAttribute("blazor:ontbfocusleave"))
        {
            await root.TriggerEventAsync("ontbfocusleave",
                new FieldFocusEventArgs { CrossesField = true, CrossesEdit = true });
        }

        IElement? Root() => _control().Closest("[data-tb-focus-root=field], [data-tb-leave]");
    }
}

/// <summary>The Trailblazor components in a rendered component's markup. Each helper finds its component again on every
/// call, so it sees the markup as it is after the last render.</summary>
public sealed class TrailblazorMarkup
{
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TrailblazorMarkup(Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_findAll, _scripts) = (findAll, scripts);

    /// <summary>The Trailblazor components inside the element <paramref name="scope"/> finds, such as a grid's row,
    /// so a field that repeats in every row can be told apart:
    /// <c>cut.Tb().Within(() =&gt; cut.Tb().Grid("Orders").Row("Tent")).Select("Size")</c>. The element is found again
    /// each time a helper looks for a component, since one found before a render is stale after it.</summary>
    public TrailblazorMarkup Within(Func<IElement> scope) =>
        new(selector => scope().QuerySelectorAll(selector).ToList(), _scripts);

    /// <summary>Every component that <typeparamref name="TDriver"/> drives in the markup, in document order, as bUnit's
    /// <c>FindComponents</c> finds components: <c>cut.Tb().All&lt;TbSelectDriver&gt;()</c>. It works for the fields,
    /// toggle groups, buttons, links, data grids, trees and tabs, and returns an empty list when there are none.
    /// Fields, buttons and other components a component renders for itself, such as a data grid's search box, aren't
    /// listed. Pick from the list with LINQ over the drivers' reads, as in
    /// <c>All&lt;TbSelectDriver&gt;().Where(select =&gt; select.Label.StartsWith("Ship"))</c>. Each driver finds its
    /// component again by its place in the list whenever it's used, as Playwright's locators from <c>AllAsync</c> do,
    /// so a component added or removed before it shifts which one it finds.</summary>
    /// <exception cref="NotSupportedException"><typeparamref name="TDriver"/> drives another kind of component, which
    /// its own helper finds by name.</exception>
    public IReadOnlyList<TDriver> All<TDriver>()
        where TDriver : class
    {
        if (!Kinds.TryGetValue(typeof(TDriver), out var kind))
        {
            throw new NotSupportedException("All lists fields, toggle groups, buttons, links, data grids, trees and "
                + $"tabs, not {typeof(TDriver).Name}s; find one by its name instead.");
        }

        return [.. Enumerable.Range(0, Listed(kind.Selector).Count)
            .Select(index => (TDriver)kind.Create(this, () => Nth(kind.Selector, index)))];
    }

    private List<IElement> Listed(string selector) => [.. _findAll(selector).Where(found => found.Matches(Unowned))];

    private IElement Nth(string selector, int index) => Listed(selector) is var found && index < found.Count
        ? found[index] : throw new InvalidOperationException($"The component listed at position {index + 1} is "
            + $"gone; only {found.Count} are in the markup now.");

    // What a component renders for itself in these parts, such as a data grid's search box, belongs to that component.
    private const string Unowned = ":not(.tb-transfer-list *):not(nav[data-page-count] *)"
        + ":not([data-part=query-builder] *):not(.tb-data-grid__search *):not(.tb-data-grid__group-by-bar *)"
        + ":not(.tb-data-grid__filters *):not([data-part=grid] [data-part=filter-menu] *)"
        + ":not(.tb-data-grid__editor *):not(.tb-data-grid__pager *):not(.tb-ai-prompt *)"
        + ":not(.tb-recurrence-editor *)";

    // For each driver All lists, what finds the element its own helper hands it and how the driver is made. The
    // selectors leave out the parts of other components, such as the calendar inside a date picker.
    private static readonly Dictionary<Type, (string Selector, Func<TrailblazorMarkup, Func<IElement>, object> Create)>
        Kinds = new()
        {
            [typeof(TbTextFieldDriver)] = (".tb-text-field input[data-part=input], "
                + ".tb-text-field textarea[data-part=input], input.tb-code-field__input",
                (markup, find) => new TbTextFieldDriver(find, markup._scripts)),
            [typeof(TbSelectDriver)] = (".tb-select__trigger[role=combobox]:not(.tb-tree-select__trigger), "
                + "select.tb-select__native",
                (markup, find) => new TbSelectDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbListBoxDriver)] = (".tb-listbox[data-part=input]",
                (_, find) => new TbListBoxDriver(find)),
            [typeof(TbTransferListDriver)] = ("fieldset.tb-transfer-list", (_, find) => new TbTransferListDriver(find)),
            [typeof(TbRecurrenceEditorDriver)] = ("fieldset.tb-recurrence-editor",
                (markup, find) => new TbRecurrenceEditorDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbCheckboxDriver)] = (".tb-checkbox input[type=checkbox][data-part=input], "
                + ".tb-switch input[role=switch][data-part=input]", (_, find) => new TbCheckboxDriver(find)),
            [typeof(TbCheckboxGroupDriver)] = ("fieldset.tb-checkbox-group",
                (_, find) => new TbCheckboxGroupDriver(find)),
            [typeof(TbRadioGroupDriver)] = ("fieldset.tb-radio-group", (_, find) => new TbRadioGroupDriver(find)),
            [typeof(TbRatingDriver)] = ("fieldset.tb-rating", (_, find) => new TbRatingDriver(find)),
            [typeof(TbToggleGroupDriver)] = (".tb-toggle-group[role=group]",
                (_, find) => new TbToggleGroupDriver(find)),
            [typeof(TbNumberFieldDriver)] = ("input[data-part=input][type=number], "
                + "input[data-part=input][role=spinbutton]:not(.tb-duration-field *)",
                (_, find) => new TbNumberFieldDriver(find)),
            [typeof(TbDurationFieldDriver)] = (".tb-duration-field input[data-part=input]",
                (_, find) => new TbDurationFieldDriver(find)),
            [typeof(TbSliderDriver)] = (".tb-slider input[type=range][data-part=input]",
                (_, find) => new TbSliderDriver(find)),
            [typeof(TbRangeSliderDriver)] = (".tb-slider--range input[type=range][data-part=start-thumb]",
                (_, find) => new TbRangeSliderDriver(find)),
            [typeof(TbAutocompleteDriver)] = (".tb-autocomplete input[data-part=input]",
                (markup, find) => new TbAutocompleteDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbMentionInputDriver)] = (".tb-mention-input__input",
                (markup, find) => new TbMentionInputDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbCascaderDriver)] = (".tb-cascader input[data-part=input]",
                (markup, find) => new TbCascaderDriver(find, markup._findAll)),
            [typeof(TbColorPickerDriver)] = (".tb-color-picker input[data-part=input]",
                (_, find) => new TbColorPickerDriver(find)),
            [typeof(TbFileUploadDriver)] = (".tb-file-upload input[type=file][data-part=input]",
                (markup, find) => new TbFileUploadDriver(find, markup._scripts)),
            [typeof(TbTagInputDriver)] = ("input.tb-tag-input__input[data-part=input]",
                (_, find) => new TbTagInputDriver(find)),
            // A date picker's calendar is part of the picker.
            [typeof(TbCalendarDriver)] = (".tb-calendar[role=group]:not(.tb-field *)",
                (_, find) => new TbCalendarDriver(find)),
            [typeof(TbSignaturePadDriver)] = (".tb-signature-pad", (_, find) => new TbSignaturePadDriver(find)),
            [typeof(TbRichTextEditorDriver)] = (".tb-rich-text-editor__content[role=textbox]",
                (markup, find) => new TbRichTextEditorDriver(find, markup._findAll, markup._scripts)),
            [typeof(TbMarkdownEditorDriver)] = ("textarea.tb-markdown-editor__input",
                (_, find) => new TbMarkdownEditorDriver(find)),
            // A time picker's box is a combobox that suggests no text, or the browser's own time box on a static page.
            [typeof(TbTimePickerDriver)] = ("input[data-part=input][role=combobox][aria-autocomplete=none], "
                + "input[data-part=input][type=time]", (_, find) => new TbTimePickerDriver(find)),
            [typeof(TbDatePickerDriver)] = ("input[data-part=input][data-format], "
                + "input[data-part=input][type=date]:not(.tb-calendar__input)",
                (_, find) => new TbDatePickerDriver(find)),
            [typeof(TbDateTimePickerDriver)] = (".tb-date-time__boxes[role=group], "
                + "input[data-part=input][type=datetime-local]", (_, find) => new TbDateTimePickerDriver(find)),
            [typeof(TbDateRangePickerDriver)] = (".tb-date-range__boxes[role=group]",
                (_, find) => new TbDateRangePickerDriver(find)),
            [typeof(TbTreeSelectDriver)] = (".tb-tree-select__trigger",
                (markup, find) => new TbTreeSelectDriver(find, markup._findAll)),
            [typeof(TbButtonDriver)] = ("button.tb-button, a.tb-button",
                (markup, find) => new TbButtonDriver(find, markup._scripts)),
            [typeof(TbLinkDriver)] = ("a.tb-link, button.tb-link",
                (markup, find) => new TbLinkDriver(find, markup._scripts)),
            [typeof(TbGridDriver)] = ("div[data-part=grid] table:not([data-part])",
                (markup, find) => new TbGridDriver(markup._findAll, find, markup._scripts)),
            // A tree select's tree is part of the tree select.
            [typeof(TbTreeDriver)] = (".tb-tree:not(.tb-tree-select__tree)",
                (markup, find) => new TbTreeDriver(find, markup._scripts, markup._findAll)),
            // A ribbon's tabs are part of the ribbon.
            [typeof(TbTabsDriver)] = (".tb-tabs:not(.tb-ribbon *) > [role=tablist]",
                (markup, find) => new TbTabsDriver(find, markup._findAll, markup._scripts)),
        };

    /// <summary>The fields of the <c>TbPropertyGrid</c> with this label, found by their labels as anywhere else:
    /// <c>cut.Tb().PropertyGrid("Trail properties").NumberField("Length (km)")</c>. Given a <paramref name="path"/>,
    /// only that property's fields, so a label that repeats in another nested object can be told apart:
    /// <c>PropertyGrid("Trail properties", "Start.City").TextField("City")</c>. A nested object's properties show
    /// once its button is clicked. A <c>Searchable</c> grid's search box is a text field too, named "Search properties"
    /// unless the grid's <c>Labels</c> word it: <c>PropertyGrid("Trail properties").TextField("Search properties")
    /// .EnterAsync("city")</c> searches at once.</summary>
    public TrailblazorMarkup PropertyGrid(string label, string? path = null) => Within(() =>
    {
        var grids = _findAll(".tb-property-grid[role=group]").Where(grid => Choices.AriaLabel(grid) == label)
            .ToList();
        if (grids.Count != 1)
        {
            throw new InvalidOperationException(
                $"Expected one property grid labeled \"{label}\", found {grids.Count}.");
        }

        if (path is null)
        {
            return grids[0];
        }

        return grids[0].QuerySelectorAll("[data-part=property]")
            .FirstOrDefault(property => property.GetAttribute("data-name") == path)
            ?? throw new InvalidOperationException($"The property grid labeled \"{label}\" shows no property "
                + $"\"{path}\"; click the button of each object it is in first.");
    });

    /// <summary>The <c>TbViewport</c> whose box has this <c>Label</c>, or the only one in the markup when no label is
    /// given.</summary>
    public TbViewportDriver Viewport(string? label = null) => new(() =>
    {
        var viewports = _findAll("[data-part=viewport]").Where(viewport => label is null
            || Choices.AriaLabel(viewport.QuerySelector(":scope > [data-part=surface]")) == label).ToList();
        return viewports.Count == 1 ? viewports[0]
            : throw new InvalidOperationException(label is null
                ? $"Expected one viewport, found {viewports.Count}; name the one to use."
                : $"Expected one viewport labeled \"{label}\", found {viewports.Count}.");
    }, _findAll);

    /// <summary>The <c>TbQueryBuilder</c> with this <c>Label</c>, or the only one in the markup when no label is
    /// given.</summary>
    public TbQueryBuilderDriver QueryBuilder(string? label = null) => new(() =>
    {
        var builders = _findAll("[data-part=query-builder]")
            .Where(builder => label is null || Choices.AriaLabel(builder) == label).ToList();
        return builders.Count == 1 ? builders[0]
            : throw new InvalidOperationException(label is null
                ? $"Expected one query builder, found {builders.Count}; name the one to use."
                : $"Expected one query builder labeled \"{label}\", found {builders.Count}.");
    }, _findAll, _scripts);

    /// <summary>The <c>TbDockManager</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbDockDriver Dock(string? name = null) => new(() =>
    {
        var docks = _findAll("[data-part=dock]").Where(dock => name is null || Choices.AriaLabel(dock) == name)
            .ToList();
        return docks.Count == 1 ? docks[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one dock, found {docks.Count}; name the one to use."
                : $"Expected one dock named \"{name}\", found {docks.Count}.");
    }, _findAll, _scripts);

    /// <summary>The <c>TbTextField</c> or <c>TbCodeField</c> with this label, or with this <c>AriaLabel</c> when it
    /// has no label.</summary>
    public TbTextFieldDriver TextField(string label) => new(() => Field(label, ".tb-text-field input[data-part=input]",
        ".tb-text-field textarea[data-part=input]", "input.tb-code-field__input"), _scripts);

    /// <summary>The <c>TbTextField</c> or <c>TbCodeField</c> that <paramref name="field"/> finds: either its input,
    /// such as one found by the id the field was given, or an element that holds just one such field, such as one of
    /// several rows whose fields share their labels. It's found again each time, as with <see cref="Within"/>. Most
    /// other field helpers take a function in the same way.</summary>
    public TbTextFieldDriver TextField(Func<IElement> field) => At<TbTextFieldDriver>(field);

    /// <summary>The <c>TbSelect</c> or <c>TbMultiSelect</c> with this label, or with this <c>AriaLabel</c> when it
    /// has no label.</summary>
    public TbSelectDriver Select(string label) =>
        new(() => Field(label, "[role=combobox]", "select"), _findAll, _scripts);

    /// <summary>The <c>TbSelect</c> or <c>TbMultiSelect</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbSelectDriver Select(Func<IElement> field) => At<TbSelectDriver>(field);

    /// <summary>The <c>TbListBox</c> or <c>TbMultiListBox</c> with this label, or with this <c>AriaLabel</c> when it
    /// has no label.</summary>
    public TbListBoxDriver ListBox(string label) => new(() => Field(label, "[role=listbox]", "select"));

    /// <summary>The <c>TbListBox</c> or <c>TbMultiListBox</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbListBoxDriver ListBox(Func<IElement> field) => At<TbListBoxDriver>(field);

    /// <summary>The <c>TbTransferList</c> with this label.</summary>
    public TbTransferListDriver TransferList(string label) => new(() =>
    {
        var lists = _findAll("fieldset.tb-transfer-list").Where(list =>
            list.QuerySelector("legend[data-part=label]") is { } legend && LabelText(legend) == label).ToList();
        return lists.Count == 1 ? lists[0] : throw new InvalidOperationException(lists.Count == 0
            ? $"No transfer list is labeled \"{label}\"." : $"{lists.Count} transfer lists are labeled \"{label}\".");
    });

    /// <summary>The <c>TbTransferList</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbTransferListDriver TransferList(Func<IElement> field) => At<TbTransferListDriver>(field);

    /// <summary>The <c>TbRecurrenceEditor</c> with this label.</summary>
    public TbRecurrenceEditorDriver RecurrenceEditor(string label) => new(() =>
    {
        var editors = _findAll("fieldset.tb-recurrence-editor").Where(editor =>
            editor.QuerySelector(":scope > legend[data-part=label]") is { } legend && LabelText(legend) == label)
            .ToList();
        return editors.Count == 1 ? editors[0] : throw new InvalidOperationException(editors.Count == 0
            ? $"No recurrence editor is labeled \"{label}\"."
            : $"{editors.Count} recurrence editors are labeled \"{label}\".");
    }, _findAll, _scripts);

    /// <summary>The <c>TbRecurrenceEditor</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbRecurrenceEditorDriver RecurrenceEditor(Func<IElement> field) => At<TbRecurrenceEditorDriver>(field);

    /// <summary>The <c>TbCheckbox</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbCheckboxDriver Checkbox(string label) =>
        new(() => Field(label, "input[type=checkbox][data-part=input]:not([role=switch])"));

    /// <summary>The <c>TbCheckbox</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbCheckboxDriver Checkbox(Func<IElement> field) =>
        new(() => FieldAt(field, ".tb-checkbox input[type=checkbox][data-part=input]"));

    /// <summary>The <c>TbSwitch</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbCheckboxDriver Switch(string label) => new(() => Field(label, "input[type=checkbox][role=switch]"));

    /// <summary>The <c>TbSwitch</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbCheckboxDriver Switch(Func<IElement> field) =>
        new(() => FieldAt(field, ".tb-switch input[role=switch][data-part=input]"));

    /// <summary>The <c>TbCheckboxGroup</c> with this label.</summary>
    public TbCheckboxGroupDriver CheckboxGroup(string label) => new(() => Group(label, "fieldset.tb-checkbox-group"));

    /// <summary>The <c>TbCheckboxGroup</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbCheckboxGroupDriver CheckboxGroup(Func<IElement> field) => At<TbCheckboxGroupDriver>(field);

    /// <summary>The <c>TbRadioGroup</c> with this label.</summary>
    public TbRadioGroupDriver RadioGroup(string label) => new(() => Group(label, "fieldset.tb-radio-group"));

    /// <summary>The <c>TbRadioGroup</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbRadioGroupDriver RadioGroup(Func<IElement> field) => At<TbRadioGroupDriver>(field);

    /// <summary>The <c>TbRating</c> with this label.</summary>
    public TbRatingDriver Rating(string label) => new(() => Group(label, "fieldset.tb-rating"));

    /// <summary>The <c>TbRating</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbRatingDriver Rating(Func<IElement> field) => At<TbRatingDriver>(field);

    /// <summary>The <c>TbToggleGroup</c> or <c>TbMultiToggleGroup</c> with this label, or with this
    /// <c>AriaLabel</c> when it has no label.</summary>
    public TbToggleGroupDriver ToggleGroup(string label) => new(() =>
        _findAll(".tb-toggle-group[role=group]").Where(group => (Choices.AriaLabel(group)
                ?? (_findAll($"[id='{group.GetAttribute("aria-labelledby")}']").SingleOrDefault() is { } named
                    ? Choices.NameOf(named) : null))
            == label).ToList() is [var group] ? group
            : throw new InvalidOperationException($"Expected one toggle group named \"{label}\"."));

    /// <summary>The <c>TbToggleGroup</c> or <c>TbMultiToggleGroup</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbToggleGroupDriver ToggleGroup(Func<IElement> field) => At<TbToggleGroupDriver>(field);

    /// <summary>The <c>TbOverlay</c> with this <c>aria-label</c>, or the only one in the markup when no name is
    /// given. A closed overlay renders nothing, so it is found only while open.</summary>
    public TbOverlayDriver Overlay(string? name = null) => new(() =>
        _findAll(".tb-overlay").Where(overlay => name is null || Choices.AriaLabel(overlay) == name).ToList(),
        name, _scripts);

    /// <summary>The <c>TbList</c> with this <c>aria-label</c>, or the only one in the markup when no name is given.
    /// </summary>
    public TbListDriver List(string? name = null) => new(() =>
    {
        var all = _findAll(".tb-list[role=list]");
        var lists = all.Where(list => name is null || Choices.AriaLabel(list) == name).ToList();
        if (lists.Count == 0 && all.Count > 0)
        {
            throw new InvalidOperationException($"No list is named \"{name}\". The lists are named: "
                + string.Join(", ", all.Select(list => Choices.AriaLabel(list) is { } label ? $"\"{label}\""
                    : "one without a name")) + ".");
        }

        return Only(lists, "list", name);
    }, _scripts);

    /// <summary>The <c>TbNumberField</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbNumberFieldDriver NumberField(string label) =>
        new(() => Field(label, "input[type=number]", "input[role=spinbutton]:not(.tb-duration-field *)"));

    /// <summary>The <c>TbNumberField</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbNumberFieldDriver NumberField(Func<IElement> field) => At<TbNumberFieldDriver>(field);

    /// <summary>The <c>TbDurationField</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbDurationFieldDriver DurationField(string label) =>
        new(() => Field(label, ".tb-duration-field input[data-part=input]"));

    /// <summary>The <c>TbDurationField</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbDurationFieldDriver DurationField(Func<IElement> field) => At<TbDurationFieldDriver>(field);

    /// <summary>The <c>TbSlider</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbSliderDriver Slider(string label) => new(() => Field(label, "input[type=range][data-part=input]"));

    /// <summary>The <c>TbSlider</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbSliderDriver Slider(Func<IElement> field) => At<TbSliderDriver>(field);

    /// <summary>The <c>TbSplitter</c> separator with this name, such as "Resize Trails".</summary>
    public TbSplitterDriver Splitter(string separator) => new(() =>
    {
        var found = _findAll(".tb-splitter__separator")
            .Where(element => Choices.AriaLabel(element) == separator).ToList();
        return found.Count == 1 ? found[0] : throw new InvalidOperationException(found.Count == 0
            ? $"No separator is named \"{separator}\"." : $"{found.Count} separators are named \"{separator}\".");
    }, _scripts);

    /// <summary>The <c>TbRangeSlider</c> with this label.</summary>
    public TbRangeSliderDriver RangeSlider(string label) =>
        new(() => Field(label, "input[type=range][data-part=start-thumb]"));

    /// <summary>The <c>TbRangeSlider</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbRangeSliderDriver RangeSlider(Func<IElement> field) => At<TbRangeSliderDriver>(field);

    /// <summary>The <c>TbAutocomplete</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbAutocompleteDriver Autocomplete(string label) =>
        new(() => Field(label, ".tb-autocomplete input[data-part=input]"), _findAll, _scripts);

    /// <summary>The <c>TbAutocomplete</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbAutocompleteDriver Autocomplete(Func<IElement> field) => At<TbAutocompleteDriver>(field);

    /// <summary>The <c>TbMentionInput</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbMentionInputDriver MentionInput(string label) =>
        new(() => Field(label, ".tb-mention-input__input"), _findAll, _scripts);

    /// <summary>The <c>TbMentionInput</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbMentionInputDriver MentionInput(Func<IElement> field) => At<TbMentionInputDriver>(field);

    /// <summary>The <c>TbCascader</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbCascaderDriver Cascader(string label) =>
        new(() => Field(label, ".tb-cascader input[data-part=input]"), _findAll);

    /// <summary>The <c>TbCascader</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbCascaderDriver Cascader(Func<IElement> field) => At<TbCascaderDriver>(field);

    /// <summary>The <c>TbColorPicker</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbColorPickerDriver ColorPicker(string label) =>
        new(() => Field(label, ".tb-color-picker input[data-part=input]"));

    /// <summary>The <c>TbColorPicker</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbColorPickerDriver ColorPicker(Func<IElement> field) => At<TbColorPickerDriver>(field);

    /// <summary>The <c>TbFileUpload</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbFileUploadDriver FileUpload(string label) =>
        new(() => Field(label, "input[type=file][data-part=input]"), _scripts);

    /// <summary>The <c>TbFileUpload</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbFileUploadDriver FileUpload(Func<IElement> field) => At<TbFileUploadDriver>(field);

    /// <summary>The open dialog with this title, or the only open dialog when no title is given: a <c>TbDialog</c> or
    /// <c>TbDrawer</c>, or one from <c>IDialogService</c> such as a confirm. A dialog from the service renders in the
    /// <c>DialogHost</c> that <c>TbRoot</c> holds, so look for it in the markup of the component that renders the
    /// host.</summary>
    public TbDialogDriver Dialog(string? title = null) => new(title, _findAll, _scripts);

    /// <summary>The open <c>TbLightbox</c> with this title, or the only open one when no title is given.</summary>
    public TbLightboxDriver Lightbox(string? title = null) => new(Dialog(title));

    /// <summary>The <c>TbTagInput</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbTagInputDriver TagInput(string label) =>
        new(() => Field(label, "input[data-part=input].tb-tag-input__input"));

    /// <summary>The <c>TbTagInput</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbTagInputDriver TagInput(Func<IElement> field) => At<TbTagInputDriver>(field);

    /// <summary>The <c>TbCalendar</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbCalendarDriver Calendar(string label) => new(() => Field(label, ".tb-calendar"));

    /// <summary>The <c>TbCalendar</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbCalendarDriver Calendar(Func<IElement> field) => At<TbCalendarDriver>(field);

    /// <summary>The <c>TbSignaturePad</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbSignaturePadDriver SignaturePad(string label) => new(() =>
        _findAll(".tb-signature-pad").Where(pad => pad.QuerySelector(":scope > [data-part=label]") is { } named
            && LabelText(named) == label).ToList() is [var pad]
            ? pad : throw new InvalidOperationException($"No signature pad is labeled \"{label}\"."));

    /// <summary>The <c>TbSignaturePad</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbSignaturePadDriver SignaturePad(Func<IElement> field) => At<TbSignaturePadDriver>(field);

    /// <summary>The <c>TbRichTextEditor</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbRichTextEditorDriver RichTextEditor(string label) =>
        new(() => Field(label, "[role=textbox][contenteditable]"), _findAll, _scripts);

    /// <summary>The <c>TbRichTextEditor</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbRichTextEditorDriver RichTextEditor(Func<IElement> field) => At<TbRichTextEditorDriver>(field);

    /// <summary>The <c>TbTour</c> on the page; a page shows one tour at a time.</summary>
    public TbTourDriver Tour() => new(() => _findAll(".tb-tour"));

    /// <summary>The <c>TbMarkdownEditor</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbMarkdownEditorDriver MarkdownEditor(string label) =>
        new(() => Field(label, "textarea.tb-markdown-editor__input"));

    /// <summary>The <c>TbMarkdownEditor</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbMarkdownEditorDriver MarkdownEditor(Func<IElement> field) => At<TbMarkdownEditorDriver>(field);

    /// <summary>The <c>TbTimePicker</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbTimePickerDriver TimePicker(string label) => new(() => Field(label, "input[data-part=input]"));

    /// <summary>The <c>TbTimePicker</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbTimePickerDriver TimePicker(Func<IElement> field) => At<TbTimePickerDriver>(field);

    /// <summary>The <c>TbDatePicker</c> with this label, or with this <c>AriaLabel</c> when it has no label.</summary>
    public TbDatePickerDriver DatePicker(string label) =>
        new(() => Field(label, "input[data-format]", "input[type=date][data-static]:not(.tb-calendar__input)"));

    /// <summary>The <c>TbDatePicker</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbDatePickerDriver DatePicker(Func<IElement> field) => At<TbDatePickerDriver>(field);

    /// <summary>The <c>TbDateTimePicker</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbDateTimePickerDriver DateTimePicker(string label) =>
        new(() => Field(label, "[role=group][data-format]:has([data-part=time-input])",
            "input[type=datetime-local][data-static]"));

    /// <summary>The <c>TbDateTimePicker</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbDateTimePickerDriver DateTimePicker(Func<IElement> field) => At<TbDateTimePickerDriver>(field);

    /// <summary>The <c>TbDateRangePicker</c> with this label, or with this <c>AriaLabel</c> when it has no label.
    /// </summary>
    public TbDateRangePickerDriver DateRangePicker(string label) =>
        new(() => Field(label, "[role=group][data-format]:has([data-part=end-input])"));

    /// <summary>The <c>TbDateRangePicker</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbDateRangePickerDriver DateRangePicker(Func<IElement> field) => At<TbDateRangePickerDriver>(field);

    /// <summary>The <c>TbPagination</c> with this accessible name, or the only one in the markup when no name is
    /// given.</summary>
    public TbPaginationDriver Pagination(string? name = null) => new(() =>
    {
        var navs = _findAll("nav[data-page-count]")
            .Where(nav => name is null || Choices.AriaLabel(nav) == name).ToList();
        return navs.Count == 1 ? navs[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one pagination, found {navs.Count}; name the one to use."
                : $"No pagination is named \"{name}\".");
    });

    /// <summary>The <c>TbBreadcrumbs</c> with this accessible name, or the only one in the markup when no name is
    /// given.</summary>
    public TbBreadcrumbsDriver Breadcrumbs(string? name = null) => new(() =>
    {
        var trails = _findAll("nav.tb-breadcrumbs")
            .Where(nav => name is null || Choices.AriaLabel(nav) == name).ToList();
        return trails.Count == 1 ? trails[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one breadcrumb trail, found {trails.Count}; name the one to use."
                : $"No breadcrumb trail is named \"{name}\".");
    }, _scripts);

    /// <summary>The <c>TbStepper</c> with this accessible name, or the only one in the markup when no name is
    /// given.</summary>
    public TbStepperDriver Stepper(string? name = null) => new(() =>
    {
        var steppers = _findAll("ol[data-part=stepper]")
            .Where(stepper => name is null || Choices.AriaLabel(stepper) == name).ToList();
        return steppers.Count == 1 ? steppers[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one stepper, found {steppers.Count}; name the one to use."
                : $"No stepper is named \"{name}\".");
    });

    /// <summary>The <c>TbForm</c> with this accessible name, or the only one in the markup when no name is given.
    /// </summary>
    public TbFormDriver Form(string? name = null) => new(() =>
    {
        var forms = _findAll("form.tb-form").Where(form => name is null || name == (Choices.AriaLabel(form)
            ?? (_findAll($"[id='{form.GetAttribute("aria-labelledby")}']").SingleOrDefault() is { } heading
                ? Choices.NameOf(heading) : null)))
            .ToList();
        return forms.Count == 1 ? forms[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one form, found {forms.Count}; name the one to use."
                : $"No form is named \"{name}\".");
    });

    /// <summary>The <c>TbAccordionItem</c>, in an accordion or on its own, whose header reads this: its full name, or,
    /// when the header shows a badge, any run of text in its title outside the badge, such as the title beside a
    /// count.</summary>
    public TbAccordionItemDriver AccordionItem(string header) => new(header, _findAll);

    /// <summary>The <c>TbAccordionItem</c> that <paramref name="item"/> finds, given the item or its header's button,
    /// such as one with custom <c>TitleContent</c> and an id: <c>cut.Tb().AccordionItem(() =&gt; cut.Find("#gear"))</c>.
    /// The element is found again each time, as with <see cref="Within"/>.</summary>
    public TbAccordionItemDriver AccordionItem(Func<IElement> item) => new(item, _findAll);

    /// <summary>The <c>TbAlert</c> whose text contains this, ignoring case and treating any run of whitespace as one
    /// space.</summary>
    public TbAlertDriver Alert(string text) => new(() =>
    {
        var alerts = _findAll(".tb-alert").Where(alert => Notices.Collapsed(alert.TextContent)
            .Contains(Notices.Collapsed(text), StringComparison.OrdinalIgnoreCase)).ToList();
        return alerts.Count == 1 ? alerts[0] : throw new InvalidOperationException(alerts.Count == 0
            ? $"No alert shows \"{text}\"." : $"{alerts.Count} alerts show \"{text}\".");
    });

    /// <summary>Every <c>TbAlert</c>'s message, in page order, as <c>Alert(text).Text</c> reads each.</summary>
    public IReadOnlyList<string> Alerts => [.. _findAll(".tb-alert").Select(Notices.Message)];

    /// <summary>The <c>TbBanner</c> with this accessible name (its <c>Title</c>, or its <c>AriaLabel</c> when it has
    /// no title), or the only one in the markup when no name is given.</summary>
    public TbBannerDriver Banner(string? name = null) => new(() => Only(_findAll("section.tb-banner")
        .Where(banner => name is null || (banner.GetAttribute("aria-labelledby") is { } id
            ? (banner.QuerySelector($"[id='{id}']") is { } title ? Choices.NameOf(title) : null)
            : Choices.AriaLabel(banner)) == name)
        .ToList(), "banner", name));

    /// <summary>The <c>TbChat</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is given.
    /// </summary>
    public TbChatDriver Chat(string? name = null) => new(() => Only(_findAll("section.tb-chat")
        .Where(chat => name is null || Choices.AriaLabel(chat) == name).ToList(), "chat", name), _scripts);

    /// <summary>The <c>TbAiPrompt</c> with this <c>Label</c>, or the only one in the markup when no label is given.
    /// </summary>
    public TbAiPromptDriver AiPrompt(string? label = null) => new(() => Only(_findAll("section.tb-ai-prompt")
        .Where(prompt => label is null
            || Choices.NameOf(prompt.QuerySelector(":scope > [data-part=composer] > [data-part=label]")!) == label)
        .ToList(), "AI prompt", label), _scripts);

    /// <summary>The <c>TbChart</c> with this <c>Title</c> or <c>AriaLabel</c>, or the only one in the markup when no
    /// name is given.</summary>
    public TbChartDriver Chart(string? name = null) => new(() => Only(_findAll("figure.tb-chart")
        .Where(chart => name is null || name == (Choices.AriaLabel(chart)
            ?? (chart.QuerySelector(":scope > [data-part=title]") is { } title ? Choices.NameOf(title) : null)))
            .ToList(), "chart", name), _scripts);

    /// <summary>The <c>TbPieChart</c> with this <c>Title</c> or <c>AriaLabel</c>, or the only one in the markup when
    /// no name is given.</summary>
    public TbPieChartDriver PieChart(string? name = null) => new(() => Only(_findAll("figure.tb-pie")
        .Where(chart => name is null || name == (Choices.AriaLabel(chart)
            ?? (chart.QuerySelector(":scope > [data-part=title]") is { } title ? Choices.NameOf(title) : null)))
            .ToList(), "pie chart", name),
        _scripts);

    /// <summary>The <c>TbCarousel</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbCarouselDriver Carousel(string? name = null) => new(() => Only(_findAll("section.tb-carousel")
        .Where(carousel => name is null || Choices.AriaLabel(carousel) == name).ToList(), "carousel", name));

    /// <summary>The <c>TbVirtualList</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbVirtualListDriver VirtualList(string? name = null) => new(() =>
    {
        var lists = _findAll(".tb-virtual-list[data-part=feed]")
            .Where(list => name is null || Choices.AriaLabel(list) == name).ToList();
        return lists.Count == 1 ? lists[0]
            : throw new InvalidOperationException(name is not null
                ? lists.Count == 0 ? $"No virtual list is named \"{name}\"."
                    : $"Expected one virtual list named \"{name}\", found {lists.Count}."
                : lists.Count == 0 ? "No virtual list is in the markup."
                : $"Expected one virtual list, found {lists.Count}; name the one to use.");
    });

    /// <summary>The <c>TbChip</c> whose text is this.</summary>
    public TbChipDriver Chip(string text) => new(() => ChipParts.Find(_findAll(".tb-chip"), text), _scripts);

    /// <summary>The <c>TbChipGroup</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbChipGroupDriver ChipGroup(string? name = null) => new(() => Only(_findAll(".tb-chip-group")
        .Where(group => name is null || Choices.AriaLabel(group) == name).ToList(), "chip group", name),
        _scripts);

    /// <summary>The <c>TbButton</c> or <c>TbIconButton</c> with this accessible name, a button or a link.</summary>
    public TbButtonDriver Button(string name) => new(() =>
    {
        var all = _findAll("button.tb-button, a.tb-button");
        var buttons = all.Where(button => Choices.NameOf(button) == name).ToList();
        return buttons.Count == 1 ? buttons[0] : throw new InvalidOperationException(buttons.Count == 0
            ? $"No button is named \"{name}\".{Choices.Present("buttons", "named", all.Select(Choices.NameOf))}"
                + PopoverTriggerHint(name)
            : $"{buttons.Count} buttons are named \"{name}\".");
    }, _scripts);

    // A popover's own Trigger can be a plain button, which Button doesn't find.
    private string PopoverTriggerHint(string name) =>
        _findAll("[data-part=trigger][aria-haspopup=dialog]").Any(trigger => Choices.NameOf(trigger) == name)
            ? $" The popover trigger named \"{name}\" isn't a TbButton; use Popover(\"{name}\") to open it." : "";

    /// <summary>The <c>TbLink</c> with this accessible name, a link or, without an address, a button.</summary>
    public TbLinkDriver Link(string name) => new(() =>
    {
        var all = _findAll("a.tb-link, button.tb-link");
        var links = all.Where(link => Choices.NameOf(link) == name).ToList();
        return links.Count == 1 ? links[0] : throw new InvalidOperationException(links.Count == 0
            ? $"No link is named \"{name}\".{Choices.Present("links", "named", all.Select(Choices.NameOf))}"
            : $"{links.Count} links are named \"{name}\".");
    }, _scripts);

    /// <summary>The <c>TbNavMenu</c> in the navigation landmark with this name, or the only one in the markup when no
    /// name is given. While a <c>TbAppShell</c>'s drawer is open, the menu in the drawer is the one found, and
    /// otherwise the menu beside the page rather than the one in the shell's bar along the bottom.</summary>
    public TbNavMenuDriver NavMenu(string? name = null) => new(() =>
    {
        var menus = _findAll("ul.tb-nav-menu").Where(menu => name is null
            || menu.Closest("nav, [role=navigation]") is { } landmark && name == (Choices.AriaLabel(landmark)
                ?? (_findAll($"[id='{landmark.GetAttribute("aria-labelledby")}']").SingleOrDefault() is { } named
                    ? Choices.NameOf(named) : null))).ToList();
        // An app shell's open drawer holds a second copy of its menu, the one a user sees on a narrow window.
        var drawn = menus.Where(menu => menu.Closest("dialog[data-part=dialog]") is not null).ToList();
        menus = drawn.Count == 1 ? drawn : menus;
        // The markup holds the shell's bar along the bottom too, which only a narrow window shows.
        var beside = menus.Where(menu => menu.Closest("[data-part=bottom-navigation]") is null).ToList();
        menus = beside.Count == 1 ? beside : menus;
        return menus.Count == 1 ? menus[0] : throw new InvalidOperationException(name is null
            ? $"Expected one nav menu, found {menus.Count}; name the one to use by its navigation landmark."
            : $"Expected one nav menu in a navigation landmark named \"{name}\", found {menus.Count}.");
    }, _scripts);

    /// <summary>The <c>TbSpeechToText</c> whose button has this <c>Label</c>, such as "Dictate".</summary>
    public TbSpeechToTextDriver SpeechToText(string label) => new(() =>
    {
        var buttons = _findAll(".tb-speech-to-text [data-part=button]")
            .Where(button => Choices.AriaLabel(button) == label).ToList();
        return buttons.Count == 1 ? buttons[0] : throw new InvalidOperationException(buttons.Count == 0
            ? $"No dictation button is labeled \"{label}\"."
            : $"{buttons.Count} dictation buttons are labeled \"{label}\".");
    }, _scripts);

    /// <summary>The <c>TbText</c> with <c>ShowFullText</c> or <c>MaxLength</c> whose whole text is this.</summary>
    public TbTextDriver Text(string text) => new(() =>
    {
        var texts = _findAll(".tb-text").Where(element => TbTextDriver.FullTextOf(element) == text).ToList();
        return texts.Count == 1 ? texts[0] : throw new InvalidOperationException(texts.Count == 0
            ? $"No text with ShowFullText or MaxLength reads \"{text}\"."
            : $"{texts.Count} texts read \"{text}\".");
    }, _scripts);

    /// <summary>The <c>TbSmartPaste</c> whose button has this <c>Label</c>, or the only one when no label is given.
    /// </summary>
    public TbSmartPasteDriver SmartPaste(string? label = null) => new(() => Only(_findAll(".tb-smart-paste")
        .Where(paste => label is null
            || Choices.NameOf(paste.QuerySelector("[data-part=button] [data-part=label]")!) == label)
        .ToList(), "smart paste button", label), _findAll);

    /// <summary>The only <c>TbDescriptionList</c> in the scope, leaving out one inside another's value;
    /// <see cref="Within"/> tells several apart.</summary>
    public TbDescriptionListDriver DescriptionList() => new(() =>
    {
        var lists = _findAll(".tb-description-list");
        return Only([.. lists.Where(list => !lists.Any(outer => outer != list && outer.Contains(list)))],
            "description list", null, takesName: false);
    });

    /// <summary>The <c>TbStatistic</c> with this <c>Label</c>, such as "Revenue".</summary>
    public TbStatisticDriver Statistic(string label) => new(() => Only([.. _findAll(".tb-statistic").Where(statistic =>
        Notices.Collapsed(statistic.QuerySelector(":scope > [data-part=label]")!.TextContent) == label)],
        "statistic", label));

    /// <summary>The <c>TbBadge</c> with this <c>Label</c> while it shows, or on the button or link with this
    /// accessible name whether it shows or not; the only one in the scope when no name is given.</summary>
    public TbBadgeDriver Badge(string? name = null) => new(() => Only([.. _findAll(".tb-badge-host").Where(host =>
        name is null || host.QuerySelector(":scope > [data-part=badge] > .tb-visually-hidden")?.TextContent == name
        || host.QuerySelectorAll("button, a").Any(marked => marked.Closest("[data-part=badge]") is null
            && Choices.NameOf(marked) == name))],
        "badge", name));

    /// <summary>The <c>TbEmptyState</c> with this title, such as "No trails saved yet", or the only one when none is
    /// given.</summary>
    public TbEmptyStateDriver EmptyState(string? title = null) => new(() => Only([.. _findAll(".tb-empty-state")
        .Where(state => title is null
            || Notices.Collapsed(state.QuerySelector(":scope > [data-part=title]")!.TextContent) == title)],
        "empty state", title));

    /// <summary>The only <c>TbRatingDisplay</c> in the scope; <see cref="Within"/> tells several apart.</summary>
    public TbRatingDisplayDriver RatingDisplay() =>
        new(() => Only([.. _findAll(".tb-rating-display")], "rating display", null, takesName: false));

    /// <summary>The <c>TbValidationSummary</c> in the scope, which shows only while its form has messages.</summary>
    public TbValidationSummaryDriver ValidationSummary() => new(() => _findAll(".tb-validation-summary"));

    /// <summary>The <c>TbCopyButton</c> with these words, its <c>Labels.Copy</c>, such as "Copy", or the only one
    /// when none are given.</summary>
    public TbCopyButtonDriver CopyButton(string? label = null) => new(() => Only(_findAll(".tb-copy-button")
        .Where(button => label is null || button.GetAttribute("data-label") == label).ToList(), "copy button", label),
        _scripts);

    /// <summary>The <c>TbAsyncContent</c> with this <c>Label</c>, such as "groups", or the only one when no label is
    /// given.</summary>
    public TbAsyncContentDriver AsyncContent(string? label = null) => new(() => Only(_findAll(".tb-async-content")
        .Where(region => label is null || region.GetAttribute("data-label") == label).ToList(),
        "async content region", label), _scripts);

    /// <summary>The <c>TbErrorBoundary</c> that shows its message, which it does once it has caught an error; the only
    /// one in the scope. <see cref="Within"/> tells several apart.</summary>
    public TbErrorBoundaryDriver ErrorBoundary() =>
        new(() => Only([.. _findAll(".tb-error-boundary")], "error boundary showing its message", null,
            takesName: false));

    /// <summary>The <c>TbInPlaceEditor</c> with this <c>Label</c>.</summary>
    public TbInPlaceEditorDriver InPlaceEditor(string label) => new(() =>
    {
        var editors = _findAll(".tb-in-place-editor").Where(editor =>
            editor.QuerySelector("[data-part=label]") is { } named && Choices.NameOf(named) == label).ToList();
        return editors.Count == 1 ? editors[0] : throw new InvalidOperationException(editors.Count == 0
            ? $"No in-place editor is labeled \"{label}\"."
            : $"{editors.Count} in-place editors are labeled \"{label}\".");
    });

    /// <summary>The page's <c>TbBackToTop</c>.</summary>
    public TbBackToTopDriver BackToTop() => new(() =>
    {
        var buttons = _findAll(".tb-back-to-top").ToList();
        return buttons.Count == 1 ? buttons[0] : throw new InvalidOperationException(buttons.Count == 0
            ? "No back to top button is on the page."
            : $"{buttons.Count} back to top buttons are on the page.");
    });

    /// <summary>The <c>TbInsertDivider</c> whose insert button has this <c>Label</c>.</summary>
    public TbInsertDividerDriver InsertDivider(string label) => new(() =>
    {
        var dividers = _findAll(".tb-insert-divider").Where(divider =>
            Choices.AriaLabel(divider.QuerySelector("[data-part=insert]")) == label).ToList();
        return dividers.Count == 1 ? dividers[0] : throw new InvalidOperationException(dividers.Count == 0
            ? $"No insert divider is labeled \"{label}\"."
            : $"{dividers.Count} insert dividers are labeled \"{label}\".");
    });

    /// <summary>The <c>TbToolbar</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbToolbarDriver Toolbar(string? name = null) => new(() => Only(_findAll(".tb-toolbar[role=toolbar]")
        .Where(toolbar => name is null || Choices.AriaLabel(toolbar) == name).ToList(), "toolbar", name));

    /// <summary>The <c>TbRibbon</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbRibbonDriver Ribbon(string? name = null) => new(() => Only(_findAll(".tb-ribbon")
        .Where(ribbon => name is null
            || Choices.AriaLabel(ribbon.QuerySelector(":scope > .tb-tabs > [role=tablist]")) == name)
        .ToList(), "ribbon", name), _findAll, _scripts);

    // A helper that takes no name, such as DescriptionList(), points at Within to pick one of several.
    private static IElement Only(List<IElement> found, string kind, string? name, bool takesName = true) =>
        found.Count switch
        {
            1 => found[0],
            0 => throw new InvalidOperationException(name is null ? $"No {kind} is in the markup."
                : $"No {kind} is named \"{name}\"."),
            _ => throw new InvalidOperationException(name is not null ? $"{found.Count} {kind}s are named \"{name}\"."
                : takesName ? $"Expected one {kind}, found {found.Count}; name the one to use."
                : $"Expected one {kind}, found {found.Count}; scope it with Within to pick one."),
        };

    /// <summary>The <c>TbTooltip</c> around the button or link with this accessible name.</summary>
    public TbTooltipDriver Tooltip(string trigger) => new(() =>
    {
        var controls = _findAll(".tb-tooltip-anchor button, .tb-tooltip-anchor a[href]")
            .Where(control => Choices.NameOf(control) == trigger).ToList();
        return controls.Count == 1 ? controls[0].Closest(".tb-tooltip-anchor")! : throw new InvalidOperationException(
            controls.Count == 0 ? $"No tooltip's trigger is named \"{trigger}\"."
                : $"{controls.Count} tooltips' triggers are named \"{trigger}\".");
    });

    /// <summary>The <c>TbTooltip</c> around the element <paramref name="trigger"/> finds, such as a chip or an icon
    /// that isn't a button or link: <c>cut.Tb().Tooltip(() =&gt; cut.Find("#permit"))</c>. The element is found again
    /// each time, as with <see cref="Within"/>.</summary>
    public TbTooltipDriver Tooltip(Func<IElement> trigger) => new(() =>
        trigger().ParentElement?.Closest(".tb-tooltip-anchor")
        ?? throw new InvalidOperationException("The element isn't inside a tooltip's anchor."));

    /// <summary>The <c>TbPopconfirm</c> whose trigger has this name.</summary>
    public TbPopconfirmDriver Popconfirm(string trigger) => new(trigger, _findAll);

    /// <summary>The toasts from <c>IToastService</c>, which the rendered <c>TbRoot</c> shows.</summary>
    public TbToastsDriver Toasts => new(_findAll, _scripts);
    /// <summary>The <c>TbPopover</c> whose trigger has this name, or, for a popover without a trigger, whose panel
    /// does.</summary>
    public TbPopoverDriver Popover(string trigger) => new(trigger, _findAll, _scripts);

    /// <summary>The <c>TbMenu</c> whose trigger has this name.</summary>
    public TbMenuDriver Menu(string trigger) => new(trigger, _findAll, _scripts);

    /// <summary>The open <c>TbHotkeysHelp</c>.</summary>
    public TbHotkeysHelpDriver HotkeysHelp() =>
        new(() => Only(_findAll("dialog.tb-hotkeys-help").ToList(), "open hotkeys help", null, takesName: false));

    /// <summary>The <c>TbMenubar</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is given.
    /// </summary>
    public TbMenubarDriver Menubar(string? name = null) => new(() => Only(_findAll("[role=menubar].tb-menubar")
        .Where(bar => name is null || Choices.AriaLabel(bar) == name).ToList(), "menubar", name), _scripts);

    /// <summary>The <c>TbHotkey</c> with these keys, written as its <c>Keys</c> are, such as <c>"Mod+S"</c>, or one of
    /// its alternates.</summary>
    public TbHotkeyDriver Hotkey(string keys) => new(() =>
    {
        // The marker holds the chords as the hotkey reads them, without spaces around a plus sign.
        var chords = string.Join(' ', KeyShortcut.Chords(keys));
        var hotkeys = _findAll("[data-part=hotkey]").Where(hotkey => hotkey.GetAttribute("data-keys") is { } listed
            && (listed == chords || listed.Split(' ').Contains(chords))).ToList();
        return hotkeys.Count == 1 ? hotkeys[0]
            : throw new InvalidOperationException($"Expected one hotkey with the keys \"{keys}\", found "
                + $"{hotkeys.Count}; write the keys as its Keys are, or use Within when several match.");
    });

    /// <summary>The <c>TbContextMenu</c> whose menu has this <c>AriaLabel</c>, or the only one in the markup when no
    /// name is given.</summary>
    public TbContextMenuDriver ContextMenu(string? name = null) => new(() =>
    {
        var targets = _findAll(".tb-context-menu[data-part=target]")
            .Where(target => name is null || Choices.AriaLabel(TbContextMenuDriver.Menu(target)) == name)
            .ToList();
        return targets.Count == 1 ? targets[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one context menu, found {targets.Count}; name the one to use."
                : $"Expected one context menu named \"{name}\", found {targets.Count}.");
    }, _scripts);

    /// <summary>The <c>TbTabs</c> with this accessible name, or the only tabs in the markup when no name is given.
    /// </summary>
    public TbTabsDriver Tabs(string? name = null) => new(() =>
    {
        // With no name, only outer tab lists count, so tabs nested in a panel don't make the lookup ambiguous. A
        // panel outside the scope doesn't count, so the helpers scoped to a panel find the tabs in it.
        var panels = _findAll("[role=tabpanel]");
        var lists = _findAll("[role=tablist]").Where(list => name is null
            ? !panels.Any(panel => panel.Contains(list)) : Choices.AriaLabel(list) == name).ToList();
        return lists.Count == 1 ? lists[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one tab list, found {lists.Count}; name the one to use."
                : $"No tab list is named \"{name}\".");
    }, _findAll, _scripts);

    /// <summary>The <c>TbTreeSelect</c> or <c>TbMultiTreeSelect</c> with this label, or with this <c>AriaLabel</c>
    /// when it has no label.</summary>
    public TbTreeSelectDriver TreeSelect(string label) =>
        new(() => Field(label, ".tb-tree-select__trigger"), _findAll);

    /// <summary>The <c>TbTreeSelect</c> or <c>TbMultiTreeSelect</c> that <paramref name="field"/> finds, as for
    /// <see cref="TextField(Func{IElement})"/>.</summary>
    public TbTreeSelectDriver TreeSelect(Func<IElement> field) => At<TbTreeSelectDriver>(field);

    /// <summary>The <c>TbTreeView</c> with this accessible name, or the only tree in the markup when no name is given.
    /// </summary>
    public TbTreeDriver Tree(string? name = null) => new(() =>
    {
        var trees = _findAll(".tb-tree").Where(tree => name is null || Choices.AriaLabel(tree) == name)
            .ToList();
        return trees.Count == 1 ? trees[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one tree, found {trees.Count}; name the one to use."
                : $"No tree is named \"{name}\".");
    }, _scripts, _findAll);

    /// <summary>The <c>TbDataGrid</c> whose table has this accessible name, or the only grid in the markup when no
    /// name is given.</summary>
    public TbGridDriver Grid(string? name = null) => new(_findAll, () =>
    {
        var tables = _findAll("[data-part=grid] table")
            .Where(table => name is null || Choices.AriaLabel(table) == name).ToList();
        return tables.Count == 1 ? tables[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one data grid, found {tables.Count}; name the one to use."
                : $"No data grid is named \"{name}\".");
    }, _scripts);

    /// <summary>The <c>TbCommandPalette</c> with this label, or the only one in the markup when no label is given.
    /// </summary>
    public TbCommandPaletteDriver CommandPalette(string? name = null) => new(() =>
    {
        var markers = _findAll("[data-command-palette]")
            .Where(marker => name is null || marker.GetAttribute("data-command-palette") == name).ToList();
        return markers.Count == 1 ? markers[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one command palette, found {markers.Count}; name the one to use."
                : $"No command palette is named \"{name}\".");
    }, _findAll);

    /// <summary>The <c>TbKanban</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is given.
    /// </summary>
    public TbKanbanDriver Kanban(string? name = null) => new(() => Only(_findAll("section.tb-kanban")
        .Where(board => name is null || Choices.AriaLabel(board) == name).ToList(), "Kanban board", name),
        _findAll, _scripts);

    /// <summary>The <c>TbSortable</c> with this label, or the only one in the markup when no label is given.
    /// </summary>
    public TbSortableDriver Sortable(string? name = null) => new(() =>
    {
        var lists = _findAll("[data-part=list][data-sortable]")
            .Where(list => name is null || Choices.AriaLabel(list) == name).ToList();
        return lists.Count == 1 ? lists[0]
            : throw new InvalidOperationException(name is null
                ? $"Expected one sortable list, found {lists.Count}; name the one to use."
                : $"No sortable list is named \"{name}\".");
    }, _findAll, _scripts);

    /// <summary>The <c>TbScheduler</c> with this <c>AriaLabel</c>, or the only one in the markup when no name is
    /// given.</summary>
    public TbSchedulerDriver Scheduler(string? name = null) => new(() => Only([.. _findAll("[role=group].tb-scheduler")
        .Where(scheduler => name is null || Choices.AriaLabel(scheduler) == name)], "scheduler", name), _scripts);

    /// <summary>The <c>TbDropZone</c> with this <c>Label</c>, such as "Trash".</summary>
    public TbDropZoneDriver DropZone(string label) => new(() => Only([.. _findAll(".tb-drop-zone")
        .Where(zone => Choices.AriaLabel(zone) == label)], "drop zone", label), _findAll, _scripts);

    // A field's label names its control by for or aria-labelledby; a required field's label ends with an asterisk. A
    // field with no label, such as one editing a grid's cell, is named by its aria-label, or by any one of the
    // elements its own aria-labelledby names, as Playwright's GetByLabel finds it too.
    private IElement Field(string label, params string[] controls)
    {
        // A label for an id names that element, as in a browser, such as a TbLabel's beside its field.
        var all = _findAll("label[data-part=label], label[for]");
        var labels = all.Where(element => LabelText(element) == label).ToList();
        var candidates = _findAll(string.Join(", ", controls));
        var unlabeled = labels.Count > 0 ? [] : candidates.Where(control =>
            Choices.AriaLabel(control) == label || Choices.Labels(control).Contains(label)).ToList();
        if (unlabeled is [var found])
        {
            return found;
        }

        if (labels.Count == 0)
        {
            throw new InvalidOperationException(unlabeled.Count > 1
                ? $"{unlabeled.Count} fields are labeled \"{label}\"."
                : $"No field is labeled \"{label}\"." + Choices.Present("fields", "labeled", all.Select(LabelText)
                    .Concat(candidates.SelectMany(control =>
                        Choices.Labels(control).Prepend(Choices.AriaLabel(control) ?? "")))));
        }

        var named = labels.Select(ControlOf).OfType<IElement>().ToList();
        if (named.Count == 0)
        {
            throw new InvalidOperationException($"The label \"{label}\" names no control a browser labels. A label's "
                + "for names only an input, select, textarea or button; name another control, such as a combobox, "
                + "with aria-labelledby and the label's id.");
        }

        // A slider or checkbox can share the label, so only the fields of the kind asked for count.
        var fields = named.Where(control => controls.Any(control.Matches)).ToList();
        return fields.Count switch
        {
            1 => fields[0],
            0 => throw new InvalidOperationException(labels.Count == 1
                ? $"The field labeled \"{label}\" isn't the kind asked for."
                : $"None of the {labels.Count} fields labeled \"{label}\" is the kind asked for."),
            _ => throw new InvalidOperationException($"{fields.Count} fields are labeled \"{label}\"."),
        };
    }

    // The field the function finds, by the selector All uses for its kind, so the parts of other fields don't count.
    private TDriver At<TDriver>(Func<IElement> field)
    {
        var (selector, create) = Kinds[typeof(TDriver)];
        return (TDriver)create(this, () => FieldAt(field, selector));
    }

    // The element itself, such as a field's input found by its id, or the one control of the kind asked for inside it.
    private static IElement FieldAt(Func<IElement> find, string controls)
    {
        var element = find();
        if (element.Matches(controls))
        {
            return element;
        }

        var inside = element.QuerySelectorAll(controls).Where(found => found.Matches(Unowned)).ToList();
        return inside.Count == 1 ? inside[0] : throw new InvalidOperationException(inside.Count == 0
            ? "The element given isn't a field of the kind asked for, and holds none."
            : $"The element given holds {inside.Count} fields of the kind asked for.");
    }

    // A checkbox's label holds its input. A label's for names only what a browser labels, not a div with a role.
    private IElement? ControlOf(IElement label) => label.GetAttribute("for") is { Length: > 0 } target
        ? _findAll($"[id='{target}']").FirstOrDefault(element => element.Matches(Labelable))
        : _findAll($"[aria-labelledby~='{label.Id}']").FirstOrDefault() ?? label.QuerySelector("input");

    // A group is named by the text in its legend, not the info button beside it.
    private IElement Group(string label, string selector)
    {
        var groups = _findAll(selector).Where(group =>
            group.QuerySelector(":scope > legend[data-part=label] > span") is { } name && LabelText(name) == label)
            .ToList();
        return groups.Count == 1 ? groups[0] : throw new InvalidOperationException(groups.Count == 0
            ? $"No group is labeled \"{label}\"." : $"{groups.Count} groups are labeled \"{label}\".");
    }

    private const string Labelable = "input:not([type=hidden]), select, textarea, button, meter, output, progress";

    private static string LabelText(IElement label) => Choices.ContentNameOf(label).TrimEnd('*').Trim();
}

/// <summary>A <c>TbSelect</c> or <c>TbMultiSelect</c>, found by its label.</summary>
public sealed class TbSelectDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbSelectDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
        : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The options' names, in order, leaving out a static select's placeholder, the extra option it adds to
    /// keep a value that matches no option, and the message an empty list shows. An option with content of its own is
    /// named by its <c>Text</c>. After <see cref="SearchAsync"/>, it leaves out the options the box hides.</summary>
    public IReadOnlyList<string> Options => ShownOptions().Select(Choices.NameOf).ToList();

    /// <summary>The option with this name, whether it's disabled and chosen, and the group it's in. Throws if no option
    /// or more than one option has this name.</summary>
    public OptionInfo Option(string name) => Choices.Describe(OptionElements(), name);

    /// <summary>The name of the select's value, as a screen reader hears it, or null while it shows its placeholder. A
    /// multiple select's chosen options are joined with ", ", ending with the count of those <c>MaxShown</c> leaves
    /// out.</summary>
    public string? Text
    {
        get
        {
            var control = _find();
            var shown = control.TagName == "SELECT" ? control.QuerySelectorAll("option[selected]:not([value=''])")
                : control.QuerySelectorAll("[data-part=value], [data-part=chip], [data-part=more]");
            var texts = shown.Select(Choices.NameOf).ToList();
            return texts.Count > 0 ? string.Join(", ", texts) : null;
        }
    }

    /// <summary>Chooses the options with these names, as clicking them does: the one option of a select, or each one
    /// not yet chosen in a multiple select, keeping what is already chosen. On a static page the select is a native
    /// one that posts with its form, so this throws, as it does for a disabled or read-only select, or a disabled
    /// option. As in a browser, the list is opened before each option if it's closed, so the app's
    /// <c>OpenChanged</c> runs. A multiple select's list that was open before the call stays open; otherwise the
    /// list is closed once they're chosen.</summary>
    public async Task ChooseAsync(params string[] options) => await SetChosenAsync(options, choose: true);

    /// <summary>The names of the selected options, in order. A list of more than 100 options shows only those in
    /// view, so for one that long this throws; read <see cref="Text"/> instead. With a <c>Search</c>, it lists
    /// only the chosen values in the current results.</summary>
    public IReadOnlyList<string> Selected
    {
        get
        {
            var control = _find();
            if (_findAll($"[id='{control.GetAttribute("aria-controls")}'][data-count], "
                    + $"[id='{control.GetAttribute("aria-controls")}'] [data-count]").Count > 0)
            {
                throw new InvalidOperationException(
                    "The list shows only the options in view, so their names can't all be read; read Text instead.");
            }

            // A multiple select's Select all row is an option, but it chooses the others rather than itself.
            return OptionElements().Where(option => !option.Matches("[data-part=select-all]")
                    && (option.GetAttribute("aria-selected") == "true" || option.HasAttribute("selected")))
                .Select(Choices.NameOf).ToList();
        }
    }

    /// <summary>Waits until the selected options are these, in order, as <see cref="Selected"/> reads them, such as
    /// when the app chooses them once a load has finished. Throws once bUnit's wait times out, naming the options last
    /// read.</summary>
    public Task ExpectSelectedAsync(params string[] options) => Retry.UntilAsync(_scripts, () => Selected,
        selected => selected.SequenceEqual(options), "the selected options", Retry.Quoted(options), Retry.Quoted);

    /// <summary>Unchooses the options with these names in a multiple select, as clicking them again does, leaving the
    /// others chosen. A select that takes one option throws; clear it with <see cref="ClearAsync"/>. On a static page,
    /// or when the select or the option is disabled, or the select is read-only, this throws too, as
    /// <see cref="ChooseAsync"/> does. Otherwise it opens and closes the list around the options the same way.
    /// </summary>
    public async Task UnchooseAsync(params string[] options) => await SetChosenAsync(options, choose: false);

    /// <summary>Types the text in the box above the list, as a user does, opening the list first, and waits for the
    /// options: the results of a <c>TbMultiSelect</c>'s <c>Search</c>, or with <c>NewItem</c> the option that adds
    /// the text. Without a <c>Search</c>, the box narrows the options to those whose text holds what was typed,
    /// ignoring case and accents, as the browser does, so <see cref="Options"/> and <see cref="ChooseAsync"/> see
    /// only those until the list closes. Choose one of them next with <see cref="ChooseAsync"/>, which keeps the list
    /// as it is. A select with no box throws.</summary>
    public async Task SearchAsync(string text)
    {
        await OpenAsync();
        // The box sits in the popup the combobox controls, beside the listbox.
        var popup = $"[id='{_find().GetAttribute("aria-controls")}']";
        var filter = _findAll($"{popup} [data-part=filter]").FirstOrDefault() ?? throw new InvalidOperationException(
            "This select has no box to type in; give it Filterable, or a Search or NewItem on a multiple select.");
        var searches = _findAll($"{popup} [role=listbox][data-search]").Count > 0;
        if (!searches)
        {
            _scripts.Typed[_find().Id!] = text.Trim();
        }

        if (_findAll($"{popup} [role=listbox][data-results-for]").Count > 0)
        {
            await filter.InputAsync(new ChangeEventArgs { Value = text });
        }

        if (!searches && IsVirtualized())
        {
            // A long list is filtered on the server, so pass it what was typed, as the browser does.
            var toggle = _scripts.Select(_find().Id);
            await _scripts.InvokeAsync(() => toggle.OnFilter(text.Trim()));
        }
    }

    /// <summary>Types the text in the box above a <c>TbMultiSelect</c>'s list, as <see cref="SearchAsync"/> does, and
    /// chooses the option that adds it as a new value through the select's <c>NewItem</c>, then closes the list. It
    /// throws when the list offers no such option, as when the select has no <c>NewItem</c> or an option already has
    /// that text, and when the option is disabled, as at <c>MaxSelected</c>.</summary>
    public async Task AddAsync(string text)
    {
        await SearchAsync(text);
        var add = _findAll($"[id='{_find().GetAttribute("aria-controls")}'] [data-part=add]").SingleOrDefault()
            ?? throw new InvalidOperationException($"The list offers no option to add \"{text}\": give the select a "
                + "NewItem, and check that no option has that text already.");
        if (Choices.IsDisabled(add))
        {
            throw new InvalidOperationException($"The option that adds \"{text}\" is disabled.");
        }

        await add.ClickAsync(new MouseEventArgs { Detail = 1 });
        if (StillOpen())
        {
            await CloseAsync();
        }
    }

    /// <summary>Whether the select's list is open.</summary>
    public bool IsOpen => _find().HasAttribute("data-open");

    /// <summary>Opens the select's list, as pressing Down on it does, and the app's <c>OpenChanged</c> runs. An open
    /// list is left as it is. A statically rendered, disabled or read-only select throws, since its list can't open.
    /// </summary>
    public async Task OpenAsync() => await SetOpenAsync(true);

    /// <summary>Closes the select's list, as pressing Escape does, and the app's <c>OpenChanged</c> runs. A closed list
    /// is left as it is.</summary>
    public async Task CloseAsync() => await SetOpenAsync(false);

    /// <summary>Clears the select with its clear button, as a user does. A select that isn't <c>Clearable</c>, or has
    /// nothing chosen, shows no clear button, so this throws, as it does on a static page or for a disabled select.
    /// </summary>
    public async Task ClearAsync()
    {
        var control = _find();
        Choices.ThrowIfStaticOrDisabled(control);
        var clear = control.Closest(".tb-field")?.QuerySelector("[data-part=clear]")
            ?? throw new InvalidOperationException(
                "The select shows no clear button; make it Clearable, and choose an option first.");
        await clear.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private async Task SetChosenAsync(string[] options, bool choose)
    {
        Choices.ThrowIfStaticOrDisabled(_find());
        var keepOpen = IsOpen && Choosable().Multiple;
        await Choices.SetChosenAsync(Choosable, options, choose, OpenAsync);
        if (!keepOpen && StillOpen())
        {
            await CloseAsync();
        }
    }

    private bool StillOpen()
    {
        try
        {
            return IsOpen;
        }
        catch (InvalidOperationException)
        {
            // The app can take the select away once it has the choice, as a grid's cell editor does.
            return false;
        }
    }

    private async Task SetOpenAsync(bool open)
    {
        var control = _find();
        if (open && control.TagName == "SELECT")
        {
            throw new InvalidOperationException("On a static page this field renders as a native select, which posts "
                + "with its form; render it on an interactive page to open its list.");
        }

        if (open && (Choices.IsDisabled(control) || control.GetAttribute("aria-readonly") == "true"))
        {
            throw new InvalidOperationException("This select is disabled or read-only, so its list can't open.");
        }

        if (!control.HasAttribute("data-open"))
        {
            await ForgetTypedAsync(control.Id!);
        }

        if (control.HasAttribute("data-open") == open)
        {
            return;
        }

        // A select that attaches on first use does so when it gets focus.
        if (control.HasAttribute("data-attach-on-use"))
        {
            await control.FocusAsync(new FocusEventArgs());
        }

        var toggle = _scripts.Select(_find().Id);
        await _scripts.InvokeAsync(() => toggle.OnToggle(open));
        if (!open)
        {
            await ForgetTypedAsync(control.Id!);
        }
    }

    // The browser empties the box whenever the list closes, even when the app closes it, which shows every option
    // again.
    private async Task ForgetTypedAsync(string id)
    {
        if (_scripts.Typed.Remove(id, out var typed) && typed != "" && IsVirtualized())
        {
            var toggle = _scripts.Select(id);
            await _scripts.InvokeAsync(() => toggle.OnFilter(""));
        }
    }

    private (IEnumerable<IElement> Options, bool Multiple) Choosable()
    {
        var control = _find();
        Choices.ThrowIfStaticOrDisabled(control);
        // A filterable select points to the dialog that holds its filter and listbox.
        var controls = control.GetAttribute("aria-controls");
        return (ShownOptions(), _findAll($"[id='{controls}'][aria-multiselectable=true], "
            + $"[id='{controls}'] [aria-multiselectable=true]").Count > 0);
    }

    private bool IsVirtualized()
    {
        var controls = _find().GetAttribute("aria-controls");
        return _findAll($"[id='{controls}'][data-count], [id='{controls}'] [data-count]").Count > 0;
    }

    // As the browser's filter does, keep a long list's options (the server filtered them) and the "Add" option, and
    // hide "Select all" while anything is typed.
    private IEnumerable<IElement> ShownOptions()
    {
        var control = _find();
        if (!IsOpen || !_scripts.Typed.TryGetValue(control.Id!, out var typed) || typed == "")
        {
            return OptionElements();
        }

        return OptionElements().Where(option => option.HasAttribute("data-index")
            || option.GetAttribute("data-part") == "add" || (option.GetAttribute("data-part") != "select-all"
                && TextFold.Contains(option.GetAttribute("data-text") is { Length: > 0 } text ? text
                    : option.TextContent, typed)));
    }

    private IEnumerable<IElement> OptionElements()
    {
        var control = _find();
        return control.TagName == "SELECT"
            ? control.QuerySelectorAll("option:not([value='']):not([data-unmatched]):not([data-part=status])")
            : _findAll($"[id='{control.GetAttribute("aria-controls")}'] [role=option]");
    }
}

/// <summary>A <c>TbTreeSelect</c> or <c>TbMultiTreeSelect</c>, found by its label. Items are named by their path of
/// texts from a root, such as <c>("North ridge", "Pine Hollow")</c>.</summary>
public sealed class TbTreeSelectDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbTreeSelectDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll) : base(find) =>
        (_find, _findAll) = (find, findAll);

    /// <summary>The text the field shows for its value, or null while it shows its placeholder.</summary>
    public string? Text => _find().QuerySelector("[data-part=value]") is { } value
        && !value.ClassList.Contains("tb-select__placeholder") ? value.TextContent.Trim() : null;

    /// <summary>Opens the rows above the item at this path and chooses it, as clicking it does.</summary>
    public async Task ChooseAsync(params string[] path) => await Tree().SelectAsync(path);

    /// <summary>Opens the rows above the item at this path, and reads its text and whether it's disabled and chosen,
    /// which in a multi tree select means checked. A disabled or read-only tree select throws, since it has no tree to
    /// read.</summary>
    public async Task<OptionInfo> OptionAsync(params string[] path)
    {
        var tree = Tree();
        await tree.ExpandAsync(path[..^1]);
        var row = tree.Item(path);
        return new(path[^1], Choices.IsDisabled(row), Choices.IsChosen(row));
    }

    /// <summary>Opens the rows above the item at this path and, unless it is checked already, checks it in a multi
    /// tree select as clicking its box does.</summary>
    public async Task CheckAsync(params string[] path) => await SetCheckedAsync(path, true);

    /// <summary>Opens the rows above the item at this path and, unless it is unchecked already, unchecks it in a
    /// multi tree select as clicking its box does.</summary>
    public async Task UncheckAsync(params string[] path) => await SetCheckedAsync(path, false);

    /// <summary>Types this text in the field's filter box, as the user does, so the tree shows what matches.</summary>
    public async Task FilterAsync(string text) => await (Panel().QuerySelector("[data-part=filter]")
        ?? throw new InvalidOperationException("This tree select has no filter box; set Filterable to add one."))
        .InputAsync(new ChangeEventArgs { Value = text });

    private async Task SetCheckedAsync(string[] path, bool check)
    {
        var tree = Tree();
        await tree.ExpandAsync(path[..^1]);
        // A partly checked row checks everything under it first, so unchecking it takes a second click.
        for (var clicks = 0; tree.Item(path).GetAttribute("aria-checked") != (check ? "true" : "false"); clicks++)
        {
            if (clicks == 2)
            {
                throw new InvalidOperationException($"The row at {string.Join(" > ", path)} can't be checked or "
                    + "unchecked.");
            }

            await tree.CheckAsync(path);
        }
    }

    // A disabled field's tree can't be used, and a read-only field has none.
    private IElement Panel()
    {
        var trigger = _find();
        return trigger.HasAttribute("disabled") || trigger.GetAttribute("aria-disabled") == "true" ? throw Closed()
            : _findAll($"[id='{trigger.GetAttribute("aria-controls")}']").SingleOrDefault() ?? throw Closed();

        static InvalidOperationException Closed() =>
            new("This tree select is disabled or read-only, so its tree can't be used.");
    }

    private TbTreeDriver Tree() => new(() => Panel().QuerySelector(".tb-tree")
        ?? throw new InvalidOperationException("This tree select's tree isn't there."));
}

/// <summary>A <c>TbListBox</c> or <c>TbMultiListBox</c>, found by its label.</summary>
public sealed class TbListBoxDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbListBoxDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The options' names, in order, leaving out the message an empty list shows. An option with content of
    /// its own is named by its <c>Text</c>.</summary>
    public IReadOnlyList<string> Options => OptionElements(_find()).Select(Choices.NameOf).ToList();

    /// <summary>The option with this name, whether it's disabled and chosen, and the group it's in. Throws if no option
    /// or more than one option has this name.</summary>
    public OptionInfo Option(string name) => Choices.Describe(OptionElements(_find()), name);

    /// <summary>The names of the selected options, in order.</summary>
    public IReadOnlyList<string> Selected => _find()
        .QuerySelectorAll("[role=option][aria-selected=true], option[selected]")
        .Select(Choices.NameOf).ToList();

    /// <summary>Chooses the options with these names, as clicking them does: the one option of a list box, or each one
    /// not yet chosen in a multiple list box, keeping what is already chosen. On a static page, or when the list box or
    /// the option is disabled, this throws, as for a select.</summary>
    public async Task ChooseAsync(params string[] options) =>
        await Choices.SetChosenAsync(Choosable, options, choose: true);

    /// <summary>Unchooses the options with these names in a multiple list box, as clicking them again does, leaving
    /// the others chosen. A list box that takes one option throws, since a click can't unchoose its option, and so
    /// does a static or disabled one, or a disabled option, as for <see cref="ChooseAsync"/>.</summary>
    public async Task UnchooseAsync(params string[] options) =>
        await Choices.SetChosenAsync(Choosable, options, choose: false);

    /// <summary>Unchooses every chosen option in a multiple list box.</summary>
    public async Task ClearAsync()
    {
        if (Selected.Count > 0)
        {
            await UnchooseAsync([.. Selected]);
        }
    }

    private (IEnumerable<IElement> Options, bool Multiple) Choosable()
    {
        var list = _find();
        Choices.ThrowIfStaticOrDisabled(list);
        return (OptionElements(list), list.GetAttribute("aria-multiselectable") == "true");
    }

    private static IEnumerable<IElement> OptionElements(IElement list) =>
        list.QuerySelectorAll("[role=option], option:not([data-part=status])");
}

/// <summary>A <c>TbTransferList</c>, found by its label.</summary>
public sealed class TbTransferListDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbTransferListDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The chosen items' text, in order.</summary>
    public IReadOnlyList<string> Chosen => new TbListBoxDriver(() => List("chosen")).Options;

    /// <summary>Marks the available items with this text and moves them to the chosen list with its button.</summary>
    public async Task MoveAsync(params string[] items) => await MoveAsync("available", "move-chosen", items);

    /// <summary>Marks the chosen items with this text and moves them back to the available list with its button.
    /// </summary>
    public async Task MoveBackAsync(params string[] items) => await MoveAsync("chosen", "move-available", items);

    private async Task MoveAsync(string from, string button, string[] items)
    {
        await new TbListBoxDriver(() => List(from)).ChooseAsync(items);
        await _find().QuerySelector($"[data-part={button}]")!.ClickAsync(new MouseEventArgs());
    }

    private IElement List(string part) => _find().QuerySelector($"[data-part={part}] [role=listbox]")
        ?? throw new InvalidOperationException("The transfer list isn't interactive yet.");
}

// What the choice helpers share: picking options, reading names and refusing locked inputs, by the same rules as
// the Playwright helpers.
internal static class Choices
{
    // Clicks each named option whose state differs: one not yet chosen to choose it, or a chosen one to unchoose it.
    // A field whose list opens first, as a select's does, is opened before each option, so the app hears it open. A
    // disabled option throws, since its click would change nothing.
    internal static async Task SetChosenAsync(Func<(IEnumerable<IElement> Options, bool Multiple)> find,
        string[] texts, bool choose, Func<Task>? open = null)
    {
        ArgumentOutOfRangeException.ThrowIfZero(texts.Length, nameof(texts));
        if (choose && texts.Length > 1 && !find().Multiple)
        {
            throw new ArgumentException("A field that takes one option can't choose several.", nameof(texts));
        }

        if (!choose && !find().Multiple)
        {
            throw new InvalidOperationException("A field that takes one option can't unchoose it by clicking.");
        }

        foreach (var text in texts)
        {
            if (open is not null)
            {
                await open();
            }

            var option = Named(find().Options.ToList(), text);
            if (option.GetAttribute("aria-selected") == "true" != choose)
            {
                if (IsDisabled(option))
                {
                    throw new InvalidOperationException($"The option \"{text}\" is disabled.");
                }

                // A click from a pointer has a count, which the option reports as pointer input.
                await option.ClickAsync(new MouseEventArgs { Detail = 1 });
            }
        }
    }

    // An interactive field or option is turned off the ARIA way, and a static one natively.
    internal static bool IsDisabled(IElement element) =>
        element.GetAttribute("aria-disabled") == "true" || element.HasAttribute("disabled");

    internal static OptionInfo Describe(IEnumerable<IElement> options, string text)
    {
        var option = Named(options.ToList(), text);
        return new(text, IsDisabled(option), IsChosen(option))
        {
            Group = GroupOf(option),
            DisabledReason = option.Children.FirstOrDefault(part => part.Matches("[data-part=reason]"))?.TextContent,
        };
    }

    // A native option's group is its optgroup, and an interactive one's is the group around it inside its list.
    private static string? GroupOf(IElement option) => option.Closest("optgroup")?.GetAttribute("label")
        ?? (option.Closest("[role=group], [role=listbox]") is { } group && group.GetAttribute("role") == "group"
            ? NameOf(group) : null);

    // A tree select's item is chosen when selected, or in a multi tree select when checked.
    internal static bool IsChosen(IElement option) => option.GetAttribute("aria-selected") == "true"
        || option.HasAttribute("selected") || option.GetAttribute("aria-checked") == "true";

    // The one option with this name, or an error that lists the names there are.
    internal static IElement Named(List<IElement> options, string text) =>
        options.Where(option => NameOf(option) == text).ToList() switch
        {
            [var only] => only,
            [] => throw new InvalidOperationException(options.Count == 0
                ? $"No option reads \"{text}\": there are none."
                : $"No option reads \"{text}\". The options read: "
                    + string.Join(", ", options.Select(option => $"\"{NameOf(option)}\"")) + "."),
            var several => throw new InvalidOperationException(
                $"{several.Count} options read \"{text}\"; give each option a name of its own."),
        };

    // What a screen reader reads, as the Playwright helpers find it: the elements aria-labelledby names, else an
    // aria-label, else the text outside hidden parts.
    internal static string NameOf(IElement element) =>
        Labels(element) is { Count: > 0 } labels ? string.Join(' ', labels) : OwnName(element);

    // The names of the elements an aria-labelledby lists that are there, in its order. A control's name joins
    // them; a field is found by any one of them, as Playwright's GetByLabel finds it.
    internal static List<string> Labels(IElement element)
    {
        if (element.GetAttribute("aria-labelledby") is not { } ids)
        {
            return [];
        }

        // bUnit's markup isn't a document that knows its ids, so the named elements are looked for from its root,
        // and by comparing ids, since an id needn't be safe to put in a selector.
        var withIds = (element.GetRoot() as IParentNode)?.QuerySelectorAll("[id]").ToList() ?? [];
        return ids.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(id => withIds.FirstOrDefault(named => named.Id == id)).OfType<IElement>().Select(OwnName)
            .Where(name => name != "").ToList();
    }

    private static string OwnName(IElement element) => AriaLabel(element)
        ?? (element.GetAttribute("aria-hidden") == "true" ? "" : ContentNameOf(element));

    // An element's aria-label as a browser reads it into a name, with each run of spaces, tabs and line breaks as
    // one space, so a label written from a multi-line string matches the name a test gives.
    internal static string? AriaLabel(IElement? element) => Collapse(element?.GetAttribute("aria-label"));

    [return: NotNullIfNotNull(nameof(text))]
    internal static string? Collapse(string? text) => text is null ? null
        : string.Join(' ', text.Split([' ', '\t', '\n', '\f', '\r'], StringSplitOptions.RemoveEmptyEntries));

    // The name an element's content gives it, even when the element itself is aria-hidden, as a label's is when it
    // names its field through its for attribute. A browser reads each run of spaces, tabs and line breaks as one space,
    // so a template's line breaks and indentation aren't part of the name. A non-breaking space isn't such a run, so
    // it stays.
    internal static string ContentNameOf(IElement element) => Collapse(string.Concat(ContentName(element)).Trim());

    // The text a name takes from what an element holds, in order, as a browser takes it: an element inside that has
    // an aria-label, such as an avatar, counts with that label, an image with its alternative text, and what is
    // aria-hidden or hidden doesn't count.
    private static IEnumerable<string> ContentName(INode node)
    {
        foreach (var child in node.ChildNodes)
        {
            if (child is IText text)
            {
                yield return text.Data;
            }
            else if (child is not IElement inner || inner.GetAttribute("aria-hidden") == "true"
                || inner.HasAttribute("hidden"))
            {
                continue;
            }
            else if (inner.GetAttribute("aria-label") is { Length: > 0 } label)
            {
                yield return $" {label} ";
            }
            else if (inner.LocalName == "img")
            {
                yield return $" {inner.GetAttribute("alt")} ";
            }
            else
            {
                foreach (var part in ContentName(inner))
                {
                    yield return part;
                }
            }
        }
    }

    // What a failed lookup adds to its message: the names that are there, up to a dozen, so the test's author
    // needn't print the markup to see them.
    internal static string Present(string kind, string verb, IEnumerable<string> names)
    {
        const int Most = 12;
        var present = names.Where(name => name != "").Distinct().ToList();
        return present.Count == 0 ? ""
            : $" The {kind} are {verb}: {string.Join(", ", present.Take(Most).Select(name => $"\"{name}\""))}"
                + (present.Count > Most ? $" and {present.Count - Most} more." : ".");
    }

    // An input a user can't change, or one on a static page, which posts with its form.
    internal static void ThrowIfLocked(IElement input)
    {
        if (Locks.IsLocked(input))
        {
            throw new InvalidOperationException("This input is read-only or disabled, so a user can't change it.");
        }

        if (input.Closest("[data-static]") is not null)
        {
            throw new InvalidOperationException("On a static page this input posts with its form; render it on an "
                + "interactive page to change it.");
        }
    }

    internal static void ThrowIfStaticOrDisabled(IElement control)
    {
        if (control.TagName == "SELECT")
        {
            throw new InvalidOperationException("This field renders as a native select on a static page, which posts "
                + "with its form; render it on an interactive page to choose options.");
        }

        if (control.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException("This field is disabled, so its options can't be chosen.");
        }
    }
}

/// <summary>A <c>TbDatePicker</c>, found by its label.</summary>
public sealed class TbDatePickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbDatePickerDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The date the field holds, or null when it has none.</summary>
    public DateOnly? Value
    {
        get
        {
            var input = _find();
            return Dates.ReadIso(input.GetAttribute(input.HasAttribute("data-static") ? "value" : "data-value"));
        }
    }

    /// <summary>Types the date in the field's own format and commits it, as typing and leaving the field does; null
    /// clears it. A date the field can't take shows its error, as in a browser. On a static page, or when the field is
    /// read-only or disabled, this throws.</summary>
    public async Task ChooseAsync(DateOnly? date)
    {
        var input = _find();
        await EnterAsync(date?.ToString(input.GetAttribute("data-format"), Dates.CultureOf(input)) ?? "");
    }

    /// <summary>Types this text in the field as it is and commits it, as typing and leaving the field does, so a test
    /// can enter text the field can't read and see its error. On a static page, or when the field is read-only or
    /// disabled, this throws.</summary>
    public async Task EnterAsync(string text)
    {
        var input = _find();
        Dates.ThrowIfStaticOrLocked(input);
        await input.ChangeAsync(new ChangeEventArgs { Value = text });
    }
}

/// <summary>A <c>TbTimePicker</c>, found by its label.</summary>
public sealed class TbTimePickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbTimePickerDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The time the field holds, or null when it has none.</summary>
    public TimeOnly? Value => (_find().GetAttribute("data-value") ?? _find().GetAttribute("value")) is
        { Length: > 0 } text
        ? TimeOnly.ParseExact(text, ["HH:mm", "HH:mm:ss", "HH:mm:ss.FFF"], CultureInfo.InvariantCulture) : null;

    /// <summary>Sets the time and commits it, as typing it in the box does; null clears it. A time the
    /// field can't take shows its error, as in a browser. On a static page, or when the field is read-only or
    /// disabled, this throws.</summary>
    public async Task ChooseAsync(TimeOnly? time)
    {
        var input = _find();
        Typing.ThrowIfLocked(input, "a time");
        if (input.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("This field is the browser's own time box on a static page, which "
                + "posts with its form; render it on an interactive page to choose a time.");
        }

        // Both boxes read the time in 24-hour form, with seconds only when it has them.
        await input.ChangeAsync(new ChangeEventArgs
        {
            Value = time is { } chosen ? chosen.ToString(chosen.Second == 0 && chosen.Millisecond == 0 ? "HH:mm"
                : "HH:mm:ss.FFF", CultureInfo.InvariantCulture) : "",
        });
    }
}

/// <summary>A <c>TbDateTimePicker</c>, found by its label.</summary>
public sealed class TbDateTimePickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbDateTimePickerDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The date and time the field holds, or null when it has none.</summary>
    public DateTime? Value
    {
        get
        {
            var picker = _find();
            var text = picker.HasAttribute("data-static") ? picker.GetAttribute("value")
                : picker.GetAttribute("data-value");
            return string.IsNullOrEmpty(text) ? null : DateTime.ParseExact(text,
                ["yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss"], CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Types the date in the field's own format and then the time, committing each as leaving its box does;
    /// null clears the date. On a static page, or when the field is read-only or disabled, this throws.</summary>
    public async Task ChooseAsync(DateTime? value)
    {
        var group = _find();
        await EnterAsync(value?.ToString(group.GetAttribute("data-format"), Dates.CultureOf(group)) ?? "");
        if (value is { } chosen)
        {
            await _find().QuerySelector("[data-part=time-input]")!.ChangeAsync(new ChangeEventArgs
            {
                Value = chosen.ToString(chosen.Second == 0 ? "HH:mm" : "HH:mm:ss", CultureInfo.InvariantCulture),
            });
        }
    }

    /// <summary>Types this text in the date box as it is and commits it, as leaving the box does, so a test can enter
    /// text the field can't read and see its error; the time is left unchanged. On a static page, or when the field
    /// is read-only or disabled, this throws.</summary>
    public async Task EnterAsync(string text)
    {
        var group = _find();
        var dateInput = group.QuerySelector("[data-part=date-input]")!;
        Dates.ThrowIfStaticOrLocked(group.HasAttribute("data-static") ? group : dateInput);
        await dateInput.ChangeAsync(new ChangeEventArgs { Value = text });
    }
}

/// <summary>A <c>TbDateRangePicker</c>, found by its label.</summary>
public sealed class TbDateRangePickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbDateRangePickerDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The range the field holds; either end is null when it has none.</summary>
    public (DateOnly? Start, DateOnly? End) Range
    {
        get
        {
            var dates = (_find().GetAttribute("data-value") ?? throw new InvalidOperationException(
                "The date range picker doesn't report its range.")).Split('/');
            return (Dates.ReadIso(dates[0]), Dates.ReadIso(dates[1]));
        }
    }

    /// <summary>Types both dates in the field's own format and commits them, as typing in each box and leaving it does;
    /// null clears that end. On a static page, or when the field is read-only or disabled, this throws.</summary>
    public async Task ChooseAsync(DateOnly? start, DateOnly? end)
    {
        var group = _find();
        var format = group.GetAttribute("data-format");
        var culture = Dates.CultureOf(group);
        await EnterAsync(start?.ToString(format, culture) ?? "", end?.ToString(format, culture) ?? "");
    }

    /// <summary>Types this text in each box as it is and commits it, as typing in the box and leaving it does, so a
    /// test can enter text the field can't read and see its error; null leaves that box unchanged. On a static page,
    /// or when the field is read-only or disabled, this throws.</summary>
    public async Task EnterAsync(string? start, string? end)
    {
        Dates.ThrowIfStaticOrLocked(_find().QuerySelector("[data-part=start-input]")!);
        foreach (var (part, text) in new[] { ("start-input", start), ("end-input", end) })
        {
            if (text is not null)
            {
                await _find().QuerySelector($"[data-part={part}]")!.ChangeAsync(new ChangeEventArgs { Value = text });
            }
        }
    }
}

internal static class Dates
{
    internal static DateOnly? ReadIso(string? text) => string.IsNullOrEmpty(text) ? null
        : DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The date fields read and show dates in their culture's Gregorian calendar, so typed text has to use it too.
    internal static CultureInfo CultureOf(IElement field) =>
        CalendarDates.Gregorian(CultureInfo.GetCultureInfo(field.GetAttribute("data-culture") ?? ""));

    internal static void ThrowIfStaticOrLocked(IElement input)
    {
        if (input.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("This field renders as the browser's own date box on a static page, "
                + "which posts with its form; render it on an interactive page to choose a date.");
        }

        Typing.ThrowIfLocked(input, "a date");
    }
}

// A control a user can't change: disabled, inside a disabled fieldset, or read-only by attribute or by ARIA.
internal static class Locks
{
    internal static bool IsLocked(IElement control) => control.HasAttribute("disabled")
        || control.HasAttribute("readonly") || control.Closest("fieldset[disabled]") is not null
        || control.GetAttribute("aria-readonly") == "true";
}

// A user can't type into a read-only or disabled field, so the drivers that type refuse it too.
internal static class Typing
{
    internal static void ThrowIfLocked(IElement input, string what)
    {
        if (Locks.IsLocked(input))
        {
            throw new InvalidOperationException(
                $"This field is read-only or disabled, so {what} can't be typed into it.");
        }
    }

    // The trigger and text at the end of what is typed, found as the scripts find them before the caret.
    internal static MentionQuery? MentionAt(string text, string triggers)
    {
        for (var start = text.Length - 1; start >= 0 && text.Length - start <= 50; start--)
        {
            if (char.IsWhiteSpace(text[start]))
            {
                return null;
            }

            if (triggers.Contains(text[start]) && (start == 0 || char.IsWhiteSpace(text[start - 1])
                || "([{\"'".Contains(text[start - 1])))
            {
                return new MentionQuery(text[start].ToString(), text[(start + 1)..]);
            }
        }

        return null;
    }
}

/// <summary>A <c>TbBreadcrumbs</c> trail, found by its name.</summary>
public sealed class TbBreadcrumbsDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbBreadcrumbsDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The breadcrumb trail.</summary>
    public IElement Element => _find();

    /// <summary>The items' texts, from the top of the site down to the current page. Steps folded into the "…"
    /// button aren't included.</summary>
    public IReadOnlyList<string> Items => [.. Labels().Select(Choices.NameOf)];

    /// <summary>The text of the item marked as the current page, or null when none is.</summary>
    public string? Current => Labels().FirstOrDefault(label => label.GetAttribute("aria-current") == "page")
        is { } current ? Choices.NameOf(current) : null;

    /// <summary>Clicks the item with this text, as a person does: its click handler runs, and for a link the test's
    /// <c>NavigationManager</c> goes to its address. A step folded into the "…" button is chosen from its menu. It
    /// throws for a plain-text item.</summary>
    public async Task FollowAsync(string item)
    {
        var labels = Labels().Where(label => Choices.NameOf(label) == item).ToList();
        if (labels.Count == 0 && _find().QuerySelector("[data-part=breadcrumb-fold] [aria-haspopup=menu]") is { } fold)
        {
            await new TbMenuDriver(fold.GetAttribute("aria-label")!, selector => [.. _find().QuerySelectorAll(selector)],
                _scripts).ChooseAsync(item);
            return;
        }

        var label = labels.Count == 1 ? labels[0] : throw new InvalidOperationException(labels.Count == 0
            ? $"The breadcrumb trail has no item that reads \"{item}\"." : $"{labels.Count} items read \"{item}\".");
        if (label.GetAttribute("data-part") == "text")
        {
            throw new InvalidOperationException(
                $"\"{item}\" is plain text; only an item with an Href or an OnClick can be followed.");
        }

        await label.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(label);
    }

    // Each item holds its separator, then its link, its button or its text.
    private IEnumerable<IElement> Labels() => _find().QuerySelectorAll("[data-part=breadcrumb] > [data-part=link], "
        + "[data-part=breadcrumb] > [data-part=button], [data-part=breadcrumb] > [data-part=text]");
}

/// <summary>A <c>TbStepper</c>, found by its name.</summary>
public sealed class TbStepperDriver
{
    private readonly Func<IElement> _find;

    internal TbStepperDriver(Func<IElement> find) => _find = find;

    /// <summary>The stepper's list.</summary>
    public IElement Element => _find();

    /// <summary>The steps' titles, in order.</summary>
    public IReadOnlyList<string> Steps => [.. StepElements().Select(TitleOf)];

    /// <summary>The title of the current step, or null when no step is current.</summary>
    public string? Current => StepElements().FirstOrDefault(step =>
        step.QuerySelector(":scope > [aria-current=step]") is not null) is { } current ? TitleOf(current) : null;

    /// <summary>Goes to the step with this title, as clicking its header does. A step a user can't go to throws: one
    /// that's disabled, any step of a <c>ReadOnly</c> stepper, or, in a <c>Linear</c> stepper, one ahead that isn't
    /// finished; so does a step the stepper's <c>CanChange</c> refuses.</summary>
    public async Task GoToAsync(string title)
    {
        var steps = StepElements().Where(step => TitleOf(step) == title).ToList();
        var step = steps.Count == 1 ? steps[0] : throw new InvalidOperationException(steps.Count == 0
            ? $"The stepper has no step titled \"{title}\"." : $"{steps.Count} steps are titled \"{title}\".");
        if (_find().HasAttribute("data-readonly"))
        {
            throw new InvalidOperationException($"The step \"{title}\" can't be chosen: the stepper is read-only.");
        }

        var button = step.QuerySelector(":scope > [data-part=step-button]") ?? throw new InvalidOperationException(
            $"The step \"{title}\" can't be chosen: it's disabled, or ahead of the current step in a linear stepper.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        if (Current != title)
        {
            throw new InvalidOperationException(
                $"The step \"{title}\" wasn't chosen: the stepper's CanChange refused it.");
        }
    }

    /// <summary>Presses the stepper's Next button, as a user does. It checks the step's form and asks
    /// <c>CanChange</c> first, so read <see cref="Current"/> to see whether the stepper moved on. Throws when there's
    /// no Next button: the stepper has no <c>ShowNavigation</c> or is <c>ReadOnly</c>, or it's on the last step.
    /// </summary>
    public Task NextAsync() => PressAsync("next", "Next");

    /// <summary>Presses the stepper's Back button, as a user does. It asks <c>CanChange</c> first, so read
    /// <see cref="Current"/> to see whether the stepper moved back. Throws when there's no Back button: the stepper has
    /// no <c>ShowNavigation</c> or is <c>ReadOnly</c>, or it's on the first step.</summary>
    public Task BackAsync() => PressAsync("back", "Back");

    /// <summary>Presses the stepper's Finish button on its last step, as a user does. It checks the step's form and
    /// asks <c>CanChange</c> first, then raises <c>OnFinish</c>. Throws when there's no Finish button: the stepper has
    /// no <c>ShowNavigation</c> or is <c>ReadOnly</c>, or it isn't on the last step.</summary>
    public Task FinishAsync() => PressAsync("finish", "Finish");

    private async Task PressAsync(string part, string name)
    {
        var button = Navigation()?.QuerySelector($":scope > [data-part={part}]") ?? throw new InvalidOperationException(
            $"The stepper shows no {name} button.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // A vertical stepper's buttons are in the current step's content; a horizontal one's follow the list.
    private IElement? Navigation()
    {
        var stepper = _find();
        var inStep = stepper.QuerySelector(":scope > [data-part=step] > [data-part=content] > [data-part=navigation]");
        if (inStep is not null)
        {
            return inStep;
        }

        for (var next = stepper.NextElementSibling; next is not null; next = next.NextElementSibling)
        {
            switch (next.GetAttribute("data-part"))
            {
                case "navigation":
                    return next;
                case "content":
                    continue;
                default:
                    return null;
            }
        }

        return null;
    }

    private IEnumerable<IElement> StepElements() => _find().Children.Where(child =>
        child.GetAttribute("data-part") == "step");

    private static string TitleOf(IElement step) => Choices.NameOf(step.QuerySelector("[data-part=title]")!);
}

/// <summary>A <c>TbForm</c>, found by its name.</summary>
public sealed class TbFormDriver
{
    private readonly Func<IElement> _find;

    internal TbFormDriver(Func<IElement> find) => _find = find;

    /// <summary>The form.</summary>
    public IElement Element => _find();

    /// <summary>The messages the form's fields show, in order.</summary>
    public IReadOnlyList<string> Errors => [.. _find().QuerySelectorAll("[data-part=error] [data-part=message]")
        .Select(message => message.TextContent.Trim())];

    /// <summary>Submits the form as its submit button does: it raises <c>OnSubmit</c> when it has one, and otherwise
    /// checks the fields and raises <c>OnValidSubmit</c> or <c>OnInvalidSubmit</c>. A disabled form ignores it, and so
    /// does a form still handling an earlier submit. Throws on a static page, where the form would post with the
    /// browser.</summary>
    public async Task SubmitAsync()
    {
        var form = _find();
        if (form.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the form posts with the browser; render it on an "
                + "interactive page to submit it.");
        }

        await form.SubmitAsync();
    }
}

/// <summary>A <c>TbPagination</c>, found by its name.</summary>
public sealed class TbPaginationDriver
{
    private readonly Func<IElement> _find;

    internal TbPaginationDriver(Func<IElement> find) => _find = find;

    /// <summary>The pagination.</summary>
    public IElement Element => _find();

    /// <summary>The page shown.</summary>
    public int Page => int.Parse(_find().GetAttribute("data-page")!, CultureInfo.InvariantCulture);

    private int PageCount => int.Parse(_find().GetAttribute("data-page-count")!, CultureInfo.InvariantCulture);

    /// <summary>Goes to this page as a user would: types it into a compact pagination's page box, or else clicks the
    /// page's button, the visible page nearest it, or Next or Previous, until it's current. A disabled pagination
    /// throws.</summary>
    public async Task GoToPageAsync(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, PageCount);
        if (_find().QuerySelector("[data-part=page-box] input") is { } box)
        {
            if (box.HasAttribute("disabled"))
            {
                throw new InvalidOperationException("The pagination is disabled.");
            }

            await new TbNumberFieldDriver(() => _find().QuerySelector("[data-part=page-box] input")!)
                .EnterAsync(number.ToString(CultureInfo.InvariantCulture));
            if (Page != number)
            {
                throw new InvalidOperationException($"The pagination stayed on page {Page}.");
            }

            return;
        }

        while (Page is var current && current != number)
        {
            var shown = _find().QuerySelectorAll("[data-part=page]")
                .ToDictionary(page => int.Parse(page.TextContent.Trim(), CultureInfo.InvariantCulture));
            var between = shown.Keys.Where(page => number > current ? page > current && page < number
                : page < current && page > number).ToList();
            var next = shown.ContainsKey(number) ? shown[number]
                : between.Count > 0 ? shown[number > current ? between.Max() : between.Min()]
                : _find().QuerySelector(number > current ? "[data-part=next]" : "[data-part=previous]")
                ?? throw new InvalidOperationException(
                    $"The pagination can't reach page {number} from page {current}.");
            await next.ClickAsync(new MouseEventArgs { Detail = 1 });
            if (Page == current)
            {
                throw new InvalidOperationException($"The pagination stayed on page {current}; is it disabled?");
            }
        }
    }
}

/// <summary>A <c>TbAccordionItem</c>, found by its header's text or an element.</summary>
public sealed class TbAccordionItemDriver
{
    private readonly Func<IElement> _trigger;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbAccordionItemDriver(string header, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_trigger, _findAll) = (() => Find(header, findAll), findAll);

    internal TbAccordionItemDriver(Func<IElement> item, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_trigger, _findAll) = (() => TriggerOf(item()), findAll);

    /// <summary>The item, around its header and panel.</summary>
    public IElement Element => Trigger.Closest(".tb-accordion__item")!;

    /// <summary>The error the item shows: its <c>Error</c>, "Has errors" for an <c>Invalid</c> item without one, or
    /// null when it shows none.</summary>
    public string? Error => ShownError.Of(Trigger, _findAll);

    /// <summary>The header's button, whose <c>aria-expanded</c> says whether the item is open.</summary>
    public IElement Trigger => _trigger();

    /// <summary>Whether the item is open.</summary>
    public bool IsExpanded => Trigger.GetAttribute("aria-expanded") == "true";

    private static IElement Find(string header, Func<string, IReadOnlyList<IElement>> findAll)
    {
        var triggers = findAll("button.tb-accordion__trigger")
            .Where(trigger => Choices.NameOf(trigger) == header || TitleTexts(trigger).Contains(header))
            .ToList();
        return triggers.Count == 1 ? triggers[0] : throw new InvalidOperationException(triggers.Count == 0
            ? $"No accordion item's header reads \"{header}\"."
            : $"{triggers.Count} accordion items' headers read \"{header}\".");
    }

    // An item's header comes before its panel, so the first trigger in the item is its own.
    private static IElement TriggerOf(IElement element) => element.Matches("button.tb-accordion__trigger") ? element
        : element.QuerySelector("button.tb-accordion__trigger")
            ?? throw new InvalidOperationException("The element isn't an accordion item or its header's button.");

    // In a header that shows a badge, any run of title text outside the badge also names the item, so a header with a
    // count is found by its title alone.
    private static IEnumerable<string> TitleTexts(IElement trigger) =>
        trigger.QuerySelector("[data-part=badge]") is null ? [] : trigger.QuerySelectorAll(".tb-accordion__title")
            .SelectMany(title => title.Descendants<IText>())
            .Where(text => text.ParentElement?.Closest("[data-part=badge]") is null)
            .Select(text => Notices.Collapsed(text.Data));

    /// <summary>Opens the item, if it's closed, and returns its panel. Throws for a disabled item that is closed.
    /// </summary>
    public async Task<IElement> ExpandAsync()
    {
        await SetAsync(true);
        return _findAll($"[id='{Trigger.GetAttribute("aria-controls")}']").Single();
    }

    /// <summary>Closes the item, if it's open. Throws for a disabled item that is open.</summary>
    public async Task CollapseAsync() => await SetAsync(false);

    private Task SetAsync(bool expanded)
    {
        var trigger = Trigger;
        if (trigger.GetAttribute("aria-expanded") == (expanded ? "true" : "false"))
        {
            return Task.CompletedTask;
        }

        return trigger.HasAttribute("disabled")
            ? throw new InvalidOperationException($"The accordion item \"{Choices.NameOf(trigger)}\" is disabled.")
            : trigger.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}

/// <summary>The toasts from <c>IToastService</c>, which the rendered <c>TbRoot</c> shows.</summary>
public sealed class TbToastsDriver
{
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbToastsDriver(Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_findAll, _scripts) = (findAll, scripts);

    /// <summary>The toaster that shows the toasts: the topmost modal dialog's while one is open, or else
    /// <c>TbRoot</c>'s.</summary>
    public IElement Element => _findAll(".tb-toaster[data-active]") is var toasters && toasters.Count == 1 ? toasters[0]
        : throw new InvalidOperationException($"Expected one toaster showing toasts, found {toasters.Count}; render "
            + "TbRoot.");

    /// <summary>Waits for a toast whose text contains this and returns it, to read it or click its action. Like
    /// Playwright's text match, it ignores case and runs of whitespace. When several match, as when the same action
    /// ran twice, this returns the newest. When none shows within bUnit's wait timeout, this throws bUnit's
    /// <c>WaitForFailedException</c>.</summary>
    public async Task<IElement> WaitForAsync(string text)
    {
        var wanted = Collapsed(text);
        // A toast that is leaving stays in the markup while it fades. The newest has the highest order, whichever
        // position's list it is in.
        IElement? Newest() => _findAll("[data-part=toast]:not([data-leaving])")
            .Where(toast => Collapsed(toast.TextContent).Contains(wanted, StringComparison.OrdinalIgnoreCase))
            .MaxBy(toast => long.Parse(toast.GetAttribute("data-order")!, CultureInfo.InvariantCulture));
        await _scripts.WaitForAsync(() => Newest() is not null);
        return Newest()!;
    }

    /// <summary>Waits for a toast whose text contains this, as <see cref="WaitForAsync"/> does, and closes it with its
    /// dismiss button.</summary>
    public async Task DismissAsync(string text)
    {
        var toast = await WaitForAsync(text);
        await toast.QuerySelector("[data-part=close]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Waits for a toast whose text contains this, as <see cref="WaitForAsync"/> does, and clicks its action
    /// button, such as <c>Undo</c>, which closes the toast and runs the action. Throws when the toast's action has
    /// another name, or it has none.</summary>
    public async Task ChooseAsync(string text, string action)
    {
        var button = (await WaitForAsync(text)).QuerySelector("[data-part=action]");
        if (button is null || Choices.NameOf(button) != action)
        {
            throw new InvalidOperationException($"The toast showing \"{text}\" has no action named \"{action}\".");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private static string Collapsed(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>A <c>TbPopover</c>, found by its trigger's name, or by its panel's name when it has no trigger.</summary>
public sealed class TbPopoverDriver
{
    private readonly string _name;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbPopoverDriver(string name, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_name, _findAll, _scripts) = (name, findAll, scripts);

    /// <summary>The popover, around its trigger and panel.</summary>
    public IElement Element => Find(refuseDisabled: false).Panel.Closest(".tb-popover")!;

    /// <summary>Opens the popover, as clicking its trigger does, and returns its panel. bUnit's markup holds the panel
    /// whether it's open or not, so this tells a bound <c>Open</c> and the popover's telemetry that it opened. A
    /// disabled trigger throws, since a user can't open it, and so does a popover without a trigger, which the app
    /// opens.</summary>
    public async Task<IElement> OpenAsync()
    {
        await ToggleAsync(open: true);
        return Panel;
    }

    /// <summary>The popover's panel, open or not, to read what it holds without opening it. The panel renders while
    /// closed, so this reads what the markup holds, not what a user sees.</summary>
    public IElement Panel => Find(refuseDisabled: false).Panel;

    /// <summary>Closes the popover, as Escape does, which tells a bound <c>Open</c> that it closed.</summary>
    public Task CloseAsync() => ToggleAsync(open: false);

    private async Task ToggleAsync(bool open)
    {
        var (trigger, panel) = Find(refuseDisabled: open);
        if (trigger is null && open)
        {
            throw new InvalidOperationException($"The popover \"{_name}\" has no trigger, so open it as the app does, "
                + "then read its Panel.");
        }

        // A popover that attaches on first use does so when its trigger is first focused.
        if (trigger?.HasAttribute("data-attach-on-use") == true)
        {
            await trigger.FocusAsync(new FocusEventArgs());
        }

        if (panel.HasAttribute("data-reports-toggles"))
        {
            var events = _scripts.Attached(() => _scripts.Popover(panel.Id!),
                "The popover's script hasn't attached, as it does once the popover renders interactively.");
            await _scripts.InvokeAsync(() => events.OnToggle(open));
        }
    }

    // A popover without a trigger, such as one opened beside an anchor, goes by its panel's name.
    private (IElement? Trigger, IElement Panel) Find(bool refuseDisabled)
    {
        var panels = _findAll(".tb-popover > [data-part=panel]").Where(panel => Choices.NameOf(panel) == _name
            && !panel.ParentElement!.QuerySelectorAll("[aria-controls]")
                .Any(control => control.GetAttribute("aria-controls") == panel.Id)).ToList();
        if (panels.Count == 1)
        {
            return (null, panels[0]);
        }

        var trigger = PopoverTriggers.Find(_findAll, _name, "popover", refuseDisabled);
        return (trigger, _findAll($"[id='{trigger.GetAttribute("aria-controls")}']").Single());
    }
}

internal static class PopoverTriggers
{
    // The trigger of the popover or popconfirm with this name, which a user can't open when it's disabled.
    internal static IElement Find(Func<string, IReadOnlyList<IElement>> findAll, string name, string kind,
        bool refuseDisabled)
    {
        var triggers = findAll("[data-part=trigger][aria-haspopup=dialog]")
            .Where(trigger => Choices.NameOf(trigger) == name).ToList();
        var trigger = triggers.Count == 1 ? triggers[0] : throw new InvalidOperationException(triggers.Count == 0
            ? $"No {kind}'s trigger is named \"{name}\"."
            : $"{triggers.Count} {kind}s' triggers are named \"{name}\".");
        if (refuseDisabled && (trigger.HasAttribute("disabled") || trigger.GetAttribute("aria-disabled") == "true"))
        {
            throw new InvalidOperationException($"The {kind} \"{name}\" is disabled.");
        }

        return trigger;
    }
}

/// <summary>A <c>TbAlert</c>, found by its text.</summary>
public sealed class TbAlertDriver
{
    private readonly Func<IElement> _find;

    internal TbAlertDriver(Func<IElement> find) => _find = find;

    /// <summary>The alert.</summary>
    public IElement Element => _find();

    /// <summary>The alert's message, without its title, with runs of whitespace collapsed.</summary>
    public string Text => Notices.Message(_find());

    /// <summary>Presses the close button, which raises <c>OnClose</c>. Only an alert with an <c>OnClose</c> has the
    /// button, so this throws for one without, and on a static page, where the button does nothing.</summary>
    public async Task CloseAsync() => await Notices.CloseAsync(_find());
}

/// <summary>A <c>TbBanner</c>, found by its name.</summary>
public sealed class TbBannerDriver
{
    private readonly Func<IElement> _find;

    internal TbBannerDriver(Func<IElement> find) => _find = find;

    /// <summary>The banner.</summary>
    public IElement Element => _find();

    /// <summary>The banner's message, without its title, with runs of whitespace collapsed.</summary>
    public string Text => Notices.Message(_find());

    /// <summary>Presses the close button, which raises <c>OnClose</c>. Only a banner with an <c>OnClose</c> has the
    /// button, so this throws for one without, and on a static page, where the button does nothing.</summary>
    public async Task CloseAsync() => await Notices.CloseAsync(_find());
}

internal static class Notices
{
    // A banner's title sits inside its message part, so the text is read from a copy with the title removed.
    internal static string Message(IElement notice)
    {
        var message = (IElement)notice.QuerySelector("[data-part=message]")!.Clone();
        message.QuerySelector("[data-part=title]")?.Remove();
        return Collapsed(message.TextContent);
    }

    internal static async Task CloseAsync(IElement notice)
    {
        if (notice.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the close button does nothing; render the page "
                + "interactively to close it.");
        }

        var close = notice.QuerySelector("[data-part=close]")
            ?? throw new InvalidOperationException("There's no close button; it shows only when OnClose is set.");
        await close.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    internal static string Collapsed(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>A <c>TbVirtualList</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbVirtualListDriver
{
    private readonly Func<IElement> _find;

    internal TbVirtualListDriver(Func<IElement> find) => _find = find;

    /// <summary>The virtual list.</summary>
    public IElement Element => _find();

    /// <summary>How many items the list has, drawn or not; 0 while its <c>ItemsProvider</c> or <c>PageProvider</c>
    /// first loads, and with a <c>PageProvider</c> that hasn't said where its items end, the items loaded so far.
    /// </summary>
    public int Count => int.Parse(_find().GetAttribute("data-count")!, CultureInfo.InvariantCulture);

    /// <summary>The item at this index, from 0. bUnit runs no script, so the list draws only the items its first
    /// view holds; an item it hasn't drawn throws; test that one with the Playwright driver, which scrolls to it.
    /// </summary>
    public IElement Item(int index)
    {
        var list = _find();
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        return list.QuerySelector($":scope > [data-part=item][data-index='{index}']")
            ?? throw new InvalidOperationException($"Item {index} isn't drawn. bUnit runs no script, so the list "
                + "draws only the items its first view holds; test a far item with the Playwright driver.");
    }
}

/// <summary>A <c>TbChat</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbChatDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbChatDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The chat.</summary>
    public IElement Element => _find();

    /// <summary>Each message, oldest first, as its author's name and its text, such as <c>"Robin: Meet at nine"</c>.
    /// </summary>
    public IReadOnlyList<string> Messages => [.. _find()
        .QuerySelectorAll(":scope > [data-part=messages] > [data-part=message]")
        .Select(message => $"{message.QuerySelector("[data-part=author]")!.TextContent.Trim()}: "
            + BodyText(message.QuerySelector("[data-part=body]")!))];

    // A Markdown message's blocks, one to a line, as screen readers hear it.
    private static string BodyText(IElement body)
    {
        if (!body.ClassList.Contains("tb-chat__body--markdown"))
        {
            return body.TextContent.Trim();
        }

        var text = new System.Text.StringBuilder();
        IElement? block = null;
        foreach (var node in body.Descendants())
        {
            if (node is IElement { LocalName: "br" })
            {
                text.Append('\n');
            }
            else if (node is IText piece)
            {
                var at = piece.ParentElement?.Closest("p, h1, h2, h3, li, pre, blockquote");
                text.Append(text.Length > 0 && at != block ? "\n" : "").Append(piece.Data);
                block = at;
            }
        }

        return text.ToString().Replace('\u00A0', ' ').Trim();
    }

    /// <summary>Who the chat says is typing, such as <c>"Robin is typing…"</c>, or null when no one is.</summary>
    public string? Typing => _find().QuerySelector(":scope > [data-part=typing]")?.TextContent.Trim();

    /// <summary>Types the text in the box and sends it, as pressing Enter does, which raises <c>OnSend</c>. A chat
    /// without its composer, or with <c>Disabled</c> set, throws.</summary>
    public async Task SendAsync(string text)
    {
        var composer = Composer();
        await composer.QuerySelector("[data-part=input]")!.InputAsync(new ChangeEventArgs { Value = text });
        await composer.SubmitAsync();
    }

    /// <summary>Picks the suggestion with this text, which raises <c>OnSuggestion</c> or sends it. A chat without that
    /// suggestion throws, and so does one without its composer, which shows the suggestions, or with <c>Disabled</c>
    /// set, and a pick while the suggestions wait.</summary>
    public async Task ChooseSuggestionAsync(string suggestion)
    {
        Composer();
        var button = _find().QuerySelectorAll(":scope > [data-part=suggestions] [data-part=suggestion]")
            .FirstOrDefault(button => Choices.NameOf(button) == suggestion)
            ?? throw new InvalidOperationException($"This chat has no suggestion \"{suggestion}\".");
        if (button.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException("The suggestions wait while a message is being sent or Stop shows.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Presses the Retry button under the newest message with this text, which raises <c>OnRetry</c>. A
    /// message that hasn't failed, a chat without <c>OnRetry</c>, or one with <c>Disabled</c> set throws.</summary>
    public async Task RetryAsync(string text)
    {
        var message = _find().QuerySelectorAll(":scope > [data-part=messages] > [data-part=message]")
            .LastOrDefault(message => BodyText(message.QuerySelector("[data-part=body]")!) == text)
            ?? throw new InvalidOperationException($"This chat has no message \"{text}\".");
        var retry = message.QuerySelector("[data-part=retry]")
            ?? throw new InvalidOperationException($"The message \"{text}\" shows no Retry button: it hasn't failed, or "
                + "the chat has no OnRetry.");
        if (retry.HasAttribute("disabled"))
        {
            throw new InvalidOperationException("This chat is disabled.");
        }

        await retry.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Loads older messages, as scrolling to the top of the messages does, which raises <c>OnLoadOlder</c>, and
    /// waits until it has run. While a load runs, it raises no second one. A chat without <c>HasOlder</c> or
    /// <c>OnLoadOlder</c> throws.</summary>
    public async Task LoadOlderAsync()
    {
        var feed = _find().QuerySelector(":scope > [data-part=messages]")!;
        if (!feed.HasAttribute("data-older"))
        {
            throw new InvalidOperationException("This chat has no older messages to load: HasOlder is off, or it has no "
                + "OnLoadOlder.");
        }

        var events = _scripts.Chat(feed.Id!);
        await _scripts.InvokeAsync(events.OnLoadOlder);
    }

    /// <summary>Presses Stop, which raises <c>OnStop</c>. The send button turns into Stop only while a message is
    /// streaming and the chat has <c>OnStop</c>, so otherwise this throws, as it does for a chat without its composer
    /// or with <c>Disabled</c> set.</summary>
    public async Task StopAsync()
    {
        var stop = Composer().QuerySelector("[data-part=send][data-stop]")
            ?? throw new InvalidOperationException("The chat shows no Stop button: no message is streaming, or it has "
                + "no OnStop.");
        await stop.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Chooses the files at these paths with the attach button, to go with the next message. A chat without
    /// its composer or <c>AllowAttachments</c>, with <c>Disabled</c> set, or still waiting on <c>OnSend</c>, throws.
    /// </summary>
    public async Task AttachAsync(params string[] paths)
    {
        ArgumentOutOfRangeException.ThrowIfZero(paths.Length, nameof(paths));
        await ChosenFiles.ChooseAsync(Files(), TbFileUploadDriver.FromPaths(paths));
    }

    /// <summary>Chooses files made in the test, such as <c>InputFileContent.CreateFromText("Day one", "route.txt")</c>,
    /// to go with the next message. Throws as the paths overload does.</summary>
    public async Task AttachAsync(params InputFileContent[] files)
    {
        ArgumentOutOfRangeException.ThrowIfZero(files.Length, nameof(files));
        await ChosenFiles.ChooseAsync(Files(), files);
    }

    private IElement Composer()
    {
        var composer = _find().QuerySelector(":scope > [data-part=composer]")
            ?? throw new InvalidOperationException("This chat has no composer; turn ShowComposer on.");
        return composer.QuerySelector("[data-part=input]")!.HasAttribute("disabled")
            ? throw new InvalidOperationException("This chat is disabled.")
            : composer;
    }

    private IRenderedComponent<InputFile> Files()
    {
        var input = Composer().QuerySelector("[data-part=attach] input[type=file]")
            ?? throw new InvalidOperationException("This chat doesn't take files; turn AllowAttachments on.");
        return input.HasAttribute("disabled")
            ? throw new InvalidOperationException("This chat is still sending; attach once OnSend has run.")
            : _scripts.InputFile(input.Id!);
    }
}

/// <summary>A <c>TbAiPrompt</c>, found by its <c>Label</c>. Responses are newest first, so index 0 is the latest. An
/// inline prompt has one at most, its suggestion.</summary>
public sealed class TbAiPromptDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbAiPromptDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The AI prompt.</summary>
    public IElement Element => _find();

    /// <summary>Each response's text, newest first.</summary>
    public IReadOnlyList<string> Responses => [.. Outputs().Select(output =>
        output.QuerySelector("[data-part=text]")!.TextContent.Trim())];

    /// <summary>Each response's status, newest first.</summary>
    public IReadOnlyList<AiPromptStatus> Statuses => [.. Outputs().Select(output =>
        Enum.Parse<AiPromptStatus>(output.GetAttribute("data-status")!, ignoreCase: true))];

    /// <summary>Whether an inline prompt is open.</summary>
    public bool IsOpen => _find().HasAttribute("data-open");

    /// <summary>The text an inline prompt works on, as it shows beside the suggestion, or an empty string before
    /// there's a suggestion or when the text is empty.</summary>
    public string Original => _find().QuerySelector("[data-part=original]")?.TextContent ?? "";

    /// <summary>Opens an inline prompt over its field's text, as pressing its button does. A prompt that isn't inline,
    /// or whose button is off because the prompt or its field is disabled or read-only, throws; an open one is left
    /// as it is.</summary>
    public async Task OpenAsync()
    {
        var prompt = _find();
        var trigger = prompt.ParentElement?.QuerySelector($"[aria-controls='{prompt.Id}'][data-part=trigger]")
            ?? throw new InvalidOperationException("This AI prompt isn't inline; only an inline prompt opens.");
        if (trigger.HasAttribute("disabled"))
        {
            throw new InvalidOperationException(
                "This AI prompt's button is off: the prompt, or the field it's in, is disabled or read-only.");
        }

        if (!prompt.HasAttribute("data-open"))
        {
            await trigger.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Puts an inline prompt's suggestion in place of the text it works on, and closes the prompt. A prompt
    /// with no suggestion, one still generating, or one whose field is disabled or read-only, throws.</summary>
    public Task AcceptAsync() => DecideAsync("accept", "Accept");

    /// <summary>Closes an inline prompt and leaves the text as it was. A prompt with no suggestion throws.</summary>
    public Task RejectAsync() => DecideAsync("reject", "Reject");

    /// <summary>Types the prompt in the box and generates, as pressing Enter does. A disabled prompt, a closed inline
    /// one, or one still generating, throws.</summary>
    public async Task PromptAsync(string prompt)
    {
        var composer = Composer();
        await composer.QuerySelector("[data-part=input]")!.InputAsync(new ChangeEventArgs { Value = prompt });
        // An inline prompt has no form of its own; Enter presses its generate button.
        if (composer.LocalName == "form")
        {
            await composer.SubmitAsync();
        }
        else
        {
            await composer.QuerySelector("[data-part=generate]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Clicks the suggestion with this text, which puts it in the box. A prompt without it throws.</summary>
    public async Task ChooseSuggestionAsync(string suggestion)
    {
        var button = Composer().QuerySelectorAll("[data-part=suggestion]")
            .FirstOrDefault(button => Choices.NameOf(button) == suggestion)
            ?? throw new InvalidOperationException($"This AI prompt has no suggestion \"{suggestion}\".");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Stops the response that's generating, as Escape does. A prompt with nothing generating throws.
    /// </summary>
    public async Task StopAsync()
    {
        var prompt = _find();
        if (!prompt.HasAttribute("data-generating"))
        {
            throw new InvalidOperationException("Nothing is generating in this AI prompt.");
        }

        await prompt.QuerySelector(":scope > [data-part=composer] [data-part=generate]")!
            .ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Copies a response's text, which the kit's <see cref="FakeBrowserService"/> records, and returns it,
    /// or null when nothing was copied or the app registered its own <c>IBrowserService</c>. A response with no text
    /// yet throws.</summary>
    public Task<string?> CopyAsync(int index = 0) => _scripts.CopiedByAsync(() => PressAsync(index, "copy", "Copy"));

    /// <summary>Generates a response again for its prompt. A prompt that's disabled or still generating throws.
    /// </summary>
    public Task RetryAsync(int index = 0) => PressAsync(index, "retry", "Retry");

    /// <summary>Inserts a response, which raises <c>OnInsert</c>. A prompt without <c>OnInsert</c> or that's disabled,
    /// or a response with no text yet, throws.</summary>
    public Task InsertAsync(int index = 0) => PressAsync(index, "insert", "Insert");

    private List<IElement> Outputs() =>
        [.. _find().QuerySelectorAll(":scope > [data-part=outputs] > [data-part=output]")];

    private async Task DecideAsync(string part, string name)
    {
        var button = (IsOpen ? Outputs().FirstOrDefault()?.QuerySelector($"[data-part={part}]") : null)
            ?? throw new InvalidOperationException($"This AI prompt has no suggestion to {name.ToLowerInvariant()}.");
        if (button.HasAttribute("disabled"))
        {
            throw new InvalidOperationException(
                $"{name} is off: the suggestion has no text yet, the prompt is disabled or generating, or its field "
                + "is disabled or read-only.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement Composer()
    {
        var prompt = _find();
        if (prompt.HasAttribute("popover") && !prompt.HasAttribute("data-open"))
        {
            throw new InvalidOperationException("This AI prompt is closed; open it with OpenAsync first.");
        }

        var composer = prompt.QuerySelector(":scope > [data-part=composer]")!;
        if (composer.QuerySelector("[data-part=input]")!.HasAttribute("disabled"))
        {
            throw new InvalidOperationException("This AI prompt is disabled.");
        }

        return prompt.HasAttribute("data-generating")
            ? throw new InvalidOperationException("This AI prompt is still generating; stop it or let it finish.")
            : composer;
    }

    private async Task PressAsync(int index, string part, string name)
    {
        var outputs = Outputs();
        if (index < 0 || index >= outputs.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index,
                $"There's no response at index {index}; this AI prompt has {outputs.Count}.");
        }

        var button = outputs[index].QuerySelector($"[data-part={part}]")
            ?? throw new InvalidOperationException("This AI prompt has no Insert; set OnInsert.");
        if (button.HasAttribute("disabled"))
        {
            throw new InvalidOperationException(
                $"{name} is off for this response: it has no text yet, or the prompt is disabled or generating.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}

/// <summary>A <c>TbCarousel</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbCarouselDriver
{
    private readonly Func<IElement> _find;

    internal TbCarouselDriver(Func<IElement> find) => _find = find;

    /// <summary>The carousel.</summary>
    public IElement Element => _find();

    /// <summary>How many slides there are.</summary>
    public int Count => Slides().Count;

    /// <summary>The index of the slide shown, or of the first one shown when several show side by side, from 0. During
    /// a move between slides, it's the slide arriving.</summary>
    public int ActiveIndex => Slides().FindIndex(slide => !slide.HasAttribute("hidden") && !slide.HasAttribute("inert"));

    /// <summary>Shows the next slide, as pressing Next does. On the last slide, or with several shown the last place,
    /// of a carousel that doesn't loop, Next is disabled, so this throws, as it does on a static page.</summary>
    public Task NextAsync() => PressAsync("next");

    /// <summary>Shows the previous slide, as pressing Previous does. On the first slide or place of a carousel that
    /// doesn't loop, Previous is disabled, so this throws, as it does on a static page.</summary>
    public Task PreviousAsync() => PressAsync("previous");

    /// <summary>Shows the slide at this index, from 0, or with several shown the place, as pressing its button in the
    /// picker does. A carousel without a picker throws, and so does one on a static page.</summary>
    public async Task GoToAsync(int index)
    {
        var picks = Unlocked().QuerySelectorAll(":scope > [data-part=picker] > [data-part=pick]");
        if (picks.Length == 0)
        {
            throw new InvalidOperationException("This carousel has no picker; use NextAsync and PreviousAsync.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, picks.Length);
        await picks[index].ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private async Task PressAsync(string part)
    {
        var button = Unlocked().QuerySelector($":scope > [data-part=controls] > [data-part={part}]")!;
        if (button.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"There's no {part} slide; the carousel doesn't loop.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement Unlocked() => _find() is var carousel && carousel.HasAttribute("data-static")
        ? throw new InvalidOperationException("On a static page the carousel's buttons do nothing; render the page "
            + "interactively to move it.")
        : carousel;

    private List<IElement> Slides() =>
        [.. _find().QuerySelectorAll(":scope > [data-part=slides] > [data-part=slide]")];
}

/// <summary>A <c>TbChip</c>, found by its text.</summary>
public sealed class TbChipDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbChipDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The chip.</summary>
    public IElement Element => _find();

    /// <summary>Whether a chip that toggles is selected.</summary>
    public bool IsSelected => _find().QuerySelector("[data-part=action]")!.GetAttribute("aria-pressed") == "true";

    /// <summary>Clicks the chip, as a user does: a chip that toggles is selected or cleared, one with an
    /// <c>OnClick</c> runs it, and one with an <c>Href</c> follows its link, taking the test's
    /// <c>NavigationManager</c> to its address. It throws for a chip that does nothing when clicked, a disabled chip,
    /// or one on a static page.</summary>
    public async Task ClickAsync()
    {
        var action = ChipParts.Unlocked(_find()).QuerySelector("[data-part=action]")!;
        if (action.LocalName is not ("button" or "a"))
        {
            throw new InvalidOperationException("This chip does nothing when clicked; give it an OnClick, an Href or a "
                + "SelectedChanged.");
        }

        // A link chip with no OnClick renders no click handler, so following its link is all a click does.
        if (action.HasAttribute("blazor:onclick"))
        {
            await action.ClickAsync(new MouseEventArgs { Detail = 1 });
        }

        _scripts.Follow(action);
    }

    /// <summary>Presses the chip's remove button, which raises <c>OnRemove</c>. A chip with no <c>OnRemove</c> has no
    /// remove button, so this throws, as it does for a disabled chip or one on a static page.</summary>
    public async Task RemoveAsync()
    {
        var remove = ChipParts.Unlocked(_find()).QuerySelector("[data-part=remove]") ?? throw new
            InvalidOperationException("This chip has no remove button; it shows only when OnRemove is set.");
        await remove.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}

/// <summary>A <c>TbChipGroup</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbChipGroupDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbChipGroupDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The group's list.</summary>
    public IElement Element => _find();

    /// <summary>The chips' texts, in order.</summary>
    public IReadOnlyList<string> Chips => [.. ChipParts.Only([.. _find().QuerySelectorAll(".tb-chip")])
        .Select(ChipParts.TextOf)];

    /// <summary>The chip in the group whose text is this.</summary>
    public TbChipDriver Chip(string text) =>
        new(() => ChipParts.Find([.. _find().QuerySelectorAll(".tb-chip")], text), _scripts);
}

internal static class ChipParts
{
    internal static string TextOf(IElement chip) => Choices.NameOf(chip.QuerySelector("[data-part=label]")!);

    // A tag input's tags and a multi-select's chosen options share the chip's class, but not its parts.
    internal static IEnumerable<IElement> Only(IEnumerable<IElement> chips) =>
        chips.Where(chip => chip.QuerySelector(":scope > [data-part=action]") is not null);

    internal static IElement Find(IReadOnlyList<IElement> chips, string text)
    {
        var found = Only(chips).Where(chip => TextOf(chip) == text).ToList();
        return found.Count == 1 ? found[0] : throw new InvalidOperationException(found.Count == 0
            ? $"No chip shows \"{text}\"." : $"{found.Count} chips show \"{text}\".");
    }

    internal static IElement Unlocked(IElement chip)
    {
        if (chip.ClassList.Contains("tb-chip--disabled"))
        {
            throw new InvalidOperationException("This chip is disabled, so a user can't click it.");
        }

        return chip.HasAttribute("data-static") ? throw new InvalidOperationException("On a static page a chip's "
            + "buttons do nothing; render the page interactively to use them.") : chip;
    }
}

/// <summary>A <c>TbButton</c> or <c>TbIconButton</c>, found by its accessible name.</summary>
public sealed class TbButtonDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbButtonDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The button.</summary>
    public IElement Element => _find();

    /// <summary>Whether the button is busy, as <c>Loading</c> or a click still running makes it; a busy button ignores
    /// clicks.</summary>
    public bool IsBusy => _find().GetAttribute("aria-busy") == "true";

    /// <summary>Whether a toggle button is pressed.</summary>
    public bool IsPressed => _find().GetAttribute("aria-pressed") == "true";

    /// <summary>Whether a toggle button shows its mixed state, on for only part of what it acts on.</summary>
    public bool IsMixed => _find().GetAttribute("aria-pressed") == "mixed";

    /// <summary>Whether the button is off, by its own <c>Disabled</c>, its group's or its form's, including one that
    /// stays focusable to show its <c>DisabledReason</c>. A busy button isn't disabled.</summary>
    public bool IsDisabled => _find().HasAttribute("data-disabled");

    /// <summary>The <c>DisabledReason</c> a disabled button shows and is described by, or null when it shows none.
    /// </summary>
    public string? DisabledReason => _find().QuerySelector(":scope > [data-part=reason]")?.TextContent;

    /// <summary>Clicks the button, as a user does, which raises its <c>OnClick</c>; a link button that opens in the
    /// same tab also takes the test's <c>NavigationManager</c> to its address. Throws for a busy or disabled button, and
    /// on a static page for any button but a link, since there it does nothing or the browser posts its form.</summary>
    public async Task ClickAsync()
    {
        var button = _find();
        if (button.GetAttribute("aria-busy") == "true")
        {
            throw new InvalidOperationException("The button is busy, so it ignores clicks until its Loading, its "
                + "form's submit or its running click ends.");
        }

        if (Choices.IsDisabled(button))
        {
            throw new InvalidOperationException("The button is disabled, so a user can't click it.");
        }

        if (button.LocalName != "a" && button.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the button does nothing, or the browser posts its "
                + "form; render the page interactively to use it.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(button);
    }
}

/// <summary>A <c>TbLink</c>, found by its accessible name.</summary>
public sealed class TbLinkDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbLinkDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The link.</summary>
    public IElement Element => _find();

    /// <summary>Clicks the link, as a user does, which raises its <c>OnClick</c> and waits until it has run; a link
    /// with an address that opens in the same tab also takes the test's <c>NavigationManager</c> there. Throws for a
    /// disabled link, and on a static page for a link without an address, since there it does nothing.</summary>
    public async Task ClickAsync()
    {
        var link = _find();
        if (Choices.IsDisabled(link))
        {
            throw new InvalidOperationException("The link is disabled, so a user can't click it.");
        }

        if (link.LocalName != "a" && link.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page a link without an address does nothing; render the "
                + "page interactively to use it.");
        }

        await link.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(link);
    }
}

/// <summary>A <c>TbNavMenu</c>, found by its navigation landmark's name.</summary>
public sealed class TbNavMenuDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbNavMenuDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The menu's list.</summary>
    public IElement Element => _find();

    /// <summary>The text of the link marked as the current page, or null when none is. A link stays current on the
    /// pages under its address, so when several are current, it's the one with the longest address.</summary>
    public string? Current => _find().QuerySelectorAll("[data-part=link][aria-current=page]")
        .MaxBy(link => link.GetAttribute("href")!.Length)?.QuerySelector(":scope > [data-part=label]") is { } label
            ? Choices.NameOf(label) : null;

    /// <summary>Follows the link with this text, through the groups named before it, as in
    /// <c>FollowAsync("Settings", "Profile")</c>. Each closed group opens as clicking it does, then the link's click
    /// runs and the test's <c>NavigationManager</c> goes to its address, unless it opens a new tab. Throws for a link
    /// in a closed group the path doesn't name, a closed group on a static page, which can't open, or a disabled link
    /// or group.</summary>
    public async Task FollowAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        await OpenAsync(path[..^1]);
        var link = Only(Within(path[..^1]), "[data-part=link]", path[^1], "links");
        if (link.Closest("[data-part=group-items][hidden]") is not null)
        {
            throw InClosedGroup(path[^1]);
        }

        if (link.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The link \"{path[^1]}\" is disabled.");
        }

        await link.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(link);
    }

    /// <summary>Whether the group at the end of this path is open, as in <c>IsExpanded("Settings", "Advanced")</c>.
    /// The groups before it are left as they are.</summary>
    public bool IsExpanded(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        return Only(Within(path[..^1]), "[data-part=group-toggle]", path[^1], "groups")
            .GetAttribute("aria-expanded") == "true";
    }

    /// <summary>Opens each closed group on this path, as in <c>ExpandAsync("Settings", "Advanced")</c>. Each opens as
    /// clicking it does, and the app's <c>ExpandedChanged</c> runs. Throws for a group in a closed group the path
    /// doesn't name, a closed group on a static page, or a disabled group.</summary>
    public async Task ExpandAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        await OpenAsync(path);
    }

    /// <summary>Closes the group at the end of this path, if it's open, as clicking it does, and the app's
    /// <c>ExpandedChanged</c> runs. The groups before it open first, as <c>ExpandAsync</c> opens them. Throws for a
    /// group in a closed group the path doesn't name, or on a static page for a group it would have to open or close.
    /// </summary>
    public async Task CollapseAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        await OpenAsync(path[..^1]);
        var toggle = VisibleToggle(path);
        if (toggle.GetAttribute("aria-expanded") == "true")
        {
            await ToggleAsync(toggle, path[^1], false);
        }
    }

    private static InvalidOperationException InClosedGroup(string item) => new($"\"{item}\" is in a closed group; "
        + "name the groups that contain it earlier in the path.");

    private async Task OpenAsync(string[] groups)
    {
        for (var depth = 1; depth <= groups.Length; depth++)
        {
            var toggle = VisibleToggle(groups[..depth]);
            if (toggle.GetAttribute("aria-expanded") != "true")
            {
                await ToggleAsync(toggle, groups[depth - 1], true);
            }
        }
    }

    // The button of the group at the end of the path, which mustn't be in a closed group the path doesn't name.
    private IElement VisibleToggle(string[] path)
    {
        var toggle = Only(Within(path[..^1]), "[data-part=group-toggle]", path[^1], "groups");
        return toggle.Closest("[data-part=group-items][hidden]") is null ? toggle : throw InClosedGroup(path[^1]);
    }

    private async Task ToggleAsync(IElement toggle, string group, bool expanded)
    {
        if (toggle.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The group \"{group}\" is disabled.");
        }

        if (_find().HasAttribute("data-static"))
        {
            throw new InvalidOperationException($"On a static page the group \"{group}\" doesn't "
                + $"{(expanded ? "open" : "close")}; render the page interactively to use it.");
        }

        // In a row, the browser opens and closes a group's popup and the popover script reports it; bUnit has neither,
        // so this reports it the same way.
        if (toggle.HasAttribute("popovertarget"))
        {
            var events = RowGroup(toggle);
            if (expanded)
            {
                // Opening one popup closes the one open before, as the browser does.
                foreach (var open in _find().QuerySelectorAll("[popovertarget][aria-expanded=true]"))
                {
                    var before = RowGroup(open);
                    await _scripts.InvokeAsync(() => before.OnToggle(false));
                }
            }

            await _scripts.InvokeAsync(() => events.OnToggle(expanded));
            return;
        }

        await toggle.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // The events the popover script calls back as a row's group opens and closes.
    private PopoverEvents RowGroup(IElement toggle) => _scripts.Attached(
        () => _scripts.Popover(toggle.GetAttribute("aria-controls")!),
        "The nav menu's popup script hasn't attached, as it does once the menu renders interactively.");

    // The menu, or the links of the group the path ends at. Found again for each step, since opening a group renders
    // new markup.
    private IElement Within(string[] groups)
    {
        var within = _find();
        foreach (var group in groups)
        {
            within = Only(within, "[data-part=group-toggle]", group, "groups").ParentElement!
                .QuerySelector(":scope > [data-part=group-items]")!;
        }

        return within;
    }

    // A match at this level wins over same-labeled ones in nested groups, so a label repeated deeper doesn't hide it.
    private static IElement Only(IElement within, string selector, string text, string kind)
    {
        var found = within.QuerySelectorAll(selector)
            .Where(part => Choices.NameOf(part.QuerySelector("[data-part=label]")!) == text).ToList();
        var own = found.Where(part => part.Closest("ul") == within).ToList();
        found = own.Count > 0 ? own : found;
        return found.Count == 1 ? found[0] : throw new InvalidOperationException(found.Count == 0
            ? $"The nav menu has no {kind[..^1]} that reads \"{text}\"." : $"{found.Count} {kind} read \"{text}\".");
    }
}

/// <summary>A <c>TbInsertDivider</c>, found by its <c>Label</c>.</summary>
public sealed class TbInsertDividerDriver
{
    private readonly Func<IElement> _find;

    internal TbInsertDividerDriver(Func<IElement> find) => _find = find;

    /// <summary>The divider.</summary>
    public IElement Element => _find();

    /// <summary>Presses the insert button, which raises <c>OnInsert</c>. Throws for a disabled divider, or on a static
    /// page, where the button does nothing.</summary>
    public async Task InsertAsync()
    {
        var divider = _find();
        if (divider.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the insert button does nothing; render the page "
                + "interactively to use it.");
        }

        var insert = divider.QuerySelector("[data-part=insert]")!;
        if (Choices.IsDisabled(insert))
        {
            throw new InvalidOperationException("This insert divider is disabled.");
        }

        await insert.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}

/// <summary>A <c>TbText</c> with <c>ShowFullText</c> or <c>MaxLength</c>, found by its whole text.</summary>
public sealed class TbTextDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;
    private TextCut? _cut;

    internal TbTextDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The text.</summary>
    public IElement Element => _find();

    /// <summary>Whether the text is cut off. <c>MaxLength</c> cuts it as it renders. Only a browser can measure
    /// whether <c>MaxLines</c> does, so in bUnit it is cut once <see cref="SetCutAsync"/> says so.</summary>
    public bool IsCut => _find().HasAttribute("data-cut");

    /// <summary>The whole text, which screen readers read and which the tooltip shows when the text is cut off.
    /// </summary>
    public string FullText => FullTextOf(_find())!;

    /// <summary>The text as it shows: cut to <c>MaxLength</c>, at the end or in the middle, or whole. Only a browser
    /// fits a middle cut to its box, so in bUnit this reads the <c>MaxLength</c> cut or the whole text.</summary>
    public string ShownText => _find().QuerySelector(":scope > [data-part=shortened]")?.TextContent ?? FullText;

    /// <summary>Tells text with <c>MaxLines</c> and <c>ShowFullText</c> whether its box cuts it off, as its script does
    /// in a browser whenever the box or the text changes.</summary>
    public async Task SetCutAsync(bool cut)
    {
        var events = _cut ??= _scripts.Text(_find());
        await _scripts.InvokeAsync(() => events.OnCut(cut, false));
    }

    // Read as a browser shows it, with the markup's line breaks and indents as single spaces.
    internal static string? FullTextOf(IElement text) =>
        text.QuerySelector(":scope > [data-part=full-text]") is { } full
            ? string.Join(' ', full.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            : null;
}

/// <summary>A <c>TbSpeechToText</c>, found by its button's <c>Label</c>.</summary>
public sealed class TbSpeechToTextDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbSpeechToTextDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The speech to text, around its button.</summary>
    public IElement Element => _find().Closest(".tb-speech-to-text")!;

    /// <summary>Whether the button shows, which it does where the browser recognizes speech or, with <c>Recognize</c>,
    /// can record.</summary>
    public bool IsAvailable => _find().Closest(".tb-speech-to-text")?.HasAttribute("hidden") == false;

    /// <summary>Whether it is listening.</summary>
    public bool IsListening => _find().GetAttribute("aria-pressed") == "true";

    /// <summary>Presses the button to start listening. Throws while it's listening already, or hidden.</summary>
    public Task StartAsync() => PressAsync(listening: false);

    /// <summary>Presses the button to stop listening. Throws while it isn't listening.</summary>
    public Task StopAsync() => PressAsync(listening: true);

    /// <summary>Hands this phrase to the app as the browser would on hearing it, which raises <c>OnText</c>. Without
    /// <c>Continuous</c> it then stops listening, as the browser does after one phrase. Throws while it isn't
    /// listening, or when it records for <c>Recognize</c>; start it with <see cref="StartAsync"/> first.</summary>
    public async Task SayAsync(string text)
    {
        var events = BrowserRecognition();
        await _scripts.InvokeAsync(async () =>
        {
            var ends = events.SessionAPhraseEnds;
            await events.OnText(text);
            if (ends is { } session)
            {
                await events.OnStopped(session);
            }
        });
    }

    /// <summary>Hands the app these words as the browser would while it's still recognizing a phrase, which raises
    /// <c>OnInterimText</c>, and returns once the app has handled them; it keeps listening. Throws while it isn't
    /// listening, or when it records for <c>Recognize</c>; start it with <see cref="StartAsync"/> first.</summary>
    public async Task SayInterimAsync(string text)
    {
        var events = BrowserRecognition();
        await _scripts.InvokeAsync(() => events.OnInterimText(text));
    }

    /// <summary>Hands the button this audio as what the microphone recorded, and presses it to stop recording, which
    /// hands the recording to <c>Recognize</c>, with the content type <c>audio/webm</c>. Returns once the app has
    /// handled the text it returned. Empty audio isn't handed over, and only stops the button. Throws while it isn't recording; give it a
    /// <c>Recognize</c> and start it with <see cref="StartAsync"/> first.</summary>
    public async Task RecordAsync(byte[] audio)
    {
        var events = Listening();
        if (events.SessionRecorded is not { } session)
        {
            throw new InvalidOperationException("The dictation button listens through the browser's speech "
                + "recognition; it records only with Recognize. Hand it a phrase with SayAsync.");
        }

        await PressAsync(listening: true);
        await _scripts.InvokeAsync(() =>
            events.OnRecorded(session, audio.Length == 0 ? null : new RecordedAudio(audio), "audio/webm"));
    }

    private SpeechToTextEvents BrowserRecognition()
    {
        var events = Listening();
        return events.SessionRecorded is null ? events : throw new InvalidOperationException("The dictation button "
            + "records for Recognize; hand it audio with RecordAsync.");
    }

    private SpeechToTextEvents Listening() => IsListening ? _scripts.SpeechToText(_find())
        : throw new InvalidOperationException("The dictation button isn't listening; call StartAsync first.");

    private async Task PressAsync(bool listening)
    {
        if (!IsAvailable)
        {
            throw new InvalidOperationException("The dictation button is hidden; it stays hidden until its script "
                + "finds the browser's speech recognition or, with Recognize, a way to record.");
        }

        if (IsListening != listening)
        {
            throw new InvalidOperationException(listening ? "The dictation button isn't listening."
                : "The dictation button is listening already.");
        }

        await _find().ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}

// A recording as the dictation button's script hands one over, read from these bytes.
internal sealed class RecordedAudio(byte[] audio) : IJSStreamReference
{
    public long Length => audio.Length;

    // As Blazor's does, it refuses a recording larger than the reader allows.
    public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000,
        CancellationToken cancellationToken = default) => audio.Length > maxAllowedSize
        ? throw new ArgumentOutOfRangeException(nameof(maxAllowedSize), $"The recording of {audio.Length} bytes is "
            + $"larger than the {maxAllowedSize} allowed.")
        : ValueTask.FromResult<Stream>(new MemoryStream(audio, writable: false));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>A <c>TbInPlaceEditor</c>, found by its <c>Label</c>.</summary>
public sealed class TbInPlaceEditorDriver
{
    private readonly Func<IElement> _find;

    internal TbInPlaceEditorDriver(Func<IElement> find) => _find = find;

    /// <summary>The editor.</summary>
    public IElement Element => _find();

    /// <summary>Whether the editor shows, rather than the value.</summary>
    public bool IsEditing => _find().HasAttribute("data-editing");

    /// <summary>The value's text while it shows, or the placeholder while it's empty.</summary>
    public string Text => _find().QuerySelector("[data-part=value]")?.TextContent.Trim()
        ?? throw new InvalidOperationException("The in-place editor is editing; save or cancel it to read its value.");

    /// <summary>The error the editor shows after its <c>OnSave</c> failed to save the draft, or null. A field's own
    /// message is read through the field's helper.</summary>
    public string? Error => _find().QuerySelector(":scope > [data-part=error]")?.TextContent.Trim();

    /// <summary>Presses the value to start editing it. Throws while it's editing already, or disabled.</summary>
    public async Task EditAsync()
    {
        var display = _find().QuerySelector("[data-part=display]")
            ?? throw new InvalidOperationException("The in-place editor is editing already.");
        if (display.HasAttribute("disabled"))
        {
            throw new InvalidOperationException("This in-place editor is disabled.");
        }

        await display.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Presses the save button and waits until the save has finished, the app's <c>OnSave</c> included. The
    /// value then shows the draft. If a field rejects the draft, the editor stays open with the field's message; if
    /// <c>OnSave</c> fails, it stays open and <see cref="Error"/> reads the message. Throws while the value shows.
    /// </summary>
    public Task SaveAsync() => PressAsync("save");

    /// <summary>Presses the cancel button, which throws the draft away. Throws while the value shows.</summary>
    public Task CancelAsync() => PressAsync("cancel");

    private async Task PressAsync(string part)
    {
        var button = _find().QuerySelector($"[data-part={part}]")
            ?? throw new InvalidOperationException("The in-place editor isn't editing; call EditAsync first.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}

/// <summary>A <c>TbDescriptionList</c>: terms and their values.</summary>
public sealed class TbDescriptionListDriver
{
    private readonly Func<IElement> _find;

    internal TbDescriptionListDriver(Func<IElement> find) => _find = find;

    /// <summary>The description list.</summary>
    public IElement Element => _find();

    /// <summary>The terms, in order.</summary>
    public IReadOnlyList<string> Terms =>
        [.. Items().Select(item =>
            Notices.Collapsed(item.QuerySelector(":scope > [data-part=term]")!.TextContent))];

    /// <summary>The value of the term with this text, as it shows, or an empty string for a blank value, which shows a
    /// dash. Throws when no term has the text.</summary>
    public string ValueOf(string term)
    {
        var item = Items().FirstOrDefault(each =>
                Notices.Collapsed(each.QuerySelector(":scope > [data-part=term]")!.TextContent) == term)
            ?? throw new InvalidOperationException($"No term reads \"{term}\"; the terms are "
                + string.Join(", ", Terms.Select(each => $"\"{each}\"")) + ".");
        // A blank value's dash and the words screen readers hear for it, and a tooltip's bubble, aren't shown text.
        var value = (IElement)item.QuerySelector(":scope > [data-part=value]")!.Clone();
        foreach (var hidden in value.QuerySelectorAll("[aria-hidden=true], .tb-visually-hidden, [role=tooltip]"))
        {
            hidden.Remove();
        }

        return Notices.Collapsed(value.TextContent);
    }

    // The list's own pairs, not those of another list inside a value.
    private IEnumerable<IElement> Items() =>
        _find().QuerySelectorAll(":scope > [data-part=list] > [data-part=item]");
}

/// <summary>A <c>TbStatistic</c>: a label, its value and the change against an earlier period.</summary>
public sealed class TbStatisticDriver
{
    private readonly Func<IElement> _find;

    internal TbStatisticDriver(Func<IElement> find) => _find = find;

    /// <summary>The statistic.</summary>
    public IElement Element => _find();

    /// <summary>The value as it shows, with what sits before and after it a space apart, such as "42.2 km", or an
    /// empty string while there is no value, which shows a dash, or while it loads.</summary>
    // The dash, a skeleton and the words screen readers hear in place of a value aren't shown text.
    public string Value => string.Join(' ', _find().QuerySelector(":scope > [data-part=value]")!.Children
        .Where(part => part.GetAttribute("aria-hidden") != "true" && !part.ClassList.Contains("tb-visually-hidden"))
        .Select(part => Notices.Collapsed(part.TextContent)).Where(text => text.Length > 0));

    /// <summary>The change as screen readers hear it, with its direction in words, such as "up 12% from last month",
    /// or an empty string without a change or while it loads.</summary>
    public string Delta => Notices.Collapsed(
        _find().QuerySelector(":scope > [data-part=delta] > .tb-visually-hidden")?.TextContent ?? "");

    /// <summary>Whether it is loading, which shows skeletons in place of the value and the change.</summary>
    public bool IsBusy => _find().GetAttribute("aria-busy") == "true";
}

/// <summary>A <c>TbBadge</c>: a count or a dot, on its own or on the content it marks.</summary>
public sealed class TbBadgeDriver
{
    private readonly Func<IElement> _find;

    internal TbBadgeDriver(Func<IElement> find) => _find = find;

    /// <summary>The badge's host, around the content it marks and the badge itself.</summary>
    public IElement Element => _find();

    /// <summary>Whether the badge shows: it hides while <c>Visible</c> is off, or its count is 0 without
    /// <c>ShowZero</c>.</summary>
    public bool IsShown => Badge() is not null;

    /// <summary>The badge's <c>Count</c>, even past its <c>Max</c>, or null for a dot or a badge that doesn't show.
    /// </summary>
    public int? Count => Badge()?.GetAttribute("data-count") is { Length: > 0 } count
        ? int.Parse(count, CultureInfo.InvariantCulture) : null;

    /// <summary>The count as it shows, such as "99+" past its <c>Max</c>, or an empty string for a dot or a badge that
    /// doesn't show.</summary>
    public string Text => Notices.Collapsed(Badge()?.QuerySelector(":scope > [data-part=count]")?.TextContent ?? "");

    /// <summary>The <c>Label</c> screen readers hear in place of the count, or null without one.</summary>
    public string? Label => Badge()?.QuerySelector(":scope > .tb-visually-hidden")?.TextContent;

    private IElement? Badge() => _find().QuerySelector(":scope > [data-part=badge]");
}

/// <summary>A <c>TbEmptyState</c>: what's missing, or a result page, with what to do next.</summary>
public sealed class TbEmptyStateDriver
{
    private readonly Func<IElement> _find;

    internal TbEmptyStateDriver(Func<IElement> find) => _find = find;

    /// <summary>The empty state.</summary>
    public IElement Element => _find();

    /// <summary>The title it shows: its <c>Title</c>, or its <c>Status</c>'s.</summary>
    public string Title => Notices.Collapsed(_find().QuerySelector(":scope > [data-part=title]")!.TextContent);

    /// <summary>The text under the title, its <c>Description</c> or <c>ChildContent</c>, or an empty string without
    /// either.</summary>
    public string Description =>
        Notices.Collapsed(_find().QuerySelector(":scope > [data-part=description]")?.TextContent ?? "");
}

/// <summary>A <c>TbRatingDisplay</c>: stars that show a rating, such as 4.3 out of 5.</summary>
public sealed class TbRatingDisplayDriver
{
    private readonly Func<IElement> _find;

    internal TbRatingDisplayDriver(Func<IElement> find) => _find = find;

    /// <summary>The rating display.</summary>
    public IElement Element => _find();

    /// <summary>The rating the stars show, rounded to a tenth and kept between 0 and <see cref="Max"/>, such as 4.3.
    /// </summary>
    public double Value => double.Parse(_find().GetAttribute("data-value")!, CultureInfo.InvariantCulture);

    /// <summary>How many stars there are.</summary>
    public int Max => _find().QuerySelectorAll("[data-part=star]").Length;

    /// <summary>What shows after the stars, the value and the <c>End</c> content a space apart, such as
    /// "4.3 (128 reviews)", or an empty string without either.</summary>
    public string Text => string.Join(' ', _find().Children
        .Where(part => part.GetAttribute("data-part") is "value" or "end")
        .Select(part => Notices.Collapsed(part.TextContent)).Where(text => text.Length > 0));
}

/// <summary>A <c>TbAsyncContent</c>, found by its <c>Label</c>.</summary>
public sealed class TbAsyncContentDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbAsyncContentDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The region.</summary>
    public IElement Element => _find();

    /// <summary>What it shows: loading, failed, empty, no matches or the content. A reload keeps the state of what it
    /// shows; <see cref="IsBusy"/> says it's loading.</summary>
    public AsyncContentState State =>
        Enum.Parse<AsyncContentState>(_find().GetAttribute("data-state")!.Replace("-", ""), ignoreCase: true);

    /// <summary>Whether a load is running, a first load or a reload.</summary>
    public bool IsBusy => State == AsyncContentState.Loading || _find().GetAttribute("aria-busy") == "true";

    /// <summary>Waits until no load is running and the first one has finished, loaded or failed.</summary>
    public async Task WaitUntilLoadedAsync()
    {
        _find();
        await _scripts.WaitForAsync(() => !IsBusy && State != AsyncContentState.Loading);
    }

    /// <summary>Presses the Retry button a failed load shows, and returns once the load it starts has finished. Throws
    /// when no Retry button shows: the load hasn't failed, or its <c>FailedContent</c> has buttons of its own.
    /// </summary>
    public async Task RetryAsync()
    {
        var retry = _find().QuerySelector(":scope > [data-part=failed] [data-part=retry]")
            ?? throw new InvalidOperationException(State == AsyncContentState.Failed
                ? "The failure shows no Retry button; its FailedContent has buttons of its own."
                : "No load has failed, so there's no Retry button.");
        await retry.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}

/// <summary>A <c>TbErrorBoundary</c>'s message, shown in place of its content once it has caught an error.</summary>
public sealed class TbErrorBoundaryDriver
{
    private readonly Func<IElement> _find;

    internal TbErrorBoundaryDriver(Func<IElement> find) => _find = find;

    /// <summary>The message's alert.</summary>
    public IElement Element => _find();

    /// <summary>The message it shows, such as "Something went wrong.", with runs of whitespace collapsed.</summary>
    public string Message => Notices.Message(_find());

    /// <summary>Presses Retry, which shows the content again, or the message again if the content throws again. Throws
    /// when the message has no Retry button: with <c>ShowRetry</c> off, or on a static page.</summary>
    public async Task RetryAsync()
    {
        var retry = _find().QuerySelector("[data-part=retry]")
            ?? throw new InvalidOperationException("The error boundary's message has no Retry button.");
        await retry.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}

/// <summary>A <c>TbSmartPaste</c>, found by its button's <c>Label</c>.</summary>
public sealed class TbSmartPasteDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbSmartPasteDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_find, _findAll) = (find, findAll);

    /// <summary>The smart paste, around its button and status.</summary>
    public IElement Element => _find();

    /// <summary>What it last showed beside the button, such as "Filled 3 fields", or an empty string before the first
    /// paste.</summary>
    public string Status => _find().QuerySelector("[data-part=status]")!.TextContent.Trim();

    /// <summary>Presses the button, enters this text in the box that opens, and fills the form from it, which calls
    /// <c>Extract</c>. bUnit has no clipboard to read, so the box opens as it does where the browser won't share the
    /// clipboard. A disabled button throws.</summary>
    public async Task PasteAsync(string text)
    {
        var button = _find().QuerySelector("[data-part=button]")!;
        if (button.HasAttribute("disabled"))
        {
            throw new InvalidOperationException("The smart paste button is disabled.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        await Box().QuerySelector("[data-part=text]")!.ChangeAsync(new ChangeEventArgs { Value = text });
        await Box().QuerySelector("[data-part=fill]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // A modal box opens one at a time, so the open one is this button's.
    private IElement Box() => _findAll("dialog.tb-smart-paste__box:not([data-leaving])").SingleOrDefault()
        ?? throw new InvalidOperationException("The paste box didn't open. It opens only when the clipboard can't be "
            + "read, so a test that sets up the script's readClipboard to return text fills the form without it.");
}

/// <summary>The page's <c>TbBackToTop</c>.</summary>
public sealed class TbBackToTopDriver
{
    private readonly Func<IElement> _find;

    internal TbBackToTopDriver(Func<IElement> find) => _find = find;

    /// <summary>The back to top, around its button.</summary>
    public IElement Element => _find();

    /// <summary>Presses the button, or the first button of the app's own <c>ChildContent</c>. In bUnit it is there
    /// whether or not the page has scrolled, since only a browser scrolls.</summary>
    public async Task ClickAsync() =>
        await _find().QuerySelector("[data-part=button], button")!.ClickAsync(new MouseEventArgs { Detail = 1 });
}

/// <summary>A <c>TbToolbar</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbToolbarDriver
{
    private readonly Func<IElement> _find;

    internal TbToolbarDriver(Func<IElement> find) => _find = find;

    /// <summary>The toolbar.</summary>
    public IElement Element => _find();

    /// <summary>Clicks the toolbar's button with this name, as a user does. bUnit lays nothing out, so no button moves
    /// into the overflow menu. Throws for a disabled button, or on a static page, where the buttons do nothing.
    /// </summary>
    public async Task ClickAsync(string button)
    {
        var toolbar = _find();
        if (toolbar.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the toolbar's buttons do nothing; render the page "
                + "interactively to use them.");
        }

        // The overflow menu's button, hidden until a button moves into the menu, isn't one of the toolbar's own, and
        // a menu's items are <button> elements with a menu item role.
        var buttons = toolbar.QuerySelectorAll("button:not([role]), button[role=button]")
            .Where(found => found.Closest("[data-part=overflow]") is null && Choices.NameOf(found) == button).ToList();
        var only = buttons.Count == 1 ? buttons[0] : throw new InvalidOperationException(buttons.Count == 0
            ? $"The toolbar has no button named \"{button}\"."
            : $"The toolbar has {buttons.Count} buttons named \"{button}\".");
        if (Choices.IsDisabled(only))
        {
            throw new InvalidOperationException($"The toolbar button \"{button}\" is disabled.");
        }

        await only.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}

/// <summary>A <c>TbRibbon</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbRibbonDriver
{
    private readonly Func<IElement> _find;
    private readonly TbTabsDriver _tabs;

    internal TbRibbonDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
    {
        _find = find;
        _tabs = new(() => find().QuerySelector(":scope > .tb-tabs > [role=tablist]")!, findAll, scripts);
    }

    /// <summary>The ribbon.</summary>
    public IElement Element => _find();

    /// <summary>The tabs' titles, in order.</summary>
    public IReadOnlyList<string> Tabs => _tabs.Tabs;

    /// <summary>The selected tab's title.</summary>
    public string? Selected => _tabs.Selected;

    /// <summary>Selects the tab with this title, as clicking it does.</summary>
    public Task SelectAsync(string tab) => _tabs.SelectAsync(tab);

    /// <summary>The names of the selected tab's groups, in order.</summary>
    public IReadOnlyList<string> Groups => Own(Commands?.QuerySelectorAll("[data-part=group-label]"))
        .Select(Choices.NameOf).ToList();

    /// <summary>Whether the ribbon is collapsed to its tabs.</summary>
    public bool IsCollapsed => _find().HasAttribute("data-collapsed");

    /// <summary>Collapses the ribbon to its tabs with its collapse button, unless it already is. Throws for a ribbon
    /// without <c>Collapsible</c>, which has no such button, or on a static page.</summary>
    public Task CollapseAsync() => SetCollapsedAsync(true);

    /// <summary>Shows a collapsed ribbon's commands again with its collapse button, unless they already show. Throws
    /// for a ribbon without <c>Collapsible</c>, which has no such button, or on a static page.</summary>
    public Task ExpandAsync() => SetCollapsedAsync(false);

    private async Task SetCollapsedAsync(bool collapsed)
    {
        if (_find().HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the ribbon can't collapse; render the page "
                + "interactively to collapse it.");
        }

        var button = Own(_find().QuerySelectorAll("[data-part=collapse]")).FirstOrDefault()
            ?? throw new InvalidOperationException(
                "The ribbon has no collapse button; set Collapsible to give it one.");
        if (IsCollapsed != collapsed)
        {
            await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Clicks the button with this name in the selected tab, as a user does. Throws for a disabled button,
    /// a name the selected tab doesn't have, or a static page, where the buttons do nothing. bUnit runs no script, so
    /// a collapsed ribbon's button is clicked directly, without showing its commands first.</summary>
    public async Task ClickAsync(string button)
    {
        // Leaves out a menu's items, which are <button> elements with a menu item role, and the buttons that groups
        // collapse into, which only a browser shows.
        var all = Commands?.QuerySelectorAll("button:not([role], [data-part=group-button]), button[role=button]");
        var buttons = Own(all).Where(found => Choices.NameOf(found) == button).ToList();
        var only = buttons.Count == 1 ? buttons[0] : throw new InvalidOperationException(buttons.Count == 0
            ? $"The ribbon's selected tab has no button named \"{button}\"."
            : $"The ribbon's selected tab has {buttons.Count} buttons named \"{button}\".");
        if (only.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the ribbon's buttons do nothing; render the page "
                + "interactively to use them.");
        }

        if (Choices.IsDisabled(only))
        {
            throw new InvalidOperationException($"The ribbon button \"{button}\" is disabled.");
        }

        await only.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Follows these key tips in turn, as pressing Alt and then each key does: a tab's selects the tab, and
    /// a button's clicks it, in the selected tab or beside the tabs. Each call starts from Alt. bUnit runs no
    /// script, so no badge shows, a group's key tip opens nothing, and a field's moves no focus. Throws for a key
    /// tip the ribbon doesn't have at that point, for a key after the one that chose a command, for a disabled
    /// control, and on a static page, where key tips don't work.</summary>
    public async Task PressKeyTipsAsync(params string[] keyTips)
    {
        var root = _find();
        if (root.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the ribbon has no key tips; render the page "
                + "interactively to use them.");
        }

        var inTab = false;
        var ended = false;
        foreach (var keyTip in keyTips)
        {
            if (ended)
            {
                throw new InvalidOperationException(
                    $"Key tips end once a command is chosen, so \"{keyTip}\" has nothing to reach.");
            }

            var showing = inTab ? Own(Commands?.QuerySelectorAll("[data-key-tip]")) : BesideTheCommands();
            var control = showing.FirstOrDefault(found => string.Equals(found.GetAttribute("data-key-tip"),
                    keyTip, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException(inTab
                    ? $"The ribbon's selected tab has no key tip \"{keyTip}\"."
                    : $"The ribbon has no key tip \"{keyTip}\" on its tabs or beside them.");
            if (Choices.IsDisabled(control))
            {
                throw new InvalidOperationException($"The ribbon control with the key tip \"{keyTip}\" is disabled.");
            }

            // A tab's key and a collapsed group's leave the key tips showing, and any other key ends them.
            var isTab = control.GetAttribute("role") == "tab";
            inTab |= isTab;
            ended = !isTab && control.GetAttribute("data-part") != "group-button";
            // An element around a field has nothing to click.
            if (control.LocalName == "button")
            {
                await control.ClickAsync(new MouseEventArgs { Detail = 1 });
            }
        }
    }

    // The controls with key tips in the tabs' row: the tabs, and what sits before and after them.
    private IEnumerable<IElement> BesideTheCommands()
    {
        var root = _find();
        return Own(root.QuerySelectorAll("[data-key-tip]"))
            .Where(control => control.Closest("[role=tabpanel]") is not { } panel || !root.Contains(panel));
    }

    // What is inside a ribbon that is itself inside this one, as in a dialog written in a group, isn't this ribbon's.
    private IEnumerable<IElement> Own(IEnumerable<IElement>? found)
    {
        var root = _find();
        return (found ?? []).Where(element => element.Closest(".tb-ribbon") == root);
    }

    // The selected tab's row of commands: the other tabs' rows stay in the markup, hidden, once they have been shown.
    // The path starts at the ribbon, so a tab panel around the ribbon isn't taken for one of its own.
    private IElement? Commands => _find()
        .QuerySelector(":scope > .tb-tabs > [role=tabpanel]:not([hidden]) > [data-part=commands]");
}

/// <summary>A <c>TbTooltip</c>, found by its trigger's name or the trigger itself.</summary>
public sealed class TbTooltipDriver
{
    private readonly Func<IElement> _find;

    internal TbTooltipDriver(Func<IElement> find) => _find = find;

    /// <summary>The tooltip's anchor, around its trigger and bubble.</summary>
    public IElement Element => _find();

    /// <summary>The tooltip's text. bUnit's markup holds it from the start, so nothing has to show it first.</summary>
    public string Text => _find().QuerySelector(":scope > [role=tooltip]") is { } bubble
        ? Notices.Collapsed(bubble.TextContent)
        : throw new InvalidOperationException("This tooltip shows nothing: it's disabled or has no text.");

    /// <summary>What the tooltip's <c>Open</c> holds it at: true or false, or null while hover and focus decide.
    /// </summary>
    public bool? IsOpen => _find().QuerySelector(":scope > [role=tooltip]")?.GetAttribute("data-open") switch
    {
        "true" => true,
        "false" => false,
        _ => null,
    };
}

/// <summary>A <c>TbPopconfirm</c>, found by its trigger's name.</summary>
public sealed class TbPopconfirmDriver
{
    private readonly string _trigger;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbPopconfirmDriver(string trigger, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_trigger, _findAll) = (trigger, findAll);

    /// <summary>The popconfirm, around its trigger and panel.</summary>
    public IElement Element =>
        PopoverTriggers.Find(_findAll, _trigger, "popconfirm", refuseDisabled: false).Closest(".tb-popover")!;

    /// <summary>Presses the confirm button, which raises <c>OnConfirm</c>. In bUnit the button works without
    /// opening the panel first. A disabled popconfirm throws, since a user can't open it.</summary>
    public async Task ConfirmAsync() => await PressAsync("confirm");

    /// <summary>Presses the cancel button, which raises <c>OnCancel</c>. A disabled popconfirm throws.</summary>
    public async Task CancelAsync() => await PressAsync("cancel");

    private Task PressAsync(string part)
    {
        var trigger = PopoverTriggers.Find(_findAll, _trigger, "popconfirm", refuseDisabled: true);
        var button = _findAll($"[id='{trigger.GetAttribute("aria-controls")}'] [data-part={part}]").SingleOrDefault()
            ?? throw new InvalidOperationException($"The popover that \"{_trigger}\" opens isn't a popconfirm.");
        return button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}

/// <summary>A <c>TbTextField</c> or <c>TbCodeField</c>, found by its label.</summary>
public sealed class TbTextFieldDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbTextFieldDriver(Func<IElement> find, ScriptCalls scripts) : base(find) =>
        (_find, _scripts) = (find, scripts);

    /// <summary>The text the field shows.</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>Waits until the field shows this text, such as once the app has filled it in after a load. Throws once
    /// bUnit's wait times out, naming the text last read.</summary>
    public Task ExpectTextAsync(string text) => Retry.UntilAsync(_scripts, () => Text, shown => shown == text,
        "the text", $"\"{text}\"", shown => $"\"{shown}\"");

    /// <summary>Types this text into the field and commits it, as typing and then leaving the field does. It sends
    /// whichever of the input and change events the field listens for, so a mask or check runs as in a browser. A
    /// read-only or disabled field throws, since a user can't type into it.</summary>
    public async Task EnterAsync(string text)
    {
        Typing.ThrowIfLocked(_find(), "text");
        if (_find().HasAttribute("blazor:oninput"))
        {
            await _find().InputAsync(new ChangeEventArgs { Value = text });
        }

        if (_find().HasAttribute("blazor:onchange"))
        {
            await _find().ChangeAsync(new ChangeEventArgs { Value = text });
        }

        await LeaveAsync();
    }

    /// <summary>Presses Enter in the field, as a user does, and waits until its <c>OnEnter</c> has run. Throws for a
    /// field without an <c>OnEnter</c>, a multi-line field, where Enter adds a line, and a disabled field.</summary>
    public async Task PressEnterAsync()
    {
        var input = _find();
        if (Choices.IsDisabled(input))
        {
            throw new InvalidOperationException("This field is disabled, so a user can't press Enter in it.");
        }

        if (!input.HasAttribute("blazor:ontbenter"))
        {
            throw new InvalidOperationException("This field has no OnEnter for Enter to raise, or takes several "
                + "lines, where Enter adds a line.");
        }

        await input.TriggerEventAsync("ontbenter", EventArgs.Empty);
    }

    /// <summary>Whether a <c>Revealable</c> password field shows its password.</summary>
    public bool IsPasswordShown => RevealButton()?.GetAttribute("aria-pressed") == "true";

    /// <summary>Shows the password with the field's show-password button, as a user does, unless it shows already. A
    /// field that isn't <c>Revealable</c>, or is read-only or disabled, throws.</summary>
    public async Task ShowPasswordAsync() => await RevealAsync(true);

    /// <summary>Hides the password with the field's show-password button, unless it's hidden already, and throws as
    /// <see cref="ShowPasswordAsync"/> does.</summary>
    public async Task HidePasswordAsync() => await RevealAsync(false);

    private IElement? RevealButton() => _find().Closest(".tb-field")?.QuerySelector("[data-part=reveal]");

    private async Task RevealAsync(bool shown)
    {
        var button = RevealButton() ?? throw new InvalidOperationException(
            "The field has no show-password button; make it Revealable, with Type set to Password.");
        if (button.HasAttribute("disabled"))
        {
            throw new InvalidOperationException("The field is read-only or disabled, so its password stays hidden.");
        }

        if (IsPasswordShown != shown)
        {
            await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }
}

/// <summary>A <c>TbCheckbox</c> or <c>TbSwitch</c>, found by its label.</summary>
public sealed class TbCheckboxDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbCheckboxDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>Whether it's checked, or on for a switch.</summary>
    public bool IsChecked => _find().HasAttribute("checked");

    /// <summary>Whether a <c>bool?</c> checkbox is mixed, for a null value; on a static page the box itself doesn't
    /// show it.</summary>
    public bool IsIndeterminate => _find().Closest("[data-commits]")?.HasAttribute("data-indeterminate") == true;

    /// <summary>Checks it, as clicking it does, unless it's checked already. A read-only or disabled one throws, and so
    /// does one on a static page, which posts with its form.</summary>
    public async Task CheckAsync() => await SetAsync(true);

    /// <summary>Unchecks it, as clicking it does, unless it's unchecked already, and throws as
    /// <see cref="CheckAsync"/> does.</summary>
    public async Task UncheckAsync() => await SetAsync(false);

    private Task SetAsync(bool on)
    {
        var box = _find();
        Choices.ThrowIfLocked(box);
        return IsChecked == on ? Task.CompletedTask : box.ChangeAsync(new ChangeEventArgs { Value = on });
    }
}

/// <summary>A <c>TbCheckboxGroup</c>, found by its label. Its options are named by their text.</summary>
public sealed class TbCheckboxGroupDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbCheckboxGroupDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The checked options' names, in order.</summary>
    public IReadOnlyList<string> Checked => [.. Options().Where(option => option.Input.HasAttribute("checked"))
        .Select(option => option.Name)];

    /// <summary>Checks the options with these names, as clicking them does, leaving the others as they are. A
    /// disabled group or option throws, and so does a group on a static page.</summary>
    public async Task CheckAsync(params string[] options) => await SetAsync(options, on: true);

    /// <summary>Unchecks the options with these names, leaving the others as they are, and throws as
    /// <see cref="CheckAsync"/> does.</summary>
    public async Task UncheckAsync(params string[] options) => await SetAsync(options, on: false);

    private async Task SetAsync(string[] names, bool on)
    {
        ArgumentOutOfRangeException.ThrowIfZero(names.Length, nameof(names));
        foreach (var name in names)
        {
            var input = Option(name);
            Choices.ThrowIfLocked(input);
            if (input.HasAttribute("checked") != on)
            {
                await input.ChangeAsync(new ChangeEventArgs { Value = on });
            }
        }
    }

    private IElement Option(string name) => Options().Where(option => option.Name == name).ToList() is [var option]
        ? option.Input : throw new InvalidOperationException($"The group has no option named \"{name}\".");

    private IEnumerable<(string Name, IElement Input)> Options() => _find()
        .QuerySelectorAll("[data-part=options] input[data-part=input]")
        .Select(input => (Choices.NameOf(input.ParentElement!.QuerySelector(":scope > [data-part=label]")!), input));
}

/// <summary>A <c>TbRadioGroup</c>, found by its label. Its options are named by their text.</summary>
public sealed class TbRadioGroupDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbRadioGroupDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The checked option's name, or null when none is checked.</summary>
    public string? Checked => Options().FirstOrDefault(option => option.Input.HasAttribute("checked")).Name;

    /// <summary>Chooses the option with this name, as clicking it does. A read-only or disabled group or option
    /// throws, and so does a group on a static page.</summary>
    public async Task ChooseAsync(string option)
    {
        var input = Options().Where(each => each.Name == option).ToList() is [var found] ? found.Input
            : throw new InvalidOperationException($"The group has no option named \"{option}\".");
        if (_find().GetAttribute("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This group is read-only, so its options can't be chosen.");
        }

        Choices.ThrowIfLocked(input);
        if (!input.HasAttribute("checked"))
        {
            await input.ChangeAsync(new ChangeEventArgs());
        }
    }

    private IEnumerable<(string Name, IElement Input)> Options() => _find()
        .QuerySelectorAll("[data-part=options] input[type=radio]")
        .Select(input => (Choices.NameOf(input.ParentElement!.QuerySelector(":scope > [data-part=label]")!), input));
}

/// <summary>A <c>TbRating</c>, found by its label.</summary>
public sealed class TbRatingDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbRatingDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>How many stars are chosen, or 0 when none are.</summary>
    public int Value => Stars().FirstOrDefault(star => star.HasAttribute("checked")) is { } chosen
        ? int.Parse(chosen.GetAttribute("value")!, CultureInfo.InvariantCulture) : 0;

    /// <summary>How many stars there are.</summary>
    public int Max => Stars().Count;

    /// <summary>Chooses this many stars, as clicking the last of them does, unless they're chosen already. A
    /// read-only or disabled rating throws, and so does one on a static page.</summary>
    public async Task RateAsync(int stars)
    {
        var all = Stars();
        ArgumentOutOfRangeException.ThrowIfLessThan(stars, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stars, all.Count);
        ThrowIfReadOnly();
        Choices.ThrowIfLocked(all[stars - 1]);
        if (!all[stars - 1].HasAttribute("checked"))
        {
            await all[stars - 1].ChangeAsync(new ChangeEventArgs());
        }
    }

    /// <summary>Takes the rating back to no stars, as clicking the chosen star does, unless none are chosen. A
    /// rating that isn't <c>Clearable</c> throws, and so does a read-only or disabled one, or one on a static page.
    /// </summary>
    public async Task ClearAsync()
    {
        if (!_find().HasAttribute("data-clearable"))
        {
            throw new InvalidOperationException("This rating isn't Clearable, so its stars can't be taken back.");
        }

        ThrowIfReadOnly();
        // Past the read-only check, a star is locked only by a disabled fieldset or a static page.
        Choices.ThrowIfLocked(Stars()[0]);
        if (Stars().FirstOrDefault(star => star.HasAttribute("checked")) is { } chosen)
        {
            await chosen.ClickAsync(new MouseEventArgs());
        }
    }

    private void ThrowIfReadOnly()
    {
        if (_find().GetAttribute("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This rating is read-only, so its stars can't be changed.");
        }
    }

    private List<IElement> Stars() => [.. _find().QuerySelectorAll("[data-part=stars] input[type=radio]")];
}

/// <summary>A <c>TbToggleGroup</c> or <c>TbMultiToggleGroup</c>, found by its label, or by its <c>AriaLabel</c>
/// when it has no label. Its items are named by their text, or by their <c>AriaLabel</c> when they show only an icon.
/// </summary>
public sealed class TbToggleGroupDriver
{
    private readonly Func<IElement> _find;

    internal TbToggleGroupDriver(Func<IElement> find) => _find = find;

    /// <summary>The group.</summary>
    public IElement Element => _find();

    /// <summary>The pressed items' names, in order.</summary>
    public IReadOnlyList<string> Pressed => [.. Items().Where(item => item.GetAttribute("aria-pressed") == "true")
        .Select(Choices.NameOf)];

    /// <summary>Presses the items with these names that aren't pressed yet, as clicking them does. Give a
    /// <c>TbToggleGroup</c> just one, since it keeps one item pressed. A disabled item, or any item of a
    /// <c>ReadOnly</c> group, throws, and so does a group on a static page.</summary>
    public async Task ChooseAsync(params string[] items) => await SetAsync(items, pressed: true);

    /// <summary>Releases the pressed items with these names by pressing them again, which a <c>TbMultiToggleGroup</c>
    /// or a <c>Clearable</c> <c>TbToggleGroup</c> allows, and throws as <see cref="ChooseAsync"/> does.</summary>
    public async Task UnchooseAsync(params string[] items) => await SetAsync(items, pressed: false);

    private async Task SetAsync(string[] names, bool pressed)
    {
        ArgumentOutOfRangeException.ThrowIfZero(names.Length, nameof(names));
        var group = _find();
        if (group.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("A toggle group on a static page can't be pressed; render it on an "
                + "interactive page.");
        }

        if (pressed && names.Length > 1 && !group.HasAttribute("data-multiple"))
        {
            throw new ArgumentException("A TbToggleGroup has one item pressed at a time, so choose just one.",
                nameof(names));
        }

        if (!pressed && !group.HasAttribute("data-clearable"))
        {
            throw new InvalidOperationException("This TbToggleGroup can't release its pressed item; make it Clearable "
                + "to allow that.");
        }

        foreach (var name in names)
        {
            var item = Items().Where(each => Choices.NameOf(each) == name).ToList() is [var found] ? found
                : throw new InvalidOperationException($"The toggle group has no item named \"{name}\".");
            if (item.HasAttribute("data-readonly"))
            {
                throw new InvalidOperationException("This toggle group is read-only, so its choices can't be changed.");
            }

            if (item.HasAttribute("disabled") || item.GetAttribute("aria-disabled") == "true")
            {
                throw new InvalidOperationException($"\"{name}\" is disabled.");
            }

            if ((item.GetAttribute("aria-pressed") == "true") != pressed)
            {
                await item.ClickAsync(new MouseEventArgs { Detail = 1 });
            }
        }
    }

    private IEnumerable<IElement> Items() => _find().QuerySelectorAll("[data-part=item]");
}

/// <summary>A <c>TbList</c>, found by its <c>aria-label</c>. Its items are named by their text, leaving out their
/// description and end content.</summary>
public sealed class TbListDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbListDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The list.</summary>
    public IElement Element => _find();

    /// <summary>The items' names, in order.</summary>
    public IReadOnlyList<string> Items => [.. ItemElements().Select(NameOf)];

    /// <summary>Clicks the item with this text. The item must be a button or a link, which it is when it has an
    /// <c>OnClick</c> or an <c>Href</c>; a link also takes the test's <c>NavigationManager</c> to its address. A
    /// disabled item throws.</summary>
    public async Task ClickAsync(string item)
    {
        var found = ItemElements().Where(each => NameOf(each) == item).ToList() is [var one] ? one
            : throw new InvalidOperationException($"The list has no item that reads \"{item}\".");
        var action = found.QuerySelector(":scope > [data-part=action]");
        if (action is null || action.HasAttribute("disabled"))
        {
            throw new InvalidOperationException(action is not null || found.QuerySelector(
                ":scope > [data-part=content][aria-disabled=true]") is not null ? $"\"{item}\" is disabled."
                : $"\"{item}\" is neither a button nor a link; give it an OnClick or an Href.");
        }

        await action.ClickAsync(new MouseEventArgs { Detail = 1 });
        _scripts.Follow(action);
    }

    private IEnumerable<IElement> ItemElements() => _find().Children.Where(child => child.LocalName == "li");

    private static string NameOf(IElement item) =>
        item.QuerySelector("[data-part=text]") is { } text ? Choices.NameOf(text) : "";
}

/// <summary>A <c>TbNumberField</c>, found by its label.</summary>
public sealed class TbNumberFieldDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbNumberFieldDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The text the field shows.</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>The number the field holds, whatever culture and format show it, or null while it's empty or holds
    /// text that isn't a number.</summary>
    public decimal? Value
    {
        get
        {
            // A formatted field says its number in aria-valuenow; a plain number input holds it with a period.
            var input = _find();
            var number = input.GetAttribute("aria-valuenow")
                ?? (input.GetAttribute("type") == "number" ? input.GetAttribute("value") : null);
            return decimal.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                ? value : null;
        }
    }

    /// <summary>Types this text into the field and commits it, as typing and then leaving the field does. Text that
    /// isn't a number shows the field's error, as in a browser. A read-only or disabled field throws, since a user
    /// can't type into it.</summary>
    public async Task EnterAsync(string text)
    {
        // A plain number box reads what was typed through its own event; a formatted one is a text box.
        var input = _find();
        Typing.ThrowIfLocked(input, "a number");
        await (input.GetAttribute("role") == "spinbutton" ? input.ChangeAsync(new ChangeEventArgs { Value = text })
            : input.TriggerEventAsync("ontbnumberchange", new NumberChangeEventArgs { Value = text }));
        await LeaveAsync();
    }

    /// <summary>Clicks the field's increase button this many times, or its decrease button for a negative count.
    /// Stepping stops at <c>Min</c> or <c>Max</c>, where the button turns off, as in a browser. A read-only or disabled
    /// field throws, and so does one with <c>HideStepButtons</c>; type into that one with <see cref="EnterAsync"/>.
    /// </summary>
    public async Task StepAsync(int count)
    {
        ArgumentOutOfRangeException.ThrowIfZero(count);
        var part = count < 0 ? "decrement" : "increment";
        if (Locks.IsLocked(_find()))
        {
            throw new InvalidOperationException("This field is read-only or disabled, so it can't be stepped.");
        }

        for (var step = 0; step < Math.Abs(count); step++)
        {
            var button = _find().Closest("[data-part=control]")?.QuerySelector($"[data-part={part}]")
                ?? throw new InvalidOperationException("This field hides its step buttons; use EnterAsync instead.");
            await button.ClickAsync(new MouseEventArgs());
        }
    }
}

/// <summary>A <c>TbDurationField</c>, found by its label.</summary>
public sealed class TbDurationFieldDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbDurationFieldDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The text the field shows, such as "2 h 30 min".</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>The duration the field shows, rounded to the units it writes (the minute, or the second with
    /// <c>ShowSeconds</c>), or null while it's empty or holds text that isn't a duration.</summary>
    public TimeSpan? Value
    {
        get
        {
            // An interactive field gives its duration in whole seconds; a static one shows it as TimeSpan writes it.
            var input = _find();
            if (input.GetAttribute("role") == "spinbutton")
            {
                return long.TryParse(input.GetAttribute("aria-valuenow"), NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out var seconds) ? TimeSpan.FromSeconds(seconds) : null;
            }

            return TimeSpan.TryParse(input.GetAttribute("value"), CultureInfo.InvariantCulture, out var duration)
                ? duration : null;
        }
    }

    /// <summary>Types this text into the field and commits it, as typing and then leaving the field does: words such
    /// as "2 h 30 min" in the app's language, or "2:30", which the field reads in every language. Text that isn't a
    /// duration shows the field's error, as in a browser. On a static page, or when the field is read-only or
    /// disabled, this throws.</summary>
    public async Task EnterAsync(string text)
    {
        var input = InteractiveInput();
        await input.ChangeAsync(new ChangeEventArgs { Value = text });
        await LeaveAsync();
    }

    /// <summary>Presses Up this many times, or Down for a negative count, as stepping with the arrow keys does.
    /// Stepping stops at <c>Min</c> or <c>Max</c>, as in a browser. On a static page, or when the field is read-only
    /// or disabled, this throws.</summary>
    public async Task StepAsync(int count)
    {
        ArgumentOutOfRangeException.ThrowIfZero(count);
        InteractiveInput();
        for (var step = 0; step < Math.Abs(count); step++)
        {
            await _find().KeyDownAsync(new KeyboardEventArgs { Key = count < 0 ? "ArrowDown" : "ArrowUp" });
        }
    }

    private IElement InteractiveInput()
    {
        var input = _find();
        Typing.ThrowIfLocked(input, "a duration");
        return input.HasAttribute("data-static") ? throw new InvalidOperationException("This field is a text box on "
            + "a static page, which posts with its form; render it on an interactive page to enter or step a "
            + "duration.") : input;
    }
}

/// <summary>A <c>TbSlider</c>, found by its label.</summary>
public sealed class TbSliderDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbSliderDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The value the field holds.</summary>
    public decimal Value => SliderThumb.ValueOf(_find());

    /// <summary>Moves the slider to this value, as dragging its thumb does. A value between steps lands on the nearest
    /// step, and one past an end on that end, as in a browser. On a static page the slider is a native one that posts
    /// with its form, so this throws, as it does for a disabled or read-only slider.</summary>
    public Task SetAsync(decimal value) => SliderThumb.MoveAsync(_find, value);
}

/// <summary>A <c>TbDockManager</c>, found by its accessible name, or the only one in the markup. Its panels are
/// named by their titles and its separators by their names, such as "Resize Trails".</summary>
public sealed class TbDockDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbDockDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The dock manager, around its dock and the strips at its edges.</summary>
    public IElement Element => _find().ParentElement!;

    /// <summary>The helpers inside the panel with this title, such as
    /// <c>cut.Tb().Dock().Panel("Notes").TextField("Title")</c>, so a field that several panels have can be told
    /// apart. Throws when the panel's content isn't in the markup, as happens until the panel first shows.</summary>
    public TrailblazorMarkup Panel(string panel) =>
        new TrailblazorMarkup(_findAll, _scripts).Within(() => PanelElement(panel));

    /// <summary>The panel with this title, to assert on what it shows. Throws when the panel's content isn't in the
    /// markup, as <see cref="Panel"/> does.</summary>
    public IElement PanelElement(string panel) =>
        PoppedPanels().SingleOrDefault(each => Choices.AriaLabel(each) == panel)
        ?? (Tab(panel).GetAttribute("aria-controls") is { } id
            ? _find().Children.Single(child => child.Id == id)
            : throw new InvalidOperationException($"The content of the panel \"{panel}\" isn't in the markup; select "
                + "the panel first."));

    /// <summary>The titles of every panel's tab, group by group in reading order.</summary>
    public IReadOnlyList<string> Panels => Tabs().Select(Title).ToList();

    /// <summary>The titles of the panels that show, one for each group, each floating window and the auto-hidden
    /// panel that is slid out, in reading order.
    /// While a group fills the dock, its panel shows and each window's.</summary>
    public IReadOnlyList<string> Showing =>
        Tabs().Where(tab => tab.GetAttribute("aria-selected") == "true" && !Covered(tab)).Select(Title).ToList();

    /// <summary>Selects the panel with this title, as clicking its tab does. Throws for a panel behind the group
    /// that fills the dock, as every helper that clicks does, and for one that would cover a panel with
    /// <c>KeepInView</c>.</summary>
    public async Task SelectAsync(string panel)
    {
        await SlidOutAsync(panel);
        var tab = Reachable(panel);
        ThrowIfKept(tab, panel);
        await tab.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // The dock disables what would take a panel with KeepInView out of view.
    private static void ThrowIfKept(IElement control, string panel)
    {
        if (control.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException(
                $"The dock doesn't allow this for \"{panel}\", since it would take a panel with KeepInView out of view.");
        }
    }

    /// <summary>Closes the panel with this title, as clicking the close mark on its tab does, so the panel's
    /// <c>CanClose</c> is asked and can keep it open. Throws for a panel that can't be closed.</summary>
    public async Task CloseAsync(string panel)
    {
        await SlidOutAsync(panel);
        await (Reachable(panel).QuerySelector("[data-part=close]")
            ?? throw new InvalidOperationException($"The panel \"{panel}\" can't be closed."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Moves the tab of the panel with this title along its row by this many places, forward when the
    /// number is positive and back when it's negative, as "Move tab forward" and "Move tab back" in its group's menu
    /// do. The menu acts on the group's showing panel, so each move helper selects the panel first. Throws when the
    /// tab reaches the start or end of its row before it has moved that far.</summary>
    public async Task MoveTabAsync(string panel, int places)
    {
        for (var moved = 0; moved < Math.Abs(places); moved++)
        {
            await ChooseAsync(panel, places > 0 ? "[data-move=forward]" : "[data-move=back]",
                $"The tab of \"{panel}\" is at the {(places > 0 ? "end" : "start")} of its row.");
        }
    }

    /// <summary>Moves the panel with this title to the end of the group with this number, counted from 1 in reading
    /// order, and shows it there, as "Move to group" in its group's menu does. Throws for the panel's own group or a
    /// number the dock doesn't have.</summary>
    public async Task MoveToGroupAsync(string panel, int group) =>
        await ChooseAsync(panel, $"[data-move-group='{group.ToString(CultureInfo.InvariantCulture)}']",
            $"The dock has no other group {group} to move \"{panel}\" to.");

    /// <summary>Gives the panel with this title a new group on this side of its own, sharing the space the group
    /// had, as "New group beside this one" in its group's menu does. Throws for a panel that is alone in its group,
    /// for a compact dock, and for <c>Before</c> or <c>After</c>.</summary>
    public async Task MoveToNewGroupAsync(string panel, DockPosition side) =>
        await ChooseAsync(panel, $"[data-move-beside={Side(side, nameof(side))}]", IsCompact ? Compact
            : $"The panel \"{panel}\" is alone in its group, so it has no group to split.");

    /// <summary>Gives the panel with this title a new group along this edge of the dock, as "New group at the dock's
    /// edge" in its group's menu does. Throws when it's the only panel docked, for a compact dock, and for
    /// <c>Before</c> or <c>After</c>.</summary>
    public async Task MoveToEdgeAsync(string panel, DockPosition edge) =>
        await ChooseAsync(panel, $"[data-move-edge={Side(edge, nameof(edge))}]", IsCompact ? Compact
            : $"The panel \"{panel}\" is the only one docked, so it has nowhere to move.");

    /// <summary>Whether the dock is compact: told that it is narrower than its <c>CompactBelow</c> width, with its
    /// docked panels showing as the tabs of one group in place of the groups its layout puts side by side.</summary>
    public bool IsCompact => _find().HasAttribute("data-compact");

    /// <summary>Whether the dock is <c>Locked</c>, so that its menus offer no moves and its tabs don't drag. For a
    /// locked dock the helpers that move, float, dock, auto-hide or pop out a panel throw; selecting, closing,
    /// maximizing, restoring and resizing still work.</summary>
    public bool IsLocked => _find().HasAttribute("data-locked");

    /// <summary>The title of the dock's <c>ActivePanel</c>, the showing panel of the group that last had the focus or
    /// a press, or null before any has, or while that panel is in a window of its own. bUnit runs no script, so a
    /// press or the focus doesn't change it there; selecting another tab of its group, closing it and the app's own
    /// <c>ActivePanel</c> do.</summary>
    public string? ActivePanel => _find().GetAttribute("data-active-panel") is { } id
        ? Tabs().Concat(StripButtons()).Where(tab => tab.GetAttribute("data-panel") == id).Select(Title)
            .FirstOrDefault()
        : null;

    private const string Locked = "The dock is Locked, so its menus offer no moves: set Locked to false first.";

    /// <summary>Tells the dock that it is narrower than its <c>CompactBelow</c> width or, with false, that it is
    /// wide enough again. On a page the dock's script does this from the dock's own width. A narrow dock whose
    /// layout puts groups side by side becomes compact, unless its <c>CompactBelow</c> is <c>Breakpoint.Xs</c>.
    /// Throws for a dock that shows no tab, since the helper finds the dock's script by one.</summary>
    public async Task NarrowAsync(bool narrow = true)
    {
        var tab = Tabs().FirstOrDefault() ?? throw new InvalidOperationException(
            "The dock shows no tab, and the helper finds the dock's script by one; open a panel first.");
        var report = _scripts.Dock(tab.Id!);
        await _scripts.InvokeAsync(() => report.OnNarrow(narrow, null, false));
    }

    private const string Compact = "The dock is compact: it was told it is narrower than its CompactBelow width and "
        + "shows one group, so a panel can't get a new group. Call NarrowAsync(false), or set a smaller CompactBelow, "
        + "such as Breakpoint.Xs.";

    /// <summary>The titles of the panels in floating windows, window by window, oldest window first.</summary>
    public IReadOnlyList<string> Floating => Tabs().Where(tab => IsWindow(tab.Closest("[data-part=group]")!))
        .Select(Title).ToList();

    /// <summary>The titles of the panels put away on the strips along the dock's edges: the top strip's, then those
    /// of the start, the end and the bottom strips.</summary>
    public IReadOnlyList<string> AutoHidden => StripButtons().Select(Title).ToList();

    /// <summary>Puts the panel with this title away on the strip along this edge of the dock, as "Auto-hide" in its
    /// group's menu does. Throws for a panel that is on that strip already, and for <c>Before</c> or <c>After</c>.
    /// </summary>
    public async Task AutoHideAsync(string panel, DockPosition edge) =>
        await ChooseAsync(panel, $"[data-move-hide={Side(edge, nameof(edge))}]",
            $"The panel \"{panel}\" is on that strip already.");

    /// <summary>Slides the auto-hidden panel with this title out over the dock, as its button on its strip does. A
    /// panel that is out already stays out. Throws for a panel that isn't on a strip.</summary>
    public async Task RevealAsync(string panel)
    {
        var button = StripButtons().SingleOrDefault(each => Title(each) == panel)
            ?? throw new InvalidOperationException($"The panel \"{panel}\" isn't on a strip.");
        if (button.GetAttribute("aria-expanded") != "true")
        {
            ThrowIfKept(button, panel);
            await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Slides the slid-out panel back to its strip, as Escape in it does. Throws when no panel is slid out.
    /// </summary>
    public async Task ConcealAsync()
    {
        var tab = Tabs().FirstOrDefault(each => each.Closest("[data-part=group]")!.HasAttribute("data-edge"))
            ?? throw new InvalidOperationException("No auto-hidden panel is slid out.");
        ThrowIfKept(StripButtons().Single(each => Title(each) == Title(tab)), Title(tab));
        var report = _scripts.Dock(tab.Id!);
        await _scripts.InvokeAsync(() => report.OnConceal(true));
    }

    /// <summary>Takes the panel with this title out into a floating window of its own, as "Float" in its group's
    /// menu does. Throws for a panel that has a window to itself already.</summary>
    public async Task FloatAsync(string panel) =>
        await ChooseAsync(panel, "[data-move=float]", $"The panel \"{panel}\" floats already.");

    /// <summary>Docks the floating panel with this title as the showing tab of the largest group, as "Dock" in its
    /// window's menu does. Throws for a panel that is docked already.</summary>
    public async Task DockAsync(string panel) =>
        await ChooseAsync(panel, "[data-move=dock]", $"The panel \"{panel}\" is docked already.");

    /// <summary>Opens the panel with this title in a browser window of its own, as "Open in new window" in its
    /// group's menu does, and gives the panel. bUnit has no windows, so the panel stays in the markup, drawn as it is
    /// in its window: without a tab, and with its Return button. Throws when the dock's <c>AllowPopOut</c> is off,
    /// or the panel's.</summary>
    public async Task<IElement> PopOutAsync(string panel)
    {
        await ChooseAsync(panel, "[data-move=pop-out]", $"The panel \"{panel}\" can't open in a window of its "
            + "own: the dock's AllowPopOut is off, or the panel's is.");
        return PanelElement(panel);
    }

    /// <summary>The titles of the panels that show in browser windows of their own.</summary>
    public IReadOnlyList<string> PoppedOut => [.. PoppedPanels().Select(panel => Choices.AriaLabel(panel)!)];

    /// <summary>Brings the panel with this title back to the dock from its own browser window, as that window's
    /// Return button does. Throws for a panel that isn't in a window of its own.</summary>
    public async Task ReturnAsync(string panel)
    {
        var button = PoppedPanels().SingleOrDefault(each => Choices.AriaLabel(each) == panel)
            ?.QuerySelector("[data-part=return]")
            ?? throw new InvalidOperationException($"The panel \"{panel}\" isn't in a browser window of its own.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // The panels drawn as they are in browser windows of their own, where they have no tab to be found by.
    private IEnumerable<IElement> PoppedPanels() =>
        _find().Children.Where(child => child.HasAttribute("data-popped"));

    /// <summary>The box of the floating window that holds the panel with this title, in percent of the dock: where
    /// it starts, from the side where text starts and from the top, and its width and height. Throws for a panel
    /// that isn't in a window.</summary>
    public (double X, double Y, double Width, double Height) Window(string panel)
    {
        var style = WindowRow(panel).GetAttribute("style")!;
        double Number(string name) => double.Parse(
            style.Split($"--_tb-dock-{name}: ")[1].Split(';')[0], CultureInfo.InvariantCulture);
        return (Number("x"), Number("y"), Number("w"), Number("h"));
    }

    /// <summary>Moves the window that holds the panel with this title by this many percent of the dock, to the right
    /// and down when the numbers are positive, as the arrow keys on its Move button do. The window stays inside the
    /// dock. bUnit has no layout, so it takes text to run from left to right. Throws for a panel that isn't in a
    /// window.</summary>
    public async Task MoveWindowAsync(string panel, int right, int down)
    {
        var (x, y, width, height) = Window(panel);
        await ReportWindowAsync(panel, x + right, y + down, width, height, false);
    }

    /// <summary>Resizes the window that holds the panel with this title by this many percent of the dock, wider and
    /// taller when the numbers are positive, as the arrow keys on its grip do. The window stays inside the dock and
    /// keeps a tenth of the dock's width and height; bUnit has no pixels, so <c>MinGroupSize</c> isn't applied.
    /// Throws for a panel that isn't in a window.</summary>
    public async Task ResizeWindowAsync(string panel, int wider, int taller)
    {
        var (x, y, width, height) = Window(panel);
        await ReportWindowAsync(panel, x, y, Math.Clamp(width + wider, 10, 100 - x),
            Math.Clamp(height + taller, 10, 100 - y), true);
    }

    /// <summary>Shows the panel with this title and has its group fill the dock, as "Maximize" in its group's menu
    /// does. Throws when the group is the dock's only one, or fills the dock already.</summary>
    public async Task MaximizeAsync(string panel) => await ChooseAsync(panel, "[data-move=maximize]",
        $"The group of \"{panel}\" is the dock's only one, or fills the dock already.", moves: false);

    /// <summary>Shows every group again, as the Restore button of the group that fills the dock does. Throws when
    /// no group fills the dock.</summary>
    public async Task RestoreAsync() =>
        await (_find().Children.FirstOrDefault(child => child.HasAttribute("data-maximized"))
                ?.QuerySelector("[data-part=restore]")
            ?? throw new InvalidOperationException("No group fills the dock."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Opens the menu of the tab of the panel with this title, as a right-click does, and clicks the item
    /// with this name, through the submenus named before it, as in
    /// <c>ChooseFromTabMenuAsync("Notes", "Move to group", "Group 2: Map")</c>. The menu acts on that panel whether or
    /// not it shows. Throws for an item the menu doesn't have.</summary>
    public async Task ChooseFromTabMenuAsync(string panel, params string[] path)
    {
        await SlidOutAsync(panel);
        await new TbContextMenuDriver(() => Tab(panel).Closest(".tb-context-menu")!, _scripts,
            Reachable(panel).GetAttribute("data-panel")!).ChooseAsync(path);
    }

    /// <summary>The share, in percent, that the part before the separator with this name has of the space it and
    /// the part after it take together. For a slid-out panel's inner edge, which is named like a separator, as in
    /// "Resize Notes", it is the share of the dock the panel takes.</summary>
    public int Size(string separator) =>
        int.Parse(Separator(separator).GetAttribute("aria-valuenow")!, CultureInfo.InvariantCulture);

    /// <summary>Moves the separator with this name, as its keys do, until the part before it has this percent of the
    /// space it and the part after it take together. bUnit has no pixels, so <c>MinGroupSize</c> isn't applied; a
    /// percent below 1 or above 99 throws. For a slid-out panel's inner edge, the percent is the share of the dock the
    /// panel takes, and one below 10 or above 90 throws.</summary>
    public async Task ResizeAsync(string separator, int percent)
    {
        var bar = Separator(separator);
        var slides = bar.GetAttribute("data-part") == "slide-separator";
        var (least, most) = slides ? (10, 90) : (1, 99);
        if (percent < least || percent > most)
        {
            throw new ArgumentOutOfRangeException(nameof(percent), percent,
                slides ? "A slid-out panel takes from 10% to 90% of the dock." : "A separator moves from 1% to 99%.");
        }

        // The keys aren't pressed for a separator already there, so nothing is reported.
        if (percent == Size(separator))
        {
            return;
        }

        var report = _scripts.Dock(Tabs().First().Id!);
        var number = int.Parse(_find().GetAttribute("data-report") ?? "0", CultureInfo.InvariantCulture) + 1;
        if (slides)
        {
            // The edge of the panel that is slid out, whose tab is the one in the row at that edge.
            var panel = Tabs().First(tab => tab.Closest("[data-part=group]")!.HasAttribute("data-edge"))
                .GetAttribute("data-panel")!;
            await _scripts.InvokeAsync(() => report.OnSlide(panel, percent, number));
            return;
        }

        var index = int.Parse(bar.GetAttribute("data-index")!, CultureInfo.InvariantCulture);
        await _scripts.InvokeAsync(() => report.OnResize(index, percent / 100.0, number));
    }

    // Clicks an item of the menu of the panel's group, which acts on the group's showing panel.
    private async Task ChooseAsync(string panel, string item, string missing, bool moves = true)
    {
        if (moves && IsLocked)
        {
            throw new InvalidOperationException(Locked);
        }

        await SlidOutAsync(panel);
        if (Reachable(panel).GetAttribute("aria-selected") != "true")
        {
            await SelectAsync(panel);
        }

        await TbMenuDriver.DrawnAsync(() => HandleMenu.Trigger(Menu()));
        var found = Menu().QuerySelector(item);
        // A showing panel's tab moves unless it's at the end of its row, whatever is kept in view.
        if (found is null || (found.GetAttribute("aria-disabled") == "true"
            && found.GetAttribute("data-move") is "back" or "forward"))
        {
            throw new InvalidOperationException(missing);
        }

        ThrowIfKept(found, panel);
        await found.ClickAsync(new MouseEventArgs { Detail = 1 });

        IElement Menu() => Tab(panel).Closest("[data-part=group]")!.Children
            .SingleOrDefault(child => child.GetAttribute("data-part") == "group-menu")
            ?? throw new InvalidOperationException(IsLocked ? missing
                : "The dock is on a static page, where it has no menus; render it on an interactive page.");
    }

    private static string Side(DockPosition side, string parameter) =>
        side is DockPosition.Before or DockPosition.After
            ? throw new ArgumentOutOfRangeException(parameter, side, "Use Start, End, Top or Bottom.")
            : side.ToString().ToLowerInvariant();

    // The dock's own tabs, not those of tabs inside a panel, by their groups' numbers: bUnit has the rows as they
    // were first rendered, and a window can be older than a docked group.
    private IEnumerable<IElement> Tabs() => _find().Children
        .Where(child => child.GetAttribute("data-part") == "group")
        .OrderBy(group => int.Parse(group.GetAttribute("data-group")!, CultureInfo.InvariantCulture))
        .SelectMany(group => group.QuerySelectorAll("[role=tab]"));

    private IElement Tab(string panel) => Tabs().SingleOrDefault(tab => Title(tab) == panel)
        ?? throw new InvalidOperationException(StripButtons().Any(button => Title(button) == panel)
            ? $"The panel \"{panel}\" is on a strip; slide it out with RevealAsync first."
            : $"No panel is titled \"{panel}\".");

    private IElement WindowRow(string panel) => !StripButtons().Any(button => Title(button) == panel)
        && Tab(panel).Closest("[data-part=group]") is { } row && IsWindow(row) ? row
            : throw new InvalidOperationException($"The panel \"{panel}\" isn't in a floating window.");

    // A slid-out panel is drawn as a window, but it isn't one.
    private static bool IsWindow(IElement row) => row.HasAttribute("data-floating") && !row.HasAttribute("data-edge");

    // The buttons of the strips, which lie beside the dock's area in its frame.
    private IEnumerable<IElement> StripButtons() => _find().ParentElement!.Children
        .Where(child => child.GetAttribute("data-part") == "strip").SelectMany(strip => strip.Children);

    // A panel on a strip has no tab until it slides out, so a helper that needs its tab slides it out first.
    private async Task SlidOutAsync(string panel)
    {
        if (StripButtons().Any(each => Title(each) == panel))
        {
            await RevealAsync(panel);
        }
    }

    // Tells the dock what its script would after a move or a resize of a window.
    private async Task ReportWindowAsync(string panel, double x, double y, double width, double height, bool resized)
    {
        var id = Tab(panel).GetAttribute("data-panel")!;
        var report = _scripts.Dock(Tabs().First().Id!);
        var number = int.Parse(_find().GetAttribute("data-report") ?? "0", CultureInfo.InvariantCulture) + 1;
        await _scripts.InvokeAsync(() => report.OnFloat(id, x, y, width, height, resized, number));
    }

    // On a page, a tab behind the group that fills the dock can't be clicked.
    private IElement Reachable(string panel) => Tab(panel) is var tab && !Covered(tab) ? tab
        : throw new InvalidOperationException(
            $"The panel \"{panel}\" is behind the group that fills the dock; restore the groups first.");

    private static bool Covered(IElement tab) =>
        tab.Closest("[data-part=group]")!.ClassList.Contains("tb-dock__group--covered");

    private IElement Separator(string separator) => _find().Children.SingleOrDefault(child =>
        child.GetAttribute("data-part") is "separator" or "slide-separator"
        && Choices.AriaLabel(child) == separator)
            ?? throw new InvalidOperationException($"No separator is named \"{separator}\".");

    private static string Title(IElement tab) => Choices.NameOf(tab.QuerySelector("[data-part=title]")!);
}

/// <summary>The <c>TbSplitter</c> separator that resizes one pane, found by its name, such as "Resize Trails".
/// </summary>
public sealed class TbSplitterDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbSplitterDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The splitter around the separator.</summary>
    public IElement Element => _find().Closest(".tb-splitter")!;

    /// <summary>The pane's size in percent, as the separator shows it.</summary>
    public int Size => int.Parse(_find().GetAttribute("aria-valuenow")!, CultureInfo.InvariantCulture);

    /// <summary>Resizes the pane to this percent, as the separator's keys do: the pane after it gives or takes the
    /// difference, within both panes' limits. A size the limits don't allow throws, and so does a collapsed pane on
    /// either side, since the keys can't resize those.</summary>
    public async Task ResizeAsync(int percent)
    {
        // The keys aren't pressed for a pane already at this size, so nothing is reported.
        if (percent == Size)
        {
            return;
        }

        var separator = _find();
        var bar = separator.ParentElement!;
        var root = bar.ParentElement!;
        var panes = root.Children.Where(child => child.GetAttribute("data-part") == "pane").ToList();
        var before = panes.IndexOf(bar.PreviousElementSibling!);
        var (first, second) = (panes[before], panes[before + 1]);
        if (first.HasAttribute("data-collapsed") || second.HasAttribute("data-collapsed"))
        {
            throw new InvalidOperationException(
                "The pane on one side of this separator is collapsed, and the keys can't resize it; restore it first.");
        }

        // As in the script: each pane's share follows its flex-grow, and the pair moves within both panes' limits.
        var grows = panes.Select(Grow).ToList();
        var total = grows.Sum();
        var shares = grows.Select(grow => total > 0 ? grow / total * 100 : 0).ToArray();
        var pair = shares[before] + shares[before + 1];
        var moved = Math.Clamp(shares[before] + percent - Size, Limit(first, "data-min"), Limit(first, "data-max"));
        moved = pair - Math.Clamp(pair - moved, Limit(second, "data-min"), Limit(second, "data-max"));
        if (Math.Round(moved) != percent)
        {
            throw new InvalidOperationException(
                $"The panes' limits keep this pane from {percent}%; the nearest it reaches is {Math.Round(moved)}%.");
        }

        shares[before] = Math.Max(moved, 0);
        shares[before + 1] = pair - shares[before];
        var report = _scripts.Splitter(first.Id!);
        var number = int.Parse(root.GetAttribute("data-report") ?? "0", CultureInfo.InvariantCulture) + 1;
        await _scripts.InvokeAsync(() => report.OnResize([.. panes.Select(pane => pane.Id!)],
            [.. shares.Select(share => Math.Round(share, 2))], number));
    }

    /// <summary>Whether the pane that Enter on the separator collapses and restores is collapsed. That's the pane
    /// before the separator, or the one after it when the one before can't collapse; but while the pane before is
    /// open, a collapsed last pane after it comes first, so the pane can change after a toggle. Throws when neither
    /// pane can collapse.</summary>
    public bool IsCollapsed => ToggledPane().HasAttribute("data-collapsed");

    /// <summary>Collapses the pane that Enter on the separator collapses, if it's open, as pressing Enter does, which
    /// runs the app's <c>CollapsedChanged</c>. Throws when neither pane beside the separator can collapse.</summary>
    public Task CollapseAsync() => SetCollapsedAsync(true);

    /// <summary>Restores the pane that Enter on the separator restores, if it's collapsed, as
    /// <see cref="CollapseAsync"/> collapses it.</summary>
    public Task RestoreAsync() => SetCollapsedAsync(false);

    private IElement ToggledPane()
    {
        var separator = _find();
        var id = separator.GetAttribute("data-toggles") ?? throw new InvalidOperationException(
            $"Neither pane beside \"{separator.GetAttribute("aria-label")}\" can collapse.");
        return separator.ParentElement!.ParentElement!.Children.Single(child => child.Id == id);
    }

    // On Enter the script reports the pane before the separator, and the splitter picks which pane to toggle.
    private async Task SetCollapsedAsync(bool collapsed)
    {
        if (IsCollapsed == collapsed)
        {
            return;
        }

        var before = _find().ParentElement!.PreviousElementSibling!.Id!;
        var report = _scripts.Splitter(before);
        await _scripts.InvokeAsync(() => report.OnToggle(before));
    }

    private static double Grow(IElement pane) => double.Parse(
        pane.GetAttribute("style")!.Split(';')[0].Split(':')[1], CultureInfo.InvariantCulture);

    private static double Limit(IElement pane, string name) =>
        double.Parse(pane.GetAttribute(name)!, CultureInfo.InvariantCulture);
}

/// <summary>A <c>TbRangeSlider</c>, found by its label.</summary>
public sealed class TbRangeSliderDriver : TbFieldDriver
{
    private readonly Func<IElement> _start;

    internal TbRangeSliderDriver(Func<IElement> start) : base(start) => _start = start;

    /// <summary>The start and end the field holds.</summary>
    public (decimal Start, decimal End) Range => (SliderThumb.ValueOf(_start()), SliderThumb.ValueOf(End()));

    /// <summary>Moves both thumbs, as dragging each does, landing each on the nearest step between the slider's
    /// minimum and maximum. The thumbs can't pass each other, so the end moves first when the new start lands past the
    /// old end. A start after the end throws, and so does a static page or a disabled or read-only slider.</summary>
    public async Task SetAsync(decimal start, decimal end)
    {
        if (start > end)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, $"The start can't be after the end, {end}.");
        }

        if (SliderThumb.Snap(_start(), start) > Range.End)
        {
            await SliderThumb.MoveAsync(End, end);
            await SliderThumb.MoveAsync(_start, start);
            return;
        }

        await SliderThumb.MoveAsync(_start, start);
        await SliderThumb.MoveAsync(End, end);
    }

    private IElement End() => _start().Closest(".tb-slider--range")!.QuerySelector("[data-part=end-thumb]")!;
}

internal static class SliderThumb
{
    internal static decimal ValueOf(IElement input) =>
        decimal.Parse(input.GetAttribute("data-value")!, CultureInfo.InvariantCulture);

    // Input then change, as a drag and its release do; the input event re-renders the thumb, so it's found again.
    internal static async Task MoveAsync(Func<IElement> find, decimal value)
    {
        var input = find();
        Choices.ThrowIfLocked(input);
        var text = Snap(input, value).ToString("0.############################", CultureInfo.InvariantCulture);
        await input.InputAsync(new ChangeEventArgs { Value = text });
        await find().ChangeAsync(new ChangeEventArgs { Value = text });
    }

    // A browser puts a range input's value on the step nearest it, counted from the minimum, within the range.
    internal static decimal Snap(IElement input, decimal value)
    {
        var (min, max, step) = (Attribute(input, "min"), Attribute(input, "max"), Attribute(input, "step"));
        var steps = Math.Floor((Math.Clamp(value, min, max) - min) / step + 0.5m);
        return min + Math.Min(steps, Math.Floor((max - min) / step)) * step;
    }

    private static decimal Attribute(IElement input, string name) =>
        decimal.Parse(input.GetAttribute(name)!, CultureInfo.InvariantCulture);
}

/// <summary>A <c>TbCascader</c>, found by its label. Its choices are named by their text.</summary>
public sealed class TbCascaderDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbCascaderDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll) : base(find) =>
        (_find, _findAll) = (find, findAll);

    /// <summary>The text the field shows: the chosen path, or what was typed.</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>The paths that match what was typed, as the field shows them.</summary>
    public IReadOnlyList<string> Results => [.. Popup().QuerySelectorAll("[data-part=results] [data-part=option]")
        .Select(Choices.NameOf)];

    /// <summary>Chooses a path a level at a time, as a user clicks through the lists: the choice with each text in
    /// turn, such as <c>ChooseAsync("Canada", "Ontario", "Toronto")</c>. Throws when a level has no such choice, or
    /// it is disabled.</summary>
    public async Task ChooseAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        Usable();
        Choices.ThrowIfLocked(_find());
        for (var level = 0; level < path.Length; level++)
        {
            var choice = Popup().QuerySelectorAll($"[data-part=column][data-level='{level}'] [data-part=option]")
                .FirstOrDefault(option => option.QuerySelector(".tb-cascader__text") is { } text
                    && Choices.NameOf(text) == path[level])
                ?? throw new InvalidOperationException($"Level {level + 1} has no choice \"{path[level]}\".");
            if (choice.GetAttribute("aria-disabled") == "true")
            {
                throw new InvalidOperationException($"\"{path[level]}\" is disabled.");
            }

            await choice.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Types the text, as a user does, which searches every level for paths that hold it; read them with
    /// <see cref="Results"/>.</summary>
    public async Task SearchAsync(string text)
    {
        Usable();
        Choices.ThrowIfLocked(_find());
        await _find().InputAsync(new ChangeEventArgs { Value = text });
    }

    /// <summary>Types the text, then chooses the matching path shown as <paramref name="result"/>, such as
    /// <c>"Canada / Ontario / Toronto"</c>. Throws when no such path matches.</summary>
    public async Task ChooseResultAsync(string text, string result)
    {
        await SearchAsync(text);
        await Choices.Named([.. Popup().QuerySelectorAll("[data-part=results] [data-part=option]")], result)
            .ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private void Usable()
    {
        var input = _find();
        if (input.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("A cascader on a static page is a plain input that posts with its "
                + "form; render it on an interactive page to choose.");
        }

    }

    // The text box controls one of the popup's lists.
    private IElement Popup() =>
        _findAll($"#{_find().GetAttribute("aria-controls")}").Single().Closest("[data-part=popup]")!;
}

/// <summary>A <c>TbAutocomplete</c>, found by its label.</summary>
public sealed class TbAutocompleteDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbAutocompleteDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll,
        ScriptCalls scripts) : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The text the field shows.</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>The names of the suggestions in the field's list, in order, from its last search; they stay after a
    /// choice closes the list.</summary>
    public IReadOnlyList<string> Suggestions => [.. Options().Select(Choices.NameOf)];

    /// <summary>The suggestion with this name, whether it's disabled and chosen, and the group it's in. Throws if no
    /// suggestion or more than one has this name.</summary>
    public OptionInfo Suggestion(string name) => Choices.Describe(Options(), name);

    /// <summary>Types the text, as a user does, and waits for the suggestions, without choosing one. It doesn't wait
    /// for <c>OnTextChanged</c>, which may wait on the app's clock. It throws as <see cref="ChooseAsync"/> does.
    /// </summary>
    public async Task TypeAsync(string text) => await TypeAndSearchAsync(text);

    /// <summary>Types the text, as a user does, waits for the suggestions, and chooses the option with this name, which
    /// in a <c>FreeText</c> field can be the one that takes the typed text, such as "Use “Bear Creek”". On a static
    /// page the field is a plain input that posts with its form, so this throws, as it does for a disabled or
    /// read-only field, or a disabled suggestion.</summary>
    public async Task ChooseAsync(string text, string option)
    {
        var typing = await TypeAndSearchAsync(text);
        var choice = Choices.Named(Options("[data-part=option], [data-part=use]").ToList(), option);
        if (choice.GetAttribute("aria-disabled") == "true")
        {
            await typing;
            throw new InvalidOperationException($"The suggestion \"{option}\" is disabled.");
        }

        // Click even when the field already holds this option, since the click puts its text back over what was typed.
        await choice.ClickAsync(new MouseEventArgs { Detail = 1 });
        await typing;
    }

    /// <summary>Types the text, as a user does, waits for the suggestions, and leaves the field without choosing one,
    /// which commits the text: a suggestion it matches is taken; failing that, a <c>FreeText</c> field takes the text
    /// itself, and any other field puts back its value's text. It throws as <see cref="ChooseAsync"/> does.</summary>
    public async Task EnterAsync(string text)
    {
        var typing = await TypeAndSearchAsync(text);
        // OnTextChanged may still wait on the app's clock; committing ends that wait, so await the typing after it.
        await _find().ChangeAsync(new ChangeEventArgs { Value = text });
        await LeaveAsync();
        await typing;
    }

    /// <summary>Clears the field with its clear button, as a user does. A field that isn't <c>Clearable</c>, shows no
    /// text, or is read-only or disabled has no clear button, so this throws, as it does on a static page.</summary>
    public async Task ClearAsync()
    {
        if (_find().HasAttribute("data-static"))
        {
            throw new InvalidOperationException("An autocomplete on a static page is a plain input that posts with its "
                + "form; render it on an interactive page to clear it.");
        }

        var clear = _find().Closest(".tb-field")?.QuerySelector("[data-part=clear]") ?? throw new
            InvalidOperationException("The field has no clear button; make it Clearable, give it some text, and leave "
                + "it editable.");
        await clear.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // Returns the typing, which may finish only after the search, since OnTextChanged may wait on the app's clock.
    private async Task<Task> TypeAndSearchAsync(string text)
    {
        var input = _find();
        Typing.ThrowIfLocked(input, "a search");
        if (input.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("An autocomplete on a static page is a plain input that posts with its "
                + "form; render it on an interactive page to type into it.");
        }

        var typing = input.InputAsync(new ChangeEventArgs { Value = text });
        await _scripts.WaitForAsync(() => typing.IsCompleted || (_find().GetAttribute("value") == text
            && _findAll($"[id='{_find().GetAttribute("aria-controls")}'][aria-busy]").Count == 0));
        return typing;
    }

    // The option that takes a FreeText field's typed text isn't a suggestion, but it can be chosen.
    private IEnumerable<IElement> Options(string parts = "[data-part=option]") =>
        _findAll($"[id='{_find().GetAttribute("aria-controls")}'] [role=option]:is({parts})");
}

/// <summary>A <c>TbMentionInput</c>, found by its label.</summary>
public sealed class TbMentionInputDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbMentionInputDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll,
        ScriptCalls scripts) : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The text the field shows.</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>The names of the suggestions for the mention being typed, in order.</summary>
    public IReadOnlyList<string> Suggestions => [.. Options().Select(Choices.NameOf)];

    /// <summary>Types this text, as a user does with the caret at its end. When it ends with a trigger and the start of
    /// a mention, such as <c>"Thanks @an"</c>, this waits for the suggestions. A read-only or disabled field throws.
    /// </summary>
    public async Task TypeAsync(string text)
    {
        Typing.ThrowIfLocked(_find(), "text");
        await _find().InputAsync(new ChangeEventArgs { Value = text });
        var query = QueryAt(text);
        var events = _scripts.MentionInput(_find());
        var number = ResultsFor() + 1;
        await _scripts.InvokeAsync(() => events.OnQuery(query?.Trigger, query?.Text ?? "", number));
    }

    /// <summary>Chooses the suggestion with this name for the mention being typed, as clicking it does: the trigger and
    /// the text after it become the trigger, the suggestion's text and a space. Type the start of the mention first
    /// with <see cref="TypeAsync"/>.</summary>
    public async Task ChooseAsync(string suggestion)
    {
        var text = Text ?? "";
        var query = QueryAt(text) ?? throw new InvalidOperationException(
            "No mention is being typed; type a trigger and the start of the mention with TypeAsync first.");
        var options = Options().ToList();
        var option = Choices.Named(options, suggestion);
        var events = _scripts.MentionInput(_find());
        var resultsFor = ResultsFor();
        await _scripts.InvokeAsync(() => events.OnChosen(options.IndexOf(option), resultsFor));
        var start = text.Length - query.Text.Length - query.Trigger.Length;
        await _find().InputAsync(new ChangeEventArgs { Value = $"{text[..start]}{option.GetAttribute("data-insert")} " });
    }

    // The number of the query the suggestions answer, which the script numbers as it asks.
    private int ResultsFor() => int.Parse(_findAll($"[id='{_find().GetAttribute("aria-controls")}']")[0]
        .GetAttribute("data-results-for")!, CultureInfo.InvariantCulture);

    private MentionQuery? QueryAt(string text) =>
        Typing.MentionAt(text, _find().GetAttribute("data-triggers") ?? "@");

    private IEnumerable<IElement> Options() =>
        _findAll($"[id='{_find().GetAttribute("aria-controls")}'] [role=option][data-part=option]");
}

/// <summary>A <c>TbColorPicker</c>, found by its label.</summary>
public sealed partial class TbColorPickerDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbColorPickerDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The color the field holds, as it was given or last committed, such as <c>#rrggbb</c>, or <c>null</c>
    /// when it holds none. Text typed but not yet committed doesn't count. On a static page, the field is a plain input,
    /// so this reads the color it was rendered with.</summary>
    public string? Value
    {
        get
        {
            var input = _find();
            if (input.HasAttribute("data-static") || input.HasAttribute("data-prerender"))
            {
                return input.GetAttribute("value") is { Length: > 0 } text ? text : null;
            }

            return input.GetAttribute("data-value");
        }
    }

    /// <summary>Types the color, as <c>#rrggbb</c>, or <c>#rrggbbaa</c> for a field with <c>Alpha</c>, and commits it,
    /// as typing it and pressing Enter does. On a static page the field is a plain input that posts with its form, so
    /// this throws, as it does for a disabled or read-only field.</summary>
    public async Task ChooseAsync(string color)
    {
        if (!HexColor().IsMatch(color))
        {
            throw new ArgumentException($"Pass the color as #rrggbb or #rrggbbaa, not {color}.", nameof(color));
        }

        var input = _find();
        Typing.ThrowIfLocked(input, "a color");
        if (input.HasAttribute("data-static") || input.HasAttribute("data-prerender"))
        {
            throw new InvalidOperationException("A color picker on a static page is a plain input that posts with its "
                + "form; render it on an interactive page to choose a color.");
        }

        await input.ChangeAsync(new ChangeEventArgs { Value = color });
    }

    [System.Text.RegularExpressions.GeneratedRegex("^#(?:[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")]
    private static partial System.Text.RegularExpressions.Regex HexColor();
}

/// <summary>A <c>TbFileUpload</c>, found by its label.</summary>
public sealed class TbFileUploadDriver : TbFieldDriver
{
    // The types a browser gives the files a test is most likely to pick; any other extension gets an empty type.
    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".avif"] = "image/avif", [".bmp"] = "image/bmp", [".csv"] = "text/csv", [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".gif"] = "image/gif", [".html"] = "text/html", [".jpeg"] = "image/jpeg", [".jpg"] = "image/jpeg",
        [".json"] = "application/json", [".mov"] = "video/quicktime", [".mp3"] = "audio/mpeg", [".mp4"] = "video/mp4",
        [".ogg"] = "audio/ogg", [".pdf"] = "application/pdf", [".png"] = "image/png",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".svg"] = "image/svg+xml", [".txt"] = "text/plain", [".wav"] = "audio/wav", [".webm"] = "video/webm",
        [".webp"] = "image/webp", [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", [".xml"] = "text/xml",
        [".zip"] = "application/zip",
    };

    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbFileUploadDriver(Func<IElement> find, ScriptCalls scripts) : base(find) => (_find, _scripts) = (find, scripts);

    /// <summary>Chooses the files at these paths, as dropping them or picking them in the file dialog does. A file
    /// with a common extension takes the type a browser gives it, such as <c>image/png</c> for a <c>.png</c>, and any
    /// other an empty type; to set the type yourself, pass <c>InputFileContent</c>s instead.
    /// On a static page the field is a native one that posts with its form, so this throws, as it does for a disabled
    /// or read-only field. The task completes when the field's <c>ValueChanged</c> handler does, so when that handler
    /// awaits a dialog, start this call without awaiting it, answer the dialog, then await the task.</summary>
    public async Task ChooseAsync(params string[] paths)
    {
        ArgumentOutOfRangeException.ThrowIfZero(paths.Length, nameof(paths));
        await ChosenFiles.ChooseAsync(Upload(), FromPaths(paths));
    }

    /// <summary>Chooses files made in the test, such as <c>InputFileContent.CreateFromText("Day one", "notes.txt")</c>,
    /// as dropping them or picking them in the file dialog does. Throws, and its task completes, as the paths
    /// overload's does.</summary>
    public async Task ChooseAsync(params InputFileContent[] files)
    {
        ArgumentOutOfRangeException.ThrowIfZero(files.Length, nameof(files));
        await ChosenFiles.ChooseAsync(Upload(), files);
    }

    /// <summary>The names of the files the field lists as chosen, in order. A field with <c>Hidden</c> set lists none.
    /// </summary>
    public IReadOnlyList<string> Files =>
        [.. FieldRoot().QuerySelectorAll("[data-part=file]").Select(file => file.GetAttribute("data-name")!)];

    /// <summary>Where the listed file with this name stands: <c>Chosen</c> for a field without <c>Upload</c>. Throws for
    /// a name the field doesn't list.</summary>
    public FileUploadStatus Status(string file) => Listed(file).GetAttribute("data-status") is { } status
        ? Enum.Parse<FileUploadStatus>(status, ignoreCase: true) : FileUploadStatus.Chosen;

    /// <summary>Waits until no file is being sent or waiting its turn, so the app's <c>Upload</c> has finished with each.
    /// </summary>
    public async Task WaitForUploadsAsync()
    {
        // Found first, so a field that isn't there fails as any helper does rather than as a wait that runs out.
        FieldRoot();
        await _scripts.WaitForAsync(() => !FieldRoot().HasAttribute("data-uploading"));
    }

    /// <summary>Sends the chosen files that haven't been sent, as the Upload button does when <c>AutoUpload</c> is
    /// off. Throws when the field shows no Upload button, or it is off.</summary>
    public async Task UploadAsync() => await PressAsync(FieldRoot().QuerySelector("[data-part=upload]"),
        "The field has no enabled Upload button: it needs Upload set, AutoUpload off and a file not yet sent.");

    /// <summary>Stops the upload of the listed file with this name, as its cancel button does. Throws when that file
    /// isn't being sent.</summary>
    public async Task CancelAsync(string file) => await PressAsync(Listed(file).QuerySelector("[data-part=cancel]"),
        $"\"{file}\" isn't being sent.");

    /// <summary>Sends the listed file with this name again, as its retry button does. Throws when that file's upload
    /// hasn't failed or been canceled.</summary>
    public async Task RetryAsync(string file) => await PressAsync(Listed(file).QuerySelector("[data-part=retry]"),
        $"\"{file}\" hasn't failed or been canceled.");

    /// <summary>Takes the listed file with this name off the field, as its remove button does. Throws while that file
    /// is being sent, when its button cancels instead, and for a disabled or read-only field.</summary>
    public async Task RemoveAsync(string file) => await PressAsync(Listed(file).QuerySelector("[data-part=remove]"),
        $"\"{file}\" can't be removed: it's being sent, or the field is disabled or read-only.");

    /// <summary>Takes every file off the field, as its Clear button does. Throws when the field lists no files, or is
    /// disabled or read-only.</summary>
    public async Task ClearAsync() => await PressAsync(FieldRoot().QuerySelector("[data-part=clear]"),
        "The field has no enabled Clear button: it lists no files, or is disabled or read-only.");

    private IElement Listed(string file) =>
        FieldRoot().QuerySelectorAll("[data-part=file]").FirstOrDefault(item => item.GetAttribute("data-name") == file)
        ?? throw new InvalidOperationException($"The field lists no file named \"{file}\".");

    private static async Task PressAsync(IElement? button, string missing)
    {
        if (button is null || button.HasAttribute("disabled"))
        {
            throw new InvalidOperationException(missing);
        }

        await button.ClickAsync(new MouseEventArgs());
    }

    // The files at these paths, each with the type a browser gives its extension.
    internal static InputFileContent[] FromPaths(string[] paths) => [.. paths.Select(path =>
        InputFileContent.CreateFromBinary(File.ReadAllBytes(path), Path.GetFileName(path), File.GetLastWriteTimeUtc(path),
            Types.GetValueOrDefault(Path.GetExtension(path), "")))];

    private IElement FieldRoot() => _find().Closest(".tb-file-upload")!;

    private IRenderedComponent<InputFile> Upload()
    {
        var input = _find();
        Choices.ThrowIfLocked(input);
        if (input.HasAttribute("data-prerender"))
        {
            throw new InvalidOperationException("This file upload is prerendered; render it on an interactive page to "
                + "choose files.");
        }

        return _scripts.InputFile(input.Id!);
    }
}

/// <summary>An open <c>TbLightbox</c>, found by its title.</summary>
public sealed class TbLightboxDriver
{
    private readonly TbDialogDriver _dialog;

    internal TbLightboxDriver(TbDialogDriver dialog) => _dialog = dialog;

    /// <summary>The lightbox, while it's open.</summary>
    public IElement Element => Find();

    /// <summary>The shown image's position, from 0.</summary>
    public int ActiveIndex => int.Parse(Part("frame").GetAttribute("data-index")!, CultureInfo.InvariantCulture);

    /// <summary>The shown image's alt text.</summary>
    public string Alt => Part("image").GetAttribute("alt")!;

    /// <summary>The shown image's caption, or null when it has none.</summary>
    public string? Caption => Find().QuerySelector("[data-part=caption]")?.TextContent.Trim();

    /// <summary>The zoom, as a multiple of the size that fits the image to the window: 1 until zoomed in.</summary>
    public double Zoom => double.Parse(Part("stage").GetAttribute("data-zoom")!, CultureInfo.InvariantCulture);

    /// <summary>How far the image is turned clockwise, in degrees: 0, 90, 180 or 270.</summary>
    public int Rotation => 90 * int.Parse(Part("stage").GetAttribute("data-turns")!, CultureInfo.InvariantCulture);

    /// <summary>Shows the next image, as pressing Next does. On the last image of a lightbox that doesn't loop, Next
    /// is off, so this throws.</summary>
    public Task NextAsync() => PressAsync("next");

    /// <summary>Shows the previous image, as pressing Previous does. On the first image of a lightbox that doesn't
    /// loop, Previous is off, so this throws.</summary>
    public Task PreviousAsync() => PressAsync("previous");

    /// <summary>Zooms in one step, as pressing Zoom in does. At the closest zoom it's off, so this throws.</summary>
    public Task ZoomInAsync() => PressAsync("zoom-in");

    /// <summary>Zooms out one step, as pressing Zoom out does. At the fitted size it's off, so this throws.</summary>
    public Task ZoomOutAsync() => PressAsync("zoom-out");

    /// <summary>Turns the image a quarter turn counterclockwise, as pressing Rotate left does.</summary>
    public Task RotateLeftAsync() => PressAsync("rotate-left");

    /// <summary>Turns the image a quarter turn clockwise, as pressing Rotate right does.</summary>
    public Task RotateRightAsync() => PressAsync("rotate-right");

    /// <summary>Undoes zoom and rotation, as pressing Fit to window does. With neither, it's off, so this throws.
    /// </summary>
    public Task FitAsync() => PressAsync("fit");

    /// <summary>Closes the lightbox with Escape, as a keyboard user does, and waits for the app's <c>OpenChanged</c>
    /// to finish.</summary>
    public Task CloseAsync() => _dialog.CancelAsync();

    private async Task PressAsync(string part)
    {
        var button = Part(part);
        if (button.GetAttribute("aria-disabled") == "true" || button.HasAttribute("disabled"))
        {
            throw new InvalidOperationException($"The lightbox's {part} button is off right now, so it can't be pressed.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement Part(string part) => Find().QuerySelector($"[data-part={part}]")
        ?? throw new InvalidOperationException($"The lightbox has no {part}; it shows only one image, or none.");

    private IElement Find() => _dialog.Find() is var dialog && dialog.ClassList.Contains("tb-lightbox") ? dialog
        : throw new InvalidOperationException("The open dialog isn't a lightbox; give the lightbox's title.");
}

/// <summary>An open dialog, found by its title: a <c>TbDialog</c> or <c>TbDrawer</c>, or one from
/// <c>IDialogService</c> such as a confirm.</summary>
public sealed class TbDialogDriver
{
    private readonly string? _title;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbDialogDriver(string? title, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_title, _findAll, _scripts) = (title, findAll, scripts);

    /// <summary>The dialog, while it's open.</summary>
    public IElement Element => Find();

    /// <summary>Waits up to <c>BunitContext.DefaultWaitTimeout</c> for the open dialog's script to attach, then
    /// returns the dialog, to find what it shows. A dialog on a static page opens and closes in the browser, so
    /// this throws for one, as it does when no dialog with the title is open.</summary>
    public async Task<IElement> WaitForAsync()
    {
        var dialog = Find();
        _scripts.Dialog(dialog);
        return dialog;
    }

    /// <summary>Waits until the app has closed the dialog, as it does once a save it started has finished. Returns at
    /// once when the dialog isn't open.</summary>
    public async Task WaitForClosedAsync() => await _scripts.WaitForAsync(() => !IsOpen);

    /// <summary>The dialog's title, which names it, read from the open dialog.</summary>
    public string Title => TitleOf(Find())!;

    /// <summary>Whether the dialog is open. A dialog on a static page opens and closes in the browser, so this throws
    /// for one.</summary>
    public bool IsOpen => Matching().Count > 0;

    /// <summary>Whether the dialog shows at its own size, minimized to its header or maximized to fill the window.
    /// </summary>
    public DialogWindowState WindowState => _scripts.Dialog(Find()).Dialog.WindowState;

    /// <summary>Whether the dialog is busy, such as while it saves, so the user can't dismiss it.</summary>
    public bool IsBusy => Find().HasAttribute("data-busy");

    /// <summary>Minimizes the dialog with its Minimize button, unless it's minimized already. Throws for a dialog
    /// without the button, which shows only when the dialog is <c>Minimizable</c>.</summary>
    public Task MinimizeAsync() => SetWindowStateAsync(DialogWindowState.Minimized, "minimize");

    /// <summary>Maximizes the dialog with its Maximize button, unless it's maximized already. Throws for a dialog
    /// without the button, which shows only when the dialog is <c>Maximizable</c>.</summary>
    public Task MaximizeAsync() => SetWindowStateAsync(DialogWindowState.Maximized, "maximize");

    /// <summary>Brings a minimized or maximized dialog back to its own size with its Restore button. Does nothing for
    /// a dialog at its own size.</summary>
    public async Task RestoreAsync() => await SetWindowStateAsync(DialogWindowState.Normal,
        WindowState == DialogWindowState.Minimized ? "minimize" : "maximize");

    /// <summary>Clicks the dialog's button with this name, such as a confirm's <c>Delete</c> or a form's <c>Save</c>.
    /// When the click closes the dialog, this waits for a <c>TbDialog</c>'s or <c>TbDrawer</c>'s <c>OpenChanged</c> to
    /// finish.</summary>
    public async Task ChooseAsync(string button)
    {
        var dialog = _scripts.Dialog(Find()).Dialog;
        var buttons = Find().QuerySelectorAll("button").Where(found => Choices.NameOf(found) == button).ToList();
        if (buttons is not [var only])
        {
            throw new InvalidOperationException($"Expected one button named \"{button}\" in the dialog, found "
                + $"{buttons.Count}.");
        }

        await ClickAndWaitAsync(dialog, only);
    }

    /// <summary>Clicks the close button in the dialog's header, whatever its label says, and waits for a
    /// <c>TbDialog</c>'s or <c>TbDrawer</c>'s <c>OpenChanged</c> to finish. Throws for a dialog without the button, and
    /// for a busy one, which the button can't close.</summary>
    public async Task CloseAsync()
    {
        var button = Find().QuerySelector(":scope > [data-part=header] [data-part=close]")
            ?? throw new InvalidOperationException("This dialog has no Close button.");
        ThrowIfBusy();
        await ClickAndWaitAsync(_scripts.Dialog(Find()).Dialog, button);
    }

    private async Task ClickAndWaitAsync(DialogReference dialog, IElement button)
    {
        var answered = _scripts.AnsweredDialogs;
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        await AnsweredAsync(dialog, answered);
    }

    /// <summary>Dismisses the dialog with Escape, as a keyboard user does, and waits for a <c>TbDialog</c>'s or
    /// <c>TbDrawer</c>'s <c>OpenChanged</c> to finish. This throws for a dialog whose options don't let Escape dismiss
    /// it, and for a busy one.</summary>
    public async Task CancelAsync()
    {
        var frame = _scripts.Dialog(Find());
        if (frame.Dialog.Options.DismissOnEscape != true)
        {
            throw new InvalidOperationException("This dialog's options don't let Escape dismiss it.");
        }

        ThrowIfBusy();

        var answered = _scripts.AnsweredDialogs;
        await _scripts.InvokeAsync(() => frame.Dismiss(DialogDismissReason.Escape));
        await AnsweredAsync(frame.Dialog, answered);
    }

    private void ThrowIfBusy()
    {
        if (IsBusy)
        {
            throw new InvalidOperationException("This dialog is busy, so the user can't dismiss it. Wait for the app "
                + "to finish, or press Escape yourself to check that it stays open.");
        }
    }

    // The header's Minimize and Maximize buttons each toggle between their state and the dialog's own size.
    private async Task SetWindowStateAsync(DialogWindowState state, string part)
    {
        if (WindowState == state)
        {
            return;
        }

        var button = Find().QuerySelector($":scope > [data-part=header] [data-part={part}]")
            ?? throw new InvalidOperationException($"This dialog has no {char.ToUpperInvariant(part[0])}{part[1..]} "
                + "button.");
        var dialog = _scripts.Dialog(Find()).Dialog;
        var counted = dialog.WindowStateCommits;
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        await _scripts.WaitForAsync(() => dialog.WindowStateCommits > counted);
    }

    // A dialog that stays open, or that its content kept open, has no answer to wait for.
    private Task AnsweredAsync(DialogReference dialog, int answered) =>
        dialog.IsClosing ? _scripts.WaitForAnswerAsync(answered) : Task.CompletedTask;

    internal IElement Find()
    {
        var dialogs = Matching();
        return dialogs.Count == 1 ? dialogs[0] : throw new InvalidOperationException(dialogs.Count == 0
            ? _title is null ? "No dialog is in the markup." : $"No dialog titled \"{_title}\" is in the markup."
            : _title is null ? $"{dialogs.Count} dialogs are open; give the title of the one to use."
            : $"{dialogs.Count} dialogs are titled \"{_title}\"; give each its own title.");
    }

    // A static page's dialog has the browser open and close it.
    private List<IElement> Matching()
    {
        var dialogs = _findAll("dialog[data-part=dialog]")
            .Where(dialog => _title is null || TitleOf(dialog) == _title).ToList();
        if (dialogs.Any(dialog => dialog.HasAttribute("closedby")))
        {
            throw new InvalidOperationException("A dialog on a static page opens and closes in the browser; test it in "
                + "Playwright.");
        }

        return dialogs;
    }

    // Named as a browser names it, so a title of markup on several lines reads as one line of words.
    private string? TitleOf(IElement dialog) =>
        _findAll($"[id='{dialog.GetAttribute("aria-labelledby")}']").SingleOrDefault() is { } title
            ? Choices.NameOf(title) : null;
}

/// <summary>A <c>TbTagInput</c>, found by its label.</summary>
public sealed class TbTagInputDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbTagInputDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The tags the field shows, in order.</summary>
    public IReadOnlyList<string> Tags => [.. TagElements().Select(TextOf)];

    /// <summary>Adds this text as a tag, through the same event the field's script raises on Enter, so a duplicate,
    /// a tag past the limit or one the field's check refuses shows its message, as in a browser. A disabled or
    /// read-only field throws, since the user can't type in it.</summary>
    public async Task AddAsync(string text)
    {
        var input = _find();
        if (Locks.IsLocked(input))
        {
            throw new InvalidOperationException("This tag input is disabled or read-only, so tags can't be added.");
        }

        await input.TriggerEventAsync("ontbtagadd", new TagAddEventArgs { Text = text });
    }

    /// <summary>Removes this tag with its remove button, as a click does. A tag the field doesn't show, or one it
    /// shows without a remove button because the field is disabled or read-only, throws.</summary>
    public async Task RemoveAsync(string tag)
    {
        var button = TagElements().FirstOrDefault(element => TextOf(element) == tag)
                ?.QuerySelector("[data-part=remove]")
            ?? throw new InvalidOperationException($"The tag input has no tag \"{tag}\" that can be removed.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>The suggestions in the field's list, in order, from what was typed last.</summary>
    public IReadOnlyList<string> Suggestions => [.. Options().Select(Choices.NameOf)];

    /// <summary>Types the text, as a user does, and waits for the suggestions for it: the field's <c>Items</c> that
    /// contain it, or its <c>Search</c>'s results. Choose one next with <see cref="ChooseAsync"/>. A field with no
    /// <c>Items</c> or <c>Search</c>, a statically rendered one, and a disabled or read-only one throw.</summary>
    public async Task SearchAsync(string text)
    {
        var input = _find();
        Typing.ThrowIfLocked(input, "a search");
        if (input.GetAttribute("aria-controls") is null)
        {
            throw new InvalidOperationException("This tag input suggests nothing: give it Items or a Search, and "
                + "render it on an interactive page.");
        }

        await input.InputAsync(new ChangeEventArgs { Value = text });
    }

    /// <summary>Chooses the suggestion with this name, as a click does, which adds it as a tag, or shows the field's
    /// message if it refuses it. Type first with <see cref="SearchAsync"/>. It throws when no suggestion has this name.
    /// </summary>
    public async Task ChooseAsync(string suggestion) =>
        await Choices.Named(Options().ToList(), suggestion).ClickAsync(new MouseEventArgs { Detail = 1 });

    private static string TextOf(IElement tag) => Choices.NameOf(tag.QuerySelector(".tb-chip__label")!);

    private IEnumerable<IElement> TagElements() =>
        _find().Closest("[data-part=control]")?.QuerySelectorAll("[data-part=tag]") ?? Enumerable.Empty<IElement>();

    // The list sits in the box beside the input it belongs to.
    private IEnumerable<IElement> Options() => _find().GetAttribute("aria-controls") is { } list
        ? _find().Closest("[data-part=control]")?.QuerySelectorAll($"[id='{list}'] [role=option][data-part=option]")
            ?? Enumerable.Empty<IElement>()
        : [];
}

/// <summary>A <c>TbSignaturePad</c>, found by its label.</summary>
public sealed class TbSignaturePadDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbSignaturePadDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>Whether something is drawn or a name is typed.</summary>
    public bool IsSigned => _find().QuerySelector("[data-part=surface] > svg:not([data-part=draft]) > path") is not null
        || !string.IsNullOrWhiteSpace(_find().QuerySelector("[data-part=typed-name] input")?.GetAttribute("value"));

    /// <summary>Draws a stroke through these points, in the space the pad shows, 600 wide and as high as its
    /// <c>SpaceHeight</c> (200 by default), or as the signature it was given, as a pointer pressed on the first and
    /// lifted on the last would. Throws when the pad is switched to typing a name.</summary>
    public async Task DrawAsync(params (double X, double Y)[] points) =>
        await (_find().QuerySelector("[data-part=surface]")
            ?? throw new InvalidOperationException("The signature pad is set to typing a name, so it can't be drawn on."))
            .TriggerEventAsync("ontbsignaturestroke", new SignatureStrokeEventArgs
            {
                Points = [.. points.SelectMany(point => new[] { point.X, point.Y })],
            });

    /// <summary>Clicks Undo, which takes back the last stroke. Throws when there's nothing to take back or the pad is
    /// disabled or read-only.</summary>
    public async Task UndoAsync() => await Button("undo").ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Clicks Clear. Throws when there's nothing to clear or the pad is disabled or read-only.</summary>
    public async Task ClearAsync() => await Button("clear").ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Switches to typing a name if the pad isn't already, and types this one, which the pad takes as the
    /// field changes.</summary>
    public async Task TypeNameAsync(string name)
    {
        if (_find().QuerySelector("[data-part=type-name]")?.GetAttribute("aria-pressed") != "true")
        {
            await Button("type-name").ClickAsync(new MouseEventArgs { Detail = 1 });
        }

        await _find().QuerySelector("[data-part=typed-name] input")!.ChangeAsync(new ChangeEventArgs { Value = name });
    }

    private IElement Button(string part) =>
        _find().QuerySelector($"[data-part={part}]") is { } button && !button.HasAttribute("disabled")
            ? button : throw new InvalidOperationException($"The signature pad's {part} button is disabled.");
}

/// <summary>A <c>TbCalendar</c>, <c>TbRangeCalendar</c> or <c>TbMultiCalendar</c>, found by its label.</summary>
public sealed class TbCalendarDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbCalendarDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>Picks this date as a user would: up to the years, over to its decade, then down through its year and
    /// month to the day. A calendar with <c>Pick</c> stops at the month or the year, which it holds as their first
    /// day, or the first day <c>Min</c> allows. A multiple calendar adds the date, and leaves one already chosen
    /// alone. A range calendar throws, since it takes two dates, and so does a disabled or read-only calendar, or a
    /// date it can't choose.</summary>
    public async Task ChooseAsync(DateOnly date)
    {
        var selection = Unlocked().GetAttribute("data-selection");
        if (selection == "range")
        {
            throw new InvalidOperationException(
                "This calendar chooses a range, so give ChooseAsync its start and end.");
        }

        var pick = Grid().GetAttribute("data-pick");
        var cell = await GoToAsync(date, pick);
        if (selection != "multiple" || cell.ParentElement!.GetAttribute("aria-selected") != "true")
        {
            await ClickCellAsync(cell, date);
        }
    }

    /// <summary>Picks a range calendar's start and then its end, each as <see cref="ChooseAsync(DateOnly)"/> picks a
    /// date. The end can be the start, for a range of one day. It throws for a calendar that doesn't choose a range,
    /// an end before the start, a disabled or read-only calendar, or a date it can't choose, such as an end
    /// <c>MinDays</c> or <c>MaxDays</c> rules out.</summary>
    public async Task ChooseAsync(DateOnly start, DateOnly end)
    {
        if (Unlocked().GetAttribute("data-selection") != "range")
        {
            throw new InvalidOperationException("This calendar doesn't choose a range, so give ChooseAsync one date.");
        }

        if (end < start)
        {
            throw new ArgumentException("The end comes before the start, which would start the range again there.",
                nameof(end));
        }

        await ClickCellAsync(await GoToAsync(start, null), start);
        await ClickCellAsync(await GoToAsync(end, null), end);
        // The start picked again is refused when MinDays rules out a one-day range, so the start still waits.
        if (Grid().HasAttribute("data-anchor"))
        {
            throw new InvalidOperationException($"The calendar can't choose {end:yyyy-MM-dd}.");
        }
    }

    /// <summary>Takes this date out of a multiple calendar, as picking it again does, and leaves a date that isn't
    /// chosen alone. A calendar that takes one date or a range throws, and so does a disabled or read-only one.
    /// </summary>
    public async Task UnchooseAsync(DateOnly date)
    {
        if (Unlocked().GetAttribute("data-selection") != "multiple")
        {
            throw new InvalidOperationException("Only a multiple calendar can take a date out.");
        }

        var cell = await GoToAsync(date, null);
        if (cell.ParentElement!.GetAttribute("aria-selected") == "true")
        {
            await ClickAsync(cell);
        }
    }

    private IElement Unlocked()
    {
        var grid = Grid();
        if (grid.GetAttribute("aria-disabled") == "true" || grid.GetAttribute("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This calendar is disabled or read-only, so no date can be chosen.");
        }

        return grid;
    }

    // Goes up to the years and back down to the cell that holds the date: the day, or with Pick its month or year.
    private async Task<IElement> GoToAsync(DateOnly date, string? pick)
    {
        while (Grid().GetAttribute("data-view") != "years")
        {
            await ClickAsync(_find().QuerySelector("[data-part=title]")!);
        }

        var year = $"{date.Year:0000}-01-01";
        while (Cell(year) is null)
        {
            var shown = int.Parse(Grid().QuerySelector("[data-date]")!.GetAttribute("data-date")![..4],
                CultureInfo.InvariantCulture);
            await ClickAsync(_find().QuerySelector(shown > date.Year ? "[data-part=previous]" : "[data-part=next]")!);
        }

        if (pick == "year")
        {
            return Cell(year)!;
        }

        await ClickCellAsync(Cell(year)!, date);
        var month = $"{date.Year:0000}-{date.Month:00}-01";
        if (pick == "month")
        {
            return Cell(month)!;
        }

        await ClickCellAsync(Cell(month)!, date);
        return Cell(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))!;
    }

    private IElement Grid() => _find().QuerySelector("[role=grid]")
        ?? throw new InvalidOperationException("This calendar isn't interactive, so it shows no grid to pick from.");

    private IElement? Cell(string iso) => Grid().QuerySelector($"[data-date='{iso}']");

    private static Task ClickCellAsync(IElement cell, DateOnly date) => cell.GetAttribute("aria-disabled") != "true"
        ? ClickAsync(cell) : throw new InvalidOperationException($"The calendar can't choose {date:yyyy-MM-dd}.");

    private static Task ClickAsync(IElement button) => button.ClickAsync(new MouseEventArgs { Detail = 1 });
}

/// <summary>A <c>TbRichTextEditor</c>, found by its label.</summary>
public sealed class TbRichTextEditorDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbRichTextEditorDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll,
        ScriptCalls scripts) : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>Replaces the editor's text with this HTML and commits it, through the same event the editor's script
    /// raises in a browser, so the value keeps only the formats the editor allows. A disabled or read-only editor
    /// throws, since the user can't change it.</summary>
    public async Task EnterAsync(string html) =>
        await Unlocked().TriggerEventAsync("ontbrichtextchange", new RichTextChangeEventArgs { Html = html });

    /// <summary>Pastes this HTML, through the same event the editor's script raises in a browser, and returns the HTML
    /// the editor would put in at the caret: what the app's <c>TransformPaste</c> returns. bUnit runs no script, so the
    /// editor's text and value stay as they are. An editor without a <c>TransformPaste</c> throws, since a browser
    /// puts its paste in without it, and so does a disabled or read-only one, since the user can't change it.</summary>
    public async Task<string?> PasteAsync(string html)
    {
        if (!_scripts.RichTextTransformsPaste(_find().Id!))
        {
            throw new InvalidOperationException("The editor has no TransformPaste, so a browser puts a paste in "
                + "without the app; enter the HTML with EnterAsync to test what the editor keeps.");
        }

        return await _scripts.RichTextInsertAsync(() => Unlocked().TriggerEventAsync("ontbrichtextpaste",
            new RichTextChangeEventArgs { Html = html }), "insertPasted");
    }

    /// <summary>The canonical HTML of the editor's text: only the formats the editor allows, written the same way
    /// whatever HTML put them in.</summary>
    public string Html => _scripts.RichTextHtml(_find().Id!);

    /// <summary>How the paragraph with this text is aligned, read from <see cref="Html"/>: a <c>'\n'</c> in the text
    /// is a line break. Throws when no paragraph, or more than one, has the text.</summary>
    public RichTextAlignment AlignmentOf(string paragraph) => ParagraphWith(paragraph).Alignment;

    /// <summary>Which way the paragraph with this text runs, read from <see cref="Html"/>: a <c>'\n'</c> in the text
    /// is a line break. A paragraph without a direction of its own is <see cref="RichTextDirection.Auto"/>. Throws
    /// when no paragraph, or more than one, has the text.</summary>
    public RichTextDirection DirectionOf(string paragraph) => ParagraphWith(paragraph).Direction;

    /// <summary>The language of the paragraph with this text, as its BCP 47 tag, read from <see cref="Html"/>: a
    /// <c>'\n'</c> in the text is a line break. Null for a paragraph without a language of its own. Throws when no
    /// paragraph, or more than one, has the text.</summary>
    public string? LanguageOf(string paragraph) => ParagraphWith(paragraph).Language;

    /// <summary>The language a run of the paragraph with this text is read in, as its BCP 47 tag, read from
    /// <see cref="Html"/>: the run's own, such as a word in another language, else the paragraph's. The run is the
    /// stretch of text with one set of formats, link, color and language whose text is exactly
    /// <paramref name="run"/>. Null when neither has a language. Throws when no paragraph, or more than one, has the
    /// text <paramref name="paragraph"/>, or when no run of it, or more than one, has the text
    /// <paramref name="run"/>.</summary>
    public string? LanguageOf(string paragraph, string run)
    {
        var found = ParagraphWith(paragraph);
        var runs = found.Runs.Where(each => each.Text == run).ToList();
        return runs.Count == 1 ? runs[0].Language ?? found.Language : throw new InvalidOperationException(
            runs.Count == 0 ? $"The paragraph \"{paragraph}\" has no run \"{run}\"."
            : $"The paragraph \"{paragraph}\" has {runs.Count} runs \"{run}\", so which one to read is unclear.");
    }

    private RichTextParagraph ParagraphWith(string text)
    {
        var found = RichTextDocument.Parse(Html, Readable).Paragraphs.Where(each => each.Text == text).ToList();
        return found.Count == 1 ? found[0] : throw new InvalidOperationException(found.Count == 0
            ? $"The editor has no paragraph \"{text}\"."
            : $"The editor has {found.Count} paragraphs \"{text}\", so which one to read is unclear.");
    }

    // Keeps every kind of block, the alignment, the direction and the language; the HTML already holds only what the
    // editor allows.
    private static readonly RichTextSchema Readable = new()
    {
        Blocks = RichTextSchema.Default.Blocks | RichTextBlocks.Images | RichTextBlocks.Tables
            | RichTextBlocks.PageBreaks,
        Alignment = true,
        Direction = true,
        Language = true,
    };

    private IElement Unlocked()
    {
        var editor = _find();
        if (editor.GetAttribute("aria-disabled") == "true" || editor.GetAttribute("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This editor is disabled or read-only, so its text can't be changed.");
        }

        return editor;
    }

    /// <summary>Mentions an item, as typing this text into an empty editor and choosing the suggestion with this
    /// name does. The text must end with a trigger and the start of the mention, such as <c>"Thanks @ad"</c>. The
    /// app's search runs for it, and the editor's text becomes the text before the trigger, the mention and a
    /// space. A disabled or read-only editor throws.</summary>
    public async Task MentionAsync(string typed, string suggestion)
    {
        var editor = Unlocked();
        var events = _scripts.RichTextMentions(editor);
        var query = Typing.MentionAt(typed, editor.GetAttribute("data-triggers") ?? "")
            ?? throw new InvalidOperationException($"\"{typed}\" doesn't end with a mention being typed: one of "
                + "the editor's triggers at the start of a word, with no space after it.");
        var list = $"[id='{editor.GetAttribute("aria-controls")}']";
        var number = int.Parse(_findAll(list)[0].GetAttribute("data-results-for")!, CultureInfo.InvariantCulture) + 1;
        await _scripts.InvokeAsync(() => events.OnQuery(query.Trigger, query.Text, number));
        var options = _findAll($"{list} [role=option][data-part=option]").ToList();
        var option = Choices.Named(options, suggestion);
        var item = new MentionItem(option.GetAttribute("data-insert")![query.Trigger.Length..])
        {
            Id = option.GetAttribute("data-mention-id"),
        };
        await _scripts.InvokeAsync(() => events.OnChosen(options.IndexOf(option), number));
        var before = typed[..^(query.Trigger.Length + query.Text.Length)];
        await EnterAsync(new RichTextDocument(
            [new([new(before), new(new Mention(query.Trigger, item)), new(" ")])]).ToHtml());
    }

    /// <summary>Runs one of the app's slash commands, as typing this text into an empty editor and choosing the
    /// command with this name does. The text must end with a slash and the start of the command's name or of one
    /// of its keywords, such as <c>"Bring /pack"</c>. The command's <c>OnChosen</c> is called, and the editor's
    /// text becomes the text before the slash and then the command's HTML. Naming one of the editor's own commands,
    /// such as Heading 1, throws: only the editor's script changes a block, so give <see cref="EnterAsync"/> the HTML
    /// instead. A disabled or read-only editor throws.</summary>
    public async Task SlashCommandAsync(string typed, string command)
    {
        var editor = Unlocked();
        var query = Typing.MentionAt(typed, "/")
            ?? throw new InvalidOperationException($"\"{typed}\" doesn't end with a slash command being typed: a "
                + "slash at the start of a word, with no space after it.");
        if (!editor.HasAttribute("data-slash-commands"))
        {
            throw new InvalidOperationException("The editor has no slash commands: it needs SlashCommands, and its "
                + "script attaches once it renders interactively.");
        }

        var events = _scripts.RichTextMentions(editor);
        var list = $"[id='{editor.GetAttribute("aria-controls")}']";
        var number = int.Parse(_findAll(list)[0].GetAttribute("data-results-for")!, CultureInfo.InvariantCulture) + 1;
        await _scripts.InvokeAsync(() => events.OnQuery(query.Trigger, query.Text, number, "paragraph"));
        var options = _findAll($"{list} [role=option][data-part=option]").ToList();
        if (options.Count == 0)
        {
            throw new InvalidOperationException($"The editor lists no command for \"/{query.Text}\": it needs "
                + "SlashCommands, and a command with that text in its name or keywords.");
        }

        var option = Choices.Named(options, command);
        var id = option.GetAttribute("data-mention-id") ?? "";
        if (!id.StartsWith(RichTextCommand.IdPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"\"{command}\" is one of the editor's own commands, which only its "
                + "script runs. Give EnterAsync the HTML it would make instead.");
        }

        await _scripts.InvokeAsync(() => events.OnChosen(options.IndexOf(option), number));
        var html = await _scripts.RichTextInsertAsync(() => events.OnCommand(id));
        var put = RichTextDocument.Parse(html, events.Schema ?? RichTextSchema.Default).Paragraphs;
        var before = typed[..^(query.Trigger.Length + query.Text.Length)];
        var line = new RichTextParagraph([new(before)]);
        // As the script puts the HTML in: text joins the line being typed, keeping its alignment, direction and
        // language only when nothing was typed, and otherwise keeping its language as its runs'; a heading, quote or
        // list starts under it, or in its place when nothing was typed; and a rule, page break, image or table stands
        // apart, with a paragraph after it when it comes last.
        IEnumerable<RichTextParagraph> text = put switch
        {
            [{ Kind: RichTextParagraphKind.Paragraph } first, ..] =>
            [
                new([.. line.Runs, .. first.Runs.Select(run => run with { Language = run.Language ?? first.Language })])
                {
                    Alignment = before.Length == 0 ? first.Alignment : default,
                    Direction = before.Length == 0 ? first.Direction : default,
                    Language = before.Length == 0 ? first.Language : null,
                },
                .. put.Skip(1),
            ],
            [var first, ..] when before.Length == 0 && HoldsText(first) => put,
            _ => [line, .. put],
        };
        await EnterAsync(new RichTextDocument(HoldsText(put[^1]) ? text : [.. text, new([])]).ToHtml());
    }

    private static bool HoldsText(RichTextParagraph paragraph) => paragraph.Kind is not (RichTextParagraphKind.Rule
        or RichTextParagraphKind.PageBreak or RichTextParagraphKind.Image or RichTextParagraphKind.TableCell);
}

/// <summary>The <c>TbTour</c> on the page.</summary>
public sealed class TbTourDriver
{
    private readonly Func<IReadOnlyList<IElement>> _find;

    internal TbTourDriver(Func<IReadOnlyList<IElement>> find) => _find = find;

    /// <summary>The tour, while it shows.</summary>
    public IElement Element => Tour();

    /// <summary>Whether the tour shows.</summary>
    public bool IsOpen => _find().Count > 0;

    /// <summary>The shown step's position, from 0.</summary>
    public int ActiveIndex => int.Parse(Tour().GetAttribute("data-step")!, CultureInfo.InvariantCulture);

    /// <summary>The shown step's title.</summary>
    public string Title => Tour().QuerySelector("[data-part=title]")!.TextContent.Trim();

    /// <summary>Goes to the next step, as pressing Next does, or ends the tour as completed on the last step, as
    /// pressing Done does.</summary>
    public Task NextAsync() => PressAsync("next");

    /// <summary>Goes back a step, as pressing Back does. The first step has no Back button, so this throws there.
    /// </summary>
    public Task BackAsync() => PressAsync("back");

    /// <summary>Ends the tour as skipped, as pressing Skip tour does.</summary>
    public Task SkipAsync() => PressAsync("skip");

    private async Task PressAsync(string part)
    {
        var button = Tour().QuerySelector($"[data-part={part}]")
            ?? throw new InvalidOperationException($"The tour's step has no {part} button.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement Tour() => _find() is [var only] ? only
        : throw new InvalidOperationException(_find().Count == 0 ? "No tour shows." : "More than one tour shows.");
}

/// <summary>A <c>TbMarkdownEditor</c>, found by its label.</summary>
public sealed class TbMarkdownEditorDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbMarkdownEditorDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The markdown the editor holds.</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>The HTML the preview shows, or null while it isn't shown.</summary>
    public string? PreviewHtml => Editor().QuerySelector("[data-part=preview]:not([hidden])")?.InnerHtml;

    /// <summary>Replaces the editor's markdown with this text, as typing it does, and leaves the editor. A read-only
    /// or disabled editor throws, since a user can't type into it.</summary>
    public async Task EnterAsync(string text)
    {
        Typing.ThrowIfLocked(_find(), "text");
        await _find().InputAsync(new ChangeEventArgs { Value = text });
        await LeaveAsync();
    }

    /// <summary>Shows the preview with the Preview button, unless it shows already. An editor whose preview isn't
    /// <c>MarkdownPreview.Toggle</c> throws, since it has no such button.</summary>
    public Task ShowPreviewAsync() => PreviewAsync(true);

    /// <summary>Hides the preview with the Preview button, showing the text again, unless it's hidden already. It
    /// throws as <see cref="ShowPreviewAsync"/> does.</summary>
    public Task HidePreviewAsync() => PreviewAsync(false);

    private async Task PreviewAsync(bool shown)
    {
        var button = Editor().QuerySelector("[data-part=preview-toggle]")
            ?? throw new InvalidOperationException("This editor has no Preview button; its Preview is Beside or None.");
        if ((button.GetAttribute("aria-pressed") == "true") != shown)
        {
            await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    private IElement Editor() => _find().Closest("[data-part=editor]")!;
}

/// <summary>A <c>TbTreeView</c>, found by its accessible name, with the same helper names as the Playwright locator.
/// Rows are found by their path of texts from a root, such as <c>("Docs", "Guide")</c>, or from a branch's row.
/// </summary>
public sealed class TbTreeDriver
{
    private readonly Func<IElement> _find;
    private readonly string[] _branch;
    // Null for a tree select's tree, whose rows can't be renamed or moved to another list.
    private readonly ScriptCalls? _scripts;
    // Finds the other lists of the tree's MoveGroup.
    private readonly Func<string, IReadOnlyList<IElement>>? _findAll;

    internal TbTreeDriver(Func<IElement> find, ScriptCalls? scripts = null,
        Func<string, IReadOnlyList<IElement>>? findAll = null) : this(find, [], scripts, findAll) { }

    /// <summary>The tree.</summary>
    public IElement Element => _find();

    private TbTreeDriver(Func<IElement> find, string[] branch, ScriptCalls? scripts,
        Func<string, IReadOnlyList<IElement>>? findAll) =>
        (_find, _branch, _scripts, _findAll) = (find, branch, scripts, findAll);

    /// <summary>The texts of the rows that show, in order, as the app gives them, spaces included: the texts a path
    /// matches. In a branch, only the rows inside it count.</summary>
    public IReadOnlyList<string> Texts => [.. Shown().Select(row => row.GetAttribute("data-text") ?? "")];

    /// <summary>The rows inside the row at this path, as a driver whose paths start there, such as
    /// <c>Branch("Docs").SelectAsync("Guide")</c>. Its steps open the branch's row as they open the rows above.
    /// </summary>
    public TbTreeDriver Branch(params string[] path) => new(_find, [.. _branch, .. path], _scripts, _findAll);

    /// <summary>The row with this text at any depth, which must be showing. It throws when no row or several rows show
    /// the text; <see cref="Item"/> tells them apart by their path.</summary>
    public IElement Row(string text)
    {
        List<IElement> rows = [.. Shown().Where(row => row.GetAttribute("data-text") == text)];
        return rows.Count == 1 ? rows[0] : throw new InvalidOperationException(rows.Count == 0
            ? $"No row shows {text}." : $"{rows.Count} rows show {text}, so find it by its path with Item.");
    }

    /// <summary>The row at this path, which must be showing. When several rows match, it is the first.</summary>
    public IElement Item(params string[] path) => At([.. _branch, .. path]);

    /// <summary>Every row at this path, for rows that share their text. Their parents must be open.</summary>
    public IReadOnlyList<IElement> Items(params string[] path) => Find([.. _branch, .. path]);

    /// <summary>Whether the user can drag the row at this path.</summary>
    public bool IsMovable(params string[] path) => Item(path).HasAttribute("data-draggable");

    private IElement At(string[] path) => Find(path).FirstOrDefault()
        ?? throw new InvalidOperationException($"No row shows at {string.Join(" > ", path)}.");

    private List<IElement> Find(string[] path)
    {
        var rows = OwnRows();
        List<IElement> found = [];
        Walk(0, 0);
        return found;

        // Each name is looked for after its parent row and before the next row at the parent's level.
        void Walk(int start, int depth)
        {
            for (var index = start; index < rows.Count; index++)
            {
                var level = int.Parse(rows[index].GetAttribute("aria-level")!, CultureInfo.InvariantCulture);
                if (level <= depth)
                {
                    break;
                }

                if (level == depth + 1 && rows[index].GetAttribute("data-text") == path[depth])
                {
                    if (depth == path.Length - 1)
                    {
                        found.Add(rows[index]);
                    }
                    else
                    {
                        Walk(index + 1, depth + 1);
                    }
                }
            }
        }
    }

    /// <summary>Opens each row along the path, as clicking its toggle does.</summary>
    public async Task ExpandAsync(params string[] path)
    {
        string[] full = [.. _branch, .. path];
        for (var depth = 1; depth <= full.Length; depth++)
        {
            var row = At(full[..depth]);
            if (row.GetAttribute("aria-expanded") == "false")
            {
                await row.QuerySelector("[data-part=toggle]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
            }
        }
    }

    /// <summary>Closes the row at this path, as clicking its toggle does. It must be showing.</summary>
    public async Task CollapseAsync(params string[] path)
    {
        var row = Item(path);
        if (row.GetAttribute("aria-expanded") == "true")
        {
            await row.QuerySelector("[data-part=toggle]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Opens the rows above the one at this path and activates it, as double-clicking it does. That raises
    /// the tree's <c>OnActivate</c>. It also opens or closes a row with children, unless the row is disabled, or can
    /// be selected and the tree has an <c>OnActivate</c>.</summary>
    public async Task ActivateAsync(params string[] path)
    {
        await ExpandAsync(path[..^1]);
        // A double-click starts with two clicks, which can select the row or open one that can't be selected.
        await Item(path).ClickAsync(new MouseEventArgs { Detail = 1 });
        await Item(path).ClickAsync(new MouseEventArgs { Detail = 2 });
        await Item(path).DoubleClickAsync(new MouseEventArgs { Detail = 2 });
    }

    /// <summary>Opens every row, and the rows that appear inside them as they open. In a branch, it opens the branch's
    /// row and the rows inside it. A tree inside a row is a tree of its own, which this leaves closed; open it with its
    /// own helper.</summary>
    public async Task ExpandAllAsync()
    {
        await ExpandAsync();
        while (Shown().FirstOrDefault(row => row.GetAttribute("aria-expanded") == "false") is { } row)
        {
            var key = row.GetAttribute("data-key");
            await row.QuerySelector("[data-part=toggle]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
            // A disabled tree doesn't open, so the same row would be clicked forever.
            if (Shown().Any(again => again.GetAttribute("data-key") == key
                && again.GetAttribute("aria-expanded") == "false"))
            {
                throw new InvalidOperationException($"The row {row.GetAttribute("data-text")} didn't open.");
            }
        }
    }

    /// <summary>Opens the rows above the one at this path and selects it, as clicking it does.</summary>
    public async Task SelectAsync(params string[] path)
    {
        await ExpandAsync(path[..^1]);
        await Item(path).ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Opens the rows above the one at this path and checks it, as clicking its box does.</summary>
    public async Task CheckAsync(params string[] path)
    {
        await ExpandAsync(path[..^1]);
        await (Item(path).QuerySelector("[data-part=check]")
            ?? throw new InvalidOperationException($"The row at {string.Join(" > ", path)} has no box to check."))
            .ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Drops the row at <paramref name="row"/> where dragging it onto the top edge of the row at
    /// <paramref name="target"/> does: just before it, or where the tree's <c>MovePositions</c> and
    /// <c>ItemMovePositions</c> send that edge. Both rows must be showing, and the row must be one the tree lets move.
    /// </summary>
    public async Task DragBeforeAsync(string[] row, string[] target) =>
        await DragAsync(row, target, TreeMovePosition.Before);

    /// <summary>Drops the row at <paramref name="row"/> where dragging it onto the bottom edge of the row at
    /// <paramref name="target"/> does: just after it, which for an open row means above its first child, or where the
    /// tree's <c>MovePositions</c> and <c>ItemMovePositions</c> send that edge. Both rows must be showing, and the row
    /// must be one the tree lets move.</summary>
    public async Task DragAfterAsync(string[] row, string[] target) =>
        await DragAsync(row, target, TreeMovePosition.After);

    /// <summary>Drops the row at <paramref name="row"/> where dragging it onto the middle of the row at
    /// <paramref name="target"/> does: inside it, or where the tree's <c>MovePositions</c> and
    /// <c>ItemMovePositions</c> send the middle. Both rows must be showing, and the row must be one the tree lets move.
    /// </summary>
    public async Task DragIntoAsync(string[] row, string[] target) =>
        await DragAsync(row, target, TreeMovePosition.Inside);

    /// <summary>Drops the row at <paramref name="row"/> just after the open row at <paramref name="target"/> and every
    /// row inside it, as a drag onto the bottom edge of that branch's last row does with the pointer under the open
    /// row's indent. The tree's <c>MovePositions</c> and <c>ItemMovePositions</c> can send it elsewhere, as they would
    /// that drag. When the row at <paramref name="target"/> is closed, or has no rows showing inside it, this does what
    /// <c>DragAfterAsync</c> does. Both rows must be showing, and the row must be one the tree lets move.</summary>
    public async Task DragAfterBranchAsync(string[] row, string[] target) =>
        await DragAsync(row, target, TreeMovePosition.After, branch: true);

    /// <summary>Opens the rows above the one at this path and moves it up past its neighbor, choosing Move up from its
    /// move handle's menu as a user would. Throws when the row has no handle, or the menu doesn't offer the move or
    /// has it turned off.</summary>
    public Task MoveUpAsync(params string[] path) => MoveFromMenuAsync(path, "up");

    /// <summary>Opens the rows above the one at this path and moves it down past its neighbor, from its move handle's
    /// menu, as <see cref="MoveUpAsync"/> does.</summary>
    public Task MoveDownAsync(params string[] path) => MoveFromMenuAsync(path, "down");

    /// <summary>Opens the rows above the one at this path and moves it into the row above it, from its move handle's
    /// menu, as <see cref="MoveUpAsync"/> does.</summary>
    public Task MoveInAsync(params string[] path) => MoveFromMenuAsync(path, "in");

    /// <summary>Opens the rows above the one at this path and moves it out of its parent, from its move handle's
    /// menu, as <see cref="MoveUpAsync"/> does.</summary>
    public Task MoveOutAsync(params string[] path) => MoveFromMenuAsync(path, "out");

    /// <summary>Opens the rows above the one at <paramref name="row"/> and renames it as a user would: F2 on the row,
    /// then <paramref name="text"/> typed into its box and Enter, which raises the tree's <c>OnRename</c>. When the app
    /// refuses the name, the box stays open with its message. Throws when the row can't be renamed.</summary>
    public async Task RenameAsync(string[] row, string text)
    {
        await ExpandAsync(row[..^1]);
        var element = Item(row);
        if (!element.HasAttribute("data-renamable") || _scripts is null)
        {
            throw new InvalidOperationException($"The row at {string.Join(" > ", row)} can't be renamed: the tree "
                + "needs an OnRename and mustn't be disabled, and the row must be enabled, have a value and be allowed "
                + "by ItemRenamable.");
        }

        var key = element.GetAttribute("data-key")!;
        var tree = _scripts.Tree(_find().GetAttribute("aria-label"));
        await _scripts.InvokeAsync(() => tree.OnKey(key, "F2", false, false));
        var box = Item(row).QuerySelector("[data-part=rename]")!;
        await box.TriggerEventAsync("oninput", new ChangeEventArgs { Value = text });
        await Item(row).QuerySelector("[data-part=rename]")!.TriggerEventAsync("onkeydown",
            new KeyboardEventArgs { Key = "Enter" });
    }

    /// <summary>Opens the rows above the one at <paramref name="row"/> and moves it to the end of the list labeled
    /// <paramref name="list"/> in the tree's <c>MoveGroup</c>, such as a sortable list, a data grid, a Kanban column or
    /// another tree, through its move handle's menu as a user would. Throws when the row has no handle or no other
    /// list in the group has that label.</summary>
    public async Task MoveToListAsync(string[] row, string list)
    {
        await ExpandAsync(row[..^1]);
        await TbMenuDriver.DrawnAsync(() => HandleMenu.Trigger(HandleOf(row)));
        var menu = HandleOf(row);
        var choice = menu.QuerySelectorAll("[role=menuitem][data-list]")
            .FirstOrDefault(choice => Choices.Collapse(choice.GetAttribute("data-list")) == list)
            ?? throw new InvalidOperationException($"The row at {string.Join(" > ", row)} can't move to \"{list}\": no "
                + "other list in the tree's group has that label.");
        await TbMenuDriver.ClickAsync(HandleMenu.Trigger(menu), choice);
    }

    /// <summary>Opens the rows above the one at <paramref name="row"/> and drags it into the list labeled
    /// <paramref name="list"/> in the tree's <c>MoveGroup</c>, such as a sortable list, a data grid, a Kanban column or
    /// another tree, onto the first half of the item <paramref name="before"/> (in a grid, the row with a cell that
    /// reads it; in a tree, the row that shows it) to land just before it, or onto the last half of that list's last
    /// item (onto the list itself when it's empty) when <paramref name="before"/> is null, reporting the drag and the
    /// drop as the tree's script would. Only the row dragged moves, even when other rows are selected. Throws when
    /// the row can't be dragged, when the other list can't take items, when no other list in the group has that label,
    /// or when the item <paramref name="before"/> isn't there.</summary>
    public async Task DragToListAsync(string[] row, string list, string? before = null)
    {
        await ExpandAsync(row[..^1]);
        var source = Item(row);
        if (!source.HasAttribute("data-draggable") || _scripts is null || _findAll is null)
        {
            throw new InvalidOperationException($"The row at {string.Join(" > ", row)} can't be dragged: the tree "
                + "needs an OnMove and mustn't be disabled, and the row must be enabled, have a value and be allowed "
                + "by ItemMovable.");
        }

        await GroupLists.DragAsync(_scripts, _findAll, _find(), source, string.Join(" > ", row), list, before);
    }

    private IElement HandleOf(string[] path) =>
        Item(path).Children.FirstOrDefault(child => child.ClassList.Contains("tb-tree__handle"))
            ?.QuerySelector("[data-part=handle]") ?? throw new InvalidOperationException(
                $"The row at {string.Join(" > ", path)} has no move handle: the tree needs an OnMove and "
                + "ShowMoveHandles and mustn't be disabled, and the row must be enabled, have a value and be allowed by "
                + "ItemMovable.");

    // The menu's items are found by their data-move, whatever the app's labels call them. The menu opens first, as it
    // does for a user, so the moves CanMove refuses turn off. Without a script to close it after an earlier choice, it
    // closes before it opens again.
    private async Task MoveFromMenuAsync(string[] path, string step)
    {
        await ExpandAsync(path[..^1]);
        if (_scripts is not null)
        {
            await TbMenuDriver.ToggleAsync(_scripts, () => HandleMenu.Trigger(HandleOf(path)), false);
            await TbMenuDriver.ToggleAsync(_scripts, () => HandleMenu.Trigger(HandleOf(path)), true);
        }

        var menu = HandleOf(path);
        var choice = menu.QuerySelectorAll("[role=menuitem]").FirstOrDefault(item => item.GetAttribute("data-move")
            == step) ?? throw new InvalidOperationException(
                $"The move handle of {string.Join(" > ", path)} doesn't offer that move, which the tree's MovePositions "
                + "doesn't allow.");
        await TbMenuDriver.ClickAsync(HandleMenu.Trigger(menu), choice);
    }

    // Follows the tree's script: a selected row brings the other selected rows that can move, where a drop on a row's
    // top edge, middle or bottom edge goes depends on the places that row allows, a drop below an open row goes above
    // its first child (or into the row when Before isn't allowed), and a drop on a moving row does nothing. The tree
    // then checks it with CanMove.
    private async Task DragAsync(string[] row, string[] target, TreeMovePosition gesture, bool branch = false)
    {
        var source = Item(row);
        if (!source.HasAttribute("data-draggable"))
        {
            throw new InvalidOperationException($"The row at {string.Join(" > ", row)} can't be dragged: the tree "
                + "needs an OnMove and mustn't be disabled, and the row must be enabled, have a value and be allowed "
                + "by ItemMovable.");
        }

        var rows = OwnRows();
        List<IElement> moved = Selected(source)
            ? [.. rows.Where(other => Selected(other) && other.HasAttribute("data-draggable"))] : [source];
        var onto = Item(target);
        // A drag after a branch ends over its last row, and a drop over a moving row drops nothing.
        if (moved.Contains(onto) || branch && moved.Contains(TreeDrops.BranchEnd(rows, onto)))
        {
            return;
        }

        var places = _find().GetAttribute("data-move-positions");
        if ((branch ? TreeDrops.AfterBranch(rows, onto, places) : TreeDrops.Place(rows, onto, gesture, places)) is
            { } drop && !moved.Contains(drop.Row))
        {
            await _find().TriggerEventAsync("ontbtreedrop", new TreeDropEventArgs
            {
                Rows = [.. moved.Select(other => other.GetAttribute("data-key")!)],
                Target = drop.Row.GetAttribute("data-key")!,
                Position = drop.Position,
            });
        }

        static bool Selected(IElement other) => other.GetAttribute("aria-selected") == "true";
    }

    private static int Level(IElement row) => int.Parse(row.GetAttribute("aria-level")!, CultureInfo.InvariantCulture);

    // This tree's rows, or in a branch the rows after its row that sit deeper than it.
    private List<IElement> Shown()
    {
        var rows = OwnRows();
        if (_branch.Length == 0)
        {
            return rows;
        }

        var branch = At(_branch);
        return [.. rows.SkipWhile(row => row != branch).Skip(1).TakeWhile(row => Level(row) > Level(branch))];
    }

    // Leaves out the rows of a tree nested inside one of this tree's rows.
    private List<IElement> OwnRows()
    {
        var tree = _find();
        return [.. tree.QuerySelectorAll("[role=treeitem][data-key]").Where(row => row.Closest("[role=tree]") == tree)];
    }
}

/// <summary>A <c>TbDataGrid</c>, found by its table's accessible name. The row helpers take a
/// <see cref="GridRowMatch"/>: a plain string finds the row with a cell whose text is exactly that, and a match can
/// also name a column or a key. Columns are found by their header's title.</summary>
public sealed class TbGridDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbGridDriver(Func<string, IReadOnlyList<IElement>> findAll, Func<IElement> find, ScriptCalls scripts) =>
        (_findAll, _find, _scripts) = (findAll, find, scripts);

    /// <summary>The grid, around its toolbar, table and pager.</summary>
    public IElement Element => _find().Closest("[data-part=grid]")!;

    /// <summary>The rows the grid shows on its current page, each as its data cells' texts, in the order of
    /// <see cref="Columns"/>. Leaves out a row being added until it's saved; that row is in <see cref="NewRow"/>.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<string>> Rows => Texts(OwnRows);

    /// <summary>How many rows the grid shows on its current page, leaving out a row being added.</summary>
    public int RowCount => _find().QuerySelectorAll(OwnRows).Length;

    /// <summary>The rows the grid's <c>PinnedTopItems</c> pin above its other rows, each as its data cells' texts, in
    /// the order of <see cref="Columns"/>. <see cref="Rows"/> leaves them out.</summary>
    public IReadOnlyList<IReadOnlyList<string>> PinnedTopRows => Texts(":scope > thead > tr[data-part=pinned-row]");

    /// <summary>The rows the grid's <c>PinnedBottomItems</c> pin below its other rows, each as its data cells' texts,
    /// in the order of <see cref="Columns"/>. <see cref="Rows"/> leaves them out.</summary>
    public IReadOnlyList<IReadOnlyList<string>> PinnedBottomRows => Texts(":scope > tfoot > tr[data-part=pinned-row]");
    /// <summary>Waits until the grid shows these rows, each as its data cells' texts, as <see cref="Rows"/> reads them,
    /// such as once a search or a load has finished. Throws once bUnit's wait times out, naming the rows last read.
    /// </summary>
    public Task ExpectRowsAsync(params string[][] rows) => Retry.UntilAsync(_scripts, () => Rows,
        shown => shown.Count == rows.Length && shown.Zip(rows).All(pair => pair.First.SequenceEqual(pair.Second)),
        "the rows", Retry.Rows(rows), Retry.Rows);

    /// <summary>Waits until the grid shows this many rows, as <see cref="RowCount"/> reads them. Throws once bUnit's
    /// wait times out, naming the count last read.</summary>
    public Task ExpectRowCountAsync(int count) => Retry.UntilAsync(_scripts, () => RowCount, shown => shown == count,
        "the row count", $"{count}", shown => $"{shown}");

    /// <summary>The selected rows the grid shows on its current page, each as its data cells' texts, in the order of
    /// <see cref="Columns"/>.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Selected => Texts($"{OwnRows}[data-selected]");

    /// <summary>Whether the grid is loading rows, as it marks with <c>aria-busy</c>.</summary>
    public bool IsBusy => _find().GetAttribute("aria-busy") == "true";

    /// <summary>Waits until the grid has loaded its rows, such as from a <c>DataProvider</c> that answers later.
    /// </summary>
    public async Task WaitForRowsAsync()
    {
        // Read once first, so a grid that isn't there fails with its own message rather than inside bUnit's wait.
        if (IsBusy)
        {
            await _scripts.WaitForAsync(() => !IsBusy);
        }
    }

    // A grid nested in a detail row has rows of its own, which aren't this grid's, and the row being added isn't one
    // of its items yet.
    private const string OwnRows = ":scope > tbody > tr[data-part=row]:not([data-new])";

    // A merged cell reads in each row it spans, so the rows read as they would unmerged.
    private IReadOnlyList<IReadOnlyList<string>> Texts(string rows)
    {
        var keys = _find().QuerySelectorAll(":scope > thead > tr > th[data-column]")
            .Select(header => header.GetAttribute("data-column")!).ToList();
        return [.. _find().QuerySelectorAll(rows).Select(row => (IReadOnlyList<string>)[.. keys
            .Select(key => CellIn(row, key)).OfType<IElement>().Select(cell => cell.TextContent.Trim())])];
    }

    // A row's cell in a column, or, in a row a merged cell covers, the merged cell from the row above where it starts.
    private static IElement? CellIn(IElement row, string key)
    {
        for (var (above, gap) = (row, 0); above is not null; gap++)
        {
            if (above.Children.FirstOrDefault(cell => cell.LocalName == "td"
                && cell.GetAttribute("data-column") == key) is { } cell)
            {
                return gap == 0 || int.TryParse(cell.GetAttribute("rowspan"), out var span) && span > gap ? cell : null;
            }

            above = above.PreviousElementSibling is { } previous && previous.GetAttribute("data-part") == "row"
                ? previous : null;
        }

        return null;
    }

    /// <summary>The row with a cell whose text is exactly this.</summary>
    public IElement Row(string cell) => RowOf(cell);

    /// <summary>The row whose cell under the column with this title has exactly this text, such as
    /// <c>Row("City", "Oslo")</c> for one of two rows that share a value in another column.</summary>
    public IElement Row(string column, string text) => RowOf(GridRowMatch.Cell(column, text));

    /// <summary>The row whose <c>data-key</c> is this, the text of its <c>KeySelector</c> key, such as
    /// <c>"1042"</c>.</summary>
    public IElement RowByKey(string key) => RowOf(GridRowMatch.Key(key));

    // The one row the match finds among the grid's own rows, not those of a grid in a row's details.
    private IElement RowOf(GridRowMatch row)
    {
        var rows = Matching(row);
        return rows.Count == 1 ? rows[0]
            : throw new InvalidOperationException(rows.Count == 0 ? $"No row has {row}."
                : $"{rows.Count} rows have {row}; match it by a column's cell or by its key.");
    }

    private List<IElement> Matching(GridRowMatch row)
    {
        var id = row.Column is { } column ? Header(column).GetAttribute("data-column") : null;
        return [.. _find().QuerySelectorAll(":scope > tbody > tr[data-part=row]").Where(found => row.KeyText is { } key
            ? found.GetAttribute("data-key") == key
            : found.Children.Any(cell => (id is null || cell.GetAttribute("data-column") == id)
                && cell.TextContent.Trim() == row.Text))];
    }

    // bUnit draws only some rows of a virtualized grid, so the walk asks its Virtualize for the rows from the top and
    // then from each place down, as the grid's script does while the rows scroll, until a row the match finds is drawn.
    // A grid that doesn't count its rows isn't walked.
    private async Task ShowRowAsync(GridRowMatch row)
    {
        var table = _find();
        if (!int.TryParse(table.GetAttribute("aria-rowcount"), out var count) || count < 0 || Matching(row).Count > 0)
        {
            return;
        }

        // A virtualized grid's rows being added sit in a body of their own above the rows it walks.
        var above = table.QuerySelectorAll(
            ":scope > thead > tr[aria-rowindex], :scope > tbody[data-part=new-rows] > tr[aria-rowindex]").Length;
        var end = count - table.QuerySelectorAll(":scope > tfoot > tr[aria-rowindex]").Length - above;
        // Each row not drawn adds its height to the spacer above or below the rows drawn.
        var drawn = table.QuerySelectorAll(Walked + "[aria-rowindex]").Length;
        var spacers = table.QuerySelectorAll(Walked + ":not([aria-rowindex]):not([data-part])")
            .Select(spacer => System.Text.RegularExpressions.Regex.Match(spacer.GetAttribute("style") ?? "",
                @"height:\s*([\d.]+)px")).Where(height => height.Success)
            .Sum(height => float.Parse(height.Groups[1].Value, CultureInfo.InvariantCulture));
        if (end <= drawn || spacers <= 0)
        {
            return;
        }

        var height = spacers / (end - drawn);
        foreach (var scroll in _scripts.VirtualizeScrolls())
        {
            await ShowFromAsync(scroll, 0);
            for (var place = LastDrawn(); place < end; place = LastDrawn())
            {
                if (Matching(row).Count > 0)
                {
                    return;
                }

                // The Virtualize also draws the three rows above the first one in view.
                await ShowFromAsync(scroll, (place + 3) * height);
                // Another grid's Virtualize leaves this grid's rows where they were, so that Virtualize is scrolled
                // back to its top.
                if (LastDrawn() <= place)
                {
                    await scroll(0);
                    break;
                }
            }

            if (Matching(row).Count > 0)
            {
                return;
            }
        }

        int LastDrawn() => _find().QuerySelectorAll(Walked + "[aria-rowindex]")
            .Select(line => int.Parse(line.GetAttribute("aria-rowindex")!, CultureInfo.InvariantCulture))
            .DefaultIfEmpty(above).Max() - above;
    }

    private const string Walked = ":scope > tbody:not([data-part=new-rows]) > tr";

    private async Task ShowFromAsync(Func<float, Task> scroll, float spacerSize)
    {
        await scroll(spacerSize);
        if (_find().QuerySelector(":scope > tbody > tr[data-part=placeholder]") is not null)
        {
            await _scripts.WaitForAsync(
                () => _find().QuerySelector(":scope > tbody > tr[data-part=placeholder]") is null);
        }
    }

    /// <summary>The cell under the column with this title in the row <paramref name="row"/> matches. In a row a merged
    /// cell covers, that's the merged cell.</summary>
    public IElement Cell(GridRowMatch row, string column) =>
        CellIn(RowOf(row), Header(column).GetAttribute("data-column")!)
        ?? throw new InvalidOperationException($"The row with {row} has no cell under \"{column}\".");

    /// <summary>Presses the Delete button of the row <paramref name="row"/> matches, as a user does, and returns once
    /// the grid has run <c>OnRowDelete</c> or, in a grid that edits in batches, once it has marked the row deleted,
    /// restored a row already marked, or removed a row added and not yet saved. Throws when the grid offers no Delete
    /// button, which takes an <c>OnRowDelete</c> or, in a grid that edits in batches, <c>Deletable</c> and an
    /// <c>OnBatchSave</c>.</summary>
    public async Task DeleteRowAsync(GridRowMatch row)
    {
        await ShowRowAsync(row);
        await (RowOf(row).QuerySelector(":scope > td > [data-part=delete]")
            ?? throw new InvalidOperationException("The grid offers no Delete button; give it an OnRowDelete or, in a "
                + "batch grid, Deletable and an OnBatchSave.")).ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Types this text into the search field of a grid with <c>ShowSearch</c> and commits it, as pressing
    /// Enter does, so it applies without waiting for typing to pause. An empty text clears the search. Throws when the
    /// grid has no search field.</summary>
    public async Task SearchAsync(string text)
    {
        var input = _find().Closest("[data-part=grid]")?.QuerySelector(":scope > [data-part=toolbar] "
            + "[data-part=search] input") ?? throw new InvalidOperationException(
            "The grid has no search field; set ShowSearch to add one.");
        // Send the text as an input and then as a change, the way typing and then pressing Enter would.
        await input.InputAsync(new ChangeEventArgs { Value = text });
        await input.ChangeAsync(new ChangeEventArgs { Value = text });
    }

    /// <summary>Presses the Add row button of a grid with a <c>NewItem</c>, whose <c>EditMode</c> is <c>Row</c> or
    /// <c>Form</c> and that has an <c>OnRowAdd</c>, or is <c>Batch</c> and has an <c>OnBatchSave</c>, and returns once
    /// the new row is open, in <see cref="NewRow"/>, or in a grid whose <c>EditMode</c> is <c>Form</c>, in the form's
    /// dialog. Throws when the grid offers no Add row button.</summary>
    public async Task AddRowAsync() => await (_find().Closest("[data-part=grid]")
        ?.QuerySelector(":scope > [data-part=toolbar] [data-part=add-row]")
        ?? throw new InvalidOperationException("The grid offers no Add row button; give it a NewItem, an editable "
            + "column, and either an EditMode of Row or Form with an OnRowAdd, or an EditMode of Batch with an "
            + "OnBatchSave."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>The row the user is adding, at the top of the rows, with a field for each editable cell and the row's
    /// Save and Cancel buttons; in a grid that edits in batches, the newest row added. A grid whose <c>EditMode</c> is
    /// <c>Form</c> opens its new row in the form's dialog instead. Throws when no row is being added.</summary>
    public IElement NewRow => _find().QuerySelector(":scope > tbody > tr[data-new]")
        ?? throw new InvalidOperationException("The grid isn't adding a row in its rows; call AddRowAsync first. "
            + "A grid that edits in a form opens its new row in the form's dialog.");

    /// <summary>Pastes this text at the cell under <paramref name="column"/> in the row <paramref name="row"/>
    /// matches, as Ctrl+V does. Tabs separate the cells and line breaks the rows, as a
    /// spreadsheet copies them. With a range of cells selected, the paste starts at the range's first cell, and one
    /// value fills the range. A grid whose <c>EditMode</c> is <c>Cell</c> takes a single value into that cell and
    /// saves it through <c>OnCellEdit</c> as a typed value. Throws when the grid doesn't take pasted cells; only a grid that
    /// edits in batches or a cell at a time does.</summary>
    public async Task PasteAsync(GridRowMatch row, string column, string text)
    {
        var table = _find();
        if (!table.HasAttribute("data-paste"))
        {
            throw new InvalidOperationException("The grid doesn't take pasted cells; set its EditMode to Batch or "
                + "Cell and give it an editable column.");
        }

        await ShowRowAsync(row);
        var cell = Cell(row, column);
        await _find().TriggerEventAsync("ontbcellspaste", new CellsPasteEventArgs
        {
            Row = cell.ParentElement!.GetAttribute("data-key"),
            Column = cell.GetAttribute("data-column"),
            Text = text,
        });
    }

    /// <summary>Selects the cells from the one under <paramref name="fromColumn"/> in the row <paramref name="fromRow"/>
    /// to the one under <paramref name="toColumn"/> in the row <paramref name="toRow"/>, as a drag across them does.
    /// Throws when the grid's <c>CellSelection</c> is off.</summary>
    public async Task SelectCellsAsync(GridRowMatch fromRow, string fromColumn, GridRowMatch toRow, string toColumn)
    {
        var table = _find();
        if (!table.HasAttribute("data-cell-selection"))
        {
            throw new InvalidOperationException("The grid doesn't select cells; set its CellSelection.");
        }

        // Walking to the second row can leave the first one undrawn, so the first cell's place is read before walking
        // on.
        await ShowRowAsync(fromRow);
        var from = Cell(fromRow, fromColumn);
        var (fromKey, fromId) = (from.ParentElement!.GetAttribute("data-key"), from.GetAttribute("data-column"));
        await ShowRowAsync(toRow);
        var to = Cell(toRow, toColumn);
        await _find().TriggerEventAsync("ontbcellrange", new CellRangeEventArgs
        {
            FromRow = fromKey,
            FromColumn = fromId,
            ToRow = to.ParentElement!.GetAttribute("data-key"),
            ToColumn = to.GetAttribute("data-column"),
        });
    }

    /// <summary>The text of the selected range's cells, row by row, as Ctrl+C copies them; empty without a range.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<string>> SelectedCells =>
        _find().Closest("[data-part=grid]")?.QuerySelector(":scope > [data-part=copy]") is { } copy
            ? [.. copy.QuerySelectorAll("tr").Select(row => (IReadOnlyList<string>)
                [.. row.QuerySelectorAll("td").Select(cell => cell.TextContent)])]
            : [];

    /// <summary>Undoes the last typed edit, paste or fill down of a grid whose <c>EditMode</c> is <c>Batch</c>, as
    /// Ctrl+Z does. Does nothing when there is nothing to undo. Throws when the grid doesn't edit in batches, or when a
    /// cell's edit is open, since the keys then go to its field; save or cancel the edit first.</summary>
    public async Task UndoAsync() => await BatchTable().TriggerEventAsync("ontbcellsundo", EventArgs.Empty);

    /// <summary>Redoes the last change <see cref="UndoAsync"/> or Ctrl+Z undid, as Ctrl+Y does. Does nothing when there
    /// is nothing to redo. Throws when the grid doesn't edit in batches, or when a cell's edit is open.</summary>
    public async Task RedoAsync() => await BatchTable().TriggerEventAsync("ontbcellsredo", EventArgs.Empty);

    /// <summary>Fills the selected range of cells down from its first row, as Ctrl+D does, in a grid whose
    /// <c>EditMode</c> is <c>Batch</c>. Select the range first with <see cref="SelectCellsAsync"/>. Throws when the
    /// grid doesn't edit in batches, no range is selected, or a cell's edit is open.</summary>
    public async Task FillDownAsync()
    {
        var table = BatchTable();
        if (!table.HasAttribute("data-cell-range"))
        {
            throw new InvalidOperationException("The grid has no range of cells selected; select one with "
                + "SelectCellsAsync first.");
        }

        await table.TriggerEventAsync("ontbcellsfill", EventArgs.Empty);
    }

    private IElement BatchTable()
    {
        var table = _find();
        if (!table.HasAttribute("data-batch"))
        {
            throw new InvalidOperationException("The grid doesn't edit in batches; set its EditMode to Batch.");
        }

        return table.QuerySelector(":scope > tbody > tr > td > [data-part=editor]") is null ? table
            : throw new InvalidOperationException("A cell's edit is open, and the keys would go to its field; save "
                + "or cancel the edit first.");
    }

    /// <summary>Sorts the rows by this column alone, ascending or descending, clicking its header until it shows that
    /// order.</summary>
    public async Task SortAsync(string column, bool descending = false)
    {
        var wanted = descending ? "descending" : "ascending";
        // A plain click sorts by the column alone; after that it reverses the order, then stops sorting by the column.
        for (var clicks = 0; clicks < 4; clicks++)
        {
            var header = Header(column);
            if (header.GetAttribute("aria-sort") == wanted && _find().QuerySelector("[data-part=sort-order]") is null)
            {
                return;
            }

            await (header.QuerySelector("[data-part=sort]") ?? throw new InvalidOperationException(
                $"The \"{column}\" column can't be sorted; make it Sortable.")).ClickAsync(new MouseEventArgs());
        }

        throw new InvalidOperationException($"The \"{column}\" column didn't sort {wanted}.");
    }

    /// <summary>The page the grid shows, counting from 1; 1 when its pager shows no page buttons, or it has no pager.
    /// </summary>
    public int Page => Element.QuerySelector(":scope > [data-part=pager] nav") is { } pages
        ? int.Parse(pages.GetAttribute("data-page")!, CultureInfo.InvariantCulture) : 1;

    /// <summary>The pager's summary of the rows shown, such as "1–10 of 42", or null when the grid has no pager.
    /// </summary>
    public string? RangeText =>
        Element.QuerySelector(":scope > [data-part=pager] > [data-part=summary]")?.TextContent.Trim();

    /// <summary>Goes to this page with the grid's pager, as <see cref="TbPaginationDriver.GoToPageAsync"/> does.
    /// </summary>
    public async Task GoToPageAsync(int number)
    {
        var pager = new TbPaginationDriver(() =>
            _find().Closest("[data-part=grid]")?.QuerySelector(":scope > [data-part=pager] nav")
            ?? throw new InvalidOperationException(
                "The grid shows no page buttons; it needs a PageSize and more than one page of rows."));
        await pager.GoToPageAsync(number);
    }

    /// <summary>Clicks the row this matches, as the browser reports a click on a plain cell away from the row's
    /// controls: the grid raises <c>OnRowClick</c> and, with <c>RowClickSelects</c>, selects it.</summary>
    public async Task ClickRowAsync(GridRowMatch row)
    {
        await ShowRowAsync(row);
        await RowOf(row).TriggerEventAsync("ontbrowclick", new RowClickEventArgs());
    }

    /// <summary>Clicks the Save changes button of a grid whose <c>EditMode</c> is <c>Batch</c>. Throws when the grid
    /// holds no changes or doesn't edit in batches; an edit still open doesn't count as a change until it ends.
    /// </summary>
    public async Task SaveChangesAsync() =>
        await BatchButton("save-changes").ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Clicks the Discard changes button of a grid whose <c>EditMode</c> is <c>Batch</c>. Throws when the grid
    /// holds no changes or doesn't edit in batches; an edit still open doesn't count as a change until it ends.
    /// </summary>
    public async Task DiscardChangesAsync() =>
        await BatchButton("discard-changes").ClickAsync(new MouseEventArgs { Detail = 1 });

    private IElement BatchButton(string part)
    {
        var button = _find().Closest("[data-part=grid]")?.QuerySelector($":scope > [data-part=batch-bar] [data-part={part}]")
            ?? throw new InvalidOperationException("The grid has no batch bar; set its EditMode to Batch.");
        return button.GetAttribute("aria-disabled") == "true"
            ? throw new InvalidOperationException("The grid holds no changes.") : button;
    }

    /// <summary>Opens the cell under <paramref name="column"/> in the row <paramref name="row"/> matches, as a
    /// double-click does, unless it's open already; runs <paramref name="fill"/> with the
    /// helpers scoped to the cell's field, which is named for its column, such as
    /// <c>cell =&gt; cell.NumberField("Length (km)").EnterAsync("12")</c>; then presses Enter in the field and returns
    /// once the grid has saved the edit, through <c>OnCellEdit</c> or, in a row or form edit, <c>OnRowEdit</c>, or
    /// shown why it can't. A grid that edits in batches keeps the edit as a change. Throws when the cell isn't
    /// editable.</summary>
    public async Task EditCellAsync(GridRowMatch row, string column, Func<TrailblazorMarkup, Task> fill) =>
        await EndCellEditAsync(row, column, fill, "Enter");

    /// <summary>Opens the cell under <paramref name="column"/> in the row <paramref name="row"/> matches, as
    /// <see cref="EditCellAsync"/> does, and runs <paramref name="fill"/>, but then presses
    /// Escape, so the edit closes and the cell keeps its value. In a row or form edit, Escape cancels the whole row's
    /// edit. Throws when the cell isn't editable.</summary>
    public async Task CancelCellEditAsync(GridRowMatch row, string column, Func<TrailblazorMarkup, Task> fill) =>
        await EndCellEditAsync(row, column, fill, "Escape");

    private async Task EndCellEditAsync(GridRowMatch row, string column, Func<TrailblazorMarkup, Task> fill, string key)
    {
        await ShowRowAsync(row);
        var cell = Cell(row, column);
        if (!cell.HasAttribute("data-editable"))
        {
            throw new InvalidOperationException(
                $"The \"{column}\" cell of the row with {row} can't be edited; make the column Editable.");
        }

        var (rowKey, id) = (cell.ParentElement!.GetAttribute("data-key")!, cell.GetAttribute("data-column")!);
        if (Editor(rowKey, id) is null)
        {
            await cell.DoubleClickAsync(new MouseEventArgs { Detail = 2 });
        }

        var editor = Editor(rowKey, id) ?? throw new InvalidOperationException(
            $"The \"{column}\" cell of the row with {row} didn't open for editing.");
        await fill(new TrailblazorMarkup(selector => (Editor(rowKey, id) ?? editor).QuerySelectorAll(selector).ToList(),
            _scripts));
        // A choice from a select saves a cell's edit as it's made, which leaves nothing to press the key in.
        if (Editor(rowKey, id) is { } open)
        {
            await open.TriggerEventAsync("ontbeditkey", new GridEditKeyEventArgs { Key = key });
        }
    }

    // A cell's field is in its cell, or in a grid that edits in a form, in the form.
    private IElement? Editor(string rowKey, string column) =>
        KeyedRow(rowKey)?.QuerySelector($":scope > td[data-column=\"{column}\"] > [data-part=editor]")
        ?? _find().Closest("[data-part=grid]")?.QuerySelector(
            $"[data-part=form] > [data-column=\"{column}\"] > [data-part=editor]");

    private IElement? KeyedRow(string key) => _find().QuerySelectorAll(":scope > tbody > tr[data-part=row]")
        .FirstOrDefault(row => row.GetAttribute("data-key") == key);

    /// <summary>In a grid whose <c>EditMode</c> is <c>Row</c> or <c>Form</c>, opens the row <paramref name="row"/>
    /// matches for editing, as a double-click on its first editable cell does, unless it's open already. The edit it
    /// returns finds the row's fields, named for their columns, with <c>Tb()</c>, and saves or
    /// cancels the row. Throws when the row has no editable cell, or the grid edits cells one at a time; edit those
    /// with <see cref="EditCellAsync"/>.</summary>
    public async Task<TbGridRowEditDriver> EditRowAsync(GridRowMatch row)
    {
        await ShowRowAsync(row);
        var rowKey = RowOf(row).GetAttribute("data-key")!;
        var cell = KeyedRow(rowKey)!.QuerySelector(":scope > td[data-editable]")
            ?? throw new InvalidOperationException($"The row with {row} has no editable cell; make a column Editable.");
        if (RowEdit(rowKey) is null && Form() is null)
        {
            await cell.DoubleClickAsync(new MouseEventArgs { Detail = 2 });
        }

        if (RowEdit(rowKey) is not null)
        {
            return new(() => KeyedRow(rowKey), () => RowEdit(rowKey)?.QuerySelector(":scope > [data-part=row-save]"),
                () => RowEdit(rowKey)?.QuerySelector(":scope > [data-part=row-cancel]"), _scripts);
        }

        if (Form() is not null)
        {
            return new(Form, () => _find().Closest("[data-part=grid]")?.QuerySelector("[data-part=form-save]"),
                () => _find().Closest("[data-part=grid]")?.QuerySelector("[data-part=form-cancel]"), _scripts);
        }

        var id = cell.GetAttribute("data-column")!;
        await (Editor(rowKey, id)?.TriggerEventAsync("ontbeditkey", new GridEditKeyEventArgs { Key = "Escape" })
            ?? Task.CompletedTask);
        throw new InvalidOperationException("The grid edits one cell at a time; edit it with EditCellAsync, or set "
            + "its EditMode to Row or Form.");
    }

    private IElement? RowEdit(string rowKey) =>
        KeyedRow(rowKey)?.QuerySelector(":scope > td > [data-part=row-actions]");

    private IElement? Form() => _find().Closest("[data-part=grid]")?.QuerySelector("[data-part=form]");

    /// <summary>Opens the tree grid row this matches, with its button, so its child rows
    /// show. A row already open stays open.</summary>
    public async Task ExpandAsync(GridRowMatch row) => await SetExpandedAsync(row, true);

    /// <summary>Closes the tree grid row this matches, with its button, so its child rows
    /// hide. A row already closed stays closed.</summary>
    public async Task CollapseAsync(GridRowMatch row) => await SetExpandedAsync(row, false);

    /// <summary>Opens the group headed by the last of these names, such as <c>"Region: North ridge"</c>, with its
    /// button, so its rows show, and returns once a <c>DataProvider</c> that groups the rows has given them. Name the
    /// groups it sits in first, outermost first, when its heading shows under more than one. A group already open
    /// stays open.</summary>
    public async Task ExpandGroupAsync(params string[] path) => await SetGroupOpenAsync(path, true);

    /// <summary>Closes the group headed by the last of these names, such as <c>"Region: North ridge"</c>, with its
    /// button, so its rows hide. Name the groups it sits in first, outermost first, when its heading shows under more
    /// than one. A group already closed stays closed.</summary>
    public async Task CollapseGroupAsync(params string[] path) => await SetGroupOpenAsync(path, false);

    // A heading is found by its name and those of the headings above it, level by level.
    private Task SetGroupOpenAsync(string[] path, bool open)
    {
        List<IElement> toggles = [];
        List<string> above = [];
        foreach (var row in _find().QuerySelectorAll(":scope > tbody > tr[data-part=group]"))
        {
            var level = int.Parse(row.GetAttribute("data-level")!, CultureInfo.InvariantCulture);
            above.RemoveRange(Math.Min(level - 1, above.Count), above.Count - Math.Min(level - 1, above.Count));
            var toggle = row.QuerySelector("[data-part=group-toggle]")!;
            above.Add(toggle.QuerySelector(":scope > span:not([aria-hidden])") is { } name ? Choices.NameOf(name) : "");
            if (above.Count >= path.Length && above.Skip(above.Count - path.Length).SequenceEqual(path))
            {
                toggles.Add(toggle);
            }
        }

        var named = string.Join(" > ", path);
        var found = toggles.Count == 1 ? toggles[0] : throw new InvalidOperationException(toggles.Count == 0
            ? $"No group is headed \"{named}\"."
            : $"{toggles.Count} groups are headed \"{named}\"; name the groups it sits in first.");
        return found.GetAttribute("aria-expanded") == (open ? "true" : "false") ? Task.CompletedTask
            : found.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private async Task SetExpandedAsync(GridRowMatch row, bool expanded)
    {
        await ShowRowAsync(row);
        var found = RowOf(row);
        var toggle = found.QuerySelector("[data-part=tree-toggle]") ?? throw new InvalidOperationException(
            $"The row with {row} has no child rows to show; a tree grid's row needs children from its "
            + "ChildrenSelector or LoadChildren.");
        if (found.GetAttribute("aria-expanded") != (expanded ? "true" : "false"))
        {
            await toggle.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Moves the row <paramref name="row"/> matches to <paramref name="index"/> among all the rows, on every
    /// page, through its handle's menu as a user would: Move to start or Move to end for the first or last place, else
    /// Move up or Move down a place at a time, so <c>CanMove</c> and <c>OnMove</c> see each step, and a step the app
    /// doesn't make ends the move. The row must be on the page shown, and the grid shows the page it lands on. Throws
    /// when the rows can't move, <paramref name="index"/> is past the last row, or the menu has a step turned off, as
    /// it is for a move <c>CanMove</c> refuses; the steps made before it are kept.</summary>
    public async Task MoveRowAsync(GridRowMatch row, int index)
    {
        await ShowRowAsync(row);
        await HandleMenu.MoveAsync(_scripts,
            () => MovableRow(row).Children.First(cell => cell.ClassList.Contains("tb-data-grid__handle"))
                .FirstElementChild!,
            () => int.Parse(MovableRow(row).GetAttribute("data-index")!, CultureInfo.InvariantCulture),
            int.Parse(_find().GetAttribute("data-count") ?? "0", CultureInfo.InvariantCulture), index, row.Name);
    }

    private IElement MovableRow(GridRowMatch match) => RowOf(match) is var row && row.HasAttribute("data-index") ? row
        : throw new InvalidOperationException("The grid's rows can't move: it needs an OnMove and in-memory Items, "
            + "and mustn't be sorted, filtered or grouped. A tree grid's rows move with OnTreeMove and the tree "
            + "helpers, such as DragRowIntoAsync and MoveRowInAsync.");

    /// <summary>Drags the row <paramref name="row"/> matches by its handle onto the top half of the row
    /// <paramref name="target"/> matches, to move it just before that row, reporting the drag and the drop as the
    /// grid's script would. In a tree grid it drops on the row's top edge, which goes before the row or where the
    /// grid's <c>TreeMovePositions</c> and <c>TreeRowMovePositions</c> send that edge. Both rows must be on the page
    /// shown, and the grid needs a name no other grid or sortable list shares, by which the drag reaches its script.
    /// </summary>
    public async Task DragRowBeforeAsync(GridRowMatch row, GridRowMatch target) =>
        await DragRowAsync(row, target, TreeMovePosition.Before);

    /// <summary>Drags the row <paramref name="row"/> matches by its handle onto the bottom half of the row
    /// <paramref name="target"/> matches, to move it just after that row, reporting the drag and the drop as the
    /// grid's script would. In a tree grid it drops on the row's bottom edge, which goes after the row, above the
    /// first child of an open row, or where the grid's <c>TreeMovePositions</c> and <c>TreeRowMovePositions</c> send
    /// that edge. Both rows must be on the page shown.</summary>
    public async Task DragRowAfterAsync(GridRowMatch row, GridRowMatch target) =>
        await DragRowAsync(row, target, TreeMovePosition.After);

    /// <summary>Drags the tree grid row <paramref name="row"/> matches by its handle onto the middle of the row
    /// <paramref name="target"/> matches, to move it into that row, or where the grid's <c>TreeMovePositions</c> and
    /// <c>TreeRowMovePositions</c> send the middle, reporting the drag and the drop as the grid's script would. Both
    /// rows must be showing. Throws for a grid that isn't a tree grid with an <c>OnTreeMove</c>.</summary>
    public async Task DragRowIntoAsync(GridRowMatch row, GridRowMatch target) =>
        await DragRowAsync(row, target, TreeMovePosition.Inside);

    /// <summary>Moves the tree grid row <paramref name="row"/> matches up past its neighbor, choosing Move up from its
    /// handle's menu as a user would. Throws when the rows can't move, or the menu doesn't offer the move or has it
    /// turned off.</summary>
    public Task MoveRowUpAsync(GridRowMatch row) => MoveTreeRowAsync(row, "up");

    /// <summary>Moves the tree grid row <paramref name="row"/> matches down past its neighbor, from its handle's menu,
    /// as <see cref="MoveRowUpAsync"/> does.</summary>
    public Task MoveRowDownAsync(GridRowMatch row) => MoveTreeRowAsync(row, "down");

    /// <summary>Moves the tree grid row <paramref name="row"/> matches into the row above it, from its handle's menu,
    /// as <see cref="MoveRowUpAsync"/> does.</summary>
    public Task MoveRowInAsync(GridRowMatch row) => MoveTreeRowAsync(row, "in");

    /// <summary>Moves the tree grid row <paramref name="row"/> matches out of its parent, from its handle's menu, as
    /// <see cref="MoveRowUpAsync"/> does.</summary>
    public Task MoveRowOutAsync(GridRowMatch row) => MoveTreeRowAsync(row, "out");

    /// <summary>Moves the row <paramref name="row"/> matches to the end of the list labeled <paramref name="list"/> in
    /// the grid's <c>MoveGroup</c>, a sortable list, another grid or a tree view, through the row's handle's menu as a
    /// user would. The row must be on the page shown. Throws when the rows can't move or no other list in the group has
    /// that label.</summary>
    public async Task MoveRowToListAsync(GridRowMatch row, string list)
    {
        await ShowRowAsync(row);
        var trigger = await TbMenuDriver.DrawnAsync(() => HandleMenu.TriggerOf(HandleOf(MovableRow(row)), row.Name));
        var menu = trigger.ParentElement!;
        var choice = menu.QuerySelectorAll("[role=menuitem][data-list]")
            .FirstOrDefault(choice => Choices.Collapse(choice.GetAttribute("data-list")) == list)
            ?? throw new InvalidOperationException($"The row with {row} can't move to \"{list}\": no other list in the "
                + "grid's group has that label.");
        await TbMenuDriver.ClickAsync(trigger, choice);
    }

    /// <summary>Drags the row <paramref name="row"/> matches by its handle into the list labeled
    /// <paramref name="list"/> in the grid's <c>MoveGroup</c>, a sortable list, another grid or a tree view, onto the
    /// first half of the item <paramref name="before"/> (in a grid, the row with a cell that reads it; in a tree view,
    /// onto the top edge of the row with that text) to land just before it, or past that list's last item when
    /// <paramref name="before"/> is null, reporting the drag and the drop as the grid's script would. The row must be
    /// on the page shown. Throws when this grid's rows or the other list can't take part in the move, when no other
    /// list in the group has that label, or when the item <paramref name="before"/> isn't there.</summary>
    public async Task DragRowToListAsync(GridRowMatch row, string list, string? before = null)
    {
        await ShowRowAsync(row);
        var source = MovableRow(row);
        HandleMenu.TriggerOf(HandleOf(source), row.Name);
        await GroupLists.DragAsync(_scripts, _findAll, source.ParentElement!, source, row.Name, list, before);
    }

    // The menu's items are found by their data-move, whatever the app's labels call them. The menu opens first, as it
    // does for a user, so the moves CanTreeMove refuses turn off. Without a script to close it after an earlier choice,
    // it closes before it opens again.
    private async Task MoveTreeRowAsync(GridRowMatch row, string step)
    {
        await ShowRowAsync(row);
        await TbMenuDriver.ToggleAsync(_scripts, FindTrigger, false);
        await TbMenuDriver.ToggleAsync(_scripts, FindTrigger, true);
        var menu = HandleOf(TreeMovableRow(row));
        var trigger = HandleMenu.Trigger(menu);
        var choice = menu.QuerySelectorAll("[role=menuitem]").FirstOrDefault(item => item.GetAttribute("data-move")
            == step) ?? throw new InvalidOperationException($"The handle of the row with {row} doesn't offer that "
                + "move, which the grid's TreeMovePositions doesn't allow.");
        await TbMenuDriver.ClickAsync(trigger, choice);

        IElement FindTrigger() => HandleMenu.TriggerOf(HandleOf(TreeMovableRow(row)), row.Name);
    }

    // The places a tree grid with an OnTreeMove lets its rows move to, or null for any other grid.
    private string? TreePlaces() =>
        _find().QuerySelector(":scope > tbody[data-move-positions]")?.GetAttribute("data-move-positions");

    private IElement TreeMovableRow(GridRowMatch match) =>
        TreePlaces() is not null && RowOf(match) is var row
            && row.QuerySelector(":scope > td > [data-part=handle]") is not null ? row
            : throw new InvalidOperationException("The tree grid's rows can't move: it needs an OnTreeMove and a "
                + "ChildrenSelector, and mustn't be sorted.");

    private static IElement HandleOf(IElement row) =>
        row.Children.First(cell => cell.ClassList.Contains("tb-data-grid__handle")).FirstElementChild!;

    private async Task DragRowAsync(GridRowMatch row, GridRowMatch target, TreeMovePosition gesture)
    {
        await ShowRowAsync(row);
        // A row that doesn't exist throws its own error here, before the walk to the target.
        _ = RowOf(row);
        await ShowRowAsync(target);
        if (Matching(row).Count == 0)
        {
            throw new InvalidOperationException($"The grid can't draw the rows with {row} and {target} together, so "
                + "one can't be dragged onto the other.");
        }

        var name = _find().GetAttribute("aria-label");
        if (gesture == TreeMovePosition.Inside || TreePlaces() is not null)
        {
            var (moving, under) = (TreeMovableRow(row), RowOf(target));
            HandleMenu.TriggerOf(HandleOf(moving), row.Name);
            if (under != moving && TreeDrops.Place([.. _find().QuerySelectorAll(OwnRows)], under, gesture,
                TreePlaces()) is { } drop && drop.Row != moving)
            {
                await Drag.DropInTreeAsync(_scripts, name, moving, drop.Row, drop.Position);
            }

            return;
        }

        var (source, onto) = (MovableRow(row), MovableRow(target));
        HandleMenu.TriggerOf(HandleOf(source), row.Name);
        await Drag.DropAsync(_scripts, name, source, onto, gesture == TreeMovePosition.Before);
    }


    /// <summary>Selects the row this matches, with its checkbox or radio button, unless it is selected already.
    /// </summary>
    public async Task SelectAsync(GridRowMatch row)
    {
        await ShowRowAsync(row);
        var found = RowOf(row);
        var box = found.QuerySelector("[data-part=select] input")
            ?? throw new InvalidOperationException("The grid's rows can't be selected; set its SelectionMode.");
        if (!found.HasAttribute("data-selected"))
        {
            await box.ChangeAsync(new ChangeEventArgs());
        }
    }

    /// <summary>Unselects the row this matches, with its checkbox, if it's selected.</summary>
    public async Task UnselectAsync(GridRowMatch row)
    {
        await ShowRowAsync(row);
        var found = RowOf(row);
        var box = found.QuerySelector("[data-part=select] input[type=checkbox]")
            ?? throw new InvalidOperationException("The grid's rows can't be unselected; set its SelectionMode to "
                + "Multiple.");
        if (found.HasAttribute("data-selected"))
        {
            await box.ChangeAsync(new ChangeEventArgs());
        }
    }

    /// <summary>Checks the header's checkbox, unless it's checked already, as a user does: it selects every row on the
    /// page, or every row that matches when the grid binds <c>AllMatching</c>. Throws when the grid has no such
    /// checkbox, which takes <c>SelectionMode.Multiple</c> and, with a <c>DataProvider</c> and <c>Virtualize</c>,
    /// <c>AllMatching</c>.</summary>
    public async Task SelectAllAsync()
    {
        var box = _find().QuerySelector(":scope > thead [data-part=select-all]")
            ?? throw new InvalidOperationException("The grid has no checkbox that selects every row; set its "
                + "SelectionMode to Multiple, and with a DataProvider and Virtualize, bind AllMatching.");
        if (!box.HasAttribute("checked"))
        {
            await box.ChangeAsync(new ChangeEventArgs { Value = true });
        }
    }

    /// <summary>Filters the column with this title by this text. In the filter row, it types the text and commits it,
    /// as pressing Enter does, so a text filter applies without waiting for typing to pause; in a filter menu, it types
    /// the text as the value and applies the menu. For a text or number filter; choose a row's choice filter with
    /// <c>cut.Tb().Select("Filter Status")</c>, or a list filter's choices with <see cref="FilterChoicesAsync"/>.
    /// </summary>
    public async Task FilterAsync(string column, string text)
    {
        if (Menu(column) is not null)
        {
            await RemoveSecondConditionAsync(column);
            await EnterAsync(ValueInput(column) ?? throw new InvalidOperationException(
                $"The \"{column}\" column's filter takes no typed value."), text);
            await ApplyAsync(column);
            return;
        }

        var input = FilterCell(column).QuerySelector("input")
            ?? throw new InvalidOperationException($"The \"{column}\" column has no filter; make it Filterable.");
        if (input.Matches("input[type=number], input[role=spinbutton]"))
        {
            await new TbNumberFieldDriver(() => input).EnterAsync(text);
            return;
        }

        // Send the text as an input and then as a change, the way typing and then pressing Enter would.
        await input.InputAsync(new ChangeEventArgs { Value = text });
        await input.ChangeAsync(new ChangeEventArgs { Value = text });
    }

    /// <summary>In the filter menu of the column with this title, chooses the condition with this name, such as
    /// "At least", types the text as the value, unless the condition takes none, and applies the menu. A second
    /// condition the menu holds is removed first.</summary>
    public async Task FilterAsync(string column, string condition, string text)
    {
        RequireConditions(column);
        await RemoveSecondConditionAsync(column);
        await SetConditionAsync(column, 0, condition, text);
        await ApplyAsync(column);
    }

    /// <summary>In the filter menu of the column with this title, chooses the range condition with this name, such as
    /// "Between", types the range's start and end, and applies the menu. A second condition the menu holds is removed
    /// first.</summary>
    public async Task FilterAsync(string column, string condition, string from, string to)
    {
        RequireConditions(column);
        await RemoveSecondConditionAsync(column);
        await SetConditionAsync(column, 0, condition, from);
        await EnterAsync(Condition(column, 0).QuerySelectorAll(ValueSelector).ElementAtOrDefault(1)
            ?? throw new InvalidOperationException($"The \"{condition}\" condition takes no range."), to);
        await ApplyAsync(column);
    }

    /// <summary>In the filter menu of the column with this title, sets two conditions, each named as the menu shows
    /// it and with its value unless it takes none, joins them by And or Or, and applies the menu.</summary>
    public async Task FilterAsync(string column, string condition, string text, FilterJoin join,
        string secondCondition, string secondText)
    {
        RequireConditions(column);
        if (Menu(column)!.QuerySelector("[data-part=filter-add-condition]") is { } add)
        {
            await add.ClickAsync(new MouseEventArgs { Detail = 1 });
        }

        await SetConditionAsync(column, 0, condition, text);
        await Menu(column)!.QuerySelectorAll("[data-part=filter-join] input[type=radio]")[join == FilterJoin.Or ? 1 : 0]
            .ChangeAsync(new ChangeEventArgs());
        await SetConditionAsync(column, 1, secondCondition, secondText);
        await ApplyAsync(column);
    }

    private async Task RemoveSecondConditionAsync(string column)
    {
        if (Menu(column)!.QuerySelector("[data-part=filter-remove-condition]") is { } remove)
        {
            await remove.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    private void RequireConditions(string column)
    {
        var menu = Menu(column) ?? throw new InvalidOperationException(
            $"The \"{column}\" column has no filter menu; set the grid's FilterMode to Menu.");
        if (menu.QuerySelector("[role=combobox]") is null)
        {
            throw new InvalidOperationException($"The \"{column}\" column's filter has no conditions; use "
                + "FilterAsync(column, text) or FilterChoicesAsync.");
        }
    }

    // Found on each use: choosing a condition renders the menu again, without a value field if it takes none.
    private async Task SetConditionAsync(string column, int index, string condition, string text)
    {
        await new TbSelectDriver(() => Condition(column, index).QuerySelector("[role=combobox]")!, _findAll, _scripts)
            .ChooseAsync(condition);
        if (Condition(column, index).QuerySelector(ValueSelector) is { } input)
        {
            await EnterAsync(input, text);
        }
    }

    private IElement Condition(string column, int index) =>
        Menu(column)!.QuerySelectorAll("[data-part=filter-condition]")[index];

    /// <summary>Leaves exactly these choices picked in the list filter of the column with this title, naming each as
    /// the filter shows it; pass none to clear the filter. Works with the filter row's multiple select and with a
    /// filter menu's checkboxes, which it then applies.</summary>
    public async Task FilterChoicesAsync(string column, params string[] choices)
    {
        if (Menu(column) is null)
        {
            var cell = FilterCell(column);
            if (!IsList(cell))
            {
                throw NotAList(column);
            }

            if (cell.QuerySelector("[data-part=clear]") is { } clear)
            {
                await clear.ClickAsync(new MouseEventArgs { Detail = 1 });
            }

            if (choices.Length > 0)
            {
                await new TbSelectDriver(() => FilterCell(column).QuerySelector("[role=combobox]")!, _findAll, _scripts)
                    .ChooseAsync(choices);
            }

            return;
        }

        var names = Menu(column)!.QuerySelectorAll("input[type=checkbox]")
            .Select(box => Choices.NameOf(box.Closest("label")!)).ToList();
        if (names.Count == 0)
        {
            throw new InvalidOperationException(
                $"The \"{column}\" column's filter isn't a list; give the column FilterChoices.");
        }

        if (choices.FirstOrDefault(choice => !names.Contains(choice)) is { } missing)
        {
            throw new InvalidOperationException($"The \"{column}\" column's filter has no choice \"{missing}\".");
        }

        foreach (var name in names)
        {
            // Each change renders the menu again, so the box is found afresh.
            var box = Menu(column)!.QuerySelectorAll("input[type=checkbox]")
                .Single(other => Choices.NameOf(other.Closest("label")!) == name);
            if (box.HasAttribute("checked") != choices.Contains(name))
            {
                await box.ChangeAsync(new ChangeEventArgs { Value = choices.Contains(name) });
            }
        }

        await ApplyAsync(column);
    }

    private const string ValueSelector =
        "[data-part=input]:not([role=combobox]):not([type=checkbox]):not([type=radio])";

    /// <summary>The columns' titles, in the order they show.</summary>
    public IReadOnlyList<string> Columns => _find().QuerySelectorAll("thead th[data-title]")
        .Select(header => header.GetAttribute("data-title")!).ToList();

    /// <summary>The text of the totals row's cell under the column with this title, such as <c>"Sum 42.1"</c>, or
    /// null when the column shows no total.</summary>
    public string? Total(string column)
    {
        var key = Header(column).GetAttribute("data-column");
        return TotalText(_find().QuerySelector($"tfoot [data-part=totals] td[data-column=\"{key}\"]"));
    }

    /// <summary>The text of each open group's totals cell under the column with this title, in the order the groups
    /// show, with null for a group that shows no total there. The grid shows these rows with <c>GroupTotals</c>.
    /// </summary>
    public IReadOnlyList<string?> GroupTotals(string column)
    {
        var key = Header(column).GetAttribute("data-column");
        return [.. _find().QuerySelectorAll($"tbody [data-part=group-totals] td[data-column=\"{key}\"]")
            .Select(TotalText)];
    }

    // The row's name for screen readers isn't part of the total.
    private static string? TotalText(IElement? cell)
    {
        var shown = (IElement?)cell?.Clone();
        shown?.QuerySelector("[data-part=totals-name]")?.Remove();
        var text = shown?.TextContent;
        return string.IsNullOrWhiteSpace(text) ? null
            : string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Resizes the column with this title to this many pixels, as the grid's script reports a drag of its
    /// header's edge. bUnit has no layout, so the other columns keep only the widths the grid already gave them, and
    /// the column's <c>MinWidth</c>, which the browser measures, doesn't apply.</summary>
    public async Task ResizeColumnAsync(string column, double width)
    {
        var header = ResizableHeader(column);
        var widths = KeptWidths();
        widths[header.GetAttribute("data-column")!] = width;
        await _find().TriggerEventAsync("ontbcolumnwidths", new ColumnWidthsEventArgs { Widths = widths });
    }

    /// <summary>Resizes the column with this title as the keys do: Alt+R on its header, Right this many times, or Left
    /// as many for a negative number, then Enter. Each step is 16 pixels. bUnit has no layout, so the columns start
    /// from the widths the grid already gave them, or 0, and the column's <c>MinWidth</c>, which the browser measures,
    /// doesn't apply.</summary>
    public async Task ResizeColumnWithKeysAsync(string column, int steps)
    {
        var key = ResizableHeader(column).GetAttribute("data-column")!;
        var widths = KeptWidths();
        widths.TryAdd(key, 0);
        await _find().TriggerEventAsync("ontbcolumnkeyresize",
            new ColumnKeyResizeEventArgs { Column = key, Action = "start", Widths = widths });
        for (var step = 0; step < Math.Abs(steps); step++)
        {
            await _find().TriggerEventAsync("ontbcolumnkeyresize",
                new ColumnKeyResizeEventArgs { Column = key, Action = steps > 0 ? "right" : "left" });
        }

        await _find().TriggerEventAsync("ontbcolumnkeyresize",
            new ColumnKeyResizeEventArgs { Column = key, Action = "keep" });
    }

    private IElement ResizableHeader(string column)
    {
        var header = Header(column);
        return header.QuerySelector("[data-part=resize]") is not null ? header
            : throw new InvalidOperationException($"The \"{column}\" column can't be resized; set the grid's "
                + "ResizableColumns and leave the column's Resizable on.");
    }

    private Dictionary<string, double> KeptWidths() => _find().QuerySelectorAll("thead th[data-width]").ToDictionary(
        other => other.GetAttribute("data-column")!,
        other => double.Parse(other.GetAttribute("data-width")!, CultureInfo.InvariantCulture));

    private IElement Header(string column) => _find().QuerySelectorAll("thead th")
        .FirstOrDefault(header => header.GetAttribute("data-title") == column)
        ?? throw new InvalidOperationException($"No column is titled \"{column}\".");

    private IElement? Menu(string column) => Header(column).QuerySelector("[data-part=filter-menu]");

    private IElement FilterCell(string column) =>
        _find().QuerySelector($"[data-part=filter][data-column=\"{Header(column).GetAttribute("data-column")}\"]")
        ?? throw new InvalidOperationException($"The \"{column}\" column has no filter; make it Filterable.");

    // The first condition's value, or the only value a menu without conditions has.
    private IElement? ValueInput(string column) =>
        Menu(column)!.QuerySelector($"[data-part=filter-condition] {ValueSelector}")
        ?? Menu(column)!.QuerySelector(ValueSelector);

    // A row's list filter is a multiple select; an enum's or a bool's is a select of one.
    private static bool IsList(IElement cell) =>
        cell.QuerySelector("[role=combobox]")?.GetAttribute("aria-controls") is { } list
        && cell.QuerySelector($"[id='{list}'][aria-multiselectable=true]") is not null;

    private static InvalidOperationException NotAList(string column) => new($"The \"{column}\" column's filter "
        + "isn't a list; give the column FilterChoices, or set the grid's FilterMode to Menu for an enum or bool.");

    private Task ApplyAsync(string column) => (Menu(column)!.QuerySelector("[data-part=filter-apply]")
        ?? throw new InvalidOperationException(
            $"The \"{column}\" column's filter is a template; use the controls it draws."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });

    // A text field that updates as the user types takes input; the rest commit on change.
    private static Task EnterAsync(IElement input, string text) =>
        input.Matches("input[type=number], input[role=spinbutton]")
            ? new TbNumberFieldDriver(() => input).EnterAsync(text)
            : input.HasAttribute("blazor:oninput") ? input.InputAsync(new ChangeEventArgs { Value = text })
            : input.ChangeAsync(new ChangeEventArgs { Value = text });
}

/// <summary>A <c>TbDataGrid</c> row open for editing, in its row or in the grid's form, from
/// <see cref="TbGridDriver.EditRowAsync"/>.</summary>
public sealed class TbGridRowEditDriver
{
    private readonly Func<IElement?> _edit;
    private readonly Func<IElement?> _save;
    private readonly Func<IElement?> _cancel;
    private readonly ScriptCalls _scripts;

    internal TbGridRowEditDriver(Func<IElement?> edit, Func<IElement?> save, Func<IElement?> cancel,
        ScriptCalls scripts) => (_edit, _save, _cancel, _scripts) = (edit, save, cancel, scripts);

    /// <summary>The row being edited, or the grid's form.</summary>
    public IElement Element => _edit() ?? throw NotEditing();

    /// <summary>The helpers for the edit's fields, each named for its column, such as
    /// <c>edit.Tb().NumberField("Length (km)")</c>.</summary>
    public TrailblazorMarkup Tb() => new(selector => (_edit() ?? throw NotEditing()).QuerySelectorAll(selector).ToList(),
        _scripts);

    /// <summary>Clicks the row's Save button, or the form's, and returns once the grid has saved the row, through
    /// <c>OnRowEdit</c>, or shown why it can't, as the row's <c>[data-part=row-error]</c>. Throws when the row isn't
    /// being edited anymore.</summary>
    public async Task SaveAsync() => await (_save() ?? throw NotEditing()).ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Clicks the row's Cancel button, or the form's, so the edit closes and the row keeps its values. Throws
    /// when the row isn't being edited anymore.</summary>
    public async Task CancelAsync() =>
        await (_cancel() ?? throw NotEditing()).ClickAsync(new MouseEventArgs { Detail = 1 });

    private static InvalidOperationException NotEditing() => new("The row isn't being edited anymore.");
}

/// <summary>A <c>TbCommandPalette</c>, found by its label.</summary>
public sealed class TbCommandPaletteDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbCommandPaletteDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_find, _findAll) = (find, findAll);

    /// <summary>The palette's dialog, while it's open.</summary>
    public IElement Element => Open().Closest("dialog")!;

    /// <summary>Whether the palette is open.</summary>
    public bool IsOpen => SearchBox() is not null;

    /// <summary>Opens the palette as its shortcut, such as Ctrl+K, does. For an open palette it does nothing, since
    /// pressing the shortcut again would close it. Throws for a palette with no shortcut; click the app's own button
    /// instead.</summary>
    public async Task OpenAsync()
    {
        var marker = _find();
        if (!marker.HasAttribute("data-shortcut"))
        {
            throw new InvalidOperationException(
                "This command palette has no shortcut; open it with the app's own button.");
        }

        if (!IsOpen)
        {
            await marker.QuerySelector("[data-part=hotkey]")!.TriggerEventAsync("ontbhotkey", EventArgs.Empty);
        }
    }

    /// <summary>The names of the commands it shows, in order.</summary>
    public IReadOnlyList<string> Results => [.. Listbox().QuerySelectorAll("[data-part=option]").Select(NameOf)];

    /// <summary>Types this text in the search box, as the user does, so the list shows what matches.</summary>
    public async Task SearchAsync(string text) => await Open().InputAsync(new ChangeEventArgs { Value = text });

    /// <summary>Runs the command with this name, as clicking it does, and returns once the app's <c>OnChoose</c> has
    /// run. Throws for a closed palette, or a command it doesn't show or that is disabled.</summary>
    public async Task ChooseAsync(string name)
    {
        var option = Listbox().QuerySelectorAll("[data-part=option]")
            .SingleOrDefault(option => NameOf(option) == name)
            ?? throw new InvalidOperationException($"The command palette shows no command named \"{name}\".");
        if (option.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The command \"{name}\" is disabled.");
        }

        await option.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // A component inside a template can have a label part of its own, so only the palette's own label counts.
    private static string NameOf(IElement option) => Choices.NameOf(option.Children
        .FirstOrDefault(child => child.ClassList.Contains("tb-command-palette__text"))?.Children
        .FirstOrDefault(child => child.GetAttribute("data-part") == "label") ?? option);

    private IElement? SearchBox()
    {
        var label = _find().GetAttribute("data-command-palette");
        return _findAll(".tb-command-palette__input")
            .SingleOrDefault(input => input.GetAttribute("aria-label") == label);
    }

    private IElement Open() => SearchBox() ?? throw new InvalidOperationException(
        "The command palette is closed; open it as the app does, such as with its button.");

    private IElement Listbox() => _findAll($"[id='{Open().GetAttribute("aria-controls")}']").Single();
}

/// <summary>A <c>TbKanban</c>, found by its <c>AriaLabel</c>. Each column is a sortable list named by its title, or
/// with lanes each lane's cell of it is, named "{column}, {lane}". On a board with <c>Virtualize</c>, a column's cards
/// are those drawn near the view, so <c>Cards</c> and <c>MoveToColumnAsync</c> see only those, though
/// <c>MoveAsync</c> on a column takes a place among all its cards.</summary>
public sealed class TbKanbanDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbKanbanDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
        => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The board.</summary>
    public IElement Element => _find();

    /// <summary>The columns' titles, left to right.</summary>
    public IReadOnlyList<string> Columns => [.. ColumnElements().Select(TitleOf)];

    /// <summary>The names of the cards in the column titled <paramref name="column"/>, top first, or none while it's
    /// collapsed. On a board with lanes, this throws: name the lane.</summary>
    public IReadOnlyList<string> Cards(string column) =>
        Lanes.Count > 0 ? throw LanesNamed() : IsCollapsed(column) ? [] : Column(column).Items;

    /// <summary>The column titled <paramref name="column"/>, as a sortable list: its cards move within it with
    /// <c>MoveAsync</c>, or to another column with <c>MoveToListAsync</c>. Throws when the board has no such column,
    /// the column is collapsed, or the board has lanes, whose cells <c>Cell</c> gives.</summary>
    public TbSortableDriver Column(string column) => Lanes.Count > 0 ? throw LanesNamed() : new(() =>
        ColumnElement(column).QuerySelector("[data-part=list][data-sortable]") ?? throw new InvalidOperationException(
            $"The column \"{column}\" is collapsed, so it shows no cards; open it with ExpandAsync first."),
        _findAll, _scripts);

    /// <summary>Whether the column titled <paramref name="column"/> is collapsed.</summary>
    public bool IsCollapsed(string column) => ColumnElement(column).HasAttribute("data-collapsed");

    /// <summary>Whether the column titled <paramref name="column"/> holds its <c>Limit</c> of cards or more.
    /// </summary>
    public bool IsFull(string column) => ColumnElement(column).HasAttribute("data-full");

    /// <summary>Whether the column titled <paramref name="column"/> holds fewer cards than its <c>MinLimit</c>.
    /// </summary>
    public bool IsUnderMinimum(string column) => ColumnElement(column).HasAttribute("data-under");

    /// <summary>Whether the lane titled <paramref name="lane"/>'s cell of the column titled <paramref name="column"/>
    /// holds the <c>Max</c> of cards its lane's <c>Limits</c> give for the column, or more. False when they give none.
    /// </summary>
    public bool IsFull(string column, string lane) => CellElement(column, lane).HasAttribute("data-full");

    /// <summary>Whether the lane titled <paramref name="lane"/>'s cell of the column titled <paramref name="column"/>
    /// holds fewer cards than the <c>Min</c> its lane's <c>Limits</c> give for the column. False when they give none.
    /// </summary>
    public bool IsUnderMinimum(string column, string lane) =>
        CellElement(column, lane).HasAttribute("data-under");

    /// <summary>The names of the selected cards drawn, column by column and, with lanes, lane by lane in each.
    /// </summary>
    public IReadOnlyList<string> SelectedCards => [.. CardElements()
        .Where(card => SelectOf(card)?.HasAttribute("checked") == true).Select(TbSortableDriver.NameOf)];

    /// <summary>Opens the card named <paramref name="card"/>, as a click on its body does, which raises the board's
    /// <c>OnCardActivate</c>. Throws when the board has no such card drawn, or its cards have no body because it has
    /// no <c>OnCardActivate</c>.</summary>
    public async Task ActivateCardAsync(string card) =>
        await (Card(card).QuerySelector(":scope > .tb-sortable__content [data-part=body]")
            ?? throw new InvalidOperationException("This board's cards can't be opened: give it an OnCardActivate."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Selects the card named <paramref name="card"/> with its checkbox. Throws when the board has no such
    /// card drawn, its cards can't be selected because <c>SelectedCards</c> isn't bound, or the card is already
    /// selected.</summary>
    public async Task SelectCardAsync(string card) => await ToggleCardAsync(card, select: true);

    /// <summary>Deselects the card named <paramref name="card"/> with its checkbox. Throws as
    /// <see cref="SelectCardAsync"/> does, or when the card isn't selected.</summary>
    public async Task DeselectCardAsync(string card) => await ToggleCardAsync(card, select: false);

    private async Task ToggleCardAsync(string card, bool select)
    {
        var box = SelectOf(Card(card))
            ?? throw new InvalidOperationException("This board's cards can't be selected: bind its SelectedCards.");
        if (box.HasAttribute("checked") == select)
        {
            throw new InvalidOperationException(
                $"The card \"{card}\" is {(select ? "already selected" : "not selected")}.");
        }

        await box.ChangeAsync(new ChangeEventArgs { Value = select });
    }

    private List<IElement> CardElements() =>
        [.. _find().QuerySelectorAll("[data-part=list][data-sortable] > [data-part=item]")];

    private static IElement? SelectOf(IElement card) =>
        card.QuerySelector(":scope > .tb-sortable__content [data-part=select]");

    private IElement Card(string card)
    {
        var found = CardElements().Where(each => TbSortableDriver.NameOf(each) == card).ToList();
        return found.Count == 1 ? found[0]
            : throw new InvalidOperationException($"Expected one card named \"{card}\", found {found.Count}.");
    }

    /// <summary>Collapses the column titled <paramref name="column"/>, as its header's button does. Throws when the
    /// board isn't <c>Collapsible</c>, or the column is already collapsed.</summary>
    public async Task CollapseAsync(string column) => await ToggleAsync(column, collapse: true);

    /// <summary>Opens the collapsed column titled <paramref name="column"/>, as its header's button does. Throws when
    /// the board isn't <c>Collapsible</c>, or the column is already open.</summary>
    public async Task ExpandAsync(string column) => await ToggleAsync(column, collapse: false);

    private async Task ToggleAsync(string column, bool collapse)
    {
        var element = ColumnElement(column);
        if (element.HasAttribute("data-collapsed") == collapse)
        {
            throw new InvalidOperationException(
                $"The column \"{column}\" is already {(collapse ? "collapsed" : "open")}.");
        }

        var button = element.QuerySelector(":scope > [data-part=header] > [data-part=collapse]")
            ?? throw new InvalidOperationException("This board isn't Collapsible, so its columns can't collapse.");
        await button.ClickAsync(new MouseEventArgs());
    }

    /// <summary>Moves the card named <paramref name="card"/> to the end of the column titled <paramref name="column"/>,
    /// through its handle's menu as a user would. Throws when the board has no such card or column, the card is in a
    /// collapsed column, or the column is collapsed. On a board with lanes, name the lane too.</summary>
    public async Task MoveToColumnAsync(string card, string column)
    {
        ColumnElement(column);
        if (Lanes.Count > 0)
        {
            throw LanesNamed();
        }

        var from = Columns.FirstOrDefault(title => Cards(title).Contains(card))
            ?? throw new InvalidOperationException($"This board has no card \"{card}\".");
        await Column(from).MoveToListAsync(card, column);
    }

    private static InvalidOperationException LanesNamed() =>
        new("This board has lanes, so name the lane too, as Cards(column, lane) or Cell(column, lane) do.");

    /// <summary>Moves the card named <paramref name="card"/> to the end of the list labeled <paramref name="list"/> in
    /// the board's <c>MoveGroup</c>, such as a sortable list, a data grid, another column or a tree view, through its
    /// handle's menu as a user would. Throws when the board has no such card drawn or no other list in the group has
    /// that label.</summary>
    public async Task MoveCardToListAsync(string card, string list) => await ListOf(card).MoveToListAsync(card, list);

    /// <summary>Drags the card named <paramref name="card"/> by its handle into the list labeled
    /// <paramref name="list"/> in the board's <c>MoveGroup</c>, such as a sortable list, a data grid, another column or
    /// a tree view, onto the first half of the item <paramref name="before"/> (in a grid, the row with a cell that
    /// reads it) to land just before it, or past that list's last item when <paramref name="before"/> is null,
    /// reporting the drag and the drop as the board's script would. Throws when the board has no such card drawn, when
    /// either list is disabled, when no other list in the group has that label, or when the item
    /// <paramref name="before"/> isn't there.</summary>
    public async Task DragCardToListAsync(string card, string list, string? before = null) =>
        await ListOf(card).DragToListAsync(card, list, before);

    // The column, or lane's cell, that holds the card, found by its label.
    private TbSortableDriver ListOf(string card)
    {
        var label = Card(card).ParentElement!.GetAttribute("aria-label");
        return new(() => _find().QuerySelectorAll("[data-part=list][data-sortable]")
            .First(list => list.GetAttribute("aria-label") == label), _findAll, _scripts);
    }

    /// <summary>The lanes' titles, top to bottom, or none on a board without lanes.</summary>
    public IReadOnlyList<string> Lanes => [.. _find().QuerySelectorAll(":scope > [data-part=lanes] > [data-part=lane]")
        .Select(Choices.NameOf)];

    /// <summary>The names of the cards in the lane titled <paramref name="lane"/> of the column titled
    /// <paramref name="column"/>, top first, or none while the column is collapsed.</summary>
    public IReadOnlyList<string> Cards(string column, string lane) =>
        IsCollapsed(column) ? [] : Cell(column, lane).Items;

    /// <summary>The lane titled <paramref name="lane"/>'s cell of the column titled <paramref name="column"/>, as a
    /// sortable list. Throws when the board has no such column or lane, or the column is collapsed.</summary>
    public TbSortableDriver Cell(string column, string lane) => new(() => CellElement(column, lane)
        .QuerySelector("[data-part=list][data-sortable]")!, _findAll, _scripts);

    private IElement CellElement(string column, string lane) => ColumnElement(column)
        .QuerySelectorAll("[data-part=cell]")
        .FirstOrDefault(cell =>
            Choices.AriaLabel(cell.QuerySelector("[data-part=list]")) == $"{column}, {lane}")
        ?? throw new InvalidOperationException(IsCollapsed(column)
            ? $"The column \"{column}\" is collapsed, so it shows no cards; open it with ExpandAsync first."
            : $"This board has no lane \"{lane}\" in the column \"{column}\".");

    /// <summary>Moves the card named <paramref name="card"/> to the end of the lane titled <paramref name="lane"/> in
    /// the column titled <paramref name="column"/>, through its handle's menu as a user would. Throws when the board
    /// has no such card, column or lane, or either column is collapsed.</summary>
    public async Task MoveToColumnAsync(string card, string column, string lane)
    {
        ColumnElement(column);
        if (Lanes.Count == 0)
        {
            throw new InvalidOperationException("This board has no lanes, so name only the column.");
        }

        var from = Columns.SelectMany(title => Lanes.Select(other => (Column: title, Lane: other)))
            .FirstOrDefault(cell => Cards(cell.Column, cell.Lane).Contains(card));
        if (from == default)
        {
            throw new InvalidOperationException($"This board has no card \"{card}\".");
        }

        await Cell(from.Column, from.Lane).MoveToListAsync(card, $"{column}, {lane}");
    }

    private List<IElement> ColumnElements() => [.. _find().QuerySelectorAll(":scope > [data-part=column]")];

    private static string TitleOf(IElement column) =>
        Choices.NameOf(column.QuerySelector(":scope > [data-part=header] > [data-part=title]")!);

    private IElement ColumnElement(string title) => ColumnElements().FirstOrDefault(column => TitleOf(column) == title)
        ?? throw new InvalidOperationException($"This board has no column \"{title}\".");
}

/// <summary>A <c>TbSortable</c>, found by its label. Its items are named by the list's <c>ItemLabel</c>, or by their
/// text when it has none. Its drags reach the list's script by that label, so they need one no other sortable list or
/// grid shares.</summary>
public sealed class TbSortableDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbSortableDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
        => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The sortable, around its list.</summary>
    public IElement Element => _find().Closest(".tb-sortable")!;

    /// <summary>The items' names, in the order they show.</summary>
    public IReadOnlyList<string> Items => [.. ItemElements().Select(NameOf)];

    /// <summary>Moves the item named <paramref name="item"/> to <paramref name="index"/>, through its handle's menu as
    /// a user would: Move to start or Move to end for the first or last place, else Move up or Move down a place at a
    /// time, so <c>CanMove</c> and <c>OnMove</c> see each step, and a step the app doesn't make ends the move. Throws
    /// when the list is disabled, <paramref name="index"/> is past its last item, or the menu has a step turned off,
    /// as it is for a move <c>CanMove</c> refuses; the steps made before it are kept.</summary>
    public async Task MoveAsync(string item, int index) => await HandleMenu.MoveAsync(_scripts,
        () => Item(item).Children.First(child => child.GetAttribute("data-part") == "handle"),
        () => PlaceOf(Item(item)), Count(), index, item);

    // A list that draws only the items near the view, as a virtualized board's column does, gives each item its place
    // among them all.
    private int PlaceOf(IElement item) => item.GetAttribute("aria-posinset") is { } place
        ? int.Parse(place, CultureInfo.InvariantCulture) - 1 : ItemElements().IndexOf(item);

    private int Count() => ItemElements().FirstOrDefault()?.GetAttribute("aria-setsize") is { } count
        ? int.Parse(count, CultureInfo.InvariantCulture) : ItemElements().Count;

    /// <summary>Moves the item named <paramref name="item"/> to the end of the list labeled <paramref name="list"/> in
    /// its group, through its handle's menu as a user would. Throws when either list is disabled or no other list in
    /// the group has that label.</summary>
    public async Task MoveToListAsync(string item, string list)
    {
        var trigger = await TbMenuDriver.DrawnAsync(() => Handle(Item(item), item));
        var menu = trigger.ParentElement!;
        var choice = menu.QuerySelectorAll("[role=menuitem][data-list]")
            .FirstOrDefault(choice => Choices.Collapse(choice.GetAttribute("data-list")) == list)
            ?? throw new InvalidOperationException($"\"{item}\" can't move to \"{list}\": no other list in its group "
                + "has that label.");
        await TbMenuDriver.ClickAsync(trigger, choice);
    }

    /// <summary>Drags the item named <paramref name="item"/> by its handle onto the top half of the item
    /// <paramref name="target"/>, or in a list with <c>Row</c> the half that comes first in reading order, to move it
    /// just before that item, reporting the drag and the drop as the list's script would.</summary>
    public async Task DragBeforeAsync(string item, string target) => await DragAsync(item, target, before: true);

    /// <summary>Drags the item named <paramref name="item"/> by its handle onto the bottom half of the item
    /// <paramref name="target"/>, or in a list with <c>Row</c> the half that comes last in reading order, to move it
    /// just after that item, reporting the drag and the drop as the list's script would.</summary>
    public async Task DragAfterAsync(string item, string target) => await DragAsync(item, target, before: false);

    /// <summary>Drags the item named <paramref name="item"/> by its handle into the list labeled
    /// <paramref name="list"/> in its group, a sortable list, or a <c>TbDataGrid</c>, tree view or <c>TbDropZone</c>
    /// with the same <c>MoveGroup</c>, onto the first half of the item <paramref name="before"/> (in a grid, the row
    /// with a cell that reads it; in a tree view, onto the top edge of the row with that text) to land just before it,
    /// or onto the last half of that list's last item (onto the list itself when it's empty, and anywhere on a drop
    /// zone) when <paramref name="before"/> is null, reporting the drag and the drop as the lists' script would. Throws
    /// when either list is disabled, when no other list in its group has that label, or when the item
    /// <paramref name="before"/> isn't there.</summary>
    public async Task DragToListAsync(string item, string list, string? before = null)
    {
        var source = Item(item);
        Handle(source, item);
        await GroupLists.DragAsync(_scripts, _findAll, _find(), source, item, list, before);
    }

    private Task DragAsync(string item, string target, bool before)
    {
        var (source, onto) = (Item(item), Item(target));
        Handle(source, item);
        return Drag.DropAsync(_scripts, _find().GetAttribute("aria-label"), source, onto, before);
    }

    // Finds the button of the item's handle, and throws when its list is disabled.
    private static IElement Handle(IElement item, string name) => HandleMenu.TriggerOf(
        item.Children.First(child => child.GetAttribute("data-part") == "handle"), name);

    private List<IElement> ItemElements() =>
        [.. _find().Children.Where(child => child.GetAttribute("data-part") == "item")];

    // An item's name: the list's ItemLabel, or its text when the list has none. The Kanban driver names cards so too.
    internal static string NameOf(IElement item) => item.GetAttribute("data-text") ?? Notices.Collapsed(
        item.Children.First(child => child.ClassList.Contains("tb-sortable__content")).TextContent);

    private IElement Item(string name)
    {
        var items = ItemElements().Where(item => NameOf(item) == name).ToList();
        return items.Count == 1 ? items[0]
            : throw new InvalidOperationException($"Expected one item named \"{name}\", found {items.Count}.");
    }
}

/// <summary>A <c>TbDropZone</c>, found by its <c>Label</c>: the item it holds, and moves of that item to the other lists
/// of its group. An item moves into the zone through its own list's helper, such as a sortable's
/// <c>MoveToListAsync(item, "Trash")</c> or <c>DragToListAsync(item, "Trash")</c>.</summary>
public sealed class TbDropZoneDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbDropZoneDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
        => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The zone.</summary>
    public IElement Element => _find();

    /// <summary>The name of the item the zone holds, its <c>ItemLabel</c> or else its text, or null while the zone is
    /// empty.</summary>
    public string? Item => HeldItem() is { } item ? NameOf(item) : null;

    /// <summary>Moves the item the zone holds to the end of the list labeled <paramref name="list"/> in its group,
    /// through its handle's menu as a user would. Throws when the zone is empty or disabled, or no other list in the
    /// group has that label.</summary>
    public async Task MoveToListAsync(string list)
    {
        var (_, name) = Held();
        var trigger = await TbMenuDriver.DrawnAsync(() => HandleMenu.TriggerOf(Handle(Held().Item), name));
        var menu = trigger.ParentElement!;
        var choice = menu.QuerySelectorAll("[role=menuitem][data-list]")
            .FirstOrDefault(choice => Choices.Collapse(choice.GetAttribute("data-list")) == list)
            ?? throw new InvalidOperationException($"\"{name}\" can't move to \"{list}\": no other list in its group "
                + "has that label.");
        await TbMenuDriver.ClickAsync(trigger, choice);
    }

    /// <summary>Drags the item the zone holds by its handle into the list labeled <paramref name="list"/> in its
    /// group, as a sortable's <c>DragToListAsync</c> does: onto the first half of the item <paramref name="before"/>,
    /// or past that list's last item when it's null, reporting the drag and the drop as the zone's script would.
    /// Throws when the zone is empty or disabled, or no other list in its group has that label.</summary>
    public async Task DragToListAsync(string list, string? before = null)
    {
        var (item, name) = Held();
        HandleMenu.TriggerOf(Handle(item), name);
        await GroupLists.DragAsync(_scripts, _findAll, _find(), item, name, list, before);
    }

    private IElement? HeldItem() => _find().Children.FirstOrDefault(child => child.GetAttribute("data-part") == "item");

    private (IElement Item, string Name) Held() => HeldItem() is { } item ? (item, NameOf(item))
        : throw new InvalidOperationException($"The drop zone \"{_find().GetAttribute("aria-label")}\" holds no item.");

    private static IElement Handle(IElement item) =>
        item.Children.First(child => child.GetAttribute("data-part") == "handle");

    private static string NameOf(IElement item) => item.GetAttribute("data-text") ?? Notices.Collapsed(
        item.Children.First(child => child.ClassList.Contains("tb-drop-zone__content")).TextContent);
}

// Where a drag onto a row of a tree view or a tree grid drops, as their scripts work it out: the row's top edge,
// middle or bottom edge, split among the row's own places, or the tree's when the row lists none. Below an open row it
// goes above the first child, or into the row when that child doesn't allow Before. Null when there's no drop.
internal static class TreeDrops
{
    public static (IElement Row, TreeMovePosition Position)? Place(List<IElement> rows, IElement onto,
        TreeMovePosition gesture, string? treePlaces)
    {
        var places = PlacesOf(onto, treePlaces);
        if (places.Length == 0)
        {
            return null;
        }

        var at = gesture switch
        {
            TreeMovePosition.Before => 0.1,
            TreeMovePosition.After => 0.9,
            _ => 0.5,
        };
        var edge = places.Contains("inside") ? 0.25 : 0.5;
        var position = places.Contains("before") && at < edge ? TreeMovePosition.Before
            : places.Contains("after") && at >= 1 - edge ? TreeMovePosition.After
            : places.Contains("inside") ? TreeMovePosition.Inside
            : places.Contains("before") ? TreeMovePosition.Before : TreeMovePosition.After;
        var next = rows.ElementAtOrDefault(rows.IndexOf(onto) + 1);
        if (position != TreeMovePosition.After || onto.GetAttribute("aria-expanded") != "true" || next is null
            || Level(next) <= Level(onto))
        {
            return (onto, position);
        }

        return PlacesOf(next, treePlaces).Contains("before") ? (next, TreeMovePosition.Before)
            : places.Contains("inside") ? (onto, TreeMovePosition.Inside) : null;
    }

    // A drop on the bottom edge of the last row of an open row's branch, under the open row's indent, goes after the
    // open row when the last row takes an After drop and the open row allows one.
    public static (IElement Row, TreeMovePosition Position)? AfterBranch(List<IElement> rows, IElement onto,
        string? treePlaces)
    {
        var last = BranchEnd(rows, onto);
        var drop = Place(rows, last, TreeMovePosition.After, treePlaces);
        return last == onto || drop?.Position != TreeMovePosition.After
            || !PlacesOf(onto, treePlaces).Contains("after") ? drop : (onto, TreeMovePosition.After);
    }

    // The last row of the row's branch, or the row itself when no rows show inside it.
    public static IElement BranchEnd(List<IElement> rows, IElement row)
    {
        var last = rows.IndexOf(row);
        while (last + 1 < rows.Count && Level(rows[last + 1]) > Level(row))
        {
            last++;
        }

        return rows[last];
    }

    private static string[] PlacesOf(IElement row, string? treePlaces) =>
        (row.GetAttribute("data-move-positions") ?? treePlaces ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static int Level(IElement row) => int.Parse(row.GetAttribute("aria-level")!, CultureInfo.InvariantCulture);
}

// The lists of a group: sortable lists, named by their labels, grids' bodies, named by their grids' labels, tree
// views and drop zones.
internal static class GroupLists
{
    private static string? LabelOf(IElement list) =>
        (list.LocalName == "tbody" ? list.ParentElement : list)?.GetAttribute("aria-label");

    private static bool IsTree(IElement list) => list.ClassList.Contains("tb-tree");

    private static bool IsZone(IElement list) => list.ClassList.Contains("tb-drop-zone");

    // Drags item, from the list from, into the list labeled label in its group, before the item or row named before,
    // or past the last one, as the source list's script reports it.
    public static async Task DragAsync(ScriptCalls scripts, Func<string, IReadOnlyList<IElement>> findAll,
        IElement from, IElement item, string name, string label, string? before)
    {
        var others = findAll("[data-part=list][data-sortable], table > tbody[data-sortable], "
                + "table > tbody[data-group], .tb-tree[data-group], .tb-drop-zone[data-group]")
            .Where(other => Choices.Collapse(LabelOf(other)) == label).ToList();
        if (others is not [var other])
        {
            throw new InvalidOperationException($"Expected one sortable list, grid, tree or drop zone labeled "
                + $"\"{label}\", but found {others.Count}.");
        }

        // Only another list of the item's group takes it.
        var group = from.GetAttribute("data-group");
        if (other.GetAttribute("data-list-id") == from.GetAttribute("data-list-id") || group is null
            || other.GetAttribute("data-group") != group)
        {
            throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", which isn't another list of "
                + "its group.");
        }

        if (IsZone(other))
        {
            if (other.GetAttribute("aria-disabled") == "true" || before is not null)
            {
                throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", because that drop zone is "
                    + "disabled, or because `before` was given and a drop zone has no items to go before.");
            }
        }
        else if (IsTree(other))
        {
            if (other.GetAttribute("aria-disabled") == "true" || !other.HasAttribute("data-move-positions"))
            {
                throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", because that tree is "
                    + "disabled or has no OnMove.");
            }
        }
        // A grid's body is marked sortable only while its rows can move, and takes rows only then.
        else if (other.ParentElement?.ClassList.Contains("tb-sortable--disabled") == true
            || !other.HasAttribute("data-sortable"))
        {
            throw new InvalidOperationException($"\"{name}\" can't move to \"{label}\", because that list is disabled, "
                + "or that grid's rows can't move: it needs an OnMove and in-memory Items, and mustn't be sorted, "
                + "filtered or grouped.");
        }

        // A drop zone takes an item dropped anywhere on it.
        (IElement? Target, TreeMovePosition Position)? spot = IsZone(other) ? (null, TreeMovePosition.After)
            : IsTree(other) ? TreeSpot(other, before) : FlatSpot(other, before);
        if (spot is not (var target, var position))
        {
            return;
        }

        var (id, listId, targetId) = (item.GetAttribute("data-key")!, other.GetAttribute("data-list-id")!,
            target?.GetAttribute("data-key"));
        var tree = IsTree(from) ? scripts.Tree(LabelOf(from)) : null;
        var events = tree is null ? scripts.Sortable(LabelOf(from)) : null;
        await scripts.InvokeAsync(async () =>
        {
            if (tree is not null)
            {
                await tree.OnDragOverList(id, listId, targetId, position);
                await tree.OnDropList(id, listId, targetId, position);
                return;
            }

            await events!.OnDragOverList(id, listId, targetId, position);
            await events.OnDropList(id, listId, targetId, position);
        });
    }

    // Onto the first half of the item before, or the last half of the last item; nothing marks an empty list's end.
    private static (IElement? Target, TreeMovePosition Position) FlatSpot(IElement list, string? before) =>
        before is not null ? (Named(list, before), TreeMovePosition.Before)
            : (ItemsOf(list).LastOrDefault(), TreeMovePosition.After);

    // Onto the top edge of the row before, or the bottom edge of the last row shown, as the tree's script places it,
    // or past the rows of an empty tree; null when that edge takes no drop.
    private static (IElement? Target, TreeMovePosition Position)? TreeSpot(IElement tree, string? before)
    {
        List<IElement> rows = [.. tree.QuerySelectorAll("[role=treeitem][data-key]")
            .Where(row => row.Closest(".tb-tree") == tree)];
        if (before is null && rows.Count == 0)
        {
            return (null, TreeMovePosition.After);
        }

        var onto = before is null ? rows[^1] : rows.Where(row => row.GetAttribute("data-text") == before).ToList()
            is [var named] ? named : throw new InvalidOperationException($"Expected one row named \"{before}\".");
        return TreeDrops.Place(rows, onto, before is null ? TreeMovePosition.After : TreeMovePosition.Before,
            tree.GetAttribute("data-move-positions")) is (var row, var position) ? (row, position) : null;
    }

    private static List<IElement> ItemsOf(IElement list) => [.. list.Children.Where(child => child.LocalName == "tr"
        ? child.GetAttribute("data-part") == "row" && !child.HasAttribute("data-new")
        : child.GetAttribute("data-part") == "item")];

    // A sortable list's item by its name, or a grid's row by a cell's text.
    private static IElement Named(IElement list, string name)
    {
        var found = ItemsOf(list).Where(item => item.LocalName == "tr"
            ? item.Children.Any(cell => cell.TextContent.Trim() == name)
            : TbSortableDriver.NameOf(item) == name).ToList();
        return found.Count == 1 ? found[0]
            : throw new InvalidOperationException($"Expected one item named \"{name}\", found {found.Count}.");
    }
}

// A drag by a handle within one list or grid: the script reports the item over the target, then drops it there.
internal static class Drag
{
    public static async Task DropAsync(ScriptCalls scripts, string? list, IElement item, IElement target, bool before)
    {
        var events = scripts.Sortable(list);
        var (id, targetId) = (item.GetAttribute("data-key")!, target.GetAttribute("data-key")!);
        await scripts.InvokeAsync(async () =>
        {
            await events.OnDragOver(id, targetId, before);
            await events.OnDrop(id, targetId, before);
        });
    }

    // A tree grid's row goes before, inside or after the target.
    public static async Task DropInTreeAsync(ScriptCalls scripts, string? list, IElement item, IElement target,
        TreeMovePosition position)
    {
        var events = scripts.Sortable(list);
        var (id, targetId) = (item.GetAttribute("data-key")!, target.GetAttribute("data-key")!);
        await scripts.InvokeAsync(async () =>
        {
            await events.OnTreeDragOver(id, targetId, position);
            await events.OnTreeDrop(id, targetId, position);
        });
    }
}

// Moves an item or a row through its handle's menu, whose items are Move up, Move down, Move to start and Move to end
// in that order, so they're found by place, whatever the app's labels call them.
internal static class HandleMenu
{
    internal static IElement Trigger(IElement menu) => menu.QuerySelector("[aria-haspopup=menu]")!;

    // Finds the handle's menu button, and throws when its list is disabled.
    internal static IElement TriggerOf(IElement menu, string name)
    {
        var trigger = Trigger(menu);
        return trigger.HasAttribute("disabled") || trigger.GetAttribute("aria-disabled") == "true"
            ? throw new InvalidOperationException($"\"{name}\" can't move, because its list is disabled.")
            : trigger;
    }

    // The menu opens before each step, as it does for a user, so the moves CanMove refuses turn off. bUnit runs no
    // script to close the menu after a choice, so the helper closes it before opening it again.
    internal static async Task MoveAsync(ScriptCalls scripts, Func<IElement> handle, Func<int> place, int count,
        int index, string name)
    {
        // A grid whose rows can't move has no count, so finding the row first throws the reason, not an out-of-range
        // index.
        var from = place();
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
        while (from != index)
        {
            await TbMenuDriver.ToggleAsync(scripts, () => TriggerOf(handle(), name), false);
            await TbMenuDriver.ToggleAsync(scripts, () => TriggerOf(handle(), name), true);
            var menu = handle();
            var trigger = TriggerOf(menu, name);

            var step = index == 0 ? 2 : index == count - 1 ? 3 : index < from ? 0 : 1;
            await TbMenuDriver.ClickAsync(trigger, menu.QuerySelectorAll("[role=menuitem]")[step]);
            // Move to start or Move to end lands the item in one step, and a long list may not draw it there, so its
            // place isn't read again.
            if (step >= 2)
            {
                return;
            }

            var now = place();
            if (now == from)
            {
                return;
            }

            from = now;
        }
    }
}

/// <summary>A <c>TbTabs</c>, found by its accessible name.</summary>
public sealed class TbTabsDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbTabsDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The tabs, around their list and panels.</summary>
    public IElement Element => _find().Closest(".tb-tabs")!;

    /// <summary>The helpers inside the panel of the tab with this text, such as
    /// <c>cut.Tb().Tabs().Panel("Route").TextField("Start")</c>, so a field that every panel has can be told apart.
    /// Throws when the tab's panel isn't in the markup, as happens for a panel not yet shown unless
    /// <c>RenderAllPanels</c> is set.</summary>
    public TrailblazorMarkup Panel(string tab) =>
        new TrailblazorMarkup(_findAll, _scripts).Within(() => PanelElement(tab));

    /// <summary>The panel of the tab with this text, to assert on what it shows. Throws when the panel isn't in the
    /// markup, as <see cref="Panel"/> does.</summary>
    public IElement PanelElement(string tab) =>
        Find(tab).GetAttribute("aria-controls") is { } panel ? _findAll($"[id='{panel}']").Single()
            : throw new InvalidOperationException($"The panel of the tab \"{tab}\" isn't in the markup; select the "
                + "tab first, or set RenderAllPanels.");

    /// <summary>The tabs' texts, in order.</summary>
    public IReadOnlyList<string> Tabs =>
        _find().QuerySelectorAll("[role=tab]").Select(Choices.NameOf).ToList();

    /// <summary>The selected tab's text.</summary>
    public string? Selected =>
        _find().QuerySelector("[role=tab][aria-selected=true]") is { } tab ? Choices.NameOf(tab) : null;

    /// <summary>The error the tab with this text shows: its <c>Error</c>, "Has errors" for an <c>Invalid</c> tab
    /// without one, or null when it shows none.</summary>
    public string? ErrorOf(string tab) => ShownError.Of(Find(tab), _findAll);

    /// <summary>Selects the tab with this text, as clicking it does. Throws when the tab stays unselected, as when the
    /// tabs' <c>CanChange</c> refuses it.</summary>
    public async Task SelectAsync(string tab)
    {
        await Find(tab).ClickAsync(new MouseEventArgs { Detail = 1 });
        if (Find(tab).GetAttribute("aria-selected") != "true")
        {
            throw new InvalidOperationException(
                $"The tab \"{tab}\" wasn't selected: it's disabled, or the tabs' CanChange refused it.");
        }
    }

    /// <summary>Closes the tab with this text, as clicking its close mark does. Throws for a tab that can't be closed.
    /// </summary>
    public async Task CloseAsync(string tab) =>
        await (Find(tab).QuerySelector("[data-part=close]")
            ?? throw new InvalidOperationException($"The tab \"{tab}\" can't be closed."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Clicks the add button that follows the tab list. Throws for tabs with no add button.</summary>
    public async Task AddAsync()
    {
        var add = _find().ParentElement?.Children.FirstOrDefault(cell => cell.ClassName == "tb-tabs__actions")
            ?.QuerySelector("[data-part=add]");
        await (add ?? throw new InvalidOperationException("The tabs have no add button."))
            .ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Moves the tab with this text to <paramref name="index"/>, counting from 0, as Alt+Shift and the keys
    /// on it do: Home or End for the first or last place, else a place at a time, so the tabs' <c>OnReorder</c> sees
    /// each step. After each step, the tabs take the order the app renders them in, as the browser reports it. A step
    /// the app doesn't make ends the move. Throws when the tabs aren't <c>Reorderable</c>, the tab is disabled, or
    /// <paramref name="index"/> is past the last tab.</summary>
    public async Task MoveAsync(string tab, int index)
    {
        if (!_find().HasAttribute("data-reorderable"))
        {
            throw new InvalidOperationException("The tabs can't be moved: they aren't Reorderable, or the page isn't "
                + "interactive.");
        }

        var count = Headers().Count;
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
        if (Find(tab).HasAttribute("disabled"))
        {
            throw new InvalidOperationException($"The tab \"{tab}\" is disabled, so it can't be moved.");
        }

        var order = _scripts.Tabs(Find(tab).Id!);
        var from = Headers().IndexOf(Find(tab));
        while (from != index)
        {
            var key = index == 0 ? "Home" : index == count - 1 ? "End" : index < from ? "ArrowUp" : "ArrowDown";
            var header = Find(tab);
            await _scripts.InvokeAsync(() => order.OnMove(header.Id!, key, NameOf(header)));
            await _scripts.InvokeAsync(() => order.OnReorder(AnchorOrder()));
            var now = Headers().IndexOf(Find(tab));
            if (now == from || key is "Home" or "End")
            {
                return;
            }

            from = now;
        }
    }

    private List<IElement> Headers() => [.. _find().QuerySelectorAll("[role=tab]")];

    // The tabs' ids in the order the app renders them, which the tabs script reports as their markup order. Tabs
    // nested in a panel leave anchors too, but have no header in this list.
    private string[] AnchorOrder()
    {
        var ids = Headers().Select(header => header.Id).ToHashSet();
        return [.. _find().ParentElement!.QuerySelectorAll("[data-part=tab-anchor]")
            .Select(anchor => anchor.GetAttribute("data-tab")!).Where(ids.Contains)];
    }

    // A tab's name as screen readers read it, without its icon and close mark.
    private static string NameOf(IElement header)
    {
        var copy = (IElement)header.Clone();
        foreach (var hidden in copy.QuerySelectorAll("[aria-hidden=true]"))
        {
            hidden.Remove();
        }

        return copy.TextContent.Trim();
    }

    private IElement Find(string tab) =>
        _find().QuerySelectorAll("[role=tab]").SingleOrDefault(element => Choices.NameOf(element) == tab)
            ?? throw new InvalidOperationException($"No tab reads \"{tab}\".");
}

/// <summary>An open <c>TbHotkeysHelp</c>.</summary>
public sealed class TbHotkeysHelpDriver
{
    private readonly Func<IElement> _find;

    internal TbHotkeysHelpDriver(Func<IElement> find) => _find = find;

    /// <summary>The help's dialog, while it's open.</summary>
    public IElement Element => _find();

    /// <summary>What the help lists, in its order: each row's group, its keys and their alternates, and what they do.
    /// The keys are written as a hotkey's <c>Keys</c> are, with alternates one space apart, such as
    /// <c>"E Ctrl+E"</c>.</summary>
    public IReadOnlyList<HotkeyInfo> Hotkeys => [.. _find().QuerySelectorAll("[data-part=group]").SelectMany(group =>
        group.QuerySelectorAll("[data-part=row]").Select(row => new HotkeyInfo(
            group.QuerySelector("caption")!.TextContent.Trim(),
            string.Join(' ', row.QuerySelectorAll("kbd[data-keys]").Select(key => key.GetAttribute("data-keys"))),
            row.QuerySelectorAll("td")[1].TextContent.Trim())))];
}

/// <summary>A <c>TbHotkey</c>, found by its keys.</summary>
public sealed class TbHotkeyDriver
{
    private readonly Func<IElement> _find;

    internal TbHotkeyDriver(Func<IElement> find) => _find = find;

    /// <summary>The hotkey's own element, a hidden marker that holds its keys.</summary>
    public IElement Element => _find();

    /// <summary>Fires the hotkey as its script does when its keys are pressed where it applies. Throws for a disabled
    /// hotkey, whose keys reach the page instead.</summary>
    public async Task PressAsync()
    {
        var hotkey = _find();
        if (hotkey.HasAttribute("data-disabled"))
        {
            throw new InvalidOperationException($"The hotkey \"{hotkey.GetAttribute("data-keys")}\" is disabled.");
        }

        await hotkey.TriggerEventAsync("ontbhotkey", EventArgs.Empty);
    }
}

/// <summary>A <c>TbContextMenu</c>, found by its menu's name.</summary>
public sealed class TbContextMenuDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;
    private readonly string _key;

    internal TbContextMenuDriver(Func<IElement> find, ScriptCalls scripts, string key = "") =>
        (_find, _scripts, _key) = (find, scripts, key);

    /// <summary>The area the menu opens on.</summary>
    public IElement Element => _find();

    /// <summary>The same context menu, opened on the element inside it with this <c>data-context-key</c>, such as a
    /// row's id: <c>cut.Tb().ContextMenu().On("ridge-loop").ChooseAsync("Delete")</c>.</summary>
    public TbContextMenuDriver On(string key) => new(_find, _scripts, key);

    /// <summary>Opens the menu as a right-click would and clicks the item with this name, through the submenus named
    /// before it, as in <c>ChooseAsync("Move to", "Archive")</c>. A link item also takes the test's
    /// <c>NavigationManager</c> to its address, unless it opens in a new tab. Throws for a disabled context menu or
    /// item, a key or name it doesn't have, a <c>KeyedOnly</c> one opened without a key, or a static page, where the
    /// browser's own menu opens instead.</summary>
    public async Task ChooseAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        var target = _find();
        if (target.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("This context menu is on a static page, where the browser's own menu "
                + "opens; render it on an interactive page.");
        }

        if (target.HasAttribute("data-disabled"))
        {
            throw new InvalidOperationException("This context menu is disabled.");
        }

        if (_key.Length == 0 && target.HasAttribute("data-keyed-only"))
        {
            throw new InvalidOperationException("This context menu opens only on elements with a data-context-key; "
                + "give On the key of the element to open it on.");
        }

        if (_key.Length > 0 && !target.QuerySelectorAll("[data-context-key]")
            .Any(element => element.GetAttribute("data-context-key") == _key))
        {
            throw new InvalidOperationException($"The context menu has no element with the key \"{_key}\".");
        }

        // The menu's script asks for another key's items the same way before it shows them.
        if (Menu(target).GetAttribute("data-key") != _key)
        {
            await target.TriggerEventAsync("ontbcontextmenuopen", new ContextMenuOpenEventArgs { Key = _key });
            target = _find();
        }

        var list = Menu(target);
        foreach (var name in path[..^1])
        {
            var opener = TbMenuDriver.Find(list, name, "[data-part=submenu-trigger]", "submenu");
            list = target.QuerySelector($"[id='{opener.GetAttribute("aria-controls")}']")!;
        }

        var item = TbMenuDriver.Find(list, path[^1], TbMenuDriver.Items, "item");
        await TbMenuDriver.ClickAsync(target, item);
        _scripts.Follow(item);
    }

    internal static IElement Menu(IElement target) =>
        target.Children.Single(child => child.GetAttribute("role") == "menu");
}

/// <summary>A <c>TbViewport</c>, found by its box's <c>Label</c>. Its controls are clicked as a pointer would; the
/// keys, the wheel and a drag need a browser.</summary>
public sealed class TbViewportDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbViewportDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_find, _findAll) = (find, findAll);

    /// <summary>The viewport, around its surface and controls.</summary>
    public IElement Element => _find();

    /// <summary>The zoom, where 1 shows the content at its own size.</summary>
    public double Zoom => double.Parse(_find().GetAttribute("data-zoom")!, CultureInfo.InvariantCulture);

    /// <summary>The fit the zoom follows, or <see cref="ViewportFit.None"/>.</summary>
    public ViewportFit CurrentFit => Enum.Parse<ViewportFit>(_find().GetAttribute("data-fit")!);

    /// <summary>Clicks the zoom in button. Throws when the zoom is at its largest or the viewport shows no controls.
    /// </summary>
    public async Task ZoomInAsync() => await ZoomAsync("zoom-in");

    /// <summary>Clicks the zoom out button. Throws when the zoom is at its smallest or the viewport shows no
    /// controls.</summary>
    public async Task ZoomOutAsync() => await ZoomAsync("zoom-out");

    private Task ZoomAsync(string part)
    {
        var button = Control(part);
        return button.GetAttribute("aria-disabled") == "true"
            ? throw new InvalidOperationException("The viewport can't zoom any further that way.")
            : button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Picks <see cref="ViewportFit.Width"/> or <see cref="ViewportFit.Page"/> from the zoom menu.</summary>
    public async Task FitAsync(ViewportFit fit)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(fit, ViewportFit.None);
        var (trigger, list) = Menu();
        await TbMenuDriver.ClickAsync(trigger,
            list.QuerySelectorAll("[role=menuitemradio]")[fit == ViewportFit.Width ? 0 : 1]);
    }

    /// <summary>Picks Actual size from the zoom menu, which shows the content at 100%.</summary>
    public async Task ActualSizeAsync()
    {
        var (trigger, list) = Menu();
        await TbMenuDriver.ClickAsync(trigger, list.QuerySelector("[role=menuitem]")!);
    }

    private IElement Control(string part) => _find().QuerySelector($"[data-part=controls] [data-part={part}]")
        ?? throw new InvalidOperationException("The viewport shows no controls; set ShowControls.");

    private (IElement Trigger, IElement List) Menu()
    {
        var trigger = Control("zoom-menu").QuerySelector("[aria-haspopup=menu]")!;
        return (trigger, _findAll($"[id='{trigger.GetAttribute("aria-controls")}']").Single());
    }
}

/// <summary>A <c>TbQueryBuilder</c>, found by its <c>Label</c>. A group is named by its path of group numbers from
/// the outer group, so no numbers is the outer group itself and <c>2, 1</c> is the first group inside the outer
/// group's second group.</summary>
public sealed class TbQueryBuilderDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbQueryBuilderDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll,
        ScriptCalls scripts) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The query builder.</summary>
    public IElement Element => _find();

    /// <summary>The fields of a group's condition with this number, found by their labels, Field, Comparison and
    /// Value: <c>Condition(1).Select("Field").ChooseAsync("Region")</c>.</summary>
    public TrailblazorMarkup Condition(int number, params int[] group) =>
        new TrailblazorMarkup(_findAll, _scripts).Within(() => ConditionOf(number, group));

    /// <summary>Clicks the group's Add condition button, which adds a condition on the first field.</summary>
    public async Task AddConditionAsync(params int[] group) =>
        await Click(GroupOf(group), "group-actions", "add-condition");

    /// <summary>Clicks the group's Add group button, which adds a group with one condition inside it. Throws when the
    /// group is at the deepest level.</summary>
    public async Task AddGroupAsync(params int[] group) => await Click(GroupOf(group), "group-actions", "add-group");

    /// <summary>Clicks the remove button of the group's condition with this number.</summary>
    public async Task RemoveConditionAsync(int number, params int[] group) =>
        await ConditionOf(number, group).QuerySelector("[data-part=remove-condition]")!
            .ClickAsync(new MouseEventArgs());

    /// <summary>Clicks the remove button of the group at this path, which can't be the outer group.</summary>
    public async Task RemoveGroupAsync(params int[] group)
    {
        ArgumentOutOfRangeException.ThrowIfZero(group.Length, nameof(group));
        await Click(GroupOf(group), "group-header", "remove-group");
    }

    /// <summary>Picks whether the group matches items that meet all of its conditions or any of them.</summary>
    public async Task JoinAsync(QueryJoin join, params int[] group)
    {
        var select = new TbSelectDriver(() => GroupOf(group).QuerySelector(":scope > [data-part=group-header] "
            + "[role=combobox]")!, _findAll, _scripts);
        await select.ChooseAsync(select.Options[join == QueryJoin.And ? 0 : 1]);
    }

    /// <summary>Presses or releases the group's Not button, which makes the group match the items its conditions
    /// leave out. Changes nothing when the button is already as asked.</summary>
    public async Task NotAsync(bool not, params int[] group)
    {
        var button = GroupOf(group).QuerySelector(":scope > [data-part=group-header] [data-part=not]")!;
        if (button.GetAttribute("aria-pressed") != (not ? "true" : "false"))
        {
            await button.ClickAsync(new MouseEventArgs());
        }
    }

    private static Task Click(IElement group, string part, string button) =>
        (group.QuerySelector($":scope > [data-part={part}] [data-part={button}]") ?? throw new InvalidOperationException(
            $"The query builder's group has no {button.Replace('-', ' ')} button here.")).ClickAsync(new MouseEventArgs());

    private IElement ConditionOf(int number, int[] group) =>
        GroupOf(group).QuerySelectorAll(":scope > [data-part=conditions] > li > [data-part=condition]")
            .ElementAtOrDefault(number - 1) ?? throw new InvalidOperationException(
                $"The query builder's group has no condition {number}.");

    private IElement GroupOf(int[] path)
    {
        var group = _find();
        foreach (var number in path)
        {
            group = group.QuerySelectorAll(":scope > [data-part=groups] > [data-part=group]").ElementAtOrDefault(number - 1)
                ?? throw new InvalidOperationException($"The query builder has no group {string.Join(", ", path)}.");
        }

        return group;
    }
}

/// <summary>A <c>TbMenubar</c>, found by its <c>AriaLabel</c>. Its menus are named by their labels.</summary>
public sealed class TbMenubarDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbMenubarDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The menubar.</summary>
    public IElement Element => _find();

    /// <summary>The names of the bar's menus, in order.</summary>
    public IReadOnlyList<string> Menus => [.. _find().QuerySelectorAll(":scope > .tb-menu > [data-part=trigger]")
        .Select(Choices.NameOf)];

    /// <summary>The bar's menu with this name, to open it or choose its items, as in
    /// <c>Menu("Edit").ChooseAsync("Undo")</c>. Throws when the bar has no such menu.</summary>
    public TbMenuDriver Menu(string name) => Menus.Contains(name)
        ? new(name, selector => [.. _find().QuerySelectorAll(selector)], _scripts)
        : throw new InvalidOperationException($"The menubar has no menu \"{name}\".");
}

/// <summary>A <c>TbMenu</c>, found by its trigger's name.</summary>
public sealed class TbMenuDriver
{
    internal const string Items = "[role=menuitem]:not([data-part=submenu-trigger]), [role=menuitemcheckbox], "
        + "[role=menuitemradio]";

    private readonly string _trigger;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbMenuDriver(string trigger, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_trigger, _findAll, _scripts) = (trigger, findAll, scripts);

    /// <summary>The menu, around its trigger and its list.</summary>
    public IElement Element => Trigger().Closest(".tb-menu")!;

    /// <summary>Whether the menu is open. Its items can be in the markup either way, so this reads the menu's own state.
    /// </summary>
    public bool IsOpen => !Waits(Trigger()) && ListOf(Trigger()).HasAttribute("data-open");

    /// <summary>Opens the menu, as clicking its trigger does. An open menu is left as it is. Throws for a disabled
    /// menu, or one on a static page, which opens natively, without the script that tells the app it's open.</summary>
    public async Task OpenAsync() => await SetOpenAsync(true);

    /// <summary>Closes the menu, as pressing Escape does. A closed menu is left as it is. Throws for an open menu on
    /// a static page, as <see cref="OpenAsync"/> does.</summary>
    public async Task CloseAsync() => await SetOpenAsync(false);

    /// <summary>Clicks the item with this name, through the submenus named before it, as in
    /// <c>ChooseAsync("Export", "PDF")</c>. A checkbox or radio item is clicked the same way, and a link item also
    /// takes the test's <c>NavigationManager</c> to its address, unless it opens in a new tab. Throws for a disabled
    /// menu or item, a name the menu doesn't have, or a button item on a static page, where only links work.</summary>
    public async Task ChooseAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        var trigger = await DrawnAsync(EnabledTrigger);
        var item = Find(ListAt(trigger, path[..^1]), path[^1], Items, "item");
        await ClickAsync(trigger, item);
        _scripts.Follow(item);
    }

    /// <summary>Whether the checkbox or radio item with this name, through the submenus named before it, is checked.
    /// Reads it whether the menu is open or not. If a menu with <c>AttachOnFirstUse</c> hasn't been used yet, this points
    /// at its trigger first, which draws the items. Throws for a name the menu doesn't have as a checkbox or radio item.</summary>
    public bool IsChecked(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        return Find(ListAt(DrawnTrigger(), path[..^1]), path[^1], "[role=menuitemcheckbox], [role=menuitemradio]",
            "checkbox or radio item").GetAttribute("aria-checked") == "true";
    }

    /// <summary>Whether the item with this name, through the submenus named before it, is disabled. Reads it
    /// whether the menu is open or not. If a menu with <c>AttachOnFirstUse</c> hasn't been used yet, this points at its
    /// trigger first, which draws the items. Throws for a name the menu doesn't have.</summary>
    public bool IsDisabled(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        return Find(ListAt(DrawnTrigger(), path[..^1]), path[^1],
            "[role=menuitem], [role=menuitemcheckbox], [role=menuitemradio]", "item").GetAttribute("aria-disabled")
            == "true";
    }

    // The list the trigger opens, or the one reached through these submenus.
    private IElement ListAt(IElement trigger, string[] submenus)
    {
        var list = ListOf(trigger);
        foreach (var name in submenus)
        {
            list = ListOf(Find(list, name, "[data-part=submenu-trigger]", "submenu"));
        }

        return list;
    }

    internal static Task ClickAsync(IElement trigger, IElement item)
    {
        if (item.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The menu item \"{Choices.NameOf(item)}\" is disabled.");
        }

        if (trigger.HasAttribute("data-static") && item.TagName != "A")
        {
            throw new InvalidOperationException(
                "This menu is on a static page, where only its links work; render it on an interactive page.");
        }

        return item.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // The script tells the menu it opened or closed.
    private async Task SetOpenAsync(bool open)
    {
        if (IsOpen == open)
        {
            return;
        }

        // Escape still closes a disabled menu that the app opened from code.
        await ToggleAsync(_scripts, open ? EnabledTrigger : Trigger, open);
    }

    internal static async Task ToggleAsync(ScriptCalls scripts, Func<IElement> find, bool open)
    {
        var trigger = await DrawnAsync(find);
        if (trigger.HasAttribute("data-static"))
        {
            throw new InvalidOperationException($"The menu \"{Choices.NameOf(trigger)}\" is on a static page, where it "
                + "opens without its script; render it on an interactive page.");
        }

        var events = scripts.Menu(trigger.GetAttribute("aria-controls"));
        await scripts.InvokeAsync(() => events.OnToggle(open));
    }

    // A menu that attaches on first use has no items until its trigger is pointed at, so this points at it. The trigger
    // is found again after that, since bUnit's elements don't follow a new render.
    internal static async Task<IElement> DrawnAsync(Func<IElement> find)
    {
        var trigger = find();
        if (!Waits(trigger))
        {
            return trigger;
        }

        await trigger.PointerEnterAsync(new PointerEventArgs());
        return find();
    }

    private static bool Waits(IElement trigger) => trigger.HasAttribute("data-attach-on-use");

    private IElement DrawnTrigger() => DrawnAsync(Trigger).GetAwaiter().GetResult();

    private IElement EnabledTrigger()
    {
        var trigger = Trigger();
        return trigger.HasAttribute("disabled") || trigger.GetAttribute("aria-disabled") == "true"
            ? throw new InvalidOperationException($"The menu \"{_trigger}\" is disabled.") : trigger;
    }

    private IElement Trigger()
    {
        var triggers = _findAll("[aria-haspopup=menu][data-part=trigger]")
            .Where(button => Choices.NameOf(button) == _trigger).ToList();
        return triggers.Count == 1 ? triggers[0]
            : throw new InvalidOperationException(
                $"Expected one menu trigger named \"{_trigger}\", found {triggers.Count}.");
    }

    private IElement ListOf(IElement opener) =>
        _findAll($"[id='{opener.GetAttribute("aria-controls")}']").SingleOrDefault()
        ?? throw new InvalidOperationException($"The menu that \"{Choices.NameOf(opener)}\" opens isn't in the markup.");

    // A submenu's items sit inside the parent's list, so only the items whose nearest list is this one count.
    internal static IElement Find(IElement list, string name, string selector, string kind)
    {
        var found = list.QuerySelectorAll(selector)
            .Where(item => item.Closest("[role=menu]") == list && Choices.NameOf(item) == name).ToList();
        return found.Count switch
        {
            1 => found[0],
            0 => throw new InvalidOperationException($"The menu has no {kind} named \"{name}\"."),
            _ => throw new InvalidOperationException($"The menu has {found.Count} {kind}s named \"{name}\"."),
        };
    }
}

/// <summary>Drives a <c>TbOverlay</c>, found by its <c>aria-label</c> or as the only one.</summary>
public sealed class TbOverlayDriver
{
    private readonly Func<IReadOnlyList<IElement>> _find;
    private readonly string? _name;
    private readonly ScriptCalls _scripts;

    internal TbOverlayDriver(Func<IReadOnlyList<IElement>> find, string? name, ScriptCalls scripts) =>
        (_find, _name, _scripts) = (find, name, scripts);

    /// <summary>The overlay, while it's open.</summary>
    public IElement Element => Find();

    /// <summary>Whether the overlay is open, which is when it renders.</summary>
    public bool IsOpen => _find().Count > 0;

    /// <summary>Clicks the overlay outside its content, as a user does, which raises its <c>OnClick</c> and closes an
    /// overlay with <c>CloseOnClick</c>, and waits until the <c>OnClick</c>, and any close, have run. It throws for a
    /// closed overlay.</summary>
    public async Task ClickAsync() =>
        await Find().QuerySelector("[data-part=scrim]")!.ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Presses Escape, which closes an overlay with <c>CloseOnClick</c>, and waits until it has closed. It
    /// throws for a closed overlay, or one that Escape doesn't close.</summary>
    public async Task PressEscapeAsync()
    {
        var overlay = Find();
        var layer = overlay.HasAttribute("data-escape-closes")
            ? _scripts.Attached(() => _scripts.Layer(overlay),
                "The overlay's script hasn't attached, as it does once the overlay renders interactively.")
            : throw new InvalidOperationException(
                "Escape doesn't close this overlay; it closes one with CloseOnClick.");
        await _scripts.InvokeAsync(() => layer.OnDismissRequested(Trailblazor.Primitives.DismissReason.EscapeKey));
    }

    private IElement Find()
    {
        var overlays = _find();
        return overlays.Count == 1 ? overlays[0] : throw new InvalidOperationException(overlays.Count == 0
            ? _name is null ? "No overlay is open." : $"No overlay named \"{_name}\" is open."
            : $"{overlays.Count} overlays are open; name the one to use with its aria-label.");
    }
}

/// <summary>A <c>TbCopyButton</c>, found by its words.</summary>
public sealed class TbCopyButtonDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbCopyButtonDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The copy button.</summary>
    public IElement Element => _find();

    /// <summary>How its last copy went, while it still shows it: <c>copied</c> or <c>failed</c>; <c>idle</c> before
    /// a copy and once the moment passes.</summary>
    public string State => _find().GetAttribute("data-state")!;

    /// <summary>Presses the button, which copies through the app's <c>IBrowserService</c>, and returns the text copied.
    /// With the kit's <see cref="FakeBrowserService"/>, <see cref="FakeBrowserService.Copied"/> lists it too. Returns
    /// null when nothing was copied or the app registered its own <c>IBrowserService</c>.</summary>
    public Task<string?> CopyAsync() => _scripts.CopiedByAsync(() => _find().ClickAsync(new MouseEventArgs()));
}

/// <summary>A <c>TbValidationSummary</c>, which shows only while its form has messages.</summary>
public sealed class TbValidationSummaryDriver
{
    private readonly Func<IReadOnlyList<IElement>> _find;

    internal TbValidationSummaryDriver(Func<IReadOnlyList<IElement>> find) => _find = find;

    /// <summary>The summary, while it shows.</summary>
    public IElement Element => _find() is [var summary] ? summary
        : throw new InvalidOperationException("No validation summary shows.");

    /// <summary>The messages it lists, in order, or none while it doesn't show.</summary>
    public IReadOnlyList<string> Messages =>
        [.. _find().SelectMany(summary => summary.QuerySelectorAll("[data-part=item]"))
            .Select(item => item.TextContent.Trim())];

    /// <summary>Presses the link of this message, which moves focus to its field. A message the list doesn't show,
    /// or one that belongs to no field and so has no link, throws.</summary>
    public async Task FollowAsync(string message)
    {
        var link = _find().SelectMany(summary => summary.QuerySelectorAll("[data-part=link]"))
            .FirstOrDefault(link => Choices.NameOf(link) == message)
            ?? throw new InvalidOperationException($"The validation summary has no link \"{message}\"; it lists "
                + string.Join(", ", Messages.Select(shown => $"\"{shown}\"")) + ".");
        await link.ClickAsync(new MouseEventArgs());
    }
}

/// <summary>A <c>TbChart</c>, found by its <c>Title</c> or <c>AriaLabel</c>.</summary>
public sealed class TbChartDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbChartDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The chart.</summary>
    public IElement Element => _find();

    /// <summary>The names of the chart's series, in the order its legend and data table list them. On a chart with
    /// two value axes, the names leave out the axis titles that the data table's headings add.</summary>
    public IReadOnlyList<string> Series =>
        [.. _find().QuerySelectorAll("[data-part=table] thead tr > :not(:first-child)")
            .Select(heading => heading.GetAttribute("data-series") ?? heading.TextContent)];

    /// <summary>What the chart's items are called along it, in order.</summary>
    public IReadOnlyList<string> Places => [.. _find().QuerySelectorAll("[data-part=table] tbody th").Select(Text)];

    /// <summary>What the chart writes for each of its reference lines and bands, such as "Target: 60", in the order
    /// the chart lists them under its data table. A chart without any gives an empty list.</summary>
    public IReadOnlyList<string> References =>
        [.. _find().QuerySelectorAll("[data-part=references] li").Select(Text)];

    /// <summary>The value of this series at this place, as the chart's data table writes it, or an empty string
    /// where the series has no value. A series or a place the chart doesn't have throws.</summary>
    public string Value(string series, string place) => Cell(series, place).TextContent;

    /// <summary>The tone of this series' mark at this place: the one the series' <c>ItemTone</c> gives the item, or
    /// else the series' own <c>Tone</c>, and null with neither or where the series has no value. A series or a
    /// place the chart doesn't have throws.</summary>
    public Trailblazor.Tone? Tone(string series, string place) =>
        Cell(series, place).GetAttribute("data-tone") is { } tone ? Enum.Parse<Trailblazor.Tone>(tone, true) : null;

    // The data table's cell for this series at this place.
    private IElement Cell(string series, string place)
    {
        var (column, row) = Find(series, place);
        return _find().QuerySelectorAll("[data-part=table] tbody tr")[row].QuerySelectorAll("td")[column];
    }

    /// <summary>The text the chart's <c>TooltipText</c> gives the tooltip for this series' point at this place, or
    /// null where it gives none: on a chart without one, where it returns null, for a hidden series and where the
    /// series has no value. A series or a place the chart doesn't have throws.</summary>
    public string? TooltipText(string series, string place)
    {
        var (_, row) = Find(series, place);
        return TooltipTexts.At(_find().QuerySelectorAll(".tb-chart__marks [data-series]")
            .FirstOrDefault(marks => marks.GetAttribute("data-series") == series), row);
    }

    /// <summary>Whether this series is hidden: left out of the drawing, with its values still in the data table. A
    /// series the chart doesn't have throws.</summary>
    public bool IsSeriesHidden(string series) => !Series.Contains(series)
        ? throw new InvalidOperationException($"The chart has no series named \"{series}\".")
        : !_find().QuerySelectorAll(".tb-chart__marks [data-series]")
            .Any(marks => marks.GetAttribute("data-series") == series);

    /// <summary>Hides this series, if it shows, as pressing its button in the legend does, and waits for the app's
    /// <c>HiddenChanged</c> to run. A series the chart doesn't have throws, and so does a legend with no buttons: a
    /// chart with one series, with <c>CanHideSeries</c> off, or on a static page.</summary>
    public Task HideSeriesAsync(string series) => SetHiddenAsync(series, true);

    /// <summary>Shows this series, if it is hidden, as pressing its button in the legend does, and waits for the
    /// app's <c>HiddenChanged</c> to run. It throws as <see cref="HideSeriesAsync"/> does.</summary>
    public Task ShowSeriesAsync(string series) => SetHiddenAsync(series, false);

    private async Task SetHiddenAsync(string series, bool hidden)
    {
        if (IsSeriesHidden(series) == hidden)
        {
            return;
        }

        // The legend lists the series in the data table's order.
        var button = _find().QuerySelectorAll("[data-part=legend] > li")
            .ElementAtOrDefault(Series.ToList().IndexOf(series))?.QuerySelector("button")
            ?? throw new InvalidOperationException($"The chart's legend has no button for \"{series}\".");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Activates this series' point at this place, as a click on it does, and waits for the app's
    /// <c>OnPointClick</c> to run. A series or a place the chart doesn't have throws, and so do a hidden series, a
    /// place where the series has no value and a chart with no <c>OnPointClick</c>.</summary>
    public async Task ClickPointAsync(string series, string place)
    {
        var plot = _find().QuerySelector(":scope > .tb-chart__body > [data-part=plot]")!;
        if (!plot.HasAttribute("data-activates"))
        {
            throw new InvalidOperationException("The chart has no OnPointClick, so a click on a point does nothing.");
        }

        var (column, row) = Find(series, place);
        if (IsSeriesHidden(series))
        {
            throw new InvalidOperationException($"\"{series}\" is hidden.");
        }

        if (Value(series, place).Length == 0)
        {
            throw new InvalidOperationException($"\"{series}\" has no value at \"{place}\".");
        }

        var events = _scripts.Chart(plot.Id);
        await _scripts.InvokeAsync(() => events.OnActivate(column, row, "pointer"));
    }

    /// <summary>What a zoomable chart says it shows, such as "Showing Jun 3 to Jun 7", or null for a chart without
    /// zoom buttons: one whose <c>TbXAxis</c> isn't <c>Zoomable</c>, or on a static page.</summary>
    public string? View => _find().QuerySelector("[data-part=zoom] [data-part=view]")?.TextContent;

    /// <summary>Whether a zoomable chart shows only part of its scale.</summary>
    public bool IsZoomed => _find().QuerySelector(":scope > .tb-chart__body > [data-part=plot]")!
        .HasAttribute("data-zoomed");

    /// <summary>Zooms in around the middle of what is shown, as pressing Zoom in does, and waits for the app's
    /// <c>ViewChanged</c> to run. A chart without zoom buttons throws, and so does one zoomed in as far as it
    /// goes.</summary>
    public Task ZoomInAsync() => PressZoomAsync("zoom-in", "zoom in any further");

    /// <summary>Zooms out around the middle of what is shown, as pressing Zoom out does, and waits for the app's
    /// <c>ViewChanged</c> to run. A chart without zoom buttons throws, and so does one that shows all of its
    /// scale.</summary>
    public Task ZoomOutAsync() => PressZoomAsync("zoom-out", "zoom out any further");

    /// <summary>Moves back along the scale by a quarter of what is shown, as pressing Move back does, and waits for
    /// the app's <c>ViewChanged</c> to run. A chart without zoom buttons throws, and so does one that shows the
    /// start of its scale.</summary>
    public Task MoveBackAsync() => PressZoomAsync("move-back", "move back any further");

    /// <summary>Moves forward along the scale by a quarter of what is shown, as pressing Move forward does, and
    /// waits for the app's <c>ViewChanged</c> to run. A chart without zoom buttons throws, and so does one that shows
    /// the end of its scale.</summary>
    public Task MoveForwardAsync() => PressZoomAsync("move-forward", "move forward any further");

    /// <summary>Shows all of the scale, as pressing Show all does, and waits for the app's <c>ViewChanged</c> to
    /// run. A chart without zoom buttons throws, and so does one that already shows all of its scale.</summary>
    public Task ShowAllAsync() => PressZoomAsync("show-all", "show any more of its scale");

    private async Task PressZoomAsync(string part, string cannot)
    {
        var button = _find().QuerySelector($"[data-part=zoom] [data-part={part}]") ?? throw new
            InvalidOperationException("The chart has no zoom buttons: its TbXAxis isn't Zoomable, or the page is static.");
        if (button.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The chart can't {cannot}.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private (int Column, int Row) Find(string series, string place)
    {
        var (column, row) = (Series.ToList().IndexOf(series), Places.ToList().IndexOf(place));
        return column < 0 ? throw new InvalidOperationException($"The chart has no series named \"{series}\".")
            : row < 0 ? throw new InvalidOperationException($"The chart has no place named \"{place}\".")
            : (column, row);
    }

    private static string Text(IElement element) => element.TextContent;
}

// The app's tooltip text that a chart writes on a series' marks, as a JSON array with an entry for each place.
internal static class TooltipTexts
{
    internal static string? At(IElement? marks, int place)
    {
        if (marks?.GetAttribute("data-tooltips") is not { } texts)
        {
            return null;
        }

        using var document = JsonDocument.Parse(texts);
        return document.RootElement[place].GetString();
    }
}

/// <summary>A <c>TbPieChart</c>, found by its <c>Title</c> or <c>AriaLabel</c>.</summary>
public sealed class TbPieChartDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbPieChartDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The chart.</summary>
    public IElement Element => _find();

    /// <summary>The labels of the chart's items, in order, those that have no slice too.</summary>
    public IReadOnlyList<string> Slices =>
        [.. _find().QuerySelectorAll("[data-part=table] tbody th").Select(heading => heading.TextContent)];

    /// <summary>This item's value, as the chart's data table writes it, or an empty string where it has none. A
    /// label the chart doesn't have throws.</summary>
    public string Value(string slice) => Cell(slice, 0);

    /// <summary>This item's share of the total, as the chart's data table writes it, such as "60%", or an empty
    /// string where the item has no slice. A label the chart doesn't have throws.</summary>
    public string Share(string slice) => Cell(slice, 1);

    /// <summary>Activates this item's slice, as a click on it does, and waits for the app's <c>OnSliceClick</c> to
    /// run. A label the chart doesn't have throws, and so do an item with no slice and a chart with no
    /// <c>OnSliceClick</c>.</summary>
    public async Task ClickSliceAsync(string slice)
    {
        var plot = _find().QuerySelector(":scope > .tb-pie__body > [data-part=plot]")!;
        if (!plot.HasAttribute("data-activates"))
        {
            throw new InvalidOperationException("The chart has no OnSliceClick, so a click on a slice does nothing.");
        }

        if (Share(slice).Length == 0)
        {
            throw new InvalidOperationException($"\"{slice}\" has no slice.");
        }

        var events = _scripts.Chart(plot.Id);
        await _scripts.InvokeAsync(() => events.OnActivate(0, Row(slice), "pointer"));
    }

    /// <summary>The text the chart's <c>TooltipText</c> gives the tooltip for this item's slice, or null where it
    /// gives none: on a chart without one, where it returns null, and for an item with no slice. A label the chart
    /// doesn't have throws.</summary>
    public string? TooltipText(string slice) =>
        TooltipTexts.At(_find().QuerySelector(".tb-chart__marks [data-series]"), Row(slice));

    private int Row(string slice) => Slices.ToList().IndexOf(slice) is >= 0 and var row ? row
        : throw new InvalidOperationException($"The chart has no item labeled \"{slice}\".");

    // The text of one of the two cells the data table has for this item: its value, then its share.
    private string Cell(string slice, int column) =>
        _find().QuerySelectorAll("[data-part=table] tbody tr")[Row(slice)].QuerySelectorAll("td")[column].TextContent;
}

/// <summary>A <c>TbScheduler</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbSchedulerDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbSchedulerDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The scheduler, around its toolbar and grid.</summary>
    public IElement Element => _find();

    /// <summary>The view shown.</summary>
    public SchedulerView View => SchedulerMarks.Parse(_find().GetAttribute("data-view"));

    /// <summary>The dates shown, in order. In the agenda view, all seven days of its period, those without events
    /// included, and in the timeline all its days, those not drawn included.</summary>
    public IReadOnlyList<DateOnly> Days => View switch
    {
        SchedulerView.Agenda => AgendaDays,
        SchedulerView.Timeline => TimelineDays,
        _ => [.. _find().QuerySelectorAll(SchedulerMarks.Days)
            .Select(day => SchedulerMarks.Date(day.GetAttribute("data-date"))).Distinct()],
    };

    /// <summary>The names of the resources drawn, in order: the timeline's rows near the view, or those of the
    /// resource columns. Empty in a view that shows no resources.</summary>
    public IReadOnlyList<string> Resources => [.. _find().QuerySelectorAll(SchedulerMarks.Resources)
        .Select(resource => resource.TextContent.Trim()).Distinct()];

    /// <summary>The text of each event shown, once each, in the order they show: all-day events, then the others by
    /// the time and day they start. In the month and agenda views, each day's events in turn, those behind "+N more"
    /// included. In the timeline, only the events drawn, near the view.</summary>
    public IReadOnlyList<string> Events => [.. _find().QuerySelectorAll(SchedulerMarks.Starts)
        .Select(item => item.GetAttribute("data-text") ?? "")];

    private IReadOnlyList<DateOnly> Period => View switch
    {
        SchedulerView.Agenda => AgendaDays,
        SchedulerView.Timeline => TimelineDays,
        _ => [.. _find().QuerySelectorAll(SchedulerMarks.Period)
            .Select(day => SchedulerMarks.Date(day.GetAttribute("data-date"))).Distinct()],
    };

    private IReadOnlyList<DateOnly> TimelineDays => _find().QuerySelector("[role=grid]") is { } grid
        ? SchedulerMarks.TimelineDays(grid.GetAttribute("data-first-date"), grid.GetAttribute("data-days")) : [];

    private IReadOnlyList<DateOnly> AgendaDays =>
        SchedulerMarks.Dates(_find().QuerySelector(SchedulerMarks.Agenda)!.GetAttribute("data-dates"));

    /// <summary>Shows the period that holds <paramref name="date"/>, pressing Previous or Next as a user would until
    /// it shows. A date already in the period changes nothing; in the month view, a shaded day of the month before or
    /// after shows that month.</summary>
    public async Task GoToAsync(DateOnly date)
    {
        while (Period is var days && !days.Contains(date))
        {
            var part = date < days[0] ? "previous" : "next";
            await _find().QuerySelector($"[data-part=toolbar] [data-part={part}]")!
                .ClickAsync(new MouseEventArgs { Detail = 1 });
            if (Period.SequenceEqual(days))
            {
                throw new InvalidOperationException($"The scheduler stayed on {days[0]:yyyy-MM-dd}.");
            }
        }
    }

    /// <summary>Shows <paramref name="view"/>, pressing its button as a user would. A view not among the scheduler's
    /// <c>Views</c> throws.</summary>
    public async Task ShowViewAsync(SchedulerView view)
    {
        var button = _find().QuerySelector($"[data-part=views] [data-view={SchedulerMarks.Mark(view)}]")
            ?? throw new InvalidOperationException($"The scheduler doesn't offer the {view} view.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Clicks the first event shown with this text, as a user would, which raises <c>OnItemClick</c>. In the
    /// month view or the timeline, that may be in a "+N more" list. In the timeline, a drawn event with that text is
    /// used first; otherwise the scheduler's first, the earliest in the top row that has one, is drawn by reporting the
    /// view at its row and start, as the grid's script does when it scrolls. With a <c>DataProvider</c>, when the rows
    /// loaded have no event with that text, it reports views of a hundred rows from the top, awaiting each load, until
    /// it finds one. Throws when no event has that text.</summary>
    public async Task OpenEventAsync(string text)
    {
        await ShowEventAsync(text);
        await (Drawn(text) ?? throw new InvalidOperationException($"No event shown reads \"{text}\"."))
            .ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement? Drawn(string text) => _find().QuerySelectorAll("[data-part=event]")
        .FirstOrDefault(item => item.GetAttribute("data-text") == text);

    // The timeline draws only the rows and columns near the view, so with no event of this text drawn, the scheduler
    // is asked where the first one is, and the view at its row and column is reported, as the script reports a scroll.
    // With a data provider, the scheduler holds the events of only the rows drawn, so when it has none with this text,
    // views of a hundred rows are reported from the top, each awaiting its rows' load, until it has.
    private async Task ShowEventAsync(string text)
    {
        if (View != SchedulerView.Timeline || Drawn(text) is not null)
        {
            return;
        }

        var scheduler = _scripts.Scheduler(_find().GetAttribute("aria-label"));
        var grid = _find().QuerySelector("[role=grid]")!;
        var (rows, provider) = (Number(grid, "data-rows"), grid.HasAttribute("data-provider"));
        await _scripts.InvokeAsync(async () =>
        {
            var place = await scheduler.FindEvent(text);
            for (var next = 0; place is null && provider && next < rows; next += 100)
            {
                await scheduler.OnWindow(next, Math.Min(next + 100, rows) - 1, 0, 0);
                place = await scheduler.FindEvent(text);
            }

            if (place is [var row, var column])
            {
                await scheduler.OnWindow(row, row, column, column);
            }
        });
        if (Drawn(text) is null)
        {
            throw new InvalidOperationException(SchedulerMarks.NotDrawn(text, rows, provider && rows > 0 ? rows : null));
        }
    }

    /// <summary>Selects the time from <paramref name="start"/> to <paramref name="end"/>, wall times in the scheduler's
    /// zone on one day, as a user dragging over its slots would, after going to that day; it raises
    /// <c>OnSlotSelect</c>. <paramref name="end"/> may be the next midnight. Both must fall on slot boundaries. The
    /// month view has no times and throws, as do the agenda view and a view that shows resources, where the overload
    /// that takes a resource names one.</summary>
    public Task SelectAsync(DateTime start, DateTime end) => SelectInAsync(start, end, null);

    /// <summary>Selects the time from <paramref name="start"/> to <paramref name="end"/> in the row or column of the
    /// resource with this name, as <see cref="SelectAsync(DateTime, DateTime)"/> does; <c>OnSlotSelect</c> gets that
    /// resource's key. The resource must be drawn, in the timeline or a resource's column.</summary>
    public Task SelectAsync(DateTime start, DateTime end, string resource) =>
        SelectInAsync(start, end, resource);

    private async Task SelectInAsync(DateTime start, DateTime end, string? resource)
    {
        if (View is SchedulerView.Month or SchedulerView.Agenda)
        {
            throw new InvalidOperationException(View == SchedulerView.Month ? SchedulerMarks.NoTimesInMonth
                : SchedulerMarks.NothingInAgenda);
        }

        var (first, last) = SchedulerMarks.Slots(start, end, int.Parse(_find().QuerySelector("[role=grid]")!
            .GetAttribute("data-slots")!, CultureInfo.InvariantCulture));
        var date = DateOnly.FromDateTime(start);
        await GoToAsync(date);
        if (resource is null && _find().QuerySelector(SchedulerMarks.Resources) is not null)
        {
            throw new InvalidOperationException(SchedulerMarks.ResourceNeeded);
        }

        var place = resource is null ? -1 : ResourcePlace(resource);
        var scheduler = _scripts.Scheduler(_find().GetAttribute("aria-label"));
        await _scripts.InvokeAsync(() => scheduler.OnSelect(date, first, last, place));
    }

    /// <summary>Selects the whole of <paramref name="date"/>, as a user picking its all-day cell, or its day in the
    /// month view, would, after going to that day; it raises <c>OnSlotSelect</c> with an all-day slot. The agenda view
    /// and the timeline throw, as does a view with resource columns, where the overload that takes a resource names
    /// one.</summary>
    public Task SelectAllDayAsync(DateOnly date) => SelectAllDayInAsync(date, null);

    /// <summary>Selects the whole of <paramref name="date"/> in the column of the resource with this name, as
    /// <see cref="SelectAllDayAsync(DateOnly)"/> does, by its all-day cell in that resource's column;
    /// <c>OnSlotSelect</c> gets that resource's key. The view must have resource columns.</summary>
    public Task SelectAllDayAsync(DateOnly date, string resource) => SelectAllDayInAsync(date, resource);

    private async Task SelectAllDayInAsync(DateOnly date, string? resource)
    {
        if (View is SchedulerView.Agenda or SchedulerView.Timeline)
        {
            throw new InvalidOperationException(View == SchedulerView.Agenda ? SchedulerMarks.NothingInAgenda
                : SchedulerMarks.NoAllDayInTimeline);
        }

        await GoToAsync(date);
        if (resource is null && _find().QuerySelector(SchedulerMarks.Resources) is not null)
        {
            throw new InvalidOperationException(SchedulerMarks.AllDayResourceNeeded);
        }

        var place = resource is null ? -1 : ResourcePlace(resource);
        var scheduler = _scripts.Scheduler(_find().GetAttribute("aria-label"));
        await _scripts.InvokeAsync(() => scheduler.OnSelect(date, -1, -1, place));
    }

    /// <summary>Moves the first event shown with this text to start in the slot that holds <paramref name="start"/>, a
    /// wall time in the scheduler's zone, keeping how far into its slot it starts, as a keyboard user picking it up
    /// with Space, moving it with the arrow keys and dropping it with Enter would; it asks <c>CanMove</c> and raises
    /// <c>OnMove</c>. The day must be shown with the event. The month and agenda views throw, as do an all-day event,
    /// which moves by days, and an event that can't move. In the timeline, an event that isn't drawn is drawn first, as
    /// <see cref="OpenEventAsync(string)"/> draws it.</summary>
    public Task MoveAsync(string text, DateTime start) => MoveAsync(text, start, "keyboard", null);

    /// <summary>Moves the event as <see cref="MoveAsync(string, DateTime)"/> does, for an occurrence of a recurring
    /// series, then answers the scheduler's question of which events change with <paramref name="scope"/>, choosing it
    /// and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in <c>Scope</c>.</summary>
    public Task MoveAsync(string text, DateTime start, RecurrenceScope scope) =>
        MoveAsync(text, start, "keyboard", scope);

    /// <summary>Moves the first event shown with this text to <paramref name="date"/>, keeping its time of day, as a
    /// keyboard user picking it up with Space, moving it with the Left and Right Arrow keys and dropping it with Enter
    /// would; it asks <c>CanMove</c> and raises <c>OnMove</c>. The day must be shown with the event. The agenda view
    /// throws, as does an event that can't move. In the timeline, an event that isn't drawn is drawn first, as
    /// <see cref="OpenEventAsync(string)"/> draws it.</summary>
    public Task MoveAsync(string text, DateOnly date) => MoveAsync(text, date, "keyboard", null);

    /// <summary>Moves the event as <see cref="MoveAsync(string, DateOnly)"/> does, for an occurrence of a recurring
    /// series, then answers the scheduler's question of which events change with <paramref name="scope"/>, choosing it
    /// and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in <c>Scope</c>.</summary>
    public Task MoveAsync(string text, DateOnly date, RecurrenceScope scope) =>
        MoveAsync(text, date, "keyboard", scope);

    /// <summary>Moves the end of the first event shown with this text to the slot that holds <paramref name="end"/>, a
    /// wall time in the scheduler's zone, keeping how far into its slot it ends, as a keyboard user picking it up with
    /// Space, moving its end with Shift and Up or Down Arrow, or Left or Right Arrow in the timeline, and dropping it
    /// with Enter would; it asks <c>CanMove</c> and raises <c>OnMove</c>. The month and agenda views throw, as does an
    /// event that can't be resized. In the timeline, an event that isn't drawn is drawn first, as
    /// <see cref="OpenEventAsync(string)"/> draws it.</summary>
    public Task ResizeAsync(string text, DateTime end) => ResizeAsync(text, end, null);

    /// <summary>Moves the event's end as <see cref="ResizeAsync(string, DateTime)"/> does, for an occurrence of a
    /// recurring series, then answers the scheduler's question of which events change with <paramref name="scope"/>,
    /// choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in
    /// <c>Scope</c>.</summary>
    public Task ResizeAsync(string text, DateTime end, RecurrenceScope scope) =>
        ResizeAsync(text, end, (RecurrenceScope?)scope);

    private async Task ResizeAsync(string text, DateTime end, RecurrenceScope? scope)
    {
        ThrowUnlessTimes(SchedulerMarks.NoResizeInMonth);
        var item = await MovableAsync(text);
        if (!item.HasAttribute("data-resizable"))
        {
            throw new InvalidOperationException(SchedulerMarks.CantResize(text));
        }

        var date = SchedulerMarks.Date(item.GetAttribute("data-start"));
        await ReportAsync(text, item, date, Number(item, "data-start-slot"),
            SchedulerMarks.Grow(date, Number(item, "data-end-slot"), end, Slots), "keyboard", scope);
    }

    /// <summary>Drags the first event shown with this text to start in the slot that holds <paramref name="start"/>,
    /// as <see cref="MoveAsync(string, DateTime)"/> moves it, but reported as a mouse drop there, with the input
    /// <c>pointer</c>. The checks along the way aren't made; <c>CanMove</c> is asked once, at the drop.</summary>
    public Task DragAsync(string text, DateTime start) => MoveAsync(text, start, "pointer", null);

    /// <summary>Drags the event as <see cref="DragAsync(string, DateTime)"/> does, for an occurrence of a recurring
    /// series, then answers the scheduler's question of which events change with <paramref name="scope"/>, choosing it
    /// and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in <c>Scope</c>.</summary>
    public Task DragAsync(string text, DateTime start, RecurrenceScope scope) =>
        MoveAsync(text, start, "pointer", scope);

    /// <summary>Drags the first event shown with this text to <paramref name="date"/>, as
    /// <see cref="MoveAsync(string, DateOnly)"/> moves it, but reported as a mouse drop there, with the input
    /// <c>pointer</c>. The checks along the way aren't made; <c>CanMove</c> is asked once, at the drop.</summary>
    public Task DragAsync(string text, DateOnly date) => MoveAsync(text, date, "pointer", null);

    /// <summary>Drags the event as <see cref="DragAsync(string, DateOnly)"/> does, for an occurrence of a recurring
    /// series, then answers the scheduler's question of which events change with <paramref name="scope"/>, choosing it
    /// and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in <c>Scope</c>.</summary>
    public Task DragAsync(string text, DateOnly date, RecurrenceScope scope) =>
        MoveAsync(text, date, "pointer", scope);

    /// <summary>Moves the first event shown with this text to the resource with this name, keeping its times, as a
    /// keyboard user picking it up with Space, moving it with Up or Down Arrow in the timeline, or Left or Right Arrow
    /// between resource columns, and dropping it with Enter would; it asks <c>CanMove</c> and raises <c>OnMove</c> with
    /// the new <c>ResourceKey</c>. The resource must be drawn. A view without resources throws, as does an event that
    /// can't move or is on that resource already. In the timeline, an event that isn't drawn is drawn first, as
    /// <see cref="OpenEventAsync(string)"/> draws it.</summary>
    public Task MoveToResourceAsync(string text, string resource) =>
        MoveToResourceAsync(text, resource, "keyboard", null);

    /// <summary>Moves the event as <see cref="MoveToResourceAsync(string, string)"/> does, for an occurrence of a
    /// recurring series, then answers the scheduler's question of which events change with <paramref name="scope"/>,
    /// choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in
    /// <c>Scope</c>.</summary>
    public Task MoveToResourceAsync(string text, string resource, RecurrenceScope scope) =>
        MoveToResourceAsync(text, resource, "keyboard", scope);

    /// <summary>Drags the first event shown with this text to the resource with this name, as
    /// <see cref="MoveToResourceAsync(string, string)"/> moves it, but reported as a mouse drop there, with the input
    /// <c>pointer</c>.</summary>
    public Task DragToResourceAsync(string text, string resource) =>
        MoveToResourceAsync(text, resource, "pointer", null);

    /// <summary>Drags the event as <see cref="DragToResourceAsync(string, string)"/> does, for an occurrence of a
    /// recurring series, then answers the scheduler's question of which events change with <paramref name="scope"/>,
    /// choosing it and pressing OK as a user would. <c>CanMove</c> and <c>OnMove</c> get the answer in
    /// <c>Scope</c>.</summary>
    public Task DragToResourceAsync(string text, string resource, RecurrenceScope scope) =>
        MoveToResourceAsync(text, resource, "pointer", scope);

    private async Task MoveToResourceAsync(string text, string resource, string input, RecurrenceScope? scope)
    {
        var item = await MovableAsync(text);
        var place = ResourcePlace(resource);
        var current = item.Closest("[data-resource]")?.GetAttribute("data-resource");
        if (current == place.ToString(CultureInfo.InvariantCulture))
        {
            throw new InvalidOperationException(SchedulerMarks.Unchanged(text));
        }

        await DropAsync(text, item, scope, scheduler => scheduler.OnMove(item.GetAttribute("data-key")!,
            SchedulerMarks.Date(item.GetAttribute("data-start")), Number(item, "data-start-slot"), 0, place, input));
    }

    // The place among the scheduler's resources of the one with this name, read from its drawn header.
    private int ResourcePlace(string name)
    {
        var headers = _find().QuerySelectorAll(SchedulerMarks.Resources);
        if (headers.Length == 0)
        {
            throw new InvalidOperationException(SchedulerMarks.NoResources);
        }

        var header = headers.FirstOrDefault(each => each.TextContent.Trim() == name)
            ?? throw new InvalidOperationException(SchedulerMarks.NoResource(name));
        return Number(header, "data-resource");
    }

    private int Slots => int.Parse(_find().QuerySelector("[role=grid]")!.GetAttribute("data-slots")!,
        CultureInfo.InvariantCulture);

    private async Task MoveAsync(string text, DateTime start, string input, RecurrenceScope? scope)
    {
        ThrowUnlessTimes(SchedulerMarks.DaysInMonth);
        var item = await MovableAsync(text);
        if (Number(item, "data-start-slot") < 0)
        {
            throw new InvalidOperationException(SchedulerMarks.AllDayByDays);
        }

        await ReportAsync(text, item, DateOnly.FromDateTime(start), SchedulerMarks.Slot(start, Slots), 0, input,
            scope);
    }

    // A move by days keeps the slot the event starts in, as the Left and Right Arrow keys do.
    private async Task MoveAsync(string text, DateOnly date, string input, RecurrenceScope? scope)
    {
        if (View == SchedulerView.Agenda)
        {
            throw new InvalidOperationException(SchedulerMarks.NoMovesInAgenda);
        }

        var item = await MovableAsync(text);
        await ReportAsync(text, item, date, Number(item, "data-start-slot"), 0, input, scope);
    }

    private void ThrowUnlessTimes(string inMonth)
    {
        if (View is SchedulerView.Month or SchedulerView.Agenda)
        {
            throw new InvalidOperationException(View == SchedulerView.Month ? inMonth : SchedulerMarks.NoMovesInAgenda);
        }
    }

    private async Task<IElement> MovableAsync(string text)
    {
        await ShowEventAsync(text);
        var item = _find().QuerySelectorAll(SchedulerMarks.Starts)
            .FirstOrDefault(each => each.GetAttribute("data-text") == text)
            ?? throw new InvalidOperationException($"No event shown reads \"{text}\".");
        return item.HasAttribute("data-movable") ? item
            : throw new InvalidOperationException(SchedulerMarks.CantMove(text));
    }

    private static int Number(IElement item, string attribute) =>
        int.Parse(item.GetAttribute(attribute)!, CultureInfo.InvariantCulture);

    private async Task ReportAsync(string text, IElement item, DateOnly date, int slot, int grow, string input,
        RecurrenceScope? scope)
    {
        if (!Days.Contains(date))
        {
            throw new InvalidOperationException(SchedulerMarks.NotShown(date));
        }

        if (date == SchedulerMarks.Date(item.GetAttribute("data-start")) && slot == Number(item, "data-start-slot")
            && grow == 0)
        {
            throw new InvalidOperationException(SchedulerMarks.Unchanged(text));
        }

        await DropAsync(text, item, scope,
            scheduler => scheduler.OnMove(item.GetAttribute("data-key")!, date, slot, grow, -1, input));
    }

    // A recurring event's move asks which events of its series it changes, which the scope answers.
    private Task DropAsync(string text, IElement item, RecurrenceScope? scope, Func<SchedulerEvents, Task> drop)
    {
        var recurring = item.HasAttribute("data-recurring");
        if (recurring != scope.HasValue)
        {
            throw new InvalidOperationException(recurring ? SchedulerMarks.ScopeNeeded(text)
                : SchedulerMarks.NotRecurring(text));
        }

        var scheduler = _scripts.Scheduler(_find().GetAttribute("aria-label"));
        return scope is { } chosen ? _scripts.AnswerScopeAsync(chosen, () => drop(scheduler))
            : _scripts.InvokeAsync(() => drop(scheduler));
    }
}

/// <summary>A <c>TbRecurrenceEditor</c>, found by its label. Its fields are found by their place in the editor, so the
/// methods work in any language.</summary>
public sealed class TbRecurrenceEditorDriver : TbFieldDriver
{
    private const string ReadOnlyError = "This editor is read-only, so its choices can't be changed.";
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbRecurrenceEditorDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll,
        ScriptCalls scripts) : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The rule the editor holds, as an RRULE such as <c>FREQ=WEEKLY;BYDAY=MO,WE</c>, which
    /// <c>Recurrence.Parse</c> reads, or null for an event that doesn't repeat.</summary>
    public string? Rule => _find().GetAttribute("data-rule") is { Length: > 0 } rule ? rule : null;

    /// <summary>The fields inside the editor, found by their labels, for what the methods here don't cover:
    /// <c>Fields.Select("Repeats").Options</c>.</summary>
    public TrailblazorMarkup Fields => new TrailblazorMarkup(_findAll, _scripts).Within(_find);

    /// <summary>Chooses how often the event repeats in the editor's first list, or "Doesn't repeat" for null.</summary>
    public Task SetFrequencyAsync(RecurrenceFrequency? frequency) =>
        ChooseAsync("frequency", frequency is { } chosen ? (int)chosen + 1 : 0);

    /// <summary>Enters the interval: how many days, weeks, months or years apart the event repeats.</summary>
    public Task SetIntervalAsync(int interval) =>
        Number("interval").EnterAsync(interval.ToString(CultureInfo.InvariantCulture));

    /// <summary>Presses and releases a weekly rule's weekday buttons so that these days, and only these, are pressed.
    /// </summary>
    public async Task SetWeekdaysAsync(params DayOfWeek[] days)
    {
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            var button = Part("weekdays").QuerySelector($"[data-day={RecurrenceDay.Codes[(int)day]}]")!;
            if ((button.GetAttribute("aria-pressed") == "true") != days.Contains(day))
            {
                Choices.ThrowIfLocked(button);
                if (button.GetAttribute("aria-disabled") == "true")
                {
                    throw new InvalidOperationException(ReadOnlyError);
                }

                await button.ClickAsync(new MouseEventArgs { Detail = 1 });
            }
        }
    }

    /// <summary>Makes a monthly rule repeat on this day of the month, 1 to 31, or -1 for the month's last day.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="day"/> is none of those.</exception>
    public async Task SetMonthDayAsync(int day)
    {
        if (day is not (>= 1 and <= 31 or -1))
        {
            throw new ArgumentOutOfRangeException(nameof(day), day, "A day of the month is 1 to 31, or -1 for the last.");
        }

        await ChooseRadioAsync("monthly", 0);
        await ChooseAsync("month-day", day < 0 ? 31 : day - 1);
    }

    /// <summary>Makes a monthly rule repeat on a weekday of the month, such as the third Tuesday: a
    /// <paramref name="week"/> of 1 to 4, or -1 for the month's last such weekday.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="week"/> is none of those.</exception>
    public async Task SetWeekdayOfMonthAsync(int week, DayOfWeek day)
    {
        if (week is not (>= 1 and <= 4 or -1))
        {
            throw new ArgumentOutOfRangeException(nameof(week), week, "A week of the month is 1 to 4, or -1 for the last.");
        }

        await ChooseRadioAsync("monthly", 1);
        await ChooseAsync("week", week < 0 ? 4 : week - 1);
        var first = int.Parse(_find().GetAttribute("data-first-day")!, CultureInfo.InvariantCulture);
        await ChooseAsync("weekday", ((int)day - first + 7) % 7);
    }

    /// <summary>Makes the series go on with no end.</summary>
    public Task EndNeverAsync() => ChooseRadioAsync("ends", 0);

    /// <summary>Makes the series end after this many occurrences.</summary>
    public async Task EndAfterAsync(int count)
    {
        await ChooseRadioAsync("ends", 1);
        await Number("count").EnterAsync(count.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Makes the series end on this date, the last an occurrence may fall on.</summary>
    public async Task EndOnAsync(DateOnly date)
    {
        await ChooseRadioAsync("ends", 2);
        await new TbDatePickerDriver(() => Part("until").QuerySelector("input[data-part=input]")!).ChooseAsync(date);
    }

    private IElement Part(string part) => _find().QuerySelector($"[data-part={part}]")
        ?? throw new InvalidOperationException($"The recurrence editor shows no \"{LabelOf(part)}\" field for the "
            + "rule it holds.");

    // The field's label as the editor shows it in English, which names it in an error better than its data part.
    private static string LabelOf(string part) => part switch
    {
        "weekdays" or "monthly" => "Repeat on",
        "month-day" => "Day",
        "week" => "Week",
        "weekday" => "Weekday",
        "ends" => "Ends",
        "count" => "Number of times",
        "until" => "End date",
        "interval" => "Every",
        _ => "Repeats",
    };

    private TbNumberFieldDriver Number(string part) =>
        new(() => Part(part).QuerySelector("input[data-part=input]")!);

    private async Task ChooseAsync(string part, int index)
    {
        var select = new TbSelectDriver(() => Part(part).QuerySelector("[role=combobox]")!, _findAll, _scripts);
        await select.ChooseAsync(select.Options[index]);
    }

    private async Task ChooseRadioAsync(string part, int index)
    {
        var group = Part(part);
        if (group.GetAttribute("aria-readonly") == "true")
        {
            throw new InvalidOperationException(ReadOnlyError);
        }

        var input = group.QuerySelectorAll("[data-part=options] input[type=radio]")[index];
        Choices.ThrowIfLocked(input);
        if (!input.HasAttribute("checked"))
        {
            await input.ChangeAsync(new ChangeEventArgs());
        }
    }
}
