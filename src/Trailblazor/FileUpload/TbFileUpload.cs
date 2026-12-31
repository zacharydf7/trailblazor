using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>Chooses files by clicking or dropping them on a drop zone, and lists them with a way to remove each.
/// Bind it with <c>@bind-Value</c> to the chosen <see cref="IBrowserFile"/>s, and read them with
/// <c>OpenReadStream</c> before the next choice replaces them, or set <see cref="Append"/> to keep them.</summary>
public partial class TbFileUpload
{
    private readonly List<string> _rejected = [];
    // Each chosen file's upload, by the file the value holds.
    private readonly Dictionary<IBrowserFile, FileUploadItem> _items = new(ReferenceEqualityComparer.Instance);
    // How many OnUploaded handlers are still running.
    private int _handling;
    private ListeningInputFile? _input;
    // InputFile hears the browser only after its first interactive render, so tests wait for this before choosing.
    private bool _ready;
    private bool _dragging;
    private bool _holdsChoice;
    private bool? _hadSaved;
    // What the script that keeps earlier files, or names files by their paths, was last asked for; _tracked is set once
    // it's attached, so data-ready waits for it.
    private (bool Appends, bool Folder)? _trackedFor;
    private bool _tracked;

    /// <summary>The file types to take, as the input's <c>accept</c> attribute lists them, such as
    /// <c>.pdf,image/*</c>. Without it, an <c>accept</c> in <c>InputAttributes</c> is used. The picker shows only those
    /// types, and a chosen or dropped file of another type is left out with a message, since browsers don't check
    /// drops; set <see cref="RejectOtherTypes"/> to false to take it and check it yourself.</summary>
    [Parameter]
    public string? Accept { get; set; }

    /// <summary>Leaves out a chosen or dropped file of a type the accept list doesn't name, with a message. Defaults
    /// to true; false only filters the picker, and a file of another type is taken like any other, within
    /// <see cref="MaxFileSize"/> and <see cref="MaxFiles"/>.</summary>
    [Parameter]
    public bool RejectOtherTypes { get; set; } = true;

    /// <summary>Takes more than one file at a time.</summary>
    [Parameter]
    public bool Multiple { get; set; }

    /// <summary>The most files a choice keeps or, with <see cref="Append"/>, the most the field holds in all; the rest
    /// are left out with a message. <see cref="SavedFiles"/> count too. With <see cref="RejectAllWhenTooMany"/>, the
    /// whole choice is left out instead.</summary>
    [Parameter]
    public int? MaxFiles { get; set; }

    /// <summary>Takes none of a choice or drop that would go past <see cref="MaxFiles"/> (or past one file, for a field
    /// that takes one) and says how many are allowed, instead of keeping the first files that fit. Files left out for
    /// another reason, such as their type, don't count. With <see cref="Append"/>, the files already chosen count
    /// toward the limit and stay; without it, none stay chosen, as any new choice replaces the last.
    /// <see cref="SavedFiles"/> stay either way.</summary>
    [Parameter]
    public bool RejectAllWhenTooMany { get; set; }

    /// <summary>With <see cref="Multiple"/> or <see cref="Folder"/>, adds each new choice or drop to the listed files
    /// instead of replacing them, so uploaded, failed and waiting files stay, and earlier files can still be read. A
    /// file with the same name, size and last-changed time as one already listed is left out with a message.</summary>
    [Parameter]
    public bool Append { get; set; }

    /// <summary>The picker chooses a folder in desktop browsers, and the field takes every file in it and in the folders
    /// inside it; each file's <c>Name</c> is then its path, starting with the chosen folder's name, such as
    /// <c>"trip/day-1/map.png"</c>. On a phone the picker may choose files instead, named without a folder, and whether
    /// a dropped folder is read depends on the browser. It implies <see cref="Multiple"/>. On Blazor Server a choice
    /// sends every file's name in one message, so for big folders raise <c>HubOptions.MaximumReceiveMessageSize</c>.
    /// </summary>
    [Parameter]
    public bool Folder { get; set; }

    /// <summary>The files already on the server, such as on a page that edits a report saved with its attachments. They
    /// are listed before the chosen files, marked as uploaded, and are never in <c>Value</c> or sent by
    /// <see cref="Upload"/>.
    /// They count toward <see cref="MaxFiles"/>, and one is enough for <c>Required</c>. A model's <c>[Required]</c>
    /// checks only the chosen files, so with saved files start its property as an empty list, which it accepts. In a
    /// field that takes one file, a chosen file is listed in place of the saved one. Replace the saved file when your
    /// app saves.</summary>
    [Parameter]
    public IReadOnlyList<SavedFile>? SavedFiles { get; set; }

    /// <summary>Raised when someone removes one of the <see cref="SavedFiles"/>. Delete the file and take it off that
    /// list. To refuse, leave it on the list and set the argument's <see cref="SavedFileRemove.Error"/>, which the field
    /// shows and reads out. The file's button shows as busy until the handler finishes. Without this, saved files have
    /// no remove button.</summary>
    [Parameter]
    public EventCallback<SavedFileRemove> OnSavedFileRemove { get; set; }

    /// <summary>The largest file, in bytes, the field takes; a larger one is left out with a message. Defaults to
    /// 512,000 (512 KB), the size <c>OpenReadStream</c> reads by default, so for larger files raise both this and the
    /// <c>maxAllowedSize</c> you pass to <c>OpenReadStream</c>.</summary>
    [Parameter]
    public long MaxFileSize { get; set; } = 512_000;

    /// <summary>Shows a drop zone. Without it, the field is a button, for picking a single settings or project file.
    /// Defaults to true.</summary>
    [Parameter]
    public bool DropZone { get; set; } = true;

    /// <summary>Content for the drop zone instead of its text, such as an icon and a hint about the files to drop. Its
    /// words follow the label in the input's accessible name, so keep them short.</summary>
    [Parameter]
    public RenderFragment? ZoneContent { get; set; }

    /// <summary>A CSS selector for a larger area that takes dropped files too, such as <c>"#import-panel"</c> for the
    /// panel around the field, or <c>"html"</c> for the whole page. While a file is over it, the area shows an outline.
    /// The area doesn't take a folder's files, so it does nothing with <see cref="Folder"/>. Even without a
    /// <c>DropTarget</c>, a page with a drop zone refuses a file dropped anywhere else, since the browser would open it
    /// and leave the page.</summary>
    [Parameter]
    public string? DropTarget { get; set; }

    /// <summary>The height of the drop zone: 3rem, 8rem or 12rem, or more when its content needs it. Without a drop
    /// zone, the button is as tall as other controls of its size. Defaults to <see cref="Trailblazor.Size.Medium"/>; a
    /// small drop zone fits a dialog or a side panel.</summary>
    [Parameter]
    public Size Size { get; set; } = Size.Medium;

    /// <summary>The tallest the list of saved and chosen files grows before it scrolls, as a CSS length such as <c>12rem</c>.
    /// Without it, the list shows every file.</summary>
    [Parameter]
    public string? MaxListHeight { get; set; }

    /// <summary>Shows nothing on the page but the reasons any files were left out and its messages, for a field opened
    /// only from code with <see cref="OpenAsync"/>, such as by an "Open file" menu item. Its files arrive through
    /// <c>ValueChanged</c> as usual.</summary>
    [Parameter]
    public bool Hidden { get; set; }

    private const string Script = "./_content/Trailblazor/file-upload.js";

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    /// <summary>The words the field shows and says to screen readers.</summary>
    [Parameter]
    public FileUploadLabels Labels { get; set; } = new();

    /// <summary>Extra CSS classes for the field's parts.</summary>
    [Parameter]
    public FieldClasses? Classes { get; set; }

    private IReadOnlyList<IBrowserFile> Files => Value ?? [];

    private bool HasSaved => SavedFiles is { Count: > 0 };

    // In a field that takes one file, a chosen one replaces the saved one.
    private IReadOnlyList<SavedFile> ListedSaved => !TakesSeveral && Files.Count > 0 ? [] : SavedFiles ?? [];

    // What the field empties to. The model's [Required] rejects null and accepts an empty list, so with saved files
    // that's a list. A field with nothing chosen keeps its value, so emptying it again isn't a change.
    private IReadOnlyList<IBrowserFile>? NoFiles => Files.Count == 0 ? Value : HasSaved && ModelRequires ? [] : null;

    // An app may make each file's link again as it loads its list, so a file with an Id is known by that alone.
    private static object KeyOf(SavedFile file) => file.Id ?? (object)file;

    private bool ListScrolls => !string.IsNullOrWhiteSpace(MaxListHeight);

    // The files' buttons let the keyboard scroll the list. While they're disabled or there are none, the list is a stop
    // of its own.
    private bool ListIsStop =>
        ListScrolls && (Disabled || ReadOnly || Files.Count == 0 && !OnSavedFileRemove.HasDelegate);

    // A fallback for a field with no label whose ZoneContent has no words, so aria-labelledby gives no name.
    private string? AccessibleName => ShownLabel is null ? ChooseLabel : null;

    private string PromptId => $"{FieldId}-prompt";

    // The prompt's words follow the label's in the name, so voice control finds the field by what it shows.
    private object NamedBy => ControlAttributes?.GetValueOrDefault("aria-labelledby")
        ?? (ShownLabel is null ? PromptId : $"{LabelId} {PromptId}");

    private string RejectedId => $"{FieldId}-rejected";

    private string? Description => _rejected.Count == 0 ? InputDescribedBy
        : string.Join(" ", new[] { InputDescribedBy, RejectedId }.OfType<string>());

    /// <summary>Opens the browser's file picker, as clicking the field does. Browsers open it only during the user's
    /// own click or key press, so call it from that event's handler, such as a menu item's <c>OnClick</c>, and not
    /// after a delay. Does nothing while the field is disabled or read only.</summary>
    public async Task OpenAsync()
    {
        if (Disabled || ReadOnly || _input?.Element is not { } input)
        {
            return;
        }

        var module = await Modules.ImportAsync(Script);
        await module.InvokeVoidAsync("openPicker", input);
    }

    /// <summary>Takes every chosen file off the field and raises <c>ValueChanged</c>, as its clear button does, without
    /// moving focus. <see cref="SavedFiles"/> stay.</summary>
    public Task ClearAsync() => ClearAsync(byUser: false);

    private async Task ClearAsync(bool byUser)
    {
        _rejected.Clear();
        Forget([]);
        await (byUser ? SetValueAsync(NoFiles) : SetFromCodeAsync(NoFiles));
        StateHasChanged();
        await ClearPickerAsync(forgetEarlier: true);
    }

    // Removing the last file sets the value to null, which [Required] rejects.
    private protected override bool ClearsToEmptyList => false;

    private protected override bool IsMissing(IReadOnlyList<IBrowserFile>? value) => !HasSaved && base.IsMissing(value);

    private protected override async Task OnResetAsync()
    {
        _rejected.Clear();
        Forget(Files);
        await ClearPickerAsync(forgetEarlier: true);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        // A value the app sets stops the uploads of the files it leaves out.
        Forget(Files);
        var hadSaved = _hadSaved;
        _hadSaved = HasSaved;
        if (hadSaved is not null && hadSaved != HasSaved)
        {
            CheckAgain();
        }
    }

    // Emptying the whole field also lets go of the earlier files an appending field keeps.
    private async Task ClearPickerAsync(bool forgetEarlier = false)
    {
        if (_input?.Element is { } input)
        {
            var module = await Modules.ImportAsync(Script);
            await module.InvokeVoidAsync("clearPicker", input, forgetEarlier);
        }
    }

    // Built here because its component is internal; InputFile puts the attributes it doesn't take on the input.
    private RenderFragment Input => builder =>
    {
        builder.OpenComponent<ListeningInputFile>(0);
        builder.AddMultipleAttributes(1, ControlAttributes);
        builder.AddAttribute(2, "data-part", "input");
        builder.AddAttribute(3, "id", InputId);
        builder.AddAttribute(4, "name", InputNameAttribute);
        builder.AddComponentParameter(5, nameof(InputFile.OnChange),
            EventCallback.Factory.Create<InputFileChangeEventArgs>(this, OnChangeAsync));
        builder.AddAttribute(6, "accept", AcceptList);
        builder.AddAttribute(7, "multiple", TakesSeveral);
        builder.AddAttribute(8, "disabled", Disabled || ReadOnly);
        builder.AddAttribute(9, "aria-label", AccessibleName);
        builder.AddAttribute(10, "aria-labelledby", NamedBy);
        builder.AddAttribute(11, "aria-required", AriaRequired);
        builder.AddAttribute(12, "aria-invalid", ShowsInvalid ? "true" : null);
        builder.AddAttribute(13, "aria-describedby", Description);
        builder.AddAttribute(14, "data-static", AssignedRenderMode is null && !RendererInfo.IsInteractive ? "" : null);
        builder.AddAttribute(15, "data-prerender",
            AssignedRenderMode is not null && !RendererInfo.IsInteractive ? "" : null);
        builder.AddAttribute(16, "webkitdirectory", Folder);
        builder.AddAttribute(17, "data-ready", _ready && (_tracked || !(Appends || Folder)) ? "" : null);
        builder.AddAttribute(18, "tabindex", Hidden ? "-1" : null);
        builder.AddComponentParameter(19, nameof(ListeningInputFile.OnListening),
            EventCallback.Factory.Create(this, () => _ready = true));
        builder.AddAttribute(20, "ondragenter", EventCallback.Factory.Create(this, () => _dragging = true));
        builder.AddAttribute(21, "ondragleave", EventCallback.Factory.Create(this, () => _dragging = false));
        builder.AddAttribute(22, "ondrop", EventCallback.Factory.Create(this, () => _dragging = false));
        builder.AddAttribute(23, "class", ClassNames.Join("tb-file-upload__input", Classes?.Input));
        builder.AddAttribute(24, "data-drop-target", Folder || string.IsNullOrWhiteSpace(DropTarget) ? null : DropTarget);
        builder.AddComponentReferenceCapture(25, component => _input = (ListeningInputFile)component);
        builder.CloseComponent();
    };

    /// <summary>Sends a chosen file, such as to storage or an API: read it with <c>OpenReadStream</c>, report the bytes
    /// sent so far to the <see cref="IProgress{T}"/>, and stop when the token is canceled. With it, the field shows
    /// each file's progress, a button that cancels it while it runs, and a retry after it fails or is canceled; a
    /// failure is logged as a warning, and counted in <c>trailblazor.control.failed</c> when the field has a
    /// <c>TelemetryName</c>; with one, each call is also traced and timed, and each press of Cancel or Retry is
    /// counted. Without <c>Upload</c>, the field only chooses files, and the app sends them.</summary>
    [Parameter]
    public Func<IBrowserFile, IProgress<long>, CancellationToken, Task>? Upload { get; set; }

    /// <summary>Raised with each file <see cref="Upload"/> has sent, such as to list what has been uploaded. Unlike
    /// <see cref="Upload"/>, it renders the page again.</summary>
    [Parameter]
    public EventCallback<IBrowserFile> OnUploaded { get; set; }

    /// <summary>Sends files with <see cref="Upload"/> as soon as they are chosen. Defaults to true; false shows an
    /// Upload button, and <see cref="UploadAsync"/> sends them from code.</summary>
    [Parameter]
    public bool AutoUpload { get; set; } = true;

    /// <summary>How many files <see cref="Upload"/> sends at a time, at least 1. Defaults to 3; the others wait their
    /// turn.</summary>
    [Parameter]
    public int MaxConcurrent { get; set; } = 3;

    /// <summary>What a chosen file shows in place of its name and size, such as a thumbnail from
    /// <c>RequestImageFileAsync</c>. The field's own progress bar, buttons and status still follow it.</summary>
    [Parameter]
    public RenderFragment<FileUploadItem>? FileTemplate { get; set; }

    /// <summary>Sends the chosen files that haven't been sent, as the Upload button does when
    /// <see cref="AutoUpload"/> is off. Does nothing without <see cref="Upload"/>.</summary>
    public Task UploadAsync()
    {
        StartWaiting();
        return Task.CompletedTask;
    }

    // Whether a chosen file hasn't been sent or started yet, for the Upload button.
    private bool HasWaiting => Files.Any(file => Item(file) is { Status: FileUploadStatus.Chosen, Stop: null });

    // Whether any file is being sent or waiting its turn, or OnUploaded is running, which the testing helpers wait on.
    private bool Busy => _handling > 0 || _items.Values.Any(item => item.Status == FileUploadStatus.Uploading
        || item.Status == FileUploadStatus.Chosen && item.Stop is not null);

    private FileUploadItem Item(IBrowserFile file)
    {
        if (!_items.TryGetValue(file, out var item))
        {
            item = new FileUploadItem(file);
            _items[file] = item;
        }

        return item;
    }

    // Starts waiting files until MaxConcurrent run at once.
    private void StartWaiting()
    {
        if (Upload is null)
        {
            return;
        }

        foreach (var file in Files)
        {
            var item = Item(file);
            if (item.Status == FileUploadStatus.Chosen && item.Stop is null)
            {
                item.Stop = new CancellationTokenSource();
            }
        }

        var running = _items.Values.Count(item => item.Status == FileUploadStatus.Uploading);
        foreach (var item in Files.Select(Item).Where(item => item.Status == FileUploadStatus.Chosen && item.Stop is not null)
            .Take(Math.Max(1, MaxConcurrent) - running).ToList())
        {
            _ = SendAsync(item);
        }
    }

    private async Task SendAsync(FileUploadItem item)
    {
        item.Status = FileUploadStatus.Uploading;
        item.Sent = 0;
        var stop = item.Stop!;
        StateHasChanged();
        var sent = false;
        var call = Telemetry.StartCall(TelemetryName, "upload");
        try
        {
            await Upload!(item.File, new Reporter(this, item), stop.Token);
            call?.Finish("succeeded");
            sent = true;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            call?.Finish("canceled");
            item.Status = FileUploadStatus.Canceled;
        }
        catch (Exception exception)
        {
            call?.Finish("failed", failure: exception);
            item.Status = FileUploadStatus.Failed;
            Announcer.Polite(Named(Labels.FileFailed, TbStrings.FileUploadFileFailed, item.File.Name));
            Telemetry.Failed(TelemetryName, Label ?? AriaLabel, "upload", exception);
        }
        finally
        {
            item.Stop = null;
            stop.Dispose();
        }

        if (sent)
        {
            (item.Status, item.Sent) = (FileUploadStatus.Uploaded, item.File.Size);
            Announcer.Polite(Named(Labels.FileUploaded, TbStrings.FileUploadFileUploaded, item.File.Name));
            // Counted before the render below, so the field shows busy until the app's handler has run.
            _handling++;
        }

        if (IsDisposed)
        {
            return;
        }

        StartWaiting();
        StateHasChanged();
        if (sent)
        {
            await RaiseUploadedAsync(item.File);
        }
    }

    // The field stays busy until the app's handler has run, so the testing helpers' wait covers it too. Nothing awaits
    // the send, so an error in the handler goes to the renderer as an event's would.
    private async Task RaiseUploadedAsync(IBrowserFile file)
    {
        try
        {
            await OnUploaded.InvokeAsync(file);
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
        finally
        {
            _handling--;
        }

        if (!IsDisposed)
        {
            StateHasChanged();
        }
    }

    // A file's first button cancels its upload while it is sent, retries it after it fails or is canceled, and
    // otherwise removes it. Being one button, it keeps the focus as the file's upload starts and ends.
    private Task PressAsync(FileUploadItem item, MouseEventArgs args)
    {
        switch (item.Status)
        {
            case FileUploadStatus.Uploading:
                Telemetry.Clicked(TelemetryName, args, "cancel");
                item.Stop?.Cancel();
                return Task.CompletedTask;
            case FileUploadStatus.Failed or FileUploadStatus.Canceled:
                Telemetry.Clicked(TelemetryName, args, "retry");
                item.Status = FileUploadStatus.Chosen;
                item.Stop = new CancellationTokenSource();
                StartWaiting();
                return Task.CompletedTask;
            default:
                return RemoveAsync(item.File);
        }
    }

    private (Icon Icon, string Part, string Label) Button(FileUploadItem item) => item.Status switch
    {
        FileUploadStatus.Uploading =>
            (BuiltInIcons.Close, "cancel", Named(Labels.Cancel, TbStrings.FileUploadCancel, item.File.Name)),
        FileUploadStatus.Failed or FileUploadStatus.Canceled =>
            (BuiltInIcons.RotateLeft, "retry", Named(Labels.Retry, TbStrings.FileUploadRetry, item.File.Name)),
        _ => (BuiltInIcons.Close, "remove", string.Format(CultureInfo.CurrentCulture, RemoveLabel, item.File.Name)),
    };

    // A file that leaves the field stops its upload.
    private void Forget(IEnumerable<IBrowserFile> kept)
    {
        var keep = kept.ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var gone in _items.Keys.Where(file => !keep.Contains(file)).ToList())
        {
            _items[gone].Stop?.Cancel();
            _items.Remove(gone);
        }
    }

    private protected override void OnDisposed()
    {
        foreach (var item in _items.Values)
        {
            item.Stop?.Cancel();
        }
    }

    // Reports bytes sent from wherever the app's upload runs, and renders only when the shown percent moves.
    private sealed class Reporter(TbFileUpload field, FileUploadItem item) : IProgress<long>
    {
        public void Report(long value) => _ = field.InvokeAsync(() =>
        {
            if (item.Status != FileUploadStatus.Uploading)
            {
                return;
            }

            var before = Percent(item);
            item.Sent = value;
            if (Percent(item) != before)
            {
                field.StateHasChanged();
            }
        });
    }

    private static int Percent(FileUploadItem item) =>
        item.File.Size <= 0 ? 0 : (int)Math.Clamp(100 * item.Sent / item.File.Size, 0, 100);

    private string Named(string? label, string key, string name) =>
        string.Format(CultureInfo.CurrentCulture, label ?? Localizer[key], name);

    /// <summary>The field's file input, which holds the chosen files in the browser, such as for opening one in
    /// the PDF viewer with <c>PdfSource.FromBrowserFile</c>. It is null until the field has rendered.</summary>
    public ElementReference? InputElement => _input?.Element;

    /// <inheritdoc />
    public override ValueTask FocusAsync(bool preventScroll = false) =>
        _input!.Element!.Value.FocusAsync(preventScroll);

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        // The app emptied the value. If it takes the files as they're chosen, it may still be reading them, so they stay
        // readable.
        if (_holdsChoice && Files.Count == 0)
        {
            _holdsChoice = false;
            await ClearPickerAsync();
        }

        if (firstRender && RendererInfo.IsInteractive)
        {
            // Loaded ahead, so OpenAsync is one call within the click's time limit.
            _ = Modules.ImportAsync(Script);
        }

        // InputFile forgets the earlier files when it reports a new choice and names each file without its folder, so
        // once it listens, the script keeps the earlier files or names each file by its path, asked again on a change
        // while either is on.
        if ((Appends || Folder) && _ready && _trackedFor != (Appends, Folder) && _input?.Element is { } input)
        {
            _trackedFor = (Appends, Folder);
            _tracked = false;
            var module = await Modules.ImportAsync(Script);
            await module.InvokeVoidAsync("trackFiles", input, Appends, Folder);
            _tracked = true;
            StateHasChanged();
        }
    }

    private bool TakesSeveral => Multiple || Folder;

    private bool Appends => Append && TakesSeveral;

    private async Task OnChangeAsync(InputFileChangeEventArgs args)
    {
        _dragging = false;
        _rejected.Clear();
        var kept = Appends ? Files.ToList() : [];
        var listed = kept.Count + (TakesSeveral ? SavedFiles?.Count ?? 0 : 0);
        var chosen = new List<IBrowserFile>();
        var leftOut = 0;
        foreach (var file in args.GetMultipleFiles(args.FileCount))
        {
            if (Appends && kept.Concat(chosen).Any(other => SameFile(other, file)))
            {
                _rejected.Add(string.Format(CultureInfo.CurrentCulture, AlreadyListedLabel, file.Name));
            }
            else if (RejectOtherTypes && !Accepts(file))
            {
                _rejected.Add(string.Format(CultureInfo.CurrentCulture, WrongTypeLabel, file.Name, AcceptList));
            }
            else if (file.Size > MaxFileSize)
            {
                _rejected.Add(
                    string.Format(CultureInfo.CurrentCulture, TooLargeLabel, file.Name, FormatSize(MaxFileSize)));
            }
            else if (listed + chosen.Count >= (TakesSeveral ? MaxFiles ?? int.MaxValue : 1))
            {
                leftOut++;
            }
            else
            {
                chosen.Add(file);
            }
        }

        if (leftOut > 0)
        {
            var total = listed + chosen.Count + leftOut;
            if (RejectAllWhenTooMany)
            {
                chosen.Clear();
            }

            var most = TakesSeveral ? MaxFiles ?? 1 : 1;
            _rejected.Add(string.Format(CultureInfo.CurrentCulture, (most == 1 ? Labels.TooManyOne : Labels.TooMany)
                ?? Localizer.Plural(TbStrings.FileUploadTooMany, most), most, total));
        }

        Announcer.Polite(string.Join(" ", [Count(chosen.Count), .. _rejected]));
        List<IBrowserFile> files = [.. kept, .. chosen];
        Forget(files);
        _holdsChoice = chosen.Count > 0;
        // Files that were all refused leave an appending field's list as it was, which isn't a change.
        await SetValueAsync(files.Count == 0 ? NoFiles : files,
            edit: chosen.Count == 0 && Appends ? ValueEdit.Uncounted : ValueEdit.Committed);
        if (AutoUpload)
        {
            StartWaiting();
        }

        if (chosen.Count == 0)
        {
            // A file that was too large can be chosen again once it's smaller.
            await ClearPickerAsync();
        }
    }

    // The button that was pressed goes with its file, so focus moves to the input rather than the page.
    private async Task RemoveAsync(IBrowserFile file)
    {
        var left = Files.Where(other => other != file).ToList();
        Forget(left);
        await SetValueAsync(left.Count == 0 ? NoFiles : left);
        // Emptying the input lets the file be dropped again, and Blazor keeps the others by id, so none are lost.
        await ClearPickerAsync();
        await FocusAsync();
    }

    private async Task RemoveSavedAsync(SavedFile file)
    {
        var count = Copies();
        var errors = Errors.ToList();
        _rejected.Clear();
        var remove = new SavedFileRemove(file);
        await OnSavedFileRemove.InvokeAsync(remove);
        // The app's list reaches the field when the app renders, after its handler returns.
        await Task.Yield();
        if (IsDisposed)
        {
            return;
        }

        if (remove.Error is { } refused)
        {
            _rejected.Add(refused);
            Announcer.Polite(refused);
        }
        // A file still on the list is one the app didn't remove.
        else if (Copies() < count)
        {
            Telemetry.Used(TelemetryName, "change");
            CheckAgain(errors);
            // The app may have taken a while, so focus moves to the input only if it went with the button.
            if (_input?.Element is { } input)
            {
                var module = await Modules.ImportAsync(Script);
                await module.InvokeVoidAsync("focusIfLost", input);
            }
        }

        CountCommit();

        int Copies() => SavedFiles?.Count(saved => KeyOf(saved).Equals(KeyOf(file))) ?? 0;
    }

    private async Task OnClearClickedAsync()
    {
        await ClearAsync(byUser: true);
        await FocusAsync();
    }

    private static bool SameFile(IBrowserFile one, IBrowserFile other) => one.Name == other.Name
        && one.Size == other.Size && one.LastModified == other.LastModified;

    // Accept, or else an accept given in InputAttributes, which is honored just as a name given there is.
    private string? AcceptList => Accept ?? InputAttributes?.GetValueOrDefault("accept") as string;

    // An accept list names extensions such as .pdf, types such as application/pdf, or families such as image/*.
    private bool Accepts(IBrowserFile file) => string.IsNullOrWhiteSpace(AcceptList) || AcceptList
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Any(type => type.StartsWith('.') ? file.Name.EndsWith(type, StringComparison.OrdinalIgnoreCase)
            : type.EndsWith("/*", StringComparison.Ordinal)
                ? file.ContentType.StartsWith(type[..^1], StringComparison.OrdinalIgnoreCase)
                : string.Equals(file.ContentType, type, StringComparison.OrdinalIgnoreCase));

    private string Count(int files) =>
        Counted(files == 1 ? Labels.ChosenOne : Labels.Chosen, TbStrings.FileUploadChosen, files);

    private string Counted(string? label, string key, int count) =>
        string.Format(CultureInfo.CurrentCulture, label ?? Localizer.Plural(key, count), count);

    private string FormatSize(long bytes) => bytes switch
    {
        < 1_000 => SizeText(Labels.Bytes ?? Localizer[TbStrings.FileUploadBytes], bytes),
        < 1_000_000 => SizeText(Labels.Kilobytes ?? Localizer[TbStrings.FileUploadKilobytes], bytes / 1_000d),
        < 1_000_000_000 => SizeText(Labels.Megabytes ?? Localizer[TbStrings.FileUploadMegabytes], bytes / 1_000_000d),
        _ => SizeText(Labels.Gigabytes ?? Localizer[TbStrings.FileUploadGigabytes], bytes / 1_000_000_000d),
    };

    private static string SizeText(string template, double amount) => string.Format(CultureInfo.CurrentCulture,
        template, amount.ToString("0.#", CultureInfo.CurrentCulture));

    private string ZoneLabel =>
        Labels.Zone ?? Localizer[Folder ? TbStrings.FileUploadZoneFolder : TbStrings.FileUploadZone];
    private string UploadButtonLabel => Labels.Upload ?? Localizer[TbStrings.FileUploadUpload];
    private string ChooseLabel =>
        Labels.Choose ?? Localizer[Folder ? TbStrings.FileUploadChooseFolder : TbStrings.FileUploadChoose];
    private string RemoveLabel => Labels.Remove ?? Localizer[TbStrings.FileUploadRemove];
    private string ClearLabel => Labels.Clear ?? Localizer[TbStrings.FileUploadClear];
    private string WrongTypeLabel => Labels.WrongType ?? Localizer[TbStrings.FileUploadWrongType];
    private string TooLargeLabel => Labels.TooLarge ?? Localizer[TbStrings.FileUploadTooLarge];
    private string AlreadyListedLabel => Labels.AlreadyListed ?? Localizer[TbStrings.FileUploadAlreadyListed];
}
