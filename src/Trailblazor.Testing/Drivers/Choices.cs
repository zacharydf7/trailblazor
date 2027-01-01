using System.Diagnostics.CodeAnalysis;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

// What the choice helpers share: picking options, reading names and refusing locked inputs, by the same rules as
// the Playwright helpers.
internal static class Choices
{
    // Clicks each named option whose state differs: one not yet chosen to choose it, or a chosen one to unchoose it.
    // A field whose list opens first, as a select's does, is opened before each option, so the app hears it open. A
    // disabled option throws, since its click would change nothing.
    internal static async Task SetChosenAsync(Func<(IEnumerable<IElement> Options, bool Multiple)> find,
        string[] texts, bool choose, Func<Task>? open = null)
    {
        ArgumentOutOfRangeException.ThrowIfZero(texts.Length, nameof(texts));
        if (choose && texts.Length > 1 && !find().Multiple)
        {
            throw new ArgumentException("A field that takes one option can't choose several.", nameof(texts));
        }

        if (!choose && !find().Multiple)
        {
            throw new InvalidOperationException("A field that takes one option can't unchoose it by clicking.");
        }

        foreach (var text in texts)
        {
            if (open is not null)
            {
                await open();
            }

            var option = Named(find().Options.ToList(), text);
            if (option.GetAttribute("aria-selected") == "true" != choose)
            {
                if (IsDisabled(option))
                {
                    throw new InvalidOperationException($"The option \"{text}\" is disabled.");
                }

                // A click from a pointer has a count, which the option reports as pointer input.
                await option.ClickAsync(new MouseEventArgs { Detail = 1 });
            }
        }
    }

    // An interactive field or option is turned off the ARIA way, and a static one natively.
    internal static bool IsDisabled(IElement element) =>
        element.GetAttribute("aria-disabled") == "true" || element.HasAttribute("disabled");

    internal static OptionInfo Describe(IEnumerable<IElement> options, string text)
    {
        var option = Named(options.ToList(), text);
        return new(text, IsDisabled(option), IsChosen(option))
        {
            Group = GroupOf(option),
            DisabledReason = ReasonOf(option),
        };
    }

    // Why an option is off, or null when it's on or gives no reason.
    internal static string? ReasonOf(IElement option) =>
        option.Children.FirstOrDefault(part => part.Matches("[data-part=reason]"))?.TextContent;

    // A native option's group is its optgroup, and an interactive one's is the group around it inside its list.
    private static string? GroupOf(IElement option) => option.Closest("optgroup")?.GetAttribute("label")
        ?? (option.Closest("[role=group], [role=listbox]") is { } group && group.GetAttribute("role") == "group"
            ? NameOf(group) : null);

    // A tree select's item is chosen when selected, or in a multi tree select when checked.
    internal static bool IsChosen(IElement option) => option.GetAttribute("aria-selected") == "true"
        || option.HasAttribute("selected") || option.GetAttribute("aria-checked") == "true";

    // The one option with this name or, failing that, the one a template draws for an item with this text. Otherwise an
    // error that lists the names there are.
    internal static IElement Named(List<IElement> options, string text) => Named(options, text, NameOf);

    internal static IElement Named(List<IElement> options, string text, Func<IElement, string> nameOf)
    {
        var named = options.Where(option => nameOf(option) == text).ToList();
        var found = named.Count > 0 ? named
            : options.Where(option => option.GetAttribute("data-part") == "option"
                && option.GetAttribute("data-text") == text).ToList();
        return found switch
        {
            [var only] => only,
            [] => throw new InvalidOperationException(options.Count == 0
                ? $"No option reads \"{text}\": there are none."
                : $"No option reads \"{text}\". The options read: {Retry.Quoted(options.Select(nameOf))}."),
            _ when named.Count > 0 => throw new InvalidOperationException(
                $"{found.Count} options read \"{text}\"; give each option a name of its own."),
            _ => throw new InvalidOperationException(
                $"{found.Count} options have the text \"{text}\"; give the whole name of one: "
                + $"{Retry.Quoted(found.Select(nameOf))}."),
        };
    }

    // What a screen reader reads, as the Playwright helpers find it: the elements aria-labelledby names, else an
    // aria-label, else the text outside hidden parts.
    internal static string NameOf(IElement element) =>
        Labels(element) is { Count: > 0 } labels ? string.Join(' ', labels) : OwnName(element);

    // The names of the elements an aria-labelledby lists that are there, in its order. A control's name joins
    // them; a field is found by any one of them, as Playwright's GetByLabel finds it.
    internal static List<string> Labels(IElement element)
    {
        if (element.GetAttribute("aria-labelledby") is not { } ids)
        {
            return [];
        }

        // bUnit's markup isn't a document that knows its ids, so the named elements are looked for from its root,
        // and by comparing ids, since an id needn't be safe to put in a selector.
        var withIds = (element.GetRoot() as IParentNode)?.QuerySelectorAll("[id]").ToList() ?? [];
        return ids.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(id => withIds.FirstOrDefault(named => named.Id == id)).OfType<IElement>().Select(OwnName)
            .Where(name => name != "").ToList();
    }

    private static string OwnName(IElement element) => AriaLabel(element)
        ?? (element.GetAttribute("aria-hidden") == "true" ? "" : ContentNameOf(element));

    // An element's aria-label as a browser reads it into a name, with each run of spaces, tabs and line breaks as
    // one space, so a label written from a multi-line string matches the name a test gives.
    internal static string? AriaLabel(IElement? element) => Collapse(element?.GetAttribute("aria-label"));

    [return: NotNullIfNotNull(nameof(text))]
    internal static string? Collapse(string? text) => text is null ? null
        : string.Join(' ', text.Split([' ', '\t', '\n', '\f', '\r'], StringSplitOptions.RemoveEmptyEntries));

    // The name an element's content gives it, even when the element itself is aria-hidden, as a label's is when it
    // names its field through its for attribute. A browser reads each run of spaces, tabs and line breaks as one space,
    // so a template's line breaks and indentation aren't part of the name. A non-breaking space isn't such a run, so
    // it stays.
    internal static string ContentNameOf(IElement element) => Collapse(string.Concat(ContentName(element)).Trim());

    // The text a name takes from what an element holds, in order, as a browser takes it: an element inside that has
    // an aria-label, such as an avatar, counts with that label, an image with its alternative text, and what is
    // aria-hidden or hidden doesn't count. What the browser lays out as a box of its own, such as a chip, has a
    // space on each side.
    private static IEnumerable<string> ContentName(INode node)
    {
        foreach (var child in node.ChildNodes)
        {
            if (child is IText text)
            {
                yield return text.Data;
            }
            else if (child is not IElement inner || inner.GetAttribute("aria-hidden") == "true"
                || inner.HasAttribute("hidden"))
            {
                continue;
            }
            else if (inner.GetAttribute("aria-label") is { Length: > 0 } label)
            {
                yield return $" {label} ";
            }
            else if (inner.LocalName == "img")
            {
                yield return $" {inner.GetAttribute("alt")} ";
            }
            else if (PartLayout.IsBox(inner))
            {
                yield return $" {string.Concat(ContentName(inner))} ";
            }
            else
            {
                foreach (var part in ContentName(inner))
                {
                    yield return part;
                }
            }
        }
    }

    // What a failed lookup adds to its message: the names that are there, up to a dozen, so the test's author
    // needn't print the markup to see them.
    internal static string Present(string kind, string verb, IEnumerable<string> names)
    {
        const int Most = 12;
        var present = names.Where(name => name != "").Distinct().ToList();
        return present.Count == 0 ? ""
            : $" The {kind} are {verb}: {string.Join(", ", present.Take(Most).Select(name => $"\"{name}\""))}"
                + (present.Count > Most ? $" and {present.Count - Most} more." : ".");
    }

    // An input a user can't change, or one on a static page, which posts with its form.
    internal static void ThrowIfLocked(IElement input)
    {
        if (Locks.IsLocked(input))
        {
            throw new InvalidOperationException("This input is read-only or disabled, so a user can't change it.");
        }

        if (input.Closest("[data-static]") is not null)
        {
            throw new InvalidOperationException("On a static page this input posts with its form; render it on an "
                + "interactive page to change it.");
        }
    }

    internal static void ThrowIfStaticOrDisabled(IElement control)
    {
        if (control.TagName == "SELECT")
        {
            throw new InvalidOperationException("This field renders as a native select on a static page, which posts "
                + "with its form; render it on an interactive page to choose options.");
        }

        if (control.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException("This field is disabled, so its options can't be chosen.");
        }
    }
}
