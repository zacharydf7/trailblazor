using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbStepper</c>, found by its name.</summary>
public sealed class TbStepperLocator(ILocator scope, string? name)
{
    /// <summary>The stepper's list.</summary>
    public ILocator Element => Scope.ByRole(scope, AriaRole.List, name).And(scope.Locator("ol[data-part=stepper]"));

    private ILocator Steps => Element.Locator(":scope > [data-part=step]");

    // A vertical stepper's current step also holds its content, which can have titles of its own.
    private ILocator Titles => Element.Locator(":scope > [data-part=step] > [data-part=step-button] [data-part=title], "
        + ":scope > [data-part=step] > [data-part=step-header] [data-part=title]");

    /// <summary>The steps' titles, in order.</summary>
    public async Task<IReadOnlyList<string>> StepsAsync()
    {
        await Element.WaitForAsync();
        return [.. (await Titles.AllTextContentsAsync()).Select(text => text.Trim())];
    }

    /// <summary>The title of the current step, or null when no step is current.</summary>
    public async Task<string?> CurrentAsync()
    {
        await Element.WaitForAsync();
        var current = Element.Locator(":scope > [data-part=step] > [aria-current=step] [data-part=title]");
        return await current.CountAsync() == 0 ? null : (await current.TextContentAsync())?.Trim();
    }

    /// <summary>Waits until the page is interactive, goes to the step with this title as clicking its header does,
    /// and waits until it's current and the app's <c>ActiveKeyChanged</c> has run. Going to the step that's already
    /// current does nothing. When the stepper's <c>CanChange</c> opens a dialog to ask, this returns once the dialog
    /// opens, so the test can answer it. A step a user can't go to throws: one that's disabled, any step of a
    /// <c>ReadOnly</c> stepper, or, in a <c>Linear</c> stepper, one ahead that isn't finished; so does a step
    /// <c>CanChange</c> refuses.</summary>
    public async Task GoToAsync(string title)
    {
        var titles = await StepsAsync();
        var matches = Enumerable.Range(0, titles.Count).Where(at => titles[at] == title).ToList();
        if (matches.Count != 1)
        {
            throw new InvalidOperationException(matches.Count == 0
                ? $"The stepper has no step titled \"{title}\"." : $"{matches.Count} steps are titled \"{title}\".");
        }

        if (await Element.GetAttributeAsync("data-readonly") is not null)
        {
            throw new InvalidOperationException($"The step \"{title}\" can't be chosen: the stepper is read-only.");
        }

        var button = Steps.Nth(matches[0]).Locator(":scope > [data-part=step-button]");
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The step \"{title}\" can't be chosen: it's disabled, or ahead of "
                + "the current step in a linear stepper.");
        }

        await Assertions.Expect(Element).ToHaveAttributeAsync("data-ready", "");
        // Clicking the current step changes nothing, so the app has nothing to answer.
        await Commit.CountedAsync(Element, "data-commits", async () =>
        {
            if (await button.GetAttributeAsync("aria-current") == "step")
            {
                return false;
            }

            await button.ClickAsync();
            return true;
        });
        // The click's commit comes with the render that moves the stepper, unless a dialog the click opened is asking.
        if (await button.GetAttributeAsync("aria-current") == "step"
            || await Element.Page.Locator("dialog[open]:not([data-tb-open-before])").CountAsync() > 0)
        {
            return;
        }

        throw new InvalidOperationException($"The step \"{title}\" wasn't chosen: the stepper's CanChange refused it.");
    }

    /// <summary>Waits until the page is interactive, presses the stepper's Next button and waits until the stepper
    /// has answered: it checks the step's form and asks <c>CanChange</c> first, so read <see cref="CurrentAsync"/> to
    /// see whether it moved on. When <c>CanChange</c> opens a dialog to ask, this returns once the dialog opens, so the
    /// test can answer it. Throws when there's no Next button: the stepper has no <c>ShowNavigation</c> or is
    /// <c>ReadOnly</c>, or it's on the last step.</summary>
    public Task NextAsync() => PressAsync("next", "Next");

    /// <summary>Waits until the page is interactive, presses the stepper's Back button and waits until the stepper
    /// has answered: it asks <c>CanChange</c> first, so read <see cref="CurrentAsync"/> to see whether it moved back.
    /// When <c>CanChange</c> opens a dialog to ask, this returns once the dialog opens. Throws when there's no Back
    /// button: the stepper has no <c>ShowNavigation</c> or is <c>ReadOnly</c>, or it's on the first step.</summary>
    public Task BackAsync() => PressAsync("back", "Back");

    /// <summary>Waits until the page is interactive, presses the stepper's Finish button on its last step and waits
    /// until the stepper has answered: it checks the step's form and asks <c>CanChange</c>, then raises
    /// <c>OnFinish</c>. When <c>CanChange</c> opens a dialog to ask, this returns once the dialog opens. Throws when
    /// there's no Finish button: the stepper has no <c>ShowNavigation</c> or is <c>ReadOnly</c>, or it isn't on the
    /// last step.</summary>
    public Task FinishAsync() => PressAsync("finish", "Finish");

    // A vertical stepper's buttons are in the current step's content; a horizontal one's follow the list, after its
    // content.
    private ILocator Navigation => Element.Locator(
        ":scope > [data-part=step] > [data-part=content] > [data-part=navigation]").Or(Element.Locator(
        "xpath=following-sibling::*[position() <= 2][@data-part='navigation']"));

    private async Task PressAsync(string part, string name)
    {
        await Assertions.Expect(Element).ToHaveAttributeAsync("data-ready", "");
        var button = Navigation.Locator($":scope > [data-part={part}]");
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The stepper shows no {name} button.");
        }

        await Commit.CountedAsync(Element, "data-commits", async () =>
        {
            await button.ClickAsync();
            return true;
        });
    }
}
