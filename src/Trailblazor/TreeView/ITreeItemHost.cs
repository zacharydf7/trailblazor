using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// What a TbTreeItem needs from its tree, whatever the tree's key type, so items written as markup take one type.
internal interface ITreeItemHost<TItem>
{
    int InitialExpandDepth { get; }

    TreeViewClasses? Classes { get; }

    object KeyOf(TItem item);

    void AddItem(TbTreeItem<TItem> item, TbTreeItem<TItem>? parent);

    void RemoveItem(TbTreeItem<TItem> item, TbTreeItem<TItem>? parent);

    void ItemChanged();

    RenderFragment? RowOf(TbTreeItem<TItem> item);

    bool IsOpen(TbTreeItem<TItem> item);

    bool HasCheck(TbTreeItem<TItem> item);

    bool DrawsItsRow(TbTreeItem<TItem> item);

    Task SetExpandedAsync(TbTreeItem<TItem> item, bool open);
}
