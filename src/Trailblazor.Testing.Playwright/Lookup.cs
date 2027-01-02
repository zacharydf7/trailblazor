using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

internal static class Lookup
{
    // How long a helper waits for what it finds by name to be in the page, apart from the action's own timeout.
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    // What a screen reader reads, as bUnit's helpers work it out: the elements aria-labelledby names, else an
    // aria-label, else the text outside hidden parts, each with every run of spaces, tabs and line breaks read as one
    // space. A field's label is the text of its label part, without the hidden asterisk of a required one, and a
    // group's legend holds its info button beside that text.
    private const string Read = """
        const text = node => [...node.childNodes].map(child => child.nodeType === 3 ? child.data
            : child.nodeType !== 1 || child.getAttribute('aria-hidden') === 'true' || child.hasAttribute('hidden')
                ? '' : child.getAttribute('aria-label') ? ` ${child.getAttribute('aria-label')} `
                : child.localName === 'img' ? ` ${child.getAttribute('alt') ?? ''} `
                : child.localName !== 'br' && getComputedStyle(child).display === 'inline' ? text(child)
                : ` ${text(child)} `).join('');
        const words = value => value.split(/[ \t\n\f\r]+/).filter(word => word).join(' ');
        const own = element => words(element.getAttribute('aria-label')
            ?? (element.getAttribute('aria-hidden') === 'true' ? '' : text(element)));
        const name = element => {
            const labels = (element.getAttribute('aria-labelledby') ?? '').split(/\s+/).filter(id => id)
                .map(id => element.ownerDocument.getElementById(id)).filter(label => label).map(own)
                .filter(name => name);
            return labels.length > 0 ? labels.join(' ') : own(element);
        };
        const label = control => {
            const part = control.closest('[data-commits]')?.querySelector('[data-part=label]');
            return !part ? name(control)
                : own(part.localName === 'legend' ? part.querySelector(':scope > span') ?? part : part);
        };
        """;

    private const string Names = $"elements => {{ {Read} return elements.map(name); }}";

    // The name of one element, for a script that reads it along with something else.
    public const string Name = $"element => {{ {Read} return name(element); }}";

    // An element's aria-label with its whitespace collapsed, as a name takes it, or null when it has none.
    public const string AriaLabel = $"element => {{ {Read} const given = element.getAttribute('aria-label'); "
        + "return given === null ? null : words(given); }";

    // Text read outside the page, with each run of spaces, tabs and line breaks as one space, as Read takes it.
    public static string Words(string text) =>
        string.Join(' ', text.Split([' ', '\t', '\n', '\f', '\r'], StringSplitOptions.RemoveEmptyEntries));

    // The names of each element's part, or of the element itself when no part is given; null where it has no part.
    private const string PartNames = $$"""
        (elements, part) => { {{Read}}
            return elements.map(element => part ? element.querySelector(part) : element)
                .map(named => named ? name(named) : null); }
        """;

    private const string Labels = $"controls => {{ {Read} return controls.map(label); }}";

    // The label of a field, from its control, as TbFieldLocator.LabelAsync reads it.
    public const string Label = $"control => {{ {Read} return label(control); }}";

    // Waits a short while for the element with this name, then fails, listing up to a dozen of its kind that are
    // there, so a misspelled name doesn't cost the action's whole timeout.
    public static Task FoundAsync(ILocator found, ILocator kind, string noun, string name) => WaitAsync(found,
        $"No {noun} named \"{name}\"", () => kind.EvaluateAllAsync<string[]>(Names), $"{noun}s", "named");

    // Waits for a field with this label as FoundAsync waits for a name, listing the labels of the fields of its kind.
    public static Task LabeledAsync(ILocator found, ILocator kind, string noun, string nouns, string label) =>
        WaitAsync(found, $"No {noun} labeled \"{label}\"", () => kind.EvaluateAllAsync<string[]>(Labels), nouns,
            "labeled");

    // Waits a short while for a part that only some settings give a component, then fails with the reason it's missing.
    public static async Task PartAsync(ILocator part, string missing)
    {
        try
        {
            await AttachedAsync(part);
        }
        catch (TimeoutException error)
        {
            throw new InvalidOperationException(missing, error);
        }
    }

    // Waits a short while for a read's component, since a missing one would read as empty. Being in the page is enough:
    // an empty list has no size, which Playwright takes for hidden.
    public static Task InPageAsync(ILocator element) =>
        VersionHint.WaitAsync(element.Page, () => AttachedAsync(element));

    private static Task AttachedAsync(ILocator element) => element.WaitForAsync(new()
    {
        State = WaitForSelectorState.Attached, Timeout = (float)Wait.TotalMilliseconds,
    });

    // The names of these elements, in order, as bUnit's helpers read them.
    public static async Task<IReadOnlyList<string>> NamesAsync(ILocator elements) =>
        await elements.EvaluateAllAsync<string[]>(Names);

    // The elements whose part (or the element itself, when no part is given) has this name, compared as bUnit's
    // helpers compare names. A locator can't filter by a name worked out in the page, so each match is picked by its
    // index.
    public static async Task<IReadOnlyList<ILocator>> NamedAsync(ILocator elements, string name, string? part = null)
    {
        var names = await elements.EvaluateAllAsync<string?[]>(PartNames, part);
        return [.. Enumerable.Range(0, names.Length).Where(at => names[at] == name).Select(elements.Nth)];
    }

    // A pattern for these words with any whitespace between and around them, since a text locator sees the markup's
    // line breaks and indents, and no space beside a part such as a chip, where a name has one. Unlike a name, it
    // counts text hidden from screen readers.
    public static Regex Whole(string text)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape);
        return new($@"^\s*{string.Join(@"\s*", words)}\s*$");
    }

    private static Task WaitAsync(ILocator found, string missing, Func<Task<string[]>> present, string kind,
        string verb) => VersionHint.WaitAsync(found.Page, async () =>
    {
        try
        {
            await AttachedAsync(found);
        }
        catch (TimeoutException error)
        {
            throw new TimeoutException($"{missing} appeared within {Wait.TotalSeconds} seconds."
                + Present(kind, verb, await present()), error);
        }
    });

    private static string Present(string kind, string verb, IEnumerable<string> names)
    {
        const int Most = 12;
        var present = names.Where(name => name != "").Distinct().ToList();
        return present.Count == 0 ? " There are none."
            : $" The {kind} are {verb}: {string.Join(", ", present.Take(Most).Select(name => $"\"{name}\""))}"
                + (present.Count > Most ? $" and {present.Count - Most} more." : ".");
    }
}
