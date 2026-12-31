using System.Text;
using System.Text.RegularExpressions;

namespace Trailblazor;

// Patterns such as "(000) 000-0000": 0 takes a digit, a a letter and * either, a ? after a token lets its slot stay
// empty, \ makes the next character literal, and every other character is shown as it is. An app's tokens add to those
// three or replace them. text-mask.js fits typed text the same way, and TextMaskCases.json holds cases both must agree
// on.
internal sealed class TextMask
{
    private const string Samples = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    private static readonly MaskToken Digit = new("[0-9]");

    private static readonly Dictionary<char, MaskToken> BuiltIn = new()
    {
        ['0'] = Digit,
        ['a'] = new(@"\p{L}"),
        ['*'] = new(@"[\p{L}\p{Nd}]"),
    };

    private readonly string[] _patterns;
    private readonly Dictionary<char, MaskToken> _tokens;

    // Each pattern's parts: a slot, or a literal with no slot.
    private readonly List<List<Part>> _parts = [];

    public TextMask(IReadOnlyList<string> patterns, IReadOnlyDictionary<char, MaskToken>? tokens = null)
    {
        _patterns = [.. patterns];
        _tokens = tokens is null ? [] : new(tokens);
        if (_patterns.Length == 0)
        {
            throw new ArgumentException("A list of masks needs at least one pattern.", nameof(patterns));
        }

        if (_tokens.ContainsKey('\\') || _tokens.ContainsKey('?'))
        {
            throw new ArgumentException(@"A mask token can't be \ or ?, since a mask uses them itself.",
                nameof(tokens));
        }

        // Every token is read here, used or not, as the browser reads each one.
        var slots = BuiltIn.ToDictionary(pair => pair.Key, pair => new Slot(pair.Value));
        foreach (var (character, token) in _tokens)
        {
            slots[character] = new(token);
        }

        foreach (var pattern in _patterns)
        {
            var parts = new List<Part>();
            for (var index = 0; index < pattern.Length; index++)
            {
                var character = pattern[index];
                if (character == '\\' && index + 1 < pattern.Length)
                {
                    parts.Add(new(pattern[++index], null, false));
                }
                else if (slots.TryGetValue(character, out var slot))
                {
                    var optional = index + 1 < pattern.Length && pattern[index + 1] == '?';
                    if (optional)
                    {
                        index++;
                    }

                    parts.Add(new('_', slot, optional));
                }
                else
                {
                    parts.Add(new(character, null, false));
                }
            }

            if (parts.All(part => part.Slot is null))
            {
                throw new ArgumentException(
                    $"The mask \"{pattern}\" has no token, such as 0, a or *, for text to go in.", nameof(patterns));
            }

            _parts.Add(parts);
        }

        DigitsOnly = _parts.All(parts => parts.All(part => part.Slot is null || part.Slot.Token == Digit));
    }

    public IReadOnlyList<string> Patterns => _patterns;

    public bool DigitsOnly { get; }

    // The tokens as text-mask.js takes them: each character's pattern and case change.
    public Dictionary<string, string[]> ScriptTokens => _tokens.ToDictionary(pair => pair.Key.ToString(),
        pair => new[] { pair.Value.Pattern, pair.Value.Case.ToString() });

    // The first pattern with each slot shown as an underscore, as a hint of what to type.
    public string Hint => string.Concat(_parts[0].Select(part => part.Literal));

    // Each pattern filled in, such as "(123) 456-7890", which says the format in words a screen reader can read.
    public IEnumerable<string> Examples => _parts.Select(Example);

    public bool IsFor(IReadOnlyList<string> patterns, IReadOnlyDictionary<char, MaskToken>? tokens) =>
        _patterns.SequenceEqual(patterns) && _tokens.Count == (tokens?.Count ?? 0)
        && _tokens.All(pair => tokens!.TryGetValue(pair.Key, out var token) && token == pair.Value);

    // Text fits the pattern that skips the fewest of its characters; on a tie, one it fills wins, then the earlier one.
    public Fitted Fit(string text, bool hasLiterals) => _parts.Select(parts => Fit(parts, text, hasLiterals))
        .OrderBy(fitted => fitted.PassedOver).ThenBy(fitted => !fitted.Complete).First();

    // Each slot takes the next character that fits it, and literals show once a slot after them is filled, or the
    // pattern's end is reached. Text passes over as much of a run of literals as it starts with, so "+447700" skips
    // the "+44" but a typed 4 still fills the slot after a literal "+44 ". It returns how many characters it passed
    // over and whether every required slot is filled. Only characters some slot takes count as passed over, since the
    // text the browser fits again holds the current pattern's separators, such as "-" or "(", and they mustn't keep
    // that pattern ahead.
    private Fitted Fit(List<Part> parts, string text, bool hasLiterals)
    {
        var shown = new StringBuilder();
        var slotted = new StringBuilder();
        var pending = new StringBuilder();
        var (at, passedOver, complete, ranOut) = (0, 0, true, false);
        for (var index = 0; index < parts.Count; index++)
        {
            if (parts[index].Slot is not { } slot)
            {
                var run = string.Concat(parts.Skip(index).TakeWhile(part => part.Slot is null)
                    .Select(part => part.Literal));
                pending.Append(run);
                index += run.Length - 1;
                for (var matched = 0; hasLiterals && matched < run.Length && at < text.Length
                    && IsLiteral(run[matched], text[at]); matched++)
                {
                    at++;
                }

                continue;
            }

            var (taken, leftEmpty) = (default(char), false);
            for (; at < text.Length && !slot.Takes(text[at], out taken); at++)
            {
                // An optional slot leaves a character to a later part that takes it, such as the "-" in "aa?-000".
                if (parts[index].Optional && TakenLater(parts, index, text[at], hasLiterals))
                {
                    leftEmpty = true;
                    break;
                }

                passedOver += SlotTakes(text[at]) ? 1 : 0;
            }

            if (leftEmpty)
            {
                continue;
            }

            if (at == text.Length)
            {
                complete = parts.Skip(index).All(part => part.Slot is null || part.Optional);
                ranOut = true;
                break;
            }

            shown.Append(pending).Append(taken);
            slotted.Append(taken);
            pending.Clear();
            at++;
        }

        if (!ranOut)
        {
            shown.Append(pending);
        }

        return new(shown.ToString(), slotted.ToString(), complete, passedOver + text.Skip(at).Count(SlotTakes));
    }

    private bool SlotTakes(char character) =>
        _parts.Any(parts => parts.Any(part => part.Slot?.Takes(character, out _) == true));

    private static bool TakenLater(List<Part> parts, int index, char character, bool hasLiterals) =>
        parts.Skip(index + 1).Any(part =>
            part.Slot is { } slot ? slot.Takes(character, out _) : hasLiterals && IsLiteral(part.Literal, character));

    // A digit in the pattern can be typed in any script.
    private static bool IsLiteral(char literal, char character) => literal == character
        || char.IsDigit(character) && literal == TypedText.AsciiDigits(character.ToString())[0];

    // Letter slots count up from A and digit slots from 1, as in "(123) 456-7890" and "AB-1-CD"; a slot that takes
    // neither shows the first letter or digit it does take.
    private static string Example(List<Part> parts)
    {
        var example = new StringBuilder();
        var (digits, letters) = (0, 0);
        foreach (var part in parts)
        {
            if (part.Slot is not { } slot)
            {
                example.Append(part.Literal);
                continue;
            }

            if (slot.Takes((char)('A' + letters % 26), out var taken))
            {
                letters++;
            }
            else if (slot.Takes((char)('0' + (digits + 1) % 10), out taken))
            {
                digits++;
            }
            else
            {
                taken = '_';
                foreach (var sample in Samples)
                {
                    if (slot.Takes(sample, out var cased))
                    {
                        taken = cased;
                        break;
                    }
                }
            }

            example.Append(taken);
        }

        return example.ToString();
    }

    public readonly record struct Fitted(string Text, string Slotted, bool Complete, int PassedOver);

    private readonly record struct Part(char Literal, Slot? Slot, bool Optional);

    private sealed class Slot(MaskToken token)
    {
        private readonly Regex _pattern = new($@"\A(?:{token.Pattern})\z", RegexOptions.CultureInvariant);

        public MaskToken Token => token;

        // The case changes before the pattern checks the character, and a digit of another script that the pattern
        // doesn't take goes in as its ASCII digit, as in text-mask.js.
        public bool Takes(char character, out char taken)
        {
            taken = token.Case switch
            {
                MaskCase.Upper => char.ToUpperInvariant(character),
                MaskCase.Lower => char.ToLowerInvariant(character),
                _ => character,
            };
            if (!_pattern.IsMatch(taken.ToString()) && char.IsDigit(taken))
            {
                taken = TypedText.AsciiDigits(taken.ToString())[0];
            }

            return _pattern.IsMatch(taken.ToString());
        }
    }
}
