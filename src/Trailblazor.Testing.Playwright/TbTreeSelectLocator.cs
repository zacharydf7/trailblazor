using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbTreeSelect</c> or <c>TbMultiTreeSelect</c>, found by its label or a locator. Items are named by
/// their path of texts from a root, such as <c>("North ridge", "Pine Hollow")</c>.</summary>
public sealed class TbTreeSelectLocator(ILocator scope, ILocator field) : TbFieldLocator
{
    private protected override ILocator Control => Trigger;

    // The field's locator finds its button, which also carries the chosen text.
    private ILocator Trigger => @field.And(scope.Locator(".tb-tree-select__trigger"));

    /// <summary>Opens the tree as <see cref="OpenAsync"/> does, so the app's <c>OpenChanged</c> has finished, opens the
    /// rows above the item at this path, and chooses it, waiting until the app has the value and the field has
    /// closed.</summary>
    public async Task ChooseAsync(params string[] path)
    {
        var tree = await OpenTreeAsync();
        await tree.ExpandAsync(path[..^1]);
        var item = await tree.ItemAsync(path);
        // The field closes before the app has the value, so the wait follows the field's count of commits.
        await Commit.WaitAsync(Trigger, async () =>
        {
            await item.ClickAsync();
            return true;
        });
        // The field closes in the same render that takes the choice.
        await Assertions.Expect(Trigger).ToHaveAttributeAsync("aria-expanded", "false");
    }

    /// <summary>Opens the tree and the rows above the item at this path, and reads its text and whether it's disabled
    /// and chosen, which in a multi tree select means checked. A tree that was closed is closed again. It opens and
    /// closes the tree as <see cref="OpenAsync"/> and <see cref="CloseAsync"/> do, so the app's <c>OpenChanged</c> has
    /// finished. A disabled or read-only tree select throws, since it has no tree to read.</summary>
    public async Task<OptionInfo> OptionAsync(params string[] path)
    {
        var open = await IsOpenAsync();
        var tree = await OpenTreeAsync();
        await tree.ExpandAsync(path[..^1]);
        var state = await (await tree.ItemAsync(path)).EvaluateAsync<bool[]>(Choices.State);
        if (!open)
        {
            await CloseAsync();
        }

        return new(path[^1], state[0], state[1]);
    }

    /// <summary>Opens the tree, checks the item at this path in a multi tree select unless it is checked already,
    /// waits until the app has the value, and closes the tree again. It opens and closes the tree as
    /// <see cref="OpenAsync"/> and <see cref="CloseAsync"/> do, so the app's <c>OpenChanged</c> has finished.</summary>
    public Task CheckAsync(params string[] path) => SetCheckedAsync(path, "true");

    /// <summary>Opens the tree, unchecks the item at this path in a multi tree select unless it is unchecked already,
    /// waits until the app has the value, and closes the tree again. It opens and closes the tree as
    /// <see cref="OpenAsync"/> and <see cref="CloseAsync"/> do, so the app's <c>OpenChanged</c> has finished.</summary>
    public Task UncheckAsync(params string[] path) => SetCheckedAsync(path, "false");

    /// <summary>Opens the tree as <see cref="OpenAsync"/> does, so the app's <c>OpenChanged</c> has finished, and types
    /// this text in its filter box, waiting until the tree shows what matches. The tree stays open, so its items can
    /// then be chosen.</summary>
    public async Task FilterAsync(string text)
    {
        await OpenTreeAsync();
        var filter = (await PanelAsync()).Locator("[data-part=filter]");
        if (await filter.CountAsync() == 0)
        {
            throw new InvalidOperationException("This tree select has no filter box; set Filterable to add one.");
        }

        await filter.FillAsync(text);
        await Assertions.Expect(filter).ToHaveAttributeAsync("data-filtered", text.Trim());
    }

    /// <summary>Opens the tree and waits until it shows and the app's <c>OpenChanged</c> has finished. A disabled or
    /// read-only tree select throws, since it has no tree to open.</summary>
    public Task OpenAsync() => OpenTreeAsync();

    /// <summary>Closes the tree, as pressing Escape does, and waits until it's hidden and the app's
    /// <c>OpenChanged</c> has finished. A closed tree is left as it is.</summary>
    public async Task CloseAsync()
    {
        await FoundAsync();
        if (await Trigger.GetAttributeAsync("aria-expanded") == "true")
        {
            await Commit.ToggledAsync(Popover, async () =>
            {
                await scope.Page.Keyboard.PressAsync("Escape");
                return true;
            });
            await Assertions.Expect(Trigger).ToHaveAttributeAsync("aria-expanded", "false");
        }
    }

    /// <summary>Clears the field with its clear button, as a user does, and waits until the app has the empty value. A
    /// tree select that isn't <c>Clearable</c>, has nothing chosen, or is read-only or disabled has no clear button, so
    /// this throws, as it does on a static page.</summary>
    public async Task ClearAsync()
    {
        await FoundAsync();
        await SettleAsync();
        var clear = Trigger.Locator("xpath=ancestor::*[@data-part='control'][1]").Locator("[data-part=clear]");
        if (await clear.CountAsync() == 0)
        {
            throw new InvalidOperationException("The tree select has no clear button; make it Clearable, choose an item "
                + "first, and leave it editable.");
        }

        await Commit.WaitAsync(Trigger, async () =>
        {
            await clear.ClickAsync();
            return true;
        });
        await Assertions.Expect(clear).ToHaveCountAsync(0);
    }

    /// <summary>Whether the tree is showing.</summary>
    public async Task<bool> IsOpenAsync() =>
        await OnceFoundAsync(() => Trigger.GetAttributeAsync("aria-expanded")) == "true";

    private protected override async Task SettleAsync()
    {
        // A read-only field's button opens nothing, and a static field's button never turns on.
        if (await Trigger.GetAttributeAsync("aria-controls") is not null
            && await Trigger.GetAttributeAsync("data-static") is null)
        {
            await Assertions.Expect(Trigger).ToHaveAttributeAsync("data-ready", "");
        }
    }

    /// <summary>The text the field shows for its value, or null while it shows its placeholder.</summary>
    public async Task<string?> TextAsync()
    {
        await FoundAsync();
        var value = Trigger.Locator("[data-part=value]");
        return await value.GetAttributeAsync("class") is { } classes && classes.Contains("tb-select__placeholder")
            ? null : (await value.InnerTextAsync()).Trim();
    }

    // A partly checked row checks everything under it first, so unchecking it takes a second click.
    private async Task SetCheckedAsync(string[] path, string wanted)
    {
        var tree = await OpenTreeAsync();
        await tree.ExpandAsync(path[..^1]);
        var row = await tree.ItemAsync(path);
        for (var clicks = 0; await row.GetAttributeAsync("aria-checked") is var state && state != wanted; clicks++)
        {
            if (clicks == 2)
            {
                throw new InvalidOperationException($"The row at {string.Join(" > ", path)} can't be checked or "
                    + "unchecked.");
            }

            await Commit.WaitAsync(Trigger, async () =>
            {
                await row.Locator("[data-part=check]").ClickAsync();
                return true;
            });
            await Assertions.Expect(row).Not.ToHaveAttributeAsync("aria-checked", state ?? "");
        }

        await CloseAsync();
    }

    // The field's panel holds only its tree, whose keys and clicks work once the field's script has attached. A
    // read-only field's button opens nothing. A button can also be disabled only because the page isn't interactive
    // yet, so the disabled check waits for the script.
    private async Task<TbTreeLocator> OpenTreeAsync()
    {
        await FoundAsync();
        if (await Trigger.GetAttributeAsync("aria-controls") is null)
        {
            throw Closed();
        }

        await Assertions.Expect(Trigger).ToHaveAttributeAsync("data-ready", "");
        if (await Trigger.IsDisabledAsync())
        {
            throw Closed();
        }

        // The tree's popover counts each open once the app's OpenChanged has finished.
        await Commit.ToggledAsync(Popover, async () =>
        {
            if (await Trigger.GetAttributeAsync("aria-expanded") == "true")
            {
                return false;
            }

            await Trigger.ClickAsync();
            return true;
        });

        var panel = await PanelAsync();
        await Assertions.Expect(panel).ToBeVisibleAsync();
        // The script sets aria-expanded on toggle, which fires a task after the panel shows, and IsOpenAsync reads it.
        await Assertions.Expect(Trigger).ToHaveAttributeAsync("aria-expanded", "true");
        // A tree drawn as it opened takes keys once its own script has attached.
        await Assertions.Expect(panel.Locator(".tb-tree")).ToHaveAttributeAsync("data-ready", "");
        return new TbTreeLocator(panel, panel.Locator(".tb-tree"));
    }

    private ILocator Popover => Scope.Closest(Trigger, "tb-popover");

    private static InvalidOperationException Closed() =>
        new("This tree select is disabled or read-only, so its tree can't be used.");

    private async Task<ILocator> PanelAsync() =>
        Scope.Document(scope).Locator($"[id='{await Trigger.GetAttributeAsync("aria-controls")}']");
}
