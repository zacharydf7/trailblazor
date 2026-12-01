using System.Text.RegularExpressions;

namespace Trailblazor.Tokens;

// One channel of a relative oklch() color, such as calc(l - 0.06 + 0.12 * clamp(0, (0.2 - l) * 1000, 1)), worked out
// from the origin color's l, c and h with the arithmetic and the calc(), min(), max() and clamp() the stylesheet uses.
public sealed partial class Channel
{
    private readonly IReadOnlyList<string> _parts;
    private readonly IReadOnlyDictionary<string, decimal> _origin;
    private int _next;

    private Channel(string expression, IReadOnlyDictionary<string, decimal> origin)
    {
        var matches = Part().Matches(expression);
        var read = matches.Count == 0 ? 0 : matches[^1].Index + matches[^1].Length;
        if (read != expression.TrimEnd().Length)
        {
            throw new InvalidOperationException($"A channel can't read {expression[read..].Trim()} in {expression}.");
        }

        _parts = [.. matches.Select(match => match.Groups[1].Value)];
        _origin = origin;
    }

    public static decimal Evaluate(string expression, decimal l, decimal c, decimal h)
    {
        var channel = new Channel(expression, new Dictionary<string, decimal> { ["l"] = l, ["c"] = c, ["h"] = h });
        var value = channel.Sum();
        return channel._next == channel._parts.Count ? value
            : throw new InvalidOperationException($"{expression} has more after its value.");
    }

    private decimal Sum()
    {
        var value = Product();
        while (Peek() is "+" or "-")
        {
            value = Take() == "+" ? value + Product() : value - Product();
        }

        return value;
    }

    private decimal Product()
    {
        var value = Factor();
        while (Peek() is "*" or "/")
        {
            value = Take() == "*" ? value * Factor() : value / Factor();
        }

        return value;
    }

    private decimal Factor()
    {
        var part = Take();
        if (part == "-")
        {
            return -Factor();
        }

        if (part == "(")
        {
            return Closed(Sum());
        }

        if (_origin.TryGetValue(part, out var channel))
        {
            return channel;
        }

        if (part is "calc" or "min" or "max" or "clamp")
        {
            Expect("(");
            List<decimal> arguments = [Sum()];
            while (Peek() == ",")
            {
                Take();
                arguments.Add(Sum());
            }

            Expect(")");
            return part switch
            {
                "calc" when arguments.Count == 1 => arguments[0],
                "min" => arguments.Min(),
                "max" => arguments.Max(),
                "clamp" when arguments.Count == 3 => Math.Max(arguments[0], Math.Min(arguments[1], arguments[2])),
                _ => throw new InvalidOperationException($"{part}() takes other arguments."),
            };
        }

        return TokenValue.TryParse(part) ?? throw new InvalidOperationException($"A channel can't use {part}.");
    }

    private decimal Closed(decimal value)
    {
        Expect(")");
        return value;
    }

    private void Expect(string part)
    {
        if (Take() != part)
        {
            throw new InvalidOperationException($"A channel is missing its {part}.");
        }
    }

    private string? Peek() => _next < _parts.Count ? _parts[_next] : null;

    private string Take() => Peek() is { } part ? _parts[_next++]
        : throw new InvalidOperationException("A channel ends too soon.");

    // Each part starts where the last ended, so matching stops at a symbol the channel can't read instead of skipping
    // it.
    [GeneratedRegex(@"\G\s*(\d*\.?\d+|[a-z]+|[-+*/(),])")]
    private static partial Regex Part();
}
