using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

public class CatalogTextTests
{
    // A paragraph over about 120 words is a wall nobody reads, so completeness goes into lists, tables and Details.
    private const int MaxWords = 120;

    // How many paragraphs, list items or table cells each place, as page#anchor, still has over MaxWords (#909). The
    // counts only go down.
    private static readonly Dictionary<string, int> TooLongToday = new()
    {
        ["ai-prompt#inline"] = 1, ["app-shell#basic"] = 1, ["autocomplete#header-and-footer"] = 1,
        ["autocomplete#notes"] = 1, ["calendar#notes"] = 1, ["cascader#notes"] = 1, ["chart#ramps"] = 1,
        ["chart#scale"] = 1, ["chart#scatter"] = 1, ["chart#tones"] = 1, ["chart#values"] = 1, ["chart#zoom"] = 1,
        ["chat#basic"] = 1, ["chat#older"] = 1, ["checkbox#notes"] = 1, ["checkbox-group#notes"] = 1,
        ["code-field#notes"] = 1, ["color-picker#notes"] = 1, ["context-menu#area"] = 1, ["data-grid#add-rows"] = 1,
        ["data-grid#batch-editing"] = 1, ["data-grid#columns"] = 1, ["data-grid#edit-cells"] = 1,
        ["data-grid#edit-forms"] = 1, ["data-grid#export"] = 1, ["data-grid#filter-menu"] = 1,
        ["data-grid#merged-cells"] = 1, ["data-grid#move-group"] = 1, ["data-grid#paste"] = 1,
        ["data-grid#pinned-rows"] = 1, ["data-grid#prerendered-rows"] = 1, ["data-grid#resize-columns"] = 1,
        ["data-grid#select-matching"] = 1, ["data-grid#server-data"] = 1, ["data-grid#server-groups"] = 1,
        ["data-grid#telemetry"] = 1, ["data-grid#undo"] = 1, ["data-grid#virtual-groups"] = 1,
        ["date-picker#notes"] = 1, ["date-range-picker#notes"] = 1, ["date-time-picker#notes"] = 1,
        ["date-time-picker#value"] = 1, ["dialog#header"] = 1, ["dialog#hosting"] = 1, ["dialog#notes"] = 1,
        ["dock-manager#auto-hide"] = 1, ["dock-manager#floating"] = 1, ["dock-manager#layout"] = 1,
        ["dock-manager#maximizing"] = 1, ["dock-manager#moving"] = 1, ["dock-manager#narrow"] = 1,
        ["dock-manager#notes"] = 1, ["dock-manager#remembering"] = 1, ["dock-manager#saving"] = 1,
        ["dock-manager#telemetry"] = 1, ["dock-manager#what-it-does"] = 2, ["file-upload#notes"] = 1,
        ["focus-scope#blocking"] = 1, ["focus-scope#editing"] = 1, ["hotkeys#page"] = 1, ["in-place-editor#basic"] = 1,
        ["kanban#basic"] = 1, ["kanban#lanes"] = 1, ["kanban#limits"] = 1, ["kanban#move-group"] = 1,
        ["listbox#notes"] = 1, ["markdown-editor#notes"] = 1, ["mention-input#notes"] = 1, ["model-fields#basic"] = 1,
        ["number-field#limits-and-steps"] = 1, ["number-field#notes"] = 1, ["property-grid#objects"] = 1,
        ["property-grid#search"] = 1, ["query-builder#conditions"] = 1, ["radio-group#notes"] = 1, ["rating#notes"] = 1,
        ["ribbon#key-tips"] = 1, ["rich-text-editor#find-and-replace"] = 1, ["rich-text-editor#floating-toolbar"] = 1,
        ["rich-text-editor#mentions"] = 1, ["rich-text-editor#notes"] = 1, ["rich-text-editor#slash-commands"] = 1,
        ["rich-text-editor#text-color"] = 1, ["rich-text-editor#your-own-blocks"] = 1,
        ["rich-text-editor#your-own-marks"] = 1, ["segmented-control#notes"] = 1, ["select#add"] = 1,
        ["select#header-and-footer"] = 1, ["select#notes"] = 1, ["signature-pad#notes"] = 1, ["slider#notes"] = 1,
        ["smart-paste#basic"] = 1, ["sortable#between-lists"] = 1, ["sortable#row"] = 1, ["switch#notes"] = 1,
        ["tabs#before-interactive"] = 1, ["tabs#reorder"] = 1, ["tag-input#notes"] = 1, ["text-field#notes"] = 1,
        ["time-picker#notes"] = 1, ["tooltip#delays"] = 1, ["transfer-list#notes"] = 1, ["tree-grid#move-rows"] = 1,
        ["tree-grid#nested-rows"] = 1, ["tree-grid#provider-rows"] = 1, ["tree-grid#virtual-provider-rows"] = 1,
        ["tree-select#choose-one"] = 1, ["tree-select#choose-several"] = 1, ["tree-select#limit"] = 1,
        ["tree-select#notes"] = 1, ["tree-view#item-template"] = 1, ["tree-view#move-and-insert"] = 1,
        ["tree-view#move-group"] = 1, ["tree-view#prerendered-children"] = 1,
    };

    [Fact]
    public void ExampleCatalog_ShouldAddNoParagraphOverTheLimit_WhenComparedWithTooLongToday()
    {
        var added = TooLong().Where(place => place.Value > TooLongToday.GetValueOrDefault(place.Key))
            .Select(place => $"{place.Key}: {place.Value}").ToList();

        Assert.True(added.Count == 0,
            $"New paragraphs, bullets or table cells over {MaxWords} words: {string.Join(", ", added)}");
    }

    [Fact]
    public void TooLongToday_ShouldHoldNoCountAboveWhatIsStillOverTheLimit_WhenCalled()
    {
        var counts = TooLong();

        var lower = TooLongToday.Where(place => counts.GetValueOrDefault(place.Key) < place.Value)
            .Select(place => $"{place.Key}: {counts.GetValueOrDefault(place.Key)}").ToList();

        Assert.True(lower.Count == 0, $"Lower these counts, and remove any that reach 0: {string.Join(", ", lower)}");
    }

    [Fact]
    public void ExampleCatalog_ShouldGiveEveryTableRowAsManyCellsAsItsHeader_WhenCalled()
    {
        var uneven = ExampleCatalog.All.SelectMany(Texts).Where(text => CatalogMarkup.Blocks(text.Text)
            .OfType<CatalogTable>().Any(table => table.Rows.Any(row => row.Count != table.Rows[0].Count)));

        Assert.Empty(uneven.Select(text => text.Place));
    }

    private static Dictionary<string, int> TooLong() => ExampleCatalog.All.SelectMany(Texts)
        .SelectMany(text => CatalogMarkup.Blocks(text.Text).SelectMany(block => block.Texts).Where(IsTooLong)
            .Select(_ => text.Place))
        .CountBy(place => place).ToDictionary();

    private static bool IsTooLong(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length > MaxWords;

    // Each text the component's pages show, with the anchor of the place it shows.
    private static IEnumerable<(string Place, string Text)> Texts(Example example)
    {
        IEnumerable<(string Anchor, string? Text)> texts =
        [
            ("summary", example.Summary),
            .. example.WhenToUse.Select(text => ("when-to-use", text)),
            .. example.WhenNotToUse.Select(text => ("when-not-to-use", text)),
            ("accessibility", example.NoPattern),
            .. example.Keyboard.SelectMany(row => new[] { ("keyboard", row.Action), ("keyboard", row.When) }),
            ("keyboard", example.RightToLeftKeys),
            .. example.LabelingNotes.Select(text => ("labeling", text)),
            .. example.Announcements.Select(text => ("announcements", text)),
            .. example.Accessibility.Select(text => ("what-it-does", text)),
            .. example.AppDutiesShown.Select(text => ("app-duties", text)),
            .. example.BeforeInteractive.Select(text => ("before-interactive", text)),
            .. example.NotesShown.Select(note => ("notes", note.Text)),
            .. example.TelemetryNotes.Select(text => ("telemetry", text)),
            .. example.TestingTipsShown.Select(text => ("testing-tips", text)),
            ("whole-test", example.Scenario?.Checks),
            .. example.DataParts.Select(part => ("parts", part.Description)),
            .. example.Sections.Select(section => (section.Id, section.Description)),
        ];
        return texts.Where(text => text.Text is not null).Select(text => ($"{example.Name}#{text.Anchor}", text.Text!));
    }
}
