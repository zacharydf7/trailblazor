namespace Trailblazor;

/// <summary>Who wrote a <see cref="ChatMessage"/>.</summary>
/// <param name="Id">Tells authors apart, such as a user's id. <see cref="TbChat.CurrentAuthorId"/> is matched against
/// it.</param>
/// <param name="Name">The name shown with the first of each run of their messages, and read out with every one.
/// </param>
public sealed record ChatAuthor(string Id, string Name)
{
    /// <summary>The address of the author's picture, shown beside their messages when
    /// <see cref="TbChat.ShowAvatars"/> is on. Without one, or while it loads or if it fails to, the initials of
    /// <see cref="Name"/> show instead.</summary>
    public string? Avatar { get; init; }
}
