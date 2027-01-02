using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbAiPrompt</c>, found by its <c>Label</c>, or the only one in the scope. Responses are newest first, so
/// index 0 is the latest. An inline prompt has one at most, its suggestion.</summary>
public sealed class TbAiPromptLocator(ILocator scope, string? label)
{
    /// <summary>The AI prompt's region, or an inline prompt's dialog, which is found only while it's open.</summary>
    public ILocator Element => Scope.ByRole(scope, AriaRole.Region, label)
        .Or(Scope.ByRole(scope, AriaRole.Dialog, label)).And(scope.Locator("section.tb-ai-prompt"));

    // An inline prompt's button, named by the same Label.
    private ILocator Trigger => Scope.ByRole(scope, AriaRole.Button, label)
        .And(scope.Locator(".tb-ai-prompt__trigger"));

    private ILocator Outputs => Element.Locator(":scope > [data-part=outputs] > [data-part=output]");

    /// <summary>Each response's text, newest first.</summary>
    public async Task<IReadOnlyList<string>> ResponsesAsync()
    {
        await Ready.FoundAsync(Element);
        return await Outputs.EvaluateAllAsync<string[]>(
            "outputs => outputs.map(output => output.querySelector('[data-part=text]').textContent.trim())");
    }

    /// <summary>Each response's status, newest first.</summary>
    public async Task<IReadOnlyList<AiPromptStatus>> StatusesAsync()
    {
        await Ready.FoundAsync(Element);
        var statuses = await Outputs.EvaluateAllAsync<string[]>("outputs => outputs.map(output => output.dataset.status)");
        return [.. statuses.Select(status => Enum.Parse<AiPromptStatus>(status, ignoreCase: true))];
    }

    /// <summary>Whether an inline prompt is open.</summary>
    public Task<bool> IsOpenAsync() => Scope.IsOpenAsync(Element);

    /// <summary>The text an inline prompt works on, as it shows beside the suggestion, or an empty string before
    /// there's a suggestion or when the text is empty. Throws while the prompt is closed.</summary>
    public async Task<string> OriginalAsync()
    {
        await ThrowIfClosedAsync();
        await Lookup.InPageAsync(Element);
        var original = Element.Locator("[data-part=original]");
        return await original.CountAsync() == 0 ? "" : await original.TextContentAsync() ?? "";
    }

    /// <summary>Opens an inline prompt over its field's text, as pressing its button does, and waits until it's open
    /// with the focus in its box. An open one is left as it is. A prompt that isn't inline throws, and so does one
    /// whose button is off, because the prompt or its field is disabled or read-only, or because the editor it's in
    /// shows its preview or HTML source.</summary>
    public async Task OpenAsync()
    {
        if (await Trigger.CountAsync() == 0)
        {
            throw new InvalidOperationException("This AI prompt isn't inline; only an inline prompt opens.");
        }

        if (await Trigger.IsDisabledAsync())
        {
            throw new InvalidOperationException(
                "This AI prompt's button is off: the prompt, or the field it's in, is disabled or read-only, or the "
                    + "editor it's in shows its preview or HTML source.");
        }

        if (await IsOpenAsync())
        {
            return;
        }

        // The button opens the prompt once the page is interactive and the prompt's script has attached.
        var panel = Scope.Document(scope).Locator($"[id='{await Trigger.GetAttributeAsync("aria-controls")}']");
        await Ready.MarkedAsync(panel);
        await Commit.ClickedAsync(Trigger);
        await Assertions.Expect(Element.Locator(":scope > [data-part=composer] [data-part=input]")).ToBeFocusedAsync();
    }

    /// <summary>Puts an inline prompt's suggestion in place of the text it works on, and waits until the field has it
    /// and the prompt has closed. A prompt with no suggestion, one still generating, or one whose field is disabled
    /// or read-only, throws.</summary>
    public Task AcceptAsync() => DecideAsync("accept", "Accept");

    /// <summary>Closes an inline prompt, leaving the text as it was, and waits until it has closed. A prompt with no
    /// suggestion throws.</summary>
    public Task RejectAsync() => DecideAsync("reject", "Reject");

    /// <summary>Types the prompt in the box and presses Enter, as a user does, and waits until the response is done,
    /// stopped or failed. A disabled prompt, a closed inline one, or one still generating, throws.</summary>
    public async Task PromptAsync(string prompt)
    {
        var input = await ComposerAsync();
        await input.FillAsync(prompt);
        await Commit.CountedAsync(Element, "data-commits", async () =>
        {
            await input.PressAsync("Enter");
            return true;
        });
    }

    /// <summary>Clicks the suggestion with this text, and waits until it's in the box. A prompt without it throws.
    /// </summary>
    public async Task ChooseSuggestionAsync(string suggestion)
    {
        var input = await ComposerAsync();
        var button = Element.Locator(":scope > [data-part=composer] [data-part=suggestion]")
            .And(Element.GetByRole(AriaRole.Button, new() { Name = suggestion, Exact = true }));
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException($"This AI prompt has no suggestion \"{suggestion}\".");
        }

        await button.ClickAsync();
        await Assertions.Expect(input).ToHaveValueAsync(suggestion);
    }

    /// <summary>Presses Escape to stop the response that's generating, and waits until it has stopped. A prompt with
    /// nothing generating throws.</summary>
    public async Task StopAsync()
    {
        await Ready.FoundAsync(Element);
        if (await Element.GetAttributeAsync("data-generating") is null)
        {
            throw new InvalidOperationException("Nothing is generating in this AI prompt.");
        }

        await Ready.MarkedAsync(Element);
        await Element.Locator(":scope > [data-part=composer] [data-part=generate]").PressAsync("Escape");
        await Assertions.Expect(Element).Not.ToHaveAttributeAsync("data-generating", "");
    }

    /// <summary>Copies a response's text, and returns it while <see cref="FakeBrowser.UseFakeBrowserAsync"/> stands in
    /// for the clipboard, or null when nothing was copied or the page has no fake browser. A response with no text
    /// yet throws.</summary>
    public async Task<string?> CopyAsync(int index = 0)
    {
        var copy = await ButtonAsync(index, "copy", "Copy");
        return await FakeBrowser.CopiedByAsync(copy, () => Commit.ClickedAsync(copy));
    }

    /// <summary>Generates a response again for its prompt, and waits until it's done, stopped or failed. A prompt
    /// that's disabled or still generating throws.</summary>
    public async Task RetryAsync(int index = 0)
    {
        var retry = await ButtonAsync(index, "retry", "Retry");
        await Commit.CountedAsync(Element, "data-commits", async () =>
        {
            await retry.ClickAsync();
            return true;
        });
    }

    /// <summary>Inserts a response, which raises <c>OnInsert</c>. A prompt without <c>OnInsert</c> or that's disabled,
    /// or a response with no text yet, throws.</summary>
    public async Task InsertAsync(int index = 0) =>
        await Commit.ClickedAsync(await ButtonAsync(index, "insert", "Insert"));

    private async Task DecideAsync(string part, string name)
    {
        var button = Outputs.First.Locator($"[data-part={part}]");
        if (!await IsOpenAsync() || await button.CountAsync() == 0)
        {
            throw new InvalidOperationException($"This AI prompt has no suggestion to {name.ToLowerInvariant()}.");
        }

        if (await button.IsDisabledAsync())
        {
            throw new InvalidOperationException(
                $"{name} is off: the suggestion has no text yet, the prompt is disabled or generating, or its field "
                + "is disabled or read-only.");
        }

        // The click is done once the field has the text; the prompt closes as it renders next.
        var panel = Element;
        await Commit.ClickedAsync(button);
        await Assertions.Expect(panel).ToBeHiddenAsync();
    }

    private async Task ThrowIfClosedAsync()
    {
        if (await Trigger.CountAsync() > 0 && !await IsOpenAsync())
        {
            throw new InvalidOperationException("This AI prompt is closed; open it with OpenAsync first.");
        }
    }

    private async Task<ILocator> ComposerAsync()
    {
        await ThrowIfClosedAsync();
        await Ready.FoundAsync(Element);
        var input = Element.Locator(":scope > [data-part=composer] [data-part=input]");
        if (await input.IsDisabledAsync())
        {
            throw new InvalidOperationException("This AI prompt is disabled.");
        }

        if (await Element.GetAttributeAsync("data-generating") is not null)
        {
            throw new InvalidOperationException("This AI prompt is still generating; stop it or let it finish.");
        }

        // Enter generates only once the script has attached, which data-ready marks.
        await Ready.MarkedAsync(Element);
        return input;
    }

    private async Task<ILocator> ButtonAsync(int index, string part, string name)
    {
        await Ready.FoundAsync(Element);
        var count = await Outputs.CountAsync();
        if (index < 0 || index >= count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index,
                $"There's no response at index {index}; this AI prompt has {count}.");
        }

        var button = Outputs.Nth(index).Locator($"[data-part={part}]");
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException("This AI prompt has no Insert; set OnInsert.");
        }

        if (await button.IsDisabledAsync())
        {
            throw new InvalidOperationException(
                $"{name} is off for this response: it has no text yet, or the prompt is disabled or generating.");
        }

        return button;
    }
}
