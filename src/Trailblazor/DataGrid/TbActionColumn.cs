namespace Trailblazor;

/// <summary>A column of a <see cref="TbDataGrid{TItem}"/> that shows each row's actions, its
/// <see cref="TbRowAction{TItem}"/>s, as small buttons on one line. Those that don't fit move into a menu, named for the
/// row, at the end of the row's actions. The column measures its actions once for all its rows, and each row fits the
/// actions it shows, so one a row hides takes no room. Each row's actions are one Tab stop, with the arrow keys moving
/// between them. It needs an <c>Id</c> or a <c>Title</c> to name it, and draws its own cells and header, so it takes no
/// <c>CellTemplate</c> or <c>Header</c>.</summary>
public sealed partial class TbActionColumn<TItem>;
