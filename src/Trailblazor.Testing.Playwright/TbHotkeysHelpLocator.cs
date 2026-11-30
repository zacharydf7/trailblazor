using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>An open <c>TbHotkeysHelp</c>.</summary>
public sealed class TbHotkeysHelpLocator(ILocator scope)
{
    /// <summary>The help's dialog, while it's open, to assert on with <c>Expect</c>, take a screenshot of or check with
    /// axe.</summary>
    public ILocator Element => scope.Locator("dialog.tb-hotkeys-help:not([data-leaving])");

    /// <summary>What the help lists once it is open, in its order: each row's group, its keys and their alternates,
    /// and what they do. The keys are written as a hotkey's <c>Keys</c> are, with alternates one space apart, such as
    /// <c>"E Ctrl+E"</c>.</summary>
    public async Task<IReadOnlyList<HotkeyInfo>> HotkeysAsync()
    {
        var help = Element;
        await Assertions.Expect(help).ToBeVisibleAsync();
        // Each row as its group, then what it does, then its keys.
        var rows = await help.EvaluateAsync<string[][]>("""
            help => [...help.querySelectorAll('[data-part=group]')].flatMap(group =>
                [...group.querySelectorAll('[data-part=row]')].map(row => [
                    group.querySelector('caption').textContent.trim(),
                    row.querySelectorAll('td')[1].textContent.trim(),
                    ...[...row.querySelectorAll('kbd[data-keys]')].map(key => key.dataset.keys),
                ]))
            """);
        return [.. rows.Select(row => new HotkeyInfo(row[0], string.Join(' ', row[2..]), row[1]))];
    }
}
