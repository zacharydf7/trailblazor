namespace Trailblazor.Testing.Playwright;

/// <summary>A row of a <c>TbHotkeysHelp</c>: a hotkey, or keys an entry lists.</summary>
/// <param name="Group">The heading the row is under.</param>
/// <param name="Keys">The row's keys, written as a hotkey's <c>Keys</c> are, with alternates one space apart, such
/// as <c>"E Ctrl+E"</c>.</param>
/// <param name="Description">What the keys do.</param>
public sealed record HotkeyInfo(string Group, string Keys, string Description);
