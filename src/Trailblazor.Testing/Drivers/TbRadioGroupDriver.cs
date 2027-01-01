using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>A <c>TbRadioGroup</c>, found by its label. Its options are named by their text.</summary>
public sealed class TbRadioGroupDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbRadioGroupDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The checked option's name, or null when none is checked.</summary>
    public string? Checked => Options().FirstOrDefault(option => option.Input.HasAttribute("checked")).Name;

    /// <summary>The <c>DisabledReason</c> under the option with this name, or null when it shows none. Throws for a
    /// name the group doesn't have.</summary>
    public string? DisabledReason(string option) => Choices.ReasonOf(Option(option).ParentElement!);

    /// <summary>Chooses the option with this name, as clicking it does. A read-only or disabled group or option
    /// throws, and so does a group on a static page.</summary>
    public async Task ChooseAsync(string option)
    {
        var input = Option(option);
        if (_find().GetAttribute("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This group is read-only, so its options can't be chosen.");
        }

        Choices.ThrowIfLocked(input);
        if (!input.HasAttribute("checked"))
        {
            await input.ChangeAsync(new ChangeEventArgs());
        }
    }

    private IElement Option(string name) => Options().Where(option => option.Name == name).ToList() is [var option]
        ? option.Input : throw new InvalidOperationException($"The group has no option named \"{name}\".");

    private IEnumerable<(string Name, IElement Input)> Options() => _find()
        .QuerySelectorAll("[data-part=options] input[type=radio]")
        .Select(input => (Choices.NameOf(input.ParentElement!.QuerySelector(":scope > [data-part=label]")!), input));
}
