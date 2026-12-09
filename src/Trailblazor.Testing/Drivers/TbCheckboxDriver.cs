using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>A <c>TbCheckbox</c> or <c>TbSwitch</c>, found by its label.</summary>
public sealed class TbCheckboxDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbCheckboxDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>Whether it's checked, or on for a switch.</summary>
    public bool IsChecked => _find().HasAttribute("checked");

    /// <summary>Whether a <c>bool?</c> checkbox is mixed, for a null value; on a static page the box itself doesn't
    /// show it.</summary>
    public bool IsIndeterminate => _find().Closest("[data-commits]")?.HasAttribute("data-indeterminate") == true;

    /// <summary>Checks it, as clicking it does, unless it's checked already. A read-only or disabled one throws, and so
    /// does one on a static page, which posts with its form.</summary>
    public async Task CheckAsync() => await SetAsync(true);

    /// <summary>Unchecks it, as clicking it does, unless it's unchecked already, and throws as
    /// <see cref="CheckAsync"/> does.</summary>
    public async Task UncheckAsync() => await SetAsync(false);

    private Task SetAsync(bool on)
    {
        var box = _find();
        Choices.ThrowIfLocked(box);
        return IsChecked == on ? Task.CompletedTask : box.ChangeAsync(new ChangeEventArgs { Value = on });
    }
}
