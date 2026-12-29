using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbButton</c>, <c>TbIconButton</c> or <c>TbFab</c>, found by its accessible name or a
/// locator.</summary>
public sealed class TbButtonLocator(ILocator scope, string name)
{
    // A button found by a locator, or listed by AllAsync, has no name to look for.
    private readonly ILocator? _given;

    internal TbButtonLocator(ILocator scope, ILocator given) : this(scope, "") =>
        _given = given.And(scope.Locator(".tb-button"));

    /// <summary>The button or link.</summary>
    public ILocator Element => _given ?? scope.GetByRole(AriaRole.Button, new() { Name = name, Exact = true })
        .Or(scope.GetByRole(AriaRole.Link, new() { Name = name, Exact = true })).And(scope.Locator(".tb-button"));

    /// <summary>The button's <c>Tone</c>, its own or the one its <c>TbButtonGroup</c> gives it.</summary>
    public async Task<Tone> ToneAsync()
    {
        await FoundAsync();
        return await Tones.OfAsync(Element, "tb-button");
    }

    /// <summary>Whether the button is busy, as <c>Loading</c> or a click still running makes it; a busy button ignores
    /// clicks.</summary>
    public async Task<bool> IsBusyAsync() => await AttributeAsync("aria-busy") == "true";

    /// <summary>Whether a toggle button is pressed.</summary>
    public async Task<bool> IsPressedAsync() => await AttributeAsync("aria-pressed") == "true";

    /// <summary>Whether a toggle button shows its mixed state, on for only part of what it acts on.</summary>
    public async Task<bool> IsMixedAsync() => await AttributeAsync("aria-pressed") == "mixed";

    /// <summary>Whether the button is off, by its own <c>Disabled</c>, its group's or its form's, including one that
    /// stays focusable to show its <c>DisabledReason</c>. A busy button isn't disabled.</summary>
    public async Task<bool> IsDisabledAsync() => await AttributeAsync("data-disabled") is not null;

    /// <summary>The <c>DisabledReason</c> a disabled button shows and is described by, or null when it shows none.
    /// </summary>
    public async Task<string?> DisabledReasonAsync()
    {
        await FoundAsync();
        var reason = Element.Locator(":scope > [data-part=reason]");
        return await reason.CountAsync() == 0 ? null : await reason.TextContentAsync();
    }

    private async Task<string?> AttributeAsync(string attribute)
    {
        await FoundAsync();
        return await Element.GetAttributeAsync(attribute);
    }

    private async Task FoundAsync()
    {
        if (_given is not null)
        {
            await _given.WaitForAsync(new() { State = WaitForSelectorState.Attached });
            return;
        }

        try
        {
            await Lookup.FoundAsync(Element, scope.GetByRole(AriaRole.Button).Or(scope.GetByRole(AriaRole.Link))
                .And(scope.Locator(".tb-button")), "button", name);
        }
        catch (TimeoutException error)
        {
            // A popover's own Trigger can be a plain button, which Button doesn't find.
            var trigger = scope.GetByRole(AriaRole.Button, new() { Name = name, Exact = true })
                .And(scope.Locator("[data-part=trigger][aria-haspopup=dialog]"));
            if (await trigger.CountAsync() == 0)
            {
                throw;
            }

            throw new TimeoutException($"{error.Message} The popover trigger named \"{name}\" isn't a TbButton; use "
                + $"Popover(\"{name}\") to open it.", error);
        }
    }

    /// <summary>Clicks the button, as a user does, once the page is interactive and the button is no longer busy, and
    /// waits until the app has run its <c>OnClick</c>, or until a dialog opens, since a handler that awaits the
    /// dialog's answer finishes only once the test answers it. For a <c>TbForm</c>'s submit button, it then waits
    /// until the form has handled the submit, so its <c>OnValidSubmit</c> or <c>OnInvalidSubmit</c> has run and the
    /// fields show their errors, and for its reset button until the form's <c>OnReset</c> has finished. On a static
    /// page, a link button is followed and a form's submit or reset button is clicked, without the wait. Throws for a
    /// disabled button, or for any other button on a static page, where it does nothing. When no button has the name
    /// within five seconds, it throws a <see cref="TimeoutException"/> that lists the buttons there.</summary>
    public async Task ClickAsync()
    {
        await FoundAsync();
        await Element.WaitForAsync();
        if (await Element.GetAttributeAsync("data-static") is not null)
        {
            // A link, or a form's submit or reset button, still works without the app.
            if (!await Element.EvaluateAsync<bool>("button => button.localName === 'a' "
                    + "|| (button.type === 'submit' || button.type === 'reset') && button.form !== null"))
            {
                throw new InvalidOperationException("On a static page the button does nothing; render the page "
                    + "interactively to use it.");
            }

            if (await Element.IsDisabledAsync() || await Element.GetAttributeAsync("aria-disabled") == "true")
            {
                throw new InvalidOperationException("The button is disabled, so a user can't click it.");
            }

            await Element.ClickAsync();
            return;
        }

        // A prerendered button is replaced once the page is interactive, and would lose the click.
        await Assertions.Expect(Element).ToHaveAttributeAsync("data-clicks", new Regex(@"^\d+$"));
        await Assertions.Expect(Element).Not.ToHaveAttributeAsync("aria-busy", "true");
        // Behind a dialog its handler opened, and just after, the button ignores clicks without showing busy.
        await Assertions.Expect(Element).Not.ToHaveAttributeAsync("data-running", "");
        if (await Element.IsDisabledAsync() || await Element.GetAttributeAsync("aria-disabled") == "true")
        {
            throw new InvalidOperationException("The button is disabled, so a user can't click it.");
        }

        async Task<bool> ClickAsync()
        {
            await Element.ClickAsync();
            return true;
        }

        // A submit or reset button submits or resets its form after the click, and a TbForm counts each once it has
        // handled it. The form is the button's owner, which a form attribute can name from outside it or from inside
        // another form.
        var form = await Element.EvaluateAsync<string[]?>("""
            button => (button.type === 'submit' || button.type === 'reset') && button.form?.hasAttribute('data-submits')
                ? [button.form.id, button.type === 'submit' ? 'data-submits' : 'data-resets'] : null
            """);
        if (form is [var id, var count])
        {
            await Commit.CountedAsync(Element, "data-clicks", Scope.Document(scope).Locator($"[id='{id}']"), count,
                ClickAsync);
            return;
        }

        // The wait follows the button it marks, so it holds when the click renames the button.
        await Commit.CountedAsync(Element, "data-clicks", ClickAsync);
    }
}
