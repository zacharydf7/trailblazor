namespace Trailblazor;

/// <summary>What <see cref="IBrowserService.SaveAsync(Stream, string, SaveFileOptions)"/> offers in the browser's save
/// dialog.</summary>
public sealed record SaveFileOptions
{
    /// <summary>The file's media type, such as <c>text/csv</c>, which a download in a browser without a save dialog
    /// also uses.</summary>
    public string? ContentType { get; init; }

    /// <summary>The kinds of file the dialog lets the user choose between. Left empty, the dialog offers one built from
    /// <see cref="ContentType"/> and the file name's extension, as <c>SaveAsync</c> with a content type does.</summary>
    public IReadOnlyList<SaveFileType> Types { get; init; } = [];

    /// <summary>Leaves out the dialog's All files choice, so the user picks one of <see cref="Types"/>. It has no
    /// effect when the dialog offers no kind of file.</summary>
    public bool ExcludeAcceptAll { get; init; }
}

/// <summary>A kind of file the save dialog offers, such as <c>new("Spreadsheet", new Dictionary&lt;string,
/// IReadOnlyList&lt;string&gt;&gt; { ["text/csv"] = [".csv"] })</c>.</summary>
/// <param name="Description">The name the dialog shows for this kind of file.</param>
/// <param name="Accept">The media types this kind covers, each with the file name extensions it may end in, such as
/// <c>.csv</c>. A media type or extension the browser can't read stops the dialog from opening, with an error.</param>
public sealed record SaveFileType(string Description, IReadOnlyDictionary<string, IReadOnlyList<string>> Accept);
