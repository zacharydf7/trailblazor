using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor.Benchmarks;

// A data grid of hikes, with every column sortable, filterable and groupable.
public static class HikeGrid
{
    private static readonly RenderFragment Columns = builder =>
    {
        Column(builder, hike => hike.Trail);
        Column(builder, hike => hike.Region);
        Column(builder, hike => hike.Miles);
        Column(builder, hike => hike.Date);
    };

    public static Dictionary<string, object?> Parameters(List<Hike> hikes) => new()
    {
        [nameof(TbDataGrid<Hike>.Items)] = hikes,
        [nameof(TbDataGrid<Hike>.AriaLabel)] = "Hikes",
        [nameof(TbDataGrid<Hike>.KeySelector)] = (Func<Hike, object>)(hike => hike.Id),
        [nameof(TbDataGrid<Hike>.ChildContent)] = Columns,
    };

    private static void Column(RenderTreeBuilder builder, Expression<Func<Hike, object?>> field)
    {
        builder.OpenComponent<TbColumn<Hike, object?>>(0);
        builder.AddComponentParameter(1, nameof(TbColumn<Hike, object?>.Field), field);
        builder.AddComponentParameter(2, nameof(TbColumn<Hike, object?>.Sortable), true);
        builder.AddComponentParameter(3, nameof(TbColumn<Hike, object?>.Filterable), true);
        builder.AddComponentParameter(4, nameof(TbColumn<Hike, object?>.Groupable), true);
        builder.CloseComponent();
    }
}
