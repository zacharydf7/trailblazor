using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>A <c>TbListBox</c> or <c>TbMultiListBox</c>, found by its label.</summary>
public sealed class TbListBoxDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbListBoxDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The options' names, in order, leaving out the message an empty list shows. An option with content of
    /// its own is named by its <c>Text</c>. With <c>Virtualize</c>, only the options bUnit draws, about the first
    /// hundred.</summary>
    public IReadOnlyList<string> Options => OptionElements(_find()).Select(Choices.NameOf).ToList();

    /// <summary>The option with this name, whether it's disabled and chosen, and the group it's in. Throws if no option
    /// or more than one option has this name.</summary>
    public OptionInfo Option(string name) => Choices.Describe(OptionElements(_find()), name);

    /// <summary>The names of the selected options, in order. With <c>Virtualize</c>, only those among the options bUnit
    /// draws, about the first hundred.</summary>
    public IReadOnlyList<string> Selected => _find()
        .QuerySelectorAll("[role=option][aria-selected=true], option[selected]")
        .Select(Choices.NameOf).ToList();

    /// <summary>Chooses the options with these names, as clicking them does: the one option of a list box, or each one
    /// not yet chosen in a multiple list box, keeping what is already chosen. On a static page, or when the list box or
    /// the option is disabled, this throws, as for a select.</summary>
    public async Task ChooseAsync(params string[] options) =>
        await Choices.SetChosenAsync(Choosable, options, choose: true);

    /// <summary>Unchooses the options with these names in a multiple list box, as clicking them again does, leaving
    /// the others chosen. A list box that takes one option throws, since a click can't unchoose its option, and so
    /// does a static or disabled one, or a disabled option, as for <see cref="ChooseAsync"/>.</summary>
    public async Task UnchooseAsync(params string[] options) =>
        await Choices.SetChosenAsync(Choosable, options, choose: false);

    /// <summary>Unchooses every chosen option in a multiple list box.</summary>
    public async Task ClearAsync()
    {
        if (Selected.Count > 0)
        {
            await UnchooseAsync([.. Selected]);
        }
    }

    private (IEnumerable<IElement> Options, bool Multiple) Choosable()
    {
        var list = _find();
        Choices.ThrowIfStaticOrDisabled(list);
        return (OptionElements(list), list.GetAttribute("aria-multiselectable") == "true");
    }

    private static IEnumerable<IElement> OptionElements(IElement list) =>
        list.QuerySelectorAll("[role=option], option:not([data-part=status])");
}
