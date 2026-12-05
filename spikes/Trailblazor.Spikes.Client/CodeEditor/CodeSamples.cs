using System.Text;

namespace Trailblazor.Spikes.Client.CodeEditor;

// Seeded documents, so every run measures the same text.
public static class CodeSamples
{
    // JSON objects in an array, or SQL statements with a block comment every 40 lines.
    public static string Make(string language, int lines)
    {
        var text = new StringBuilder();
        for (var line = 0; line < lines; line++)
        {
            if (line > 0)
            {
                text.Append('\n');
            }

            text.Append(language == "sql" ? SqlLine(line) : JsonLine(line, lines));
        }

        return text.ToString();
    }

    // A document of about this many characters.
    public static string OfSize(string language, int characters) =>
        Make(language, (int)((long)characters * 1000 / Make(language, 1000).Length) + 1);

    // FNV-1a over UTF-16 code units, which the transport test's script computes the same way.
    public static string Hash(string value)
    {
        var hash = 2166136261u;
        foreach (var unit in value)
        {
            hash = (hash ^ unit) * 16777619u;
        }

        return hash.ToString("x8", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string JsonLine(int line, int lines) => line == 0 ? "["
        : line == lines - 1 ? "]"
        : (line % 4) switch
        {
            1 => "  {",
            2 => $"    \"name{line}\": \"Trail segment {line}, gravel\", \"open\": true,",
            3 => $"    \"length\": {line * 0.25:0.00}, \"rating\": null, \"id\": {line}",
            _ => "  },",
        };

    private static string SqlLine(int line) => (line % 40) switch
    {
        0 => "/* Segments that reopen this week,",
        1 => "   with their crews. */",
        _ when line % 2 == 0 => $"select name, crew from segments where id = {line} and open = 'yes';",
        _ => $"update segments set rating = {line % 5} where name like 'Trail {line}%'; -- reopened",
    };
}
