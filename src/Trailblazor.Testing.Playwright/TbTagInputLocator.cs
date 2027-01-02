using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbTagInput</c>, found by its label or a locator.</summary>
public sealed class TbTagInputLocator(ILocator scope, ILocator input) : TbFieldLocator
{
    private protected override ILocator Control => Input;

    /// <summary>The input that tags are typed into.</summary>
    public ILocator Input => input.And(scope.Locator("input"));

    /// <summary>The tags, in order, for assertions such as
    /// <c>Expect(tags.Tags).ToHaveTextAsync(["Shade", "Water"])</c>.</summary>
    public ILocator Tags => Field.Locator("[data-part=tag]");

    /// <summary>The tags the field shows, in order.</summary>
    public async Task<IReadOnlyList<string>> TagsAsync()
    {
        await FoundAsync();
        return await Lookup.NamesAsync(Tags.Locator(".tb-chip__label"));
    }

    private ILocator Field => Input.Locator("xpath=ancestor::*[@data-part='control'][1]");

    /// <summary>Once the field's keys work, types this text and presses Enter, which adds it as a tag, then waits until
    /// the app has added it or turned it down.</summary>
    public async Task AddAsync(string text)
    {
        await FoundAsync();
        // A prerendered field is replaced once the page is interactive, and would lose the text.
        await Ready.MarkedAsync(Input);
        await Commit.WaitAsync(Input, async () =>
        {
            await Input.FillAsync(text);
            await Input.PressAsync("Enter");
            return !string.IsNullOrWhiteSpace(text);
        });
    }

    /// <summary>Removes this tag with its remove button and waits until the app has taken it out.</summary>
    public async Task RemoveAsync(string tag)
    {
        await FoundAsync();
        // A click on a prerendered field's button does nothing.
        await Ready.MarkedAsync(Input);
        await Commit.WaitAsync(Input, async () =>
        {
            if (await Lookup.NamedAsync(Tags, tag, ".tb-chip__label") is not [var named, ..])
            {
                throw new InvalidOperationException($"The tag input has no tag \"{tag}\" that can be removed.");
            }

            await named.Locator("[data-part=remove]").ClickAsync();
            return true;
        });
    }

    /// <summary>Removes every tag with the field's clear button, as a user does, and waits until the app has taken them
    /// out. A field that isn't <c>Clearable</c>, has no tags, or is read-only or disabled has no clear button, so this
    /// throws.</summary>
    public async Task ClearAsync()
    {
        await FoundAsync();
        await Ready.MarkedAsync(Input);
        var clear = Field.Locator("[data-part=clear]");
        if (await clear.CountAsync() == 0)
        {
            throw new InvalidOperationException(
                "The tag input has no clear button; make it Clearable, add a tag first, and leave it editable.");
        }

        await Commit.WaitAsync(Input, async () =>
        {
            await clear.ClickAsync();
            return true;
        });
    }

    /// <summary>The suggestions in the field's list, in order, from what was typed last.</summary>
    public async Task<IReadOnlyList<string>> SuggestionsAsync() =>
        await (await ListboxAsync()).EvaluateAsync<string[]>(Choices.OptionNames);

    /// <summary>Once the field's keys work, types the text, which opens the list, and waits for the suggestions for it:
    /// the field's <c>Items</c> that contain it, or its <c>Search</c>'s results once the browser has waited out
    /// <c>DebounceDelay</c>. For empty text it presses Down, which opens the list on the empty input. Choose one next
    /// with <see cref="ChooseAsync"/>. A field with no <c>Items</c> or <c>Search</c> throws.</summary>
    public async Task SearchAsync(string text)
    {
        var listbox = await ListboxAsync();
        // A user types only into a field in view, and the list opens beside it.
        await Input.ScrollIntoViewIfNeededAsync();
        // Filling raises an input even with the text the field holds, unless both are empty.
        if (text.Length > 0 || await Input.InputValueAsync() != "")
        {
            await Input.FillAsync(text);
        }
        else
        {
            await Input.PressAsync("ArrowDown");
        }

        await Assertions.Expect(listbox).ToHaveAttributeAsync("data-results-for", text);
        await Assertions.Expect(listbox).Not.ToHaveAttributeAsync("aria-busy", "true");
    }

    /// <summary>Clicks the suggestion with this name in the open list, which adds it as a tag, and waits until the app
    /// has added it or the field has turned it down. Type first with <see cref="SearchAsync"/>, which opens the list.
    /// It throws when no suggestion has this name.</summary>
    public async Task ChooseAsync(string suggestion)
    {
        var listbox = await ListboxAsync();
        var names = await listbox.EvaluateAsync<string[]>(Choices.OptionNames);
        if (!names.Contains(suggestion))
        {
            throw Choices.NoOption(suggestion, names);
        }

        await Commit.WaitAsync(Input, async () =>
        {
            await listbox.GetByRole(AriaRole.Option, new() { Name = suggestion, Exact = true }).ClickAsync();
            return true;
        });
    }

    // The input names its list once the field's script has attached.
    private async Task<ILocator> ListboxAsync()
    {
        await FoundAsync();
        await Ready.MarkedAsync(Input);
        var list = await Input.GetAttributeAsync("aria-controls") ?? throw new InvalidOperationException(
            "This tag input suggests nothing: give it Items or a Search.");
        return Scope.Document(scope).Locator($"[id='{list}']");
    }
}
