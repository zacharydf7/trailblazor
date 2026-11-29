using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

internal static class Lookup
{
    // How long a helper waits for what it finds by name to be in the page, apart from the action's own timeout.
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    // What a screen reader reads, as bUnit's helpers work it out: the elements aria-labelledby names, else an
    // aria-label, else the text outside hidden parts.
    private const string Names = """
        elements => {
            const text = node => [...node.childNodes].map(child => child.nodeType === 3 ? child.data
                : child.nodeType !== 1 || child.getAttribute('aria-hidden') === 'true' || child.hasAttribute('hidden')
                    ? '' : child.getAttribute('aria-label') ? ` ${child.getAttribute('aria-label')} `
                    : child.localName === 'img' ? ` ${child.getAttribute('alt') ?? ''} ` : text(child)).join('');
            const own = element => element.getAttribute('aria-label') ?? (element.getAttribute('aria-hidden') === 'true'
                ? '' : text(element).split(/[ \t\n\f\r]+/).filter(word => word).join(' '));
            return elements.map(element => {
                const labels = (element.getAttribute('aria-labelledby') ?? '').split(/\s+/).filter(id => id)
                    .map(id => element.ownerDocument.getElementById(id)).filter(label => label).map(own)
                    .filter(name => name);
                return labels.length > 0 ? labels.join(' ') : own(element);
            });
        }
        """;

    // Waits a short while for the element with this name, then fails, listing up to a dozen of its kind that are
    // there, so a misspelled name doesn't cost the action's whole timeout.
    public static async Task FoundAsync(ILocator found, ILocator kind, string noun, string name)
    {
        try
        {
            await found.WaitForAsync(new()
            {
                State = WaitForSelectorState.Attached, Timeout = (float)Wait.TotalMilliseconds,
            });
        }
        catch (TimeoutException error)
        {
            var names = await kind.EvaluateAllAsync<string[]>(Names);
            throw new TimeoutException($"No {noun} named \"{name}\" appeared within {Wait.TotalSeconds} seconds."
                + Present($"{noun}s", names), error);
        }
    }

    private static string Present(string kind, IEnumerable<string> names)
    {
        const int Most = 12;
        var present = names.Where(name => name != "").Distinct().ToList();
        return present.Count == 0 ? $" There are no {kind}."
            : $" The {kind} are named: {string.Join(", ", present.Take(Most).Select(name => $"\"{name}\""))}"
                + (present.Count > Most ? $" and {present.Count - Most} more." : ".");
    }
}
