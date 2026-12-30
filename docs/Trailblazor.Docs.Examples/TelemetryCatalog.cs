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

    // Whether a pointer or the keyboard made a choice in a select or list box, or of an option, or a timed click.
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
            + "close on an alert, and a choice in a select or list box, or of an option, whether a pointer or the "
            + "keyboard made it, as trailblazor.input. A field counts change once for each new value the user "
            + "commits, never for one the app's code sets."),
        new("trailblazor.control.failed", "Counter", "{failure}",
            "Loads, searches, exports, uploads, generated responses, extractions, copies, click handlers and error "
            + "boundaries' content that failed in controls with a TelemetryName.",
            [.. CommonTags, ActionTag, ErrorTypeTag],
            "A data grid's DataProvider throws for its rows, a tree view's or tree select's LoadChildren throws, "
            + "or a virtual list's ItemsProvider or PageProvider or a scheduler's DataProvider throws, with the action load. A data grid's export "
            + "fails, in its DataProvider or while the file is built, such as when a column's field throws, with the "
            + "action export. An autocomplete's or a mention input's Search, or a rich text editor's MentionSearch, "
            + "throws, with the action search. An async content region's Load throws, with the action load. A PDF viewer's document can't open, with the "
            + "action load. A file "
            + "upload's Upload or a rich text editor's UploadImage throws, with the action upload. An AI prompt's "
            + "Generate throws, with the action generate, a smart paste's Extract, with the action extract, or a "
            + "speech to text's Recognize, with the action recognize. A copy button's copy is refused by the "
            + "browser, with the action copy. A button's, icon button's, floating action button's or menu item's "
            + "OnClick throws, with the action click; the exception still reaches the app, and Blazor logs it. An "
            + "in-place editor's OnSave returns false or throws, with the action save. An error boundary catches an "
            + "error, with the action render. A failure that threw has "
            + "error.type, the exception's full type name, never its message, and a PDF viewer's has its error code, "
            + "such as network; a refused copy and an in-place "
            + "editor's OnSave that returns false have none. A load, a search or a click handler that was canceled "
            + "or replaced isn't counted. Each failure but a refused copy, an OnSave that returned false, a thrown "
            + "click handler or an error boundary's catch (Blazor's error boundary logger logs "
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
            + "search for an autocomplete's or a mention input's Search and a rich text editor's MentionSearch; "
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
        new("trailblazor.field.invalid", "Counter", "{field}",
            "Fields with a TelemetryName that had an error when their form was submitted.", CommonTags,
            "A TbForm's submit is invalid, once for each field with a TelemetryName that has an error."),
        new("trailblazor.control.catalog", "ObservableGauge", "{control}",
            "Controls with a TelemetryName that the app has, 1 each, whether or not they have been shown.",
            CommonTags,
            "Whenever the app's metrics are read, after a control with a TelemetryName has rendered: 1 for each "
            + "literal TelemetryName in the app's markup and each TelemetryCatalogEntry the app adds by hand, shown or not. "
            + "Its component is the one the markup names, such as an app's own wrapper, and it carries none of the "
            + "app's own tags."),
    ];

    // What a use or a failure was, in the present tense: a verb, or a verb and its object.
    public static IReadOnlyList<TelemetryValue> Actions { get; } =
    [
        new("accept", "Accept an inline AI prompt's suggestion, which replaces the text it works on."),
        new("activate", "Open an item: a chart's point, a kanban card, a tree item or a scheduler's event."),
        new("add", "Add a row to a data grid, or a tag to a tag input."),
        new("add_condition", "Add a condition to a query builder."),
        new("add_group", "Add a group to a query builder."),
        new("align", "Align a rich text editor's paragraphs with one of its alignment buttons."),
        new("auto_hide", "Hide a dock manager's panel at the dock's edge."),
        new("cancel", "Cancel an in-place editor's edit or a popconfirm."),
        new("change", "Commit a new value in a field, once per change: typed text when the field is left, Enter "
            + "is pressed in a single-line box, focus leaves an editor or a code field's code is complete; each pick, "
            + "check or choice; and a slider drag once it's let go. Also change a value in a property grid, model "
            + "fields or a query builder."),
        new("change_view", "Show a scheduler's day, week or work week."),
        new("check", "Check or uncheck a tree item."),
        new("choose", "Run a command from a command palette."),
        new("choose_comfortable", "Choose the comfortable density in a theme picker."),
        new("choose_compact", "Choose the compact density in a theme picker."),
        new("choose_dark", "Choose the dark theme in a theme picker."),
        new("choose_light", "Choose the light theme in a theme picker."),
        new("choose_palette", "Choose a palette in a theme picker. Which one isn't recorded."),
        new("choose_suggestion", "Pick a suggestion in an AI prompt or a chat."),
        new("choose_system", "Choose the device's theme in a theme picker."),
        new("clear", "Empty a signature pad."),
        new("click", "Run a button's or a menu item's OnClick, in trailblazor.handler.duration and when it throws, or "
            + "click a labeled control, or choose a list box's option, in trailblazor.interaction.duration."),
        new("close", "Close an alert, a banner, an overlay, a tab, an app shell's drawer or a dock manager's panel."),
        new("close_detail", "Close a data grid row's detail."),
        new("collapse", "Collapse an accordion item, a navigation group, a tree item, a grid's group or row, a kanban "
            + "column, a splitter's pane or an app shell's side."),
        new("complete", "Finish a tour."),
        new("confirm", "Confirm a popconfirm."),
        new("copy", "Copy: a copy button's text, a data grid's cells or an AI prompt's response. A copy the browser "
            + "refuses counts in trailblazor.control.failed."),
        new("dark_pages", "Switch a PDF viewer's dark pages on or off, from its toolbar or a shortcut."),
        new("delete", "Delete a data grid's row, or mark it deleted in a grid that edits in batches, or delete a PDF "
            + "viewer's region."),
        new("direction", "Set or take off a rich text editor's paragraph direction with one of its direction buttons."),
        new("discard_changes", "Discard a data grid's batch of edits."),
        new("dock", "Dock a dock manager's floating or auto-hidden panel again."),
        new("download", "Download a PDF viewer's document, from its toolbar or a shortcut."),
        new("draw", "Draw a stroke on a signature pad, or a region on a PDF viewer's page."),
        new("draw_instead", "Switch a signature pad from typing back to drawing."),
        new("edit", "Start editing a data grid's row or an in-place editor."),
        new("enter_full_screen", "Open a signature pad's full-screen dialog."),
        new("expand", "Expand an accordion item, a navigation group, a tree item, a grid's group or row, a kanban "
            + "column, a splitter's pane or an app shell's side."),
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
        new("fit", "Fit a viewport's content to its size, or a lightbox's image to the window."),
        new("float", "Float a dock manager's panel in a window of its own."),
        new("generate", "Send an AI prompt, and its Generate: timed, traced, and counted when it fails."),
        new("go_back", "Press a stepper's Back."),
        new("go_forward", "Press a stepper's Next."),
        new("go_now", "Press a countdown's Go now to run its action without waiting."),
        new("go_to_step", "Choose another of a stepper's steps."),
        new("group", "Group a data grid's rows by a column."),
        new("hide", "Hide a data grid's column or a chart's series."),
        new("ignore_busy", "Press a button that ignores the click because it is busy."),
        new("insert", "Insert an AI prompt's response, or use an insert divider."),
        new("keep_in_dock", "Keep a dock manager's panel docked when it would otherwise open in a browser window "
            + "of its own."),
        new("language", "Set or take off the language of a rich text editor's text or paragraphs with its Language "
            + "menu."),
        new("load", "A data grid's, tree view's, tree select's, virtual list's, scheduler's, async content's or PDF viewer's load: "
            + "timed, traced, and counted when it fails."),
        new("maximize", "Maximize a dialog or a dock manager's panel group."),
        new("minimize", "Minimize a dialog."),
        new("move", "Move an item: a sortable's item, a kanban card, a tree item, a data grid's row, a transfer list's "
            + "item, a dock manager's panel or a PDF viewer's region."),
        new("move_window", "Move a dock manager's floating window."),
        new("open", "Open an app shell's drawer, an inline AI prompt or a PDF viewer's document."),
        new("open_detail", "Open a data grid row's detail."),
        new("page", "Go to another page of a data grid, a pagination or a PDF viewer's document, or another "
            + "period of a scheduler."),
        new("page_break", "Put a page break in a rich text editor, with its button, Ctrl+Enter or a slash command."),
        new("paste", "Paste into a data grid, or press a smart paste."),
        new("pick", "Choose a carousel's slide from its picker."),
        new("pin", "Pin or unpin a data grid's column."),
        new("pop_out", "Open a dock manager's panel in a browser window of its own."),
        new("press_off", "Press a button that is off and shows a DisabledReason."),
        new("print", "Print a rich text editor's text, with its Print button or Ctrl+P, or a PDF viewer's document: "
            + "counted at each press, whether or not the dialog prints."),
        new("recognize", "A speech to text's Recognize: timed, traced, and counted when it fails."),
        new("redo", "Redo a data grid's edit."),
        new("refuse", "Ask for a change the component refuses, which isn't a failure: a tab or step CanChange "
            + "keeps, a move a sortable's, kanban board's, tree view's or data grid's CanMove or a kanban's limit "
            + "refuses, a panel a dock manager's CanClose keeps or a layout change its CanChangeLayout refuses, a "
            + "dialog or drawer CanDismiss keeps open, or an in-place editor's draft a field rejects."),
        new("reject", "Reject an inline AI prompt's suggestion, which leaves the text as it was."),
        new("remove", "Remove a chip, a tag, a chosen option or a query builder's condition or group."),
        new("render", "Render what an error boundary holds: counted in trailblazor.control.failed when something "
            + "inside it throws, as it renders, in a lifecycle method or in an event handler."),
        new("rename", "Rename a tree item."),
        new("reorder", "Reorder a data grid's columns."),
        new("resize", "Resize a data grid's column, a splitter's pane, a dock manager's panels or a PDF viewer's "
            + "region."),
        new("resize_auto_hidden", "Resize a dock manager's auto-hidden panel."),
        new("resize_window", "Resize a dock manager's floating window."),
        new("restore", "Restore a dialog, or a dock manager's panel groups after one filled the dock."),
        new("retry", "Ask again: an async content's, a scheduler's, a virtual list's or an error boundary's Retry, or "
            + "an AI prompt's or a chat's."),
        new("return", "Return a dock manager's popped-out panel to the dock."),
        new("reveal", "Show a text field's password, or slide out a dock manager's auto-hidden panel."),
        new("rotate", "Turn a lightbox's image a quarter turn."),
        new("save", "Save an in-place editor, and its OnSave: timed, traced, and counted when it fails."),
        new("save_changes", "Save a data grid's batch of edits."),
        new("search", "Search a data grid, and an autocomplete's, mention input's or rich text editor's search: "
            + "timed, traced, and counted when it fails."),
        new("select", "Select a data grid's row, a kanban card, a tree item, a dock manager's tab or a "
            + "scheduler's time."),
        new("select_all", "Select every option of a select or a list box."),
        new("select_range", "Select a range of a list box's options."),
        new("send", "Send a chat message."),
        new("set_page_size", "Change a data grid's page size."),
        new("show", "Show a data grid's hidden column or a chart's hidden series."),
        new("show_next", "Turn a carousel to the next slide, or a lightbox to the next image."),
        new("show_previous", "Turn a carousel to the previous slide, or a lightbox to the previous image."),
        new("side_panel", "Open a PDF viewer's side panel of pages and outline from its toolbar."),
        new("skip", "Leave a tour before its end."),
        new("sort", "Sort a data grid by a column."),
        new("start", "Start a speech to text's recording."),
        new("stay", "Press a countdown's Stay on this page to stay."),
        new("stop", "Stop an AI prompt's or a chat's response, or a speech to text's recording."),
        new("type", "Switch a signature pad to typing a name."),
        new("undo", "Undo a data grid's edit or a signature pad's stroke."),
        new("undo_delete", "Restore a data grid's deleted row."),
        new("upload", "A file upload's Upload or a rich text editor's UploadImage: timed, traced, and counted when "
            + "it fails."),
        new("zoom", "Zoom a chart, a viewport, a lightbox's image or a PDF viewer's pages."),
    ];

    // Whether a pointer or the keyboard made a choice.
    public static IReadOnlyList<TelemetryValue> Inputs { get; } =
    [
        new("keyboard", "The keyboard made the choice, or the timed click: Enter, Space or an assistive "
            + "technology's click."),
        new("pointer", "A mouse, pen or touch made the choice, or the timed click."),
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
        new("closed_by_button", "A dialog's or a toast's close button closed it, or a swipe closed a drawer."),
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
            + "upload, generated response, extraction or in-place save, with the exception."),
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
        new(49900, "UrlLoadedWhole", "Warning", "A PDF viewer loaded a large document from a URL whole, because the "
            + "server didn't offer range requests."),
        new(49901, "StreamLoadedWhole", "Warning", "A PDF viewer loaded a large stream source whole, because its "
            + "stream can't seek."),
    ];
}
