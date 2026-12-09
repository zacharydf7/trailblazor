using AngleSharp.Dom;
using Bunit;

namespace Trailblazor.Testing;

/// <summary>An open <c>TbHotkeysHelp</c>.</summary>
public sealed class TbHotkeysHelpDriver
{
    private readonly Func<IElement> _find;

    internal TbHotkeysHelpDriver(Func<IElement> find) => _find = find;

    /// <summary>The help's dialog, while it's open.</summary>
    public IElement Element => _find();

    /// <summary>What the help lists, in its order: each row's group, its keys and their alternates, and what they do.
    /// The keys are written as a hotkey's <c>Keys</c> are, with alternates one space apart, such as
    /// <c>"E Ctrl+E"</c>.</summary>
    public IReadOnlyList<HotkeyInfo> Hotkeys => [.. _find().QuerySelectorAll("[data-part=group]").SelectMany(group =>
        group.QuerySelectorAll("[data-part=row]").Select(row => new HotkeyInfo(
            group.QuerySelector("caption")!.TextContent.Trim(),
            string.Join(' ', row.QuerySelectorAll("kbd[data-keys]").Select(key => key.GetAttribute("data-keys"))),
            row.QuerySelectorAll("td")[1].TextContent.Trim())))];
}
