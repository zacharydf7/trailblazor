using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbRadioGroup</c>, found by its label or a locator. Its options are named by their text.</summary>
public sealed class TbRadioGroupLocator(ILocator scope, ILocator group) : TbFieldLocator
{
    private protected override ILocator Control => Group;

    private ILocator Group => @group.And(scope.Locator("fieldset.tb-radio-group"));

    /// <summary>The checked option's name, or null when none is checked.</summary>
    public async Task<string?> CheckedAsync() =>
        (await OnceFoundAsync(() => Group.EvaluateAsync<string[]>(Choices.CheckedNames))).SingleOrDefault();

    /// <summary>The <c>DisabledReason</c> under the option with this name, or null when it shows none. Throws for a
    /// name the group doesn't have.</summary>
    public async Task<string?> DisabledReasonAsync(string option)
    {
        await FoundAsync();
        return await Choices.ReasonOfAsync((await OptionAsync(option)).Locator("xpath=.."));
    }

    /// <summary>Chooses the option with this name and waits until the app has it. A statically rendered group is
    /// chosen the native way. A read-only or disabled group or option throws.</summary>
    public async Task ChooseAsync(string option)
    {
        await FoundAsync();
        if (await Group.GetAttributeAsync("aria-readonly") == "true")
        {
            throw new InvalidOperationException("This group is read-only, so its options can't be chosen.");
        }

        await Ticks.SetAsync(await OptionAsync(option), on: true);
    }

    private Task<ILocator> OptionAsync(string name) => Choices.InGroupAsync(Group, AriaRole.Radio, name);
}
