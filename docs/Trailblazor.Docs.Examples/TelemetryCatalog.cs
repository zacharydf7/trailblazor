namespace Trailblazor.Docs.Examples;

// An instrument of the Trailblazor meter, as the guide tables it; a test checks it, description too, against the meter.
public sealed record TelemetryInstrument(string Name, string Kind, string Unit, string Description,
    IReadOnlyList<string> Tags, string When, IReadOnlyList<double>? Buckets = null);

// A value of trailblazor.action, trailblazor.input or trailblazor.outcome, and what it means. A test checks the lists
// against the values the components report.
public sealed record TelemetryValue(string Value, string Meaning);

// A message Trailblazor writes to the app's log, with its event ID and name; a test checks them against the library.
public sealed record TelemetryLogEvent(int Id, string Name, string Level, string When);

// Every instrument the Trailblazor meter publishes, for the telemetry guide.
public static class TelemetryCatalog
{
    public const string MeterName = "Trailblazor";

    // The tags every instrument carries, besides any the app adds.
    public static IReadOnlyList<string> CommonTags { get; } = ["trailblazor.telemetry_name", "trailblazor.component"];

    // What a use was, for a component that does more than one thing, such as a grid's sort or page.
    public const string ActionTag = "trailblazor.action";

    // Whether a use or a timed click came from a pointer or the keyboard.
    public const string InputTag = "trailblazor.input";

    // How a dialog, toast, form submit or load ended.
    public const string OutcomeTag = "trailblazor.outcome";

    // The full type name of the exception a failed call or click handler threw, or the code of a failure without one.
    public const string ErrorTypeTag = "error.type";

    // Where the components ran when a click was timed: server, webassembly or webview.
    public const string RenderModeTag = "trailblazor.render_mode";

    public static IReadOnlyList<TelemetryInstrument> Instruments { get; } =
    [
        new("trailblazor.control.shown", "Counter", "{control}",
            "Controls with a TelemetryName that rendered, counted once each.", CommonTags,
            "A control with a TelemetryName first renders interactively, and again when it takes another name; a "
            + "labeled dialog or toast each time it opens."),
        new("trailblazor.control.used", "Counter", "{use}",
            "Uses of controls with a TelemetryName, such as clicks and choices.", [.. CommonTags, ActionTag, InputTag],
            "A control with a TelemetryName is used: clicked, chosen, changed, opened, closed or selected while it "
            + "is enabled. Many also say what they did, as trailblazor.action, such as show_next on a carousel or "
            + "close on an alert. Most clicks, and choices in a select or list box, also say whether they came from a "
            + "pointer or the keyboard, as trailblazor.input. A field counts change once for each new value the user "
            + "commits, never for one the app's code sets."),
        new("trailblazor.control.failed", "Counter", "{failure}",
            "Loads, searches, exports, uploads, generated responses, extractions, copies, click handlers and error "
            + "boundaries' content that failed in controls with a TelemetryName.",
            [.. CommonTags, ActionTag, ErrorTypeTag],
            "A data grid's DataProvider throws for its rows, a tree view's or tree select's LoadChildren throws, "
            + "or a virtual list's ItemsProvider or PageProvider or a scheduler's DataProvider throws, with the action load. A data grid's export "
            + "fails, in its DataProvider or while the file is built, such as when a column's field throws, with the "
            + "action export. A .NET 11 async annotation throws while a property grid or data grid checks a value with "
            + "it, with the action validate. An autocomplete's, a multi-select's, a tag input's, a mention input's "
            + "or a command palette's Search, or a rich text editor's MentionSearch, "
            + "throws, with the action search. An async content region's Load throws, with the action load. A PDF viewer's document can't open, with the "
            + "action load. A lightbox's image can't load, with the action load. A file "
            + "upload's Upload or a rich text editor's UploadImage throws, with the action upload. An AI prompt's "
            + "Generate throws, with the action generate, a smart paste's Extract, with the action extract, or a "
            + "speech to text's Recognize, with the action recognize. A copy button's copy is refused by the "
            + "browser, with the action copy. A button's, icon button's, floating action button's or menu item's "
            + "OnClick throws, with the action click; the exception still reaches the app, and Blazor logs it. An "
            + "in-place editor's OnSave returns false or throws, with the action save. An error boundary catches an "
            + "error, with the action render. A failure that threw has "
            + "error.type, the exception's full type name, never its message, and a PDF viewer's has its error code, "
            + "such as network; a refused copy, a lightbox's image and an in-place "
            + "editor's OnSave that returns false have none. A load, a search or a click handler that was canceled "
            + "or replaced isn't counted. Each failure but a refused copy, a lightbox's image, an OnSave that returned "
            + "false, a thrown click handler or an error boundary's catch (Blazor's error boundary logger logs "
            + "that one) is also logged as a warning, whether or not the control has a "
            + "TelemetryName. A field's failed validation, and a change that a CanMove, CanChange, CanClose or "
            + "CanDismiss refuses, aren't failures."),
        new("trailblazor.load.duration", "Histogram", "s",
            "How long loads, searches and other calls to the app's code took in controls with a TelemetryName, by "
            + "whether they succeeded or failed.",
            [.. CommonTags, ActionTag, OutcomeTag, ErrorTypeTag],
            "A control with a TelemetryName finishes a call it traces, with the seconds it took and the outcome "
            + "succeeded or failed, and for a call that threw, error.type, the exception's full type name, or for a PDF viewer's document "
            + "that can't open, its error code. The "
            + "action is load for a data grid's DataProvider, a data grid's, tree view's or tree select's "
            + "LoadChildren, a virtual list's ItemsProvider or PageProvider, a scheduler's DataProvider, an async content region's Load, and a PDF viewer's document, from opening it until it's ready; "
            + "search for an autocomplete's, a multi-select's, a tag input's, a mention input's or a command "
            + "palette's Search and a rich text editor's MentionSearch; "
            + "upload for a file upload's Upload and a rich text editor's UploadImage; generate for an AI prompt's "
            + "Generate, timed until its response has streamed; extract for a smart paste's Extract; and recognize "
            + "for a speech to text's Recognize. An async content region's time leaves out how long a spinner is "
            + "held to its minimum. A call that was canceled or replaced before it finished isn't recorded.",
            [0.005, 0.01, 0.025, 0.05, 0.075, 0.1, 0.25, 0.5, 0.75, 1, 2.5, 5, 7.5, 10]),
        new("trailblazor.handler.duration", "Histogram", "s",
            "How long the app's click handlers took in controls with a TelemetryName, with error.type when one "
            + "threw.",
            [.. CommonTags, ActionTag, ErrorTypeTag],
            "A button's, icon button's, floating action button's or menu item's OnClick finishes, with the seconds "
            + "it took and the action click, in a toolbar, a ribbon or an overflow menu too. One that threw, or was "
            + "canceled, such as by an HTTP call that timed out, also has error.type, the exception's full type "
            + "name. A control without an OnClick records nothing.",
            [0.005, 0.01, 0.025, 0.05, 0.075, 0.1, 0.25, 0.5, 0.75, 1, 2.5, 5, 7.5, 10]),
        new("trailblazor.interaction.duration", "Histogram", "s",
            "How long clicks on controls with a TelemetryName took to show on screen, timed in the browser from the "
            + "click to the paint after the app had handled it.",
            [.. CommonTags, ActionTag, InputTag, RenderModeTag],
            "Only when the app turns on TelemetrySettings.TimeInteractions. A button, icon button, floating action "
            + "button, menu item, tab or chip with a TelemetryName is clicked, by pointer or keyboard, in a toolbar, a "
            + "ribbon or an overflow menu too, or a single-selection list box with one has an option chosen by a click "
            + "or a key, and the first paint after the app has handled it, or after the control or menu leaves the "
            + "page, as when the app removes it or goes to another page, comes within 10 seconds of the click or key: "
            + "the seconds from the click or key to that paint, with the action click, the input pointer or "
            + "keyboard, and the render mode server, webassembly or webview. The browser sends the times in batches, "
            + "so they arrive up to 10 seconds late. A click that waits longer, or while the page is hidden, isn't "
            + "recorded.",
            [0.025, 0.05, 0.075, 0.1, 0.15, 0.2, 0.3, 0.5, 0.75, 1, 2.5, 5, 10]),
        new("trailblazor.dialog.closed", "Counter", "{dialog}",
            "Dialogs with a TelemetryName that closed, by how they closed.", [.. CommonTags, OutcomeTag],
            "A dialog with a TelemetryName closes: confirmed, denied, canceled, closed_by_escape, closed_by_backdrop "
            + "or closed_by_button."),
        new("trailblazor.dialog.duration", "Histogram", "s",
            "How long dialogs with a TelemetryName stayed open, by how they closed.", [.. CommonTags, OutcomeTag],
            "A dialog with a TelemetryName closes, with the seconds it was open.",
            [0.5, 1, 2, 5, 10, 30, 60, 120, 300, 600, 1800]),
        new("trailblazor.toast.closed", "Counter", "{toast}",
            "Toasts with a TelemetryName that closed, by how they closed.", [.. CommonTags, OutcomeTag],
            "A toast with a TelemetryName closes: action_taken, closed_by_button, timed_out or closed_by_app."),
        new("trailblazor.form.submitted", "Counter", "{submit}",
            "Submits of forms with a TelemetryName, valid or not.", [.. CommonTags, OutcomeTag],
            "A TbForm with a TelemetryName validates a submit, valid or invalid."),
        new("trailblazor.form.started", "Counter", "{form}",
            "Forms with a TelemetryName that people started to fill in.", CommonTags,
            "The user first changes a Trailblazor field of an interactive TbForm with a TelemetryName, and again after "
            + "a submit that passes, another Model, a reset or MarkAsSavedAsync. A form with OnSubmit or in a stepper's "
            + "step doesn't count."),
        new("trailblazor.form.abandoned", "Counter", "{form}",
            "Forms with a TelemetryName that people started and then left without submitting them.", CommonTags,
            "A form counted as started leaves the page or gets another Model before a passing submit, a reset or "
            + "MarkAsSavedAsync."),
        new("trailblazor.form.duration", "Histogram", "s",
            "How long forms with a TelemetryName took to fill in, from the first change to the submit that passed.",
            CommonTags,
            "A form counted as started passes a submit, with the seconds since its first change. The time covers "
            + "earlier submits that didn't pass, but not the app's OnValidSubmit.",
            [0.5, 1, 2, 5, 10, 30, 60, 120, 300, 600, 1800]),
        new("trailblazor.field.invalid", "Counter", "{field}",
            "Fields with a TelemetryName that had an error when their form was submitted.", CommonTags,
            "A TbForm's submit is invalid, once for each field with a TelemetryName that has an error."),
        new("trailblazor.control.catalog", "ObservableGauge", "{control}",
            "Controls with a TelemetryName that the app has, 1 each, whether or not they have been shown.",
            CommonTags,
            "Whenever the app's metrics are read, after a control with a TelemetryName has rendered: 1 for each "
            + "TelemetryName in the app's markup that is plain text or a constant and each TelemetryCatalogEntry the "
            + "app adds by hand, shown or not. "
            + "Its component is the one the markup names, such as an app's own wrapper, and it carries none of the "
            + "app's own tags."),
    ];

    // What a use or a failure was, in the present tense: a verb, or a verb and its object.
    public static IReadOnlyList<TelemetryValue> Actions { get; } =
    [
        new("accept", "Accept an inline AI prompt's suggestion, which replaces the text it works on."),
        new("activate", "Open an item with a click or the keyboard, such as a data grid's row, a chart's point or a "
            + "scheduler's event, when the app handles it."),
        new("add", "Add an item, such as a data grid's row or a tag input's tag."),
        new("add_condition", "Add a condition to a query builder."),
        new("add_group", "Add a group to a query builder."),
        new("align", "Align a rich text editor's paragraphs with one of its alignment buttons."),
        new("auto_hide", "Hide a dock manager's panel at the dock's edge."),
        new("cancel", "Cancel, such as an in-place editor's edit or a file's upload."),
        new("change", "Commit a new value, once per change, in a field or in a component that holds several values, "
            + "such as a property grid. \"When a field's change counts\" above says when."),
        new("change_view", "Show another of a scheduler's views, such as the month or the agenda."),
        new("check", "Check or uncheck a tree item."),
        new("choose", "Run a command from a command palette."),
        new("choose_comfortable", "Choose the comfortable density in a theme picker."),
        new("choose_compact", "Choose the compact density in a theme picker."),
        new("choose_dark", "Choose the dark theme in a theme picker."),
        new("choose_light", "Choose the light theme in a theme picker."),
        new("choose_palette", "Choose a palette in a theme picker. Which one isn't recorded."),
        new("choose_suggestion", "Pick a suggested prompt or message, such as in a chat."),
        new("choose_system", "Choose the device's theme in a theme picker."),
        new("clear", "Empty a signature pad."),
        new("click", "Run a button's or a menu item's OnClick, in trailblazor.handler.duration and when it throws, or "
            + "click a labeled control, or choose a list box's option, in trailblazor.interaction.duration."),
        new("close", "Close something, such as an alert or a tab. How a dialog or toast closed is an outcome instead."),
        new("close_detail", "Close a data grid row's detail."),
        new("collapse", "Collapse something, such as an accordion item or a tree item."),
        new("complete", "Finish a tour."),
        new("confirm", "Confirm a popconfirm."),
        new("copy", "Copy, such as with a copy button or from a data grid's cells. A copy button's copy that the "
            + "browser refuses counts in trailblazor.control.failed."),
        new("dark_pages", "Switch a PDF viewer's dark pages on or off, from its toolbar or a shortcut."),
        new("delete", "Delete something, such as a data grid's row, or mark a row deleted in a grid that edits in "
            + "batches."),
        new("direction", "Set or take off a rich text editor's paragraph direction with one of its direction buttons."),
        new("discard_changes", "Discard a data grid's batch of edits."),
        new("dock", "Dock a dock manager's floating or auto-hidden panel again."),
        new("download", "Download a PDF viewer's document, from its toolbar or a shortcut."),
        new("download_attachment", "Download a file attached to a PDF viewer's document, from its side panel."),
        new("draw", "Draw something, such as a stroke on a signature pad."),
        new("draw_instead", "Switch a signature pad from typing back to drawing."),
        new("edit", "Edit a cell or row of a data grid, counted once it's saved, or start editing an in-place editor."),
        new("enter_full_screen", "Fill the screen with a PDF viewer, from its toolbar or a shortcut, or open a "
            + "signature pad's full-screen dialog."),
        new("expand", "Expand something, such as an accordion item or a tree item."),
        new("expire", "Let a countdown run out."),
        new("export", "A data grid's export, in trailblazor.control.failed when it fails."),
        new("export_csv", "Export a data grid's rows as CSV."),
        new("export_excel", "Export a data grid's rows as an Excel workbook."),
        new("export_pdf", "Export a data grid's rows as a PDF."),
        new("extend", "Extend a countdown."),
        new("extract", "A smart paste's Extract: timed, traced, and counted when it fails."),
        new("fill_down", "Fill a data grid's cells down from the first."),
        new("filter", "Filter a data grid's column."),
        new("finish", "Press a stepper's Finish."),
        new("fit", "Fit content to the room it has, such as a lightbox's image to the window."),
        new("float", "Float a dock manager's panel in a window of its own."),
        new("generate", "Send an AI prompt, and its Generate: timed, traced, and counted when it fails."),
        new("go_back", "Press a stepper's or a tour's Back."),
        new("go_forward", "Press a stepper's or a tour's Next."),
        new("go_now", "Press a countdown's Go now to run its action without waiting."),
        new("go_to_step", "Choose another of a stepper's steps."),
        new("group", "Group a data grid's rows by a column."),
        new("hide", "Hide something, such as a data grid's column or a chart's series."),
        new("ignore_busy", "Press a button that ignores the click because it is busy."),
        new("insert", "Insert something, such as an AI prompt's response."),
        new("keep_in_dock", "Keep a dock manager's panel docked when it would otherwise open in a browser window "
            + "of its own."),
        new("language", "Set or take off the language of a rich text editor's text or paragraphs with its Language "
            + "menu."),
        new("load", "Load data, such as a data grid's rows: timed, traced, and counted when it fails. "
            + "A lightbox's image that fails is only counted."),
        new("maximize", "Maximize a window, such as a dialog."),
        new("minimize", "Minimize a dialog."),
        new("move", "Move an item, such as a data grid's row, a scheduler's event or a transfer list's item."),
        new("move_window", "Move a dock manager's floating window."),
        new("open", "Open something, such as an app shell's drawer, a command palette or a PDF viewer's document."),
        new("open_detail", "Open a data grid row's detail."),
        new("page", "Go to another page, such as a data grid's, or to another period in a scheduler."),
        new("page_break", "Put a page break in a rich text editor, with its button, Ctrl+Enter or a slash command."),
        new("page_spread", "Choose how many pages a PDF viewer shows side by side, from its toolbar."),
        new("paste", "Paste something, such as cells into a data grid."),
        new("pick", "Choose a carousel's slide from its picker."),
        new("pin", "Pin or unpin a data grid's column."),
        new("pop_out", "Open a dock manager's panel in a browser window of its own."),
        new("press_off", "Press a button that is off and shows a DisabledReason."),
        new("print", "Print something, such as a PDF viewer's document: counted at each press, whether or not the "
            + "browser's dialog prints."),
        new("properties", "Open the properties of a PDF viewer's document."),
        new("recognize", "A speech to text's Recognize: timed, traced, and counted when it fails."),
        new("redo", "Redo a data grid's edit."),
        new("refuse", "Ask for a change that the app's own check, such as CanMove, CanChange or CanDismiss, or the "
            + "component itself, such as a full kanban column, refuses. It isn't a failure."),
        new("reject", "Reject an inline AI prompt's suggestion, which leaves the text as it was."),
        new("remove", "Remove an item, such as a chip, a tag or a query builder's condition."),
        new("render", "Render what an error boundary holds: counted in trailblazor.control.failed when something "
            + "inside it throws, as it renders, in a lifecycle method or in an event handler."),
        new("rename", "Rename a tree item."),
        new("reorder", "Put things in another order, such as a data grid's columns or a transfer list's chosen items."),
        new("reset_layers", "Put a PDF viewer's layers back to how the document has them, from its side panel."),
        new("resize", "Resize something, such as a data grid's column or a scheduler's event."),
        new("resize_auto_hidden", "Resize a dock manager's auto-hidden panel."),
        new("resize_window", "Resize a dock manager's floating window."),
        new("restore", "Put a maximized or minimized window, such as a dialog, back to its usual size."),
        new("retry", "Ask again, such as with the Retry button after a load or an upload failed, or for another "
            + "response from an AI prompt."),
        new("return", "Return a dock manager's popped-out panel to the dock."),
        new("reveal", "Show a text field's password, or slide out a dock manager's auto-hidden panel."),
        new("rotate", "Turn a lightbox's image, or a PDF viewer's pages, a quarter turn."),
        new("save", "Save an in-place editor, and its OnSave: timed, traced, and counted when it fails."),
        new("save_changes", "Save a data grid's batch of edits."),
        new("search", "Search, such as a data grid's rows. A field that asks the app's code for matches, such as an "
            + "autocomplete, times and traces each search instead, and counts one that fails."),
        new("search_results", "Open the list of a search's matches from a PDF viewer's find bar."),
        new("select", "Select something, such as a data grid's row or a scheduler's time."),
        new("select_all", "Select every option of a select or a list box."),
        new("select_range", "Select a range of a list box's options."),
        new("send", "Send a chat message."),
        new("set_page_size", "Change a data grid's page size."),
        new("show", "Show something hidden, such as a data grid's column or a chart's series."),
        new("show_next", "Go to the next item, such as a carousel's slide."),
        new("show_previous", "Go to the previous item, such as a carousel's slide."),
        new("side_panel", "Open a PDF viewer's side panel of pages and outline from its toolbar."),
        new("skip", "Leave a tour before its end."),
        new("sort", "Sort a data grid by a column."),
        new("start", "Start a speech to text's recording."),
        new("stay", "Press a countdown's Stay on this page to stay."),
        new("stop", "Stop something under way, such as a chat's reply or a speech to text's recording."),
        new("toggle_layer", "Show or hide a layer of a PDF viewer's document, or every layer under a heading, from its "
            + "side panel."),
        new("type", "Switch a signature pad to typing a name."),
        new("undo", "Undo the last change, such as a data grid's edit."),
        new("undo_delete", "Restore a data grid's deleted row."),
        new("upload", "Upload a file, such as with a file upload: timed, traced, and counted when it fails."),
        new("validate", "Ask a .NET 11 async annotation about a value edited in a property grid or data grid: counted "
            + "when it throws."),
        new("zoom", "Zoom something, such as a chart or a PDF viewer's pages."),
    ];

    // Whether a use or a timed click came from a pointer or the keyboard.
    public static IReadOnlyList<TelemetryValue> Inputs { get; } =
    [
        new("keyboard", "The use or timed click came from the keyboard: Enter, Space, another key such as an arrow, or "
            + "an assistive technology's click."),
        new("pointer", "The use or timed click came from a mouse, pen or touch."),
    ];

    // How something ended, in the past tense. A form submit's valid and invalid are the one exception, named after
    // OnValidSubmit and OnInvalidSubmit.
    public static IReadOnlyList<TelemetryValue> Outcomes { get; } =
    [
        new("succeeded", "A traced call returned, on its span and in trailblazor.load.duration."),
        new("failed", "A traced call threw, or an in-place editor's OnSave returned false."),
        new("canceled", "A traced call was canceled or replaced, on its span only; or a dialog was canceled."),
        new("valid", "A form's submit passed validation."),
        new("invalid", "A form's submit failed validation."),
        new("confirmed", "A dialog closed with a result."),
        new("denied", "A question's deny button closed it."),
        new("closed_by_escape", "Escape closed a dialog."),
        new("closed_by_backdrop", "A click on the backdrop closed a dialog."),
        new("closed_by_button", "A dialog's or a toast's close button closed it, or a swipe closed a drawer or a "
            + "toast."),
        new("action_taken", "A toast's action was taken."),
        new("timed_out", "A toast closed on its own."),
        new("closed_by_app", "The app closed a toast."),
    ];

    // The event IDs Trailblazor's log messages take, in blocks of a hundred, one to each area; a shipped ID never
    // changes.
    public const int FirstLogEventId = 47000;

    public const int LastLogEventId = 49999;

    public static IReadOnlyList<TelemetryLogEvent> LogEvents { get; } =
    [
        new(47000, "CallFailed", "Warning", "A control's call to the app's code threw: a load, search, export, "
            + "upload, generated response, extraction, in-place save or a grid's .NET 11 async annotation, with the "
            + "exception."),
        new(47100, "GridItemsChangedInPlace", "Warning", "A data grid got the same Items collection back with "
            + "another count, so it still shows the rows it had."),
        new(47101, "GridRowsNotKept", "Warning", "A prerendered data grid couldn't keep its rows under its "
            + "PrerenderKey, so it loads them again once interactive."),
        new(47102, "GridKeptRowsUnreadable", "Warning", "A data grid couldn't read the rows kept under its "
            + "PrerenderKey."),
        new(47103, "GridKeptRowsShareAKey", "Warning", "Two of the rows a data grid kept under its PrerenderKey came "
            + "back with the same key."),
        new(47200, "TreeEventDropped", "Debug", "A tree view dropped an event for a key no row has anymore."),
        new(47201, "TreeChildrenNotKept", "Warning", "A prerendered tree view couldn't keep its loaded children "
            + "under its PrerenderKey, so it loads them again once interactive."),
        new(47202, "TreeKeptChildrenUnreadable", "Warning", "A tree view couldn't read the children kept under its "
            + "PrerenderKey."),
        new(47203, "TreeKeptChildrenShareAKey", "Warning", "Two of the parents a tree view kept children for under "
            + "its PrerenderKey came back with the same key."),
        new(47300, "NoHostToShow", "Warning", "A dialog, toast or announcement was shown with no TbRoot rendering in "
            + "the session to show it."),
        new(47301, "DialogTitleHidden", "Warning", "A dialog has a TbDialogTitle but ShowHeader is off, so the title "
            + "doesn't show."),
        new(47400, "PaletteLowContrast", "Warning", "A seeded palette has a pair of colors under the contrast "
            + "minimum."),
        new(47500, "BrowserCallbackFailed", "Error", "An app's callback for the viewport, its breakpoint or a media "
            + "query threw."),
        new(47600, "SmartPasteClipboardUnreadable", "Warning", "A smart paste's script couldn't read the "
            + "clipboard."),
        new(47601, "SmartPasteFillFailed", "Warning", "A smart paste couldn't fill the form."),
        new(47700, "SpeechNotRecognized", "Warning", "A speech to text couldn't recognize a recording."),
        new(47800, "UnknownAttribute", "Warning", "A component was given an attribute that starts with a capital "
            + "letter, as a parameter does, but is neither one of its parameters nor HTML."),
        new(47900, "SchedulerEventsNotKept", "Warning", "A prerendered scheduler couldn't keep its events under its "
            + "PrerenderKey, so it loads them again once interactive."),
        new(47901, "SchedulerKeptEventsUnreadable", "Warning", "A scheduler couldn't read the events kept under its "
            + "PrerenderKey."),
        new(48000, "ScriptNotLoaded", "Warning", "The browser couldn't load a component's script, so the component "
            + "waits while Trailblazor tries the script again. Logged once for each script in a session."),
        new(48100, "StaticCallback", "Warning", "A page sets a callback such as OnClick on a component that it renders "
            + "statically, so the callback can't run. Logged once for each of a page's handlers."),
        new(49900, "UrlLoadedWhole", "Warning", "A PDF viewer loaded a large document from a URL whole, because the "
            + "server didn't offer range requests."),
        new(49901, "StreamLoadedWhole", "Warning", "A PDF viewer loaded a large stream source whole, because its "
            + "stream can't seek."),
        new(49902, "ScriptNotLoaded", "Warning", "The browser couldn't load the PDF viewer's script, so the viewer "
            + "waits and tries the script again. Logged once for each viewer."),
        new(49903, "DocumentNotOpened", "Warning", "A PDF viewer couldn't open a document. The message has the error "
            + "code and the document's URL without its password or query, or what kind of source it was."),
    ];
}
