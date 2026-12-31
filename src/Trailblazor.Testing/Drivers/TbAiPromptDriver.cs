using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbAiPrompt</c>, found by its <c>Label</c>. Responses are newest first, so index 0 is the latest. An
/// inline prompt has one at most, its suggestion.</summary>
public sealed class TbAiPromptDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbAiPromptDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The AI prompt.</summary>
    public IElement Element => _find();

    /// <summary>Each response's text, newest first.</summary>
    public IReadOnlyList<string> Responses => [.. Outputs().Select(output =>
        output.QuerySelector("[data-part=text]")!.TextContent.Trim())];

    /// <summary>Each response's status, newest first.</summary>
    public IReadOnlyList<AiPromptStatus> Statuses => [.. Outputs().Select(output =>
        Enum.Parse<AiPromptStatus>(output.GetAttribute("data-status")!, ignoreCase: true))];

    /// <summary>Whether an inline prompt is open.</summary>
    public bool IsOpen => _find().HasAttribute("data-open");

    /// <summary>The text an inline prompt works on, as it shows beside the suggestion, or an empty string before
    /// there's a suggestion or when the text is empty.</summary>
    public string Original => _find().QuerySelector("[data-part=original]")?.TextContent ?? "";

    /// <summary>Opens an inline prompt over its field's text, as pressing its button does. An open one is left as it
    /// is. A prompt that isn't inline throws, and so does one whose button is off, because the prompt or its field is
    /// disabled or read-only, or because the editor it's in shows its preview or HTML source.</summary>
    public async Task OpenAsync()
    {
        var prompt = _find();
        var trigger = prompt.ParentElement?.QuerySelector($"[aria-controls='{prompt.Id}'][data-part=trigger]")
            ?? throw new InvalidOperationException("This AI prompt isn't inline; only an inline prompt opens.");
        if (trigger.HasAttribute("disabled"))
        {
            throw new InvalidOperationException(
                "This AI prompt's button is off: the prompt, or the field it's in, is disabled or read-only, or the "
                    + "editor it's in shows its preview or HTML source.");
        }

        if (!prompt.HasAttribute("data-open"))
        {
            await trigger.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Puts an inline prompt's suggestion in place of the text it works on, and closes the prompt. A prompt
    /// with no suggestion, one still generating, or one whose field is disabled or read-only, throws.</summary>
    public Task AcceptAsync() => DecideAsync("accept", "Accept");

    /// <summary>Closes an inline prompt and leaves the text as it was. A prompt with no suggestion throws.</summary>
    public Task RejectAsync() => DecideAsync("reject", "Reject");

    /// <summary>Types the prompt in the box and generates, as pressing Enter does. A disabled prompt, a closed inline
    /// one, or one still generating, throws.</summary>
    public async Task PromptAsync(string prompt)
    {
        var composer = Composer();
        await composer.QuerySelector("[data-part=input]")!.InputAsync(new ChangeEventArgs { Value = prompt });
        // An inline prompt has no form of its own; Enter presses its generate button.
        if (composer.LocalName == "form")
        {
            await composer.SubmitAsync();
        }
        else
        {
            await composer.QuerySelector("[data-part=generate]")!.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Clicks the suggestion with this text, which puts it in the box. A prompt without it throws.</summary>
    public async Task ChooseSuggestionAsync(string suggestion)
    {
        var button = Composer().QuerySelectorAll("[data-part=suggestion]")
            .FirstOrDefault(button => Choices.NameOf(button) == suggestion)
            ?? throw new InvalidOperationException($"This AI prompt has no suggestion \"{suggestion}\".");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Stops the response that's generating, as Escape does. A prompt with nothing generating throws.
    /// </summary>
    public async Task StopAsync()
    {
        var prompt = _find();
        if (!prompt.HasAttribute("data-generating"))
        {
            throw new InvalidOperationException("Nothing is generating in this AI prompt.");
        }

        await prompt.QuerySelector(":scope > [data-part=composer] [data-part=generate]")!
            .ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Copies a response's text, which the kit's <see cref="FakeBrowserService"/> records, and returns it,
    /// or null when nothing was copied or the app registered its own <c>IBrowserService</c>. A response with no text
    /// yet throws.</summary>
    public Task<string?> CopyAsync(int index = 0) => _scripts.CopiedByAsync(() => PressAsync(index, "copy", "Copy"));

    /// <summary>Generates a response again for its prompt. A prompt that's disabled or still generating throws.
    /// </summary>
    public Task RetryAsync(int index = 0) => PressAsync(index, "retry", "Retry");

    /// <summary>Inserts a response, which raises <c>OnInsert</c>. A prompt without <c>OnInsert</c> or that's disabled,
    /// or a response with no text yet, throws.</summary>
    public Task InsertAsync(int index = 0) => PressAsync(index, "insert", "Insert");

    private List<IElement> Outputs() =>
        [.. _find().QuerySelectorAll(":scope > [data-part=outputs] > [data-part=output]")];

    private async Task DecideAsync(string part, string name)
    {
        var button = (IsOpen ? Outputs().FirstOrDefault()?.QuerySelector($"[data-part={part}]") : null)
            ?? throw new InvalidOperationException($"This AI prompt has no suggestion to {name.ToLowerInvariant()}.");
        if (button.HasAttribute("disabled"))
        {
            throw new InvalidOperationException(
                $"{name} is off: the suggestion has no text yet, the prompt is disabled or generating, or its field "
                + "is disabled or read-only.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement Composer()
    {
        var prompt = _find();
        if (prompt.HasAttribute("popover") && !prompt.HasAttribute("data-open"))
        {
            throw new InvalidOperationException("This AI prompt is closed; open it with OpenAsync first.");
        }

        var composer = prompt.QuerySelector(":scope > [data-part=composer]")!;
        if (composer.QuerySelector("[data-part=input]")!.HasAttribute("disabled"))
        {
            throw new InvalidOperationException("This AI prompt is disabled.");
        }

        return prompt.HasAttribute("data-generating")
            ? throw new InvalidOperationException("This AI prompt is still generating; stop it or let it finish.")
            : composer;
    }

    private async Task PressAsync(int index, string part, string name)
    {
        var outputs = Outputs();
        if (index < 0 || index >= outputs.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index,
                $"There's no response at index {index}; this AI prompt has {outputs.Count}.");
        }

        var button = outputs[index].QuerySelector($"[data-part={part}]")
            ?? throw new InvalidOperationException("This AI prompt has no Insert; set OnInsert.");
        if (button.HasAttribute("disabled"))
        {
            throw new InvalidOperationException(
                $"{name} is off for this response: it has no text yet, or the prompt is disabled or generating.");
        }

        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}
