using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trailblazor.PdfViewer;

/// <summary>
/// A rectangle on a page. By default it's in page space: PDF user-space units, measured from the top-left corner of the
/// unrotated crop box, with y growing downward, and it stays attached to the page's content at any zoom or rotation.
/// With <see cref="PdfCoordinates.Display"/>, it's measured against the page as presented instead.
/// </summary>
public readonly record struct PageRect(double X, double Y, double Width, double Height);

/// <summary>
/// How a region is drawn: its border and fill. A value left null in a region's own style comes from
/// <see cref="TbPdfViewer.RegionStyle"/>, and one null there too keeps the viewer's default.
/// </summary>
public sealed record PdfRegionStyle
{
    /// <summary>
    /// Border color, as any CSS color. For a color that suits both white and dark pages, give one for each, as in
    /// <c>light-dark(#1565c0, #90caf9)</c>: it follows the page's own color, not the app's theme.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Color { get; init; }

    /// <summary>Fill color, as any CSS color, with <c>light-dark()</c> as for <see cref="Color"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Fill { get; init; }

    /// <summary>
    /// Border width: <see cref="PdfLength.PageUnits"/>, which scale with the zoom like the page, or any CSS
    /// length, such as <c>"2px"</c>, which stays the same on screen. The border is drawn inside the rectangle, so its
    /// outer edge is the rectangle's edge.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PdfLength? BorderWidth { get; init; }

    /// <summary>
    /// How the border is drawn, solid by default. Unlike color, it survives high contrast modes, which replace every
    /// border's color with the same system color, so it can tell kinds of region apart there.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PdfBorderStyle? BorderStyle { get; init; }
}

/// <summary>The shape a region draws within its rectangle.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfRegionShape>))]
public enum PdfRegionShape
{
    /// <summary>The rectangle, with its border and fill.</summary>
    [JsonStringEnumMemberName("rect")] Rectangle,

    /// <summary>
    /// A line from the rectangle's top-left corner to its bottom-right, in the coordinates regions use, drawn in the
    /// border's color, width and style at any rotation. A rectangle with no height or width gives a horizontal or
    /// vertical line. A 24px band along the line catches the pointer, so regions under the rest of its rectangle stay
    /// reachable.
    /// </summary>
    [JsonStringEnumMemberName("line")] Line,
}

/// <summary>How a region's border is drawn.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfBorderStyle>))]
public enum PdfBorderStyle
{
    /// <summary>One continuous line.</summary>
    [JsonStringEnumMemberName("solid")] Solid,

    /// <summary>A line of dashes.</summary>
    [JsonStringEnumMemberName("dashed")] Dashed,

    /// <summary>A line of dots.</summary>
    [JsonStringEnumMemberName("dotted")] Dotted,

    /// <summary>Two parallel lines.</summary>
    [JsonStringEnumMemberName("double")] Double,
}

/// <summary>Which way a <see cref="PdfGuide"/> runs across its region's rectangle.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfGuideAxis>))]
public enum PdfGuideAxis
{
    /// <summary>From the rectangle's top edge to its bottom edge.</summary>
    [JsonStringEnumMemberName("vertical")] Vertical,

    /// <summary>From the rectangle's left edge to its right edge.</summary>
    [JsonStringEnumMemberName("horizontal")] Horizontal,
}

/// <summary>
/// A line a region draws inside its rectangle, such as a table's column or row separator. It's part of the region's
/// element, so it moves and scales with the region during a drag, nudge or resize. It takes no pointer input and is
/// hidden from assistive technology, and it's drawn in the region's color and border width: those of its
/// <see cref="PdfRegion.Style"/>, then <see cref="TbPdfViewer.RegionStyle"/>, or the
/// <c>--tb-pdf-region-color</c> and <c>--tb-pdf-region-border-width</c> properties.
/// </summary>
/// <param name="Axis">Which way the line runs, in the unrotated coordinates regions use.</param>
/// <param name="Fraction">
/// Where the line is, from 0 to 1: a fraction of the rectangle's width from its left edge for a vertical line, or of
/// its height from its top edge for a horizontal one.
/// </param>
/// <exception cref="ArgumentOutOfRangeException">The fraction isn't from 0 to 1.</exception>
public sealed record PdfGuide(PdfGuideAxis Axis, double Fraction)
{
    /// <summary>
    /// Where the line is, from 0 to 1: a fraction of the rectangle's width from its left edge for a vertical line, or
    /// of its height from its top edge for a horizontal one.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The fraction isn't from 0 to 1.</exception>
    public double Fraction { get; init => field = Checked(value); } = Checked(Fraction);

    /// <summary>
    /// How the line is drawn. Null draws a solid line. Like a region's border style, it survives high contrast modes,
    /// so it can tell kinds of line apart there.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PdfBorderStyle? LineStyle { get; init; }

    private static double Checked(double fraction) => fraction is >= 0 and <= 1 ? fraction
        : throw new ArgumentOutOfRangeException(nameof(Fraction), fraction, "A guide's fraction must be from 0 to 1.");
}

/// <summary>
/// A length that is either a CSS length, such as <c>"2px"</c>, or a number of page units, in the coordinates regions
/// use, which scale with the zoom. A string converts to a CSS length, so <c>BorderWidth = "2px"</c> works.
/// </summary>
[JsonConverter(typeof(PdfLengthJsonConverter))]
public readonly record struct PdfLength
{
    private PdfLength(string? cssLength, double? pageUnits)
    {
        CssLength = cssLength;
        PageUnitCount = pageUnits;
    }

    /// <summary>The CSS length, or null when the length is in page units.</summary>
    public string? CssLength { get; }

    /// <summary>The number of page units, or null when the length is a CSS length.</summary>
    public double? PageUnitCount { get; }

    /// <summary>A CSS length, such as <c>"2px"</c>, which stays the same on screen at any zoom.</summary>
    public static PdfLength Css(string length) => new(length, null);

    /// <summary>A number of units in the coordinates regions use, which scales with the zoom like the page.</summary>
    public static PdfLength PageUnits(double units) => new(null, units);

    /// <summary>Lets a CSS length, such as <c>"2px"</c>, be used directly as a length.</summary>
    public static implicit operator PdfLength(string cssLength) => Css(cssLength);
}

/// <summary>
/// Writes a page-unit length as a number and a CSS length as a string, which is how the viewer reads them.
/// </summary>
internal sealed class PdfLengthJsonConverter : JsonConverter<PdfLength>
{
    public override PdfLength Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Number
            ? PdfLength.PageUnits(reader.GetDouble())
            : PdfLength.Css(reader.GetString() ?? "");

    public override void Write(Utf8JsonWriter writer, PdfLength value, JsonSerializerOptions options)
    {
        // A default PdfLength is neither kind. It's written as null, which leaves the width unset, so the viewer's
        // default applies.
        if (value.PageUnitCount is { } units)
        {
            writer.WriteNumberValue(units);
        }
        else if (value.CssLength is { } length)
        {
            writer.WriteStringValue(length);
        }
        else
        {
            writer.WriteNullValue();
        }
    }
}

/// <summary>What the draw tool gives each new region.</summary>
public sealed record PdfDrawDefaults
{
    /// <summary>How each region the user draws looks, including the draft while it's being drawn.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PdfRegionStyle? Style { get; init; }

    /// <summary>The accessible name given to each region the user draws, such as "Note".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Label { get; init; }

    /// <summary>The application's own category for the new region, which comes back on it in
    /// <see cref="TbPdfViewer.OnRegionDrawn"/> and <see cref="TbPdfViewer.OnRegionsChanged"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Kind { get; init; }

    /// <summary>Classes from your own CSS, separated by spaces.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CssClass { get; init; }

    /// <summary>
    /// Your own values, shown as <c>data-app-*</c> attributes so tests can find regions by them. Keys start with a
    /// lowercase letter and contain only lowercase letters, digits and hyphens.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? AppData { get; init; }
}

/// <summary>
/// An app-defined region on a page, displayed as a real DOM element with <c>data-region-id</c> set to its ID while its
/// page is mounted. A null <paramref name="Page"/> shows it on the current page, clipped where that page is smaller
/// than its rectangle.
/// </summary>
/// <param name="Id">The region's ID, unique in the viewer, shown as <c>data-region-id</c>.</param>
/// <param name="Page">The page the region is on, counting from 1, or null for the current page.</param>
/// <param name="Rect">Where the region is on its page, in the coordinates the viewer is set to use.</param>
public sealed record PdfRegion(string Id, int? Page, PageRect Rect)
{
    /// <summary>A locked region can be selected, but not moved, resized or deleted by the user.</summary>
    public bool Locked { get; init; }

    /// <summary>Whether the user can select the region. On by default; an unselectable region is displayed, but ignores
    /// pointer and keyboard input.</summary>
    public bool Selectable { get; init; } = true;

    /// <summary>
    /// A hidden region is neither visible nor reachable by pointer or keyboard, and keeps its other state.
    /// </summary>
    public bool Hidden { get; init; }

    /// <summary>
    /// A decorative region is drawn, but hidden from assistive technology and left out of its page's region list and
    /// numbering. The user can't focus or select it, and the pointer reaches the page or the region under it. Use it
    /// for marks the user reads but doesn't act on, such as highlights, table lines or comparison overlays.
    /// </summary>
    public bool Decorative { get; init; }

    /// <summary>
    /// Whether the user can still select and edit the region while <see cref="TbPdfViewer.ReadOnly"/> is on. Set it on
    /// a region a dialog puts on the page for the user to adjust.
    /// </summary>
    public bool EditableWhenReadOnly { get; init; }

    /// <summary>
    /// The region's place in the order the arrow keys move focus through its page's regions. Lower values come first,
    /// and ties follow reading order. Leave it at 0 for reading order, or set it to each region's position in a list
    /// of your own so the arrow keys follow that list.
    /// </summary>
    public int FocusOrder { get; init; }

    /// <summary>
    /// The accessible name. Without one, it's "Region 3 on page 2" or similar, with a number unique on its page.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Label { get; init; }

    /// <summary>
    /// The application's own category for this region, such as "heading", shown as <c>data-region-kind</c>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Kind { get; init; }

    /// <summary>
    /// Classes from your own CSS, separated by spaces, so you can style states such as emphasis in your stylesheet
    /// rather than with raw colors or widths.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CssClass { get; init; }

    /// <summary>
    /// Your own values, shown as <c>data-app-*</c> attributes so tests can find regions by them. Keys start with a
    /// lowercase letter and contain only lowercase letters, digits and hyphens.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? AppData { get; init; }

    /// <summary>How the region is drawn: its border and fill. Null takes <see cref="TbPdfViewer.RegionStyle"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PdfRegionStyle? Style { get; init; }

    /// <summary>The shape drawn within <see cref="Rect"/>: the rectangle itself, or a line across it.</summary>
    public PdfRegionShape Shape { get; init; }

    /// <summary>
    /// Lines the region draws inside its rectangle, at fractions of its width or height, such as a table's column and
    /// row separators. They follow the region live in a drag, nudge or resize, and turn with the page. Only a
    /// <see cref="PdfRegionShape.Rectangle"/> draws them; a <see cref="PdfRegionShape.Line"/> ignores them.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PdfGuide>? Guides { get; init; }

    /// <summary>
    /// Compares <see cref="AppData"/> by its entries and <see cref="Guides"/> by its items rather than by reference,
    /// so regions with the same values are equal. The viewer sends a region again only when it differs from what it
    /// last sent.
    /// </summary>
    public bool Equals(PdfRegion? other) =>
        other is not null && Id == other.Id && Page == other.Page && Rect == other.Rect && Locked == other.Locked
        && Selectable == other.Selectable && Hidden == other.Hidden && Decorative == other.Decorative
        && EditableWhenReadOnly == other.EditableWhenReadOnly && FocusOrder == other.FocusOrder && Label == other.Label
        && Kind == other.Kind
        && CssClass == other.CssClass && Style == other.Style && Shape == other.Shape
        && SameEntries(AppData, other.AppData) && SameItems(Guides, other.Guides);

    /// <summary>A hash code that agrees with <see cref="Equals(PdfRegion?)"/>.</summary>
    public override int GetHashCode() => HashCode.Combine(Id, Page, Rect, Kind, Label);

    private static bool SameItems(IReadOnlyList<PdfGuide>? first, IReadOnlyList<PdfGuide>? second) =>
        ReferenceEquals(first, second) || (first is not null && second is not null && first.SequenceEqual(second));

    private static bool SameEntries(IReadOnlyDictionary<string, string>? first,
        IReadOnlyDictionary<string, string>? second) =>
        ReferenceEquals(first, second) || (first is not null && second is not null && first.Count == second.Count
            && first.All(entry => second.TryGetValue(entry.Key, out var value) && value == entry.Value));
}

/// <summary>What the pointer does on the viewer's pages.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfTool>))]
public enum PdfTool
{
    /// <summary>Selects, moves and resizes regions, and selects text.</summary>
    [JsonStringEnumMemberName("select")] Select,

    /// <summary>
    /// Draws a new rectangle with a drag, and selects and moves regions as the select tool does, but shows no resize
    /// handles. With <see cref="PdfViewerOptions.DrawOverRegions"/> on, a press on a region draws instead. The keys on
    /// a focused region, including those that resize it, work either way.
    /// </summary>
    [JsonStringEnumMemberName("draw-rect")] DrawRectangle,

    /// <summary>Does nothing to regions, which the pointer passes through.</summary>
    [JsonStringEnumMemberName("none")] None,
}

/// <summary>A zoom that follows the viewer's size.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfZoomMode>))]
public enum PdfZoomMode
{
    /// <summary>The page's width, or that of two pages side by side, fills the viewer's, inside its padding.</summary>
    [JsonStringEnumMemberName("fit-width")] FitWidth,

    /// <summary>The whole page fits in the viewer, or both when two are side by side.</summary>
    [JsonStringEnumMemberName("fit-page")] FitPage,
}

/// <summary>Which colors <see cref="TbPdfViewer"/> shows a document's pages in. Printing, downloading and the images
/// from <see cref="PdfViewerController.GetThumbnailUrlAsync"/> always keep the document's own; those from
/// <see cref="PdfViewerController.GetShownThumbnailUrlAsync"/> match the pages.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfPageColors>))]
public enum PdfPageColors
{
    /// <summary>The document's own colors, whatever the app's theme.</summary>
    [JsonStringEnumMemberName("original")] Original,

    /// <summary>
    /// Light text on dark paper. Other colors keep their hue, and photos keep their own colors. An image that's mostly
    /// white, such as a scan or a pasted chart, goes dark with the page. The <c>--tb-pdf-dark-paper</c> and
    /// <c>--tb-pdf-dark-text</c> custom properties set the two colors, and paper lighter than the text, such as sepia,
    /// tints the page instead.
    /// </summary>
    [JsonStringEnumMemberName("dark")] Dark,

    /// <summary>Like <see cref="Dark"/> while the page around the viewer shows a dark theme, and
    /// <see cref="Original"/> otherwise. It follows the CSS <c>color-scheme</c> there, which Trailblazor's themes
    /// set.</summary>
    [JsonStringEnumMemberName("theme")] Theme,
}

/// <summary>How <see cref="TbPdfViewer"/> lays out a document's pages.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfLayout>))]
public enum PdfLayout
{
    /// <summary>
    /// Every page in one column that the user scrolls through. Only the pages near the view are mounted: their canvas,
    /// text and regions are in the DOM, while the others are placeholders of the page's size.
    /// </summary>
    [JsonStringEnumMemberName("continuous")] Continuous,

    /// <summary>
    /// One page at a time, or two with a <see cref="TbPdfViewer.Spread"/>. The viewer turns pages only when asked to,
    /// such as by its toolbar. The pages before and after are painted ahead, within
    /// <see cref="PdfViewerOptions.CanvasBudget"/>, so a turn to either shows at once.
    /// </summary>
    [JsonStringEnumMemberName("single-page")] SinglePage,
}

/// <summary>Which pages <see cref="TbPdfViewer"/> shows side by side.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfSpread>))]
public enum PdfSpread
{
    /// <summary>None: every page has a row of its own.</summary>
    [JsonStringEnumMemberName("none")] None,

    /// <summary>Pages 1 and 2, then 3 and 4, and so on.</summary>
    [JsonStringEnumMemberName("pairs")] Pairs,

    /// <summary>Page 1 alone, as a book's cover, then pages 2 and 3, 4 and 5, and so on.</summary>
    [JsonStringEnumMemberName("pairs-with-cover")] PairsWithCover,
}

/// <summary>What region rectangles are measured against.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfCoordinates>))]
public enum PdfCoordinates
{
    /// <summary>The unrotated page, so a rectangle stays attached to the page's content at any rotation.</summary>
    [JsonStringEnumMemberName("page")] Page,

    /// <summary>
    /// The page as presented after rotation, including its UserUnit, so a rectangle keeps its numbers when a page
    /// rotates.
    /// </summary>
    [JsonStringEnumMemberName("display")] Display,
}

/// <summary>Where a region catches the pointer.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfRegionHitArea>))]
public enum PdfRegionHitArea
{
    /// <summary>The region's whole area.</summary>
    [JsonStringEnumMemberName("fill")] Fill,

    /// <summary>
    /// A band along its edges, so regions inside or behind it stay reachable. A very small region still catches the
    /// pointer everywhere. A selected one does too, except while the draw tool is active, so a draw can start inside
    /// it.
    /// </summary>
    [JsonStringEnumMemberName("border")] Border,
}

/// <summary>
/// A key held with an arrow key to move a region or take the large step. Shift isn't one, because it resizes.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfKeyModifier>))]
public enum PdfKeyModifier
{
    /// <summary>The Ctrl key.</summary>
    [JsonStringEnumMemberName("ctrl")] Control,

    /// <summary>The Alt key, or Option on a Mac.</summary>
    [JsonStringEnumMemberName("alt")] Alt,

    /// <summary>The Command key on a Mac, and the Windows key elsewhere.</summary>
    [JsonStringEnumMemberName("meta")] Meta,
}

/// <summary>
/// How the viewer behaves. Passing a different record takes effect at once, without ending a gesture in progress, and
/// the page repaints only when <see cref="HideFormFields"/> or <see cref="Coordinates"/> changes.
/// </summary>
public sealed record PdfViewerOptions
{
    /// <summary>
    /// The zoom each document opens at. A change takes effect at once while no document is open, and otherwise when
    /// the next one opens. With <see cref="KeepZoom"/> on, the zoom carries over from one document to the next
    /// instead, so only a change made while no document is open takes effect.
    /// </summary>
    public PdfZoomMode InitialZoom { get; init; } = PdfZoomMode.FitWidth;

    /// <summary>
    /// Whether a document that opens keeps the zoom the last one had, instead of opening at <see cref="InitialZoom"/>.
    /// </summary>
    public bool KeepZoom { get; init; }

    /// <summary>
    /// Whether a document that opens keeps the viewing rotation the last one had, instead of opening with none. The
    /// toolbar's Rotate button and <see cref="PdfViewerController.SetRotationAsync"/> set that rotation.
    /// </summary>
    public bool KeepRotation { get; init; }

    /// <summary>
    /// How many bytes the pages' canvases may hold together, at four bytes a pixel. In the continuous layout, pages
    /// out of view keep their canvases only while they fit, and the farthest are unmounted first. In the single-page
    /// layout, the pages before and after the one shown are painted ahead only while they fit. Pages in view always
    /// get a canvas, so a few large pages at a high zoom can take more. A value that isn't positive is ignored. Defaults to
    /// 192 MiB.
    /// </summary>
    public long CanvasBudget { get; init; } = 192L * 1024 * 1024;

    /// <summary>Leaves form fields unpainted, while other annotations still appear.</summary>
    public bool HideFormFields { get; init; }

    /// <summary>
    /// Whether keys edit regions: <see cref="KeyboardMoveModifier"/> with an arrow key moves the focused region and
    /// with Shift resizes it, Delete asks to delete it, and Escape clears the selection, or reaches your application
    /// when nothing is selected. Arrow keys, Home and End move focus between regions, and Space and Enter select,
    /// either way. On by default; turn this off if your application handles the editing keys itself.
    /// </summary>
    public bool KeyboardEditing { get; init; } = true;

    /// <summary>
    /// How far <see cref="KeyboardMoveModifier"/> with an arrow key moves or resizes the focused region, in page units.
    /// A value that isn't a positive number is ignored.
    /// </summary>
    public double KeyboardStep { get; init; } = 1;

    /// <summary>
    /// How far an arrow key goes while <see cref="KeyboardLargeStepModifier"/> is held as well, in page units. A value
    /// that isn't a positive number is ignored.
    /// </summary>
    public double KeyboardLargeStep { get; init; } = 10;

    /// <summary>
    /// The key that, held with an arrow key, moves or resizes the region rather than moving focus. It has to differ
    /// from <see cref="KeyboardLargeStepModifier"/>; <see cref="TbPdfViewer"/> throws an
    /// <see cref="ArgumentException"/> if they're the same.
    /// </summary>
    public PdfKeyModifier KeyboardMoveModifier { get; init; } = PdfKeyModifier.Alt;

    /// <summary>
    /// The key that, held with <see cref="KeyboardMoveModifier"/> and an arrow key, takes the large step.
    /// </summary>
    public PdfKeyModifier KeyboardLargeStepModifier { get; init; } = PdfKeyModifier.Control;

    /// <summary>
    /// Whether a region is selected when it takes focus, by Tab or an arrow key. When off, moving focus through the
    /// regions changes nothing in your application: Space or Enter selects the focused region, and so does moving it
    /// with a key. Clicking selects either way.
    /// </summary>
    public bool SelectOnFocus { get; init; }

    /// <summary>
    /// Rounds the edges of rectangles the user creates or changes to whole page units, keeping them on the page. The
    /// width and height are the distances between the rounded edges, not rounded on their own.
    /// </summary>
    public bool RoundCoordinates { get; init; }

    /// <summary>
    /// Whether a region the user draws is selected once it's one of the viewer's regions. Leave it off if your
    /// application selects new regions itself.
    /// </summary>
    public bool SelectOnCreate { get; init; }

    /// <summary>
    /// Whether the draw tool draws over regions. When off, a press on a region selects it and a drag moves it, as with
    /// the select tool, so only a press elsewhere on the page draws. The keys on a focused region work either way.
    /// </summary>
    public bool DrawOverRegions { get; init; }

    /// <summary>
    /// Whether clicks without a drag also draw, move and resize regions, for users who can't drag. On by default. With
    /// the draw tool, one click sets a rectangle's first corner and the next its opposite one; a click on a selected
    /// region, or one of its handles, picks it up, and the next puts it down. When off, the pointer draws, moves and
    /// resizes only by dragging, and a click only selects a region or clears the selection. WCAG 2.5.7 asks for a way
    /// to do each with a pointer and no dragging, so if you turn this off, offer another, such as fields for a region's
    /// position and size.
    /// </summary>
    public bool ClickEditing { get; init; } = true;

    /// <summary>
    /// Whether a press with the primary button outside the viewer clears the selection, as a press on empty page area
    /// does. It leaves the selection alone while the viewer is read-only, or when something stops the press from
    /// propagating to the document.
    /// </summary>
    public bool ClearSelectionOnOutsidePress { get; init; }

    /// <summary>Whether Ctrl+wheel, a trackpad pinch and a two-finger pinch on a touch screen zoom the pages. On by
    /// default.</summary>
    public bool WheelZoom { get; init; } = true;

    /// <summary>What region rectangles are measured against.</summary>
    public PdfCoordinates Coordinates { get; init; } = PdfCoordinates.Page;

    /// <summary>Where regions catch the pointer.</summary>
    public PdfRegionHitArea RegionHitArea { get; init; } = PdfRegionHitArea.Fill;
}

/// <summary>Whether a change came from the person using the viewer or from the application's code.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ChangeOrigin>))]
public enum ChangeOrigin
{
    /// <summary>The person using the viewer made the change.</summary>
    [JsonStringEnumMemberName("user")] User,

    /// <summary>The application's code made the change.</summary>
    [JsonStringEnumMemberName("api")] Api,
}

/// <summary>How the user changed a region's rectangle.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EditGesture>))]
public enum EditGesture
{
    /// <summary>Dragging the region, or putting it down with a click after a click picked it up.</summary>
    [JsonStringEnumMemberName("move")] Move,

    /// <summary>
    /// Dragging a handle, putting one down with a click after a click picked it up, or arrow keys with the move
    /// modifier and Shift. The arrow keys pressed while the move modifier stays down are one change, reported when it's
    /// released.
    /// </summary>
    [JsonStringEnumMemberName("resize")] Resize,

    /// <summary>
    /// Arrow keys with the move modifier, or a call to <see cref="PdfViewerController.MoveRegionByAsync"/>. The arrow
    /// keys pressed while the move modifier stays down are one change, reported when it's released.
    /// </summary>
    [JsonStringEnumMemberName("nudge")] Nudge,
}

/// <summary>A clockwise rotation in quarter turns.</summary>
public enum PageRotation
{
    /// <summary>Upright.</summary>
    None = 0,

    /// <summary>A quarter turn clockwise.</summary>
    Clockwise90 = 90,

    /// <summary>Upside down.</summary>
    Rotate180 = 180,

    /// <summary>Three quarter turns clockwise, which is a quarter turn counterclockwise.</summary>
    Clockwise270 = 270,
}

/// <summary>A page's label, and its size and total clockwise rotation in the coordinates regions use.</summary>
/// <param name="Page">The page's number, counting from 1.</param>
/// <param name="Label">The page's label, such as "iv" or "A-3", or null if the document defines none.</param>
/// <param name="Width">The page's width in the coordinates regions use.</param>
/// <param name="Height">The page's height in the coordinates regions use.</param>
/// <param name="Rotation">The page's total clockwise rotation, as it's displayed.</param>
public sealed record PageInfo(int Page, string? Label, double Width, double Height, PageRotation Rotation);

/// <summary>How <see cref="PdfViewerController.SearchAsync"/> matches text.</summary>
public sealed record PdfSearchOptions
{
    /// <summary>Whether case has to match, so "Total" doesn't match "total". Off by default.</summary>
    public bool CaseSensitive { get; init; }

    /// <summary>Whether a match has to be a whole word, so "cat" doesn't match "catalog". Off by default.</summary>
    public bool WholeWord { get; init; }
}

/// <summary>
/// Where a search stands. <paramref name="Query"/> is the text searched for, or empty when there's no search.
/// <paramref name="Index"/> is the current match's position among all of them, counting from 1, or 0 when there's no
/// match. <paramref name="Total"/> is how many matches the whole document has or, when the connection failed during the
/// search, how many were found before it stopped. <paramref name="Page"/> is the current match's page, or null when
/// there's no match.
/// </summary>
/// <param name="Query">The text searched for, or empty when there's no search.</param>
/// <param name="Index">The current match's position among all of them, counting from 1, or 0 with no match.</param>
/// <param name="Total">How many matches the whole document has or, when the connection failed during the search, how many
/// were found before it stopped.</param>
/// <param name="Page">The current match's page, or null with no match.</param>
public sealed record PdfSearchResult(string Query, int Index, int Total, int? Page);

/// <summary>
/// One of a search's matches, with enough of the page's text around it to tell it from the others. The text is as the
/// search reads it, so a ligature comes as its letters and a superscript as a plain digit.
/// </summary>
/// <param name="Index">The match's position among all of them, counting from 1, as <see cref="PdfSearchResult.Index"/>
/// does.</param>
/// <param name="Page">The page the match is on, counting from 1.</param>
/// <param name="Before">The text before the match, on one line. It starts with "…" where the page has more.</param>
/// <param name="Text">The match itself, with the page's own capitals and accents.</param>
/// <param name="After">The text after the match, on one line. It ends with "…" where the page has more.</param>
public sealed record PdfSearchMatch(int Index, int Page, string Before, string Text, string After);

/// <summary>A region the user changed.</summary>
/// <param name="Region">The region as it is now.</param>
/// <param name="Previous">The region as it was before.</param>
/// <param name="Gesture">How the user changed its rectangle, or null when the change left the rectangle as it was.
/// </param>
public sealed record RegionUpdate(PdfRegion Region, PdfRegion Previous, EditGesture? Gesture = null);

/// <summary>
/// What the user changed in one step: regions drawn, moved, resized or deleted. Removed regions are as they were.
/// Asynchronous handlers can finish out of order, so <paramref name="Sequence"/>, which counts every change to regions
/// and selection, tells which change is newest. Changes your own code makes aren't reported, except moves from
/// <see cref="PdfViewerController.MoveRegionByAsync"/>, which arrive as the user's nudges. A change the user makes
/// while one of yours is on its way to the browser wins over yours, so an update can arrive for a region you've just
/// removed from your list. Ignore it, and the next render removes the region again.
/// </summary>
/// <param name="Sequence">Counts every change to regions and selection, so the largest is the newest.</param>
/// <param name="Added">The regions the user drew.</param>
/// <param name="Updated">The regions the user moved or resized, each with how it was before.</param>
/// <param name="Removed">The regions the user deleted, as they were.</param>
public sealed record RegionsChangedArgs(long Sequence, IReadOnlyList<PdfRegion> Added,
    IReadOnlyList<RegionUpdate> Updated, IReadOnlyList<PdfRegion> Removed);

/// <summary>The user finished drawing a region. It's a draft, not yet one of the viewer's regions.</summary>
/// <param name="Region">The region drawn, with the draw tool's defaults.</param>
/// <param name="CancellationToken">Canceled if the draft is discarded while your handler is still running, because its
/// document closed or the viewer was disposed. Don't keep the region after that, or it's added to whatever document is
/// open by then.</param>
public sealed record RegionDrawnArgs(PdfRegion Region, CancellationToken CancellationToken);

/// <summary>The user pressed Delete on a region.</summary>
/// <param name="Region">The region, which is still one of the viewer's regions.</param>
public sealed record DeleteRequestedArgs(PdfRegion Region);

/// <summary>
/// The selection changed. The user selects one region at a time, but
/// <see cref="PdfViewerController.SelectRegionsAsync"/> can select any number, so the IDs themselves aren't sent.
/// <see cref="PdfViewerController.GetSelectedRegionIdsAsync"/> returns the current selection's IDs, which can be newer
/// than this notification.
/// </summary>
/// <param name="Sequence">Counts every change to regions and selection, so the largest is the newest.</param>
/// <param name="Origin">Whether the user or your code made the change.</param>
/// <param name="PrimaryId">The region selected last, or null when nothing is selected.</param>
/// <param name="Count">How many regions are selected.</param>
public sealed record SelectionChangedArgs(long Sequence, ChangeOrigin Origin, string? PrimaryId, int Count);

/// <summary>An entry in a document's outline, its table of contents.</summary>
/// <param name="Title">The entry's title.</param>
/// <param name="Page">The page it goes to, or null for one that goes elsewhere, such as a web address.</param>
/// <param name="Items">The entries nested under it, in order.</param>
public sealed record PdfOutlineItem(string Title, int? Page, IReadOnlyList<PdfOutlineItem> Items);

/// <summary>An entry in a document's list of layers, which a PDF calls optional content: a layer, which shows or
/// doesn't, or a heading over others.</summary>
/// <param name="Id">Names the layer in <see cref="PdfViewerController.SetLayersVisibleAsync"/>. Null for a heading.
/// </param>
/// <param name="Name">The name the document gives it, or null for the heading over layers the document leaves out of
/// its own list.</param>
/// <param name="Visible">Whether the layer shows now or, for a heading, whether any layer under it does.</param>
/// <param name="Items">The entries under a heading, in order. Empty for a layer.</param>
public sealed record PdfLayer(string? Id, string? Name, bool Visible, IReadOnlyList<PdfLayer> Items);

/// <summary>What a document says about itself. Anything it doesn't say is null.</summary>
public sealed record PdfDocumentProperties
{
    /// <summary>The document's title.</summary>
    public string? Title { get; init; }

    /// <summary>Who wrote it, with a comma and a space between several names.</summary>
    public string? Author { get; init; }

    /// <summary>What it's about.</summary>
    public string? Subject { get; init; }

    /// <summary>Its keywords, as the document writes them.</summary>
    public string? Keywords { get; init; }

    /// <summary>The program it was written in, such as a word processor.</summary>
    public string? Creator { get; init; }

    /// <summary>The program that made the PDF.</summary>
    public string? Producer { get; init; }

    /// <summary>When it was made, at the offset from UTC the document gives, or in UTC if it gives none.</summary>
    public DateTimeOffset? Created { get; init; }

    /// <summary>When it last changed, with its offset from UTC chosen as for <see cref="Created"/>.</summary>
    public DateTimeOffset? Modified { get; init; }

    /// <summary>The version of PDF it's written in, such as <c>1.7</c>.</summary>
    public string? PdfVersion { get; init; }

    /// <summary>The file's size in bytes, or null if the browser can't tell.</summary>
    public long? FileSize { get; init; }
}

/// <summary>A file attached to a document.</summary>
/// <param name="Id">Tells the document's attachments apart, since two can have the same file name.</param>
/// <param name="FileName">The file's name, such as <c>data.csv</c>.</param>
/// <param name="Description">What the document says about the file, or null if it says nothing.</param>
public sealed record PdfAttachment(string Id, string FileName, string? Description);

/// <summary>A document needs a password to open, and the viewer waits for one.</summary>
/// <param name="Incorrect">Whether the password tried last was wrong.</param>
public sealed record PasswordRequiredArgs(bool Incorrect);

/// <summary>The zoom the viewer shows changed.</summary>
/// <param name="Zoom">The zoom, where 1 is 100%.</param>
/// <param name="Mode">The fit mode that worked the zoom out, or null for a zoom set as a number.</param>
public sealed record ZoomChangedArgs(double Zoom, PdfZoomMode? Mode);

/// <summary>A document opened.</summary>
/// <param name="PageCount">How many pages it has.</param>
public sealed record DocumentLoadedArgs(int PageCount);

/// <summary>The current page changed.</summary>
/// <param name="Page">The new current page, counting from 1.</param>
public sealed record PageChangedArgs(int Page);

/// <summary>What went wrong, in a <see cref="PdfError"/>.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PdfErrorCode>))]
public enum PdfErrorCode
{
    /// <summary>The document couldn't open, for a reason the other codes don't cover.</summary>
    [JsonStringEnumMemberName("unknown")] Unknown,

    /// <summary>The file isn't a PDF, or is too damaged to open.</summary>
    [JsonStringEnumMemberName("invalid-pdf")] InvalidPdf,

    /// <summary>
    /// The document couldn't be fetched. For a URL source, this also covers any error that the other codes don't.
    /// </summary>
    [JsonStringEnumMemberName("network")] Network,

    /// <summary>
    /// The document is encrypted and no password was given: the user gave up the prompt, or nothing asks for one.
    /// </summary>
    [JsonStringEnumMemberName("password-required")] PasswordRequired,

    /// <summary>The password given for an encrypted document is wrong. The viewer doesn't raise it, since it asks
    /// again instead.</summary>
    [JsonStringEnumMemberName("password-incorrect")] PasswordIncorrect,

    /// <summary>A page couldn't be loaded. The document stays open.</summary>
    [JsonStringEnumMemberName("page")] Page,

    /// <summary>A page couldn't be painted. The document stays open.</summary>
    [JsonStringEnumMemberName("render")] Render,

    /// <summary>A command was rejected. The document stays open.</summary>
    [JsonStringEnumMemberName("command")] Command,
}

/// <summary>
/// A viewer failure. <paramref name="DocumentClosed"/> tells whether the document failed to open and is now closed.
/// </summary>
/// <param name="Code">What went wrong.</param>
/// <param name="Message">A description for logs and developers, in English, not for users.</param>
/// <param name="DocumentClosed">Whether the document failed to open and is now closed.</param>
public sealed record PdfError(PdfErrorCode Code, string Message,
    [property: JsonPropertyName("documentFailed")] bool DocumentClosed);
