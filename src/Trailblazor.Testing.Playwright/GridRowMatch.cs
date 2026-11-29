namespace Trailblazor.Testing.Playwright;

/// <summary>Which row of a <c>TbDataGrid</c> a helper acts on: the one with a cell whose text is exactly some text, as
/// a plain string finds it; the one whose cell under a column has that text, for rows that share a value elsewhere;
/// or the one with a key, as its <c>data-key</c> shows it.</summary>
public sealed class GridRowMatch
{
    private GridRowMatch(string? column, string? text, string? key) => (Column, Text, KeyText) = (column, text, key);

    internal string? Column { get; }

    internal string? Text { get; }

    internal string? KeyText { get; }

    // The row's name in a message, such as why it can't move.
    internal string Name => KeyText ?? Text!;

    /// <summary>The row with a cell whose text is exactly this, as a plain string matches it.</summary>
    public static GridRowMatch Cell(string text) => new(null, text, null);

    /// <summary>The row whose cell under the column with this title has exactly this text, such as
    /// <c>GridRowMatch.Cell("City", "Oslo")</c> for one of two rows that share another value.</summary>
    public static GridRowMatch Cell(string column, string text) => new(column, text, null);

    /// <summary>The row whose <c>data-key</c> is this: the text of its <c>KeySelector</c> key, such as
    /// <c>"1042"</c>.</summary>
    public static GridRowMatch Key(string key) => new(null, null, key);

    /// <summary>The row with a cell whose text is exactly this.</summary>
    public static implicit operator GridRowMatch(string text) => Cell(text);

    /// <summary>What the match looks for, as the helpers' messages say it, such as <c>a cell that reads "Oslo"</c>.
    /// </summary>
    public override string ToString() => KeyText is not null ? $"the key \"{KeyText}\""
        : Column is not null ? $"a {Column} cell that reads \"{Text}\"" : $"a cell that reads \"{Text}\"";
}
