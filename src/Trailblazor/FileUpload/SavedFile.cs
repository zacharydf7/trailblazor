namespace Trailblazor;

/// <summary>A file already on the server, which a <see cref="TbFileUpload"/> lists before the chosen ones, through
/// <see cref="TbFileUpload.SavedFiles"/>.</summary>
public sealed record SavedFile
{
    /// <summary>The file's name.</summary>
    public required string Name { get; init; }

    /// <summary>The file's size in bytes. Null shows none.</summary>
    public long? Size { get; init; }

    /// <summary>Where to open or download the file. The name is then a link that opens in a new tab, so people keep
    /// what they have entered on the page.</summary>
    public string? Href { get; init; }

    /// <summary>What your app knows the file by, such as its key in storage, for
    /// <see cref="TbFileUpload.OnSavedFileRemove"/>. The field doesn't show it. Set it when the rest can change while
    /// the file stays the same, such as a link made again each time you load the list.</summary>
    public string? Id { get; init; }
}
