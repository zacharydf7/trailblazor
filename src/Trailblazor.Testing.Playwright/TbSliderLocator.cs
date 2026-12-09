using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbSlider</c>, found by its label or a locator.</summary>
public sealed class TbSliderLocator(ILocator scope, ILocator input) : TbFieldLocator
{
    private protected override ILocator Control => Input;

    /// <summary>The slider's range input.</summary>
    public ILocator Input => input.And(scope.Locator(".tb-slider input[type=range][data-part=input]"));

    /// <summary>Moves the slider to this value and waits until the field has taken it and the app's
    /// <c>ValueChanged</c> and <c>OnValueCommitted</c> have run. A value between steps lands on the nearest step, as it
    /// would for the user. A statically rendered slider just moves.</summary>
    public Task SetAsync(decimal value) => OnceFoundAsync(() => SliderThumb.MoveAsync(Input, value));

    /// <summary>The value the field holds.</summary>
    public Task<decimal> ValueAsync() => OnceFoundAsync(() => SliderThumb.ValueAsync(Input));
}

/// <summary>A <c>TbRangeSlider</c>, found by its label or a locator.</summary>
public sealed class TbRangeSliderLocator(ILocator scope, ILocator root) : TbFieldLocator
{
    private protected override ILocator Control => Field;

    private ILocator Field => root.And(scope.Locator(Root));

    // A multi slider also has tb-slider--range, so its own class leaves it out here.
    internal const string Root = ".tb-slider--range:not(.tb-slider--multi)";

    // Found from its label upward, since a Has filter on the scope would look for the scope inside each match.
    internal static ILocator Named(ILocator scope, string label) => scope.Locator($"{Root} label")
        .Filter(new() { HasTextRegex = FieldLabel.Matching(label) })
        .Locator("xpath=ancestor::*[contains(concat(' ', normalize-space(@class), ' '), ' tb-slider--range ')][1]");

    /// <summary>The thumb for the start of the range.</summary>
    public ILocator Start => Field.Locator("[data-part=start-thumb]");

    /// <summary>The thumb for the end of the range.</summary>
    public ILocator End => Field.Locator("[data-part=end-thumb]");

    /// <summary>Moves both thumbs and waits until the field has taken the range and the app's <c>ValueChanged</c> and
    /// <c>OnValueCommitted</c> have run for each. The thumbs can't pass each other, so the end moves first when the new
    /// start lands past the old end.</summary>
    public async Task SetAsync(decimal start, decimal end)
    {
        if (start > end)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, $"The start can't be after the end, {end}.");
        }

        await FoundAsync();
        if (await SliderThumb.SnapAsync(Start, start) > await SliderThumb.ValueAsync(End))
        {
            await SliderThumb.MoveAsync(End, end);
            await SliderThumb.MoveAsync(Start, start);
            return;
        }

        await SliderThumb.MoveAsync(Start, start);
        await SliderThumb.MoveAsync(End, end);
    }

    /// <summary>The start and end the field holds.</summary>
    public async Task<(decimal Start, decimal End)> RangeAsync()
    {
        await FoundAsync();
        return (await SliderThumb.ValueAsync(Start), await SliderThumb.ValueAsync(End));
    }
}

/// <summary>A <c>TbMultiSlider</c>, found by its label or a locator.</summary>
public sealed class TbMultiSliderLocator(ILocator scope, ILocator root) : TbFieldLocator
{
    private protected override ILocator Control => Field;

    private ILocator Field => root.And(scope.Locator(".tb-slider--multi"));

    // Found from its label upward, since a Has filter on the scope would look for the scope inside each match.
    internal static ILocator Named(ILocator scope, string label) => scope.Locator(".tb-slider--multi label")
        .Filter(new() { HasTextRegex = FieldLabel.Matching(label) })
        .Locator("xpath=ancestor::*[contains(concat(' ', normalize-space(@class), ' '), ' tb-slider--multi ')][1]");

    /// <summary>The slider's thumbs, one for each value, in the list's order.</summary>
    public ILocator Thumbs => Field.Locator("input[type=range][data-part=thumb]");

    /// <summary>Moves the thumb at <paramref name="index"/>, counting from 0, and waits until the field has taken the
    /// value and the app's <c>ValueChanged</c> and <c>OnValueCommitted</c> have run. Without <c>AllowCrossing</c> the
    /// thumb stops at the ones beside it.</summary>
    public async Task MoveAsync(int index, decimal value)
    {
        await FoundAsync();
        var count = await Thumbs.CountAsync();
        if (index < 0 || index >= count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index,
                $"The index must be below the slider's thumb count, {count}.");
        }

        await SliderThumb.MoveAsync(Thumbs.Nth(index), value);
    }

    /// <summary>The values the field holds, one for each thumb, in the list's order.</summary>
    public async Task<IReadOnlyList<decimal>> ValuesAsync()
    {
        await FoundAsync();
        var values = new List<decimal>();
        for (var index = 0; index < await Thumbs.CountAsync(); index++)
        {
            values.Add(await SliderThumb.ValueAsync(Thumbs.Nth(index)));
        }

        return values;
    }
}

internal static class SliderThumb
{
    // Playwright's fill refuses a value the browser snaps to a step, so this sets it and fires input and change itself.
    private const string Move = "(input, value) => { input.value = value; "
        + "input.dispatchEvent(new Event('input', { bubbles: true })); "
        + "input.dispatchEvent(new Event('change', { bubbles: true })); }";

    public static async Task MoveAsync(ILocator thumb, decimal value)
    {
        // The script skips fill's checks, so these make sure a slider the user couldn't move isn't moved either.
        await Assertions.Expect(thumb).ToBeVisibleAsync();
        await Assertions.Expect(thumb).ToBeEnabledAsync();
        await Assertions.Expect(thumb).Not.ToHaveAttributeAsync("aria-readonly", "true");
        // A browser may keep "35.00" as written while the field writes back "35", so the wait below would never pass.
        var text = value.ToString("0.############################", CultureInfo.InvariantCulture);
        if (await thumb.GetAttributeAsync("data-static") is not null)
        {
            await thumb.EvaluateAsync(Move, text);
            return;
        }

        // A prerendered slider is replaced once the page is interactive, and would lose the move.
        await Assertions.Expect(thumb).ToHaveAttributeAsync("data-ready", "");
        // The move's input and change events each count once the app's handler for it has run.
        await Commit.WaitAsync(thumb, async () =>
        {
            await thumb.EvaluateAsync(Move, text);
            return true;
        }, handlers: 2);
        // The browser snaps the value to a step, and the field writes back what it took.
        await Assertions.Expect(thumb).ToHaveAttributeAsync("data-value", await thumb.InputValueAsync());
    }

    // A browser puts a range input's value on the step nearest it, counted from the minimum, within the range.
    public static async Task<decimal> SnapAsync(ILocator thumb, decimal value)
    {
        var (min, max, step) = (await NumberAsync(thumb, "min"), await NumberAsync(thumb, "max"),
            await NumberAsync(thumb, "step"));
        var steps = Math.Floor((Math.Clamp(value, min, max) - min) / step + 0.5m);
        return min + Math.Min(steps, Math.Floor((max - min) / step)) * step;
    }

    private static async Task<decimal> NumberAsync(ILocator thumb, string name) =>
        decimal.Parse(await thumb.GetAttributeAsync(name) ?? "", CultureInfo.InvariantCulture);

    // A static slider has no round trip to write data-value back, so the input holds what the form will post.
    public static async Task<decimal> ValueAsync(ILocator thumb) => decimal.Parse(
        await thumb.GetAttributeAsync("data-static") is null ? await thumb.GetAttributeAsync("data-value") ?? ""
            : await thumb.InputValueAsync(), CultureInfo.InvariantCulture);
}
