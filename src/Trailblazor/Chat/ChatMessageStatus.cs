namespace Trailblazor;

/// <summary>Where a <see cref="ChatMessage"/> the user sent stands, shown under it.</summary>
public enum ChatMessageStatus
{
    /// <summary>Nothing is shown, as for a message from someone else.</summary>
    None,

    /// <summary>It's on its way.</summary>
    Sending,

    /// <summary>It was sent.</summary>
    Sent,

    /// <summary>It wasn't sent; with <see cref="TbChat.OnRetry"/>, a Retry button shows under it.</summary>
    Failed,
}
