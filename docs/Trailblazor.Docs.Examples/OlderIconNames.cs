namespace Trailblazor.Docs.Examples;

// The older Material Icons names in the icon package's MaterialIconsNames.txt, for the coming-from guide.
public static class OlderIconNames
{
    /// <summary>The names the file pairs with no symbol ("-"), which the package has no alias for.</summary>
    public static IReadOnlyList<string> WithNoAlias { get; } = Load();

    private static string[] Load()
    {
        using var stream = typeof(OlderIconNames).Assembly.GetManifestResourceStream("Icons/MaterialIconsNames.txt")
            ?? throw new InvalidOperationException("MaterialIconsNames.txt isn't embedded.");
        using var reader = new StreamReader(stream);
        return [.. reader.ReadToEnd().ReplaceLineEndings("\n").Split('\n').Select(line => line.Split(' '))
            .Where(parts => parts is [_, "-"]).Select(parts => parts[0])];
    }
}
