using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Testing;

namespace Trailblazor.Tests;

// What the bUnit helpers read from a component, and those that open, clear or type into a field. HelperReadTests in the
// browser tests covers the Playwright helpers.
public class HelperReadTests : BunitContext
{
    private static readonly DateOnly June = new(2027, 6, 3);
    private static readonly DateOnly August = new(2027, 8, 21);

    public HelperReadTests() => this.AddTrailblazor();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Calendar_ShouldReadWhatItHolds_WhenItTakesOneDateARangeOrSeveral(bool interactive)
    {
        SetRendererInfo(new RendererInfo(interactive ? "Server" : "Static", interactive));
        var one = Render<TbCalendar<DateOnly>>(parameters => parameters.Add(calendar => calendar.Label, "Start")
            .Add(calendar => calendar.Value, August));
        var none = Render<TbCalendar<DateOnly>>(parameters => parameters.Add(calendar => calendar.Label, "Start"));
        var range = Render<TbRangeCalendar<DateOnly>>(parameters => parameters.Add(calendar => calendar.Label, "Trip")
            .Add(calendar => calendar.Value, new DateRange<DateOnly>(June, null)));
        var several = Render<TbMultiCalendar<DateOnly>>(parameters => parameters.Add(calendar => calendar.Label, "Days")
            .Add(calendar => calendar.Value, [August, June]));

        Assert.Equal(August, one.Tb().Calendar("Start").Value);
        Assert.Null(none.Tb().Calendar("Start").Value);
        Assert.Equal((June, null), range.Tb().Calendar("Trip").Range);
        Assert.Equal([August, June], several.Tb().Calendar("Days").Dates);
        Assert.Contains("its Range", Assert.Throws<InvalidOperationException>(
            () => range.Tb().Calendar("Trip").Value).Message);
        Assert.Contains("its Dates", Assert.Throws<InvalidOperationException>(
            () => several.Tb().Calendar("Days").Range).Message);
        Assert.Contains("its Value", Assert.Throws<InvalidOperationException>(
            () => one.Tb().Calendar("Start").Dates).Message);
    }

    [Fact]
    public async Task TreeSelect_ShouldOpenCloseAndClear_WhenTheHelperIsUsed()
    {
        var heard = new List<bool>();
        string? trail = null;
        var cut = Render<TbTreeSelect<string, string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, ["Pine Hollow", "Cedar Flats"]).Add(field => field.ItemText, name => name)
            .Add(field => field.Clearable, true).Bind(field => field.Value, trail, next => trail = next)
            .Add(field => field.OpenChanged, heard.Add));
        var field = cut.Tb().TreeSelect("Trail");

        await field.OpenAsync();
        Assert.True(field.IsOpen);
        await field.CloseAsync();
        Assert.False(field.IsOpen);
        Assert.Equal([true, false], heard);

        await field.ChooseAsync("Cedar Flats");
        Assert.Equal("Cedar Flats", trail);
        Assert.False(field.IsOpen);
        Assert.Equal([true, false, true, false], heard);

        await field.ClearAsync();
        Assert.Null(trail);
        var empty = await Assert.ThrowsAsync<InvalidOperationException>(field.ClearAsync);
        Assert.Contains("no clear button", empty.Message);
    }

    [Fact]
    public async Task TreeSelect_ShouldOpenTheTree_WhenItsItemsAreReadFilteredOrChecked()
    {
        var heard = new List<bool>();
        var one = Render<TbTreeSelect<string, string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, ["Pine Hollow", "Cedar Flats"]).Add(field => field.ItemText, name => name)
            .Add(field => field.Filterable, true).Add(field => field.OpenChanged, heard.Add));
        var several = Render<TbMultiTreeSelect<string, string>>(parameters => parameters.Add(field => field.Label, "Trails")
            .Add(field => field.Items, ["Pine Hollow", "Cedar Flats"]).Add(field => field.ItemText, name => name)
            .Add(field => field.OpenChanged, heard.Add));

        Assert.Equal("Cedar Flats", (await one.Tb().TreeSelect("Trail").OptionAsync("Cedar Flats")).Text);
        Assert.Equal([true, false], heard);
        await one.Tb().TreeSelect("Trail").FilterAsync("pine");
        Assert.Equal([true, false, true], heard);
        Assert.True(one.Tb().TreeSelect("Trail").IsOpen);

        heard.Clear();
        await several.Tb().TreeSelect("Trails").CheckAsync("Pine Hollow");
        Assert.Equal([true, false], heard);
    }

    [Fact]
    public async Task ColorPicker_ShouldEmptyTheField_WhenCleared()
    {
        string? color = "#336699";
        var cut = Render<TbColorPicker>(parameters => parameters.Add(field => field.Label, "Trail color")
            .Add(field => field.Clearable, true).Bind(field => field.Value, color, next => color = next));
        var field = cut.Tb().ColorPicker("Trail color");

        await field.ClearAsync();

        Assert.Null(color);
        Assert.Null(field.Value);
        var empty = await Assert.ThrowsAsync<InvalidOperationException>(field.ClearAsync);
        Assert.Contains("no clear button", empty.Message);
    }

    [Fact]
    public async Task TimePicker_ShouldShowItsError_WhenTheTextIsNoTime()
    {
        var cut = Render<TbTimePicker<TimeOnly>>(parameters => parameters.Add(field => field.Label, "Start time")
            .Add(field => field.Value, new TimeOnly(8, 30)));
        var field = cut.Tb().TimePicker("Start time");

        await field.EnterAsync("25:99");

        Assert.NotNull(field.Error);
        Assert.Equal(new TimeOnly(8, 30), field.Value);
    }

    [Fact]
    public void Helpers_ShouldSayWhatIsDisabled_WhenOneOfTwoIs()
    {
        var cut = Render(builder =>
        {
            Pair<TbLink>(builder, 0, disabled => new() { ["Disabled"] = disabled, ["ChildContent"] = Text(disabled) });
            Pair<TbLink>(builder, 10, disabled => new()
            {
                ["Disabled"] = disabled, ["Href"] = "/map", ["ChildContent"] = Text(disabled, " map"),
            });
            Pair<TbChip>(builder, 20, disabled => new() { ["Disabled"] = disabled, ["Text"] = Name(disabled) });
            Around<TbToggleGroup<string>>(builder, 30, items => Pair<TbToggleItem<string>>(items, 0, disabled => new()
            {
                ["Disabled"] = disabled, ["Value"] = Name(disabled), ["ChildContent"] = Text(disabled),
            }));
            Around<TbToolbar>(builder, 40, items => Pair<TbToolbarButton>(items, 0, disabled => new()
            {
                ["Disabled"] = disabled, ["Label"] = Name(disabled),
            }));
            Around<TbTabs>(builder, 50, items => Pair<TbTab>(items, 0, disabled => new()
            {
                ["Disabled"] = disabled, ["Text"] = Name(disabled),
            }));
            Around<TbList>(builder, 60, items =>
            {
                Pair<TbListItem>(items, 0, disabled => new() { ["Disabled"] = disabled, ["ChildContent"] = Text(disabled) });
                Pair<TbListItem>(items, 10, disabled => new()
                {
                    ["Disabled"] = disabled, ["ChildContent"] = Text(disabled, " button"),
                    ["OnClick"] = EventCallback.Factory.Create<MouseEventArgs>(this, () => { }),
                });
            }, "aria-label");
        });
        var tb = cut.Tb();

        Assert.Equal((true, false), (tb.Link("Off").IsDisabled, tb.Link("On").IsDisabled));
        Assert.Equal((true, false), (tb.Link("Off map").IsDisabled, tb.Link("On map").IsDisabled));
        Assert.Equal((true, false), (tb.Chip("Off").IsDisabled, tb.Chip("On").IsDisabled));
        Check(tb.ToggleGroup("Group").IsDisabled);
        Check(tb.Toolbar("Group").IsDisabled);
        Check(tb.Tabs("Group").IsDisabled);
        Check(tb.List("Group").IsDisabled);
        Assert.True(tb.List("Group").IsDisabled("Off button"));
        Assert.False(tb.List("Group").IsDisabled("On button"));

        static void Check(Func<string, bool> isDisabled)
        {
            Assert.True(isDisabled("Off"));
            Assert.False(isDisabled("On"));
            Assert.Throws<InvalidOperationException>(() => isDisabled("Neither"));
        }
    }

    [Fact]
    public void Ribbon_ShouldSayWhatIsDisabled_WhenOneOfTwoButtonsIs()
    {
        var cut = Render(builder => Around<TbRibbon>(builder, 0, tabs => Around<TbRibbonTab>(tabs, 0, groups =>
            Around<TbRibbonGroup>(groups, 0, items => Pair<TbRibbonButton>(items, 0, disabled => new()
            {
                ["Disabled"] = disabled, ["Label"] = Name(disabled),
            }), "Label"), "Title")));

        Assert.True(cut.Tb().Ribbon().IsDisabled("Off"));
        Assert.False(cut.Tb().Ribbon().IsDisabled("On"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Menu_ShouldListItsItemsAndASubmenus_WhenItIsClosed(bool attachOnFirstUse)
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.AttachOnFirstUse, attachOnFirstUse).Add(menu => menu.ChildContent, Items));

        Assert.Equal(["On", "Off", "Move to"], cut.Tb().Menu("Actions").Items());
        Assert.Equal(["Archive"], cut.Tb().Menu("Actions").Items("Move to"));
        Assert.False(cut.Tb().Menu("Actions").IsOpen);
        Assert.Throws<InvalidOperationException>(() => cut.Tb().Menu("Actions").Items("Export"));
    }

    [Fact]
    public async Task ContextMenu_ShouldListItsItemsAndSayWhichAreDisabled_WhenOpenedOnAKey()
    {
        var heard = new List<bool>();
        var cut = Render<TbContextMenu>(parameters => parameters.Add(menu => menu.AriaLabel, "Trail actions")
            .Add(menu => menu.OpenChanged, heard.Add).AddChildContent("<p data-context-key=\"ridge\">Ridge loop</p>")
            .Add(menu => menu.Items, context => context.Key is null ? Text(true) : Items));
        var menu = cut.Tb().ContextMenu("Trail actions").On("ridge");

        Assert.Equal(["On", "Off", "Move to"], await menu.ItemsAsync());
        Assert.Equal(["Archive"], await menu.ItemsAsync("Move to"));
        Assert.True(await menu.IsDisabledAsync("Off"));
        Assert.False(await menu.IsDisabledAsync("Move to", "Archive"));
        Assert.Empty(await cut.Tb().ContextMenu("Trail actions").ItemsAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => menu.IsDisabledAsync("Print"));

        // Each read opens the menu and closes it again, even when it throws.
        Assert.Equal(Enumerable.Range(0, 12).Select(at => at % 2 == 0), heard);
    }

    private static void Items(RenderTreeBuilder builder)
    {
        Pair<TbMenuItem>(builder, 0, disabled => new() { ["Disabled"] = disabled, ["ChildContent"] = Text(disabled) });
        builder.OpenComponent<TbSubMenu>(10);
        builder.AddComponentParameter(11, nameof(TbSubMenu.Label), "Move to");
        builder.AddComponentParameter(12, nameof(TbSubMenu.ChildContent), (RenderFragment)(items =>
        {
            items.OpenComponent<TbMenuItem>(0);
            items.AddComponentParameter(1, nameof(TbMenuItem.ChildContent), (RenderFragment)(text =>
                text.AddContent(0, "Archive")));
            items.CloseComponent();
        }));
        builder.CloseComponent();
    }

    // The same component twice: "On", and "Off", which is disabled.
    private static void Pair<TComponent>(RenderTreeBuilder builder, int sequence,
        Func<bool, Dictionary<string, object>> parameters) where TComponent : IComponent
    {
        foreach (var disabled in new[] { false, true })
        {
            builder.OpenComponent<TComponent>(sequence);
            builder.AddMultipleAttributes(sequence + 1, parameters(disabled));
            builder.CloseComponent();
        }
    }

    private static void Around<TComponent>(RenderTreeBuilder builder, int sequence, RenderFragment content,
        string name = "AriaLabel") where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        builder.AddComponentParameter(sequence + 1, name, "Group");
        builder.AddComponentParameter(sequence + 2, "ChildContent", content);
        builder.CloseComponent();
    }

    private static string Name(bool disabled) => disabled ? "Off" : "On";

    private static RenderFragment Text(bool disabled, string more = "") =>
        builder => builder.AddContent(0, Name(disabled) + more);
}
