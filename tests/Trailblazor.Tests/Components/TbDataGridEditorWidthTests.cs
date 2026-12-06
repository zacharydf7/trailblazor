using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor.Tests.Components;

public class TbDataGridEditorWidthTests : BunitContext
{
    public TbDataGridEditorWidthTests()
    {
        this.AddTrailblazor();
    }

    public sealed class Hike
    {
        public int Id { get; set; }

        public string Name { get; set; } = "";

        public DateOnly Day { get; set; }

        public TimeOnly Start { get; set; }

        public DateTime Logged { get; set; }

        public DateTimeOffset Checked { get; set; }
    }

    private static readonly IReadOnlyList<Hike> Hikes = [new() { Id = 1, Name = "Pine Hollow" }];

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(Action<RenderTreeBuilder> columns,
        bool resizable = false, GridEditMode editMode = GridEditMode.Cell, bool virtualize = false) =>
        Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.ResizableColumns, resizable).Add(grid => grid.EditMode, editMode)
            .Add(grid => grid.VirtualizeColumns, virtualize)
            .Add(grid => grid.ChildContent, (RenderFragment)columns.Invoke));

    private static void Column(RenderTreeBuilder builder, Expression<Func<Hike, object?>> field,
        params (string Name, object Value)[] attributes)
    {
        builder.OpenComponent<TbColumn<Hike, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field), field);
        foreach (var (name, value) in attributes)
        {
            builder.AddAttribute(2, name, value);
        }

        builder.CloseComponent();
    }

    private static string? StyleOf(IRenderedComponent<TbDataGrid<Hike>> cut, string column) =>
        cut.Find($"th[data-column={column}]").GetAttribute("style");

    private static readonly (string, object) Editable = (nameof(TbColumn<Hike, object?>.Editable), true);

    // en-US writes its longest date, 12/28/2026, in 10 characters and a time, 10:10 PM, in 8; ko-KR takes 13 for
    // 2026. 12. 28. and 8 for a time with its day-half word.
    [Theory]
    [InlineData("en-US", "calc(10ch + 6rem)", "calc(8ch + 6rem)", "calc(20ch + 9rem)")]
    [InlineData("ko-KR", "calc(13ch + 6rem)", "calc(8ch + 6rem)", "calc(23ch + 9rem)")]
    public void Render_ShouldKeepRoomForTheEditorInDateAndTimeColumns_WhenTheyAreEditableWithoutAWidth(string culture,
        string date, string time, string moment)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

        var cut = RenderHikes(builder =>
        {
            Column(builder, hike => hike.Day, Editable);
            Column(builder, hike => hike.Start, Editable);
            Column(builder, hike => hike.Logged, Editable);
            Column(builder, hike => hike.Checked, Editable);
        });

        Assert.Equal($"min-inline-size: {date}", StyleOf(cut, "Day"));
        Assert.Equal($"min-inline-size: {time}", StyleOf(cut, "Start"));
        Assert.Equal($"min-inline-size: {moment}", StyleOf(cut, "Logged"));
        Assert.Equal($"min-inline-size: {moment}", StyleOf(cut, "Checked"));
    }

    [Fact]
    public void Render_ShouldCountTheColumnsFormat_WhenTheDateEditorShowsIt()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

        // A date column's longer format is its editor's too, as Dec 28, 2026 shows; the time and date-and-time editors
        // keep the culture's short formats.
        var cut = RenderHikes(builder =>
        {
            Column(builder, hike => hike.Day, Editable, (nameof(TbColumnBase<Hike>.Format), "MMM d, yyyy"));
            Column(builder, hike => hike.Logged, Editable, (nameof(TbColumnBase<Hike>.Format), "MMM d, yyyy"));
            Column(builder, hike => hike.Start, Editable, (nameof(TbColumnBase<Hike>.Format), "HH:mm:ss"));
        });

        Assert.Equal("min-inline-size: calc(12ch + 6rem)", StyleOf(cut, "Day"));
        Assert.Equal("min-inline-size: calc(20ch + 9rem)", StyleOf(cut, "Logged"));
        Assert.Equal("min-inline-size: calc(8ch + 6rem)", StyleOf(cut, "Start"));
    }

    [Fact]
    public void Render_ShouldLeaveTheColumnsOwnWidthsAlone_WhenTheyHaveAWidthOrMinWidthOrArentEditable()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

        var cut = RenderHikes(builder =>
        {
            Column(builder, hike => hike.Day, Editable, (nameof(TbColumnBase<Hike>.Width), "7rem"));
            Column(builder, hike => hike.Start, Editable, (nameof(TbColumnBase<Hike>.MinWidth), "5rem"));
            Column(builder, hike => hike.Logged);
            Column(builder, hike => hike.Name, Editable);
        });

        Assert.Equal("width: 7rem", StyleOf(cut, "Day"));
        Assert.Equal("min-inline-size: 5rem", StyleOf(cut, "Start"));
        Assert.Null(StyleOf(cut, "Logged"));
        Assert.Equal("min-inline-size: 8rem", StyleOf(cut, "Name"));
    }

    [Fact]
    public void Render_ShouldKeepRoomForTheEditorInPlaceOfTheResizeMinimum_WhenADateColumnIsResizable()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

        var cut = RenderHikes(builder =>
        {
            Column(builder, hike => hike.Day, Editable);
            Column(builder, hike => hike.Start, Editable, (nameof(TbColumnBase<Hike>.Width), "7rem"));
        }, resizable: true);

        Assert.Contains("min-inline-size: calc(10ch + 6rem)", StyleOf(cut, "Day"));
        Assert.Contains("min-inline-size: 8rem", StyleOf(cut, "Start"));
    }

    // A form's fields open in a dialog, and columns drawn only while in view keep pixel widths, so neither keeps
    // room for an editor in the cell.
    [Theory]
    [InlineData(GridEditMode.Form, false, null)]
    [InlineData(GridEditMode.Cell, true, "width: 160px; min-inline-size: 8rem")]
    public void Render_ShouldKeepNoRoomForTheEditor_WhenNoEditorOpensInTheCellOrColumnsAreVirtualized(
        GridEditMode editMode, bool virtualize, string? style)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

        var cut = RenderHikes(builder => Column(builder, hike => hike.Day, Editable), resizable: virtualize,
            editMode: editMode, virtualize: virtualize);

        Assert.Equal(style, StyleOf(cut, "Day"));
    }
}
