using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Trailblazor;

// Follows a browser's parsing rules where they change the text or its formats; only text and formats ever come out.
internal sealed partial class RichTextHtmlReader
{
    public const RichTextFormats AllFormats = RichTextFormats.Bold | RichTextFormats.Italic | RichTextFormats.Underline
        | RichTextFormats.Strikethrough | RichTextFormats.Subscript | RichTextFormats.Superscript | RichTextFormats.Code
        | RichTextFormats.Highlight | RichTextFormats.Color | RichTextFormats.Link;

    public const RichTextBlocks AllBlocks = RichTextBlocks.Headings | RichTextBlocks.Quotes
        | RichTextBlocks.BulletedLists | RichTextBlocks.NumberedLists | RichTextBlocks.Rules;

    // Chromium's parser stops nesting elements at this depth, and the limit keeps every scan of open elements short.
    private const int MaxDepth = 512;

    // More formatting elements than this left open at once is far from anything a person writes, so the oldest goes.
    private const int MaxFormatting = 16;

    private static readonly Dictionary<string, RichTextFormats> TagFormats = new()
    {
        ["b"] = RichTextFormats.Bold, ["strong"] = RichTextFormats.Bold, ["i"] = RichTextFormats.Italic,
        ["em"] = RichTextFormats.Italic, ["u"] = RichTextFormats.Underline, ["ins"] = RichTextFormats.Underline,
        ["s"] = RichTextFormats.Strikethrough, ["strike"] = RichTextFormats.Strikethrough,
        ["del"] = RichTextFormats.Strikethrough, ["sub"] = RichTextFormats.Subscript,
        ["sup"] = RichTextFormats.Superscript, ["code"] = RichTextFormats.Code, ["kbd"] = RichTextFormats.Code,
        ["samp"] = RichTextFormats.Code, ["tt"] = RichTextFormats.Code, ["mark"] = RichTextFormats.Highlight,
    };

    private static readonly HashSet<string> Blocks =
    [
        "address", "article", "aside", "blockquote", "caption", "center", "dd", "details", "dialog", "dir", "div", "dl",
        "dt", "fieldset", "figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5", "h6", "header",
        "hgroup", "legend", "li", "listing", "main", "menu", "nav", "ol", "p", "plaintext", "pre", "search", "section",
        "summary", "table", "td", "th", "tr", "ul", "xmp",
    ];

    // Elements whose content never shows as text.
    private static readonly HashSet<string> Skipped =
    [
        "head", "iframe", "math", "noembed", "noframes", "noscript", "object", "script", "select", "style", "svg",
        "template", "textarea", "title",
    ];

    // A "<" inside these starts no tag until their own end tag.
    internal static readonly HashSet<string> RawText =
        ["iframe", "noembed", "noframes", "plaintext", "script", "style", "textarea", "title", "xmp"];

    private static readonly HashSet<string> Void =
        ["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr"];

    private static readonly HashSet<string> ClosesParagraph =
    [
        "address", "article", "aside", "blockquote", "center", "dd", "details", "dialog", "dir", "div", "dl", "dt",
        "fieldset", "figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hgroup",
        "hr", "li", "listing", "main", "menu", "nav", "ol", "p", "plaintext", "pre", "search", "section", "summary",
        "table", "ul", "xmp",
    ];

    // The elements the parser reopens when a paragraph or another element closed them early.
    private static readonly HashSet<string> Formatting =
        ["a", "b", "big", "code", "em", "font", "i", "nobr", "s", "small", "strike", "strong", "tt", "u"];

    // Formatting from outside one of these doesn't reopen inside it.
    private static readonly HashSet<string> FormattingBoundaries =
        ["applet", "caption", "marquee", "object", "td", "template", "th"];

    // An unclosed head ends at any element that doesn't belong in it.
    private static readonly HashSet<string> HeadContent =
    [
        "base", "basefont", "bgsound", "link", "meta", "noframes", "noscript", "script", "style", "template", "title",
    ];

    // SVG or MathML left open ends at any of these.
    private static readonly HashSet<string> EndsForeignContent =
    [
        "b", "big", "blockquote", "body", "br", "center", "code", "dd", "div", "dl", "dt", "em", "embed", "h1", "h2",
        "h3", "h4", "h5", "h6", "head", "hr", "i", "img", "li", "listing", "menu", "meta", "nobr", "ol", "p", "pre",
        "ruby", "s", "small", "span", "strike", "strong", "sub", "sup", "table", "tt", "u", "ul", "var",
    ];

    // Outside a table, the parser ignores these tags altogether.
    private static readonly HashSet<string> TableParts =
        ["caption", "col", "colgroup", "tbody", "td", "tfoot", "th", "thead", "tr"];

    private static readonly string[] ButtonScope =
        ["applet", "button", "caption", "html", "marquee", "object", "table", "td", "template", "th"];

    private static readonly string[] BlockScope =
        ["applet", "caption", "html", "marquee", "object", "table", "td", "template", "th"];

    private static readonly string[] TableScope = ["html", "table", "template"];

    private static readonly string[] ListItemScope = ["ol", "ul", "table", "td", "th"];

    private static readonly string[] DefinitionScope = ["dl", "table", "td", "th"];

    // The scopes an element of each name bounds, besides the inline scope that every block and table part bounds.
    private static readonly Dictionary<string, Scope[]> ScopesBounded = new (Scope Scope, string[] Names)[]
        {
            (Scope.Button, ButtonScope), (Scope.ListItem, ListItemScope), (Scope.Definition, DefinitionScope),
            (Scope.Table, TableScope), (Scope.Block, BlockScope),
        }
        .SelectMany(entry => entry.Names, (entry, name) => (Name: name, entry.Scope))
        .GroupBy(pair => pair.Name, pair => pair.Scope).ToDictionary(group => group.Key, group => group.ToArray());

    private static readonly string[] Headings = ["h1", "h2", "h3", "h4", "h5", "h6"];

    private readonly string _html;
    private readonly RichTextFormats _formats;
    private readonly RichTextSchema _schema;
    private readonly HashSet<string> _marks;
    private readonly HashSet<string> _customBlocks;
    private readonly List<Element> _open = [];
    // Formatting to reopen, in order; null marks a boundary.
    private readonly List<Element?> _formatting = [];
    private readonly List<RichTextParagraph> _paragraphs = [];
    // Open elements that rules look for, oldest first, so finding one needs no walk down the open elements.
    private readonly Dictionary<string, List<Element>> _openByName = [];
    private readonly List<Element>[] _openBounds = [.. Enum.GetValues<Scope>().Select(_ => new List<Element>())];
    private readonly List<Element> _openSkipped = [];
    private readonly List<Element> _openForeign = [];
    // The tables being read, innermost last; a table inside a cell isn't one of them, as its text joins the cell's.
    private readonly List<Table> _tables = [];
    private List<Piece>? _runs;
    // The cell being read, while the schema allows tables.
    private Element? _cell;
    // Whether the paragraph's last line has text, so a block ending inside a cell needs a line break there.
    private bool _lineHasText;
    // The kind and level of the paragraph being read, set when its first text arrives.
    private ParagraphShape _block;
    // The Word list marker being skipped and its text, which says, once it ends, whether its list is numbered.
    private Element? _markerElement;
    // The open <span data-mention>, whose text is one mention; one inside another is part of the outer one.
    private Element? _mentionElement;
    private StringBuilder? _marker;
    private bool _numberedMarker;
    // The marker's number, unless it's letters.
    private int? _markerNumber;
    private int _position;
    private int _opened;
    private bool _dropNewline;
    // Set by a kept image until text follows it, since a <br> right after one only ends the image's line.
    private bool _afterImage;
    private bool _started;
    private bool _inBody;
    // Without a standards doctype, a browser parses in quirks mode, where a table doesn't end a paragraph.
    private bool _quirks = true;

    private RichTextHtmlReader(string html, RichTextSchema schema)
    {
        _html = html.Replace("\r\n", "\n").Replace('\r', '\n');
        _formats = schema.Formats & AllFormats;
        _schema = schema;
        _marks = new(schema.Marks, StringComparer.Ordinal);
        _customBlocks = new(schema.CustomBlocks, StringComparer.Ordinal);
    }

    private RichTextFormats Formats => _open.Count > 0 ? _open[^1].Formats : RichTextFormats.None;

    private Tone? Color => _open.Count > 0 ? _open[^1].Color : null;

    private string Marks => _open.Count > 0 ? _open[^1].Marks : "";

    private string? Language => _open.Count > 0 ? _open[^1].Language : null;

    private LinkState OpenLink => _open.Count > 0 ? _open[^1].Link : default;

    private BlockContext OpenContext => _open.Count > 0 ? _open[^1].Context : default;

    // The open element that an element or text (#text) goes in: the innermost, except that a browser moves what is
    // directly in a table, outside its cells, into the table's parent.
    private Element? Around(string name) => _open.Count == 0 ? null
        : name != "table" && !TableParts.Contains(name) && _open[^1].Name is "table" or "tbody" or "thead" or "tfoot"
            or "tr" && FosteringTable() is { } table ? table.Parent : _open[^1];

    private string? Link => _formats.HasFlag(RichTextFormats.Link) ? OpenLink.Kept : null;

    private bool InPre => _open.Count > 0 && _open[^1].Pre;

    private bool InSkipped => _open.Count > 0 && _open[^1].Skipped;

    private bool InOpenHead => _open.Count > 0 && _open[^1].Name == "head";

    private bool InForeignContent => _openForeign.Count > 0;

    public static List<RichTextParagraph> Read(string html, RichTextSchema schema)
    {
        var reader = new RichTextHtmlReader(html, schema);
        reader.ReadAll();
        return reader._paragraphs;
    }

    private void ReadAll()
    {
        while (_position < _html.Length)
        {
            var tag = _html.IndexOf('<', _position);
            var end = tag < 0 ? _html.Length : tag;
            if (end > _position)
            {
                AddText(HtmlCharacterReferences.Decode(_html[_position..end]));
            }

            _position = end;
            if (tag >= 0)
            {
                ReadMarkup();
            }
        }

        while (_open.Count > 0)
        {
            Pop();
        }

        FinishParagraph();
    }

    // RichTextCanonical.Bounds and AttributesEnd split tags as this and ReadAttributes do, so change them together.
    private void ReadMarkup()
    {
        var next = CharAt(_position + 1);
        _dropNewline = false;
        if (string.CompareOrdinal(_html, _position, "<!--", 0, 4) == 0)
        {
            // Searching from the second dash also ends the short comments "<!-->" and "<!--->".
            var end = _html.IndexOf("-->", _position + 2, StringComparison.Ordinal);
            _position = end < 0 ? _html.Length : end + 3;
        }
        else if (next is '!' or '?' || (next == '/' && !char.IsAsciiLetter(CharAt(_position + 2))))
        {
            // A doctype, Word's conditional markers and other bogus comments run to the next ">".
            var start = _position;
            SkipPast('>');
            if (!_started && IsDoctype(_html[start.._position]))
            {
                _quirks = IsQuirksDoctype(_html[start.._position]);
            }
        }
        else if (next == '/')
        {
            _position += 2;
            var name = ReadName();
            SkipPast('>');
            EndTag(name);
        }
        else if (char.IsAsciiLetter(next))
        {
            _position++;
            var name = ReadName();
            StartTag(name, ReadAttributes());
            if (RawText.Contains(name))
            {
                ReadRawText(name);
            }
        }
        else
        {
            AddText("<");
            _position++;
        }
    }

    private void StartTag(string name, Attributes attributes)
    {
        _started = true;
        if (InOpenHead && !HeadContent.Contains(name))
        {
            Close("head");
        }

        // A browser ignores a head that starts after the body has begun.
        if (name == "head" && _inBody)
        {
            return;
        }

        if (name is not ("html" or "head") && !HeadContent.Contains(name))
        {
            _inBody = true;
        }

        if (InForeignContent && EndsForeignContent.Contains(name))
        {
            CloseForeignContent();
        }

        if (name == "br")
        {
            // A page break kept between two lines leaves them separate paragraphs; one that isn't kept is a line break.
            if (!InSkipped && IsPageBreak(attributes) && _schema.Blocks.HasFlag(RichTextBlocks.PageBreaks)
                && _cell is null)
            {
                FinishParagraph();
                AddAtom(new RichTextParagraph([], RichTextParagraphKind.PageBreak));
            }
            else
            {
                AddBreak();
            }

            return;
        }

        if (!InSkipped && TableParts.Contains(name) && LastOpen("table") is null)
        {
            return;
        }

        // As in a browser, a cell ends the open cell, and a row or a table's section ends the open row too. Outside
        // the cells, these and a caption or column end whatever else is open in the table first, such as a paragraph or
        // bold text.
        if (!InSkipped && name is "td" or "th" or "tr" or "tbody" or "thead" or "tfoot" or "caption" or "colgroup"
            or "col")
        {
            if (TableOutsideCells() is { } table)
            {
                var stray = _open.FindIndex(open => open.Serial > table.Serial
                    && open.Name is not ("tbody" or "thead" or "tfoot" or "tr"));
                if (stray >= 0)
                {
                    PopTo(stray);
                }
            }

            Close("td");
            Close("th");
            if (name is not ("td" or "th"))
            {
                Close("tr");
            }
        }

        // A table starting in a table, outside its cells and caption, ends that table first, as in a browser.
        if (!InSkipped && name == "table" && TableOutsideCells() is not null)
        {
            Close("table");
        }

        if (!InSkipped && LastOpen("p") is not null && ClosesParagraph.Contains(name) && !(name == "table" && _quirks))
        {
            Close("p");
        }

        if (Void.Contains(name))
        {
            // A rule or page break between two lines leaves them separate paragraphs.
            if (name == "hr" && !InSkipped)
            {
                FinishParagraph();
                var pageBreak = IsPageBreak(attributes);
                var allowed = pageBreak ? RichTextBlocks.PageBreaks : RichTextBlocks.Rules;
                if (_schema.Blocks.HasFlag(allowed) && _cell is null)
                {
                    AddAtom(new RichTextParagraph([],
                        pageBreak ? RichTextParagraphKind.PageBreak : RichTextParagraphKind.Rule));
                }
            }
            else if (name == "img" && !InSkipped)
            {
                AddImage(attributes.Source, attributes.Alt);
            }

            return;
        }

        if (!InSkipped && name == "li")
        {
            Close("li");
        }
        else if (!InSkipped && name is "dd" or "dt")
        {
            Close("dd");
            Close("dt");
        }

        var marker = !InSkipped && WordListMarker().IsMatch(attributes.Style);
        if (InSkipped || Skipped.Contains(name) || marker)
        {
            // A self-closing <svg/> or <math/> ends at once, as it does in a browser.
            if (!(attributes.SelfClosing && name is "svg" or "math"))
            {
                var skipped = new Element(name, attributes.Style, default, Formats, OpenLink, OpenContext, block: false,
                    InPre, skipped: true, _paragraphs.Count);
                Push(skipped);
                if (marker)
                {
                    (_markerElement, _marker) = (skipped, new StringBuilder());
                }
            }

            return;
        }

        // As in a browser, a link starting inside another ends that one first.
        if (name == "a")
        {
            EndFormatting("a");
        }

        var block = Blocks.Contains(name);
        // A browser moves a block directly in a table to just before the table, after any stray text read so far.
        var fosteredInto = block && name != "table" && !TableParts.Contains(name) ? FosteringTable() : null;
        if (fosteredInto is not null)
        {
            InsertFostered(fosteredInto);
        }

        if (block)
        {
            FinishParagraph();
        }
        else
        {
            Reconstruct();
        }

        // A browser keeps the white space in these as written.
        var pre = name is "pre" or "listing" or "xmp" or "plaintext";
        var target = name == "a" ? RichTextSchema.CleanLink(attributes.Href) : null;
        var own = new LinkState(target, target is not null && _schema.AllowsLink(target) ? target : null);
        var link = LinkOf(name, own, OpenLink);
        // One of the app's marks is its own element, or a span that names it, where the schema keeps it. Such an
        // element isn't also the format it would otherwise stand for, as kbd stands for code.
        var ownMark = name == "span" ? attributes.Mark : name;
        ownMark = ownMark is not null && _marks.Contains(ownMark)
            && RichTextMark.IsElement(ownMark) == (name != "span") ? ownMark : null;
        var formats = FormatsOf(ownMark is null ? name : "span", attributes.Style, Formats, link.Target is not null);
        var element = new Element(name, attributes.Style, own, formats, link,
            ContextOf(name, attributes, Around(name)?.Context ?? default), block, InPre || pre, skipped: false,
            _paragraphs.Count)
        {
            OwnColor = name == "span" && _formats.HasFlag(RichTextFormats.Color) ? attributes.Color : null,
            OwnMark = ownMark,
            // The body's language is the source document's own, not its text's.
            OwnLanguage = name is "html" or "body" ? null : attributes.Language,
        };
        if (!Push(element))
        {
            return;
        }

        element.FosteredInto = fosteredInto;
        if (name == "span" && attributes.Mention is not null && _schema.Mentions && _mentionElement is null)
        {
            (element.Mention, _mentionElement) = (attributes.Mention, element);
        }

        if (name == "table" && _cell is null && _schema.Blocks.HasFlag(RichTextBlocks.Tables))
        {
            _tables.Add(new Table(element));
        }
        else if (name is "tr" or "tbody" or "thead" or "tfoot" && _tables.Count > 0 && _cell is null)
        {
            _tables[^1].EndRow();
        }
        else if (name is "td" or "th" && element.Context.Kind == RichTextParagraphKind.TableCell && _cell is null)
        {
            _cell = element;
        }

        if (Formatting.Contains(name))
        {
            Remember(element);
        }
        else if (FormattingBoundaries.Contains(name))
        {
            _formatting.Add(null);
        }

        // The parser drops a line break right after <pre> or <listing>.
        _dropNewline = name is "pre" or "listing";
    }

    private void EndTag(string name)
    {
        _started = true;
        if (InForeignContent && name is "p" or "br")
        {
            CloseForeignContent();
        }

        if (name == "br")
        {
            AddBreak();
            return;
        }

        // An end tag for an element outside open SVG or MathML follows the HTML rules, as in a browser.
        var leavesForeign = InSkipped && LeavesForeignContent(name);
        if ((!InSkipped || leavesForeign) && Formatting.Contains(name) && EndFormatting(name))
        {
            return;
        }

        var index = InSkipped && !leavesForeign ? ClosedInSkipped(name) : ClosedBy(name);
        if (index >= 0)
        {
            PopTo(index);
        }
        else if (name == "p" && !InSkipped && _inBody)
        {
            // A stray </p> in the body makes an empty paragraph, except in a cell, where it shows nothing.
            FinishParagraph();
            if (_cell is null)
            {
                _paragraphs.Add(new RichTextParagraph([]));
            }
        }
    }

    // The open element an end tag closes, or -1: a block only within its scope, anything else only with no block inside.
    private int ClosedBy(string name)
    {
        // Any heading's end tag closes whichever heading is open.
        var closed = Headings.Contains(name)
            ? Headings.Select(LastOpen).OfType<Element>().MaxBy(element => element.Serial)
            : LastOpen(name);
        var bound = _openBounds[(int)ScopeOf(name)] is [.., var last] ? last : null;
        // Everything above the closed element closes with it, so the search costs no more than closing them.
        return closed is null || bound?.Serial > closed.Serial ? -1 : _open.LastIndexOf(closed);
    }

    // Inside skipped content an end tag closes only what opened there.
    private int ClosedInSkipped(string name)
    {
        var closed = LastOpen(name);
        return closed is not null && closed.Serial >= _openSkipped[0].Serial ? _open.LastIndexOf(closed) : -1;
    }

    // Whether an end tag inside open SVG or MathML names nothing opened there, so the HTML rules apply to it.
    private bool LeavesForeignContent(string name)
    {
        var root = _openSkipped[0];
        return root.Name is "svg" or "math" && (LastOpen(name)?.Serial ?? 0) < root.Serial;
    }

    private Element? LastOpen(string name) =>
        _openByName.TryGetValue(name, out var open) && open.Count > 0 ? open[^1] : null;

    // The kind of scope an end tag closes within, which decides the open elements that stop it.
    private static Scope ScopeOf(string name) => name switch
    {
        "p" => Scope.Button,
        "li" => Scope.ListItem,
        "dd" or "dt" => Scope.Definition,
        _ when TableParts.Contains(name) || name == "table" => Scope.Table,
        _ when Blocks.Contains(name) => Scope.Block,
        _ => Scope.Inline,
    };

    // Ends a formatting element, as far as a browser would; false when nothing remembers it.
    private bool EndFormatting(string name)
    {
        var boundary = _formatting.FindLastIndex(entry => entry is null);
        var entryIndex = _formatting.FindLastIndex(entry => entry?.Name == name);
        if (entryIndex <= boundary)
        {
            return false;
        }

        var element = _formatting[entryIndex]!;
        _formatting.RemoveAt(entryIndex);
        var index = _open.IndexOf(element);
        if (index < 0)
        {
            return true;
        }

        if (_open.Skip(index + 1).Any(open => open.Block))
        {
            // Blocks inside stay open without the format; elements above the last close, and their formatting reopens.
            _open.RemoveAt(index);
            element.IsOpen = false;
            Track(element, open: false);
            PopTo(_open.FindLastIndex(open => open.Block) + 1);
            for (var i = index; i < _open.Count; i++)
            {
                var parent = i > 0 ? _open[i - 1].Formats : RichTextFormats.None;
                var parentLink = i > 0 ? _open[i - 1].Link : default;
                _open[i].Link = _open[i].Skipped ? parentLink : LinkOf(_open[i].Name, _open[i].Own, parentLink);
                // One of the app's marks still isn't the format its element would otherwise stand for.
                _open[i].Formats = _open[i].Skipped ? parent
                    : FormatsOf(_open[i].OwnMark is null ? _open[i].Name : "span", _open[i].Style, parent,
                        _open[i].Link.Target is not null);
            }
        }
        else
        {
            PopTo(index);
        }

        return true;
    }

    // Reopens the formatting a paragraph or another element closed early, before more content goes in.
    private void Reconstruct()
    {
        if (InSkipped)
        {
            return;
        }

        var start = _formatting.Count;
        while (start > 0 && _formatting[start - 1] is { IsOpen: false })
        {
            start--;
        }

        for (var i = start; i < _formatting.Count; i++)
        {
            var entry = _formatting[i]!;
            var link = LinkOf(entry.Name, entry.Own, OpenLink);
            var reopened = new Element(entry.Name, entry.Style, entry.Own,
                FormatsOf(entry.Name, entry.Style, Formats, link.Target is not null), link,
                Around(entry.Name)?.Context ?? default, block: false, InPre, skipped: false, _paragraphs.Count)
            {
                OwnLanguage = entry.OwnLanguage,
            };
            if (!Push(reopened))
            {
                return;
            }

            _formatting[i] = reopened;
        }
    }

    private bool Push(Element element)
    {
        // A skipped element still opens at the limit, so its content never shows as text.
        if (_open.Count >= MaxDepth && !(element.Skipped && !InSkipped))
        {
            return false;
        }

        element.Color = element.OwnColor ?? Color;
        element.Language = element.OwnLanguage ?? Around(element.Name)?.Language;
        element.Parent = _open.Count > 0 ? _open[^1] : null;
        element.Marks = element.OwnMark is null ? Marks : RichTextMark.Join([.. Marks.Split(' ',
            StringSplitOptions.RemoveEmptyEntries), element.OwnMark]);
        _open.Add(element);
        element.IsOpen = true;
        element.Serial = ++_opened;
        Track(element, open: true);
        return true;
    }

    // Like the parser, remembers no more than three of the same formatting element since the last boundary.
    private void Remember(Element element)
    {
        var boundary = _formatting.FindLastIndex(entry => entry is null);
        var same = Enumerable.Range(boundary + 1, _formatting.Count - boundary - 1)
            .Where(i => _formatting[i]!.Name == element.Name && _formatting[i]!.Style == element.Style).ToList();
        if (same.Count >= 3)
        {
            _formatting.RemoveAt(same[0]);
        }

        _formatting.Add(element);
        if (_formatting.Count > MaxFormatting)
        {
            _formatting.RemoveAt(0);
        }
    }

    private void Track(Element element, bool open)
    {
        if (!_openByName.TryGetValue(element.Name, out var named))
        {
            named = _openByName[element.Name] = [];
        }

        Toggle(named, element, open);
        if (element.Block || TableParts.Contains(element.Name))
        {
            Toggle(_openBounds[(int)Scope.Inline], element, open);
        }

        foreach (var scope in ScopesBounded.GetValueOrDefault(element.Name, []))
        {
            Toggle(_openBounds[(int)scope], element, open);
        }

        if (element.Skipped)
        {
            Toggle(_openSkipped, element, open);
        }

        if (element.Name is "svg" or "math")
        {
            Toggle(_openForeign, element, open);
        }
    }

    // Elements almost always close from the top, so the search from the end is short.
    private static void Toggle(List<Element> elements, Element element, bool open)
    {
        if (open)
        {
            elements.Add(element);
        }
        else
        {
            elements.RemoveAt(elements.LastIndexOf(element));
        }
    }

    private void Close(string name)
    {
        var index = ClosedBy(name);
        if (index >= 0)
        {
            PopTo(index);
        }
    }

    private void CloseForeignContent() => PopTo(_open.LastIndexOf(_openForeign[0]));

    private void PopTo(int index)
    {
        while (_open.Count > index)
        {
            Pop();
        }
    }

    private void Pop()
    {
        var element = _open[^1];
        _open.RemoveAt(_open.Count - 1);
        element.IsOpen = false;
        Track(element, open: false);
        if (element == _markerElement)
        {
            var marker = NumberedMarker().Match(_marker!.ToString().Trim());
            (_numberedMarker, _markerNumber) = (marker.Success, ListNumber(marker.Groups[1].Value));
            (_markerElement, _marker) = (null, null);
        }

        if (element == _mentionElement)
        {
            _mentionElement = null;
        }

        if (!element.Skipped && FormattingBoundaries.Contains(element.Name))
        {
            var boundary = Math.Max(_formatting.FindLastIndex(entry => entry is null), 0);
            _formatting.RemoveRange(boundary, _formatting.Count - boundary);
        }

        if (element == _cell)
        {
            FinishCell();
        }
        else if (element.Block)
        {
            FinishParagraph();
            InsertFostered(element);
            if (_tables.Count > 0 && _tables[^1].Element == element)
            {
                _paragraphs.AddRange(_tables[^1].Cells);
                _tables.RemoveAt(_tables.Count - 1);
            }

            var tableRow = element.Name == "tr" && _tables.Count > 0 && _cell is null;
            if (tableRow)
            {
                _tables[^1].EndRow();
            }

            // A block with no text is still a paragraph, but a row of a table being read isn't a block of its own.
            if (_cell is null && _paragraphs.Count == element.FirstParagraph && !tableRow)
            {
                var empty = Resolve(element.Context);
                (_numberedMarker, _markerNumber) = (false, null);
                _paragraphs.Add(Numbered(ParagraphOf([], empty, LanguageOf([], empty.Language)), empty));
            }

            if (element.FosteredInto is { } table)
            {
                var moved = _paragraphs.GetRange(element.FirstParagraph, _paragraphs.Count - element.FirstParagraph);
                _paragraphs.RemoveRange(element.FirstParagraph, moved.Count);
                _paragraphs.InsertRange(table.FirstParagraph, moved);
                table.FirstParagraph += moved.Count;
            }
        }
    }

    // Puts a table's stray text read so far before the table, after what went there before it.
    private void InsertFostered(Element table)
    {
        if (table.Fostered is not { } fostered)
        {
            return;
        }

        table.Fostered = null;
        var shape = Resolve(table.Parent?.Context ?? default);
        fostered = [.. fostered.Select(piece => piece with { Text = TextIn(shape, piece.Text) })];
        var paragraph = ParagraphOf(Shown(fostered), shape, LanguageOf(fostered, shape.Language));
        if (paragraph.Runs.Count > 0 || fostered.Exists(piece => piece.Text.Contains('\n')))
        {
            _paragraphs.Insert(table.FirstParagraph++, Numbered(paragraph, shape));
        }
    }

    // An element's own heading, quote, list item, Word list paragraph or block of the app's own, if the schema
    // allows it, else its parent's, and a block's own direction, alignment and language, else its parent's.
    private BlockContext ContextOf(string name, Attributes attributes, BlockContext parent)
    {
        var (style, ownBlock) = (attributes.Style, attributes.Block);
        var context = name is "ul" or "ol" or "menu" or "dir"
            ? parent with { Lists = parent.Lists + 1, Ordered = name == "ol" ? new(attributes.Start) : null }
            : parent;
        if (name == "li" && attributes.Value is { } number)
        {
            parent.Ordered?.Give(number);
        }

        if (Blocks.Contains(name))
        {
            context = Aligned(name, attributes, context);
            context = context with { Language = attributes.Language ?? context.Language };
        }

        var own = name switch
        {
            "p" when ownBlock is not null && _customBlocks.Contains(ownBlock) =>
                (RichTextParagraphKind.Block, 0, false),
            "h1" => (RichTextParagraphKind.Heading1, 0, false),
            "h2" => (RichTextParagraphKind.Heading2, 0, false),
            "h3" or "h4" or "h5" or "h6" => (RichTextParagraphKind.Heading3, 0, false),
            "blockquote" => (RichTextParagraphKind.Quote, 0, false),
            "pre" or "listing" or "xmp" or "plaintext" => (RichTextParagraphKind.CodeBlock, 0, false),
            "td" or "th" when _tables.Count > 0 => (RichTextParagraphKind.TableCell, 0, false),
            "li" => (parent.Ordered is null ? RichTextParagraphKind.BulletedItem : RichTextParagraphKind.NumberedItem,
                Math.Max(parent.Lists - 1, 0), false),
            _ when style.Contains("mso-list", StringComparison.OrdinalIgnoreCase)
                && WordListLevel().Match(style) is { Success: true } match => (RichTextParagraphKind.BulletedItem,
                Math.Max(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) - 1, 0), true),
            _ => ((RichTextParagraphKind, int, bool)?)null,
        };
        if (own is not var (kind, level, word)
            || !(word ? Allows(RichTextParagraphKind.BulletedItem) || Allows(RichTextParagraphKind.NumberedItem)
                : kind == RichTextParagraphKind.Block || Allows(kind)))
        {
            return context;
        }

        return context with
        {
            Kind = kind, Level = level, WordList = word,
            Block = kind == RichTextParagraphKind.Block ? ownBlock : null,
        };
    }

    // The text-align values a browser takes, with left and right read by the text's direction.
    private static RichTextAlignment? AlignmentOf(string? value, bool rightToLeft) => value switch
    {
        "start" => RichTextAlignment.Start,
        "end" => RichTextAlignment.End,
        "left" or "-webkit-left" => rightToLeft ? RichTextAlignment.End : RichTextAlignment.Start,
        "right" or "-webkit-right" => rightToLeft ? RichTextAlignment.Start : RichTextAlignment.End,
        "center" or "-webkit-center" => RichTextAlignment.Center,
        "justify" => RichTextAlignment.Justify,
        _ => null,
    };

    // A block's direction comes from its direction style or dir attribute, where dir="auto" leaves it to the text, and
    // its left and right are read by that direction, else its parent's. Its alignment comes from data-tb-align, its
    // text-align style, its align attribute (which on a table places the table instead), or being a <center>, else
    // from its parent, where a left or right stays on its side when the block runs the other way.
    private static BlockContext Aligned(string name, Attributes attributes, BlockContext parent)
    {
        var dir = StyleValues(attributes.Style, "direction").LastOrDefault(value => value is "ltr" or "rtl")
            ?? attributes.Direction;
        var direction = dir switch
        {
            "rtl" => RichTextDirection.RightToLeft,
            "ltr" => RichTextDirection.LeftToRight,
            "auto" => RichTextDirection.Auto,
            _ => parent.Direction,
        };
        var rightToLeft = dir switch { "rtl" => true, "ltr" => false, _ => parent.RightToLeft };
        var value = new[] { attributes.OwnAlign }.Concat(StyleValues(attributes.Style, "text-align").Reverse())
            .Append(name == "table" ? null : attributes.Align).Append(name == "center" ? "center" : null)
            .FirstOrDefault(each => AlignmentOf(each, rightToLeft) is not null);
        return value is null ? parent with
        {
            Direction = direction, RightToLeft = rightToLeft,
            Alignment = parent.Sided && rightToLeft != parent.RightToLeft
                ? Opposite(parent.Alignment) : parent.Alignment,
        } : parent with
        {
            Direction = direction, RightToLeft = rightToLeft, Alignment = AlignmentOf(value, rightToLeft)!.Value,
            Sided = value is "left" or "-webkit-left" or "right" or "-webkit-right",
        };
    }

    // The other end, for a left or right read in the other direction.
    private static RichTextAlignment Opposite(RichTextAlignment side) =>
        side == RichTextAlignment.Start ? RichTextAlignment.End : RichTextAlignment.Start;

    // Our own data-tb-break="page", or a style that breaks the page before or after, as Word and Google Docs write.
    private static bool IsPageBreak(Attributes attributes) => attributes.Break == "page"
        || new[] { "page-break-before", "page-break-after", "break-before", "break-after" }
            .SelectMany(property => StyleValues(attributes.Style, property))
            .Any(value => value is "always" or "page" or "left" or "right" or "recto" or "verso");

    private static IEnumerable<string> StyleValues(string style, string property) =>
        Declarations(style).Where(declaration => declaration.Property == property)
            .Select(declaration => declaration.Value);

    // A style's declarations, in order, each in lowercase and without !important.
    private static IEnumerable<(string Property, string Value)> Declarations(string style)
    {
        foreach (var declaration in style.Split(';'))
        {
            var colon = declaration.IndexOf(':');
            if (colon >= 0)
            {
                yield return (declaration[..colon].Trim().ToLowerInvariant(), declaration[(colon + 1)..]
                    .Replace("!important", "", StringComparison.OrdinalIgnoreCase).Trim().ToLowerInvariant());
            }
        }
    }

    private ParagraphShape CurrentBlock() => Resolve(OpenContext);

    // A Word list paragraph is numbered when its skipped marker is a number or letters. Only a kind that can be aligned
    // keeps its alignment and direction, and only where the schema keeps them.
    private ParagraphShape Resolve(BlockContext context)
    {
        var (kind, level) = (context.Kind, context.Level);
        if (context.WordList)
        {
            var item = _numberedMarker ? RichTextParagraphKind.NumberedItem : RichTextParagraphKind.BulletedItem;
            (kind, level) = Allows(item) ? (item, context.Level) : (RichTextParagraphKind.Paragraph, 0);
        }

        var canAlign = RichTextParagraph.CanAlign(kind);
        var (aligns, directs) = (_schema.Alignment && canAlign, _schema.Direction && canAlign);
        return new(kind, level, context.Block, aligns ? context.Alignment : RichTextAlignment.Start,
            directs ? context.Direction : RichTextDirection.Auto,
            aligns && directs && context.Sided && context.Direction == RichTextDirection.Auto, context.RightToLeft,
            context.Language, context.WordList ? null : context.Ordered, context.WordList ? _markerNumber : null);
    }

    // A numbered item starts its list at the number Word's marker or its own <ol> gives it, and goes on with the <ol>'s
    // count after a block between two of its items.
    private RichTextParagraph Numbered(RichTextParagraph paragraph, ParagraphShape block) =>
        paragraph.Kind == RichTextParagraphKind.NumberedItem
            && (block.Number ?? block.Ordered?.Take(_paragraphs)) is { } start
                ? new(paragraph.Runs, paragraph.Kind, paragraph.Level)
                {
                    Language = paragraph.Language, ListStart = start,
                }
                : paragraph;

    // A block of the app's own is made by its name, and every other kind by its kind and level. Where the schema keeps
    // directions, a paragraph without one is shown with dir="auto", so its left or right is read by its first letter.
    private static RichTextParagraph ParagraphOf(List<RichTextRun> runs, ParagraphShape block, string? language)
    {
        var alignment = block.Sided && FirstLetterRunsRightToLeft(runs) is { } rightToLeft
            && rightToLeft != block.RightToLeft ? Opposite(block.Alignment) : block.Alignment;
        return block.Block is null
            ? new(runs, block.Kind, block.Level)
            {
                Alignment = alignment, Direction = block.Direction, Language = language,
            }
            : new(runs, block.Block) { Alignment = alignment, Direction = block.Direction, Language = language };
    }

    // Where the schema keeps languages, the block's own or inherited language, else the one all its letters are in. An
    // empty or malformed lang, held as "", means none.
    private string? LanguageOf(List<Piece> pieces, string? block)
    {
        if (!_schema.Language)
        {
            return null;
        }

        if (block is { Length: > 0 })
        {
            return block;
        }

        var languages = pieces.Where(piece => piece.Text.EnumerateRunes().Any(Rune.IsLetter))
            .Select(piece => piece.Language).Distinct().Take(2).ToList();
        return languages is [{ Length: > 0 } language] ? language : null;
    }

    // Whether the first letter, or left-to-right or right-to-left mark, runs right to left, as dir="auto" decides, or
    // null with none.
    private static bool? FirstLetterRunsRightToLeft(List<RichTextRun> runs)
    {
        foreach (var rune in runs.SelectMany(run => run.Text.EnumerateRunes()))
        {
            if (Rune.IsLetter(rune) || rune.Value is 0x200E or 0x200F)
            {
                return rune.Value is 0x200F or (>= 0x0590 and <= 0x08FF) or (>= 0xFB1D and <= 0xFDFF)
                    or (>= 0xFE70 and <= 0xFEFF) or (>= 0x10800 and <= 0x10FFF) or (>= 0x1E800 and <= 0x1EFFF);
            }
        }

        return null;
    }

    private bool Allows(RichTextParagraphKind kind) => _schema.Blocks.HasFlag(kind switch
    {
        RichTextParagraphKind.Heading1 or RichTextParagraphKind.Heading2 or RichTextParagraphKind.Heading3 =>
            RichTextBlocks.Headings,
        RichTextParagraphKind.Quote => RichTextBlocks.Quotes,
        RichTextParagraphKind.BulletedItem => RichTextBlocks.BulletedLists,
        RichTextParagraphKind.NumberedItem => RichTextBlocks.NumberedLists,
        RichTextParagraphKind.TableCell => RichTextBlocks.Tables,
        RichTextParagraphKind.PageBreak => RichTextBlocks.PageBreaks,
        RichTextParagraphKind.CodeBlock => RichTextBlocks.CodeBlocks,
        _ => RichTextBlocks.Rules,
    });

    // An <a> with an href starts a link, and elements inside a link carry it.
    private static LinkState LinkOf(string name, LinkState own, LinkState parent) => name == "a" ? own : parent;

    private void AddText(string text)
    {
        if (_dropNewline && text.StartsWith('\n'))
        {
            text = text[1..];
        }

        _dropNewline = false;
        if (text.AsSpan().IndexOfAnyExcept(" \t\n\f\r") >= 0)
        {
            _started = true;
            // Visible text ends a head left open.
            if (InOpenHead)
            {
                Close("head");
            }

            _inBody |= !InSkipped;
        }

        if (InSkipped)
        {
            // Only the marker's own text: the list paragraph's skipped content after it says nothing about the list.
            _marker?.Append(text);
            return;
        }

        if (text.Length > 0)
        {
            AddPiece(InPre ? text : Whitespace().Replace(text, " "), InPre);
        }
    }

    // Unlike in a browser, an image is a block, so one kept inside a paragraph splits it in two.
    private void AddImage(string? source, string? alt)
    {
        var url = RichTextSchema.CleanLink(source);
        if (url is null || !_schema.Blocks.HasFlag(RichTextBlocks.Images) || !_schema.AllowsImage(url)
            || _cell is not null)
        {
            return;
        }

        FinishParagraph();
        AddAtom(new RichTextParagraph(new RichTextImage(url, alt)));
        _afterImage = true;
    }

    // As a browser does, a rule or image directly in a table goes before the table, after the stray text read so far.
    private void AddAtom(RichTextParagraph paragraph)
    {
        if (FosteringTable() is { } table)
        {
            InsertFostered(table);
            _paragraphs.Insert(table.FirstParagraph++, paragraph);
        }
        else
        {
            _paragraphs.Add(paragraph);
        }
    }

    private void AddBreak()
    {
        if (InSkipped)
        {
            return;
        }

        if (_afterImage)
        {
            _afterImage = false;
            return;
        }

        AddPiece("\n", pre: false);
    }

    // Code keeps its indentation, so a tab in it is four spaces, as in Markdown.
    private static string TextIn(ParagraphShape block, string text) =>
        block.Kind == RichTextParagraphKind.CodeBlock ? text.Replace("\t", "    ") : text;

    private void AddPiece(string text, bool pre)
    {
        // In a <pre>, a newline right after an image only ends the image's line, as a <br> does.
        if (_afterImage && pre && text.StartsWith('\n'))
        {
            (text, _afterImage) = (text[1..], false);
        }

        _afterImage &= text.AsSpan().IndexOfAnyExcept(" \t\n\f\r") < 0;
        Reconstruct();
        // A browser moves text inside a table but outside its cells to just before the table; the text between two
        // blocks there goes in as one paragraph.
        if (FosteringTable() is { } table)
        {
            (table.Fostered ??= []).Add(
                new Piece(text, Formats & _formats, Link, pre, _mentionElement?.Mention, Color, Marks,
                    Around("#text")?.Language));
            return;
        }

        if (_runs is null)
        {
            _block = CurrentBlock();
            (_numberedMarker, _markerNumber) = (false, null);
            _runs = [];
        }

        text = TextIn(_block, text);
        _runs.Add(new Piece(text, Formats & _formats, Link, pre, _mentionElement?.Mention, Color, Marks, Language));
        var shown = text.TrimEnd(' ');
        if (shown.Length > 0)
        {
            _lineHasText = shown[^1] != '\n';
        }
    }

    private void FinishParagraph()
    {
        _afterImage = false;
        // Inside a cell, a block ends a line of the cell instead.
        if (_cell is not null)
        {
            if (_lineHasText)
            {
                _runs!.Add(new Piece("\n", RichTextFormats.None, null, Pre: false, Mention: null, Color: null));
                _lineHasText = false;
            }

            return;
        }

        if (_runs is null)
        {
            return;
        }

        var hasBreak = _runs.Exists(run => run.Text.Contains('\n'));
        var language = LanguageOf(_runs, _block.Language);
        var paragraph = ParagraphOf(TakeRuns(), _block, language);
        // A line break shows a line even with nothing on it, such as a <br> between two paragraphs.
        if (paragraph.Runs.Count > 0 || hasBreak)
        {
            _paragraphs.Add(Numbered(paragraph, _block));
        }
    }

    // A cell takes the next place in its row, even when it's empty.
    private void FinishCell()
    {
        var table = _tables[^1];
        var place = table.Next(header: _cell!.Name == "th");
        var language = LanguageOf(_runs ?? [], _cell.Context.Language);
        _cell = null;
        _afterImage = false;
        table.Cells.Add(new RichTextParagraph(TakeRuns(), place) { Language = language });
    }

    // Takes the paragraph's runs, leaving none for the next paragraph.
    private List<RichTextRun> TakeRuns()
    {
        var runs = _runs is null ? [] : Shown(_runs);
        _runs = null;
        _lineHasText = false;
        return runs;
    }

    // A paragraph's pieces as HTML renders them outside <pre>: no space after another or at a line's start, and none
    // at a line's end. Where the schema keeps languages, each run keeps its own, which its paragraph drops if it's the
    // paragraph's.
    private List<RichTextRun> Shown(List<Piece> pieces)
    {
        var runs = Keep(pieces, (text, i, pre) => pre || text[i] != ' ' || (i > 0 && text[i - 1] is not (' ' or '\n')));
        runs = Keep(runs, (text, i, pre) => pre || text[i] != ' ' || (i < text.Length - 1 && text[i + 1] != '\n'));
        // A paragraph's last line break shows nothing.
        runs = Keep(runs, (text, i, _) => i < text.Length - 1 || text[i] != '\n');
        var shown = new List<RichTextRun>(runs.Count);
        for (var i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            var language = _schema.Language && run.Language is { Length: > 0 } tag ? tag : null;
            if (run.Mention is not { } mark)
            {
                shown.Add(new RichTextRun(run.Text, run.Formats, run.Link, run.Color, vetted: true, run.Marks)
                {
                    Language = language,
                });
                continue;
            }

            // A mention's pieces, such as text on both sides of a tag inside its span, are one run.
            var text = new StringBuilder(run.Text);
            while (i + 1 < runs.Count && ReferenceEquals(runs[i + 1].Mention, mark))
            {
                text.Append(runs[++i].Text);
            }

            shown.Add(new RichTextRun(mark.Of(text.ToString()), run.Formats & ~RichTextFormats.Link, run.Color,
                run.Marks.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { Language = language });
        }

        return shown;
    }

    // The open table when the parser is inside it but outside its cells and caption.
    private Element? TableOutsideCells() => LastOpen("table") is { } table
        && Array.TrueForAll(["td", "th", "caption"], part => (LastOpen(part)?.Serial ?? 0) < table.Serial)
            ? table : null;

    // The table that text goes before: the innermost open block is the table or one of its sections or rows, and no
    // cell is being read, since inside a cell a nested table's stray text joins the cell's text.
    private Element? FosteringTable() => _cell is null && _openBounds[(int)Scope.Inline] is [.., var inner]
        && inner.Name is "table" or "tbody" or "thead" or "tfoot" or "tr" ? LastOpen("table") : null;

    // Keeps the characters the test passes, given the paragraph's text, an index into it, and whether it's in <pre>.
    private static List<Piece> Keep(List<Piece> runs, Func<string, int, bool, bool> keep)
    {
        var text = string.Concat(runs.Select(run => run.Text));
        var offset = 0;
        var result = new List<Piece>(runs.Count);
        foreach (var run in runs)
        {
            var kept = new StringBuilder(run.Text.Length);
            for (var i = 0; i < run.Text.Length; i++)
            {
                if (keep(text, offset + i, run.Pre))
                {
                    kept.Append(run.Text[i]);
                }
            }

            offset += run.Text.Length;
            result.Add(run with { Text = kept.ToString() });
        }

        return result;
    }

    // Inside a link, an underline from a style is the link's own look, as Google Docs writes it, not a format.
    private static RichTextFormats FormatsOf(string name, string style, RichTextFormats inherited, bool inLink)
    {
        var formats = inherited;
        if (TagFormats.TryGetValue(name, out var tagFormat))
        {
            formats = With(formats, tagFormat);
        }

        // The element's own font family, from the last font-family or font shorthand, as a browser keeps it.
        string? family = null;
        foreach (var (property, value) in Declarations(style))
        {
            if (property == "font-family")
            {
                family = value;
            }
            else if (property == "font")
            {
                // A keyword or var() clears the family; a browser drops most other unmatched values as invalid.
                var match = FontShorthand().Match(value);
                var clears = value.Contains("var(", StringComparison.Ordinal) || value is "inherit" or "initial"
                    or "unset" or "revert" or "revert-layer" or "caption" or "icon" or "menu" or "message-box"
                    or "small-caption" or "status-bar";
                family = match.Success ? match.Groups[1].Value : clears ? "" : family;
            }

            formats = property switch
            {
                "font-weight" => Weight(formats, value),
                "font-style" when value == "italic" || value.StartsWith("oblique", StringComparison.Ordinal) =>
                    With(formats, RichTextFormats.Italic),
                "font-style" when value == "normal" => formats & ~RichTextFormats.Italic,
                "font" when value is not ("inherit" or "initial" or "unset" or "revert") => Font(formats, value),
                "text-decoration" or "text-decoration-line" => Decoration(formats, value, inLink),
                "vertical-align" when value == "super" => With(formats, RichTextFormats.Superscript),
                "vertical-align" when value == "sub" => With(formats, RichTextFormats.Subscript),
                "vertical-align" when value == "baseline" =>
                    formats & ~(RichTextFormats.Subscript | RichTextFormats.Superscript),
                _ => formats,
            };
        }

        return family is not null && IsMonospace(family) ? With(formats, RichTextFormats.Code) : formats;
    }

    private static RichTextFormats Weight(RichTextFormats formats, string value)
    {
        var number = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : double.NaN;
        if (value is "bold" or "bolder" || number >= 600)
        {
            return With(formats, RichTextFormats.Bold);
        }

        return value is "normal" or "lighter" || number < 600 ? formats & ~RichTextFormats.Bold : formats;
    }

    // The font shorthand resets the weight and style it doesn't name.
    private static RichTextFormats Font(RichTextFormats formats, string value)
    {
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        formats = parts.Any(part => Weight(RichTextFormats.None, part) == RichTextFormats.Bold)
            ? With(formats, RichTextFormats.Bold)
            : formats & ~RichTextFormats.Bold;
        return parts.Any(part => part is "italic" or "oblique")
            ? With(formats, RichTextFormats.Italic)
            : formats & ~RichTextFormats.Italic;
    }

    private static RichTextFormats Decoration(RichTextFormats formats, string value, bool inLink)
    {
        if (!inLink && value.Contains("underline", StringComparison.Ordinal))
        {
            formats = With(formats, RichTextFormats.Underline);
        }

        return value.Contains("line-through", StringComparison.Ordinal)
            ? With(formats, RichTextFormats.Strikethrough)
            : formats;
    }

    // Google Docs and Word have no code format; people set code in a monospace font there, so that reads as code.
    private static bool IsMonospace(string families) => families.Split(',')
        .Select(family => family.Trim().Trim('"', '\'').ToLowerInvariant())
        .Any(family => family is "monospace" or "courier new" or "courier" or "consolas" or "menlo" or "monaco");

    private static RichTextFormats With(RichTextFormats formats, RichTextFormats format) => format switch
    {
        RichTextFormats.Subscript => (formats & ~RichTextFormats.Superscript) | format,
        RichTextFormats.Superscript => (formats & ~RichTextFormats.Subscript) | format,
        _ => formats | format,
    };

    private static bool IsDoctype(string markup) => markup.StartsWith("<!doctype", StringComparison.OrdinalIgnoreCase);

    // Quirks mode stays for non-HTML doctypes, HTML 2 or 3, 4.0 transitional or frameset, and 4.01 ones with no DTD URL.
    private static bool IsQuirksDoctype(string markup)
    {
        var doctype = Whitespace().Replace(markup, " ").ToLowerInvariant();
        var oldLoose = doctype.Contains("//dtd html 4.01 transitional//", StringComparison.Ordinal)
            || doctype.Contains("//dtd html 4.01 frameset//", StringComparison.Ordinal);
        return !doctype.StartsWith("<!doctype html", StringComparison.Ordinal)
            || doctype.Contains("//dtd html 2", StringComparison.Ordinal)
            || doctype.Contains("//dtd html 3", StringComparison.Ordinal)
            || doctype.Contains("//dtd html 4.0 transitional//", StringComparison.Ordinal)
            || doctype.Contains("//dtd html 4.0 frameset//", StringComparison.Ordinal)
            || (oldLoose && !doctype.Contains(".dtd", StringComparison.Ordinal));
    }

    // Reads to the end of a start tag, keeping only the attributes that Attributes keeps; RichTextCanonical mirrors it.
    private Attributes ReadAttributes()
    {
        string? align = null;
        string? ownAlign = null;
        string? direction = null;
        string? language = null;
        string? xmlLanguage = null;
        string? listStart = null;
        string? itemValue = null;
        string? pageBreak = null;
        string? block = null;
        string? mark = null;
        string? color = null;
        string? style = null;
        string? href = null;
        string? source = null;
        string? alt = null;
        string? mention = null;
        string? trigger = null;
        var selfClosing = false;
        while (_position < _html.Length)
        {
            var character = _html[_position];
            if (character == '>')
            {
                _position++;
                break;
            }

            selfClosing = character == '/' && CharAt(_position + 1) == '>';
            if (character == '/' || IsWhitespace(character))
            {
                _position++;
                continue;
            }

            // An attribute name runs to whitespace, "/", ">" or "=", though it may start with "=".
            var start = _position++;
            while (_position < _html.Length && !IsWhitespace(_html[_position])
                && _html[_position] is not ('/' or '>' or '='))
            {
                _position++;
            }

            var name = _html[start.._position];
            SkipWhitespace();
            var value = "";
            if (CharAt(_position) == '=')
            {
                _position++;
                SkipWhitespace();
                value = ReadAttributeValue();
            }

            // As in a browser, the first of a repeated attribute counts.
            if (style is null && name.Equals("style", StringComparison.OrdinalIgnoreCase))
            {
                style = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (href is null && name.Equals("href", StringComparison.OrdinalIgnoreCase))
            {
                href = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (source is null && name.Equals("src", StringComparison.OrdinalIgnoreCase))
            {
                source = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (alt is null && name.Equals("alt", StringComparison.OrdinalIgnoreCase))
            {
                alt = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (mention is null && name.Equals("data-mention", StringComparison.OrdinalIgnoreCase))
            {
                mention = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (trigger is null && name.Equals("data-trigger", StringComparison.OrdinalIgnoreCase))
            {
                trigger = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (color is null && name.Equals("data-tb-color", StringComparison.OrdinalIgnoreCase))
            {
                color = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (mark is null && name.Equals("data-tb-mark", StringComparison.OrdinalIgnoreCase))
            {
                mark = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (block is null && name.Equals("data-tb-block", StringComparison.OrdinalIgnoreCase))
            {
                block = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (align is null && name.Equals("align", StringComparison.OrdinalIgnoreCase))
            {
                align = Keyword(value);
            }
            else if (ownAlign is null && name.Equals("data-tb-align", StringComparison.OrdinalIgnoreCase))
            {
                ownAlign = Keyword(value);
            }
            else if (direction is null && name.Equals("dir", StringComparison.OrdinalIgnoreCase))
            {
                direction = Keyword(value);
            }
            else if (pageBreak is null && name.Equals("data-tb-break", StringComparison.OrdinalIgnoreCase))
            {
                pageBreak = Keyword(value);
            }
            else if (language is null && name.Equals("lang", StringComparison.OrdinalIgnoreCase))
            {
                language = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (xmlLanguage is null && name.Equals("xml:lang", StringComparison.OrdinalIgnoreCase))
            {
                xmlLanguage = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (listStart is null && name.Equals("start", StringComparison.OrdinalIgnoreCase))
            {
                listStart = HtmlCharacterReferences.DecodeAttribute(value);
            }
            else if (itemValue is null && name.Equals("value", StringComparison.OrdinalIgnoreCase))
            {
                itemValue = HtmlCharacterReferences.DecodeAttribute(value);
            }
        }

        // An empty or malformed lang still hides the language around it, as in a browser, so it's kept as "".
        var tag = language ?? xmlLanguage;
        return new(style ?? "", href, source, alt, mention is null ? null : new(mention, trigger ?? ""),
            RichTextRun.ColorOf(color), mark, block, align, ownAlign, direction, pageBreak, selfClosing,
            tag is null ? null : RichTextParagraph.LanguageTag(tag) ?? "", LeadingNumber(listStart),
            LeadingNumber(itemValue));

        static string Keyword(string value) => HtmlCharacterReferences.DecodeAttribute(value).Trim().ToLowerInvariant();

        static int? LeadingNumber(string? value) => value is null ? null
            : ListNumber(LeadingDigits().Match(value).Groups[1].Value);
    }

    // The number these digits are, or null for anything else or more than a list can start at.
    private static int? ListNumber(string digits) =>
        int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number <= RichTextParagraph.MaxListStart ? number : null;

    private string ReadAttributeValue()
    {
        var quote = CharAt(_position);
        if (quote is '"' or '\'')
        {
            var end = _html.IndexOf(quote, _position + 1);
            var value = end < 0 ? _html[(_position + 1)..] : _html[(_position + 1)..end];
            _position = end < 0 ? _html.Length : end + 1;
            return value;
        }

        var start = _position;
        while (_position < _html.Length && !IsWhitespace(_html[_position]) && _html[_position] != '>')
        {
            _position++;
        }

        return _html[start.._position];
    }

    private void ReadRawText(string name)
    {
        var end = name == "plaintext" ? -1 : FindEndTag(name);
        var content = _html[_position..(end < 0 ? _html.Length : end)];
        _position = end < 0 ? _html.Length : end;
        AddText(content);
    }

    private int FindEndTag(string name)
    {
        var from = _position;
        while (true)
        {
            var index = _html.IndexOf("</" + name, from, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return -1;
            }

            var after = CharAt(index + 2 + name.Length);
            if (after is '>' or '/' || IsWhitespace(after))
            {
                return index;
            }

            from = index + 2;
        }
    }

    private string ReadName()
    {
        var start = _position;
        while (_position < _html.Length && !IsWhitespace(_html[_position]) && _html[_position] is not ('/' or '>'))
        {
            _position++;
        }

        return _html[start.._position].ToLowerInvariant();
    }

    private void SkipPast(char character)
    {
        var index = _html.IndexOf(character, _position);
        _position = index < 0 ? _html.Length : index + 1;
    }

    private void SkipWhitespace()
    {
        while (_position < _html.Length && IsWhitespace(_html[_position]))
        {
            _position++;
        }
    }

    private char CharAt(int index) => index < _html.Length ? _html[index] : '\0';

    internal static bool IsWhitespace(char character) => character is ' ' or '\t' or '\n' or '\f';

    [GeneratedRegex("[\t\n\f\r ]+")]
    private static partial Regex Whitespace();

    // Word writes a list item's bullet or number as text, in a span styled mso-list: Ignore.
    [GeneratedRegex(@"mso-list:\s*ignore", RegexOptions.IgnoreCase)]
    private static partial Regex WordListMarker();

    // The font shorthand's family list comes after its size, as in "italic 10pt/12pt Consolas, monospace".
    [GeneratedRegex(@"(?:^|\s)(?:\d*\.?\d+(?:(?!deg|g?rad|turn)[a-z]+|%)|0|(?:x{1,3}-)?(?:small|large)|medium|smaller|larger)(?:\s*/\s*\S+)?\s+(.+)$")]
    private static partial Regex FontShorthand();

    // Word writes a list paragraph's level in its style, as in mso-list:l0 level2 lfo1.
    [GeneratedRegex(@"mso-list:\s*l\d+\s+level(\d{1,2})", RegexOptions.IgnoreCase)]
    private static partial Regex WordListLevel();

    // A browser reads a whole number from the start of an attribute, whatever follows it.
    [GeneratedRegex(@"^[ \t\n\f\r]*\+?([0-9]+)")]
    private static partial Regex LeadingDigits();

    // A numbered list's marker is a number or letters with a period or parenthesis, as in "1.", "a)" or "iv.".
    [GeneratedRegex(@"^\(?([0-9]+|[a-z]+|[A-Z]+)[.)]$")]
    private static partial Regex NumberedMarker();

    private sealed class Element(string name, string style, LinkState own, RichTextFormats formats, LinkState link,
        BlockContext context, bool block, bool pre, bool skipped, int firstParagraph)
    {
        public string Name { get; } = name;

        public string Style { get; } = style;

        // An <a>'s own href, which a reopened copy of it keeps, so its scheme is checked once.
        public LinkState Own { get; } = own;

        // Changes when a formatting element around it ends while it stays open.
        public RichTextFormats Formats { get; set; } = formats;

        // The link the text inside belongs to; changes as Formats does.
        public LinkState Link { get; set; } = link;

        public BlockContext Context { get; } = context;

        public bool Block { get; } = block;

        public bool Pre { get; } = pre;

        public bool Skipped { get; } = skipped;

        // For a table, moves past each paragraph inserted ahead of it for text and blocks a browser moves out of it.
        public int FirstParagraph { get; set; } = firstParagraph;

        // A table's text outside its cells, which a browser shows before it.
        public List<Piece>? Fostered { get; set; }

        // For a block directly in a table, the table it goes before.
        public Element? FosteredInto { get; set; }

        // For a <span data-mention>, the mention its text is.
        public MentionMark? Mention { get; set; }

        // For a <span data-tb-color>, the color it gives its text.
        public Tone? OwnColor { get; init; }

        // The color of the text inside: its own, or the one around it.
        public Tone? Color { get; set; }

        // For one of the app's marks, its name.
        public string? OwnMark { get; init; }

        // The app's marks the text inside has: its own and those around it, joined as a run keeps them.
        public string Marks { get; set; } = "";

        // Its own lang or xml:lang, as Attributes holds it.
        public string? OwnLanguage { get; init; }

        // The language of the text inside: its own, or the one around it.
        public string? Language { get; set; }

        // The element that was innermost when it opened.
        public Element? Parent { get; set; }

        public bool IsOpen { get; set; }

        // Rises with each element opened, so of two open elements the one with the higher serial is above.
        public int Serial { get; set; }
    }

    // A table being read: its cells so far, and the place of the next.
    private sealed class Table(Element element)
    {
        private int _row;
        private int _column;
        private bool _rowEnded;

        public Element Element { get; } = element;

        public List<RichTextParagraph> Cells { get; } = [];

        // Ends the row, so the next cell starts a new one.
        public void EndRow() => _rowEnded = true;

        // A row with no cells takes no place, as a table shows nothing for it.
        public RichTextTableCell Next(bool header)
        {
            if (_rowEnded && _column > 0)
            {
                _row++;
                _column = 0;
            }

            _rowEnded = false;
            return new RichTextTableCell(_row, _column++, header);
        }
    }

    private readonly record struct Piece(string Text, RichTextFormats Formats, string? Link, bool Pre,
        MentionMark? Mention, Tone? Color, string Marks = "", string? Language = null);

    // A mention span's id and trigger. A class, so two spans for the same item stay two mentions.
    private sealed class MentionMark(string id, string trigger)
    {
        // The trigger counts only when the text starts with it; otherwise the whole text is the item's.
        public Mention Of(string text)
        {
            var typed = trigger.Length > 0 && text.StartsWith(trigger, StringComparison.Ordinal) ? trigger : "";
            return new(typed, new MentionItem(text[typed.Length..]) { Id = id });
        }
    }

    // Target is any href (a styled underline under it is the link's look); Kept is Target if the schema allows it.
    private readonly record struct LinkState(string? Target, string? Kept);

    // An <ol> being read, and the number its next item takes.
    private sealed class OrderedList(int? start)
    {
        private int _next = start ?? 1;
        private bool _given = start is not null;
        // Where the last item went among the paragraphs.
        private int? _last;

        // Gives the next item a number of its own, as an <li>'s value does.
        public void Give(int number) => (_next, _given) = (number, true);

        // Counts an item, and returns the number it starts its list at: one it was given, or its count when another
        // block has come since the item before it. Null goes on from that item.
        public int? Take(List<RichTextParagraph> paragraphs)
        {
            var afterBlock = _last is { } last
                && paragraphs.Skip(last + 1).Any(item => !RichTextParagraph.IsListItem(item.Kind));
            int? start = (_given || afterBlock) && _next <= RichTextParagraph.MaxListStart ? _next : null;
            (_next, _given, _last) = (_next + 1, false, paragraphs.Count);
            return start;
        }
    }

    // The kind and level of paragraph an element's text goes in, the count of lists around it, the innermost of them if
    // it's an <ol>, its alignment, whether that came from left or right, its direction, the direction its left and right
    // were read by, and its language.
    private readonly record struct BlockContext(RichTextParagraphKind Kind, int Level, bool WordList, int Lists,
        OrderedList? Ordered, string? Block = null, RichTextAlignment Alignment = RichTextAlignment.Start, bool Sided = false,
        RichTextDirection Direction = RichTextDirection.Auto, bool RightToLeft = false, string? Language = null);

    // What a paragraph is made as: its kind and level, the name of a block of the app's own, its alignment, its
    // direction, whether its left or right is read again by its first letter, the direction it was read by, the
    // language of its block, the <ol> it's in and the number of its Word marker.
    private readonly record struct ParagraphShape(RichTextParagraphKind Kind, int Level, string? Block,
        RichTextAlignment Alignment, RichTextDirection Direction, bool Sided, bool RightToLeft, string? Language,
        OrderedList? Ordered, int? Number);

    // A start tag's style, href, src and alt, the id and trigger of a mention, its text color, the mark and the block
    // it names, its align, data-tb-align, dir and data-tb-break in lowercase, whether it closed itself, its lang (or
    // xml:lang) as a tag in its usual case, "" when empty or malformed and null when it has none, and an <ol>'s start
    // and an <li>'s value.
    private readonly record struct Attributes(string Style, string? Href, string? Source, string? Alt,
        MentionMark? Mention, Tone? Color, string? Mark, string? Block, string? Align, string? OwnAlign,
        string? Direction, string? Break, bool SelfClosing, string? Language, int? Start, int? Value);

    private enum Scope
    {
        Inline,
        Button,
        ListItem,
        Definition,
        Table,
        Block,
    }
}
