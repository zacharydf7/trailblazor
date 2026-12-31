using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using static Trailblazor.BrowserTests.RichTextEditorTests;

namespace Trailblazor.BrowserTests;

public partial class RichTextEditorPageTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator PrintButton(ILocator letter) => letter.Locator("xpath=ancestor::*[@data-part='editor']")
        .GetByRole(AriaRole.Button, new() { Name = "Print", Exact = true });

    // Opens the page with print() replaced, so no dialog opens and the page stays as the print left it, and collects
    // the commands the script reports for telemetry.
    private async Task<(IPage Page, ILocator Letter)> OpenPageAsync(string browser,
        BrowserNewContextOptions? options = null, string label = "Letter")
    {
        var page = await OpenAsync(browser, "/rich-text-page", options);
        var letter = Editor(page, label);
        await Expect(letter).ToHaveAttributeAsync("data-ready", "");
        await page.EvaluateAsync("""
            () => {
                window.printed = 0;
                window.print = () => window.printed++;
                window.used = [];
                document.addEventListener('tb-rich-text-used', event => window.used.push(event.detail.action));
            }
            """);
        return (page, letter);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageBreak_ShouldGoInAfterTheTable_WhenTheCaretIsInOneOfItsCells(string browser)
    {
        var (page, letter) = await OpenPageAsync(browser);
        var after = letter.Locator("table ~ hr[data-tb-break=page]");
        await Expect(after).ToHaveCountAsync(1);

        await letter.GetByText("Water", new() { Exact = true }).ClickAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+Enter");

        await Expect(after).ToHaveCountAsync(2);
        await Expect(letter.Locator("table hr")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageView_ShouldNarrowWithTheWindowWithoutScrollingSideways_WhenTheWindowIs320PixelsWide(
        string browser)
    {
        var (page, letter) =
            await OpenPageAsync(browser, new() { ViewportSize = new() { Width = 1280, Height = 800 } });
        const string Measure = """
            editor => {
                const style = getComputedStyle(editor);
                const page = document.documentElement;
                return [editor.getBoundingClientRect().width, parseFloat(style.paddingLeft),
                    parseFloat(style.paddingTop), page.scrollWidth - page.clientWidth];
            }
            """;

        // In a wide window the page is as wide as Letter paper, 8.5 inches of 96 pixels, with 1-inch margins.
        var wide = await letter.EvaluateAsync<double[]>(Measure);
        Assert.Equal([816, 96, 96, 0], wide);

        await page.SetViewportSizeAsync(320, 800);

        // At 320 pixels the page fits the window, and its margins shrink in step with it.
        var narrow = await letter.EvaluateAsync<double[]>(Measure);
        Assert.InRange(narrow[0], 200, 320);
        Assert.InRange(narrow[1], 20, 40);
        Assert.Equal(narrow[1], narrow[2], 0.5);
        Assert.Equal(0, narrow[3]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Print_ShouldPrintTheTextAloneWithItsPageBreaks_WhenThePrintButtonOrCtrlPIsPressed(string browser)
    {
        var (page, letter) = await OpenPageAsync(browser);
        var printed = page.Locator(".tb-rich-text-editor__printed");

        await PrintButton(letter).ClickAsync();

        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.printed"));
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        // The copy of the text takes the place of the rest of the page, the editor included.
        await Expect(printed).ToBeVisibleAsync();
        await Expect(printed.Locator("h1")).ToHaveTextAsync("Lake loop");
        await Expect(letter).ToBeHiddenAsync();
        await Expect(page.GetByText("Text of the page around the editor")).ToBeHiddenAsync();
        // Each page break starts a new page, a table row keeps to one, and the page setup's margins apply.
        Assert.Equal(["page", "page"], await printed.Locator("hr")
            .EvaluateAllAsync<string[]>("rules => rules.map(rule => getComputedStyle(rule).breakAfter)"));
        Assert.Equal("avoid",
            await printed.Locator("tr").First.EvaluateAsync<string>("row => getComputedStyle(row).breakInside"));
        Assert.Equal("1in", await page.EvaluateAsync<string>("""
            () => [...document.adoptedStyleSheets.flatMap(sheet => [...sheet.cssRules])]
                .find(rule => rule.cssText.startsWith('@page')).style.getPropertyValue('margin-top')
            """));
        Assert.Equal(["print"], await page.EvaluateAsync<string[]>("() => window.used"));

        // When printing is over, the copy and the page's rule go.
        await page.EvaluateAsync("() => dispatchEvent(new Event('afterprint'))");
        await Expect(printed).ToHaveCountAsync(0);
        Assert.Equal(0, await page.EvaluateAsync<int>("() => document.adoptedStyleSheets.length"));
        await page.EmulateMediaAsync(new() { Media = Media.Screen });
        await Expect(letter).ToBeVisibleAsync();

        // Ctrl+P (Cmd+P on macOS) in the text prints too.
        await letter.FocusAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+p");
        Assert.Equal(2, await page.EvaluateAsync<int>("() => window.printed"));
        await Expect(printed).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Print_ShouldTakeAwayTheCopy_WhenTheWindowGetsTheFocusBackWithoutAfterprint(string browser)
    {
        var (page, letter) = await OpenPageAsync(browser);
        var printed = page.Locator(".tb-rich-text-editor__printed");
        // As in Safari on iOS, print() returns with the dialog still open, and no afterprint follows.
        await page.EvaluateAsync("() => window.print = () => dispatchEvent(new Event('beforeprint'))");

        await PrintButton(letter).ClickAsync();

        await Expect(printed).ToHaveCountAsync(1);
        // The window gets the focus back as the dialog closes.
        await page.EvaluateAsync("() => dispatchEvent(new Event('focus'))");
        await Expect(printed).ToHaveCountAsync(0);
        Assert.Equal(0, await page.EvaluateAsync<int>("() => document.adoptedStyleSheets.length"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Print_ShouldWritePagesWithTheHeaderAndFooter_WhenChromiumSavesThemAsAPdf(string browser)
    {
        Assert.SkipUnless(browser == "chromium",
            "Only Chromium writes a PDF, and only Chrome and Edge print margin boxes.");
        var (page, letter) = await OpenPageAsync(browser);

        await PrintButton(letter).ClickAsync();
        var pages = PdfLines(await page.PdfAsync(new() { PreferCSSPageSize = true }));

        // The two page breaks make three pages, each with the header and footer in its margins, and the header's quote
        // marks and angle brackets print as written.
        Assert.Equal(3, pages.Count);
        Assert.All(pages, lines => Assert.Equal("Trail \"Notes\" <club>", lines[0]));
        Assert.Equal(["Page 1 of 3", "Page 2 of 3", "Page 3 of 3"], pages.Select(lines => lines[1]));
        Assert.Equal("Lake loop", pages[0][2]);
        Assert.Equal("What to bring", pages[1][2]);
        Assert.Equal("See you there.", pages[2][2]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Print_ShouldKeepEachTableRowOnOnePage_WhenChromiumSavesALongTableAsAPdf(string browser)
    {
        Assert.SkipUnless(browser == "chromium", "Only Chromium writes a PDF.");
        var (page, schedule) = await OpenPageAsync(browser, label: "Schedule");

        await PrintButton(schedule).ClickAsync();
        var pages = PdfLines(await page.PdfAsync(new() { PreferCSSPageSize = true }));

        // The table runs over several pages, and all eight lines of each row are on one of them.
        Assert.InRange(pages.Count, 3, 6);
        Assert.Equal(128, pages.Sum(lines => lines.Count(line => line.StartsWith("Row ", StringComparison.Ordinal))));
        Assert.All(Enumerable.Range(1, 16), row => Assert.Single(pages,
            lines => lines.Any(line => line.StartsWith($"Row {row},", StringComparison.Ordinal))));
    }

    // The lines of text on each page of a PDF that Chromium wrote, in the order they're drawn: the margin boxes first,
    // then the page's content. A line joins the runs drawn one after another at the same height, read back through
    // their fonts' character maps.
    private static List<List<string>> PdfLines(byte[] pdf)
    {
        var objects = ObjectPattern().Matches(Encoding.Latin1.GetString(pdf))
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);
        string Referenced(string body, string key) => Regex.Match(body, $@"/{key} (\d+) 0 R").Groups[1].Value;
        var kids = Regex.Match(objects.Values.Single(body => body.Contains("/Type /Pages")), @"/Kids \[(.*?)\]");
        List<List<string>> pages = [];
        foreach (Match page in ReferencePattern().Matches(kids.Groups[1].Value))
        {
            var body = objects[page.Groups[1].Value];
            var fontNames = Regex.Match(body, @"/Font\s*<<(.*?)>>", RegexOptions.Singleline).Groups[1].Value;
            var fonts = ReferencePattern().Matches(fontNames).ToDictionary(font => font.Groups["name"].Value,
                    font => CharacterMap(Inflate(objects[Referenced(objects[font.Groups[1].Value], "ToUnicode")])));
            List<string> lines = [];
            var lastY = "";
            foreach (Match run in RunPattern().Matches(Inflate(objects[Referenced(body, "Contents")])))
            {
                var text = string.Concat(Regex.Matches(run.Groups["codes"].Value, "<([0-9A-F]+)>")
                    .SelectMany(hex => hex.Groups[1].Value.Chunk(4))
                    .Select(code => fonts[run.Groups["font"].Value][new string(code)]));
                if (run.Groups["y"].Value == lastY)
                {
                    lines[^1] += text;
                }
                else
                {
                    lines.Add(text);
                }

                lastY = run.Groups["y"].Value;
            }

            pages.Add([.. lines.Where(line => line.Trim().Length > 0)]);
        }

        return pages;
    }

    // A stream's bytes, inflated.
    private static string Inflate(string body)
    {
        var start = body.IndexOf("stream", StringComparison.Ordinal) + "stream".Length;
        var bytes = Encoding.Latin1.GetBytes(body[start..body.LastIndexOf("endstream", StringComparison.Ordinal)]
            .TrimStart('\r', '\n'));
        using var zlib = new ZLibStream(new MemoryStream(bytes), CompressionMode.Decompress);
        using var reader = new StreamReader(zlib, Encoding.Latin1);
        return reader.ReadToEnd();
    }

    // A ToUnicode map from each four-digit glyph code to its text, from its single codes and its ranges.
    private static Dictionary<string, string> CharacterMap(string map)
    {
        static string Text(string hex) => Encoding.BigEndianUnicode.GetString(Convert.FromHexString(hex));
        var codes = Regex.Matches(map, @"^<([0-9A-F]{4})> <([0-9A-F]+)>$", RegexOptions.Multiline)
            .ToDictionary(code => code.Groups[1].Value, code => Text(code.Groups[2].Value));
        foreach (Match range in Regex.Matches(map, @"^<([0-9A-F]{4})> <([0-9A-F]{4})> <([0-9A-F]{4})>$",
            RegexOptions.Multiline))
        {
            var first = int.Parse(range.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var last = int.Parse(range.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var text = int.Parse(range.Groups[3].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            for (var code = first; code <= last; code++)
            {
                codes[code.ToString("X4", CultureInfo.InvariantCulture)] = ((char)(text + code - first)).ToString();
            }
        }

        return codes;
    }

    [GeneratedRegex(@"(\d+) 0 obj(.*?)endobj", RegexOptions.Singleline)]
    private static partial Regex ObjectPattern();

    // A reference to an object, with the name it has in a dictionary where it has one.
    [GeneratedRegex(@"(?:/(?<name>\w+) )?(\d+) 0 R")]
    private static partial Regex ReferencePattern();

    // A run of text: its font, the height it's drawn at, and its glyph codes.
    [GeneratedRegex(@"BT\s*/(?<font>\w+) [\d.]+ Tf\s*1 0 0 -1 [\d.]+ (?<y>[\d.]+) Tm(?<codes>.*?)ET",
        RegexOptions.Singleline)]
    private static partial Regex RunPattern();
}
