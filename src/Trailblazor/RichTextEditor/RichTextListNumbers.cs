namespace Trailblazor;

// Counts a document's list items as a browser numbers them. A list goes on while nothing but the lists nested in its
// items comes between them. No item may be more than one level deeper than the one before it.
internal sealed class RichTextListNumbers
{
    // Each open list's kind and the number its next item takes, outermost first.
    private readonly List<(RichTextParagraphKind Kind, int Next)> _open = [];

    // A paragraph that isn't a list item ends every list.
    public void End() => _open.Clear();

    // Whether an item of this kind at this level goes on with a list.
    public bool IsOpen(RichTextParagraphKind kind, int level) => _open.Count > level && _open[level].Kind == kind;

    // Counts an item, and returns the number it would have without a start of its own.
    public int Add(RichTextParagraphKind kind, int level, int? start)
    {
        if (_open.Count > level + 1)
        {
            _open.RemoveRange(level + 1, _open.Count - level - 1);
        }

        if (!IsOpen(kind, level))
        {
            _open.RemoveRange(level, _open.Count - level);
            _open.Add((kind, 1));
        }

        var next = _open[level].Next;
        _open[level] = (kind, (start ?? next) + 1);
        return next;
    }
}
