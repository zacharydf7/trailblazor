using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

public class CatalogTextTests
{
    // A longer paragraph is a wall nobody reads, so completeness goes into lists, tables and Details.
    private const int MaxWords = 80;

    [Fact]
    public void ExampleCatalog_ShouldHoldNoParagraphOverTheLimit_WhenCalled()
    {
        var places = TooLong().Select(place => $"{place.Key}: {place.Value}").ToList();

        Assert.True(places.Count == 0,
            $"Paragraphs, bullets or table cells over {MaxWords} words: {string.Join(", ", places)}");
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
            .. example.Groups.Select(group => (group.Id, group.Description)),
            .. example.Sections.Select(section => (section.Id, section.Description)),
        ];
        return texts.Where(text => text.Text is not null).Select(text => ($"{example.Name}#{text.Anchor}", text.Text!));
    }
}
