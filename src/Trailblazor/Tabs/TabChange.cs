namespace Trailblazor;

/// <summary>A change of the selected tab that <see cref="TbTabs.CanChange"/> is asked about.</summary>
/// <param name="FromIndex">The selected tab's position, or -1 when none is selected.</param>
/// <param name="ToIndex">The position of the tab the user chose.</param>
/// <param name="FromKey">The selected tab's <see cref="TbTab.Key"/>, if it has one.</param>
/// <param name="ToKey">The <see cref="TbTab.Key"/> of the tab the user chose, if it has one.</param>
public sealed record TabChange(int FromIndex, int ToIndex, string? FromKey, string? ToKey);
