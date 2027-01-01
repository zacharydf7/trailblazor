using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbChat</c>, found by its <c>AriaLabel</c>, or the only one in the scope.</summary>
public sealed class TbChatLocator(ILocator scope, string? name)
{
    /// <summary>The chat's region.</summary>
    public ILocator Element => Scope.ByRole(scope, AriaRole.Region, name).And(scope.Locator("section.tb-chat"));

    /// <summary>Each message, oldest first, as its author's name and its text, such as <c>"Robin: Meet at nine"</c>.
    /// </summary>
    public async Task<IReadOnlyList<string>> MessagesAsync() =>
        [.. (await AuthorsAndBodiesAsync()).Select(message => $"{message[0]}: {message[1]}")];

    // A Markdown message's blocks come one to a line, as screen readers hear it.
    private async Task<string[][]> AuthorsAndBodiesAsync()
    {
        await Ready.FoundAsync(Element);
        return await Element.Locator(":scope > [data-part=messages] > [data-part=message]").EvaluateAllAsync<string[][]>("""
            messages => messages.map(message => {
                const body = message.querySelector('[data-part=body]');
                let text = body.textContent;
                if (body.classList.contains('tb-chat__body--markdown')) {
                    const walker = document.createTreeWalker(body, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_ELEMENT);
                    let [lines, block] = ['', null];
                    while (walker.nextNode()) {
                        const node = walker.currentNode;
                        if (node.nodeName === 'BR') {
                            lines += '\n';
                        } else if (node.nodeType === Node.TEXT_NODE) {
                            const at = node.parentElement.closest('p, h1, h2, h3, li, pre, th, td, blockquote');
                            lines += (lines && at !== block ? '\n' : '') + node.data;
                            block = at;
                        }
                    }
                    text = lines.replaceAll('\u00a0', ' ');
                }
                return [message.querySelector('[data-part=author]').textContent.trim(), text.trim()];
            })
            """);
    }

    /// <summary>Who the chat says is typing, such as <c>"Robin is typing…"</c>, or null when no one is.</summary>
    public async Task<string?> TypingAsync()
    {
        await Ready.FoundAsync(Element);
        var typing = Element.Locator(":scope > [data-part=typing]");
        return await typing.CountAsync() == 0 ? null : (await typing.TextContentAsync())?.Trim();
    }

    /// <summary>The newest message with this text, such as to find a button of the app's
    /// <c>MessageEndTemplate</c> in it. Throws when no message has the text.</summary>
    public async Task<ILocator> MessageAsync(string text)
    {
        var at = (await AuthorsAndBodiesAsync()).ToList().FindLastIndex(message => message[1] == text);
        return at < 0 ? throw new InvalidOperationException($"This chat has no message \"{text}\".")
            : Element.Locator(":scope > [data-part=messages] > [data-part=message]").Nth(at);
    }

    /// <summary>The text in the box. A chat without its composer throws.</summary>
    public async Task<string> DraftAsync() => await (await BoxAsync()).InputValueAsync();

    /// <summary>Types the text in the box in place of what it holds, without sending it, and waits until the app's
    /// <c>DraftChanged</c> has run. A chat without its composer, or with <c>Disabled</c> set, throws.</summary>
    public async Task TypeAsync(string text)
    {
        var input = await ComposerAsync();
        // Filling raises an input even with the text the box holds, unless both are empty.
        await Commit.CountedAsync(input, "data-text-commits", async () =>
        {
            var changes = text.Length > 0 || await input.InputValueAsync() != "";
            await input.FillAsync(text);
            return changes;
        });
    }

    /// <summary>Types the text in the box and presses Enter, as a user does, and waits until the app's <c>OnSend</c>
    /// has run. A chat without its composer, or with <c>Disabled</c> set, throws.</summary>
    public async Task SendAsync(string text)
    {
        var input = await ComposerAsync();
        await input.FillAsync(text);
        await Commit.CountedAsync(Element, "data-commits", async () =>
        {
            await input.PressAsync("Enter");
            return true;
        });
    }

    /// <summary>Picks the suggestion with this text and waits until the app's <c>OnSuggestion</c>, or <c>OnSend</c> when
    /// it sends, has run. A chat without that suggestion throws, and so does one without its composer, which shows the
    /// suggestions, or with <c>Disabled</c> set, and a pick while the suggestions wait.</summary>
    public async Task ChooseSuggestionAsync(string suggestion)
    {
        await ComposerAsync();
        var button = Element.Locator(":scope > [data-part=suggestions] [data-part=suggestion]")
            .And(Element.GetByRole(AriaRole.Button, new() { Name = suggestion, Exact = true }));
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException($"This chat has no suggestion \"{suggestion}\".");
        }

        if (await button.GetAttributeAsync("aria-disabled") == "true")
        {
            throw new InvalidOperationException("The suggestions wait while a message is being sent or Stop shows.");
        }

        await Commit.CountedAsync(Element, "data-commits", async () =>
        {
            await button.ClickAsync();
            return true;
        });
    }

    /// <summary>Presses the Retry button under the newest message with this text and waits until the app's
    /// <c>OnRetry</c> has run. A message that hasn't failed, a chat without <c>OnRetry</c>, or one with
    /// <c>Disabled</c> set throws.</summary>
    public async Task RetryAsync(string text)
    {
        var retry = (await MessageAsync(text)).Locator("[data-part=retry]");
        if (await retry.CountAsync() == 0)
        {
            throw new InvalidOperationException($"The message \"{text}\" shows no Retry button: it hasn't failed, "
                + "or the chat has no OnRetry.");
        }

        if (await retry.IsDisabledAsync())
        {
            throw new InvalidOperationException("This chat is disabled.");
        }

        // A click counts only once the page is interactive, which data-ready marks.
        await Ready.MarkedAsync(Element);
        await Commit.CountedAsync(Element, "data-commits", async () =>
        {
            await retry.ClickAsync();
            return true;
        });
    }

    /// <summary>Loads older messages as a user does, by scrolling to the top of the messages, which raises the app's
    /// <c>OnLoadOlder</c>, and waits until it has run. While a load runs, it raises no second one and waits for that
    /// one. A chat without <c>HasOlder</c> or <c>OnLoadOlder</c> throws.</summary>
    public async Task LoadOlderAsync()
    {
        await Ready.FoundAsync(Element);
        var feed = Element.Locator(":scope > [data-part=messages]");
        if (await feed.GetAttributeAsync("data-older") is null)
        {
            throw new InvalidOperationException("This chat has no older messages to load: HasOlder is off, or it has no "
                + "OnLoadOlder.");
        }

        // The script asks for older messages only once it has attached, which data-ready marks.
        await Ready.MarkedAsync(Element);
        await Commit.CountedAsync(Element, "data-commits", async () =>
        {
            // A feed already at its top fires no scroll event of its own.
            await feed.EvaluateAsync("feed => { feed.scrollTop = 0; feed.dispatchEvent(new Event('scroll')); }");
            return true;
        });
    }

    /// <summary>Presses Stop and waits until the app's <c>OnStop</c> has run. The send button turns into Stop only
    /// while a message is streaming and the chat has <c>OnStop</c>, so otherwise this throws, as it does for a chat
    /// without its composer or with <c>Disabled</c> set.</summary>
    public async Task StopAsync()
    {
        await ComposerAsync();
        var stop = Element.Locator("[data-part=send][data-stop]");
        if (await stop.CountAsync() == 0)
        {
            throw new InvalidOperationException("The chat shows no Stop button: no message is streaming, or it has no "
                + "OnStop.");
        }

        await Commit.CountedAsync(Element, "data-commits", async () =>
        {
            await stop.ClickAsync();
            return true;
        });
    }

    /// <summary>The names of the files chosen to go with the next message, in order.</summary>
    public Task<IReadOnlyList<string>> AttachmentsAsync() => TextsAsync("[data-part=chosen] [data-part=label]");

    /// <summary>Why files of the last choice were left out, such as "photo.png is larger than 512 KB.", in the order
    /// shown.</summary>
    public Task<IReadOnlyList<string>> RejectedAsync() => TextsAsync("[data-part=rejected] > *");

    private async Task<IReadOnlyList<string>> TextsAsync(string parts)
    {
        await Ready.FoundAsync(Element);
        return await Element.Locator($":scope > [data-part=composer] > {parts}")
            .EvaluateAllAsync<string[]>("parts => parts.map(part => part.textContent.trim())");
    }

    /// <summary>Chooses the files at these paths with the attach button, to go with the next message, and waits until
    /// the chat has taken the choice. A file past one of the chat's limits is left out, and
    /// <see cref="RejectedAsync"/> says why. A chat without its composer or <c>AllowAttachments</c>, with
    /// <c>Disabled</c> set, or still waiting on <c>OnSend</c>, throws.</summary>
    public Task AttachAsync(params string[] paths) => AttachAsync(input => input.SetInputFilesAsync(paths));

    /// <summary>Chooses files made in the test, each with a <c>Name</c>, <c>MimeType</c> and <c>Buffer</c>, to go with
    /// the next message, and waits until the chat has taken the choice. Throws as the paths overload does.</summary>
    public Task AttachAsync(params FilePayload[] files) => AttachAsync(input => input.SetInputFilesAsync(files));

    private async Task AttachAsync(Func<ILocator, Task> choose)
    {
        await ComposerAsync();
        var input = Element.Locator(":scope > [data-part=composer] [data-part=attach] input[type=file]");
        if (await input.CountAsync() == 0)
        {
            throw new InvalidOperationException("This chat doesn't take files; turn AllowAttachments on.");
        }

        if (await input.IsDisabledAsync())
        {
            throw new InvalidOperationException("This chat is still sending; attach once OnSend has run.");
        }

        await Commit.CountedAsync(input, "data-file-commits", async () =>
        {
            await choose(input);
            return true;
        });
    }

    private async Task<ILocator> BoxAsync()
    {
        await Ready.FoundAsync(Element);
        var input = Element.Locator(":scope > [data-part=composer] > [data-part=input]");
        return await input.CountAsync() > 0 ? input
            : throw new InvalidOperationException("This chat has no composer; turn ShowComposer on.");
    }

    private async Task<ILocator> ComposerAsync()
    {
        var input = await BoxAsync();
        if (await input.IsDisabledAsync())
        {
            throw new InvalidOperationException("This chat is disabled.");
        }

        // Enter sends only once the script has attached, which data-ready marks.
        await Ready.MarkedAsync(Element);
        return input;
    }
}
