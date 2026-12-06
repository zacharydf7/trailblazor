using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Trailblazor;

/// <summary>The page a <see cref="TbRichTextEditor"/> shows and prints its text on: the paper, its margins, and the
/// header and footer of each printed page. Given to <see cref="TbRichTextEditor.PageSetup"/>, it turns the editing
/// area into a page of the paper's width at most, which narrows with the window. The text still flows on without
/// pages: they exist only in print.</summary>
public sealed partial record RichTextPageSetup
{
    private readonly string _margin = "1in";

    /// <summary>The paper, upright. Defaults to <see cref="RichTextPaper.Letter"/>.</summary>
    public RichTextPaper Paper { get; init; } = RichTextPaper.Letter;

    /// <summary>Turns the paper on its side, so the page is wider than it is tall. Off by default.</summary>
    public bool Landscape { get; init; }

    /// <summary>The space between the paper's edges and the text, as one to four lengths in <c>in</c>, <c>cm</c>,
    /// <c>mm</c> or <c>pt</c>, in the order of CSS's <c>margin</c>: <c>"1in"</c> for all four sides,
    /// <c>"2cm 1.5cm"</c> for the top and bottom then the left and right, or <c>"1in 0.75in 1in 0.75in"</c> for the
    /// top, right, bottom and left. A printed header and footer sit in the top and bottom margins. In the page view,
    /// the margins shrink with the page when the window is narrower than the paper. Defaults to <c>"1in"</c>.</summary>
    /// <exception cref="ArgumentException">The value isn't one to four such lengths.</exception>
    public string Margin
    {
        get => _margin;
        init => _margin = LengthsOf(value) is not null ? string.Join(' ', value.Split(' ',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToLowerInvariant()
            : throw new ArgumentException($"\"{value}\" isn't a margin: give one to four lengths in inches (in), "
                + "centimeters (cm), millimeters (mm) or points (pt), such as \"1in\" or \"2cm 1.5cm\".",
                nameof(value));
    }

    /// <summary>Text printed at the top of each page, centered in the top margin, such as a letter's sender.
    /// <c>{page}</c> in it is the page's number and <c>{pages}</c> the number of pages, as in
    /// <c>"Page {page} of {pages}"</c>. Only Chrome and Edge print it; other browsers print the page without it.
    /// </summary>
    public string? Header { get; init; }

    /// <summary>Text printed at the foot of each page, centered in the bottom margin, with <c>{page}</c> and
    /// <c>{pages}</c> as in <see cref="Header"/>. Only Chrome and Edge print it; other browsers print the page without
    /// it.</summary>
    public string? Footer { get; init; }

    // The paper's width and height in millimeters, turned for landscape.
    private (double Width, double Height) Size
    {
        get
        {
            var (width, height) = Paper switch
            {
                RichTextPaper.Legal => (215.9, 355.6),
                RichTextPaper.A4 => (210.0, 297.0),
                RichTextPaper.A5 => (148.0, 210.0),
                _ => (215.9, 279.4),
            };
            return Landscape ? (height, width) : (width, height);
        }
    }

    // The custom properties the page view reads. Each margin is a share of the editor's width up to its length, so it
    // narrows with the page.
    internal string ViewStyle()
    {
        var (width, height) = Size;
        var margins = LengthsOf(_margin)!.Select(margin => $"min({Number(margin)}mm, {Number(margin / width * 100)}%)");
        return $"--_tb-rich-text-editor-page-width: {Number(width)}mm; "
            + $"--_tb-rich-text-editor-page-ratio: {Number(width)} / {Number(height)}; "
            + $"--_tb-rich-text-editor-page-margin: {string.Join(' ', margins)}";
    }

    // The @page rule the editor prints under, with the header and footer in the page's margin boxes.
    internal string PageRule()
    {
        var paper = Paper switch
        {
            RichTextPaper.Legal => "legal",
            RichTextPaper.A4 => "A4",
            RichTextPaper.A5 => "A5",
            _ => "letter",
        };
        var rule = new StringBuilder($"@page {{ size: {paper} {(Landscape ? "landscape" : "portrait")}; ")
            .Append(CultureInfo.InvariantCulture, $"margin: {_margin};");
        foreach (var (box, text) in new[] { ("top-center", Header), ("bottom-center", Footer) })
        {
            if (!string.IsNullOrWhiteSpace(text))
            {
                rule.Append(CultureInfo.InvariantCulture, $" @{box} {{ content: {Content(text)}; font-size: 9pt; ")
                    .Append("color: #555; white-space: pre-line; }");
            }
        }

        return rule.Append(" }").ToString();
    }

    // The text as CSS content: {page} and {pages} become the page counters, and the rest is quoted.
    private static string Content(string text)
    {
        var parts = new List<string>();
        var at = 0;
        foreach (Match token in CounterPattern().Matches(text))
        {
            if (token.Index > at)
            {
                parts.Add(Quoted(text[at..token.Index]));
            }

            parts.Add(token.Value == "{page}" ? "counter(page)" : "counter(pages)");
            at = token.Index + token.Length;
        }

        if (at < text.Length)
        {
            parts.Add(Quoted(text[at..]));
        }

        return string.Join(' ', parts);
    }

    // App text inside a CSS string: quotes and backslashes escaped, and control characters written as code points, so
    // it can't end the string.
    private static string Quoted(string text)
    {
        var quoted = new StringBuilder("\"");
        foreach (var character in text)
        {
            if (character is '"' or '\\')
            {
                quoted.Append('\\').Append(character);
            }
            else if (char.IsControl(character))
            {
                quoted.Append(CultureInfo.InvariantCulture, $"\\{(int)character:X} ");
            }
            else
            {
                quoted.Append(character);
            }
        }

        return quoted.Append('"').ToString();
    }

    // The top, right, bottom and left margins in millimeters, or null when the value isn't one to four lengths.
    private static double[]? LengthsOf(string? value)
    {
        var parts = (value ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var lengths = new List<double>();
        foreach (var part in parts)
        {
            var length = LengthPattern().Match(part);
            if (!length.Success)
            {
                return null;
            }

            var number = double.Parse(length.Groups["number"].Value, CultureInfo.InvariantCulture);
            lengths.Add(number * length.Groups["unit"].Value.ToLowerInvariant() switch
            {
                "in" => 25.4,
                "cm" => 10,
                "pt" => 25.4 / 72,
                _ => 1,
            });
        }

        return lengths.Count switch
        {
            1 => [lengths[0], lengths[0], lengths[0], lengths[0]],
            2 => [lengths[0], lengths[1], lengths[0], lengths[1]],
            3 => [lengths[0], lengths[1], lengths[2], lengths[1]],
            4 => [.. lengths],
            _ => null,
        };
    }

    private static string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\{pages?\}", RegexOptions.CultureInvariant)]
    private static partial Regex CounterPattern();

    // A length in one of the units paper is measured in; zero needs none.
    [GeneratedRegex(@"^(?:(?<number>\d+(?:\.\d+)?|\.\d+)(?<unit>in|cm|mm|pt)|(?<number>0))$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex LengthPattern();
}
