using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbRecurrenceEditorTests : BunitContext
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private string? _rule;

    public TbRecurrenceEditorTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        this.AddTrailblazor();
    }

    private IRenderedComponent<TbRecurrenceEditor> RenderEditor(string? rule = null,
        Action<ComponentParameterCollectionBuilder<TbRecurrenceEditor>>? configure = null)
    {
        _rule = rule;
        return Render<TbRecurrenceEditor>(parameters =>
        {
            // Tuesday, March 2, 2027.
            parameters.Add(editor => editor.Label, "Repeat").Add(editor => editor.StartDate, new DateOnly(2027, 3, 2))
                .Bind(editor => editor.Value, rule, value => _rule = value);
            configure?.Invoke(parameters);
        });
    }

    private TbRecurrenceEditorDriver Editor(IRenderedComponent<TbRecurrenceEditor> cut) =>
        cut.Tb().RecurrenceEditor("Repeat");

    [Fact]
    public void Render_ShouldBeAFieldsetNamedByItsLegendWithOnlyTheFrequency_WhenTheEventDoesNotRepeat()
    {
        var cut = RenderEditor();

        var editor = Editor(cut);
        Assert.Equal(("FIELDSET", "Repeat"), (editor.Element.TagName, editor.Label));
        Assert.Equal("Doesn't repeat", editor.Fields.Select("Repeats").Text);
        Assert.Empty(cut.FindAll("[data-part=interval], [data-part=ends]"));
        Assert.Null(editor.Rule);
    }

    [Fact]
    public async Task SetFrequencyAsync_ShouldStartOnTheStartDatesWeekday_WhenWeeklyIsChosen()
    {
        var cut = RenderEditor();

        await Editor(cut).SetFrequencyAsync(RecurrenceFrequency.Weekly);

        Assert.Equal("FREQ=WEEKLY;BYDAY=TU", _rule);
        Assert.Equal("week", cut.Find("[data-part=interval] [data-part=end]").TextContent.Trim());
        var tuesday = cut.Find("[data-part=weekdays] [data-day=TU]");
        Assert.Equal(("true", "Tue", "Tuesday"), (tuesday.GetAttribute("aria-pressed"),
            tuesday.QuerySelector("[aria-hidden=true]")?.TextContent,
            tuesday.QuerySelector(".tb-visually-hidden")?.TextContent));
    }

    [Fact]
    public async Task Editor_ShouldBuildAWeeklyRule_WhenItsWeekdaysIntervalAndCountAreSet()
    {
        var cut = RenderEditor("FREQ=WEEKLY;BYDAY=TU");
        var editor = Editor(cut);

        // The week shows from Sunday, but the rule lists its days from Monday.
        await editor.SetWeekdaysAsync(DayOfWeek.Friday, DayOfWeek.Sunday, DayOfWeek.Wednesday);
        await editor.SetIntervalAsync(2);
        await editor.EndAfterAsync(5);

        Assert.Equal("FREQ=WEEKLY;INTERVAL=2;COUNT=5;BYDAY=WE,FR,SU", _rule);
        Assert.Equal(_rule, editor.Rule);
        Assert.Equal("weeks", cut.Find("[data-part=interval] [data-part=end]").TextContent.Trim());
    }

    [Fact]
    public async Task Editor_ShouldBuildMonthlyRules_WhenADayOrAWeekdayOfTheMonthIsChosen()
    {
        var cut = RenderEditor();
        var editor = Editor(cut);

        await editor.SetFrequencyAsync(RecurrenceFrequency.Monthly);
        var startDay = _rule;
        await editor.SetWeekdayOfMonthAsync(3, DayOfWeek.Thursday);
        var thirdThursday = _rule;
        await editor.SetMonthDayAsync(-1);

        Assert.Equal(["FREQ=MONTHLY;BYMONTHDAY=2", "FREQ=MONTHLY;BYDAY=3TH", "FREQ=MONTHLY;BYMONTHDAY=-1"],
            [startDay, thirdThursday, _rule]);
    }

    [Theory]
    [InlineData(true, "FREQ=DAILY;UNTIL=20270701T035959Z")]
    [InlineData(false, "FREQ=DAILY;UNTIL=20270630T235959")]
    public async Task EndOnAsync_ShouldEndAtTheLastMomentOfTheDay_WhenGivenAZoneOrNone(bool zoned, string expected)
    {
        var cut = RenderEditor("FREQ=DAILY", parameters => parameters.Add(editor => editor.TimeZone,
            zoned ? NewYork : null));

        await Editor(cut).EndOnAsync(new DateOnly(2027, 6, 30));

        Assert.Equal(expected, _rule);
    }

    [Theory]
    [InlineData("FREQ=DAILY")]
    [InlineData("FREQ=DAILY;INTERVAL=3;COUNT=12")]
    [InlineData("FREQ=WEEKLY")]
    [InlineData("FREQ=WEEKLY;BYDAY=MO,WE,FR")]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;UNTIL=20270701T035959Z;BYDAY=SA,SU")]
    [InlineData("FREQ=WEEKLY;BYDAY=TU;WKST=SU")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=15")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=-1")]
    [InlineData("FREQ=MONTHLY;INTERVAL=6;BYDAY=1MO")]
    [InlineData("FREQ=MONTHLY;BYDAY=-1FR")]
    [InlineData("FREQ=YEARLY;INTERVAL=2;COUNT=3")]
    [InlineData("FREQ=YEARLY;UNTIL=20300101T045959Z")]
    public async Task Editor_ShouldWriteTheRuleItRead_WhenAChangeIsUndone(string rule)
    {
        var cut = RenderEditor(rule, parameters => parameters.Add(editor => editor.TimeZone, NewYork));
        var editor = Editor(cut);
        var interval = Recurrence.Parse(rule).Interval;

        await editor.SetIntervalAsync(interval + 1);
        var changed = _rule;
        await editor.SetIntervalAsync(interval);

        Assert.NotEqual(rule, changed);
        Assert.Equal(rule, _rule);
        Assert.Empty(cut.FindAll("[data-part=unsupported]"));
    }

    [Theory]
    [InlineData("FREQ=DAILY;UNTIL=20270701T035959Z")]
    [InlineData("FREQ=WEEKLY;UNTIL=20270630T120000;BYDAY=TU")]
    public async Task Editor_ShouldKeepTheEndItRead_WhenNoZoneIsGivenAndAChangeIsUndone(string rule)
    {
        var cut = RenderEditor(rule);
        var editor = Editor(cut);

        await editor.SetIntervalAsync(2);
        await editor.SetIntervalAsync(1);

        Assert.Equal(rule, _rule);
    }

    [Theory]
    [InlineData("FREQ=DAILY;UNTIL=20270630T120000", "FREQ=DAILY;UNTIL=20270630T120000")]
    [InlineData("FREQ=DAILY", "FREQ=DAILY;UNTIL=20270602T235959")]
    public async Task Editor_ShouldKeepTheLastEndAndAskForADate_WhenTheEndDateIsEmptied(string rule, string kept)
    {
        var cut = RenderEditor(rule);
        await cut.Tb().RadioGroup("Ends").ChooseAsync("On a date");

        await cut.Tb().DatePicker("End date").EnterAsync("");

        Assert.Equal(kept, _rule);
        Assert.Equal((null, "End date is required."),
            (cut.Tb().DatePicker("End date").Value, cut.Tb().DatePicker("End date").Error));

        await cut.Tb().DatePicker("End date").ChooseAsync(new DateOnly(2027, 7, 15));
        Assert.Equal("FREQ=DAILY;UNTIL=20270715T235959", _rule);
        Assert.Null(cut.Tb().DatePicker("End date").Error);

        await cut.Tb().DatePicker("End date").EnterAsync("");
        await Editor(cut).EndNeverAsync();
        Assert.Equal("FREQ=DAILY", _rule);
    }

    [Fact]
    public async Task Reset_ShouldBringBackTheEndDate_WhenItWasEmptied()
    {
        var walk = new Walk { Rule = "FREQ=DAILY;UNTIL=20270630T120000" };
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, walk)
            .AddChildContent<TbRecurrenceEditor>(editor => editor.Add(e => e.Label, "Repeat")
                .Bind(e => e.Value, walk.Rule, value => walk.Rule = value, () => walk.Rule)));
        await cut.Tb().DatePicker("End date").EnterAsync("");
        Assert.NotNull(cut.Tb().DatePicker("End date").Error);

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Equal((new DateOnly(2027, 6, 30), null),
            (cut.Tb().DatePicker("End date").Value, cut.Tb().DatePicker("End date").Error));
    }

    [Fact]
    public async Task SetFrequencyAsync_ShouldBringBackTheEndDate_WhenItWasEmptiedAndTheEventRepeatsAgain()
    {
        var cut = RenderEditor("FREQ=DAILY;UNTIL=20270630T235959");
        await cut.Tb().DatePicker("End date").EnterAsync("");

        await cut.Tb().Select("Repeats").ChooseAsync("Doesn't repeat");
        await Editor(cut).SetFrequencyAsync(RecurrenceFrequency.Daily);

        Assert.Equal(new DateOnly(2027, 6, 30), cut.Tb().DatePicker("End date").Value);
        Assert.Equal("FREQ=DAILY;UNTIL=20270630T235959", _rule);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("FREQ=HOURLY")]
    public async Task SetFrequencyAsync_ShouldStartAfresh_WhenTheAppGaveAnotherEventsEmptyOrUnreadableRule(
        string? next)
    {
        var cut = RenderEditor("FREQ=WEEKLY;INTERVAL=2;COUNT=5;BYDAY=MO,TH");
        cut.Render(parameters => parameters.Add(editor => editor.Value, next));

        await Editor(cut).SetFrequencyAsync(RecurrenceFrequency.Weekly);

        Assert.Equal("FREQ=WEEKLY;BYDAY=TU", _rule);
    }

    [Fact]
    public async Task Submit_ShouldTrackOnlyTheRuleAndIgnoreTheInnerFields_WhenInAnEditForm()
    {
        var walk = new Walk();
        var context = new EditContext(walk);
        var changed = new List<string>();
        context.OnFieldChanged += (_, args) => changed.Add(args.FieldIdentifier.FieldName);
        var submitted = 0;
        var cut = Render<EditForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.OnValidSubmit, (EditContext _) => submitted++)
            .Add(form => form.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<TbRecurrenceEditor>(0);
                builder.AddAttribute(1, "Label", "Repeat");
                builder.AddAttribute(2, "Value", walk.Rule);
                builder.AddAttribute(3, "ValueChanged",
                    EventCallback.Factory.Create<string?>(this, value => walk.Rule = value));
                builder.AddAttribute(4, "ValueExpression", (Expression<Func<string?>>)(() => walk.Rule));
                builder.CloseComponent();
            })));
        var editor = cut.Tb().RecurrenceEditor("Repeat");

        await editor.SetFrequencyAsync(RecurrenceFrequency.Daily);
        // A number below the field's Min is the inner field's own error, which the page's form never sees.
        await editor.SetIntervalAsync(0);
        cut.Find("form").Submit();

        Assert.Equal(1, submitted);
        Assert.Equal(["Rule"], changed.Distinct());
        Assert.True(context.IsModified(new FieldIdentifier(walk, nameof(Walk.Rule))));
    }

    [Fact]
    public async Task Editor_ShouldNoteAndThenDropThePartsItCantShow_WhenTheRuleHasThemAndIsChanged()
    {
        var cut = RenderEditor("FREQ=YEARLY;BYMONTH=3;BYDAY=2SU");
        Assert.Equal("This rule has parts the editor can't show. Changing it here removes them.",
            cut.Find("[data-part=unsupported]").TextContent.Trim());

        await Editor(cut).SetIntervalAsync(2);

        Assert.Equal("FREQ=YEARLY;INTERVAL=2", _rule);
        Assert.Empty(cut.FindAll("[data-part=unsupported]"));
    }

    [Fact]
    public async Task SetFrequencyAsync_ShouldClearTheRule_WhenDoesNotRepeatIsChosen()
    {
        var cut = RenderEditor("FREQ=DAILY;COUNT=4");

        await Editor(cut).SetFrequencyAsync(null);

        Assert.Null(_rule);
        Assert.Empty(cut.FindAll("[data-part=ends]"));
    }

    [Fact]
    public async Task Editor_ShouldKeepItsRule_WhenItIsReadOnly()
    {
        var cut = RenderEditor("FREQ=WEEKLY;BYDAY=TU", parameters => parameters.Add(editor => editor.ReadOnly, true));

        await cut.Find("[data-part=weekdays] [data-day=MO]").ClickAsync(new MouseEventArgs { Detail = 1 });

        Assert.Equal("FREQ=WEEKLY;BYDAY=TU", _rule);
        var monday = cut.Find("[data-part=weekdays] [data-day=MO]");
        Assert.Equal(("false", "true", false), (monday.GetAttribute("aria-pressed"),
            monday.GetAttribute("aria-disabled"), monday.HasAttribute("disabled")));
        var weekdays = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Editor(cut).SetWeekdaysAsync(DayOfWeek.Monday));
        var end = await Assert.ThrowsAsync<InvalidOperationException>(() => Editor(cut).EndNeverAsync());
        Assert.Equal("This editor is read-only, so its choices can't be changed.", weekdays.Message);
        Assert.Equal(weekdays.Message, end.Message);
    }

    [Fact]
    public async Task Helpers_ShouldThrow_WhenGivenADayOrWeekOfTheMonthOutOfRange()
    {
        var editor = Editor(RenderEditor("FREQ=MONTHLY;BYMONTHDAY=2"));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => editor.SetMonthDayAsync(32));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => editor.SetMonthDayAsync(-2));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => editor.SetWeekdayOfMonthAsync(5, DayOfWeek.Friday));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => editor.SetWeekdayOfMonthAsync(0, DayOfWeek.Friday));
        Assert.Equal("FREQ=MONTHLY;BYMONTHDAY=2", _rule);
    }

    [Fact]
    public void Render_ShouldDisableEveryChoice_WhenDisabled()
    {
        var cut = RenderEditor("FREQ=WEEKLY;BYDAY=TU", parameters => parameters.Add(editor => editor.Disabled, true));

        Assert.True(cut.Find("fieldset.tb-recurrence-editor").HasAttribute("disabled"));
        Assert.All(cut.FindAll("[data-part=weekdays] button"), button => Assert.True(button.HasAttribute("disabled")));
        Assert.True(Editor(cut).IsDisabled);
    }

    [Fact]
    public void Render_ShouldStartTheWeekdaysOnTheFirstDayOfTheWeek_WhenOneIsGiven()
    {
        var cut = RenderEditor("FREQ=WEEKLY", parameters => parameters.Add(editor => editor.FirstDayOfWeek,
            DayOfWeek.Monday));

        Assert.Equal(["MO", "TU", "WE", "TH", "FR", "SA", "SU"],
            cut.FindAll("[data-part=weekdays] [data-day]").Select(button => button.GetAttribute("data-day")));
    }

    [Fact]
    public void Submit_ShouldSayTheRuleCantBeRead_WhenTheAppGaveOneTheEditorCantRead()
    {
        var submitted = 0;
        var cut = Render<TbForm>(parameters => parameters
            .Add(form => form.OnValidSubmit, (EditContext _) => submitted++)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbRecurrenceEditor>(0);
                builder.AddAttribute(1, "Label", "Repeat");
                builder.AddAttribute(2, "Value", "FREQ=HOURLY");
                builder.CloseComponent();
            })));

        cut.Find("form").Submit();

        Assert.Equal(0, submitted);
        Assert.Equal("The repeat rule can't be read.", cut.Find("fieldset > [data-part=error]").TextContent.Trim());
    }

    // The series starts on March 2.
    [Theory]
    [InlineData("FREQ=DAILY;UNTIL=20270301T235959", null, false)]
    [InlineData("FREQ=DAILY;UNTIL=20270302T000000", null, true)]
    [InlineData("FREQ=DAILY;COUNT=3", null, true)]
    // The end of March 1 in New York, and the end of March 2.
    [InlineData("FREQ=DAILY;UNTIL=20270302T045959Z", "America/New_York", false)]
    [InlineData("FREQ=DAILY;UNTIL=20270303T045959Z", "America/New_York", true)]
    // Without a zone, March 1 in UTC can already be March 2 where the series is.
    [InlineData("FREQ=DAILY;UNTIL=20270301T200000Z", null, true)]
    [InlineData("FREQ=DAILY;UNTIL=20270228T235959Z", null, false)]
    public void Submit_ShouldRefuseARuleThatEndsBeforeTheSeriesStarts_WhenTheAppGaveIt(string rule, string? zone,
        bool submits)
    {
        var submitted = false;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
            .Add(form => form.OnValidSubmit, () => submitted = true)
            .AddChildContent<TbRecurrenceEditor>(field => field.Add(editor => editor.Label, "Repeat")
                .Add(editor => editor.Value, rule).Add(editor => editor.StartDate, new DateOnly(2027, 3, 2))
                .Add(editor => editor.TimeZone, zone is null ? null : TimeZoneInfo.FindSystemTimeZoneById(zone))));

        cut.Find("form").Submit();

        Assert.Equal((submits, submits ? null : "The end date must be 3/2/2027 or later."),
            (submitted, cut.FindAll("fieldset > [data-part=error]").FirstOrDefault()?.TextContent.Trim()));
    }

    [Fact]
    public void Submit_ShouldAskForARule_WhenRequiredAndTheEventDoesNotRepeat()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbRecurrenceEditor>(0);
            builder.AddAttribute(1, "Label", "Repeat");
            builder.AddAttribute(2, "Required", true);
            builder.CloseComponent();
        })));

        cut.Find("form").Submit();

        Assert.Contains("Repeat", cut.Find("fieldset > [data-part=error]").TextContent);
        Assert.Equal("true", cut.Find("fieldset").GetAttribute("aria-invalid"));
    }

    private sealed class Walk
    {
        public string? Rule { get; set; }
    }
}
