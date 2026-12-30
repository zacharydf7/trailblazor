namespace Trailblazor;

/// <summary>One message in a <see cref="TbChat"/>.</summary>
/// <param name="Id">Tells messages apart, so a message keeps its place and is read out once.</param>
/// <param name="Author">Who wrote it.</param>
/// <param name="Text">What it says. While <see cref="IsStreaming"/> is true, it can grow with each update.</param>
/// <param name="Sent">When it was sent, shown with it in the chat's time zone (see <see cref="TbChat.TimeZone"/>).
/// The first message of each day in that zone also shows the day.</param>
public sealed record ChatMessage(string Id, ChatAuthor Author, string Text, DateTimeOffset Sent)
{
    /// <summary>Files sent with the message, listed under its text.</summary>
    public IReadOnlyList<ChatAttachment> Attachments { get; init; } = [];

    /// <summary>Whether the text is still arriving, such as a reply streamed from a model. Screen readers hear the
    /// message once, when this turns false.</summary>
    public bool IsStreaming { get; init; }

    /// <summary>Whether <see cref="Text"/> is Markdown, such as a model's reply. The chat then shows it formatted, as
    /// <see cref="RichTextDocument.FromMarkdown(string?, RichTextSchema)"/> reads it. Only tables, blocks of code and
    /// what <see cref="RichTextSchema.Default"/> keeps reach the page, so HTML in the text never becomes markup. A wide
    /// table or a long line of code scrolls sideways, and a link opens in a new tab. A
    /// <see cref="TbChat.MessageTemplate"/>, when set, draws the body instead.</summary>
    public bool IsMarkdown { get; init; }

    /// <summary>Where a message the user sent stands: sending, sent or failed, shown under it. A change to
    /// <see cref="ChatMessageStatus.Failed"/> is read out. Leave it at <see cref="ChatMessageStatus.None"/> to show
    /// nothing.</summary>
    public ChatMessageStatus Status { get; init; }
}
