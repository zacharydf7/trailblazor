using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbFileUpload</c>, found by its label.</summary>
public sealed class TbFileUploadDriver : TbFieldDriver
{
    // The types a browser gives the files a test is most likely to pick; any other extension gets an empty type.
    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".avif"] = "image/avif", [".bmp"] = "image/bmp", [".csv"] = "text/csv", [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".gif"] = "image/gif", [".html"] = "text/html", [".jpeg"] = "image/jpeg", [".jpg"] = "image/jpeg",
        [".json"] = "application/json", [".mov"] = "video/quicktime", [".mp3"] = "audio/mpeg", [".mp4"] = "video/mp4",
        [".ogg"] = "audio/ogg", [".pdf"] = "application/pdf", [".png"] = "image/png",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".svg"] = "image/svg+xml", [".txt"] = "text/plain", [".wav"] = "audio/wav", [".webm"] = "video/webm",
        [".webp"] = "image/webp", [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", [".xml"] = "text/xml",
        [".zip"] = "application/zip",
    };

    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbFileUploadDriver(Func<IElement> find, ScriptCalls scripts) : base(find) => (_find, _scripts) = (find, scripts);

    /// <summary>Chooses the files at these paths, as dropping them or picking them in the file dialog does. A file
    /// with a common extension takes the type a browser gives it, such as <c>image/png</c> for a <c>.png</c>, and any
    /// other an empty type; to set the type yourself, pass <c>InputFileContent</c>s instead.
    /// On a static page the field is a native one that posts with its form, so this throws, as it does for a disabled
    /// or read-only field. The task completes when the field's <c>ValueChanged</c> handler does, so when that handler
    /// awaits a dialog, start this call without awaiting it, answer the dialog, then await the task.</summary>
    public async Task ChooseAsync(params string[] paths)
    {
        ArgumentOutOfRangeException.ThrowIfZero(paths.Length, nameof(paths));
        await ChosenFiles.ChooseAsync(Upload(), FromPaths(paths));
    }

    /// <summary>Chooses files made in the test, such as <c>InputFileContent.CreateFromText("Day one", "notes.txt")</c>,
    /// as dropping them or picking them in the file dialog does. Throws, and its task completes, as the paths
    /// overload's does.</summary>
    public async Task ChooseAsync(params InputFileContent[] files)
    {
        ArgumentOutOfRangeException.ThrowIfZero(files.Length, nameof(files));
        await ChosenFiles.ChooseAsync(Upload(), files);
    }

    /// <summary>The names of the files the field lists, in order: its <c>SavedFiles</c>, then the chosen ones. A field
    /// with <c>Hidden</c> set lists none.</summary>
    public IReadOnlyList<string> Files =>
        [.. FieldRoot().QuerySelectorAll("[data-part=file]").Select(file => file.GetAttribute("data-name")!)];

    /// <summary>Why files of the last choice were left out, such as "photo.png is larger than 512 KB.", in the order
    /// shown, or why a saved file wasn't removed.</summary>
    public IReadOnlyList<string> Rejected =>
        [.. FieldRoot().QuerySelectorAll("[data-part=rejected] > *").Select(reason => reason.TextContent.Trim())];

    /// <summary>Where the listed file with this name stands: <c>Uploaded</c> for one of the field's <c>SavedFiles</c>,
    /// and <c>Chosen</c> for any other in a field without <c>Upload</c>. Throws for a name the field doesn't list.</summary>
    public FileUploadStatus Status(string file) => Listed(file).GetAttribute("data-status") is { } status
        ? Enum.Parse<FileUploadStatus>(status, ignoreCase: true) : FileUploadStatus.Chosen;

    /// <summary>Waits until no file is being sent or waiting its turn, so the app's <c>Upload</c> has finished with each.
    /// </summary>
    public async Task WaitForUploadsAsync()
    {
        // Found first, so a field that isn't there fails as any helper does rather than as a wait that runs out.
        FieldRoot();
        await _scripts.WaitForAsync(() => !FieldRoot().HasAttribute("data-uploading"));
    }

    /// <summary>Sends the chosen files that haven't been sent, as the Upload button does when <c>AutoUpload</c> is
    /// off. Throws when the field shows no Upload button, or it is off.</summary>
    public async Task UploadAsync() => await PressAsync(FieldRoot().QuerySelector("[data-part=upload]"),
        "The field has no enabled Upload button: it needs Upload set, AutoUpload off and a file not yet sent.");

    /// <summary>Stops the upload of the listed file with this name, as its cancel button does. Throws when that file
    /// isn't being sent.</summary>
    public async Task CancelAsync(string file) => await PressAsync(Listed(file).QuerySelector("[data-part=cancel]"),
        $"\"{file}\" isn't being sent.");

    /// <summary>Sends the listed file with this name again, as its retry button does. Throws when that file's upload
    /// hasn't failed or been canceled.</summary>
    public async Task RetryAsync(string file) => await PressAsync(Listed(file).QuerySelector("[data-part=retry]"),
        $"\"{file}\" hasn't failed or been canceled.");

    /// <summary>Takes the listed file with this name off the field, as its remove button does; for one of the
    /// field's <c>SavedFiles</c>, the app's <c>OnSavedFileRemove</c> decides whether it goes. Throws while that file is being
    /// sent, when its button cancels instead, for a saved file without <c>OnSavedFileRemove</c>, and for a disabled or
    /// read-only field.</summary>
    public async Task RemoveAsync(string file) => await PressAsync(Listed(file).QuerySelector("[data-part=remove]"),
        $"\"{file}\" can't be removed: it's being sent, it's a saved file in a field without OnSavedFileRemove, or the "
            + "field is disabled or read-only.");

    /// <summary>Takes every chosen file off the field, as its Clear button does. Throws when no file is chosen, or the
    /// field is disabled or read-only.</summary>
    public async Task ClearAsync() => await PressAsync(FieldRoot().QuerySelector("[data-part=clear]"),
        "The field has no enabled Clear button: no file is chosen, or it is disabled or read-only.");

    private IElement Listed(string file) =>
        FieldRoot().QuerySelectorAll("[data-part=file]").FirstOrDefault(item => item.GetAttribute("data-name") == file)
        ?? throw new InvalidOperationException($"The field lists no file named \"{file}\".");

    private static async Task PressAsync(IElement? button, string missing)
    {
        if (button is null || Choices.IsDisabled(button))
        {
            throw new InvalidOperationException(missing);
        }

        await button.ClickAsync(new MouseEventArgs());
    }

    // The files at these paths, each with the type a browser gives its extension.
    internal static InputFileContent[] FromPaths(string[] paths) => [.. paths.Select(path =>
        InputFileContent.CreateFromBinary(File.ReadAllBytes(path), Path.GetFileName(path), File.GetLastWriteTimeUtc(path),
            Types.GetValueOrDefault(Path.GetExtension(path), "")))];

    private IElement FieldRoot() => _find().Closest(".tb-file-upload")!;

    private IRenderedComponent<InputFile> Upload()
    {
        var input = _find();
        Choices.ThrowIfLocked(input);
        if (input.HasAttribute("data-prerender"))
        {
            throw new InvalidOperationException("This file upload is prerendered; render it on an interactive page to "
                + "choose files.");
        }

        return _scripts.InputFile(input.Id!);
    }
}
