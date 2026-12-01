namespace Trailblazor.Tests.Components;

public class WordChangesTests
{
    [Fact]
    public void Between_ShouldMarkOnlyTheWordsThatChanged_WhenGivenARewrite()
    {
        var changes = WordChanges.Between("The ridge trail is long and steep.", "The ridge loop is long but shady.");

        Assert.Equal(
        [
            ("The ridge ", WordChange.Same), ("trail", WordChange.Removed), ("loop", WordChange.Added),
            (" is long ", WordChange.Same), ("and", WordChange.Removed), ("but", WordChange.Added),
            (" ", WordChange.Same), ("steep.", WordChange.Removed), ("shady.", WordChange.Added),
        ], changes);
    }

    [Fact]
    public void Between_ShouldReadBackBothTexts_WhenGivenWordsAddedAndRemoved()
    {
        const string Before = "Bring water and a map.";
        const string After = "Bring two liters of water, a map\nand a hat.";

        var changes = WordChanges.Between(Before, After);

        Assert.Equal(Before, string.Concat(changes.Where(part => part.Change != WordChange.Added).Select(part =>
            part.Text)));
        Assert.Equal(After, string.Concat(changes.Where(part => part.Change != WordChange.Removed).Select(part =>
            part.Text)));
    }

    [Fact]
    public void Between_ShouldMarkTheWholeMiddleChanged_WhenGivenTextsTooLongToCompareWordByWord()
    {
        var before = string.Join(' ', Enumerable.Range(0, 400).Select(word => $"a{word}"));
        var after = string.Join(' ', Enumerable.Range(0, 400).Select(word => word % 2 == 0 ? $"a{word}" : $"b{word}"));

        var changes = WordChanges.Between($"Start {before} end", $"Start {after} end");

        Assert.Equal([WordChange.Same, WordChange.Removed, WordChange.Added, WordChange.Same],
            changes.Select(part => part.Change));
        Assert.Equal(("Start a0 ", " end"), (changes[0].Text, changes[^1].Text));
    }

    [Fact]
    public void Between_ShouldMarkEverythingAdded_WhenGivenNoOriginal()
    {
        Assert.Equal([("A short loop.", WordChange.Added)], WordChanges.Between("", "A short loop."));
    }
}
