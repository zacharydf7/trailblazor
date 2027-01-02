using System.Text.RegularExpressions;

namespace Trailblazor.PdfViewer.Tests;

// A viewer can show in a browser window of its own, where the page's `document` and `window` are the wrong ones to
// ask. The script asks through the element it works on, with windowOf in windows.ts, as the library's scripts do.
public partial class ScriptWindowsTests
{
    // Lines that are about the page itself, each with why.
    private static readonly HashSet<string> PageLines =
    [
        // The viewer's stylesheet goes on the page, and the library copies the page's styles to any other window.
        "viewer-element.ts: document.head.append(link);",
        // A document's requests come from the page's own window, so that window's event says when to try them again.
        "engine.ts: globalThis.addEventListener(\"online\", back);",
    ];

    [Fact]
    public void Script_ShouldAskItsElementForItsWindow_WhenCalled()
    {
        var asked = Directory.GetFiles(Path.Combine(PackageTests.Root, "src", "pdf-viewer-core", "src"), "*.ts")
            .Where(file => Path.GetFileName(file) != "windows.ts")
            .SelectMany(file => File.ReadLines(file).Select(line => line.Trim())
                .Where(line => !line.StartsWith("//") && !line.StartsWith("/*") && !line.StartsWith('*')
                    && OfThePage().IsMatch(line))
                .Select(line => $"{Path.GetFileName(file)}: {line}"))
            .ToList();

        Assert.Empty(asked.Except(PageLines));
        // A line that no longer asks the page has to come off the list.
        Assert.Empty(PageLines.Except(asked));
    }

    // The core's list of what only the page's own window answers for, plus what the viewer also asks: the page's base
    // address, head and adopted sheets, its pixel ratio, listeners on its window, and its print dialog. The name must
    // stand by itself or follow the page's own `globalThis`, `window` or `self`, not be a member of something else, as
    // in `windowOf(canvas).devicePixelRatio`. The viewer's element has `open` and `print` methods of its own, so those
    // match only after `globalThis.`, `window.` or `self.`.
    [GeneratedRegex("""
        (?<![\w']|[\w)\]]\.)
        ((globalThis|window|self)\.)?
        (
            document\.(activeElement|getElementById|querySelector(All)?|body|documentElement|scrollingElement)\b
            |document\.(elementFromPoint|getSelection|execCommand|createRange|baseURI|head|adoptedStyleSheets)\b
            |(requestAnimationFrame|cancelAnimationFrame|getSelection|addEventListener)\(
            |(?<=(globalThis|window|self)\.)(open|print)\(
            |instanceof\ (Node|Element|HTML\w+|SVG\w+)\b
            |(innerWidth|innerHeight|scrollX|scrollY|visualViewport|devicePixelRatio)\b
            |new\ (ResizeObserver|CSSStyleSheet)\(
        )
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex OfThePage();
}
