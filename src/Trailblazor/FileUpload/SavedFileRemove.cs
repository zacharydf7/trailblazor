namespace Trailblazor;

/// <summary>A saved file the user asked to remove from a <see cref="TbFileUpload"/>, with its remove button.</summary>
/// <param name="File">The file, one of the field's <see cref="TbFileUpload.SavedFiles"/>.</param>
public sealed record SavedFileRemove(SavedFile File)
{
    /// <summary>Set by a <see cref="TbFileUpload.OnSavedFileRemove"/> handler that leaves the file in place, to say why.
    /// The field shows it until someone next chooses or clears files or removes a saved one, and reads it out. It doesn't
    /// keep a form from submitting.</summary>
    public string? Error { get; set; }
}
