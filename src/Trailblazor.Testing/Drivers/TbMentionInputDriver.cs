using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

/// <summary>A <c>TbMentionInput</c>, found by its label.</summary>
public sealed class TbMentionInputDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbMentionInputDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll,
        ScriptCalls scripts) : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The text the field shows.</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>The names of the suggestions for the mention being typed, in order.</summary>
    public IReadOnlyList<string> Suggestions => [.. Options().Select(Choices.NameOf)];

    /// <summary>Types this text, as a user does with the caret at its end. When it ends with a trigger and the start of
    /// a mention, such as <c>"Thanks @an"</c>, this waits for the suggestions. A read-only or disabled field throws.
    /// </summary>
    public async Task TypeAsync(string text)
    {
        Typing.ThrowIfLocked(_find(), "text");
        await _find().InputAsync(new ChangeEventArgs { Value = text });
        var query = QueryAt(text);
        var events = _scripts.MentionInput(_find());
        var number = ResultsFor() + 1;
        await _scripts.InvokeAsync(() => events.OnQuery(query?.Trigger, query?.Text ?? "", number));
    }

    /// <summary>Chooses the suggestion with this name for the mention being typed, as clicking it does: the trigger and
    /// the text after it become the trigger, the suggestion's text and a space. Type the start of the mention first
    /// with <see cref="TypeAsync"/>. A suggestion drawn by an <c>ItemTemplate</c> can also be found by its item's
    /// text.</summary>
    public async Task ChooseAsync(string suggestion)
    {
        var text = Text ?? "";
        var query = QueryAt(text) ?? throw new InvalidOperationException(
            "No mention is being typed; type a trigger and the start of the mention with TypeAsync first.");
        var options = Options().ToList();
        var option = Choices.Named(options, suggestion);
        var events = _scripts.MentionInput(_find());
        var resultsFor = ResultsFor();
        await _scripts.InvokeAsync(() => events.OnChosen(options.IndexOf(option), resultsFor));
        var start = text.Length - query.Text.Length - query.Trigger.Length;
        await _find().InputAsync(new ChangeEventArgs { Value = $"{text[..start]}{option.GetAttribute("data-insert")} " });
    }

    // The number of the query the suggestions answer, which the script numbers as it asks.
    private int ResultsFor() => int.Parse(_findAll($"[id='{_find().GetAttribute("aria-controls")}']")[0]
        .GetAttribute("data-results-for")!, CultureInfo.InvariantCulture);

    private MentionQuery? QueryAt(string text) =>
        Typing.MentionAt(text, _find().GetAttribute("data-triggers") ?? "@");

    private IEnumerable<IElement> Options() =>
        _findAll($"[id='{_find().GetAttribute("aria-controls")}'] [role=option][data-part=option]");
}
