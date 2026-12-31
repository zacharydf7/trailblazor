using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A box to write a prompt for a model, with suggestions, and the responses it streams back, newest first,
/// each with Copy, Retry and Insert. Enter generates, Shift+Enter starts a new line, and Escape stops a response while
/// it streams. Screen readers hear when a response starts, is ready, stops or fails. <see cref="Inline"/> makes it a
/// button in a text field, rich text editor or markdown editor that opens the prompt over the field's text, with the
/// suggestion shown beside the original to accept or reject.</summary>
public partial class TbAiPrompt
{
    private string Id => field ??= $"tb-ai-prompt-{ElementIds.For(Services).Next()}";
    // An inline prompt's button controls it by its id.
    private string? SectionId => GivenId ?? (Inline ? Id : null);
    // Newest first, each with a key that stays with it as newer ones are added above.
    private readonly List<(int Key, AiPromptOutput Output)> _outputs = [];
    private CancellationTokenSource? _generating;
    private ElementReference _root;
    private ElementReference _input;
    // Set once the script has attached and handles Enter (generate) and Escape (stop); data-ready says so.
    private IJSObjectReference? _handle;
    private string _draft = "";
    private int _keys;
    private int _commits;
    private bool _disposed;
    // An inline prompt's: whether it's open, what it works on, and the editor whose selection it opened against.
    private bool _open;
    private bool _shownOpen;
    private string _original = "";
    private IJSObjectReference? _editor;
    private IReadOnlyList<(string Text, WordChange Change)>? _changes;
    private DotNetObjectReference<AiPromptEvents>? _events;

    /// <summary>The prompt box's visible label, such as "Ask about this trail". It also names the whole prompt for
    /// screen readers, and an <see cref="Inline"/> prompt's button. Required.</summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    /// <summary>Generates a response to a prompt: the prompt in, the text out in chunks as the model streams them.
    /// Pass the token on to the model, so Stop ends the response at once. Required, except on an
    /// <see cref="Inline"/> prompt, which calls <see cref="Revise"/> instead.</summary>
    [Parameter]
    public Func<string, CancellationToken, IAsyncEnumerable<string>>? Generate { get; set; }

    /// <summary>Makes the prompt a button at the end of the <see cref="TbTextField{TValue}"/>,
    /// <see cref="TbRichTextEditor"/> or <see cref="TbMarkdownEditor"/> whose <c>End</c> it's in, which opens the
    /// prompt in a popover anchored under the field: under the selection in a rich text editor, or else under the
    /// field's box. <see cref="Revise"/> streams a suggestion for the field's text, or for a rich text editor's
    /// selection, shown beside it with the changed words marked. Accept puts it in place of that text, in a rich text
    /// editor as one step to undo, and Reject leaves the text as it was. Escape stops the suggestion while it streams,
    /// and closes the prompt otherwise.</summary>
    [Parameter]
    public bool Inline { get; set; }

    /// <summary>Generates an <see cref="Inline"/> prompt's suggestion: the prompt and the text it works on in, the
    /// new text out in chunks as the model streams them, as <see cref="Generate"/> does. Pass the token on to the
    /// model, so Stop ends the suggestion at once. Required on an inline prompt.</summary>
    [Parameter]
    public Func<AiPromptRequest, CancellationToken, IAsyncEnumerable<string>>? Revise { get; set; }

    /// <summary>Prompts to start from, shown as buttons that fill the box, so the user can change one before
    /// generating.</summary>
    [Parameter]
    public IReadOnlyList<string> Suggestions { get; set; } = [];

    /// <summary>Hint text in the empty prompt box.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Raised when the user inserts a response, such as into the document they're writing. Each response gets
    /// an Insert button only when this is set. An <see cref="Inline"/> prompt has Accept instead.</summary>
    [Parameter]
    public EventCallback<AiPromptOutput> OnInsert { get; set; }

    /// <summary>Shows a response's text, such as Markdown rendered to HTML. Without it, the text shows as it is. An
    /// <see cref="Inline"/> prompt shows its suggestion as text, with the changed words marked, and doesn't use it.
    /// </summary>
    [Parameter]
    public RenderFragment<AiPromptOutput>? OutputTemplate { get; set; }

    /// <summary>Turns off the prompt box, the suggestions and generating. A response already generating can still be
    /// stopped.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The words it shows and reads out, in place of the app's text for the <see cref="TbStrings"/> keys.
    /// </summary>
    [Parameter]
    public AiPromptLabels Labels { get; set; } = new();

    /// <summary>A label this prompt's use is counted under, such as <c>"trail-help"</c>, so the app can see how people
    /// use it through the <c>Trailblazor</c> meter: counted in <c>trailblazor.control.shown</c> when it first renders,
    /// and in <c>trailblazor.control.used</c> for each generate, retry, stop, copy, insert and suggestion, and an
    /// <see cref="Inline"/> prompt's open, accept and reject. A failed <see cref="Generate"/> or <see cref="Revise"/>
    /// counts in <c>trailblazor.control.failed</c>, and each call is traced and timed with the action
    /// <c>generate</c>. Nothing the user writes or the model returns is recorded.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IAnnouncer Announcer { get; set; } = default!;

    [Inject]
    private IBrowserService Browser { get; set; } = default!;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [CascadingParameter]
    private IAiPromptTarget? Target { get; set; }

    private ControlTelemetry Telemetry => field ??= new(Services, GetType());

    private bool Generating => _generating is not null;

    private string Text(string? given, string key) => given ?? Localizer[key];

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label))
        {
            throw new InvalidOperationException($"{nameof(TbAiPrompt)} needs a {nameof(Label)}.");
        }

        if (!Inline && Generate is null)
        {
            throw new InvalidOperationException($"{nameof(TbAiPrompt)} needs a {nameof(Generate)} function.");
        }

        if (Inline && Revise is null)
        {
            throw new InvalidOperationException($"An inline {nameof(TbAiPrompt)} needs a {nameof(Revise)} function.");
        }

        if (Inline && Target is null)
        {
            throw new InvalidOperationException($"An inline {nameof(TbAiPrompt)} goes in the End of a TbTextField, a "
                + $"{nameof(TbRichTextEditor)} or a {nameof(TbMarkdownEditor)}.");
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            if (firstRender)
            {
                Telemetry.Rendered(TelemetryName);
                await AttachAsync();
            }
            else if (_handle is not null && _open != _shownOpen)
            {
                _shownOpen = _open;
                await _handle.InvokeVoidAsync("setOpen", _open, _editor);
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the prompt went with it.
        }
    }

    private async Task AttachAsync()
    {
        var module = await Modules.ImportAsync("./_content/Trailblazor/ai-prompt.js");
        if (_disposed)
        {
            return;
        }

        _events = Inline
            ? DotNetObjectReference.Create(new AiPromptEvents(DispatchExceptionAsync, CloseFromScript)) : null;
        var handle = await module.InvokeAsync<IJSObjectReference?>("createAiPrompt", _root, _events);
        if (_disposed && handle is not null)
        {
            await handle.DisposeHandleAsync();
            return;
        }

        _handle = handle;
        StateHasChanged();
    }

    /// <summary>Moves focus to the prompt box. An <see cref="Inline"/> prompt that's closed opens first, as its button
    /// opens it, unless that button is off.</summary>
    /// <param name="preventScroll">Whether to keep the page from scrolling the box into view. A prompt that opens for
    /// this doesn't read it.</param>
    public async ValueTask FocusAsync(bool preventScroll = false)
    {
        if (Inline && !_open)
        {
            // Opening puts the focus in the box.
            await ToggleAsync(input: null);
            StateHasChanged();
            return;
        }

        await _input.FocusAsync(preventScroll);
    }

    // Built in C# for SetUpdatesAttributeName("value"), so a render for an earlier keystroke can't drop fast-typed
    // characters, and so the handler stays the same across renders.
    private RenderFragment Box => builder =>
    {
        builder.OpenElement(0, "textarea");
        builder.AddAttribute(1, "id", $"{Id}-input");
        builder.AddAttribute(2, "data-part", "input");
        builder.AddAttribute(3, "rows", 2);
        builder.AddAttribute(4, "placeholder", Placeholder);
        builder.AddAttribute(5, "disabled", Disabled);
        builder.AddAttribute(6, "class", "tb-ai-prompt__input tb-free-text");
        builder.AddAttribute(7, "value", _draft);
        builder.AddAttribute(8, "oninput", EventCallback.Factory.Create<ChangeEventArgs>(this, Type));
        builder.SetUpdatesAttributeName("value");
        builder.AddElementReferenceCapture(9, input => _input = input);
        builder.CloseElement();
    };

    private void Type(ChangeEventArgs args) => _draft = args.Value as string ?? "";

    private void Suggest(string suggestion, MouseEventArgs args)
    {
        _draft = suggestion;
        Telemetry.Clicked(TelemetryName, args, "choose_suggestion");
    }

    // Counts every submit, refused or not, once it's done, so a test can wait for the response.
    private async Task SubmitAsync()
    {
        var prompt = _draft.Trim();
        try
        {
            if (Generating || Disabled || prompt.Length == 0)
            {
                return;
            }

            _draft = "";
            // An inline prompt shows one suggestion, the latest.
            if (Inline)
            {
                _outputs.Clear();
                _changes = null;
            }

            _outputs.Insert(0, (_keys++, new(prompt, "", AiPromptStatus.Generating)));
            Telemetry.Used(TelemetryName, "generate");
            await RunAsync(0);
        }
        finally
        {
            _commits++;
        }
    }

    private async Task RetryAsync(int index, MouseEventArgs args)
    {
        try
        {
            if (Generating || Disabled)
            {
                return;
            }

            _outputs[index] = (_outputs[index].Key, new(_outputs[index].Output.Prompt, "", AiPromptStatus.Generating));
            Telemetry.Clicked(TelemetryName, args, "retry");
            await RunAsync(index);
        }
        finally
        {
            _commits++;
        }
    }

    // Streams one response into its place; nothing else can generate meanwhile, so the index stays put.
    private async Task RunAsync(int index)
    {
        using var generating = _generating = new CancellationTokenSource();
        var (key, output) = _outputs[index];
        var text = new StringBuilder();
        Announcer.Polite(Text(Labels.Generating, TbStrings.AiPromptGenerating));
        var call = Telemetry.StartCall(TelemetryName, "generate");
        try
        {
            var chunks = Inline ? Revise!(new(output.Prompt, _original), generating.Token)
                : Generate!(output.Prompt, generating.Token);
            await foreach (var chunk in chunks.WithCancellation(generating.Token))
            {
                // A model that doesn't watch the token still stops at its next chunk.
                generating.Token.ThrowIfCancellationRequested();
                text.Append(chunk);
                _outputs[index] = (key, output with { Text = text.ToString() });
                StateHasChanged();
            }

            call?.Finish("succeeded");
            _outputs[index] = (key, output with { Text = text.ToString(), Status = AiPromptStatus.Done });
            Announcer.Polite(Text(Labels.Done, TbStrings.AiPromptDone));
        }
        // A response the user stopped is marked Stopped, not Failed, even when the model reports the cancel its own
        // way; one cut short by the prompt going away isn't read out at all.
        catch (Exception) when (generating.IsCancellationRequested)
        {
            call?.Finish("canceled");
            if (_disposed)
            {
                return;
            }

            _outputs[index] = (key, output with { Text = text.ToString(), Status = AiPromptStatus.Stopped });
            Announcer.Polite(Text(Labels.Stopped, TbStrings.AiPromptStopped));
        }
        catch (Exception exception)
        {
            // Kept on the response rather than rethrown, which would end a Blazor Server circuit.
            call?.Finish("failed", failure: exception);
            Telemetry.Failed(TelemetryName, Label, "generate", exception);
            _outputs[index] = (key, output with
            {
                Text = text.ToString(), Status = AiPromptStatus.Failed, Error = exception,
            });
            Announcer.Polite(Text(Labels.Failed, TbStrings.AiPromptFailed));
        }
        finally
        {
            _generating = null;
            if (Inline)
            {
                _changes = WordChanges.Between(_original, _outputs[index].Output.Text);
            }
        }
    }

    private void StopIfGenerating(MouseEventArgs args)
    {
        if (_generating is null)
        {
            return;
        }

        Telemetry.Clicked(TelemetryName, args, "stop");
        _generating.Cancel();
    }

    private async Task CopyAsync(AiPromptOutput output, MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "copy");
        if (await Browser.CopyTextAsync(output.Text))
        {
            Announcer.Polite(Text(Labels.Copied, TbStrings.AiPromptCopied));
        }
    }

    private async Task InsertAsync(AiPromptOutput output, MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "insert");
        await OnInsert.InvokeAsync(output);
    }

    // The button is off while the field can't be changed, so a disabled or read-only field's text stays as it is.
    private bool TriggerDisabled => Disabled || !Target!.Revisable;

    private async Task ToggleAsync(string? input)
    {
        if (_open)
        {
            Close();
            return;
        }

        // A suggestion still ending after a close keeps the prompt from reopening until it has ended.
        if (TriggerDisabled || Generating)
        {
            return;
        }

        (_original, _editor) = await Target!.BeginRevisionAsync();
        _outputs.Clear();
        _changes = null;
        _draft = "";
        _open = true;
        Telemetry.Used(TelemetryName, "open", input);
    }

    private async Task AcceptAsync(MouseEventArgs args)
    {
        // A field turned disabled or read-only while the prompt was open keeps its text.
        if (!Target!.Revisable)
        {
            return;
        }

        // The field takes the focus first, so closing doesn't put it back on the button.
        await Target!.AcceptRevisionAsync(_outputs[0].Output.Text);
        Telemetry.Clicked(TelemetryName, args, "accept");
        Close();
    }

    private void Reject(MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "reject");
        Close();
    }

    // A suggestion still streaming stops as the prompt closes.
    private void Close()
    {
        _generating?.Cancel();
        _open = false;
    }

    private void CloseFromScript()
    {
        Close();
        StateHasChanged();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        _generating?.Cancel();
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _events?.Dispose();
    }
}
