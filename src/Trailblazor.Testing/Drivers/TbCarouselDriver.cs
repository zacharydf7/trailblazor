using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbCarousel</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbCarouselDriver
{
    private readonly Func<IElement> _find;

    internal TbCarouselDriver(Func<IElement> find) => _find = find;

    /// <summary>The carousel.</summary>
    public IElement Element => _find();

    /// <summary>How many slides there are.</summary>
    public int Count => Slides().Count;

    /// <summary>The index of the slide shown, or of the first one shown when several show side by side, from 0. During
    /// a move between slides, it's the slide arriving.</summary>
    public int ActiveIndex => Slides().FindIndex(slide => !slide.HasAttribute("hidden") && !slide.HasAttribute("inert"));

    /// <summary>Shows the next slide, as pressing Next does. On the last slide, or with several shown the last place,
    /// of a carousel that doesn't loop, Next is disabled, so this throws, as it does on a static page.</summary>
    public Task NextAsync() => PressAsync("next");

    /// <summary>Shows the previous slide, as pressing Previous does. On the first slide or place of a carousel that
    /// doesn't loop, Previous is disabled, so this throws, as it does on a static page.</summary>
    public Task PreviousAsync() => PressAsync("previous");

    /// <summary>Shows the slide at this index, from 0, or with several shown the place, as pressing its button in the
    /// picker does. A carousel without a picker throws, and so does one on a static page.</summary>
    public async Task GoToAsync(int index)
    {
        var picks = Unlocked().QuerySelectorAll(":scope > [data-part=picker] > [data-part=pick]");
        if (picks.Length == 0)
        {
            throw new InvalidOperationException("This carousel has no picker; use NextAsync and PreviousAsync.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, picks.Length);
        await picks[index].ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private async Task PressAsync(string part)
    {
        var button = Unlocked().QuerySelector($":scope > [data-part=controls] > [data-part={part}]")!;
        if (button.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"There's no {part} slide; the carousel doesn't loop.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement Unlocked() => _find() is var carousel && carousel.HasAttribute("data-static")
        ? throw new InvalidOperationException("On a static page the carousel's buttons do nothing; render the page "
            + "interactively to move it.")
        : carousel;

    private List<IElement> Slides() =>
        [.. _find().QuerySelectorAll(":scope > [data-part=slides] > [data-part=slide]")];
}
