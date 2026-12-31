namespace Trailblazor;

// A value as RichTextDocument.Parse(html, schema).ToHtml() writes it, with the document it reads as.
internal sealed record RichTextCanonical(string Html, RichTextDocument Document)
{
    public static RichTextCanonical Read(string? html, RichTextSchema schema)
    {
        var document = RichTextDocument.Parse(html, schema);
        return new(document.ToHtml(), document);
    }

    // Gives what Read gives, for any HTML, reading again only the part that differs from a canonical value it was
    // edited from, since reading a long value takes seconds in WebAssembly. A paragraph or heading outside a list, quote
    // or table reads the same whatever is around it, so when the part from the one before the first difference to the
    // one after the last closes every element it opens, only that part is read and the rest is kept as it is, in the
    // HTML and in the document. Otherwise, as can happen with HTML that didn't come from the editor, the whole is read.
    public static RichTextCanonical Of(string? html, RichTextCanonical? before, RichTextSchema schema)
    {
        if (string.IsNullOrEmpty(html) || before is not { Html: { Length: > 0 } was, Document.Paragraphs: var kept }
            || Bounds(was) is not { } bounds || bounds[^1].Paragraphs != kept.Count)
        {
            return Read(html, schema);
        }

        var same = html.AsSpan().CommonPrefixLength(was);
        var most = Math.Min(html.Length, was.Length) - same;
        var sameEnd = 0;
        while (sameEnd < most && html[^(sameEnd + 1)] == was[^(sameEnd + 1)])
        {
            sameEnd++;
        }

        var start = bounds.FindLast(bound => bound.At <= same);
        var end = bounds.Find(bound => bound.At >= was.Length - sameEnd);
        var part = html[start.At..(html.Length - (was.Length - end.At))];
        if (start.At == 0 && end.At == was.Length || Bounds(part) is null)
        {
            return Read(html, schema);
        }

        var paragraphs = part.Length > 0 ? RichTextHtmlReader.Read(part, schema) : [];
        var read = new RichTextDocument(paragraphs);
        // ToHtml writes a lone empty paragraph as an empty document, but here it has others around it.
        var written = paragraphs.Count > 0 && read.IsEmpty ? "<p><br></p>" : read.ToHtml();
        var canonical = string.Concat(was.AsSpan(0, start.At), written, was.AsSpan(end.At));
        var document = new RichTextDocument(
            [.. kept.Take(start.Paragraphs), .. paragraphs, .. kept.Skip(end.Paragraphs)]);
        return new(canonical == "<p><br></p>" ? "" : canonical, document);
    }

    // A place between two paragraphs or headings outside lists, quotes and tables, or the start or end, with the number
    // of the document's paragraphs before it: canonical HTML writes each paragraph as one of these elements.
    private readonly record struct Bound(int At, int Paragraphs);

    private static readonly HashSet<string> ParagraphElements =
        ["p", "h1", "h2", "h3", "li", "pre", "hr", "img", "td", "th"];

    // The bounds, or null unless each element is closed, in order, by the end, with its tags split as
    // RichTextHtmlReader splits them. A comment or any other "<" the reader doesn't read as a tag, and an element whose
    // content it takes as raw text, such as a script, also give null; canonical HTML has neither.
    private static List<Bound>? Bounds(string html)
    {
        var bounds = new List<Bound> { new(0, 0) };
        var open = new Stack<string>();
        var paragraphs = 0;
        var afterParagraph = false;
        for (var tag = html.IndexOf('<'); tag >= 0; tag = html.IndexOf('<', tag))
        {
            var closing = tag + 1 < html.Length && html[tag + 1] == '/';
            var nameStart = closing ? tag + 2 : tag + 1;
            if (nameStart >= html.Length || !char.IsAsciiLetter(html[nameStart]))
            {
                return null;
            }

            var nameEnd = nameStart;
            while (nameEnd < html.Length && !RichTextHtmlReader.IsWhitespace(html[nameEnd])
                && html[nameEnd] is not ('/' or '>'))
            {
                nameEnd++;
            }

            var name = html[nameStart..nameEnd].ToLowerInvariant();
            if (RichTextHtmlReader.RawText.Contains(name))
            {
                return null;
            }

            var paragraph = name is "p" or "h1" or "h2" or "h3";
            if (closing)
            {
                if (!open.TryPop(out var opened) || opened != name)
                {
                    return null;
                }

                afterParagraph = open.Count == 0 && paragraph;
            }
            else
            {
                if (open.Count == 0 && afterParagraph && paragraph)
                {
                    bounds.Add(new(tag, paragraphs));
                }

                afterParagraph = false;
                paragraphs += ParagraphElements.Contains(name) ? 1 : 0;
                if (name is not ("br" or "hr" or "img"))
                {
                    open.Push(name);
                }
            }

            if (closing)
            {
                var end = html.IndexOf('>', nameEnd);
                tag = end < 0 ? html.Length : end + 1;
            }
            else
            {
                tag = AttributesEnd(html, nameEnd);
                if (tag < 0)
                {
                    return null;
                }
            }
        }

        if (open.Count > 0)
        {
            return null;
        }

        bounds.Add(new(html.Length, paragraphs));
        return bounds;
    }

    // Where a start tag ends, past its ">", with its attributes read as RichTextHtmlReader reads them, or -1 when a
    // quoted value runs to the end.
    private static int AttributesEnd(string html, int at)
    {
        while (at < html.Length && html[at] != '>')
        {
            if (html[at] == '/' || RichTextHtmlReader.IsWhitespace(html[at]))
            {
                at++;
                continue;
            }

            // A name runs to whitespace, "/", ">" or "=", though it may start with "=".
            at++;
            while (at < html.Length && !RichTextHtmlReader.IsWhitespace(html[at])
                && html[at] is not ('/' or '>' or '='))
            {
                at++;
            }

            at = SkipWhitespace(html, at);
            if (at >= html.Length || html[at] != '=')
            {
                continue;
            }

            at = SkipWhitespace(html, at + 1);
            if (at < html.Length && html[at] is '"' or '\'')
            {
                at = html.IndexOf(html[at], at + 1);
                if (at < 0)
                {
                    return -1;
                }

                at++;
                continue;
            }

            while (at < html.Length && !RichTextHtmlReader.IsWhitespace(html[at]) && html[at] != '>')
            {
                at++;
            }
        }

        return Math.Min(at + 1, html.Length);
    }

    private static int SkipWhitespace(string html, int at)
    {
        while (at < html.Length && RichTextHtmlReader.IsWhitespace(html[at]))
        {
            at++;
        }

        return at;
    }
}
