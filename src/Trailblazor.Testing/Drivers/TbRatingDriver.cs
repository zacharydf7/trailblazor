using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbRating</c>, found by its label.</summary>
public sealed class TbRatingDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbRatingDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>How many stars are chosen, or 0 when none are.</summary>
    public int Value => Stars().FirstOrDefault(star => star.HasAttribute("checked")) is { } chosen
        ? int.Parse(chosen.GetAttribute("value")!, CultureInfo.InvariantCulture) : 0;

    /// <summary>How many stars there are.</summary>
    public int Max => Stars().Count;

    /// <summary>Chooses this many stars, as clicking the last of them does, unless they're chosen already. A
    /// read-only or disabled rating throws, and so does one on a static page.</summary>
    public async Task RateAsync(int stars)
    {
        var all = Stars();
        ArgumentOutOfRangeException.ThrowIfLessThan(stars, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stars, all.Count);
        ThrowIfReadOnly();
        Choices.ThrowIfLocked(all[stars - 1]);
        if (!all[stars - 1].HasAttribute("checked"))
        {
            await all[stars - 1].ChangeAsync(new ChangeEventArgs());
        }
    }

    /// <summary>Takes the rating back to no stars, as clicking the chosen star does, unless none are chosen. A
    /// rating that isn't <c>Clearable</c> throws, and so does a read-only or disabled one, or one on a static page.
    /// </summary>
    public async Task ClearAsync()
    {
        if (!_find().HasAttribute("data-clearable"))
        {
            throw new InvalidOperationException("This rating isn't Clearable, so its stars can't be taken back.");
        }

        ThrowIfReadOnly();
        // Past the read-only check, a star is locked only by a disabled fieldset or a static page.
        Choices.ThrowIfLocked(Stars()[0]);
        if (Stars().FirstOrDefault(star => star.HasAttribute("checked")) is { } chosen)
        {
            await chosen.ClickAsync(new MouseEventArgs());
        }
    }

    private void ThrowIfReadOnly()
    {
        if (_find().GetAttribute("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This rating is read-only, so its stars can't be changed.");
        }
    }

    private List<IElement> Stars() => [.. _find().QuerySelectorAll("[data-part=stars] input[type=radio]")];
}
