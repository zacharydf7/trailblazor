using System.Text;

namespace Trailblazor.Primitives;

// Joins a long text, which a script sends in parts, one event each, since Blazor Server limits a message's size.
internal sealed class TextParts
{
    private readonly StringBuilder _parts = new();

    // The whole text once its last part is in, or null while more follow. A first part drops what a connection lost
    // partway through left behind.
    public string? Add(string? part, bool starts, bool continues)
    {
        if (starts)
        {
            _parts.Clear();
        }

        _parts.Append(part);
        if (continues)
        {
            return null;
        }

        var text = _parts.ToString();
        _parts.Clear();
        return text;
    }
}
