using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbCommandPalette</c>, found by its label, or the only one in the scope.</summary>
public sealed class TbCommandPaletteLocator(ILocator scope, string? name)
{
    private ILocator Marker => name is null ? scope.Locator("[data-command-palette]")
        : scope.Locator($"[data-command-palette=\"{name.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"]");

    private ILocator Search => name is null ? Scope.Document(scope).Locator(".tb-command-palette__input")
        : Scope.Document(scope).GetByRole(AriaRole.Combobox, new() { Name = name, Exact = true });

    private ILocator Listbox => name is null ? Scope.Document(scope).Locator(".tb-command-palette__listbox")
        : Scope.Document(scope).GetByRole(AriaRole.Listbox, new() { Name = name, Exact = true });

    /// <summary>The palette's dialog, while it's open.</summary>
    public ILocator Element => Search.Locator("xpath=ancestor::dialog[1]");

    /// <summary>Whether the palette is open.</summary>
    public Task<bool> IsOpenAsync() => Search.IsVisibleAsync();

    /// <summary>Presses the palette's shortcut, such as Ctrl+K, and waits until the app's <c>OpenChanged</c> has
    /// finished, its search box has focus and its keys work. For an open palette it only waits for the keys, since
    /// pressing the shortcut again would close it. Throws for a palette with no shortcut; click the app's own button
    /// instead.</summary>
    public async Task OpenAsync()
    {
        if (await Marker.GetAttributeAsync("data-shortcut") is null)
        {
            throw new InvalidOperationException(
                "This command palette has no shortcut; open it with the app's own button.");
        }

        if (await IsOpenAsync())
        {
            await Assertions.Expect(Search).ToHaveAttributeAsync("data-ready", "");
            return;
        }

        // The app can change the shortcut as the page turns interactive, so it's read again once a hotkey is ready,
        // and the helper waits for that shortcut's hotkey.
        var hotkey = Marker.Locator("[data-part=hotkey]");
        await Assertions.Expect(hotkey).ToHaveAttributeAsync("data-ready", new Regex("."));
        var shortcut = (await Marker.GetAttributeAsync("data-shortcut"))!;
        await Assertions.Expect(hotkey).ToHaveAttributeAsync("data-ready", shortcut);
        var presses = await hotkey.GetAttributeAsync("data-commits");
        await scope.Page.Keyboard.PressAsync(string.Join('+', shortcut.Split('+').Select(KeyOf)));
        // The hotkey counts its press once the app's OpenChanged has finished. Commit's waits would end as the
        // palette's own dialog opens, so this one waits on the count alone.
        if (int.TryParse(presses, out var count))
        {
            await Assertions.Expect(hotkey).ToHaveAttributeAsync("data-commits", $"{count + 1}");
        }

        await Assertions.Expect(Search).ToBeFocusedAsync();
        await Assertions.Expect(Search).ToHaveAttributeAsync("data-ready", "");
    }

    /// <summary>Types this text in the open palette's search box, as the user does, and waits until the results are
    /// for it, those of the palette's <c>Search</c> included.</summary>
    public async Task SearchAsync(string text)
    {
        await Search.FillAsync(text);
        await Assertions.Expect(Listbox).ToHaveAttributeAsync("data-query", text);
        await Assertions.Expect(Listbox).Not.ToHaveAttributeAsync("aria-busy", "true");
    }

    /// <summary>The names of the commands the open palette shows, in order: each one's text, or with an
    /// <c>ItemTemplate</c>, all it shows.</summary>
    public async Task<IReadOnlyList<string>> ResultsAsync() => [.. (await OptionsAsync()).Select(option => option[0]!)];

    // Each command's name and its item's text, which only a templated one has.
    private Task<string?[][]> OptionsAsync() => Listbox.EvaluateAsync<string?[][]>($$"""
        listbox => [...listbox.querySelectorAll('[data-part=option]')]
            .map(option => [({{Lookup.Name}})(
                option.querySelector(':scope > .tb-command-palette__text > [data-part=label]') ?? option),
                option.dataset.text ?? null])
        """);

    /// <summary>Clicks the command with this name in the open palette and waits until the app's <c>OnChoose</c> has
    /// run. A command drawn by an <c>ItemTemplate</c> can also be found by its <c>ItemText</c>. Throws for a command it
    /// doesn't show, that shares its name with another or that is disabled.</summary>
    public async Task ChooseAsync(string command)
    {
        var options = await OptionsAsync();
        var named = Places(0);
        var places = named.Count > 0 ? named : Places(1);
        var option = Listbox.Locator("[data-part=option]").Nth(places switch
        {
            [var only] => only,
            [] => throw Choices.NoOption(command, NamesAt(Enumerable.Range(0, options.Length))),
            _ when named.Count > 0 => throw new InvalidOperationException(
                $"{places.Count} options read \"{command}\"; give each option a name of its own."),
            _ => throw Choices.SameText(command, NamesAt(places)),
        });

        List<int> Places(int part) =>
            [.. Enumerable.Range(0, options.Length).Where(at => options[at][part] == command)];
        List<string> NamesAt(IEnumerable<int> chosen) => [.. chosen.Select(at => options[at][0]!)];

        if (await option.GetAttributeAsync("aria-disabled") == "true")
        {
            throw new InvalidOperationException($"The command \"{command}\" is disabled.");
        }

        await Commit.WaitAsync(Marker, async () =>
        {
            await option.ClickAsync();
            return true;
        });
    }

    // Mod is ⌘ on Apple devices and Ctrl elsewhere, which Playwright calls ControlOrMeta. The palette ignores the
    // names' case.
    private static string KeyOf(string key) => key.Trim().ToLowerInvariant() switch
    {
        "mod" => "ControlOrMeta",
        "ctrl" => "Control",
        "alt" => "Alt",
        "shift" => "Shift",
        "meta" => "Meta",
        var other => other.Length == 1 ? other.ToUpperInvariant() : key.Trim(),
    };
}
