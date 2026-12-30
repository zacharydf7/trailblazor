using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbCascader</c>, found by its label. Its choices are named by their text.</summary>
public sealed class TbCascaderDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbCascaderDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
        : base(find) => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The text the field shows: the chosen path, what was typed, or the text of a value that no choice
    /// has.</summary>
    public string? Text => _find().GetAttribute("value");

    /// <summary>The paths that match what was typed, as the field shows them.</summary>
    public IReadOnlyList<string> Results => [.. Popup().QuerySelectorAll("[data-part=results] [data-part=option]")
        .Select(Choices.NameOf)];

    /// <summary>Chooses a path a level at a time, as a user clicks through the lists: the choice with each text in
    /// turn, such as <c>ChooseAsync("Canada", "Ontario", "Toronto")</c>. The lists open first, as with
    /// <see cref="OpenAsync"/>, and close once the end of a path is chosen. Throws when a level has no such choice, or
    /// it is disabled.</summary>
    public async Task ChooseAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        await OpenAsync();
        for (var level = 0; level < path.Length; level++)
        {
            var choice = Popup().QuerySelectorAll($"[data-part=column][data-level='{level}'] [data-part=option]")
                .FirstOrDefault(option => option.QuerySelector(".tb-cascader__text") is { } text
                    && Choices.NameOf(text) == path[level])
                ?? throw new InvalidOperationException($"Level {level + 1} has no choice \"{path[level]}\".");
            if (choice.GetAttribute("aria-disabled") == "true")
            {
                throw new InvalidOperationException($"\"{path[level]}\" is disabled.");
            }

            if (choice.HasAttribute("data-more"))
            {
                await choice.ClickAsync(new MouseEventArgs { Detail = 1 });
            }
            else
            {
                await PickAsync(choice);
            }
        }
    }

    /// <summary>Whether the lists are open.</summary>
    public bool IsOpen => _find().HasAttribute("data-open");

    /// <summary>Opens the lists, as a click on the field does, and the app's <c>OpenChanged</c> runs. Open lists are
    /// left as they are. A disabled or read-only field throws, and so does one on a static page.</summary>
    public async Task OpenAsync()
    {
        var input = _find();
        if (input.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("A cascader on a static page is a plain input that posts with its "
                + "form; render it on an interactive page to choose.");
        }

        Choices.ThrowIfLocked(input);
        await SetOpenAsync(true);
    }

    /// <summary>Closes the lists, as pressing Escape does, and the app's <c>OpenChanged</c> runs. Closed lists are left
    /// as they are.</summary>
    public Task CloseAsync() => SetOpenAsync(false);

    /// <summary>Clears the field with its clear button, as a user does. A field that isn't <c>Clearable</c>, shows no
    /// text, or is read-only or disabled has no clear button, so this throws.</summary>
    public async Task ClearAsync()
    {
        var clear = _find().Closest(".tb-field")?.QuerySelector("[data-part=clear]") ?? throw new
            InvalidOperationException("The field has no clear button; make it Clearable, choose a path first, and leave "
                + "it editable.");
        await clear.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Types the text, as a user does, which opens the lists and searches every level for paths that hold it;
    /// read them with <see cref="Results"/>.</summary>
    public async Task SearchAsync(string text)
    {
        await OpenAsync();
        await _find().InputAsync(new ChangeEventArgs { Value = text });
    }

    /// <summary>Types the text, then chooses the matching path shown as <paramref name="result"/>, such as
    /// <c>"Canada / Ontario / Toronto"</c>. Throws when no such path matches.</summary>
    public async Task ChooseResultAsync(string text, string result)
    {
        await SearchAsync(text);
        await PickAsync(Choices.Named([.. Popup().QuerySelectorAll("[data-part=results] [data-part=option]")], result));
    }

    // The lists close with the choice, and report it even when the choice takes the cascader away or replaces it.
    private async Task PickAsync(IElement choice)
    {
        var events = _scripts.Cascader(_find().Id);
        await choice.ClickAsync(new MouseEventArgs { Detail = 1 });
        await _scripts.InvokeAsync(() => events.OnToggle(false));
    }

    private async Task SetOpenAsync(bool open)
    {
        if (IsOpen != open)
        {
            var events = _scripts.Cascader(_find().Id);
            await _scripts.InvokeAsync(() => events.OnToggle(open));
        }
    }

    // The text box controls one of the popup's lists.
    private IElement Popup() =>
        _findAll($"#{_find().GetAttribute("aria-controls")}").Single().Closest("[data-part=popup]")!;
}
