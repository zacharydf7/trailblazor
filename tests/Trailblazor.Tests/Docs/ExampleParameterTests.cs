using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

// Every public component parameter is set in an example, a recipe, a guide or a page's controls, so a reader can see
// what it does. A parameter declared on a base class counts as shown when any component that inherits it shows it.
public partial class ExampleParameterTests
{
    private static readonly string[] Everywhere = ["Class", "Style", "Classes", "TelemetryName"];

    // Parameters that work the same on every component that has them, so one page's example shows them all.
    private static readonly Dictionary<string, string> Shared = new()
    {
        ["Labels"] = "A record of built-in strings; the localization guide shows how to reword them, and the API table "
            + "lists each record's members.",
        ["Comparer"] = "Matches values by key, as the select, list box and checkbox group pages show.",
        ["AttachOnFirstUse"] = "Only delays setting up the script, which a demo can't show.",
    };

    // Parameters no example sets, keyed by the type that declares them, each with the reason.
    private static readonly Dictionary<string, string> Allowlist = new()
    {
    };

    // Parameters still waiting for an example.
    private static readonly string[] NotYetShown =
    [
        "TbAccordion.HeadingLevel", "TbAiPrompt.Disabled", "TbAiPrompt.OutputTemplate", "TbAppBar.MenuButton",
        "TbAppShell.Footer", "TbAppShell.NavigationOpen", "TbAppShell.NavigationOpenChanged", "TbAreaSeries.Markers",
        "TbAreaSeries.ShowValues", "TbAsyncContent.FailedContent", "TbAsyncContent.OnLoadFailed", "TbAutocomplete.Open",
        "TbAutocomplete.OpenChanged", "TbAvatar.Icon", "TbAvatarGroup.MoreLabel", "TbAvatarGroup.Size",
        "TbBackToTop.Label", "TbBackToTop.Position", "TbBanner.CloseLabel", "TbBanner.Icon", "TbBarcode.AriaLabel",
        "TbBarcode.Height", "TbBarcode.ShowText", "TbBarcode.Width", "TbBreadcrumbs.MoreLabel",
        "TbButtonBase.FocusableWhenDisabled", "TbCalendar.OnDayPicked", "TbCard.As", "TbCard.End",
        "TbCard.HeadingLevel", "TbCarousel.Swipeable", "TbCascader.AllowParents", "TbCascader.End",
        "TbCascader.MaxItems", "TbCascader.Placeholder", "TbCascader.Separator", "TbCascader.Start",
        "TbChart.CanHideSeries", "TbChart.MaxDrawnPoints", "TbChartSeries.Color", "TbChat.AllowAttachments",
        "TbChat.Disabled", "TbChat.MessageTemplate", "TbChat.OnSuggestion", "TbChat.ShowComposer", "TbChat.TimeZone",
        "TbCodeField.Characters", "TbColorPicker.End", "TbColorPicker.Open", "TbColorPicker.OpenChanged",
        "TbColorPicker.Start", "TbColumn.EditTemplate", "TbColumn.FilterBy", "TbColumn.GroupBy",
        "TbCommandPalette.ItemTemplate", "TbContextMenu.Disabled", "TbContextMenu.OpenChanged", "TbCopyButton.Disabled",
        "TbCopyButton.Variant", "TbCountdown.Href", "TbDataGrid.CanMove", "TbDataGrid.ExportFileName",
        "TbDataGrid.PageSizeChanged", "TbDataGrid.RowAttributes", "TbDataGrid.RowVersion", "TbDataGrid.SingleDetail",
        "TbDatePicker.Culture", "TbDatePicker.End", "TbDatePicker.FirstDayOfWeek", "TbDatePicker.Format",
        "TbDatePicker.Open", "TbDatePicker.OpenChanged", "TbDatePicker.Placeholder", "TbDatePicker.ShowWeekNumbers",
        "TbDatePicker.Start", "TbDateRangePicker.End", "TbDateRangePicker.FirstDayOfWeek", "TbDateRangePicker.Open",
        "TbDateRangePicker.OpenChanged", "TbDateRangePicker.ShowWeekNumbers", "TbDateRangePicker.Start",
        "TbDateTimePicker.End", "TbDateTimePicker.FirstDayOfWeek", "TbDateTimePicker.Format", "TbDateTimePicker.Open",
        "TbDateTimePicker.OpenChanged", "TbDateTimePicker.Placeholder", "TbDateTimePicker.ShowWeekNumbers",
        "TbDateTimePicker.Start", "TbDateTimePicker.TimeZone", "TbDialog.Modal", "TbDialog.Width",
        "TbDialogContentHost.Title", "TbDialogContentHost.TitleChanged", "TbDialogHeader.WindowStateChanged",
        "TbDockManager.CompactBelow", "TbDockManager.FocusablePanels", "TbDockManager.MinGroupSize",
        "TbDockManager.PoppedOutChanged", "TbDockPanel.AllowPopOut", "TbDrawer.CanDismiss", "TbDrawer.Options",
        "TbDrawer.Size", "TbDrawer.Width", "TbFieldBase.CheckingMessage", "TbFieldBase.InfoButtonLabel",
        "TbFieldBase.OnFocus", "TbFieldBase.StatusIcons", "TbFieldBase.StatusTemplate", "TbFieldRow.Gap",
        "TbForm.Disabled", "TbForm.LeaveLabels", "TbForm.RequiredMarkers", "TbForm.ShowSubmitting",
        "TbGridItem.OffsetLg", "TbGridItem.OffsetSm", "TbGridItem.OffsetXl", "TbGridItem.SpanXl",
        "TbHighlight.CaseSensitive", "TbHotkey.AllowCharacterKey", "TbHotkey.Disabled", "TbInPlaceEditor.Disabled",
        "TbInPlaceEditor.Display", "TbInsertDivider.Disabled", "TbKanban.CanMove", "TbKanban.CardSize",
        "TbKanban.ColumnFooterTemplate", "TbKanban.Disabled", "TbLeaveGuard.When", "TbLightbox.Loop",
        "TbLineSeries.Markers", "TbLineSeries.ShowValues", "TbLink.NewTabHint", "TbMarkdownEditor.Lines",
        "TbMarkdownEditor.Placeholder", "TbMarkdownEditor.Schema", "TbMarkdownEditor.ShowToolbar", "TbMasonry.As",
        "TbMentionInput.Items", "TbMentionInput.ItemTemplate", "TbMentionInput.Lines", "TbMentionInput.MaxItems",
        "TbMentionInput.OnSearchFailed", "TbMentionInput.Placeholder", "TbMenuCheckboxItem.Disabled",
        "TbMenuCheckboxItem.Icon", "TbMenuRadioItem.Disabled", "TbModelField.HelperText", "TbModelField.ReadOnly",
        "TbModelFields.OnChange", "TbMultiSelect.ItemDisabled", "TbMultiSelect.Items", "TbMultiSelect.ItemTemplate",
        "TbMultiSelect.ItemText", "TbMultiTreeSelect.CascadeChecks", "TbMultiTreeSelect.MaxShown",
        "TbNavGroup.Expanded", "TbNavGroup.ExpandedChanged", "TbNavLink.NewTabHint", "TbNavLink.OnClick",
        "TbNumberField.LargeStep", "TbPagination.ShowPreviousNext", "TbPopconfirm.Align", "TbPopconfirm.CancelText",
        "TbPopconfirm.ChildContent", "TbPopconfirm.Disabled", "TbPopconfirm.Open", "TbPopconfirm.OpenChanged",
        "TbPopconfirm.Placement", "TbPopconfirm.Size", "TbPopconfirm.Trigger", "TbPopover.PanelLabelledBy",
        "TbProgress.Min", "TbPropertyGrid.ReadOnly", "TbQrCode.Width", "TbRibbon.ActiveIndex",
        "TbRibbon.ActiveIndexChanged", "TbRibbonButton.BusyWhileRunning", "TbRibbonTab.Disabled", "TbRibbonTab.Icon",
        "TbRichTextEditor.MaxMentionItems", "TbRichTextEditor.MentionItemTemplate", "TbRichTextEditor.MentionSearch",
        "TbRichTextEditor.OnMentionSearchFailed", "TbSelect.ItemTemplate", "TbSelectBase.End", "TbSelectBase.Open",
        "TbSelectBase.Start", "TbSmartPaste.Disabled", "TbSmartPaste.Label", "TbSpeechToText.Disabled",
        "TbSpeechToText.Language", "TbSpeechToText.MaxRecordingSize", "TbSpeedDial.Disabled", "TbSpeedDial.Icon",
        "TbSpeedDial.Open", "TbSpeedDial.OpenChanged", "TbSpeedDial.Position", "TbSpeedDial.Size", "TbSpeedDial.Tone",
        "TbStep.Key", "TbSubMenu.Icon", "TbTab.HeaderAttributes", "TbTabs.FocusablePanels", "TbTagInput.End",
        "TbTagInput.Start", "TbText.FullTextPlacement", "TbThemePicker.AriaLabel", "TbThemePicker.Size",
        "TbTimePicker.End", "TbTimePicker.Start", "TbTimestamp.TimeZone", "TbToggleItem.ChildContent",
        "TbToolbarButton.BusyWhileRunning", "TbToolbarButton.Size", "TbToolbarButton.Variant", "TbTooltip.Describes",
        "TbTransferList.Rows", "TbTransferList.Size", "TbTreeItem.Disabled", "TbTreeItem.End", "TbTreeItem.Expanded",
        "TbTreeItem.ExpandedChanged", "TbTreeItem.Icon", "TbTreeItem.TextContent", "TbTreeSelectBase.End",
        "TbTreeSelectBase.HasChildren", "TbTreeSelectBase.InitialExpandDepth", "TbTreeSelectBase.ItemDisabled",
        "TbTreeSelectBase.ItemIcon", "TbTreeSelectBase.LoadChildren", "TbTreeSelectBase.Open",
        "TbTreeSelectBase.OpenChanged", "TbTreeSelectBase.Start", "TbTreeSelectBase.UnmatchedText",
        "TbTreeView.FilterKeepsDescendants", "TbTreeView.ItemAttributes", "TbTreeView.ItemClass",
        "TbTreeView.ItemMovable", "TbTreeView.ItemSize", "TbTreeView.ShowEmpty", "TbViewport.DragToPan",
        "TbViewport.MaxZoom", "TbViewport.MinZoom", "TbViewport.ZoomStep", "TbVirtualList.OverscanCount",
        "TbWatermark.Alt", "TbWatermark.Decorative", "TbWatermark.Gap", "TbWatermark.Image", "TbWatermark.ImageWidth",
        "TbWatermark.Rotate",
    ];

    [Fact]
    public void ExampleCatalog_ShouldShowEveryParameter_WhenItIsNotAllowlisted()
    {
        var missing = Unshown().Where(parameter => !Allowlist.ContainsKey(parameter)
            && !Shared.ContainsKey(parameter.Split('.')[1]) && !NotYetShown.Contains(parameter)).ToList();

        Assert.True(missing.Count == 0, $"No example sets {string.Join(", ", missing)}.");
    }

    [Fact]
    public void ExampleCatalog_ShouldAllowlistOnlyParametersNoExampleShows_WhenCalled()
    {
        var shown = Allowlist.Keys.Concat(NotYetShown).Except(Unshown()).ToList();

        Assert.True(shown.Count == 0, $"An example sets {string.Join(", ", shown)}, so the allowlist can drop them.");
    }

    private static List<string> Unshown()
    {
        var used = UsedParameters();
        var components = typeof(TbButton).Assembly.GetExportedTypes()
            .Where(type => type.IsAssignableTo(typeof(IComponent)) && !type.IsAbstract);
        var parameters = components.SelectMany(component => component.GetProperties()
            .Where(property => Attribute.IsDefined(property, typeof(ParameterAttribute), true)
                && !Everywhere.Contains(property.Name)
                && property.GetCustomAttribute<ParameterAttribute>(true)!.CaptureUnmatchedValues is false)
            .Select(property => (Key: $"{NameOf(property.GetMethod!.GetBaseDefinition().DeclaringType!)}"
                + $".{property.Name}", Shown: used.Contains((NameOf(component), property.Name)))));

        return [.. parameters.GroupBy(parameter => parameter.Key)
            .Where(group => !group.Any(parameter => parameter.Shown)).Select(group => group.Key).Order()];
    }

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
