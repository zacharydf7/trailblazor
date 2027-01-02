using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests;

// The Playwright helpers wait for an app's callbacks by a count the component renders once they have finished, such as
// a field's data-commits or a button's data-clicks. Every component with a callback renders one, in its own source or a
// base class's, or is listed with where its callbacks are counted instead, or why no helper raises them.
public partial class CallbackCountTests
{
    private const string Series = "its chart's data-commits counts HiddenChanged, which HideSeriesAsync waits on";
    private const string MenuPart = "part of TbMenu, whose data-commits counts its items' handlers";
    private const string Editors = "its editors are fields, whose data-commits counts after OnChange";
    private const string ToggleItems = "its items are TbButtons, whose data-clicks counts after ValueChanged";
    private const string Button = "it is a TbButton, whose data-clicks counts after its OnClick";
    private const string Closes = "its close button is a TbIconButton, whose data-clicks counts after OnClose; an "
        + "OnClose that hides it before finishing ends the wait early, as the button leaves the page";

    private const string Load = "OnLoadFailed comes from the app's load, not from a user's action";
    private const string Typed = "its helpers type the value and leave the panel shut; a click on its button opens a "
        + "TbPopover, whose data-open-commits counts OpenChanged";
    private const string Dialog = "it opens and closes as a dialog, whose host's data-tb-answered-dialogs counts "
        + "OpenChanged";
    private const string Popover = "its TbPopover's data-open-commits counts OpenChanged";
    private const string MenuList = "the ContextMenuList it shares with a tab's menu renders data-commits and "
        + "data-open-commits";

    // Components whose own source renders no count, with the reason.
    private static readonly Dictionary<string, string> CountedElsewhere = new()
    {
        ["TbAlert"] = Closes, ["TbBanner"] = Closes,
        ["TbAppShell"] = "its menu and collapse buttons are TbIconButtons that count, and its drawers close through "
            + "TbDialog; a drawer that opens ends a wait as any dialog does, and one that closes as a link is followed "
            + "or the window narrows has no helper",
        ["TbAreaSeries"] = Series, ["TbBarSeries"] = Series, ["TbLineSeries"] = Series, ["TbScatterSeries"] = Series,
        ["TbXAxis"] = "its chart's data-commits counts ViewChanged, which ZoomInAsync and the other view helpers "
            + "wait on",
        ["TbAsyncContent"] = Load, ["TbVirtualList"] = Load,
        ["TbBreadcrumb"] = "part of TbBreadcrumbs: its TbLink, or its TbMenuItem in the overflow menu, counts OnClick",
        ["TbContextMenu"] = MenuList,
        ["TbCountdown"] = "OnExtend is a TbButton's click, which counts, and OnElapsed comes from the clock",
        ["TbDialog"] = "the dialog host's data-tb-answered-dialogs counts OpenChanged, which Dialog().CancelAsync and "
            + "ChooseAsync wait on",
        ["TbDrawer"] = "it is a TbDialog, whose host counts OpenChanged",
        ["TbDialogContentHost"] = "TitleChanged follows the app's content as it renders, and OnClosed runs after the "
            + "content has left the page, so nothing in it can count either",
        ["TbDialogHeader"] = "its dialog's data-window-commits counts WindowStateChanged, which MinimizeAsync and "
            + "MaximizeAsync wait on; a custom header has no window buttons of its own, and any the app adds are the "
            + "app's to count",
        ["TbErrorBoundary"] = "OnRecovered runs once the content has rendered again, where the boundary has no "
            + "element of its own to count on; Retry is a TbButton, whose data-clicks counts until the message leaves "
            + "the page",
        ["TbHotkeysHelp"] = "it opens as a dialog, which ends a wait as any dialog does, and closes as one, which its "
            + "host counts",
        ["TbImage"] = "OnLoad and OnError come from the browser loading the image",
        ["TbInsertDivider"] = "its button is a TbButton, whose data-clicks counts after OnInsert",
        ["TbLightbox"] = "its Next and Previous buttons are TbIconButtons, whose data-clicks counts after "
            + "ActiveIndexChanged, and it closes as a dialog",
        ["TbMediaQuery"] = "MatchesChanged comes from the window's size",
        ["TbMenuItem"] = MenuPart, ["TbMenuCheckboxItem"] = MenuPart, ["TbMenuRadioGroup"] = MenuPart,
        ["TbModelFields"] = Editors, ["TbPropertyGrid"] = Editors,
        ["TbToggleGroup"] = ToggleItems, ["TbMultiToggleGroup"] = ToggleItems,
        ["TbPopconfirm"] = "its TbPopover's data-open-commits counts OpenChanged, and its buttons are TbButtons, whose "
            + "data-clicks counts after OnConfirm and OnCancel",
        ["TbRibbon"] = "its tabs are a TbTabs and its collapse button a TbIconButton, which count; Ctrl+F1 and a "
            + "double-clicked tab have no helper",
        ["TbRibbonButton"] = Button, ["TbToolbarButton"] = Button,
        ["TbRowAction"] = "it shows as a TbButton, whose data-clicks counts after its OnClick, or as an item of a "
            + "TbMenu, whose data-commits counts",
        ["TbSpeedDial"] = "it is a TbMenu, whose data-open-commits and data-commits count",
        ["TbSplitterPane"] = "its TbSplitter's data-commits and data-reporting count its changes, and its grip menu's "
            + "items wait for the resize through the menu's data-commits",
        ["TbTab"] = "TbTabs renders its header, whose data-clicks counts after OnClick and OnClose",
        ["TbTableOfContents"] = "ActiveKeyChanged comes from scrolling, and no helper raises it",
        ["TbTooltip"] = "OpenChanged comes from hover, focus and Escape, and no helper raises it",
        ["TbTreeItem"] = "part of TbTreeView, whose data-commits counts after ExpandedChanged",
        ["TbViewport"] = "its zoom buttons and menu are a TbIconButton and a TbMenu, which count; keys, the wheel "
            + "and a resize have no helper",
    };

    // Components with OpenChanged whose own source renders no data-open-commits, with where it's counted instead.
    private static readonly Dictionary<string, string> OpenCountedElsewhere = new()
    {
        ["TbColorPicker"] = Typed, ["TbDatePicker"] = Popover, ["TbDateTimePicker"] = Popover,
        ["TbCommandPalette"] = "its hotkey's data-commits counts OpenChanged from the shortcut, which OpenAsync waits "
            + "on, and its own data-commits a choice's close; Escape closes it as a dialog, which its host counts",
        ["TbContextMenu"] = MenuList,
        ["TbDialog"] = Dialog, ["TbDrawer"] = Dialog, ["TbHotkeysHelp"] = Dialog, ["TbLightbox"] = Dialog,
        ["TbOverlay"] = "a click that closes it counts in data-clicks once OpenChanged has finished",
        ["TbPopconfirm"] = Popover, ["TbTreeSelect"] = Popover, ["TbMultiTreeSelect"] = Popover,
        ["TbSpeedDial"] = "it is a TbMenu, whose data-open-commits counts OpenChanged",
        ["TbTooltip"] = "OpenChanged comes from hover, focus and Escape, and no helper raises it",
        ["TbTour"] = "its data-tour-commits counts the OpenChanged that ends it",
    };

    [Fact]
    public void Components_ShouldRenderACountOrHaveAReason_WhenTheyHaveACallback() =>
        ExpectCountedOrListed(IsCallback, Count(), CountedElsewhere);

    [Fact]
    public void Components_ShouldRenderAnOpenCountOrHaveAReason_WhenTheyHaveOpenChanged() =>
        ExpectCountedOrListed(property => IsCallback(property) && property.Name == "OpenChanged", OpenCount(),
            OpenCountedElsewhere);

    private static void ExpectCountedOrListed(Func<PropertyInfo, bool> raises, Regex count,
        Dictionary<string, string> listed)
    {
        var built = $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}";
        var sources = Directory.EnumerateFiles(Path.Combine(Repository.Root, "src", "Trailblazor"), "*.*",
                SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".razor" && !file.Contains(built))
            .GroupBy(file => Path.GetFileName(file).Split('.')[0])
            .ToDictionary(group => group.Key, group => string.Concat(group.Select(File.ReadAllText)));
        var uncounted = typeof(TbButton).Assembly.GetExportedTypes()
            .Where(type => typeof(IComponent).IsAssignableFrom(type) && !type.IsAbstract && type.Name.StartsWith("Tb")
                && type.GetProperties().Any(raises))
            .Where(type => !Hierarchy(type).Any(part => sources.TryGetValue(Name(part), out var text)
                && count.IsMatch(text)))
            .Select(Name).ToHashSet();

        // Each uncounted component listed, and nothing listed that now renders a count or has no such callback.
        var unlisted = uncounted.Except(listed.Keys).Order().ToArray();
        var stale = listed.Keys.Except(uncounted).Order().ToArray();
        Assert.True(unlisted.Length == 0 && stale.Length == 0, $"Not listed: {string.Join(", ", unlisted)}. "
            + $"Listed, but counted or without the callback: {string.Join(", ", stale)}.");
    }

    private static bool IsCallback(PropertyInfo property) =>
        property.GetCustomAttribute<ParameterAttribute>() is not null
        && property.PropertyType.Name.StartsWith("EventCallback");

    private static IEnumerable<Type> Hierarchy(Type type)
    {
        for (var part = type; part is not null && part.Assembly == type.Assembly; part = part.BaseType)
        {
            yield return part;
        }
    }

    private static string Name(Type type) => type.Name.Split('`')[0];

    // The attribute as markup or a render tree writes it, so a comment that names it doesn't count.
    [GeneratedRegex("""data-[a-z-]*(commits|clicks|handled|submits|resets|heard|interims)[="]""")]
    private static partial Regex Count();

    [GeneratedRegex("""data-open-commits[="]""")]
    private static partial Regex OpenCount();
}
