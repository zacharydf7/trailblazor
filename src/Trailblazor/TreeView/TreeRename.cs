namespace Trailblazor;

/// <summary>A new name the user gave a row of a <see cref="TbTreeView{TItem, TKey}"/>, with F2 or after
/// <see cref="TbTreeView{TItem, TKey}.StartRenameAsync"/>. The tree doesn't rename the item; the app does.</summary>
/// <param name="Item">The row's item, as it was before the rename.</param>
/// <param name="Text">The text the user typed, as typed.</param>
public sealed record TreeRename<TItem>(TItem Item, string Text)
{
    /// <summary>Set by an <see cref="TbTreeView{TItem, TKey}.OnRename"/> handler that can't take the name, such as
    /// "A name can't be empty.", to keep the box open showing why. The reason is also read out.</summary>
    public string? Error { get; set; }
}
