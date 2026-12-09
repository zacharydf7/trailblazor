using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbStepper</c>, found by its name.</summary>
public sealed class TbStepperDriver
{
    private readonly Func<IElement> _find;

    internal TbStepperDriver(Func<IElement> find) => _find = find;

    /// <summary>The stepper's list.</summary>
    public IElement Element => _find();

    /// <summary>The steps' titles, in order.</summary>
    public IReadOnlyList<string> Steps => [.. StepElements().Select(TitleOf)];

    /// <summary>The title of the current step, or null when no step is current.</summary>
    public string? Current => StepElements().FirstOrDefault(step =>
        step.QuerySelector(":scope > [aria-current=step]") is not null) is { } current ? TitleOf(current) : null;

    /// <summary>Goes to the step with this title, as clicking its header does. A step a user can't go to throws: one
    /// that's disabled, any step of a <c>ReadOnly</c> stepper, or, in a <c>Linear</c> stepper, one ahead that isn't
    /// finished; so does a step the stepper's <c>CanChange</c> refuses.</summary>
    public async Task GoToAsync(string title)
    {
        var steps = StepElements().Where(step => TitleOf(step) == title).ToList();
        var step = steps.Count == 1 ? steps[0] : throw new InvalidOperationException(steps.Count == 0
            ? $"The stepper has no step titled \"{title}\"." : $"{steps.Count} steps are titled \"{title}\".");
        if (_find().HasAttribute("data-readonly"))
        {
            throw new InvalidOperationException($"The step \"{title}\" can't be chosen: the stepper is read-only.");
        }

        var button = step.QuerySelector(":scope > [data-part=step-button]") ?? throw new InvalidOperationException(
            $"The step \"{title}\" can't be chosen: it's disabled, or ahead of the current step in a linear stepper.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        if (Current != title)
        {
            throw new InvalidOperationException(
                $"The step \"{title}\" wasn't chosen: the stepper's CanChange refused it.");
        }
    }

    /// <summary>Presses the stepper's Next button, as a user does. It checks the step's form and asks
    /// <c>CanChange</c> first, so read <see cref="Current"/> to see whether the stepper moved on. Throws when there's
    /// no Next button: the stepper has no <c>ShowNavigation</c> or is <c>ReadOnly</c>, or it's on the last step.
    /// </summary>
    public Task NextAsync() => PressAsync("next", "Next");

    /// <summary>Presses the stepper's Back button, as a user does. It asks <c>CanChange</c> first, so read
    /// <see cref="Current"/> to see whether the stepper moved back. Throws when there's no Back button: the stepper has
    /// no <c>ShowNavigation</c> or is <c>ReadOnly</c>, or it's on the first step.</summary>
    public Task BackAsync() => PressAsync("back", "Back");

    /// <summary>Presses the stepper's Finish button on its last step, as a user does. It checks the step's form and
    /// asks <c>CanChange</c> first, then raises <c>OnFinish</c>. Throws when there's no Finish button: the stepper has
    /// no <c>ShowNavigation</c> or is <c>ReadOnly</c>, or it isn't on the last step.</summary>
    public Task FinishAsync() => PressAsync("finish", "Finish");

    private async Task PressAsync(string part, string name)
    {
        var button = Navigation()?.QuerySelector($":scope > [data-part={part}]") ?? throw new InvalidOperationException(
            $"The stepper shows no {name} button.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // A vertical stepper's buttons are in the current step's content; a horizontal one's follow the list.
    private IElement? Navigation()
    {
        var stepper = _find();
        var inStep = stepper.QuerySelector(":scope > [data-part=step] > [data-part=content] > [data-part=navigation]");
        if (inStep is not null)
        {
            return inStep;
        }

        for (var next = stepper.NextElementSibling; next is not null; next = next.NextElementSibling)
        {
            switch (next.GetAttribute("data-part"))
            {
                case "navigation":
                    return next;
                case "content":
                    continue;
                default:
                    return null;
            }
        }

        return null;
    }

    private IEnumerable<IElement> StepElements() => _find().Children.Where(child =>
        child.GetAttribute("data-part") == "step");

    private static string TitleOf(IElement step) => Choices.NameOf(step.QuerySelector("[data-part=title]")!);
}
