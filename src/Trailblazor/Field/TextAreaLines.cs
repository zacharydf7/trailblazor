namespace Trailblazor;

// The attributes trailblazor.css uses to let a field's text area grow with its text, from Lines up to MaxLines.
internal static class TextAreaLines
{
    // The most lines, for data-max-lines, or null when the text area keeps its height.
    public static int? Most(int lines, int? most) => most > lines ? most : null;

    // The style the app wrote on the text area comes last.
    public static string? Style(int lines, int? most, IReadOnlyDictionary<string, object>? attributes) =>
        Styles.Join(most > lines ? $"--_tb-field-lines: {lines}; --_tb-field-max-lines: {most}" : null,
            attributes?.FirstOrDefault(attribute =>
                string.Equals(attribute.Key, "style", StringComparison.OrdinalIgnoreCase)).Value as string);
}
