using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Internal.Events;

namespace Trailblazor.Testing;

/// <summary>A <c>TbTagInput</c>, found by its label.</summary>
public sealed class TbTagInputDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbTagInputDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The tags the field shows, in order.</summary>
    public IReadOnlyList<string> Tags => [.. TagElements().Select(TextOf)];

    /// <summary>Adds this text as a tag, through the same event the field's script raises on Enter, so a duplicate,
    /// a tag past the limit or one the field's check refuses shows its message, as in a browser. A disabled or
    /// read-only field throws, since the user can't type in it.</summary>
    public async Task AddAsync(string text)
    {
        var input = _find();
        if (Locks.IsLocked(input))
        {
            throw new InvalidOperationException("This tag input is disabled or read-only, so tags can't be added.");
        }

        await input.TriggerEventAsync("ontbtagadd", new TagAddEventArgs { Text = text });
    }

    /// <summary>Removes this tag with its remove button, as a click does. A tag the field doesn't show, or one it
    /// shows without a remove button because the field is disabled or read-only, throws.</summary>
    public async Task RemoveAsync(string tag)
    {
        var button = TagElements().FirstOrDefault(element => TextOf(element) == tag)
                ?.QuerySelector("[data-part=remove]")
            ?? throw new InvalidOperationException($"The tag input has no tag \"{tag}\" that can be removed.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Removes every tag with the field's clear button, as a user does. A field that isn't <c>Clearable</c>, has
    /// no tags, or is read-only or disabled has no clear button, so this throws.</summary>
    public async Task ClearAsync()
    {
        var clear = _find().Closest(".tb-field")?.QuerySelector("[data-part=clear]") ?? throw new
            InvalidOperationException("The tag input has no clear button; make it Clearable, add a tag first, and leave "
                + "it editable.");
        await clear.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>The suggestions in the field's list, in order, from what was typed last.</summary>
    public IReadOnlyList<string> Suggestions => [.. Options().Select(Choices.NameOf)];

    /// <summary>Types the text, as a user does, and waits for the suggestions for it: the field's <c>Items</c> that
    /// contain it, or its <c>Search</c>'s results. Choose one next with <see cref="ChooseAsync"/>. A field with no
    /// <c>Items</c> or <c>Search</c>, a statically rendered one, and a disabled or read-only one throw.</summary>
    public async Task SearchAsync(string text)
    {
        var input = _find();
        Typing.ThrowIfLocked(input, "a search");
        if (input.GetAttribute("aria-controls") is null)
        {
            throw new InvalidOperationException("This tag input suggests nothing: give it Items or a Search, and "
                + "render it on an interactive page.");
        }

        await input.InputAsync(new ChangeEventArgs { Value = text });
    }

    /// <summary>Chooses the suggestion with this name, as a click does, which adds it as a tag, or shows the field's
    /// message if it refuses it. Type first with <see cref="SearchAsync"/>. It throws when no suggestion has this name.
    /// </summary>
    public async Task ChooseAsync(string suggestion) =>
        await Choices.Named(Options().ToList(), suggestion).ClickAsync(new MouseEventArgs { Detail = 1 });

    private static string TextOf(IElement tag) => Choices.NameOf(tag.QuerySelector(".tb-chip__label")!);

    private IEnumerable<IElement> TagElements() =>
        _find().Closest("[data-part=control]")?.QuerySelectorAll("[data-part=tag]") ?? Enumerable.Empty<IElement>();

    // The list sits in the box beside the input it belongs to.
    private IEnumerable<IElement> Options() => _find().GetAttribute("aria-controls") is { } list
        ? _find().Closest("[data-part=control]")?.QuerySelectorAll($"[id='{list}'] [role=option][data-part=option]")
            ?? Enumerable.Empty<IElement>()
        : [];
}
