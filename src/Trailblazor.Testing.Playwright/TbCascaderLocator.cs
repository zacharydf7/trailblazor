using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbCascader</c>, found by its label. Its choices are named by their text.</summary>
public sealed class TbCascaderLocator(ILocator scope, ILocator field) : TbFieldLocator
{
    private protected override ILocator Control => @field.And(scope.Locator("input"));

    /// <summary>The text the field shows: the chosen path, what was typed, or the text of a value that no choice
    /// has.</summary>
    public Task<string> TextAsync() => OnceFoundAsync(() => Control.InputValueAsync());

    /// <summary>The paths that match what was typed, as the field shows them.</summary>
    public async Task<IReadOnlyList<string>> ResultsAsync()
    {
        await FoundAsync();
        return await (await PopupAsync()).Locator("[data-part=results] [data-part=option]").EvaluateAllAsync<string[]>(
            "options => options.map(" + Lookup.Name + ")");
    }

    /// <summary>Chooses a path a level at a time, as a user clicks through the lists: the choice with each text in
    /// turn, such as <c>ChooseAsync("Canada", "Ontario", "Toronto")</c>. The lists open first, as with
    /// <see cref="OpenAsync"/>, and close once the end of a path is chosen. Waits until the app has heard each choice.
    /// </summary>
    public async Task ChooseAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        await OpenAsync();
        var popup = await PopupAsync();
        for (var level = 0; level < path.Length; level++)
        {
            if (await Lookup.NamedAsync(popup.Locator($"[data-part=column][data-level='{level}'] [data-part=option]"),
                    path[level], ".tb-cascader__text") is not [var choice, ..])
            {
                throw new InvalidOperationException($"Level {level + 1} has no choice \"{path[level]}\".");
            }

            if (await choice.GetAttributeAsync("aria-disabled") == "true")
            {
                throw new InvalidOperationException($"\"{path[level]}\" is disabled.");
            }

            await PickAsync(popup, choice, closes: await choice.GetAttributeAsync("data-more") is null);
        }
    }

    /// <summary>Whether the lists are open. Lists still fading out after they closed aren't.</summary>
    public async Task<bool> IsOpenAsync()
    {
        await FoundAsync();
        return await Scope.IsOpenAsync(await PopupAsync());
    }

    /// <summary>Opens the lists, as a click on the field does, and waits until they show and the app's
    /// <c>OpenChanged</c> has finished. A statically rendered, disabled or read-only field throws.</summary>
    public async Task OpenAsync()
    {
        await FoundAsync();
        if (await Control.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException("A cascader on a static page is a plain input that posts with its "
                + "form; render it on an interactive page to choose.");
        }

        // A click on the field opens its lists once its script has attached, which data-ready marks.
        await Assertions.Expect(Control).ToHaveAttributeAsync("data-ready", "");
        if (!await Control.IsEditableAsync())
        {
            throw new InvalidOperationException("This cascader is disabled or read-only, so its lists can't open.");
        }

        var popup = await PopupAsync();
        await Commit.ToggledAsync(popup, async () =>
        {
            if (await Scope.IsOpenAsync(popup))
            {
                return false;
            }

            await Control.ClickAsync();
            return true;
        });
        await Assertions.Expect(popup).ToBeVisibleAsync();
    }

    /// <summary>Closes the lists, as pressing Escape does, and waits until they're hidden and the app's
    /// <c>OpenChanged</c> has finished. Closed lists are left as they are.</summary>
    public async Task CloseAsync()
    {
        await FoundAsync();
        var popup = await PopupAsync();
        await Commit.ToggledAsync(popup, async () =>
        {
            if (!await Scope.IsOpenAsync(popup))
            {
                return false;
            }

            await scope.Page.Keyboard.PressAsync("Escape");
            return true;
        });
        await Assertions.Expect(popup).ToBeHiddenAsync();
    }

    /// <summary>Clears the field with its clear button, as a user does, and waits until the app has heard it. A field
    /// that isn't <c>Clearable</c>, shows no text, or is read-only or disabled has no clear button, so this throws.
    /// </summary>
    public async Task ClearAsync()
    {
        await FoundAsync();
        await Assertions.Expect(Control).ToHaveAttributeAsync("data-ready", "");
        var clear = Control.Locator("xpath=ancestor::*[@data-part='control'][1]").Locator("[data-part=clear]");
        if (await clear.CountAsync() == 0)
        {
            throw new InvalidOperationException(
                "The field has no clear button; make it Clearable, choose a path first, and leave it editable.");
        }

        await Commit.CountedAsync(await PopupAsync(), "data-handled", async () =>
        {
            await clear.ClickAsync();
            return true;
        });
        await Assertions.Expect(Control).ToHaveValueAsync("");
    }

    /// <summary>Types the text, as a user does, which opens the lists and searches every level for paths that hold it,
    /// and waits for the results; read them with <see cref="ResultsAsync"/>.</summary>
    public async Task SearchAsync(string text)
    {
        await OpenAsync();
        var popup = await PopupAsync();
        await Commit.CountedAsync(popup, "data-handled", async () =>
        {
            await Control.FillAsync(text);
            return true;
        });
    }

    /// <summary>Types the text, then chooses the matching path shown as <paramref name="result"/>, such as
    /// <c>"Canada / Ontario / Toronto"</c>, and waits until the app has heard it.</summary>
    public async Task ChooseResultAsync(string text, string result)
    {
        await SearchAsync(text);
        var popup = await PopupAsync();
        await PickAsync(popup, popup.Locator("[data-part=results]")
            .GetByRole(AriaRole.Option, new() { Name = result, Exact = true }), closes: true);
    }

    // The end of a path also closes the lists, so the app hears of both.
    private static Task PickAsync(ILocator popup, ILocator choice, bool closes)
    {
        async Task<bool> ClickAsync()
        {
            await choice.ClickAsync();
            return true;
        }

        return closes ? Commit.CountedAsync(popup, "data-handled", popup, "data-open-commits", ClickAsync)
            : Commit.CountedAsync(popup, "data-handled", ClickAsync);
    }

    // The text box controls one of the popup's lists, which come and go, so the popup is found by its own id.
    private async Task<ILocator> PopupAsync()
    {
        var id = await Control.EvaluateAsync<string>("input => input.ownerDocument"
            + ".getElementById(input.getAttribute('aria-controls')).closest('[data-part=popup]').id");
        return Scope.Document(scope).Locator($"[id='{id}']");
    }
}
