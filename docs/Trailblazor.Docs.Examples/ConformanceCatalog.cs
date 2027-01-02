using System.Text.RegularExpressions;

namespace Trailblazor.Docs.Examples;

public enum Conformance
{
    Supports,
    PartiallySupports,
    NotApplicable,
}

// What a result rests on: one of axe's rules, the library's own tests, or only someone reading the code.
public enum ConformanceCheck
{
    Axe,
    Tests,
    Review,
}

// How well the components meet one WCAG 2.2 success criterion. The name is W3C's own, since it makes the criterion's
// address. The remarks are in CatalogMarkup's syntax.
public sealed partial record ConformanceResult(string Number, string Name, string Level, Conformance Conformance,
    IReadOnlyList<ConformanceCheck> Checks, string Remarks)
{
    // Whether the result also rests on what a screen reader says.
    public bool DependsOnScreenReader { get; init; }

    // The id of its row in the report.
    public string Id => $"wcag-{Number.Replace('.', '-')}";

    public string Address =>
        $"https://www.w3.org/TR/WCAG22/#{NotInAddress().Replace(Name.ToLowerInvariant(), "-").Trim('-')}";

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotInAddress();
}

// The Level A and AA criteria of WCAG 2.2, in its order, for the conformance report. When you find or fix a gap, update
// its criterion's entry here in the same commit.
public static class ConformanceCatalog
{
    private const Conformance Supports = Conformance.Supports;
    private const Conformance Partially = Conformance.PartiallySupports;
    private const ConformanceCheck Axe = ConformanceCheck.Axe;
    private const ConformanceCheck Tests = ConformanceCheck.Tests;
    private const ConformanceCheck Review = ConformanceCheck.Review;
    private const string NoMedia = "No component plays audio or video.";

    public static IReadOnlyList<ConformanceResult> All { get; } =
    [
        new("1.1.1", "Non-text Content", "A", Supports, [Axe, Tests],
            "Decorative icons are hidden from screen readers, and built-in icon buttons have names. Your app writes "
                + "the `Alt` text of its images and names its own icon buttons.")
        {
            DependsOnScreenReader = true,
        },
        NotApplicable("1.2.1", "Audio-only and Video-only (Prerecorded)", "A", NoMedia),
        NotApplicable("1.2.2", "Captions (Prerecorded)", "A", NoMedia),
        NotApplicable("1.2.3", "Audio Description or Media Alternative (Prerecorded)", "A", NoMedia),
        NotApplicable("1.2.4", "Captions (Live)", "AA", NoMedia),
        NotApplicable("1.2.5", "Audio Description (Prerecorded)", "AA", NoMedia),
        new("1.3.1", "Info and Relationships", "A", Supports, [Axe, Tests],
            "Fields are tied to their labels, hints and errors, grouped options to their group's label, and table "
                + "cells to their headers. Your app sets heading levels and landmarks.")
        {
            DependsOnScreenReader = true,
        },
        new("1.3.2", "Meaningful Sequence", "A", Supports, [Review],
            "Content is in an order that makes sense read aloud. A PDF without tags is read in the order it was "
                + "drawn, so offer its content another way when that matters."),
        new("1.3.3", "Sensory Characteristics", "A", Supports, [Review],
            "No built-in text points to something only by its shape, color or size."),
        new("1.3.4", "Orientation", "AA", Supports, [Review], "No component needs the screen turned one way."),
        new("1.3.5", "Identify Input Purpose", "AA", Partially, [Axe, Tests],
            "Your app says what a field is for with `autocomplete`, and every field for a single value passes it on "
                + "to its text box. One with two boxes, such as a [date-time picker](components/date-time-picker), "
                + "takes it in `InputAttributes`. A [select](components/select) has no text box, so use an "
                + "[autocomplete](components/autocomplete) for a country or anything else a browser can fill in."),
        new("1.4.1", "Use of Color", "A", Partially, [Axe, Tests],
            "Only a light tint marks the selected row of a [tree view](components/tree-view), the open option of a "
                + "[cascader](components/cascader), the current page's number in a "
                + "[pagination](components/pagination), the selected tab of soft [tabs](components/tabs), the "
                + "selected slots of a [scheduler](components/scheduler), an open panel's button in a [dock "
                + "manager](components/dock-manager)'s strip, and matches in a [highlight](components/highlight) and "
                + "the PDF viewer. Only a color marks a scheduler's today. Lines or bars in a "
                + "[chart](components/chart) differ by color; its data table tells them apart."),
        NotApplicable("1.4.2", "Audio Control", "A", NoMedia),
        new("1.4.3", "Contrast (Minimum)", "AA", Supports, [Axe, Tests],
            "Text reaches 4.5:1 in every built-in palette, light and dark. Check colors of your own in the [theme "
                + "studio](guides/theme-studio)."),
        new("1.4.4", "Resize Text", "AA", Supports, [Tests],
            "Text follows the browser's font size, and every example works at 400% zoom."),
        new("1.4.5", "Images of Text", "AA", Supports, [Review],
            "Components draw text as text. The [PDF viewer](components/pdf-viewer) draws each page as a picture, "
                + "since a page has to look as it was made, with the page's text over it to select and read aloud. "
                + "Other images of text come in only if your app uses them, such as an image watermark or a chart "
                + "exported as a picture."),
        new("1.4.10", "Reflow", "AA", Supports, [Tests],
            "Every example fits a window 320 pixels wide without the page scrolling sideways. Data grids, "
                + "schedulers, charts and PDF pages can scroll sideways in a box of their own, which the criterion "
                + "allows."),
        new("1.4.11", "Non-text Contrast", "AA", Partially, [Tests],
            "Field borders, focus rings, checkboxes, sliders, progress bars, gauges and chart colors reach 3:1 in "
                + "every built-in palette. So do the grip on a [splitter](components/splitter)'s line and the short "
                + "bar on a [dock manager](components/dock-manager)'s, though the rest of those lines is fainter. "
                + "The tints listed under 1.4.1 don't reach it."),
        new("1.4.12", "Text Spacing", "AA", Partially, [Axe, Tests],
            "With the spacing the criterion asks for, no text in the examples is cut off, except an event's title in "
                + "a [scheduler](components/scheduler), whose box is sized by the event's times. The agenda view "
                + "shows whole titles."),
        new("1.4.13", "Content on Hover or Focus", "AA", Partially, [Tests],
            "A [tooltip](components/tooltip) or a popover stays open while the pointer is on it, and Escape closes "
                + "it. The tooltip of a [chart](components/chart) or a [pie chart](components/pie-chart) goes away "
                + "as the pointer moves toward it. The chart's data table holds the same values, unless you write "
                + "the tooltip with `TooltipText`."),
        new("2.1.1", "Keyboard", "A", Partially, [Axe, Tests],
            "Every component works from the keyboard, with two exceptions. Only a pointer can widen the side panel "
                + "of the [PDF viewer](components/pdf-viewer). Without `CellNavigation`, only a pointer can click a "
                + "row of a [data grid](components/data-grid), so what `OnRowClick` does needs a button in a cell "
                + "too."),
        new("2.1.2", "No Keyboard Trap", "A", Supports, [Tests],
            "Where Tab stays inside, Escape leads out: of an open dialog, a [tour](components/tour)'s step, a data "
                + "grid row being edited or a cell whose controls have focus, and a list or table in a [rich text "
                + "editor](components/rich-text-editor). A `Blocking` [overlay](components/overlay) keeps focus "
                + "until your app hides it. Your app must give people a way out of a dialog that Escape doesn't "
                + "close, and of a [focus scope](components/focus-scope) that keeps focus inside."),
        new("2.1.4", "Character Key Shortcuts", "A", Supports, [Tests],
            "No built-in shortcut is a single letter that works across the page; the PDF viewer's work only inside "
                + "it. When you allow one in a [hotkey](components/hotkeys), give people a way to turn it off."),
        new("2.2.1", "Timing Adjustable", "A", Partially, [Tests],
            "A [toast](components/toast) closes after 5 seconds unless it's an error or has an action. It waits "
                + "while the pointer or focus is on it, but people can't turn the limit off. Your app can, with "
                + "`Duration`. A [countdown](components/countdown) doesn't render without a way to stop or extend it."),
        new("2.2.2", "Pause, Stop, Hide", "A", Supports, [Tests],
            "A [carousel](components/carousel) that turns by itself has a stop button, and so does an [AI "
                + "prompt](components/ai-prompt) while it answers. A [chat](components/chat) has one while a reply "
                + "arrives if your app handles `OnStop`. Striped progress bars keep moving, so turn `Striped` off "
                + "once the work stops."),
        new("2.3.1", "Three Flashes or Below Threshold", "A", Supports, [Review], "Nothing flashes."),
        new("2.4.1", "Bypass Blocks", "A", Supports, [Tests],
            "An [app shell](components/app-shell) starts with a link that skips to the content. A page without one "
                + "needs a link of its own."),
        new("2.4.2", "Page Titled", "A", Supports, [Tests],
            "A window that a [dock manager](components/dock-manager) opens has its panel's title. Your app must "
                + "title its own pages, such as with Blazor's `PageTitle`."),
        new("2.4.3", "Focus Order", "A", Supports, [Tests],
            "Tab goes through controls in an order that makes sense, and focus returns to what opened a dialog or a "
                + "menu once it closes."),
        new("2.4.4", "Link Purpose (In Context)", "A", Supports, [Axe], "Links are named by the text you give them."),
        NotApplicable("2.4.5", "Multiple Ways", "AA",
            "Your app decides how people find a page, such as with a menu and a search."),
        new("2.4.6", "Headings and Labels", "AA", Supports, [Review],
            "Built-in headings and labels say what they're for. Your app words its own."),
        new("2.4.7", "Focus Visible", "AA", Supports, [Tests],
            "Whatever has focus shows a ring, an outline or a thicker line, in forced colors too. In the box of a "
                + "[command palette](components/command-palette), the text cursor shows it."),
        new("2.4.11", "Focus Not Obscured (Minimum)", "AA", Supports, [Tests],
            "App shell bars, the headings of grids and schedulers, and dialog buttons leave room for the control in "
                + "focus."),
        new("2.5.1", "Pointer Gestures", "A", Supports, [Tests],
            "Whatever takes two fingers or a swipe also has buttons, such as zooming or turning a slide. If you hide "
                + "a component's zoom buttons, supply your own."),
        new("2.5.2", "Pointer Cancellation", "A", Supports, [Tests],
            "Buttons act when the press ends, and Escape puts back an item being dragged. What acts sooner can be "
                + "undone with another press: sliders and color pads move at once, a number field's step buttons "
                + "repeat while held, and a data grid with `SelectionFollowsFocus` selects the row pressed."),
        new("2.5.3", "Label in Name", "A", Supports, [Axe],
            "Built-in names contain the visible text. So must any `AriaLabel` or `Labels` text you write, such as "
                + "for a [carousel](components/carousel) whose buttons show your own content."),
        NotApplicable("2.5.4", "Motion Actuation", "A", "No component reacts to the device being moved."),
        new("2.5.7", "Dragging Movements", "AA", Partially, [Tests],
            "Drags have a button, a menu or a click that does the same, with these exceptions: reordering "
                + "[tabs](components/tabs), unless your app adds buttons for it; widening the PDF viewer's side "
                + "panel; choosing a range of slots in a [scheduler](components/scheduler) or of cells in a [data "
                + "grid](components/data-grid); and, in a [tree view](components/tree-view) or tree grid that limits "
                + "where rows can be dropped, some moves to another parent."),
        new("2.5.8", "Target Size (Minimum)", "AA", Supports, [Axe, Tests],
            "Controls are at least 24 by 24 pixels, or have that much room around them. As the criterion allows, a "
                + "slider counts as one target, and a thin slice or a crowded point in a chart is only as big as its "
                + "value makes it."),
        new("3.1.1", "Language of Page", "A", Supports, [Review],
            "A window that a [dock manager](components/dock-manager) opens has your page's language. Your app must "
                + "set `lang` on the `html` element of its own pages."),
        new("3.1.2", "Language of Parts", "AA", Supports, [Axe, Review],
            "Built-in text comes in [ten languages](guides/localization) and follows the app's language. Mark a "
                + "passage in another language with `lang`."),
        new("3.2.1", "On Focus", "A", Supports, [Review], "Focus alone never opens a page or submits a form."),
        new("3.2.2", "On Input", "A", Partially, [Tests, Review],
            "Changing a field never submits a form. In a [pagination](components/pagination) with `PageHref`, "
                + "though, typing a page's number goes to that page, and choosing a page size goes to the list's "
                + "first page."),
        NotApplicable("3.2.3", "Consistent Navigation", "AA", "Your app places its navigation."),
        new("3.2.4", "Consistent Identification", "AA", Partially, [Review],
            "Built-in buttons that do the same thing have the same name and icon in every component, with one "
                + "exception: the button that closes an [alert](components/alert) is named \"Close\", and a "
                + "[banner](components/banner)'s and a [toast](components/toast)'s \"Dismiss\"."),
        NotApplicable("3.2.6", "Consistent Help", "A", "Your app places its help."),
        new("3.3.1", "Error Identification", "A", Supports, [Tests],
            "A field that fails a check says why in words, tied to the field, and submitting a form moves focus to "
                + "the first one.")
        {
            DependsOnScreenReader = true,
        },
        new("3.3.2", "Labels or Instructions", "A", Supports, [Tests],
            "Fields show a label and a hint, and a mark when they're required. Your app words them, and analyzer "
                + "TB004 warns about a field without a label."),
        new("3.3.3", "Error Suggestion", "AA", Supports, [Tests],
            "Built-in messages say what the field takes, such as its earliest date. Your app words its own."),
        NotApplicable("3.3.4", "Error Prevention (Legal, Financial, Data)", "AA",
            "Where people make a legal or financial commitment, or change or delete saved data, your app must let "
                + "them check, undo or confirm it. A [popconfirm](components/popconfirm) can ask first."),
        NotApplicable("3.3.7", "Redundant Entry", "A", "Your app decides what its forms ask for."),
        new("3.3.8", "Accessible Authentication (Minimum)", "AA", Supports, [Tests],
            "Password and [code fields](components/code-field) take pasted text and work with password managers. "
                + "Your app's sign-in must offer a way in that doesn't depend on solving a puzzle or remembering "
                + "something."),
        new("4.1.2", "Name, Role, Value", "A", Supports, [Axe, Tests],
            "Components use native elements where they can and WAI-ARIA patterns where they can't. Your app names "
                + "its controls, and analyzer TB001 warns about one without a name.")
        {
            DependsOnScreenReader = true,
        },
        new("4.1.3", "Status Messages", "AA", Partially, [Tests],
            "Toasts, search results, loading and errors are read out without focus moving. These aren't: a PDF that "
                + "fails to open; how many options match in a filtered [select](components/select) with "
                + "`Virtualize`; who is typing in a [chat](components/chat); the error mark of a "
                + "[tab](components/tabs) or [accordion](components/accordion) item as it appears; and, on .NET 11, "
                + "\"Checking…\" in a data grid or property grid. Your app must announce its own changes, such as a "
                + "banner that appears, with the [announcer](guides/announcements).")
        {
            DependsOnScreenReader = true,
        },
    ];

    private static ConformanceResult NotApplicable(string number, string name, string level, string remarks) =>
        new(number, name, level, Conformance.NotApplicable, [], remarks);
}
