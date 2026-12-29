using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbAutocomplete</c>, found by its label.</summary>
public sealed class TbAutocompleteDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbAutocompleteDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll,
        ScriptCalls scripts) : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The text the field shows.</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>The names of the suggestions in the field's list, in order, from its last search; they stay after a
    /// choice closes the list.</summary>
    public IReadOnlyList<string> Suggestions => [.. Options().Select(Choices.NameOf)];

    /// <summary>The suggestion with this name, whether it's disabled and chosen, and the group it's in. Throws if no
    /// suggestion or more than one has this name. A suggestion drawn by an <c>ItemTemplate</c> or <c>Columns</c> can also
    /// be found by its <c>ItemText</c>.</summary>
    public OptionInfo Suggestion(string name) => Choices.Describe(Options(), name);

    /// <summary>Types the text, as a user does, and waits for the suggestions, without choosing one. It doesn't wait
    /// for <c>OnTextChanged</c>, which may wait on the app's clock. It throws as <see cref="ChooseAsync"/> does.
    /// </summary>
    public async Task TypeAsync(string text) => await TypeAndSearchAsync(text);

    /// <summary>Types the text, as a user does, waits for the suggestions, and chooses the option with this name, which
    /// in a <c>FreeText</c> field can be the one that takes the typed text, such as "Use “Bear Creek”". A suggestion
    /// drawn by an <c>ItemTemplate</c> or <c>Columns</c> can also be found by its <c>ItemText</c>. On a static page the field
    /// is a plain input that posts with its form, so this throws, as it does for a disabled or read-only field, or a
    /// disabled suggestion.</summary>
    public async Task ChooseAsync(string text, string option)
    {
        var typing = await TypeAndSearchAsync(text);
        var choice = Choices.Named(Options("[data-part=option], [data-part=use]").ToList(), option);
        if (choice.GetAttribute("aria-disabled") == "true")
        {
            await typing;
            throw new InvalidOperationException($"The suggestion \"{option}\" is disabled.");
        }

        // Click even when the field already holds this option, since the click puts its text back over what was typed.
        await choice.ClickAsync(new MouseEventArgs { Detail = 1 });
        await typing;
    }

    /// <summary>Types the text, as a user does, waits for the suggestions, and leaves the field without choosing one,
    /// which commits the text: a suggestion it matches is taken; failing that, a <c>FreeText</c> field takes the text
    /// itself, and any other field puts back its value's text. It throws as <see cref="ChooseAsync"/> does.</summary>
    public async Task EnterAsync(string text)
    {
        var typing = await TypeAndSearchAsync(text);
        // OnTextChanged may still wait on the app's clock; committing ends that wait, so await the typing after it.
        await _find().ChangeAsync(new ChangeEventArgs { Value = text });
        await LeaveAsync();
        await typing;
    }

    /// <summary>Clears the field with its clear button, as a user does. A field that isn't <c>Clearable</c>, shows no
    /// text, or is read-only or disabled has no clear button, so this throws, as it does on a static page.</summary>
    public async Task ClearAsync()
    {
        if (_find().HasAttribute("data-static"))
        {
            throw new InvalidOperationException("An autocomplete on a static page is a plain input that posts with its "
                + "form; render it on an interactive page to clear it.");
        }

        var clear = _find().Closest(".tb-field")?.QuerySelector("[data-part=clear]") ?? throw new
            InvalidOperationException("The field has no clear button; make it Clearable, give it some text, and leave "
                + "it editable.");
        await clear.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // Returns the typing, which may finish only after the search, since OnTextChanged may wait on the app's clock.
    private async Task<Task> TypeAndSearchAsync(string text)
    {
        var input = _find();
        Typing.ThrowIfLocked(input, "a search");
        if (input.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("An autocomplete on a static page is a plain input that posts with its "
                + "form; render it on an interactive page to type into it.");
        }

        var typing = input.InputAsync(new ChangeEventArgs { Value = text });
        await _scripts.WaitForAsync(() => typing.IsCompleted || (_find().GetAttribute("value") == text
            && _findAll($"[id='{_find().GetAttribute("aria-controls")}'][aria-busy]").Count == 0));
        return typing;
    }

    // The option that takes a FreeText field's typed text isn't a suggestion, but it can be chosen.
    private IEnumerable<IElement> Options(string parts = "[data-part=option]") =>
        _findAll($"[id='{_find().GetAttribute("aria-controls")}'] [role=option]:is({parts})");
}
