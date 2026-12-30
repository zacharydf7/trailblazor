using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbCommandPalette</c>, found by its label.</summary>
public sealed class TbCommandPaletteDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbCommandPaletteDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_find, _findAll) = (find, findAll);

    /// <summary>The palette's dialog, while it's open.</summary>
    public IElement Element => Open().Closest("dialog")!;

    /// <summary>Whether the palette is open.</summary>
    public bool IsOpen => SearchBox() is not null;

    /// <summary>Opens the palette as its shortcut, such as Ctrl+K, does. For an open palette it does nothing, since
    /// pressing the shortcut again would close it. Throws for a palette with no shortcut; click the app's own button
    /// instead.</summary>
    public async Task OpenAsync()
    {
        var marker = _find();
        if (!marker.HasAttribute("data-shortcut"))
        {
            throw new InvalidOperationException(
                "This command palette has no shortcut; open it with the app's own button.");
        }

        if (!IsOpen)
        {
            await marker.QuerySelector("[data-part=hotkey]")!.TriggerEventAsync("ontbhotkey", EventArgs.Empty);
        }
    }

    /// <summary>The names of the commands it shows, in order.</summary>
    public IReadOnlyList<string> Results => [.. Listbox().QuerySelectorAll("[data-part=option]").Select(NameOf)];

    /// <summary>Types this text in the search box, as the user does, so the list shows what matches, and waits for the
    /// results of the palette's <c>Search</c>, if it has one. The search starts once <c>DebounceDelay</c> has passed on
    /// the app's <c>TimeProvider</c>. With a <c>FakeTimeProvider</c>, call this without awaiting it, advance the clock
    /// by the delay, then await the task.</summary>
    public async Task SearchAsync(string text) => await Open().InputAsync(new ChangeEventArgs { Value = text });

    /// <summary>Runs the command with this name, as clicking it does, and returns once the app's <c>OnChoose</c> has
    /// run. A command drawn by an <c>ItemTemplate</c> can also be found by its <c>ItemText</c>. Throws for a closed
    /// palette, or a command it doesn't show or that is disabled.</summary>
    public async Task ChooseAsync(string name)
    {
        var option = Choices.Named([.. Listbox().QuerySelectorAll("[data-part=option]")], name, NameOf);
        if (option.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The command \"{name}\" is disabled.");
        }

        await option.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // A component inside a template can have a label part of its own, so only the palette's own label counts.
    private static string NameOf(IElement option) => Choices.NameOf(option.Children
        .FirstOrDefault(child => child.ClassList.Contains("tb-command-palette__text"))?.Children
        .FirstOrDefault(child => child.GetAttribute("data-part") == "label") ?? option);

    private IElement? SearchBox()
    {
        var label = _find().GetAttribute("data-command-palette");
        return _findAll(".tb-command-palette__input")
            .SingleOrDefault(input => input.GetAttribute("aria-label") == label);
    }

    private IElement Open() => SearchBox() ?? throw new InvalidOperationException(
        "The command palette is closed; open it as the app does, such as with its button.");

    private IElement Listbox() => _findAll($"[id='{Open().GetAttribute("aria-controls")}']").Single();
}
