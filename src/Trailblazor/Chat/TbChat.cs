using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A conversation: messages from several people, who is typing, files sent with messages, replies that stream
/// in, and a box to write and send a message. Screen readers and keyboards get the WAI-ARIA feed pattern: Page Down and
/// Page Up move between messages, and new messages from others are read out.</summary>
public partial class TbChat
{
    private string Id => field ??= $"tb-chat-{ElementIds.For(Services).Next()}";
    private readonly List<IBrowserFile> _files = [];
    // Why the last choice's other files were left out.
    private IReadOnlyList<string> _rejected = [];
    // Streamed replies still arriving, read out once they end.
    private readonly HashSet<string> _streaming = [];
    private readonly Dictionary<string, (string Text, string Html, string Plain)> _markdown = [];
    // Each message's status when the chat last drew, so a failure is read out once, as it happens.
    private Dictionary<string, ChatMessageStatus> _statuses = [];
    // Failed messages whose retry the app is still handling, so a second press doesn't send one twice.
    private readonly HashSet<string> _retrying = [];
    // Messages whose Retry was pressed; once one leaves Failed its button goes, so focus moves to the message.
    private readonly HashSet<string> _retried = [];
    // Who was typing at the last render, and whose typing was read out since their last message.
    private HashSet<string> _typing = [];
    private readonly HashSet<string> _typingSaid = [];
    private string? _focusMessage;
    // The newest message the chat has seen; only messages after it are news, not history loaded before it.
    private string? _newest;
    private bool _listened;
    private bool _sending;
    private ElementReference _root;
    private ElementReference _input;
    private bool _focusInput;
    // Set once the script has attached; the feed's keys, Enter to send and keeping the newest message in view work
    // from then on, and data-ready says so.
    private IJSObjectReference? _handle;
    private DotNetObjectReference<ChatEvents>? _events;
    private bool _loadingOlder;
    private string _draft = "";
    // The Draft the app gave last, so the box changes only when the app gives another.
    private string? _givenDraft;
    private int _commits;
    // The changes of the box's text whose DraftChanged has finished, shown as data-text-commits.
    private int _textCommits;
    // The choices of files taken in, shown as data-file-commits.
    private int _fileCommits;
    private bool _disposed;

    /// <summary>Names the conversation for screen readers, such as "Trip planning". Required.</summary>
    [Parameter, EditorRequired]
    public string AriaLabel { get; set; } = "";

    /// <summary>The messages, oldest first. A message added after the newest is read out when it's from someone else,
    /// and a streaming one when it stops streaming; older ones added ahead of the first aren't.</summary>
    [Parameter]
    public IReadOnlyList<ChatMessage> Messages { get; set; } = [];

    /// <summary>The user's own <see cref="ChatAuthor.Id"/>. Their messages sit at the end of the line, and aren't read
    /// out.</summary>
    [Parameter]
    public string? CurrentAuthorId { get; set; }

    /// <summary>The people typing now, named under the messages. When someone starts, screen readers hear who is
    /// typing, and not again for them until a message of theirs arrives. Leave out the user.</summary>
    [Parameter]
    public IReadOnlyList<ChatAuthor> TypingAuthors { get; set; } = [];

    /// <summary>Draws a message's body in place of its <see cref="ChatMessage.Text"/>, such as for formatted text.
    /// </summary>
    [Parameter]
    public RenderFragment<ChatMessage>? MessageTemplate { get; set; }

    /// <summary>Shown at the end of each message, under its text, files and status, such as a
    /// <see cref="TbCopyButton"/> or buttons to rate a reply. It isn't read out with a new message.</summary>
    [Parameter]
    public RenderFragment<ChatMessage>? MessageEndTemplate { get; set; }

    /// <summary>Shown in place of the messages while there are none, such as a <see cref="TbEmptyState"/> that says
    /// what an assistant can help with. While <see cref="HasOlder"/> is set there are messages to come, so it doesn't
    /// show.</summary>
    [Parameter]
    public RenderFragment? EmptyContent { get; set; }

    /// <summary>The text in the box. Bind it with <c>@bind-Draft</c> to keep an unsent message for each conversation,
    /// put text in the box for the user to finish, or hear that they're typing. Sending clears it. Left out, the chat
    /// keeps the text itself.</summary>
    [Parameter]
    public string? Draft { get; set; }

    /// <summary>Raised with the box's text at each change the user makes to it, and with an empty string as they send
    /// it.</summary>
    [Parameter]
    public EventCallback<string> DraftChanged { get; set; }

    /// <summary>Content beside the box, before the attach and send buttons, such as a <see cref="TbSpeechToText"/>.
    /// </summary>
    [Parameter]
    public RenderFragment? ComposerEnd { get; set; }

    /// <summary>Raised, and awaited, when the user sends what they wrote, by pressing Enter or the send button. The
    /// box and the chosen files clear as soon as it's raised, and the user can't send or attach again until it has run.
    /// Shift+Enter starts a new line instead.</summary>
    [Parameter]
    public EventCallback<ChatSend> OnSend { get; set; }

    /// <summary>Raised when the user presses Stop, such as to cancel a reply being written. With a handler, the send
    /// button turns into Stop while any message has <see cref="ChatMessage.IsStreaming"/> set, and Enter doesn't send
    /// meanwhile. So that focus on the button stays put, an empty box or a send in progress then doesn't turn it off;
    /// sending nothing does nothing. Without a handler, the send button stays.</summary>
    [Parameter]
    public EventCallback OnStop { get; set; }

    /// <summary>Raised with a message whose <see cref="ChatMessage.Status"/> is
    /// <see cref="ChatMessageStatus.Failed"/> when the user presses its Retry button, which shows only with this set.
    /// Send it again and update its status.</summary>
    [Parameter]
    public EventCallback<ChatMessage> OnRetry { get; set; }

    /// <summary>Raised, and awaited, while <see cref="HasOlder"/> is set and the reader is within half the feed's
    /// height of its top: as they scroll there, as the chat opens or <see cref="HasOlder"/> turns on with them already
    /// there, or as they press Page Up on the first message. Put the older messages at the start of
    /// <see cref="Messages"/>: they aren't read out, the view stays on the message the reader was on, and focus stays
    /// where it was. Until it has run, a spinner shows over the top of the messages and the feed is <c>aria-busy</c>. One
    /// load runs at a time. A load that added messages is followed by another while the reader is still near the top,
    /// until the feed fills or <see cref="HasOlder"/> turns off; one that added none, as when it failed, waits for the
    /// reader to scroll or press Page Up again.</summary>
    [Parameter]
    public EventCallback OnLoadOlder { get; set; }

    /// <summary>Whether messages older than the first in <see cref="Messages"/> can be loaded with
    /// <see cref="OnLoadOlder"/>. Turn it off once the conversation's start has loaded. Off by default.</summary>
    [Parameter]
    public bool HasOlder { get; set; }

    /// <summary>Quick replies shown as buttons above the box, with the composer, such as "Yes, book it". Picking one
    /// raises <see cref="OnSuggestion"/>, or without a handler sends its text as a message through <see cref="OnSend"/>;
    /// those sends wait, as Enter's do, while a message is being sent or Stop shows, and the buttons are off
    /// meanwhile.</summary>
    [Parameter]
    public IReadOnlyList<string> Suggestions { get; set; } = [];

    /// <summary>Raised with a suggestion's text when the user picks it, in place of sending it.</summary>
    [Parameter]
    public EventCallback<string> OnSuggestion { get; set; }

    /// <summary>Shows the box to write a message, with its send button and any <see cref="Suggestions"/>. On by default;
    /// turn it off for a chat people only read.</summary>
    [Parameter]
    public bool ShowComposer { get; set; } = true;

    /// <summary>Shows each <see cref="ChatAuthor.Avatar"/>, or the author's initials, beside the first of each run of
    /// messages someone else sends in a row on one day. The user's own messages show none. Off by default.</summary>
    [Parameter]
    public bool ShowAvatars { get; set; }

    /// <summary>Shows a button that chooses files to send with a message, and takes files pasted into the box or
    /// dropped on the chat. Each choice adds to the files already chosen. A file already chosen, or one that
    /// <see cref="Accept"/>, <see cref="MaxFileSize"/> or <see cref="MaxFiles"/> doesn't allow, is left out with a
    /// message that says why. Off by default.</summary>
    [Parameter]
    public bool AllowAttachments { get; set; }

    /// <summary>The file types to take as attachments, as an input's <c>accept</c> attribute lists them, such as
    /// <c>.pdf,image/*</c>. Without it, the chat takes any type.</summary>
    [Parameter]
    public string? Accept { get; set; }

    /// <summary>The largest attachment, in bytes, the chat takes. Defaults to 512,000 (512 KB), the size
    /// <c>OpenReadStream</c> reads by default, so for larger files raise both this and the <c>maxAllowedSize</c> you
    /// pass to <c>OpenReadStream</c>.</summary>
    [Parameter]
    public long MaxFileSize { get; set; } = 512_000;

    /// <summary>The most files a message takes. Without it, there is no limit.</summary>
    [Parameter]
    public int? MaxFiles { get; set; }

    /// <summary>Text shown in the empty box, such as "Write to the group".</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Turns the box and its buttons off, such as while the app is offline.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The time zone each message's time and day show in. Left null, it uses a <see cref="TimeZoneInfo"/>
    /// cascaded around the chat, then <see cref="TimeSettings.TimeZone"/>, then the <see cref="TimeProvider"/>'s local
    /// zone, which on Blazor Server is the server's.</summary>
    [Parameter]
    public TimeZoneInfo? TimeZone { get; set; }

    [CascadingParameter]
    private TimeZoneInfo? CascadedTimeZone { get; set; }

    /// <summary>Replaces the words the chat shows and says to screen readers.</summary>
    [Parameter]
    public ChatLabels Labels { get; set; } = new();

    /// <summary>A label this chat's use is counted under, such as <c>"support"</c>, so the app can see how people use
    /// it through the <c>Trailblazor</c> meter: counted in <c>trailblazor.control.shown</c> when it first renders, and
    /// in <c>trailblazor.control.used</c> each time a message is sent, Stop or Retry is pressed or a suggestion is
    /// picked.
    /// Nothing the user writes or picks is recorded.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IAnnouncer Announcer { get; set; } = default!;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    private ControlTelemetry Telemetry => field ??= new(Services, GetType());

    private string Text(string? given, string key) => given ?? Localizer[key];

    private string HtmlOf(ChatMessage message) => Markdown(message).Html;

    // Screen readers hear a Markdown message's words, not its marks.
    private string Spoken(ChatMessage message) => message.IsMarkdown ? Markdown(message).Plain : message.Text;

    // Images stay out: showing one would tell its host that the message was read.
    private static readonly RichTextSchema MarkdownSchema = RichTextSchema.Default with
    {
        Blocks = RichTextSchema.Default.Blocks | RichTextBlocks.Tables | RichTextBlocks.CodeBlocks,
    };

    // A streaming reply renders again with each update, so each message's HTML and plain text are kept until its text
    // changes. A link opens in a new tab, as an attachment does, so following it doesn't lose the conversation.
    private (string Text, string Html, string Plain) Markdown(ChatMessage message)
    {
        if (!_markdown.TryGetValue(message.Id, out var kept) || kept.Text != message.Text)
        {
            var document = RichTextDocument.FromMarkdown(message.Text, MarkdownSchema);
            var html = document
                .ToShownHtml(Text(Labels.Code, TbStrings.RichTextEditorCode),
                    Text(Labels.Table, TbStrings.RichTextEditorTable))
                .Replace("<a href=\"", "<a target=\"_blank\" rel=\"noopener noreferrer\" href=\"",
                    StringComparison.Ordinal);
            kept = (message.Text, html, document.ToPlainText());
            _markdown[message.Id] = kept;
        }

        return kept;
    }

    private TimeZoneInfo Zone => ShownTime.Zone(TimeZone, CascadedTimeZone, Services);

    private static string Time(DateTimeOffset sent, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(sent, zone).ToString("t", CultureInfo.CurrentCulture);

    private static DateOnly DayOf(DateTimeOffset sent, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(sent, zone).DateTime);

    private static string DayText(DateOnly day) => day.ToString("D", CultureInfo.CurrentCulture);

    private string? TypingText => TypingAuthors.Count switch
    {
        0 => null,
        1 => Format(Text(Labels.Typing, TbStrings.ChatTyping), TypingAuthors[0].Name),
        _ => Format(Text(Labels.TypingMany, TbStrings.ChatTypingMany),
            string.Join(", ", TypingAuthors.SkipLast(1).Select(author => author.Name)), TypingAuthors[^1].Name),
    };

    private static string Format(string format, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, format, args);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(AriaLabel))
        {
            throw new InvalidOperationException($"{nameof(TbChat)} needs an {nameof(AriaLabel)}.");
        }

        if (Draft != _givenDraft)
        {
            _givenDraft = Draft;
            _draft = Draft ?? "";
        }

        // A chat that shows another conversation forgets the messages it no longer has.
        if (_markdown.Count > 0)
        {
            var ids = Messages.Select(message => message.Id).ToHashSet();
            foreach (var gone in _markdown.Keys.Where(id => !ids.Contains(id)).ToList())
            {
                _markdown.Remove(gone);
            }
        }

        // What's there when the chat first draws, and older messages loaded before the newest, are history. When the
        // chat had none, only the newest of what arrives can be news, so a history loaded late isn't read out whole, and
        // none of it is while OnLoadOlder runs.
        var newest = _newest is null ? -1 : Messages.Select(message => message.Id).ToList().IndexOf(_newest);
        var another = Messages.Count > 0 && _newest is not null && newest < 0;
        if (another)
        {
            _typingSaid.Clear();
        }

        var start = !_listened || another ? Messages.Count
            : _newest is null ? Messages.Count - (_loadingOlder ? 0 : 1) : newest + 1;
        // A failure is news when a message the chat already had turns to it, or a new message arrives with it.
        var failed = false;
        Dictionary<string, ChatMessageStatus> statuses = [];
        for (var at = 0; at < Messages.Count; at++)
        {
            var message = Messages[at];
            var news = at >= start;
            statuses[message.Id] = message.Status;
            if (message.Status != ChatMessageStatus.Failed && _retried.Remove(message.Id))
            {
                _focusMessage = message.Id;
            }

            if (news)
            {
                _typingSaid.Remove(message.Author.Id);
            }

            failed |= message.Status == ChatMessageStatus.Failed
                && (_statuses.TryGetValue(message.Id, out var was) ? was != ChatMessageStatus.Failed : news);
            if (message.IsStreaming)
            {
                if (news)
                {
                    _streaming.Add(message.Id);
                }
            }
            else if ((news || _streaming.Remove(message.Id)) && message.Author.Id != CurrentAuthorId)
            {
                Announcer.Polite($"{message.Author.Name}: {Spoken(message)}");
            }
        }

        if (failed)
        {
            Announcer.Polite(Text(Labels.SendFailed, TbStrings.ChatSendFailed));
        }

        AnnounceTyping(news: _listened && !another);
        _statuses = statuses;
        _newest = Messages.Count > 0 ? Messages[^1].Id : _newest;
        _listened = true;
    }

    // Typing stops and starts often, so each person's is read out once, then not again until a message of theirs
    // arrives. Someone still shown as typing when it arrives hasn't started again.
    private void AnnounceTyping(bool news)
    {
        var started = false;
        foreach (var author in TypingAuthors)
        {
            started |= !_typing.Contains(author.Id) && _typingSaid.Add(author.Id);
        }

        _typing = [.. TypingAuthors.Select(author => author.Id)];
        if (started && news)
        {
            Announcer.Polite(TypingText!);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            Telemetry.Rendered(TelemetryName);
        }

        if (_focusInput)
        {
            _focusInput = false;
            await _input.FocusAsync();
        }

        if (_focusMessage is { } retried && _handle is not null)
        {
            _focusMessage = null;
            await _handle.InvokeVoidAsync("focusMessage", retried);
        }

        if (!firstRender || !RendererInfo.IsInteractive)
        {
            return;
        }

        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/chat.js");
            if (_disposed)
            {
                return;
            }

            _events = DotNetObjectReference.Create(new ChatEvents(DispatchExceptionAsync, FeedId, LoadOlderAsync));
            var handle = await module.InvokeAsync<IJSObjectReference?>("createChat", _root, _events);
            if (_disposed && handle is not null)
            {
                await handle.DisposeHandleAsync();
                return;
            }

            _handle = handle;
            StateHasChanged();
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the chat went with it.
        }
    }

    /// <summary>Moves focus to the box, such as when a support chat opens from a button. A <see cref="Disabled"/> box
    /// doesn't take it. Throws while <see cref="ShowComposer"/> is off.</summary>
    /// <param name="preventScroll">Whether to keep the page from scrolling the box into view.</param>
    public ValueTask FocusAsync(bool preventScroll = false) => ShowComposer ? _input.FocusAsync(preventScroll)
        : throw new InvalidOperationException(
            $"This {nameof(TbChat)} has no box to focus: {nameof(ShowComposer)} is off.");

    // Built in C# for SetUpdatesAttributeName("value"), so a render for an earlier keystroke can't drop fast-typed
    // characters, and so the handler stays the same across renders.
    private RenderFragment Box => builder =>
    {
        builder.OpenElement(0, "textarea");
        builder.AddAttribute(1, "data-part", "input");
        builder.AddAttribute(2, "aria-label", Text(Labels.Message, TbStrings.ChatMessage));
        builder.AddAttribute(3, "rows", 1);
        builder.AddAttribute(4, "placeholder", Placeholder);
        builder.AddAttribute(5, "disabled", Disabled);
        builder.AddAttribute(6, "class", "tb-chat__input tb-free-text");
        builder.AddAttribute(7, "data-text-commits", RendererInfo.IsInteractive ? _textCommits : null);
        builder.AddAttribute(8, "value", _draft);
        builder.AddAttribute(9, "oninput", EventCallback.Factory.Create<ChangeEventArgs>(this, TypeAsync));
        builder.SetUpdatesAttributeName("value");
        builder.AddElementReferenceCapture(10, input => _input = input);
        builder.CloseElement();
    };

    // The chip group moves focus to the next attachment; once the last one goes, the group goes with it.
    private void RemoveFile(IBrowserFile file)
    {
        _files.Remove(file);
        _focusInput = _files.Count == 0;
    }

    // The library's own file input, which the testing helpers know to look for; C#, since it's internal.
    private RenderFragment Files => builder =>
    {
        builder.OpenComponent<ListeningInputFile>(0);
        builder.AddComponentParameter(1, nameof(InputFile.OnChange),
            EventCallback.Factory.Create<InputFileChangeEventArgs>(this, Choose));
        builder.AddAttribute(2, "id", $"{Id}-files");
        builder.AddAttribute(3, "multiple", true);
        // A choice made after a send makes the browser forget the files sent, which OnSend may still be reading.
        builder.AddAttribute(4, "disabled", Disabled || _sending);
        builder.AddAttribute(5, "class", "tb-visually-hidden");
        builder.AddAttribute(6, "accept", Accept);
        builder.AddAttribute(7, "aria-describedby", _rejected.Count > 0 ? RejectedId : null);
        // file-upload.js hands this input the files dropped on the chat around it.
        builder.AddAttribute(8, "data-drop-target", $".tb-chat:has(> #{FeedId})");
        builder.AddAttribute(9, "data-file-commits", RendererInfo.IsInteractive ? _fileCommits : null);
        builder.CloseComponent();
    };

    private async Task TypeAsync(ChangeEventArgs args)
    {
        _draft = args.Value as string ?? "";
        try
        {
            await DraftChanged.InvokeAsync(_draft);
        }
        finally
        {
            _textCommits++;
        }
    }

    private void Choose(InputFileChangeEventArgs args)
    {
        _fileCommits++;
        // .NET 11 reports a canceled picker as a choice of no files.
        if (args.FileCount == 0)
        {
            return;
        }

        var choice = new FileLimits(Accept, MaxFileSize, MaxFiles ?? int.MaxValue, Labels.Files, Localizer)
            .Check(args, kept: _files);
        _files.AddRange(choice.Files);
        _rejected = choice.Rejected;
        Announcer.Polite(choice.Announcement);
    }

    private string RejectedId => $"{Id}-rejected";

    private string FeedId => $"{Id}-messages";

    private bool CanLoadOlder => HasOlder && OnLoadOlder.HasDelegate;

    private bool IsFeed => Messages.Count > 0 || _loadingOlder;

    // The script asks as the reader nears the top; one load runs at a time, counted once it has run so a test can wait
    // for the app's answer.
    private async Task LoadOlderAsync()
    {
        if (_loadingOlder || !CanLoadOlder)
        {
            return;
        }

        _loadingOlder = true;
        StateHasChanged();
        try
        {
            await OnLoadOlder.InvokeAsync();
        }
        finally
        {
            _loadingOlder = false;
            _commits++;
            StateHasChanged();
        }
    }

    private bool Stoppable => OnStop.HasDelegate && Messages.Any(message => message.IsStreaming);

    // With OnStop, counts every press, refused or not, so a test can wait for the app's answer; a click on Send counts
    // as a refused Stop too, since the two are one button.
    private async Task StopAsync(MouseEventArgs args)
    {
        if (!OnStop.HasDelegate)
        {
            return;
        }

        try
        {
            if (Disabled || !Stoppable)
            {
                return;
            }

            Telemetry.Clicked(TelemetryName, args, "stop");
            await OnStop.InvokeAsync();
        }
        finally
        {
            _commits++;
        }
    }

    // Counts every press, so a test can wait for the app's answer.
    private async Task RetryAsync(ChatMessage message, MouseEventArgs args)
    {
        try
        {
            if (!Disabled && _retrying.Add(message.Id))
            {
                Telemetry.Clicked(TelemetryName, args, "retry");
                _retried.Add(message.Id);
                try
                {
                    await OnRetry.InvokeAsync(message);
                }
                finally
                {
                    _retrying.Remove(message.Id);
                }
            }
        }
        finally
        {
            _commits++;
        }
    }

    private string? StatusText(ChatMessageStatus status) => status switch
    {
        ChatMessageStatus.Sending => Text(Labels.Sending, TbStrings.ChatSending),
        ChatMessageStatus.Sent => Text(Labels.Sent, TbStrings.ChatSent),
        ChatMessageStatus.Failed => Text(Labels.NotSent, TbStrings.ChatNotSent),
        _ => null,
    };

    // Without OnSuggestion, a pick sends as if typed and sent, keeping whatever the box holds, and is counted only if
    // the send goes ahead.
    private bool SuggestionsWait => !OnSuggestion.HasDelegate && (_sending || Stoppable);

    private async Task SuggestAsync(string suggestion, MouseEventArgs args)
    {
        if (!OnSuggestion.HasDelegate)
        {
            await SendAsync(suggestion, fromBox: false, ControlTelemetry.InputOf(args));
            return;
        }

        Telemetry.Clicked(TelemetryName, args, "choose_suggestion");
        try
        {
            await OnSuggestion.InvokeAsync(suggestion);
        }
        finally
        {
            _commits++;
        }
    }

    // Counts every send, refused or not, once it's done, so a test can wait for the app's answer. The box clears at
    // once, so the user can write the next message, but a second send before the first has been handled is refused.
    private Task SendAsync() => SendAsync(_draft.Trim(), fromBox: true, input: null);

    private async Task SendAsync(string text, bool fromBox, string? input)
    {
        try
        {
            if (_sending || Disabled || Stoppable || (text.Length == 0 && (!fromBox || _files.Count == 0)))
            {
                return;
            }

            _sending = true;
            ChatSend send = new(text, fromBox ? [.. _files] : []);
            if (fromBox)
            {
                _draft = "";
                _files.Clear();
                _rejected = [];
                if (DraftChanged.HasDelegate)
                {
                    // An OnSend that puts the text back, such as while offline, gives the same Draft as before.
                    _givenDraft = "";
                }
            }
            else
            {
                Telemetry.Used(TelemetryName, "choose_suggestion", input);
            }

            Telemetry.Used(TelemetryName, "send", input);
            try
            {
                await Task.WhenAll(fromBox ? DraftChanged.InvokeAsync("") : Task.CompletedTask,
                    OnSend.InvokeAsync(send));
            }
            finally
            {
                _sending = false;
            }
        }
        finally
        {
            _commits++;
        }
    }

    /// <inheritdoc />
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
