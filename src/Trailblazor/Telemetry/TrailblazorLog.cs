using Microsoft.Extensions.Logging;

namespace Trailblazor;

// Every message Trailblazor logs, each with an event ID an app can filter or alert on. The IDs run from 47000 to 49999,
// a range ASP.NET Core and EF Core don't use, in blocks of a hundred, one to each area, so 30 areas fit. An ID is
// unique, and a shipped one never changes or comes back.
internal static partial class TrailblazorLog
{
    [LoggerMessage(47000, LogLevel.Warning, "{Component} {Name} failed to {Action}.")]
    public static partial void CallFailed(this ILogger logger, Exception exception, string component, string name,
        string action);

    [LoggerMessage(47100, LogLevel.Warning, "The grid {Grid} got the same Items collection back with {Count} items "
        + "instead of {Before}, so it was changed in place, and the grid still shows the rows it had. Pass a new "
        + "collection, call RefreshAsync after each change, or give the grid a RowVersion.")]
    public static partial void GridItemsChangedInPlace(this ILogger logger, string grid, int? count, int? before);

    [LoggerMessage(47101, LogLevel.Warning, "The grid {Grid} didn't keep its rows under PrerenderKey {Key}, so it asks "
        + "its DataProvider again once the page is interactive: rows of type {RowType} {Why}")]
    public static partial void GridRowsNotKept(this ILogger logger, Exception? exception, string grid, string? key,
        Type rowType, string why);

    [LoggerMessage(47102, LogLevel.Warning, "The grid {Grid} couldn't read the rows kept under PrerenderKey {Key}, so "
        + "it asks its DataProvider again. The row type must serialize to JSON and back.")]
    public static partial void GridKeptRowsUnreadable(this ILogger logger, Exception exception, string grid,
        string? key);

    [LoggerMessage(47103, LogLevel.Warning, "The grid {Grid} couldn't show the rows kept under PrerenderKey {Key}, so "
        + "it asks its DataProvider again: two of them have the same key. The row type must come back from JSON with "
        + "what its KeySelector reads.")]
    public static partial void GridKeptRowsShareAKey(this ILogger logger, string grid, string? key);

    [LoggerMessage(47200, LogLevel.Debug, "The tree {Tree} dropped an event for the key {Key}, which no row has "
        + "anymore.")]
    public static partial void TreeEventDropped(this ILogger logger, string tree, object key);

    [LoggerMessage(47201, LogLevel.Warning, "The tree {Tree} didn't keep its loaded children under PrerenderKey "
        + "{Key}, so it loads them again once the page is interactive: items of type {ItemType} {Why}")]
    public static partial void TreeChildrenNotKept(this ILogger logger, Exception? exception, string tree, string? key,
        Type itemType, string why);

    [LoggerMessage(47202, LogLevel.Warning, "The tree {Tree} couldn't read the children kept under PrerenderKey {Key}, "
        + "so it loads them again. The item type must serialize to JSON and back.")]
    public static partial void TreeKeptChildrenUnreadable(this ILogger logger, Exception exception, string tree,
        string? key);

    [LoggerMessage(47203, LogLevel.Warning, "The tree {Tree} couldn't take the children kept under PrerenderKey {Key}, "
        + "so it loads them again: two of their parents have the same key. The item type must come back from JSON "
        + "with what its KeySelector reads.")]
    public static partial void TreeKeptChildrenShareAKey(this ILogger logger, string tree, string? key);

    [LoggerMessage(47300, LogLevel.Warning, "{Shown} was shown, " + HostCheck.Missing)]
    public static partial void NoHostToShow(this ILogger logger, string shown);

    [LoggerMessage(47301, LogLevel.Warning, "The dialog {Title} has a TbDialogTitle, but ShowHeader is off, so the "
        + "title content doesn't show. Show the header, or put the content in the dialog's body.")]
    public static partial void DialogTitleHidden(this ILogger logger, string? title);

    [LoggerMessage(47400, LogLevel.Warning, "Palette {Palette} in {Mode} mode: {Foreground} on {Background} has a "
        + "contrast of {Ratio}:1, under the {Minimum}:1 minimum.")]
    public static partial void PaletteLowContrast(this ILogger logger, string palette, string mode, string foreground,
        string background, double ratio, double minimum);

    [LoggerMessage(47500, LogLevel.Error, "A callback that observes the viewport, its breakpoint or a media query "
        + "failed.")]
    public static partial void BrowserCallbackFailed(this ILogger logger, Exception exception);

    [LoggerMessage(47600, LogLevel.Warning, "Smart paste {Name} couldn't read the clipboard.")]
    public static partial void SmartPasteClipboardUnreadable(this ILogger logger, Exception exception, string? name);

    [LoggerMessage(47601, LogLevel.Warning, "Smart paste {Name} couldn't fill the form.")]
    public static partial void SmartPasteFillFailed(this ILogger logger, Exception exception, string? name);

    [LoggerMessage(47700, LogLevel.Warning, "Speech to text {Name} couldn't recognize a recording.")]
    public static partial void SpeechNotRecognized(this ILogger logger, Exception exception, string? name);

    [LoggerMessage(47800, LogLevel.Warning, "{Component} has no parameter {Name}, and HTML has no such attribute, so it "
        + "does nothing. Correct the name.")]
    public static partial void UnknownAttribute(this ILogger logger, string component, string name);

    [LoggerMessage(47900, LogLevel.Warning, "The scheduler {Scheduler} didn't keep its events under PrerenderKey {Key}, "
        + "so it asks its DataProvider again once the page is interactive: events of type {EventType} {Why}")]
    public static partial void SchedulerEventsNotKept(this ILogger logger, Exception? exception, string scheduler,
        string? key, Type eventType, string why);

    [LoggerMessage(47901, LogLevel.Warning, "The scheduler {Scheduler} couldn't read the events kept under "
        + "PrerenderKey {Key}, so it asks its DataProvider again. The event type must serialize to JSON and back.")]
    public static partial void SchedulerKeptEventsUnreadable(this ILogger logger, Exception exception,
        string scheduler, string? key);

    [LoggerMessage(48000, LogLevel.Warning, "The browser couldn't load {Script}, so the components that need it "
        + "don't work yet. Trailblazor tries again until it loads.")]
    public static partial void ScriptNotLoaded(this ILogger logger, Exception exception, string script);

    [LoggerMessage(48100, LogLevel.Warning, "{Page} sets {Callback} on {Component}, but renders it statically, so "
        + "no user action can run it. Give the page or the whole app an interactive render mode.")]
    public static partial void StaticCallback(this ILogger logger, string page, string callback, string component);
}
