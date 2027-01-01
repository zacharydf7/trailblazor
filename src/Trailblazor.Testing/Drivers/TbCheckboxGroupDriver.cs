using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>A <c>TbCheckboxGroup</c>, found by its label. Its options are named by their text.</summary>
public sealed class TbCheckboxGroupDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbCheckboxGroupDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The checked options' names, in order.</summary>
    public IReadOnlyList<string> Checked => [.. Options().Where(option => option.Input.HasAttribute("checked"))
        .Select(option => option.Name)];

    /// <summary>The <c>DisabledReason</c> under the option with this name, or null when it shows none. Throws for a
    /// name the group doesn't have.</summary>
    public string? DisabledReason(string option) => Choices.ReasonOf(Option(option).ParentElement!);

    /// <summary>Checks the options with these names, as clicking them does, leaving the others as they are. A
    /// disabled group or option throws, and so does a group on a static page.</summary>
    public async Task CheckAsync(params string[] options) => await SetAsync(options, on: true);

    /// <summary>Unchecks the options with these names, leaving the others as they are, and throws as
    /// <see cref="CheckAsync"/> does.</summary>
    public async Task UncheckAsync(params string[] options) => await SetAsync(options, on: false);

    private async Task SetAsync(string[] names, bool on)
    {
        ArgumentOutOfRangeException.ThrowIfZero(names.Length, nameof(names));
        foreach (var name in names)
        {
            var input = Option(name);
            Choices.ThrowIfLocked(input);
            if (input.HasAttribute("checked") != on)
            {
                await input.ChangeAsync(new ChangeEventArgs { Value = on });
            }
        }
    }

    private IElement Option(string name) => Options().Where(option => option.Name == name).ToList() is [var option]
        ? option.Input : throw new InvalidOperationException($"The group has no option named \"{name}\".");

    private IEnumerable<(string Name, IElement Input)> Options() => _find()
        .QuerySelectorAll("[data-part=options] input[data-part=input]")
        .Select(input => (Choices.NameOf(input.ParentElement!.QuerySelector(":scope > [data-part=label]")!), input));
}
