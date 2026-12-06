using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// The column's value type: Validate and EditTemplate get the field's own type, and a column without a field is a
// TbTemplateColumn.
public class TbColumnTests : BunitContext
{
    public TbColumnTests()
    {
        this.AddTrailblazor();
    }

    // A class whose values the grid can set in place.
    public sealed class Hike(int id, string name, DateOnly walked)
    {
        public int Id { get; } = id;

        public string Name { get; set; } = name;

        public DateOnly Walked { get; set; } = walked;

        public int LengthKm { get; set; } = 6;
    }

    private readonly List<Hike> _hikes = [new(1, "Pine Hollow", new DateOnly(2026, 5, 9))];

    [Fact]
    public async Task Validate_ShouldGetTheValueAsAString_WhenTheFieldIsAString()
    {
        string? checkedName = null;
        var cut = RenderHikes(parameters => parameters.AddChildContent<TbColumn<Hike, string>>(column => column
            .Add(name => name.Field, hike => hike.Name).Add(name => name.Editable, true)
            .Add(name => name.Validate, (_, name) =>
            {
                checkedName = name;
                return name?.Length > 12 ? "Keep the name short." : null;
            })));

        await cut.Tb().Grid("Hikes").EditCellAsync("Pine Hollow", "Name",
            cell => cell.TextField("Name").EnterAsync("Pine Hollow loop trail"));

        Assert.Equal("Pine Hollow loop trail", checkedName);
        Assert.Contains("Keep the name short.", cut.Find("[data-part=editor]").TextContent);
        Assert.Equal("Pine Hollow", _hikes[0].Name);
    }

    [Fact]
    public async Task Validate_ShouldGetNull_WhenANewRowHasNoText()
    {
        List<string?> checkedNames = [];
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.EditMode, GridEditMode.Row)
            .Add(grid => grid.NewItem, () => new Hike(2, null!, new DateOnly(2026, 6, 1)))
            .Add(grid => grid.OnRowAdd, (GridRowEdit<Hike> _) => Task.CompletedTask)
            .AddChildContent<TbColumn<Hike, string>>(column => column
                .Add(name => name.Field, hike => hike.Name).Add(name => name.Editable, true)
                .Add(name => name.Validate, (_, name) =>
                {
                    checkedNames.Add(name);
                    return name is null ? "Name the hike." : null;
                })));
        var grid = cut.Tb().Grid("Hikes");
        await grid.AddRowAsync();

        await cut.Find("tr[data-new] [data-part=editor]").TriggerEventAsync("ontbeditkey",
            new GridEditKeyEventArgs { Key = "Enter" });

        Assert.Contains(null, checkedNames);
        Assert.Contains("Name the hike.", grid.NewRow.QuerySelector("td[data-column=Name]")!.TextContent);
    }

    [Fact]
    public async Task EditTemplate_ShouldGetAndSetTheValueAsADate_WhenTheFieldIsADateOnly()
    {
        RenderFragment<GridCellEditContext<Hike, DateOnly>> editor = context => builder =>
        {
            builder.OpenElement(0, "output");
            builder.AddContent(1, context.Value.ToString("yyyy-MM-dd"));
            builder.CloseElement();
            builder.OpenElement(2, "button");
            builder.AddAttribute(3, "data-part", "next-day");
            builder.AddAttribute(4, "onclick",
                EventCallback.Factory.Create(context, () => context.SetValue(context.Value.AddDays(1))));
            builder.CloseElement();
            builder.OpenElement(5, "button");
            builder.AddAttribute(6, "data-part", "save");
            builder.AddAttribute(7, "onclick", EventCallback.Factory.Create(context, context.SaveAsync));
            builder.CloseElement();
        };
        var cut = RenderHikes(parameters => parameters.AddChildContent<TbColumn<Hike, DateOnly>>(column => column
            .Add(walked => walked.Field, hike => hike.Walked).Add(walked => walked.Editable, true)
            .Add(walked => walked.EditTemplate, editor)));
        await cut.Find("tr[data-key='1'] td[data-column=Walked]").DoubleClickAsync(new MouseEventArgs());
        Assert.Equal("2026-05-09", cut.Find("[data-part=editor] output").TextContent);

        await cut.Find("button[data-part=next-day]").ClickAsync(new MouseEventArgs());
        Assert.Equal("2026-05-10", cut.Find("[data-part=editor] output").TextContent);
        await cut.Find("button[data-part=save]").ClickAsync(new MouseEventArgs());

        Assert.Equal(new DateOnly(2026, 5, 10), _hikes[0].Walked);
    }

    [Fact]
    public async Task TbColumn_ShouldKeepTheMembersNameAndSetter_WhenTValueIsANullableFormOfTheMember()
    {
        var cut = RenderHikes(parameters => parameters
            .AddChildContent<TbColumn<Hike, string>>(column => column.Add(name => name.Field, hike => hike.Name))
            .AddChildContent<TbColumn<Hike, int?>>(column => column
                .Add(length => length.Field, hike => hike.LengthKm).Add(length => length.Editable, true)));
        Assert.Equal("Length km", cut.Find("th[data-column=LengthKm]").GetAttribute("data-title"));

        await cut.Tb().Grid("Hikes").EditCellAsync("Pine Hollow", "Length km",
            cell => cell.NumberField("Length km").EnterAsync("12"));

        Assert.Equal(12, _hikes[0].LengthKm);
    }

    [Fact]
    public void TbTemplateColumn_ShouldDrawEachCellWithItsTemplate_WhenItHasNoField()
    {
        var cut = RenderHikes(parameters => parameters.AddChildContent<TbTemplateColumn<Hike>>(column => column
            .Add(actions => actions.Title, "Actions")
            .Add(actions => actions.CellTemplate, hike => $"<button>Open {hike.Name}</button>")));

        Assert.Equal("Open Pine Hollow", cut.Find("tr[data-key='1'] td[data-column=Actions] button").TextContent);
        Assert.Equal("Actions", cut.Find("th[data-column=Actions]").TextContent.Trim());
    }

    [Fact]
    public void TbTemplateColumn_ShouldThrow_WhenItHasNeitherAnIdNorATitle()
    {
        var error = Assert.Throws<InvalidOperationException>(() => RenderHikes(parameters =>
            parameters.AddChildContent<TbTemplateColumn<Hike>>(column => column
                .Add(actions => actions.CellTemplate, hike => $"<button>Open {hike.Name}</button>"))));

        Assert.Equal("A TbTemplateColumn needs an Id or a Title.", error.Message);
    }

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Hike>>> columns) =>
        Render<TbDataGrid<Hike>>(parameters =>
        {
            parameters.Add(grid => grid.Items, _hikes).Add(grid => grid.AriaLabel, "Hikes")
                .Add(grid => grid.KeySelector, hike => hike.Id);
            columns(parameters);
        });
}
