namespace Trailblazor;

// What the editor tells its script. It's a record for two reasons. Records compare by value, so the script hears of
// options only when they change. And a trimmed app, which can't write an anonymous object as JSON, keeps a record's
// properties, since its generated ToString reads them.
internal sealed record RichTextEditorOptions
{
    public required string Formats { get; init; }

    public required string Marks { get; init; }

    // One mark or block of the app's own to a line: its name, then its keys.
    public required string Shortcuts { get; init; }

    public required string Blocks { get; init; }

    public string? Links { get; init; }

    public string? Images { get; init; }

    public string? Mentions { get; init; }

    public bool Align { get; init; }

    public bool Direction { get; init; }

    public bool Language { get; init; }

    public string? Languages { get; init; }

    public string? PageBreak { get; init; }

    public string? Print { get; init; }

    public bool Counts { get; init; }

    public bool Slash { get; init; }

    public bool Markdown { get; init; }

    public bool Uploads { get; init; }

    public bool TransformsPaste { get; init; }

    public bool ReadOnly { get; init; }

    public bool UpdateOnInput { get; init; }

    public double? UpdateDelay { get; init; }

    // Only messages to a server have a size limit, and each part of a value is an event that renders the editor.
    public bool SplitsValue { get; init; }
}
