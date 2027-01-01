using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbChat</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbChatDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbChatDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The chat.</summary>
    public IElement Element => _find();

    /// <summary>Each message, oldest first, as its author's name and its text, such as <c>"Robin: Meet at nine"</c>.
    /// </summary>
    public IReadOnlyList<string> Messages => [.. _find()
        .QuerySelectorAll(":scope > [data-part=messages] > [data-part=message]")
        .Select(message => $"{message.QuerySelector("[data-part=author]")!.TextContent.Trim()}: "
            + BodyText(message.QuerySelector("[data-part=body]")!))];

    // A Markdown message's blocks, one to a line, as screen readers hear it.
    private static string BodyText(IElement body)
    {
        if (!body.ClassList.Contains("tb-chat__body--markdown"))
        {
            return body.TextContent.Trim();
        }

        var text = new System.Text.StringBuilder();
        IElement? block = null;
        foreach (var node in body.Descendants())
        {
            if (node is IElement { LocalName: "br" })
            {
                text.Append('\n');
            }
            else if (node is IText piece)
            {
                var at = piece.ParentElement?.Closest("p, h1, h2, h3, li, pre, th, td, blockquote");
                text.Append(text.Length > 0 && at != block ? "\n" : "").Append(piece.Data);
                block = at;
            }
        }

        return text.ToString().Replace('\u00A0', ' ').Trim();
    }

    /// <summary>Who the chat says is typing, such as <c>"Robin is typing…"</c>, or null when no one is.</summary>
    public string? Typing => _find().QuerySelector(":scope > [data-part=typing]")?.TextContent.Trim();

    /// <summary>The newest message with this text, such as to find a button of the app's
    /// <c>MessageEndTemplate</c> in it. Throws when no message has the text.</summary>
    public IElement Message(string text) => _find()
        .QuerySelectorAll(":scope > [data-part=messages] > [data-part=message]")
        .LastOrDefault(message => BodyText(message.QuerySelector("[data-part=body]")!) == text)
        ?? throw new InvalidOperationException($"This chat has no message \"{text}\".");

    /// <summary>The text in the box. A chat without its composer throws.</summary>
    public string Draft => Box().GetAttribute("value") ?? "";

    /// <summary>Types the text in the box in place of what it holds, without sending it, which raises
    /// <c>DraftChanged</c>. A chat without its composer, or with <c>Disabled</c> set, throws.</summary>
    public async Task TypeAsync(string text) =>
        await Composer().QuerySelector(":scope > [data-part=input]")!.InputAsync(new ChangeEventArgs { Value = text });

    /// <summary>Types the text in the box and sends it, as pressing Enter does, which raises <c>OnSend</c>. A chat
    /// without its composer, or with <c>Disabled</c> set, throws.</summary>
    public async Task SendAsync(string text)
    {
        await TypeAsync(text);
        await Composer().SubmitAsync();
    }

    /// <summary>Picks the suggestion with this text, which raises <c>OnSuggestion</c> or sends it. A chat without that
    /// suggestion throws, and so does one without its composer, which shows the suggestions, or with <c>Disabled</c>
    /// set, and a pick while the suggestions wait.</summary>
    public async Task ChooseSuggestionAsync(string suggestion)
    {
        Composer();
        var button = _find().QuerySelectorAll(":scope > [data-part=suggestions] [data-part=suggestion]")
            .FirstOrDefault(button => Choices.NameOf(button) == suggestion)
            ?? throw new InvalidOperationException($"This chat has no suggestion \"{suggestion}\".");
        if (button.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException("The suggestions wait while a message is being sent or Stop shows.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Presses the Retry button under the newest message with this text, which raises <c>OnRetry</c>. A
    /// message that hasn't failed, a chat without <c>OnRetry</c>, or one with <c>Disabled</c> set throws.</summary>
    public async Task RetryAsync(string text)
    {
        var retry = Message(text).QuerySelector("[data-part=retry]")
            ?? throw new InvalidOperationException($"The message \"{text}\" shows no Retry button: it hasn't failed, or "
                + "the chat has no OnRetry.");
        if (retry.HasAttribute("disabled"))
        {
            throw new InvalidOperationException("This chat is disabled.");
        }

        await retry.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Loads older messages, as scrolling to the top of the messages does, which raises <c>OnLoadOlder</c>, and
    /// waits until it has run. While a load runs, it raises no second one. A chat without <c>HasOlder</c> or
    /// <c>OnLoadOlder</c> throws.</summary>
    public async Task LoadOlderAsync()
    {
        var feed = _find().QuerySelector(":scope > [data-part=messages]")!;
        if (!feed.HasAttribute("data-older"))
        {
            throw new InvalidOperationException("This chat has no older messages to load: HasOlder is off, or it has no "
                + "OnLoadOlder.");
        }

        var events = _scripts.Chat(feed.Id!);
        await _scripts.InvokeAsync(events.OnLoadOlder);
    }

    /// <summary>Presses Stop, which raises <c>OnStop</c>. The send button turns into Stop only while a message is
    /// streaming and the chat has <c>OnStop</c>, so otherwise this throws, as it does for a chat without its composer
    /// or with <c>Disabled</c> set.</summary>
    public async Task StopAsync()
    {
        var stop = Composer().QuerySelector("[data-part=send][data-stop]")
            ?? throw new InvalidOperationException("The chat shows no Stop button: no message is streaming, or it has "
                + "no OnStop.");
        await stop.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>The names of the files chosen to go with the next message, in order.</summary>
    public IReadOnlyList<string> Attachments =>
        [.. _find().QuerySelectorAll(":scope > [data-part=composer] > [data-part=chosen] [data-part=label]")
            .Select(name => name.TextContent.Trim())];

    /// <summary>Why files of the last choice were left out, such as "photo.png is larger than 512 KB.", in the order
    /// shown.</summary>
    public IReadOnlyList<string> Rejected =>
        [.. _find().QuerySelectorAll(":scope > [data-part=composer] > [data-part=rejected] > *")
            .Select(reason => reason.TextContent.Trim())];

    /// <summary>Chooses the files at these paths with the attach button, to go with the next message. A file past one
    /// of the chat's limits is left out, and <see cref="Rejected"/> says why. A chat without its composer or
    /// <c>AllowAttachments</c>, with <c>Disabled</c> set, or still waiting on <c>OnSend</c>, throws.</summary>
    public async Task AttachAsync(params string[] paths)
    {
        ArgumentOutOfRangeException.ThrowIfZero(paths.Length, nameof(paths));
        await ChosenFiles.ChooseAsync(Files(), TbFileUploadDriver.FromPaths(paths));
    }

    /// <summary>Chooses files made in the test, such as <c>InputFileContent.CreateFromText("Day one", "route.txt")</c>,
    /// to go with the next message. Throws as the paths overload does.</summary>
    public async Task AttachAsync(params InputFileContent[] files)
    {
        ArgumentOutOfRangeException.ThrowIfZero(files.Length, nameof(files));
        await ChosenFiles.ChooseAsync(Files(), files);
    }

    private IElement Box() => _find().QuerySelector(":scope > [data-part=composer] > [data-part=input]")
        ?? throw new InvalidOperationException("This chat has no composer; turn ShowComposer on.");

    private IElement Composer() => Box().HasAttribute("disabled")
        ? throw new InvalidOperationException("This chat is disabled.")
        : _find().QuerySelector(":scope > [data-part=composer]")!;

    private IRenderedComponent<InputFile> Files()
    {
        var input = Composer().QuerySelector("[data-part=attach] input[type=file]")
            ?? throw new InvalidOperationException("This chat doesn't take files; turn AllowAttachments on.");
        return input.HasAttribute("disabled")
            ? throw new InvalidOperationException("This chat is still sending; attach once OnSend has run.")
            : _scripts.InputFile(input.Id!);
    }
}
