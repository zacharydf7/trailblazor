using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Trailblazor.Tests.Components;

public class TbDateTimePickerTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly DateTime June3At2 = new(2026, 6, 3, 14, 30, 0);
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero));
    private readonly List<DateTime?> _changes = [];

    public TbDateTimePickerTests()
    {
        CultureInfo.CurrentCulture = English;
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldNameItsBoxesFromTheFieldsId_WhenGivenAnId()
    {
        var cut = Render<TbDateTimePicker<DateTime>>(parameters => parameters.Add(picker => picker.Label, "Departs")
            .AddUnmatched("id", "departs"));

        Assert.Equal("departs", cut.Find(".tb-field").Id);
        Assert.Equal("departs-date", cut.Find("[data-part=date-input]").Id);
        Assert.Equal("departs-time", cut.Find("[data-part=time-input]").Id);
    }

    [Fact]
    public void Render_ShouldDescribeTheCalendarAndClockButtonsByTheFieldsLabel_WhenLabeled()
    {
        var cut = RenderPicker(null);

        var open = cut.Find("[data-part=trigger]");
        var times = cut.Find("[data-part=toggle]");
        Assert.Equal("Choose a date", open.GetAttribute("aria-label"));
        Assert.Equal("Starts", cut.Find($"[id='{open.GetAttribute("aria-describedby")}']").TextContent.Trim());
        Assert.Equal(open.GetAttribute("aria-describedby"), times.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Render_ShouldShowTheDateAndTimeInTheirBoxes_WhenGivenAValue()
    {
        var cut = RenderPicker(June3At2);

        Assert.Equal("6/3/2026", DateBox(cut).GetAttribute("value"));
        Assert.Equal("2:30 PM", TimeText(cut));
        Assert.Equal("MM/DD/YYYY", DateBox(cut).GetAttribute("placeholder"));
        Assert.Equal("2026-06-03T14:30", cut.Find("[role=group]").GetAttribute("data-value"));
    }

    [Fact]
    public void Render_ShouldNameEachBoxAfterTheLabel_WhenInteractive()
    {
        var cut = RenderPicker(June3At2);

        var label = cut.Find("label");
        Assert.Null(label.GetAttribute("for"));
        Assert.Equal(label.Id, cut.Find("[role=group]").GetAttribute("aria-labelledby"));
        Assert.Equal(["Date", "Time"], new[] { DateBox(cut), TimeBox(cut) }.Select(box =>
            cut.Find($"#{box.GetAttribute("aria-labelledby")!.Split(' ')[1]}").TextContent));
        Assert.StartsWith(label.Id + " ", TimeBox(cut).GetAttribute("aria-labelledby"));
    }

    [Fact]
    public async Task Change_ShouldReadAndShowAGregorianYear_WhenTheCulturesCalendarIsAnother()
    {
        var cut = RenderPicker(June3At2, culture: CultureInfo.GetCultureInfo("th-TH"));

        Assert.Equal("3/6/2026", DateBox(cut).GetAttribute("value"));
        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "12/6/2026" });

        Assert.Equal([new DateTime(2026, 6, 12, 14, 30, 0)], _changes);
    }

    // The date box's width in the stylesheet is its longest date in characters: the longest month and weekday names
    // and a two-digit day. The time box sizes itself to drawn copies of its widest times.
    [Theory]
    [InlineData("en-US", null, false, 10, "10:48 AM|12:48 PM|8:48 PM|10:48 PM")]
    [InlineData("en-US", "dddd, MMMM d, yyyy", false, 29, "10:48 AM|12:48 PM|8:48 PM|10:48 PM")]
    [InlineData("en-US", "M/d/y", true, 8, "10:48:48 AM|12:48:48 PM|8:48:48 PM|10:48:48 PM")]
    [InlineData("de-DE", null, false, 10, "10:48|12:48|20:48|22:48")]
    public void Render_ShouldSizeEachBoxToItsLongestTexts_WhenGivenAFormatAndCulture(string culture, string? format,
        bool seconds, int dateChars, string times)
    {
        var cut = RenderPicker(null, parameters => parameters.Add(picker => picker.Format, format)
            .Add(picker => picker.Step, seconds ? TimeSpan.FromSeconds(30) : null),
            culture: CultureInfo.GetCultureInfo(culture));

        Assert.Equal($"--_tb-date-time-date-chars: {dateChars}", cut.Find("[role=group]").GetAttribute("style"));
        // Newer ICU versions write a narrow no-break space before AM and PM.
        Assert.Equal(times.Replace('|', '\n'),
            cut.Find(".tb-date-time__time-box").GetAttribute("data-times")?.Replace('\u202F', ' '));
    }

    [Fact]
    public async Task Change_ShouldReadTheDate_WhenItLeavesOutLeadingZeros()
    {
        var cut = RenderPicker(June3At2, culture: CultureInfo.GetCultureInfo("de-DE"));

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "1.6.2026" });

        Assert.Equal([new DateTime(2026, 6, 1, 14, 30, 0)], _changes);
    }

    [Fact]
    public async Task Change_ShouldKeepTheTime_WhenADateIsTyped()
    {
        var cut = RenderPicker(June3At2);

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/12/2026" });

        Assert.Equal([new DateTime(2026, 6, 12, 14, 30, 0)], _changes);
    }

    [Fact]
    public async Task Change_ShouldKeepTheDate_WhenATimeIsGiven()
    {
        var cut = RenderPicker(June3At2);

        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = "09:15" });

        Assert.Equal([new DateTime(2026, 6, 3, 9, 15, 0)], _changes);
    }

    [Fact]
    public async Task Change_ShouldBeMidnight_WhenADateIsTypedWithNoTime()
    {
        var cut = RenderPicker(null);

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/12/2026" });

        Assert.Equal([new DateTime(2026, 6, 12)], _changes);
        Assert.Equal("12:00 AM", TimeText(cut));
    }

    [Fact]
    public async Task Change_ShouldWaitForADate_WhenATimeIsGivenFirst()
    {
        var cut = RenderPicker(null);

        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = "09:15" });
        Assert.Empty(_changes);
        Assert.Equal("09:15", TimeBox(cut).GetAttribute("value"));
        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/12/2026" });

        Assert.Equal([new DateTime(2026, 6, 12, 9, 15, 0)], _changes);
    }

    [Fact]
    public async Task Change_ShouldClearTheValueAndKeepTheTime_WhenTheDateIsCleared()
    {
        var cut = RenderPicker(June3At2);

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "" });

        Assert.Equal([(DateTime?)null], _changes);
        Assert.Equal("2:30 PM", TimeText(cut));
    }

    [Fact]
    public async Task Change_ShouldBeMidnight_WhenTheTimeIsCleared()
    {
        var cut = RenderPicker(June3At2);

        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = "" });

        Assert.Equal([new DateTime(2026, 6, 3)], _changes);
    }

    [Fact]
    public async Task Change_ShouldShowAMessageAndKeepTheValue_WhenTheDateCantBeRead()
    {
        var cut = RenderPicker(June3At2);

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "June 12" });

        Assert.Empty(_changes);
        Assert.Equal("Enter the date as MM/DD/YYYY.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Equal("June 12", DateBox(cut).GetAttribute("value"));
        Assert.Equal(("true", null), (DateBox(cut).GetAttribute("aria-invalid"),
            TimeBox(cut).GetAttribute("aria-invalid")));
    }

    [Fact]
    public async Task Change_ShouldTakeBackTheMessage_WhenTheDateIsFixed()
    {
        var cut = RenderPicker(June3At2);
        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "June 3" });

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/3/2026" });

        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Empty(_changes);
    }

    [Fact]
    public async Task Change_ShouldRefuseTheDate_WhenIsDateDisabledRulesItOut()
    {
        var cut = RenderPicker(June3At2, parameters => parameters.Add(picker => picker.IsDateDisabled,
            date => date.DayOfWeek == DayOfWeek.Sunday));

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/7/2026" });

        Assert.Empty(_changes);
        Assert.Equal("6/7/2026 can't be chosen.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Theory]
    [InlineData(true, true, "6/2/2026", "Choose a date and time from 6/3/2026 3:00 PM to 6/5/2026 9:00 AM.")]
    [InlineData(true, false, "6/2/2026", "Choose 6/3/2026 3:00 PM or later.")]
    [InlineData(false, true, "6/6/2026", "Choose 6/5/2026 9:00 AM or earlier.")]
    public async Task Change_ShouldShowAMessage_WhenTheValueIsOutsideTheLimits(bool min, bool max, string date,
        string message)
    {
        var cut = RenderPicker(null, parameters =>
        {
            if (min)
            {
                parameters.Add(picker => picker.Min, new DateTime(2026, 6, 3, 15, 0, 0));
            }

            if (max)
            {
                parameters.Add(picker => picker.Max, new DateTime(2026, 6, 5, 9, 0, 0));
            }
        });

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = date });

        Assert.Equal(message, ErrorText(cut));
    }

    [Theory]
    [InlineData(null, "00:00 03:00 06:00 09:00 12:00 15:00 18:00 21:00")]
    [InlineData("2026-06-03T18:00", "15:00 18:00 21:00")]
    [InlineData("2026-06-04T18:00", "00:00 03:00 06:00 09:00 12:00 15:00 18:00 21:00")]
    [InlineData("2026-06-05T06:00", "00:00 03:00 06:00 09:00")]
    public void Render_ShouldListOnlyTheTimesThatFitTheChosenDay_WhenGivenMinAndMax(string? value, string times)
    {
        var cut = RenderPicker(value is null ? null : DateTime.Parse(value, CultureInfo.InvariantCulture),
            parameters => parameters.Add(picker => picker.Min, new DateTime(2026, 6, 3, 15, 0, 0))
                .Add(picker => picker.Max, new DateTime(2026, 6, 5, 9, 0, 0))
                .Add(picker => picker.Step, TimeSpan.FromHours(3)));

        Assert.Equal(times, ListedTimes(cut));
    }

    [Fact]
    public void Render_ShouldListTheTimesThatFitInTheShownZone_WhenGivenADateTimeOffset()
    {
        var cut = RenderOffsetPicker(new DateTimeOffset(2026, 6, 4, 1, 0, 0, TimeSpan.Zero), [], parameters =>
            parameters.Add(picker => picker.TimeZone, SevenBehind).Add(picker => picker.Step, TimeSpan.FromHours(3))
                .Add(picker => picker.Min, new DateTimeOffset(2026, 6, 3, 22, 0, 0, TimeSpan.Zero)));

        Assert.Equal("15:00 18:00 21:00", ListedTimes(cut));
    }

    [Fact]
    public async Task IsTimeDisabled_ShouldLeaveTheTimeOutOfTheListAndRefuseItTyped_WhenItRulesOneOut()
    {
        var cut = RenderPicker(June3At2, parameters => parameters.Add(picker => picker.Step, TimeSpan.FromHours(6))
            .Add(picker => picker.IsTimeDisabled, time => time == new DateTime(2026, 6, 3, 12, 0, 0)));

        Assert.Equal("00:00 06:00 18:00", ListedTimes(cut));
        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = "12:00" });
        Assert.Equal("6/3/2026 12:00 PM can't be chosen.", ErrorText(cut));

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/4/2026" });
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Equal("00:00 06:00 12:00 18:00", ListedTimes(cut));
    }

    // June 3 at 2 AM in UTC is still June 2 in the zone the picker shows.
    [Theory]
    [InlineData(2, "6/2/2026 can't be chosen.")]
    [InlineData(3, null)]
    public async Task Submit_ShouldRefuseADayThatCantBeChosen_WhenTheAppSetIt(int disabledDay, string? message)
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
            .AddChildContent<TbDateTimePicker<DateTimeOffset>>(field => field.Add(picker => picker.Label, "Starts")
                .Add(picker => picker.Culture, English)
                .Add(picker => picker.Value, new DateTimeOffset(2026, 6, 3, 2, 0, 0, TimeSpan.Zero))
                .Add(picker => picker.TimeZone, SevenBehind)
                .Add(picker => picker.IsDateDisabled, day => day.Day == disabledDay)));

        await cut.Find("form").SubmitAsync();

        Assert.Equal(message, cut.FindAll("[data-part=error]").SingleOrDefault()?.TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldStillListTheDaysTimes_WhenTheAppSetADayThatCantBeChosen()
    {
        var cut = RenderPicker(June3At2, parameters => parameters.Add(picker => picker.Step, TimeSpan.FromHours(6))
            .Add(picker => picker.IsDateDisabled, _ => true));

        Assert.Equal("00:00 06:00 12:00 18:00", ListedTimes(cut));
    }

    // 8 PM in UTC is 1 PM in the zone the picker shows.
    [Theory]
    [InlineData(13, true)]
    [InlineData(20, false)]
    public async Task IsTimeDisabled_ShouldGetTheTimeInTheShownZone_WhenGivenADateTimeOffset(int hour, bool refused)
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
            .AddChildContent<TbDateTimePicker<DateTimeOffset>>(field => field.Add(picker => picker.Label, "Starts")
                .Add(picker => picker.Value, new DateTimeOffset(2026, 6, 3, 20, 0, 0, TimeSpan.Zero))
                .Add(picker => picker.TimeZone, SevenBehind)
                .Add(picker => picker.IsTimeDisabled, time => time.Hour == hour)));

        await cut.Find("form").SubmitAsync();

        Assert.Equal(refused, cut.FindAll("[data-part=error]").Count == 1);
    }

    [Theory]
    [InlineData(15, 0, "2026-06-03T15:00")]
    [InlineData(23, 45, "2026-06-03T00:00")]
    public async Task Change_ShouldTakeTheFirstListedTimeOrMidnight_WhenADateWithNoTimeStartsBeforeMin(int hour,
        int minute, string expected)
    {
        var cut = RenderPicker(null, parameters => parameters
            .Add(picker => picker.Min, new DateTime(2026, 6, 3, hour, minute, 0)));

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/3/2026" });

        Assert.Equal([DateTime.Parse(expected, CultureInfo.InvariantCulture)], _changes);
        Assert.Equal(hour == 23, cut.FindAll("[data-part=error]").Count == 1);
    }

    [Fact]
    public async Task Render_ShouldListTheTypedDaysTimes_WhenTheTimeCantBeRead()
    {
        var cut = RenderPicker(null, parameters => parameters.Add(picker => picker.Step, TimeSpan.FromHours(6))
            .Add(picker => picker.Min, new DateTime(2026, 6, 3, 15, 0, 0)));
        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = "3ish" });

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/3/2026" });

        Assert.Equal("18:00", ListedTimes(cut));
    }

    [Theory]
    [InlineData(null, "Nothing to choose from")]
    [InlineData("Fully booked", "Fully booked")]
    public void Render_ShouldSayThereIsNothingToChoose_WhenNoTimeFitsTheDay(string? label, string message)
    {
        var cut = RenderPicker(June3At2, parameters => parameters.Add(picker => picker.IsTimeDisabled, _ => true)
            .Add(picker => picker.Labels, new DateTimePickerLabels { EmptyTimes = label }));

        Assert.Equal("", ListedTimes(cut));
        var status = cut.Find($"#{cut.Find("[role=listbox]").GetAttribute("aria-describedby")}");
        Assert.Equal(message, status.TextContent.Trim());
    }

    // The first and last moments there are, in a zone ahead of UTC and one behind.
    [Theory]
    [InlineData(false, 9, "09:00 12:00 15:00 18:00 21:00")]
    [InlineData(true, -5, "00:00 03:00 06:00 09:00 12:00 15:00 18:00")]
    public void Render_ShouldListTheTimesADateTimeOffsetCanHold_WhenTheDayIsItsFirstOrLast(bool last, int offset,
        string times)
    {
        var cut = RenderOffsetPicker(last ? DateTimeOffset.MaxValue : DateTimeOffset.MinValue, [], parameters =>
            parameters.Add(picker => picker.Step, TimeSpan.FromHours(3)).Add(picker => picker.TimeZone,
                TimeZoneInfo.CreateCustomTimeZone("Trail", TimeSpan.FromHours(offset), "Trail", "Trail")));

        Assert.Equal(times, ListedTimes(cut));
    }

    [Fact]
    public async Task IsTimeDisabled_ShouldNameTheSeconds_WhenTheStepHasThem()
    {
        var cut = RenderPicker(June3At2, parameters => parameters.Add(picker => picker.Step, TimeSpan.FromSeconds(30))
            .Add(picker => picker.IsTimeDisabled, time => time.Second == 30));

        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = "12:00:30" });

        Assert.Equal("6/3/2026 12:00:30 PM can't be chosen.", ErrorText(cut));
    }

    [Fact]
    public async Task Change_ShouldKeepTheTimeWithAMessage_WhenItCantBeChosenOnTheNewDay()
    {
        var cut = RenderPicker(new DateTime(2026, 6, 4, 14, 0, 0), parameters => parameters
            .Add(picker => picker.Min, new DateTime(2026, 6, 3, 15, 0, 0)));

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/3/2026" });

        Assert.Equal([new DateTime(2026, 6, 3, 14, 0, 0)], _changes);
        Assert.Equal("Choose 6/3/2026 3:00 PM or later.", ErrorText(cut));
    }

    [Fact]
    public async Task Change_ShouldShowNoMessage_WhenTheValueIsOnTheLimit()
    {
        var cut = RenderPicker(null, parameters => parameters.Add(picker => picker.Min, June3At2));

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/3/2026" });
        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = "14:30" });

        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Render_ShouldLimitTheCalendarToTheDaysOfMinAndMax_WhenGivenThem()
    {
        var cut = RenderPicker(June3At2, parameters => parameters.Add(picker => picker.Min, June3At2)
            .Add(picker => picker.Max, new DateTime(2026, 6, 5, 9, 0, 0)));

        Assert.Null(cut.Find("[role=grid] [data-date='2026-06-03']").GetAttribute("aria-disabled"));
        Assert.Null(cut.Find("[role=grid] [data-date='2026-06-05']").GetAttribute("aria-disabled"));
        Assert.Equal("true", cut.Find("[role=grid] [data-date='2026-06-06']").GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task Pick_ShouldSetTheDateAndKeepTheTime_WhenADayIsClicked()
    {
        var cut = RenderPicker(June3At2);

        await cut.Find("[role=grid] [data-date='2026-06-09']").ClickAsync(new MouseEventArgs());

        Assert.Equal([new DateTime(2026, 6, 9, 14, 30, 0)], _changes);
        Assert.Equal("6/9/2026", DateBox(cut).GetAttribute("value"));
    }

    [Theory]
    [InlineData(nameof(TbDateTimePicker<DateTime>.Disabled))]
    [InlineData(nameof(TbDateTimePicker<DateTime>.ReadOnly))]
    public void Render_ShouldTurnOffTheCalendarButton_WhenTheFieldIsTurnedOff(string state)
    {
        var cut = RenderPicker(June3At2, parameters => parameters.Add(
            state == "Disabled" ? picker => picker.Disabled : picker => picker.ReadOnly, true));

        Assert.True(cut.Find("[data-part=popover] [aria-haspopup]").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("[data-part=toggle]"));
    }

    [Fact]
    public async Task Pick_ShouldTakeTheDayAsPicked_WhenTheFormatHasATwoDigitYear()
    {
        var cut = RenderPicker(new DateTime(2060, 6, 3, 14, 30, 0),
            parameters => parameters.Add(picker => picker.Format, "M/d/yy"));

        await cut.Find("[role=grid] [data-date='2060-06-09']").ClickAsync(new MouseEventArgs());

        Assert.Equal([new DateTime(2060, 6, 9, 14, 30, 0)], _changes);
    }

    [Fact]
    public async Task Render_ShouldDropTypedText_WhenTheParentSetsANewValue()
    {
        var cut = RenderPicker(null);
        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = "09:15" });

        cut.Render(parameters => parameters.Add(picker => picker.Value, June3At2));

        Assert.Equal("2:30 PM", TimeText(cut));
    }

    [Fact]
    public async Task Reset_ShouldDropTypedText_WhenTheFormResets()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbDateTimePicker<DateTime>>(0);
            builder.AddAttribute(1, nameof(TbDateTimePicker<DateTime>.Label), "Starts");
            builder.AddAttribute(2, nameof(TbDateTimePicker<DateTime>.Culture), English);
            builder.AddAttribute(3, nameof(TbDateTimePicker<DateTime>.Value), (DateTime?)June3At2);
            builder.CloseComponent();
        })));
        await cut.Find("input[data-part=date-input]").ChangeAsync(new ChangeEventArgs { Value = "June 9" });

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Equal("6/3/2026", cut.Find("input[data-part=date-input]").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public async Task Clear_ShouldClearBothBoxesAndFocusTheDateBox_WhenPressed()
    {
        var cut = RenderPicker(June3At2, parameters => parameters.Add(picker => picker.Clearable, true));

        await cut.Find("[data-part=clear]").ClickAsync(new MouseEventArgs());

        Assert.Equal([(DateTime?)null], _changes);
        Assert.Equal((null, null), (DateBox(cut).GetAttribute("value"), TimeBox(cut).GetAttribute("value")));
        Assert.Empty(cut.FindAll("[data-part=clear]"));
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public async Task Change_ShouldKeepTheKind_WhenTheDateTimeIsUtc()
    {
        var cut = RenderPicker(DateTime.SpecifyKind(June3At2, DateTimeKind.Utc));

        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = "09:15" });

        Assert.Equal(DateTimeKind.Utc, Assert.Single(_changes)!.Value.Kind);
    }

    [Fact]
    public void Render_ShouldListATimeForEachHalfHourWithTheChosenOneSelected_WhenInteractive()
    {
        var cut = RenderPicker(new DateTime(2026, 6, 3, 14, 30, 0));

        var options = cut.FindAll("[data-part=option]");
        Assert.Equal(48, options.Count);
        Assert.Equal(TimeBox(cut).GetAttribute("aria-controls"), cut.Find("[role=listbox]").Id);
        Assert.Equal("true", cut.Find("[data-time='14:30']").GetAttribute("aria-selected"));
        Assert.Equal("14:30", cut.Find("[data-start]").GetAttribute("data-time"));
        Assert.Equal("Choose a time", cut.Find("[data-part=toggle]").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Click_ShouldSetTheTimeOnTheChosenDay_WhenATimeInTheListIsClicked()
    {
        var cut = RenderPicker(new DateTime(2026, 6, 3, 14, 30, 0));

        await cut.Find("[data-time='09:00']").ClickAsync();

        Assert.Equal(new DateTime(2026, 6, 3, 9, 0, 0), Assert.Single(_changes));
        Assert.Equal("9:00 AM", TimeText(cut));
    }

    [Theory]
    [InlineData("4:45 PM")]
    [InlineData("16:45")]
    public async Task Change_ShouldReadTheTime_WhenTypedInTheCulturesFormOrIn24HourForm(string text)
    {
        var cut = RenderPicker(new DateTime(2026, 6, 3, 14, 30, 0));

        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = text });

        Assert.Equal(new DateTime(2026, 6, 3, 16, 45, 0), Assert.Single(_changes));
    }

    [Fact]
    public async Task Change_ShouldShowAndReadTwentyFourHourTimes_WhenTheCultureWritesThem()
    {
        var cut = RenderPicker(new DateTime(2026, 6, 3, 14, 30, 0), culture: CultureInfo.GetCultureInfo("de-DE"));
        Assert.Equal(("14:30", "09:30"), (TimeText(cut), cut.Find("[data-time='09:30']").TextContent));

        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = "16:45" });

        Assert.Equal(new DateTime(2026, 6, 3, 16, 45, 0), Assert.Single(_changes));
    }

    [Fact]
    public void Render_ShouldListATimeForEachStep_WhenGivenAStep()
    {
        var cut = RenderPicker(null, parameters => parameters.Add(picker => picker.Step, TimeSpan.FromMinutes(15)));

        var times = cut.FindAll("[data-part=option]").Select(option => option.GetAttribute("data-time")).ToList();
        Assert.Equal((96, "00:15", "23:45"), (times.Count, times[1], times[^1]));
    }

    [Fact]
    public void Render_ShouldShowSeconds_WhenTheStepIsUnderAMinute()
    {
        var cut = RenderPicker(new DateTime(2026, 6, 3, 14, 30, 15),
            parameters => parameters.Add(picker => picker.Step, TimeSpan.FromSeconds(5)));

        Assert.Equal("2:30:15 PM", TimeText(cut));
    }

    [Fact]
    public async Task Change_ShouldShowAndSetTheTimeInTheCascadedZone_WhenOneIsCascaded()
    {
        var changes = new List<DateTimeOffset?>();
        // 14:30 at UTC+5 is 9:30 at UTC; the cascaded zone is UTC−7, where it's 2:30 in the morning.
        var cut = RenderOffsetPicker(new DateTimeOffset(June3At2, TimeSpan.FromHours(5)), changes,
            cascaded: Zone(-7));
        Assert.Equal(("6/3/2026", "2:30 AM"), (DateBox(cut).GetAttribute("value"), TimeText(cut)));

        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = "09:15" });

        Assert.Equal([new DateTimeOffset(2026, 6, 3, 9, 15, 0, TimeSpan.FromHours(-7))], changes);
    }

    [Fact]
    public async Task Change_ShouldShowAndSetTheTimeInTheAppsZone_WhenTheOptionsGiveOne()
    {
        Services.Configure<TrailblazorOptions>(options => options.Times.TimeZone = Zone(-7));
        _time.SetLocalTimeZone(Zone(9));
        var changes = new List<DateTimeOffset?>();
        var cut = RenderOffsetPicker(new DateTimeOffset(June3At2, TimeSpan.Zero), changes);
        Assert.Equal("7:30 AM", TimeText(cut));

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/12/2026" });

        Assert.Equal([new DateTimeOffset(2026, 6, 12, 7, 30, 0, TimeSpan.FromHours(-7))], changes);
    }

    [Fact]
    public void TimeZone_ShouldWin_WhenAZoneIsAlsoCascadedAndInTheOptions()
    {
        Services.Configure<TrailblazorOptions>(options => options.Times.TimeZone = Zone(-7));

        var cut = RenderOffsetPicker(new DateTimeOffset(June3At2, TimeSpan.Zero), [], cascaded: Zone(9),
            configure: parameters => parameters.Add(picker => picker.TimeZone, Zone(2)));

        Assert.Equal("4:30 PM", TimeText(cut));
    }

    private static TimeZoneInfo Zone(int hours) =>
        TimeZoneInfo.CreateCustomTimeZone($"UTC{hours}", TimeSpan.FromHours(hours), $"UTC{hours}", $"UTC{hours}");

    [Fact]
    public async Task Change_ShouldTakeTheOffsetOfTheAppsTimeZone_WhenTheFirstValueIsChosen()
    {
        _time.SetLocalTimeZone(SevenBehind);
        var changes = new List<DateTimeOffset?>();
        var cut = RenderOffsetPicker(null, changes);

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "6/12/2026" });

        Assert.Equal([new DateTimeOffset(2026, 6, 12, 0, 0, 0, TimeSpan.FromHours(-7))], changes);
    }

    [Fact]
    public async Task Change_ShouldTakeTheZonesOffsetForThatDate_WhenGivenATimeZone()
    {
        var summer = TimeZoneInfo.CreateCustomTimeZone("Trail", TimeSpan.FromHours(-8), "Trail", "Trail", "Trail",
        [
            TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date,
                TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 1),
                TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 1)),
        ]);
        var changes = new List<DateTimeOffset?>();
        var cut = RenderOffsetPicker(new DateTimeOffset(June3At2, TimeSpan.FromHours(-7)), changes,
            parameters => parameters.Add(picker => picker.TimeZone, summer));

        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "12/3/2026" });

        Assert.Equal([new DateTimeOffset(2026, 12, 3, 14, 30, 0, TimeSpan.FromHours(-8))], changes);
    }

    // New York's clocks went forward from 2:00 to 3:00 on March 8, 2026, and back from 2:00 to 1:00 on November 1.
    [Theory]
    [InlineData("2026-11-01T00:00-04:00", "01:30", "2026-11-01T01:30-04:00")]
    [InlineData("2026-03-08T00:00-05:00", "02:30", "2026-03-08T03:30-04:00")]
    public async Task Change_ShouldTakeTheFirstTimeOrMovePastTheGap_WhenTheClocksChangeAtTheChosenTime(string value,
        string time, string expected)
    {
        var changes = new List<DateTimeOffset?>();
        var cut = RenderOffsetPicker(DateTimeOffset.Parse(value, CultureInfo.InvariantCulture), changes,
            parameters => parameters.Add(picker => picker.TimeZone,
                TimeZoneInfo.FindSystemTimeZoneById("America/New_York")));

        await TimeBox(cut).ChangeAsync(new ChangeEventArgs { Value = time });

        var chosen = Assert.Single(changes);
        Assert.Equal(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture), chosen);
        Assert.Equal(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture).Offset, chosen?.Offset);
    }

    [Theory]
    [InlineData(900, "2026-06-03T14:30", null)]
    [InlineData(30, "2026-06-03T14:30:00", "1")]
    public void Render_ShouldShowTheBrowsersDateAndTimeBox_WhenStatic(int seconds, string value, string? step)
    {
        SetRendererInfo(new RendererInfo("Static", false));
        var cut = RenderPicker(June3At2, parameters => parameters.Add(picker => picker.Min, June3At2)
            .Add(picker => picker.Step, TimeSpan.FromSeconds(seconds)));

        var input = cut.Find("input[type=datetime-local]");
        Assert.Equal((value, value, step), (input.GetAttribute("value"), input.GetAttribute("min"),
            input.GetAttribute("step")));
        Assert.Equal(input.Id, cut.Find("label").GetAttribute("for"));
        Assert.Empty(cut.FindAll("[role=grid]"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheTypeIsntADateTime()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Render<TbDateTimePicker<DateOnly>>());

        Assert.Contains("DateOnly", failure.Message);
    }

    // Newer ICU versions write a narrow no-break space before AM and PM.
    private static string ErrorText(IRenderedComponent<IComponent> cut) =>
        cut.Find("[data-part=error]").TextContent.Trim().Replace('\u202F', ' ');

    private static AngleSharp.Dom.IElement DateBox(IRenderedComponent<IComponent> cut) =>
        cut.Find("input[data-part=date-input]");

    // Newer ICU versions write a narrow no-break space before AM and PM.
    private static string TimeText(IRenderedComponent<IComponent> cut) =>
        TimeBox(cut).GetAttribute("value")?.Replace('\u202F', ' ') ?? "";

    private static AngleSharp.Dom.IElement TimeBox(IRenderedComponent<IComponent> cut) =>
        cut.Find("input[data-part=time-input]");

    [Fact]
    public async Task Open_ShouldFollowOnlyANewValueFromTheParent_WhenTheUserClosesTheCalendar()
    {
        var opens = new List<bool>();
        var cut = RenderPicker(null, parameters => parameters.Add(picker => picker.Open, true)
            .Add(picker => picker.OpenChanged, (bool open) => opens.Add(open)));
        var popover = cut.FindComponent<TbPopover>();
        Assert.True(popover.Instance.Open);

        await cut.InvokeAsync(() => popover.Instance.OpenChanged.InvokeAsync(false));
        cut.Render(parameters => parameters.Add(picker => picker.Open, true));

        Assert.Equal([false], opens);
        Assert.False(cut.FindComponent<TbPopover>().Instance.Open);
    }

    [Fact]
    public async Task Typing_ShouldReachThePicker_WhenItRendersBetweenATestReadingTheDateBoxAndRaisingItsEvent()
    {
        var cut = RenderPicker(June3At2);
        var handler = HandlerIds.Read(DateBox(cut), "onchange");

        // Stands in for a background continuation rendering the picker after the test has read its handler id.
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, handler, cut.ComponentId, "6/4/2026",
            new ChangeEventArgs { Value = "6/4/2026" });

        Assert.Equal([new DateTime(2026, 6, 4, 14, 30, 0)], _changes);
    }

    [Fact]
    public void ShowWeekNumbers_ShouldShowThemInTheCalendar_WhenSet()
    {
        var cut = RenderPicker(new DateTime(2026, 6, 3, 9, 0, 0),
            parameters => parameters.Add(picker => picker.ShowWeekNumbers, true));

        Assert.Equal(5, cut.FindAll("[role=grid] [data-part=week]").Count);
    }

    [Fact]
    public void FirstDayOfWeek_ShouldStartEachWeekOnIt_WhenSet()
    {
        var cut = RenderPicker(new DateTime(2026, 6, 3, 9, 0, 0),
            parameters => parameters.Add(picker => picker.FirstDayOfWeek, DayOfWeek.Monday));

        Assert.Equal("Monday", cut.Find("[role=grid] th").GetAttribute("abbr"));
    }

    [Fact]
    public void DayTemplate_ShouldShowUnderTheDayAndKeepItsNameAndState_WhenGiven()
    {
        var cut = RenderPicker(June3At2, parameters => parameters.Add(picker => picker.IsDateDisabled,
            date => date.Day == 9).Add(picker => picker.DayTemplate,
            date => builder => builder.AddContent(0, $"{date.Day} booked")));

        var booked = cut.Find("[role=grid] [data-date='2026-06-09']");
        var chosen = cut.Find("[role=grid] [data-date='2026-06-03']");
        Assert.Equal("9 booked", cut.Find($"[id='{booked.GetAttribute("aria-describedby")}']").TextContent.Trim());
        Assert.Equal("Tuesday, June 9, 2026", booked.GetAttribute("aria-label"));
        Assert.Equal("true", booked.GetAttribute("aria-disabled"));
        Assert.Equal("true", chosen.ParentElement!.GetAttribute("aria-selected"));
    }

    [Fact]
    public async Task MonthChanged_ShouldReportEachMonthShown_WhenTheCalendarPagesAndCloses()
    {
        var months = new List<DateOnly?>();
        var cut = RenderPicker(June3At2, parameters => parameters.Add(picker => picker.Open, true)
            .Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));

        await cut.Find("[data-part=popover] [data-part=next]").ClickAsync(new MouseEventArgs());
        await cut.InvokeAsync(() => cut.FindComponent<TbPopover>().Instance.OpenChanged.InvokeAsync(false));

        Assert.Equal([new DateOnly(2026, 6, 1), new DateOnly(2026, 7, 1), new DateOnly(2026, 6, 1)], months);
    }

    [Fact]
    public async Task DefaultMonth_ShouldShowAgainOnlyWhileTheFieldIsEmpty_WhenTheCalendarClosesOrTheTimeIsCleared()
    {
        var months = new List<DateOnly?>();
        var cut = RenderPicker(null, parameters => parameters.Add(picker => picker.Open, true)
            .Add(picker => picker.DefaultMonth, new DateOnly(2027, 9, 20))
            .Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));

        await cut.Find("[data-part=popover] [data-part=next]").ClickAsync(new MouseEventArgs());
        await cut.InvokeAsync(() => cut.FindComponent<TbPopover>().Instance.OpenChanged.InvokeAsync(false));
        cut.Render(parameters => parameters.Add(picker => picker.Value, June3At2));
        cut.Render(parameters => parameters.Add(picker => picker.Value, null));

        Assert.Equal([new DateOnly(2027, 9, 1), new DateOnly(2027, 10, 1), new DateOnly(2027, 9, 1),
            new DateOnly(2026, 6, 1), new DateOnly(2027, 9, 1)], months);
    }

    [Theory]
    [InlineData(null, "2026-06-01")]
    [InlineData("2027-09-20", "2027-09-01")]
    public void Clear_ShouldShowTheDefaultMonthOrTodays_WhenTheFieldStartedWithADate(string? month, string shown)
    {
        var months = new List<DateOnly?>();
        var cut = RenderPicker(new DateTime(2019, 6, 3, 14, 0, 0), parameters => parameters
            .Add(picker => picker.Clearable, true)
            .Add(picker => picker.DefaultMonth,
                month is null ? null : DateOnly.Parse(month, CultureInfo.InvariantCulture))
            .Add(picker => picker.MonthChanged, (DateOnly? changed) => months.Add(changed)));

        cut.Find("[data-part=clear]").Click();

        Assert.Equal([new DateOnly(2019, 6, 1), DateOnly.Parse(shown, CultureInfo.InvariantCulture)], months);
    }

    [Fact]
    public async Task Clear_ShouldCountItsCommitOnceMonthChangedHasFinished_WhenTheHandlerIsSlow()
    {
        var loading = new TaskCompletionSource();
        var cut = RenderPicker(new DateTime(2019, 6, 3, 14, 0, 0), parameters => parameters
            .Add(picker => picker.Clearable, true)
            .Add(picker => picker.MonthChanged,
                (DateOnly? month) => month?.Year == 2019 ? Task.CompletedTask : loading.Task));
        var before = cut.Find("[data-commits]").GetAttribute("data-commits");

        var clearing = cut.Find("[data-part=clear]").ClickAsync(new MouseEventArgs());
        var during = cut.Find("[data-commits]").GetAttribute("data-commits");
        await cut.InvokeAsync(loading.SetResult);
        await clearing;

        Assert.Equal(before, during);
        Assert.NotEqual(before, cut.Find("[data-commits]").GetAttribute("data-commits"));
    }

    [Fact]
    public void Calendar_ShouldShowTodaysMonthAgain_WhenTheAppTakesTheDateAway()
    {
        var months = new List<DateOnly?>();
        var cut = RenderPicker(new DateTime(2019, 6, 3, 14, 0, 0), parameters => parameters
            .Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));

        cut.Render(parameters => parameters.Add(picker => picker.Value, null));

        Assert.Equal([new DateOnly(2019, 6, 1), new DateOnly(2026, 6, 1)], months);
    }

    [Fact]
    public async Task ChoosePreset_ShouldTakeItsDateAndTimeInPlaceOfTypedText_WhenThePresetIsChosen()
    {
        var opens = new List<bool>();
        var cut = RenderPicker(June3At2, parameters => parameters
            .Add(picker => picker.Presets, [new("Tomorrow at 9", new DateTime(2026, 6, 16, 9, 0, 0))])
            .Add(picker => picker.OpenChanged, (bool open) => opens.Add(open)));
        await DateBox(cut).ChangeAsync(new ChangeEventArgs { Value = "not a date" });
        cut.Render(parameters => parameters.Add(picker => picker.Open, true));

        await cut.Tb().DateTimePicker("Starts").ChoosePresetAsync("Tomorrow at 9");

        Assert.Equal([new DateTime(2026, 6, 16, 9, 0, 0)], _changes);
        Assert.Equal([false], opens);
        cut.Render(parameters => parameters.Add(picker => picker.Value, _changes[0]));
        Assert.Equal("6/16/2026", DateBox(cut).GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Theory]
    [InlineData("As it is")]
    [InlineData("Tomorrow at 9")]
    public async Task ChoosePreset_ShouldShowTheChosenMonthNextTime_WhenTheCalendarWasMovedOrShowsMonths(string preset)
    {
        var cut = RenderPicker(June3At2, parameters => parameters.Add(picker => picker.Presets,
            [new("As it is", June3At2), new("Tomorrow at 9", new DateTime(2026, 6, 16, 9, 0, 0))]));

        await cut.Find("[data-part=next]").ClickAsync(new());
        await cut.Find("[data-part=title]").ClickAsync(new());
        Assert.NotEmpty(cut.FindAll("[data-part=month]"));

        await cut.Tb().DateTimePicker("Starts").ChoosePresetAsync(preset);

        Assert.Empty(cut.FindAll("[data-part=month]"));
        Assert.Equal("June 2026", cut.Find("[data-part=title]").TextContent.Trim());
    }

    [Fact]
    public void Presets_ShouldTurnOffThoseThatCantBeChosen_WhenTheDayTheTimeOrTheMomentIsRuledOut()
    {
        var cut = RenderPicker(June3At2, parameters => parameters
            .Add(picker => picker.Presets,
            [
                new("Free", new DateTime(2026, 6, 16, 9, 0, 0)), new("At noon", new DateTime(2026, 6, 16, 12, 0, 0)),
                new("On the 17th", new DateTime(2026, 6, 17, 9, 0, 0)), new("Too late", new DateTime(2026, 6, 18, 17, 0, 0)),
            ])
            .Add(picker => picker.IsTimeDisabled, time => time.Hour == 12)
            .Add(picker => picker.IsDateDisabled, date => date.Day == 17)
            .Add(picker => picker.Max, new DateTime(2026, 6, 18, 16, 0, 0)));

        Assert.Equal([("Free", false), ("At noon", true), ("On the 17th", true), ("Too late", true)],
            cut.FindAll("[data-part=preset]")
                .Select(preset => (preset.TextContent.Trim(), preset.HasAttribute("disabled"))));
    }

    [Fact]
    public async Task ChoosePreset_ShouldGiveTheMomentInThePickersZone_WhenThePresetHasAnotherOffset()
    {
        var changes = new List<DateTimeOffset?>();
        var nineInUtc = new DateTimeOffset(2026, 6, 16, 9, 0, 0, TimeSpan.Zero);
        var cut = RenderOffsetPicker(null, changes, parameters => parameters.Add(picker => picker.TimeZone, SevenBehind)
            .Add(picker => picker.Presets, [new("Launch", nineInUtc)]));

        await cut.Tb().DateTimePicker("Starts").ChoosePresetAsync("Launch");

        Assert.Equal((nineInUtc, TimeSpan.FromHours(-7)), (changes.Single(), changes.Single()!.Value.Offset));
    }

    private static readonly TimeZoneInfo SevenBehind =
        TimeZoneInfo.CreateCustomTimeZone("Trail", TimeSpan.FromHours(-7), "Trail", "Trail");

    private static string ListedTimes(IRenderedComponent<IComponent> cut) =>
        string.Join(' ', cut.FindAll("[data-part=option]").Select(option => option.GetAttribute("data-time")));

    private IRenderedComponent<TbDateTimePicker<DateTime>> RenderPicker(DateTime? value,
        Action<ComponentParameterCollectionBuilder<TbDateTimePicker<DateTime>>>? configure = null,
        CultureInfo? culture = null) =>
        Render<TbDateTimePicker<DateTime>>(parameters =>
        {
            parameters.Add(picker => picker.Value, value).Add(picker => picker.Label, "Starts")
                .Add(picker => picker.Culture, culture ?? English)
                .Add(picker => picker.ValueChanged, (DateTime? time) => _changes.Add(time));
            configure?.Invoke(parameters);
        }).DrawPopups();

    private IRenderedComponent<TbDateTimePicker<DateTimeOffset>> RenderOffsetPicker(DateTimeOffset? value,
        List<DateTimeOffset?> changes,
        Action<ComponentParameterCollectionBuilder<TbDateTimePicker<DateTimeOffset>>>? configure = null,
        TimeZoneInfo? cascaded = null)
    {
        void Picker(ComponentParameterCollectionBuilder<TbDateTimePicker<DateTimeOffset>> parameters)
        {
            parameters.Add(picker => picker.Value, value).Add(picker => picker.Label, "Starts")
                .Add(picker => picker.Culture, English)
                .Add(picker => picker.ValueChanged, (DateTimeOffset? time) => changes.Add(time));
            configure?.Invoke(parameters);
        }

        if (cascaded is null)
        {
            return Render<TbDateTimePicker<DateTimeOffset>>(Picker);
        }

        var host = Render<CascadingValue<TimeZoneInfo>>(parameters => parameters.Add(cascade => cascade.Value, cascaded)
            .AddChildContent<TbDateTimePicker<DateTimeOffset>>(Picker));
        return host.FindComponent<TbDateTimePicker<DateTimeOffset>>();
    }
}
