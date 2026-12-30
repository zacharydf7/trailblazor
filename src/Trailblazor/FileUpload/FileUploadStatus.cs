namespace Trailblazor;

/// <summary>Where a listed file stands in a <see cref="TbFileUpload"/>.</summary>
public enum FileUploadStatus
{
    /// <summary>Chosen and not sent yet, or the field has no <see cref="TbFileUpload.Upload"/>.</summary>
    Chosen,

    /// <summary>Being sent by the field's <see cref="TbFileUpload.Upload"/>.</summary>
    Uploading,

    /// <summary>On the server: <see cref="TbFileUpload.Upload"/> finished without an error, or the file is one of the
    /// field's <see cref="TbFileUpload.SavedFiles"/>.</summary>
    Uploaded,

    /// <summary><see cref="TbFileUpload.Upload"/> threw. The file can be tried again.</summary>
    Failed,

    /// <summary>Its upload was canceled. The file can be tried again.</summary>
    Canceled,
}
