namespace Trailblazor;

/// <summary>What the chart's <c>TooltipText</c> gets for one point of a <see cref="TbChart{TItem}"/>, or one slice
/// of a <see cref="TbPieChart{TItem}"/>, to write the tooltip's text from.</summary>
/// <param name="Item">The item the point belongs to.</param>
/// <param name="X">What the item's <see cref="TbChart{TItem}.X"/>, or a slice's
/// <see cref="TbPieChart{TItem}.Label"/>, returns for it, before the chart writes it as text.</param>
/// <param name="Place">The item's place as the chart writes it, in the tooltip's heading and the data table, or a
/// slice's label.</param>
/// <param name="Series">The <see cref="TbChartSeries{TItem}.Name"/> of the series the point belongs to, or for a
/// series with a <see cref="TbChartSeries{TItem}.SplitBy"/> its value's name, or a slice's label.</param>
/// <param name="Value">The item's value in that series.</param>
/// <param name="Text">The value as the tooltip writes it without <c>TooltipText</c>: as the data table writes it,
/// and on a pie chart with its share, as "260 (33%)".</param>
public sealed record ChartTooltipContext<TItem>(TItem Item, object? X, string Place, string Series, double Value,
    string Text);
