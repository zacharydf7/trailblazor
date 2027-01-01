namespace Trailblazor;

/// <summary>The words a chat shows and says to screen readers.</summary>
public sealed record ChatLabels
{
    /// <summary>Names the box the user types in. Leave it null for the app's text for
    /// <see cref="TbStrings.ChatMessage"/>.</summary>
    public string? Message { get; init; }

    /// <summary>The send button's text. Leave it null for the app's text for <see cref="TbStrings.ChatSend"/>.
    /// </summary>
    public string? Send { get; init; }

    /// <summary>The text of the button that takes the send button's place while a reply streams, with
    /// <c>OnStop</c>. Leave it null for the app's text for <see cref="TbStrings.ChatStop"/>.</summary>
    public string? Stop { get; init; }

    /// <summary>Shown under a message being sent. Leave it null for the app's text for
    /// <see cref="TbStrings.ChatSending"/>.</summary>
    public string? Sending { get; init; }

    /// <summary>Shown under a message that was sent. Leave it null for the app's text for
    /// <see cref="TbStrings.ChatSent"/>.</summary>
    public string? Sent { get; init; }

    /// <summary>Shown under a message that wasn't sent. Leave it null for the app's text for
    /// <see cref="TbStrings.ChatNotSent"/>.</summary>
    public string? NotSent { get; init; }

    /// <summary>The text of the button that sends a failed message again, with <c>OnRetry</c>. Leave it null for the
    /// app's text for <see cref="TbStrings.ChatRetry"/>.</summary>
    public string? Retry { get; init; }

    /// <summary>Read out when a message fails to send. Leave it null for the app's text for
    /// <see cref="TbStrings.ChatSendFailed"/>.</summary>
    public string? SendFailed { get; init; }

    /// <summary>The attach button's text. Leave it null for the app's text for <see cref="TbStrings.ChatAttach"/>.
    /// </summary>
    public string? Attach { get; init; }

    /// <summary>Names the list of files chosen to send. Leave it null for the app's text for
    /// <see cref="TbStrings.ChatAttachments"/>.</summary>
    public string? Attachments { get; init; }

    /// <summary>What the chat says as files are chosen, pasted or dropped: how many were added, and why any were left
    /// out. These are a <see cref="TbFileUpload"/>'s labels; those for its other parts, such as <c>Zone</c> and
    /// <c>Remove</c>, do nothing here. Leave one null for the app's text.</summary>
    public FileUploadLabels Files { get; init; } = new();

    /// <summary>Names the group of <c>Suggestions</c>. Leave it null for the app's text for
    /// <see cref="TbStrings.ChatSuggestions"/>.</summary>
    public string? Suggestions { get; init; }

    /// <summary>Says that one person is typing, with <c>{0}</c> for their name. Leave it null for the app's text for
    /// <see cref="TbStrings.ChatTyping"/>.</summary>
    public string? Typing { get; init; }

    /// <summary>Says that several people are typing, with <c>{0}</c> for all but the last name and <c>{1}</c> for the
    /// last. Leave it null for the app's text for <see cref="TbStrings.ChatTypingMany"/>.</summary>
    public string? TypingMany { get; init; }

    /// <summary>Names a table that scrolls in a Markdown message. Leave it null for the app's text for
    /// <see cref="TbStrings.RichTextEditorTable"/>.</summary>
    public string? Table { get; init; }

    /// <summary>Names a block of code that scrolls in a Markdown message. Leave it null for the app's text for
    /// <see cref="TbStrings.RichTextEditorCode"/>.</summary>
    public string? Code { get; init; }

    /// <summary>The button that goes back to the newest message after scrolling up. Leave it null for the app's text
    /// for <see cref="TbStrings.ChatNewest"/>.</summary>
    public string? Newest { get; init; }

    /// <summary>Names the feed of messages inside the chat's region. Leave it null for the app's text for
    /// <see cref="TbStrings.ChatMessages"/>.</summary>
    public string? Messages { get; init; }
}
