using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>The <c>TbTour</c> on the page.</summary>
public sealed class TbTourLocator(ILocator scope)
{
    /// <summary>The tour, while it shows.</summary>
    public ILocator Element => scope.Locator(".tb-tour");

    /// <summary>The shown step's dialog.</summary>
    public ILocator StepDialog => Element.Locator("[data-part=step]");

    /// <summary>Whether the tour shows, without waiting.</summary>
    public async Task<bool> IsOpenAsync() => await Element.CountAsync() > 0;

    /// <summary>The shown step's position, from 0, read once the tour shows.</summary>
    public async Task<int> ActiveIndexAsync() =>
        int.Parse((await Element.GetAttributeAsync("data-step"))!, CultureInfo.InvariantCulture);

    /// <summary>The shown step's title, read once the tour shows.</summary>
    public async Task<string> TitleAsync() => (await Element.Locator("[data-part=title]").TextContentAsync())!.Trim();

    /// <summary>Goes to the next step, as pressing Next does, and waits for it and for the app's
    /// <c>ActiveIndexChanged</c> to finish; on the last step, ends the tour as completed, as pressing Done does, and
    /// waits for it to close and for the app's <c>OpenChanged</c> and <c>OnFinished</c> to finish.</summary>
    public async Task NextAsync()
    {
        var step = await ActiveIndexAsync();
        var last = await Element.Locator("[data-part=next]").GetAttributeAsync("data-last") is not null;
        await PressAsync("next");
        await (last ? Assertions.Expect(Element).ToHaveCountAsync(0)
            : Assertions.Expect(Element).ToHaveAttributeAsync("data-step", (step + 1).ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>Goes back a step, as pressing Back does, and waits for it and for the app's
    /// <c>ActiveIndexChanged</c> to finish. The first step has no Back button, so this throws there.</summary>
    public async Task BackAsync()
    {
        var step = await ActiveIndexAsync();
        await PressAsync("back");
        await Assertions.Expect(Element).ToHaveAttributeAsync("data-step",
            (step - 1).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Ends the tour as skipped, as pressing Skip tour does, and waits for it to close and for the app's
    /// <c>OpenChanged</c> and <c>OnFinished</c> to finish.</summary>
    public async Task SkipAsync()
    {
        await PressAsync("skip");
        await Assertions.Expect(Element).ToHaveCountAsync(0);
    }

    private async Task PressAsync(string part)
    {
        // The step's buttons work once the tour's script has placed it.
        await Assertions.Expect(Element).ToHaveAttributeAsync("data-ready", "");
        var button = Element.Locator($"[data-part={part}]");
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The tour's step has no {part} button.");
        }

        // The tour counts each step and end once the app's callbacks have finished, in a mark that stays as it closes.
        await Commit.CountedAsync(Element.Locator("xpath=preceding-sibling::span[@data-tour-commits][1]"),
            "data-tour-commits", async () =>
            {
                await button.ClickAsync();
                return true;
            });
    }
}
