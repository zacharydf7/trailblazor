namespace Trailblazor;

/// <summary>A move of a tab that the user asked for in tabs with <see cref="TbTabs.Reorderable"/>, by dragging it, with
/// the keyboard or from the tab's menu. The tabs don't move it themselves; the app moves it in the list they're rendered
/// from, as <see cref="ApplyTo{TItem}"/> does.</summary>
/// <param name="From">The tab's position before the move, counting from 0.</param>
/// <param name="To">The position it ends up at, once the move is made.</param>
/// <param name="Key">The tab's <see cref="TbTab.Key"/>, if it has one.</param>
public sealed record TabMove(int From, int To, string? Key)
{
    /// <summary>Makes the move in <paramref name="items"/>, the list the tabs are rendered from, in their
    /// order.</summary>
    public void ApplyTo<TItem>(IList<TItem> items)
    {
        var item = items[From];
        items.RemoveAt(From);
        items.Insert(To, item);
    }
}
