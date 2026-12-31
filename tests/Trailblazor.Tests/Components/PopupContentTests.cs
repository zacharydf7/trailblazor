using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Every field with a calendar or a tree in its popup draws it once the field is first used, not while it's closed.
public class PopupContentTests : BunitContext
{
    private const string Content = "[role=grid], [role=tree]";
    private static readonly DateOnly June14 = new(2026, 6, 14);

    public PopupContentTests() => this.AddTrailblazor();

    public static TheoryData<Type> Pickers =>
    [
        typeof(TbDatePicker<DateOnly>), typeof(TbDateTimePicker<DateTime>), typeof(TbDateRangePicker<DateOnly>),
        typeof(TbTreeSelect<string, string>), typeof(TbMultiTreeSelect<string, string>),
    ];

    public static TheoryData<Type> DatePickers =>
    [
        typeof(TbDatePicker<DateOnly>), typeof(TbDateTimePicker<DateTime>), typeof(TbDateRangePicker<DateOnly>),
    ];

    private IRenderedComponent<IComponent> RenderField(Type field, params (string Name, object Value)[] parameters) =>
        RenderField(field, null, parameters);

    private IRenderedComponent<IComponent> RenderField(Type field, IComponentRenderMode? mode,
        params (string Name, object Value)[] parameters) =>
        Render(builder =>
        {
            builder.OpenComponent(0, field);
            builder.AddAttribute(1, "Label", "Trip");
            if (field.Name.Contains("TreeSelect"))
            {
                builder.AddAttribute(2, "Items", new[] { "Pine Hollow", "Cedar Flats" });
                builder.AddAttribute(3, "ItemText", (string trail) => trail);
            }

            builder.AddMultipleAttributes(4, parameters.Select(each => KeyValuePair.Create(each.Name, each.Value)));
            if (mode is not null)
            {
                builder.AddComponentRenderMode(mode);
            }

            builder.CloseComponent();
        });

    [Theory, MemberData(nameof(Pickers))]
    public void Popup_ShouldDrawItsCalendarOrTreeOnce_WhenItsButtonIsFirstFocused(Type field)
    {
        var cut = RenderField(field);
        Assert.Empty(cut.FindAll(Content));

        cut.Find("[data-draw-on-use]").Focus();

        Assert.NotEmpty(cut.FindAll(Content));
        Assert.Empty(cut.FindAll("[data-draw-on-use]"));
        Assert.False(cut.Find("[aria-haspopup]").HasAttribute("blazor:onfocus"));
    }

    [Theory, MemberData(nameof(Pickers))]
    public void Popup_ShouldDrawItsCalendarOrTree_WhenItsButtonIsPointedAt(Type field)
    {
        var cut = RenderField(field);

        cut.Find("[data-draw-on-use]").TriggerEvent("onpointerenter", new PointerEventArgs());

        Assert.NotEmpty(cut.FindAll(Content));
    }

    [Theory, MemberData(nameof(Pickers))]
    public void Popup_ShouldDrawItsCalendarOrTree_WhenTheAppOpensIt(Type field)
    {
        var cut = RenderField(field, ("Open", true));

        Assert.NotEmpty(cut.FindAll(Content));
    }

    // Loading what the shown month needs mustn't wait for the calendar to open.
    [Theory, MemberData(nameof(DatePickers))]
    public void MonthChanged_ShouldRaiseTheFirstMonth_WhenTheCalendarHasntOpened(Type field)
    {
        var months = new List<DateOnly?>();
        object changed = EventCallback.Factory.Create<DateOnly?>(this, months.Add);
        object value = field == typeof(TbDatePicker<DateOnly>) ? June14
            : field == typeof(TbDateTimePicker<DateTime>) ? June14.ToDateTime(new(9, 0))
            : new DateRange<DateOnly>(June14, June14);

        RenderField(field, ("Value", value), ("MonthChanged", changed));

        Assert.Equal([new DateOnly(2026, 6, 1)], months);
    }

    // The button of a prerendered tree select already opens the popup, before the page can hear of its first use.
    [Theory]
    [InlineData(typeof(TbTreeSelect<string, string>)), InlineData(typeof(TbMultiTreeSelect<string, string>))]
    public void Popup_ShouldDrawItsTree_WhenThePageIsStaticOrPrerendered(Type field)
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        Assert.NotEmpty(RenderField(field).FindAll(Content));
        Assert.NotEmpty(RenderField(field, RenderMode.InteractiveServer).FindAll(Content));
    }

    [Fact]
    public void TreeSelect_ShouldShowTheChosenItemsText_WhenItsTreeHasntBeenDrawn()
    {
        var cut = Render<TbTreeSelect<string, string>>(parameters => parameters.Add(select => select.Label, "Trail")
            .Add(select => select.Items, ["North ridge"]).Add(select => select.ItemText, item => item)
            .Add(select => select.KeySelector, item => item.ToLowerInvariant())
            .Add(select => select.ChildrenSelector, item => item == "North ridge" ? ["Cedar Flats"] : null)
            .Add(select => select.Value, "cedar flats"));

        Assert.Equal("Cedar Flats", cut.Tb().TreeSelect("Trail").Text);
        Assert.Empty(cut.FindAll(Content));
    }

    // The field's own Start and End hold a popover each, whose buttons aren't the calendar's.
    [Theory, MemberData(nameof(DatePickers))]
    public async Task DatePickerDrivers_ShouldOpenAndCloseTheCalendar_WhenAsked(Type field)
    {
        var opened = new List<bool>();
        RenderFragment help = builder =>
        {
            builder.OpenComponent<TbPopover>(0);
            builder.AddAttribute(1, "Label", "Help");
            builder.CloseComponent();
        };
        var cut = RenderField(field, ("OpenChanged", EventCallback.Factory.Create<bool>(this, opened.Add)),
            ("Start", help), ("End", help));
        var (open, close, isOpen) = Helper(cut.Tb(), field);
        Assert.False(isOpen());

        await open();
        await open();

        Assert.True(isOpen());
        Assert.NotEmpty(cut.FindAll(Content));
        await close();
        await close();
        Assert.False(isOpen());
        Assert.Equal([true, false], opened);
    }

    [Theory, MemberData(nameof(DatePickers))]
    public async Task DatePickerDrivers_ShouldRefuseToOpen_WhenTheFieldIsReadOnlyOrStatic(Type field)
    {
        var (open, close, _) = Helper(RenderField(field, ("ReadOnly", true)).Tb(), field);
        await Assert.ThrowsAsync<InvalidOperationException>(open);
        await close();

        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        (open, close, var isOpen) = Helper(RenderField(field).Tb(), field);

        await Assert.ThrowsAsync<InvalidOperationException>(open);
        await close();
        Assert.False(isOpen());
    }

    [Fact]
    public async Task DateRangePickerDriver_ShouldReadAsClosed_WhenAPresetOrTheLastDayIsChosen()
    {
        var opened = new List<bool>();
        var cut = Render<TbDateRangePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Trip")
            .Add(picker => picker.DefaultMonth, June14).Add(picker => picker.OpenChanged, opened.Add)
            .Add(picker => picker.Presets, [new DateRangePreset<DateOnly>("The 14th", new(June14, June14))]));
        var range = cut.Tb().DateRangePicker("Trip");

        await range.OpenAsync();
        await range.ChoosePresetAsync("The 14th");
        Assert.False(range.IsOpen);

        await range.OpenAsync();
        await cut.Find("[data-date='2026-06-15']").ClickAsync(new());
        Assert.True(range.IsOpen);
        await cut.Find("[data-date='2026-06-18']").ClickAsync(new());

        Assert.False(range.IsOpen);
        Assert.Equal((new DateOnly(2026, 6, 15), new DateOnly(2026, 6, 18)), range.Range);
        Assert.Equal([true, false, true, false], opened);
    }

    private static (Func<Task> Open, Func<Task> Close, Func<bool> IsOpen) Helper(TrailblazorMarkup page, Type field)
    {
        if (field == typeof(TbDatePicker<DateOnly>))
        {
            var date = page.DatePicker("Trip");
            return (date.OpenAsync, date.CloseAsync, () => date.IsOpen);
        }

        if (field == typeof(TbDateTimePicker<DateTime>))
        {
            var moment = page.DateTimePicker("Trip");
            return (moment.OpenAsync, moment.CloseAsync, () => moment.IsOpen);
        }

        var range = page.DateRangePicker("Trip");
        return (range.OpenAsync, range.CloseAsync, () => range.IsOpen);
    }
}
