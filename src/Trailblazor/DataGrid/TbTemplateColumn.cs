namespace Trailblazor;

/// <summary>A column of a <see cref="TbDataGrid{TItem}"/> that has no field and draws each cell with its
/// <c>CellTemplate</c>. For a row's actions, use a <see cref="TbActionColumn{TItem}"/>. It needs an <c>Id</c> or a
/// <c>Title</c> to name it. It sorts, filters, groups, exports and copies only by the <c>SortBy</c>, <c>FilterBy</c>,
/// <c>GroupBy</c> and <c>ExportBy</c> it's given, and shows a total only from its <c>AggregateBy</c>. A column that
/// shows a field is a <see cref="TbColumn{TItem, TValue}"/>.</summary>
public sealed class TbTemplateColumn<TItem> : TbColumnBase<TItem>
{
    private protected override string MissingKey =>
        $"A {nameof(TbTemplateColumn<>)} needs an {nameof(Id)} or a {nameof(Title)}.";
}
