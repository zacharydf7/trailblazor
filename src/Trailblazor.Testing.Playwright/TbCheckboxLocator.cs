using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbCheckbox</c> or <c>TbSwitch</c>, found by its label or a locator.</summary>
public sealed class TbCheckboxLocator : TbFieldLocator
{
    private protected override ILocator Control => _box;

    private readonly ILocator _box;

    internal TbCheckboxLocator(ILocator scope, ILocator box, bool? isSwitch) => _box = isSwitch switch
    {
        true => box.And(scope.Locator(".tb-switch input[role=switch]")),
        false => box.And(scope.Locator(".tb-checkbox input[type=checkbox]")),
        // AllAsync lists checkboxes and switches alike, so it leaves the kind open.
        null => box,
    };

    /// <summary>Whether it's checked, or on for a switch.</summary>
    public Task<bool> IsCheckedAsync() => OnceFoundAsync(() => _box.IsCheckedAsync());

    /// <summary>Whether a <c>bool?</c> checkbox is mixed, for a null value; on a static page the box itself doesn't
    /// show it.</summary>
    public async Task<bool> IsIndeterminateAsync() => await OnceFoundAsync(() =>
        _box.Locator("xpath=ancestor::*[@data-commits][1]").GetAttributeAsync("data-indeterminate")) is not null;

    /// <summary>Checks it, as clicking it does, unless it's checked already, and waits until the app has it. A
    /// statically rendered one is checked the native way. A read-only or disabled one throws.</summary>
    public Task CheckAsync() => SetAsync(true);

    /// <summary>Unchecks it, unless it's unchecked already, and waits as <see cref="CheckAsync"/> does.</summary>
    public Task UncheckAsync() => SetAsync(false);

    private Task SetAsync(bool on) => OnceFoundAsync(() => Ticks.SetAsync(_box, on));
}

// Checks or unchecks a checkbox or radio: natively on a static page, otherwise once the page is interactive, waiting
// for the app.
internal static class Ticks
{
    public static async Task SetAsync(ILocator box, bool on)
    {
        var root = box.Locator("xpath=ancestor::*[@data-commits][1]");
        if (await box.IsDisabledAsync() || await box.GetAttributeAsync("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This input is read-only or disabled, so a user can't change it.");
        }

        if (await root.GetAttributeAsync("data-static") is not null)
        {
            await box.SetCheckedAsync(on);
            return;
        }

        // A prerendered field is replaced once the page is interactive, which would undo the click.
        await Assertions.Expect(root).ToHaveAttributeAsync("data-ready", "");
        await Commit.WaitAsync(box, async () =>
        {
            if (await box.IsCheckedAsync() == on)
            {
                return false;
            }

            await box.SetCheckedAsync(on);
            return true;
        });
    }
}
