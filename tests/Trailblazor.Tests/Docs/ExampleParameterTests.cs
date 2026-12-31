using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

// Checks that every public component parameter is set in an example, a recipe, a guide or a page's controls, so a
// reader can see what it does, or is listed below with a reason. A parameter declared on a base class counts as shown
// when any component that inherits it shows it.
public partial class ExampleParameterTests
{
    private static readonly string[] Everywhere = ["Class", "Style", "Classes", "TelemetryName"];

    // Parameters that work the same on every component that has them, so one page's example shows them all.
    private static readonly Dictionary<string, string> Shared = new()
    {
        ["Labels"] = "A record of built-in strings; the localization guide shows how to reword them, and the API table "
            + "lists each record's members.",
        ["Comparer"] = "Matches values by key, as the select, list box and checkbox group pages show.",
        ["AttachOnFirstUse"] = "Only delays setting up the script and, on a menu, drawing the items, which a demo can't "
            + "show.",
        ["Start"] = "A slot before the main content, which works alike on every component that has one, as the text "
            + "field's Start and end content section shows.",
        ["End"] = "A slot after the main content, which works alike on every component that has one, as the text "
            + "field's Start and end content section shows.",
        ["ForceLoad"] = "Loads a whole new page, which works alike on every component that draws a link, as the link "
            + "page's Full page loads section shows.",
        ["NewTabHint"] = "Rewords what screen readers hear after a link that opens a new tab, which works alike on "
            + "every component with `NewTab`.",
        ["Open"] = "Opens the popup from code with `@bind-Open`, which works alike on every popup, as the menu and "
            + "popover pages show.",
        ["OpenChanged"] = "Reports the popup opening or closing, the other half of `@bind-Open`.",
    };

    private const string Plain = "Its effect is plain from its name, and its API row says the rest.";

    private const string Wording = "Rewords one built-in string, which the localization guide covers.";

    private const string PrerenderJson = "Takes the metadata of a JsonSerializerContext, which lives in a .cs file "
        + "an example can't show, and changes nothing a demo shows; Getting Started's Trimming and AOT section shows "
        + "it.";

    // Parameters no example sets, keyed by the type that declares them, each with the reason.
    private static readonly Dictionary<string, string> Allowlist = new()
    {
        ["ErrorBoundaryBase.MaximumErrorCount"] = "Blazor's own cap on the errors a boundary catches, which a demo "
            + "can't show without a part that keeps failing; the error boundary page's notes cover it.",
        ["TbAccordion.HeadingLevel"] = Plain,
        ["TbActionColumn.Size"] = Plain,
        ["TbActionColumn.Variant"] = Plain,
        ["TbAiPrompt.Disabled"] = Plain,
        ["TbAppBar.MenuButton"] = Plain,
        ["TbAvatar.Icon"] = Plain,
        ["TbAvatarGroup.Size"] = Plain,
        ["TbBackToTop.Position"] = Plain,
        ["TbBanner.Icon"] = Plain,
        ["TbCard.As"] = Plain,
        ["TbCarousel.Swipeable"] = Plain,
        ["TbContextMenu.Disabled"] = Plain,
        ["TbContextMenu.KeyedOnly"] = "The scheduler's event menu sets it, as its moving example shows.",
        ["TbCopyButton.Disabled"] = Plain,
        ["TbDockManager.MinGroupSize"] = Plain,
        ["TbDrawer.Size"] = Plain,
        ["TbDrawer.Swipeable"] = Plain,
        ["TbFieldRow.Gap"] = Plain,
        ["TbForm.Disabled"] = Plain,
        ["TbForm.RequiredMarkers"] = Plain,
        ["TbHighlight.CaseSensitive"] = Plain,
        ["TbHotkey.AllowEditingKey"] = "Takes a key such as undo from the fields on the page, which a demo would do to "
            + "its reader; the hotkeys page says which keys it covers.",
        ["TbInPlaceEditor.Disabled"] = Plain,
        ["TbInsertDivider.Disabled"] = Plain,
        ["TbKanban.Disabled"] = Plain,
        ["TbLightbox.Loop"] = Plain,
        ["TbMarkdownEditor.Placeholder"] = Plain,
        ["TbMarkdownEditor.ShowToolbar"] = Plain,
        ["TbMasonry.As"] = Plain,
        ["TbMentionInput.MaxItems"] = Plain,
        ["TbMentionInput.Placeholder"] = Plain,
        ["TbMenuCheckboxItem.Disabled"] = Plain,
        ["TbMenuCheckboxItem.DisabledReason"] = Plain,
        ["TbMenuCheckboxItem.Icon"] = Plain,
        ["TbMenuCheckboxItem.OnClick"] = Plain,
        ["TbModelField.HelperText"] = Plain,
        ["TbModelField.ReadOnly"] = Plain,
        ["TbModelFields.OnChange"] = Plain,
        ["TbNavGroup.Expanded"] = Plain,
        ["TbNavGroup.ExpandedChanged"] = Plain,
        ["TbNavLink.OnClick"] = Plain,
        ["TbPagination.ShowPreviousNext"] = Plain,
        ["TbPopconfirm.Align"] = Plain,
        ["TbPopconfirm.Placement"] = Plain,
        ["TbPopconfirm.Size"] = Plain,
        ["TbProgress.Min"] = Plain,
        ["TbPropertyGrid.ReadOnly"] = Plain,
        ["TbRibbonTab.Icon"] = Plain,
        ["TbScheduler.Resizable"] = Plain,
        ["TbSmartPaste.Disabled"] = Plain,
        ["TbSpeechToText.Disabled"] = Plain,
        ["TbSpeedDial.Disabled"] = Plain,
        ["TbSpeedDial.Icon"] = Plain,
        ["TbSpeedDial.Position"] = Plain,
        ["TbSpeedDial.Size"] = Plain,
        ["TbSpeedDial.Tone"] = Plain,
        ["TbSubMenu.Icon"] = Plain,
        ["TbTab.HeaderClass"] = Plain,
        ["TbThemePicker.AriaLabel"] = Plain,
        ["TbThemePicker.Size"] = Plain,
        ["TbToolbarButton.Size"] = Plain,
        ["TbToolbarButton.Variant"] = Plain,
        ["TbTransferList.Size"] = Plain,
        ["TbAvatarGroup.MoreLabel"] = Wording,
        ["TbBackToTop.Label"] = Wording,
        ["TbBanner.CloseLabel"] = Wording,
        ["TbBreadcrumbs.MoreLabel"] = Wording,
        ["TbSmartPaste.Label"] = Wording,
        ["TbCalendar.OnDayPicked"] = "Lets a popup that holds a calendar close on any pick, as the date pickers do; "
            + "a calendar on a page has nothing to close.",
        ["TbDialog.Modal"] = "Sets the dialog option of the same name, which the dialog page's examples set through "
            + "`Options`.",
        ["TbDialog.Width"] = "Sets the dialog option of the same name, which the dialog page's examples set through "
            + "`Options`.",
        ["TbDrawer.Options"] = "Takes the dialog options the dialog page's examples show.",
        ["TbDockManager.FocusablePanels"] = "Only decides whether a panel is a tab stop, which a demo can't show; "
            + "the API row says when.",
        ["TbTabs.FocusablePanels"] = "Only decides whether a panel is a tab stop, which a demo can't show; the API "
            + "row says when.",
        ["TbForm.ShowSubmitting"] = "On by default, so every form section that submits shows it; turning it off "
            + "needs no demo.",
        ["TbKanban.CardSize"] = "The height of each card in a virtualized column, which has to match the cards; the "
            + "default does.",
        ["TbTreeView.ItemSize"] = "The height of each row in a virtualized tree, which has to match the rows; the "
            + "default does.",
        ["TbDataGrid.TreeMovePositions"] = "Works as the tree view's `MovePositions`, which its Preventing drops into a row "
            + "and Drop onto a row sections show.",
        ["TbDataGrid.PrerenderJson"] = PrerenderJson,
        ["TbTreeView.PrerenderJson"] = PrerenderJson,
        ["TbScheduler.PrerenderJson"] = PrerenderJson,
        ["TbVirtualList.OverscanCount"] = "Only draws more items past each end for fast scrolling, which a demo "
            + "can't show.",
        ["TbLineSeries.ShowValues"] = "Works as on the bar and area series, which the Values on marks and Areas "
            + "sections show.",
        ["TbMultiListBox.ItemKeywords"] = "Works as the list box's, which its Filter section shows.",
        ["TbMultiSelect.ItemKeywords"] = "Works as the select's, which its Finding options by other words section "
            + "shows.",
        ["TbMultiTreeSelect.CascadeChecks"] = "Works as the tree view's, which its Independent checks section shows.",
        ["TbRibbon.ActiveIndex"] = "Works as the tabs' `@bind-ActiveIndex`, which the tabs page shows.",
        ["TbRibbon.ActiveIndexChanged"] = "Works as the tabs' `@bind-ActiveIndex`, which the tabs page shows.",
        ["TbRibbonButton.BusyWhileRunning"] = "Works as the button's, which its Busy while the click handler runs "
            + "section shows.",
        ["TbToolbarButton.BusyWhileRunning"] = "Works as the button's, which its Busy while the click handler runs "
            + "section shows.",
        ["TbSpeechToText.MaxRecordingSize"] = "A limit on recordings sent to the app's own recognizer, which a demo "
            + "can't show.",
        ["TbStep.Key"] = "Defaults to the step's title, which the stepper examples key their steps by.",
        ["TbTab.HeaderAttributes"] = "Adds attributes for a tour or a script to find a tab by, which has no visible "
            + "effect.",
        ["TbPaletteStyle.Nonce"] = "Takes the response's nonce, as `TbThemeHead.Nonce` does in the Content Security "
            + "Policy guide, and has no visible effect.",
    };

    [Fact]
    public void ExampleCatalog_ShouldShowEveryParameter_WhenItIsNotAllowlisted()
    {
        var missing = Unshown().Where(parameter => !Allowlist.ContainsKey(parameter)
            && !Shared.ContainsKey(parameter.Split('.')[1])).ToList();

        Assert.True(missing.Count == 0, $"No example sets {string.Join(", ", missing)}. Show each in an example, or "
            + "add it to the allowlist with a reason.");
    }

    [Fact]
    public void ExampleCatalog_ShouldAllowlistOnlyParametersNoExampleShows_WhenCalled()
    {
        var shown = Allowlist.Keys.Except(Unshown()).ToList();
        var gone = Shared.Keys.Except(Parameters().Select(parameter => parameter.Property.Name)).ToList();

        Assert.True(shown.Count == 0,
            $"An example now sets {string.Join(", ", shown)}, so remove them from Allowlist.");
        Assert.True(gone.Count == 0, $"No component has {string.Join(", ", gone)}, so remove them from Shared.");
    }

    private static List<string> Unshown()
    {
        var used = UsedParameters();
        var parameters = Parameters().Select(parameter => (Key: $"{NameOf(parameter.Property.GetMethod!
            .GetBaseDefinition().DeclaringType!)}.{parameter.Property.Name}",
            Shown: used.Contains((NameOf(parameter.Component), parameter.Property.Name))));

        return [.. parameters.GroupBy(parameter => parameter.Key)
            .Where(group => !group.Any(parameter => parameter.Shown)).Select(group => group.Key).Order()];
    }

    private static IEnumerable<(Type Component, PropertyInfo Property)> Parameters() =>
        typeof(TbButton).Assembly.GetExportedTypes()
            .Where(type => type.IsAssignableTo(typeof(IComponent)) && !type.IsAbstract)
            .SelectMany(component => component.GetProperties()
                .Where(property => Attribute.IsDefined(property, typeof(ParameterAttribute), true)
                    && !Everywhere.Contains(property.Name)
                    && property.GetCustomAttribute<ParameterAttribute>(true)!.CaptureUnmatchedValues is false)
                .Select(property => (component, property)));

    // Each component and parameter an example, recipe or guide sets in markup, and each a page's controls change.
    private static HashSet<(string Component, string Parameter)> UsedParameters()
    {
        string[] folders = ["docs/Trailblazor.Docs.Examples", "docs/Trailblazor.Docs.Recipes",
            "docs/Trailblazor.Docs/Pages/Guides"];
        var used = new HashSet<(string, string)>();
        foreach (var file in folders.SelectMany(folder =>
            Directory.EnumerateFiles(Path.Combine(Repository.Root, folder), "*.razor", SearchOption.AllDirectories)))
        {
            AddTags(File.ReadAllText(file), used);
        }

        foreach (var section in ExampleCatalog.All.SelectMany(example => example.Sections)
            .Where(section => section.Controls is { AsOptions: false }))
        {
            var component = Regex.Match(section.Controls!.Markup, @"<(Tb\w+)").Groups[1].Value;
            used.UnionWith(section.Controls.Controls.Select(control => (component, control.Parameter)));
        }

        return used;
    }

    private static void AddTags(string text, HashSet<(string, string)> used)
    {
        // A quoted value can hold >; a tag that isn't a component, such as <FailedContent>, sets a fragment
        // parameter of a component in the same file.
        var tags = TagPattern().Matches(text).ToList();
        var components = tags.Select(tag => tag.Groups["name"].Value).Where(name => name.StartsWith("Tb")).ToList();
        foreach (var tag in tags)
        {
            var name = tag.Groups["name"].Value;
            if (!name.StartsWith("Tb"))
            {
                used.UnionWith(components.Select(component => (component, name)));
                continue;
            }

            var attributes = Regex.Replace(tag.Groups["attributes"].Value, "\"[^\"]*\"", "");
            if (!attributes.TrimEnd().EndsWith('/'))
            {
                used.Add((name, "ChildContent"));
            }

            var names = attributes.Split([' ', '\t', '\r', '\n', '/'], StringSplitOptions.RemoveEmptyEntries)
                .Select(attribute => attribute.Split('=')[0].Split(':')[0]);
            foreach (var attribute in names)
            {
                var bound = attribute.StartsWith("@bind-") ? attribute["@bind-".Length..] : null;
                used.UnionWith(bound is null ? [(name, attribute)]
                    : [(name, bound), (name, bound + "Changed"), (name, bound + "Expression")]);
            }
        }
    }

    private static string NameOf(Type type) => type.Name.Split('`')[0];

    [GeneratedRegex(@"(?<!\w)<(?<name>[A-Z]\w*)(?<attributes>(?:""[^""]*""|[^>""])*)>")]
    private static partial Regex TagPattern();
}
