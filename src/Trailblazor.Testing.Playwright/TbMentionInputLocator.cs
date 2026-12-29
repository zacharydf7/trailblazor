using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbMentionInput</c>, found by its label or a locator.</summary>
public sealed class TbMentionInputLocator(ILocator scope, ILocator field) : TbFieldLocator
{
    private protected override ILocator Control => Input;

    /// <summary>The field's text area or input, for typing into and reading its text.</summary>
    public ILocator Input => @field.And(scope.Locator(".tb-mention-input__input"));

    private ILocator Listbox => scope.Page.Locator(".tb-mention-input__listbox:popover-open");

    /// <summary>The text the field shows.</summary>
    public Task<string> TextAsync() => OnceFoundAsync(() => Input.InputValueAsync());

    /// <summary>The names of the suggestions in the open list, in order, or none while it's closed.</summary>
    public async Task<IReadOnlyList<string>> SuggestionsAsync()
    {
        await FoundAsync();
        return await Listbox.CountAsync() == 0 ? [] : await Listbox.EvaluateAsync<string[]>(Choices.OptionNames);
    }

    /// <summary>Types this text, as a user does with the caret at its end, and waits until the app's <c>ValueChanged</c>
    /// and <c>MentionsChanged</c> have finished. When it ends with a trigger and the start of a mention, such as
    /// <c>"Thanks @an"</c>, this waits for the suggestions too.</summary>
    public async Task TypeAsync(string text)
    {
        await FoundAsync();
        await Assertions.Expect(Input).ToHaveAttributeAsync("data-ready", "");
        var listbox = scope.Page.Locator($"[id='{await Input.GetAttributeAsync("aria-controls")}']");
        var searched = await listbox.GetAttributeAsync("data-results-for");
        // Filling raises an input even with the text the field holds, unless both are empty.
        await Commit.CountedAsync(Input, "data-text-commits", async () =>
        {
            var changes = text.Length > 0 || await Input.InputValueAsync() != "";
            await Input.FillAsync(text);
            return changes;
        });
        if (EndsWithMention(text, await Input.GetAttributeAsync("data-triggers") ?? "@"))
        {
            await Assertions.Expect(listbox).Not.ToHaveAttributeAsync("data-results-for", searched ?? "");
        }
    }

    // Whether a trigger starts the last word, as the field's script finds one before the caret.
    private static bool EndsWithMention(string text, string triggers)
    {
        for (var start = text.Length - 1; start >= 0 && text.Length - start <= 50; start--)
        {
            if (char.IsWhiteSpace(text[start]))
            {
                return false;
            }

            if (triggers.Contains(text[start]) && (start == 0 || char.IsWhiteSpace(text[start - 1])
                || "([{\"'".Contains(text[start - 1])))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Chooses the suggestion with this name in the open list, as clicking it does, and waits until the field
    /// shows the mention and the app's <c>ValueChanged</c> and <c>MentionsChanged</c> have finished. Type the start of
    /// the mention first with <see cref="TypeAsync"/>. A suggestion drawn by an <c>ItemTemplate</c> can also be found by
    /// its item's text.</summary>
    public async Task ChooseAsync(string suggestion)
    {
        await FoundAsync();
        var option = await Choices.NamedAsync(Listbox, suggestion);
        var insert = await option.GetAttributeAsync("data-insert");
        // The input counts each change of text once the app's ValueChanged and MentionsChanged have finished.
        await Commit.CountedAsync(Input, "data-text-commits", async () =>
        {
            await option.ClickAsync();
            return true;
        });
        await Assertions.Expect(Input).ToHaveValueAsync(new System.Text.RegularExpressions.Regex(
            System.Text.RegularExpressions.Regex.Escape(insert + " ")));
    }
}
