using System.Globalization;
using Bunit;
using Microsoft.JSInterop;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDateRangePickerTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private readonly List<DateRange<DateOnly>> _changes = [];

    public TbDateRangePickerTests()
    {
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero)));
        this.AddTrailblazor();
    }

    private static DateRange<DateOnly> June3To10 => new(new DateOnly(2026, 6, 3), new DateOnly(2026, 6, 10));

    private static DateRange<DateOnly> September1To4 => new(new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 4));

    [Fact]
    public void Render_ShouldNameItsBoxesFromTheFieldsId_WhenGivenAnId()
    {
        var cut = Render<TbDateRangePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Stay")
            .AddUnmatched("id", "stay"));

        Assert.Equal("stay", cut.Find(".tb-field").Id);
        Assert.Equal("stay-start", cut.Find("[data-part=start-input]").Id);
        Assert.Equal("stay-end", cut.Find("[data-part=end-input]").Id);
    }

    [Fact]
    public void Render_ShouldDescribeTheCalendarButtonByTheFieldsLabel_WhenLabeled()
    {
        var cut = RenderPicker(June3To10);

        var open = cut.Find("[data-part=trigger]");
        Assert.Equal("Choose dates", open.GetAttribute("aria-label"));
        Assert.Equal("Trip dates", cut.Find($"[id='{open.GetAttribute("aria-describedby")}']").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldShowEachDateInTheFormat_WhenGivenARange()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.Format, "yyyy-MM-dd"));

        Assert.Equal("2026-06-03", cut.Find("[data-part=start-input]").GetAttribute("value"));
        Assert.Equal("2026-06-10", cut.Find("[data-part=end-input]").GetAttribute("value"));
        Assert.Equal("YYYY-MM-DD", cut.Find("[data-part=start-input]").GetAttribute("placeholder"));
    }

    [Fact]
    public void Render_ShouldShowTheAppsPlaceholders_WhenTheyreSet()
    {
        var cut = RenderPicker(June3To10, parameters => parameters
            .Add(picker => picker.StartPlaceholder, "Arrive").Add(picker => picker.EndPlaceholder, "Depart"));

        Assert.Equal("Arrive", cut.Find("[data-part=start-input]").GetAttribute("placeholder"));
        Assert.Equal("Depart", cut.Find("[data-part=end-input]").GetAttribute("placeholder"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldMakeBothDateBoxesReadOnly_WhenReadOnly(bool interactive)
    {
        SetRendererInfo(new RendererInfo(interactive ? "Server" : "Static", interactive));
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.ReadOnly, true));

        Assert.True(cut.Find("[data-part=start-input]").HasAttribute("readonly"));
        Assert.True(cut.Find("[data-part=end-input]").HasAttribute("readonly"));
    }

    [Fact]
    public void Render_ShouldStartTheWeekOnTheCulturesFirstDay_WhenGivenACulture()
    {
        var cut = Render<TbDateRangePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Value, June3To10)
            .Add(picker => picker.Culture, CultureInfo.GetCultureInfo("de-DE"))).DrawPopups();

        Assert.Equal("Montag", cut.Find("[role=grid] th").GetAttribute("abbr"));
        Assert.Equal("Juni 2026", cut.Find("[data-part=month] div").TextContent.Trim());
    }

    [Fact]
    public void FirstDayOfWeek_ShouldStartEachWeekOnIt_WhenSet()
    {
        var cut = Render<TbDateRangePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Value, June3To10)
            .Add(picker => picker.Culture, CultureInfo.GetCultureInfo("de-DE"))
            .Add(picker => picker.FirstDayOfWeek, DayOfWeek.Sunday)).DrawPopups();

        Assert.Equal("Sonntag", cut.Find("[role=grid] th").GetAttribute("abbr"));
    }

    [Fact]
    public void ShowWeekNumbers_ShouldNumberEachMonthsWeeks_WhenSet()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.ShowWeekNumbers, true));

        var months = cut.FindAll("[data-part=month]");
        Assert.Equal(["23", "24", "25", "26", "27"],
            months[0].QuerySelectorAll("[data-part=week]").Select(week => week.TextContent.Trim()));
        Assert.Equal("Week 23", months[0].QuerySelector("[data-part=week]")!.GetAttribute("abbr"));
        Assert.Equal("Wk", months[0].QuerySelector("[data-part=week-heading]")!.TextContent.Trim());
    }

    [Fact]
    public void ShowWeekNumbers_ShouldWordTheColumnAndRows_WhenGivenLabels()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.ShowWeekNumbers, true)
            .Add(picker => picker.Labels,
                new DateRangePickerLabels { WeekShort = "W", Week = "Week no.", WeekNumber = "No. {0}" }));

        var heading = cut.Find("[data-part=week-heading]");
        Assert.Equal(("W", "Week no.", "No. 23"), (heading.TextContent.Trim(), heading.GetAttribute("abbr"),
            cut.Find("[data-part=week]").GetAttribute("abbr")));
    }

    [Fact]
    public void Render_ShouldOpenOnTheRangeAndMarkItAndToday_WhenGivenARange()
    {
        var cut = RenderPicker(June3To10);

        Assert.Equal("0", Day(cut, "2026-06-03").GetAttribute("tabindex"));
        Assert.Equal(8, cut.FindAll("td[aria-selected=true]").Count);
        Assert.Equal("date", Day(cut, "2026-06-15").GetAttribute("aria-current"));
    }

    [Fact]
    public void Render_ShouldSayWhichEndOfTheRangeADayIsOrThatItsInIt_WhenGivenARange()
    {
        var cut = RenderPicker(June3To10);

        Assert.Equal("Wednesday, June 3, 2026, Start date", Day(cut, "2026-06-03").GetAttribute("aria-label"));
        Assert.Equal("Friday, June 5, 2026, in range", Day(cut, "2026-06-05").GetAttribute("aria-label"));
        Assert.Equal("Wednesday, June 10, 2026, End date", Day(cut, "2026-06-10").GetAttribute("aria-label"));
        Assert.Equal("Thursday, June 11, 2026", Day(cut, "2026-06-11").GetAttribute("aria-label"));
    }

    [Fact]
    public void Render_ShouldNameEachDayWithTheNumberItShows_WhenTheCulturesLongDatePadsTheDay()
    {
        var cut = Render<TbDateRangePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Value, June3To10)
            .Add(picker => picker.Culture, CultureInfo.InvariantCulture)).DrawPopups();

        Assert.Equal("5", Day(cut, "2026-06-05").TextContent.Trim());
        Assert.Equal("Friday, 5 June 2026, in range", Day(cut, "2026-06-05").GetAttribute("aria-label"));
        Assert.Equal("Friday, 12 June 2026", Day(cut, "2026-06-12").GetAttribute("aria-label"));
    }

    [Fact]
    public void Pick_ShouldAnnounceTheChosenRange_WhenTheEndIsPicked()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPicker(June3To10);

        Day(cut, "2026-06-12").Click();
        Assert.Equal("Friday, June 12, 2026, Start date", Day(cut, "2026-06-12").GetAttribute("aria-label"));
        Day(cut, "2026-06-15").Click();

        Assert.Contains("Friday, June 12, 2026 to Monday, June 15, 2026",
            announcer.Find("[role=status]").TextContent);
    }

    [Fact]
    public void Pick_ShouldRaiseTheRangeOnce_WhenTheEndIsPicked()
    {
        var cut = RenderPicker(June3To10);

        Day(cut, "2026-06-12").Click();
        Assert.Empty(_changes);
        Day(cut, "2026-06-15").Click();

        Assert.Equal([new(new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 15))], _changes);
    }

    [Fact]
    public void Pick_ShouldStartAgain_WhenTheSecondDayIsEarlier()
    {
        var cut = RenderPicker(June3To10);

        Day(cut, "2026-06-12").Click();
        Day(cut, "2026-06-05").Click();
        Day(cut, "2026-06-08").Click();

        Assert.Equal([new(new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 8))], _changes);
    }

    [Fact]
    public void Pick_ShouldOfferOnlyEndsThatFitTheLength_WhenMinDaysAndMaxDaysAreSet()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.MinDays, 3)
            .Add(picker => picker.MaxDays, 7));

        Day(cut, "2026-06-12").Click();
        Day(cut, "2026-06-12").Click();
        Day(cut, "2026-06-13").Click();
        var offered = new[] { "2026-06-11", "2026-06-12", "2026-06-13", "2026-06-14", "2026-06-18", "2026-06-19" }
            .Select(date => Day(cut, date).GetAttribute("aria-disabled")).ToList();
        Day(cut, "2026-06-14").Click();

        Assert.Equal([null, null, "true", null, null, "true"], offered);
        Assert.Single(cut.FindAll("[aria-label='Friday, June 12, 2026, Start date']"));
        Assert.Contains("Now choose the end date. The range must be at least 3 days long. The range must be at most 7 "
            + "days long.", announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent));
        Assert.Equal([new(new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 14))], _changes);
    }

    [Fact]
    public void MinDays_ShouldSayOneDay_WhenTheLimitIsOne()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.MinDays, 1)
            .Add(picker => picker.MaxDays, 1));

        cut.Find("[data-part=end-input]").Change("6/4/2026");

        Assert.Equal("The range must be at most 1 day long.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(null, 0)]
    [InlineData(5, 3)]
    public void Render_ShouldThrow_WhenTheLengthLimitsCantBeMet(int? minDays, int? maxDays)
    {
        Assert.Throws<InvalidOperationException>(() => RenderPicker(June3To10, parameters => parameters
            .Add(picker => picker.MinDays, minDays).Add(picker => picker.MaxDays, maxDays)));
    }

    [Theory]
    [InlineData("6/4/2026", "The range must be at least 3 days long.")]
    [InlineData("6/20/2026", "The range must be at most 7 days long.")]
    public void Change_ShouldSayTheRangeIsTooShortOrLong_WhenTypedOutsideTheLength(string end, string message)
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.MinDays, 3)
            .Add(picker => picker.MaxDays, 7));

        cut.Find("[data-part=end-input]").Change(end);

        Assert.Empty(_changes);
        Assert.Equal(message, cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Pick_ShouldIgnoreTheDay_WhenItCantBeChosen()
    {
        var cut = RenderPicker(June3To10, parameters => parameters
            .Add(picker => picker.Min, new DateOnly(2026, 6, 2))
            .Add(picker => picker.IsDateDisabled, date => date.DayOfWeek == DayOfWeek.Sunday));

        Day(cut, "2026-06-01").Click();
        Day(cut, "2026-06-14").Click();

        Assert.Equal("true", Day(cut, "2026-06-14").GetAttribute("aria-disabled"));
        Assert.Equal(8, cut.FindAll("td[aria-selected=true]").Count);
        Assert.Empty(_changes);
    }

    [Fact]
    public void Render_ShouldPutOneDayInTheTabOrder_WhenTwoMonthsShow()
    {
        var cut = RenderPicker(June3To10);

        Assert.True(cut.FindAll("table").Count >= 2);
        Assert.Single(cut.FindAll("[data-part=day][tabindex='0']"));
    }

    [Fact]
    public void PreviousMonth_ShouldKeepADayInTheTabOrder_WhenPagingPastTheEarliestDate()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.Min, new DateOnly(2026, 6, 1)));

        for (var click = 0; click < 3; click++)
        {
            cut.Find("[data-part=previous-month]").Click();
        }

        Assert.Equal("2026-03-03", cut.Find("[data-part=day][tabindex='0']").GetAttribute("data-date"));
    }

    [Fact]
    public void Render_ShouldNotRaiseValueChanged_WhenTheParentSetsTheRange()
    {
        var cut = RenderPicker(June3To10);

        cut.Render(parameters => parameters.Add(picker => picker.Value,
            new DateRange<DateOnly>(new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 5))));

        Assert.Empty(_changes);
        Assert.Equal("9/1/2026", cut.Find("[data-part=start-input]").GetAttribute("value"));
        Assert.Equal("9/5/2026", cut.Find("[data-part=end-input]").GetAttribute("value"));
    }

    [Fact]
    public void Change_ShouldReadTheStart_WhenItLeavesOutLeadingZeros()
    {
        var cut = RenderPicker(June3To10, culture: CultureInfo.GetCultureInfo("de-DE"));

        cut.Find("[data-part=start-input]").Change("1.6.2026");

        Assert.Equal([new(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 10))], _changes);
    }

    [Fact]
    public void Change_ShouldCommitBothDates_WhenTheyReadInOrder()
    {
        var cut = RenderPicker(June3To10);

        cut.Find("[data-part=start-input]").Change("6/1/2026");

        Assert.Equal([new(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 10))], _changes);
    }

    [Fact]
    public void Change_ShouldReadAndShowGregorianYears_WhenTheCulturesCalendarIsAnother()
    {
        var cut = RenderPicker(June3To10, culture: CultureInfo.GetCultureInfo("th-TH"));

        Assert.Equal("3/6/2026", cut.Find("[data-part=start-input]").GetAttribute("value"));
        cut.Find("[data-part=start-input]").Change("1/6/2026");

        Assert.Equal([new(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 10))], _changes);
    }

    [Fact]
    public void Change_ShouldExplainWithTheFormatAndKeepTheText_WhenADateCantBeRead()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.Format, "dd.MM.yyyy"));

        cut.Find("[data-part=end-input]").Change("June");

        Assert.Empty(_changes);
        Assert.Equal("Enter the end date as DD.MM.YYYY.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Equal("June", cut.Find("[data-part=end-input]").GetAttribute("value"));
        Assert.Equal("true", cut.Find("[data-part=end-input]").GetAttribute("aria-invalid"));
        Assert.Null(cut.Find("[data-part=start-input]").GetAttribute("aria-invalid"));
    }

    [Fact]
    public void Change_ShouldGiveEachBoxItsOwnMessage_WhenNeitherCanBeRead()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.Error, "Pick your trip."));

        cut.Find("[data-part=start-input]").Change("soon");
        cut.Find("[data-part=end-input]").Change("later");

        Assert.Equal(["Pick your trip.", "Enter the start date as MM/DD/YYYY.", "Enter the end date as MM/DD/YYYY."],
            cut.Tb().DateRangePicker("Trip dates").Errors);
        var ids = cut.FindAll("[data-part=message]").Select(message => message.Id).ToList();
        Assert.Equal(($"{ids[0]} {ids[1]}", $"{ids[0]} {ids[2]}"),
            (cut.Find("[data-part=start-input]").GetAttribute("aria-describedby"),
                cut.Find("[data-part=end-input]").GetAttribute("aria-describedby")));
    }

    [Fact]
    public void Change_ShouldDescribeBothBoxesByTheWholeError_WhenBothBoxesHaveTheSameMessage()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.Labels,
            new DateRangePickerLabels { BadStart = "Enter a date.", BadEnd = "Enter a date." }));

        cut.Find("[data-part=start-input]").Change("soon");
        cut.Find("[data-part=end-input]").Change("later");

        var error = cut.Find("[data-part=error]").Id;
        Assert.Equal((error, error), (cut.Find("[data-part=start-input]").GetAttribute("aria-describedby"),
            cut.Find("[data-part=end-input]").GetAttribute("aria-describedby")));
        Assert.Equal(["Enter a date.", "Enter a date."], cut.Tb().DateRangePicker("Trip dates").Errors);
    }

    [Fact]
    public void Change_ShouldDescribeBothBoxesByTheWholeError_WhenOnlyTheFieldsValidationFails()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.Validation,
            range => range.End is null ? ["Choose an end date."] : []));

        cut.Find("[data-part=end-input]").Change("");

        var error = cut.Find("[data-part=error]").Id;
        Assert.Equal((error, error), (cut.Find("[data-part=start-input]").GetAttribute("aria-describedby"),
            cut.Find("[data-part=end-input]").GetAttribute("aria-describedby")));
    }

    [Fact]
    public void Change_ShouldMarkTheEnd_WhenItComesBeforeTheStart()
    {
        var cut = RenderPicker(June3To10);

        cut.Find("[data-part=start-input]").Change("6/20/2026");

        Assert.Empty(_changes);
        Assert.Equal("The end date is before the start date.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Equal("true", cut.Find("[data-part=end-input]").GetAttribute("aria-invalid"));
        Assert.Null(cut.Find("[data-part=start-input]").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Render_ShouldDropTheTypedError_WhenTheParentSetsANewRange()
    {
        var cut = RenderPicker(June3To10);
        cut.Find("[data-part=start-input]").Change("soon");

        cut.Render(parameters => parameters.Add(picker => picker.Value,
            new DateRange<DateOnly>(new DateOnly(2026, 9, 1), null)));

        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Equal("9/1/2026", cut.Find("[data-part=start-input]").GetAttribute("value"));
    }

    [Fact]
    public void Change_ShouldKeepTheTimeOfTheDateLeftAlone_WhenTheOtherChanges()
    {
        var range = new DateRange<DateTime>(new DateTime(2026, 3, 1, 8, 30, 0), new DateTime(2026, 3, 31, 17, 0, 0));
        var changes = new List<DateRange<DateTime>>();
        var cut = Render<TbDateRangePicker<DateTime>>(parameters => parameters.Add(picker => picker.Value, range)
            .Add(picker => picker.Culture, English)
            .Add(picker => picker.ValueChanged, (DateRange<DateTime> value) => changes.Add(value)));

        cut.Find("[data-part=end-input]").Change("3/30/2026");

        Assert.Equal([new(new DateTime(2026, 3, 1, 8, 30, 0), new DateTime(2026, 3, 30))], changes);
    }

    [Fact]
    public async Task Preset_ShouldRaiseItsRange_WhenChosen()
    {
        var july = new DateRange<DateOnly>(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 7));
        var cut = RenderPicker(June3To10, parameters => parameters
            .Add(picker => picker.Presets, [new DateRangePreset<DateOnly>("First week of July", july)]));

        await cut.Tb().DateRangePicker("Trip dates").ChoosePresetAsync("First week of July");

        Assert.Equal([july], _changes);
    }

    [Fact]
    public async Task Calendar_ShouldStopAtTheLastMonthADateCanHave_WhenTheRangeStartsInDecember9999()
    {
        var cut = RenderPicker(new DateRange<DateOnly>(DateOnly.MaxValue, DateOnly.MaxValue));

        await cut.Find("[data-part=next-month]").ClickAsync(new());

        Assert.Equal("true", cut.Find("[data-part=next-month]").GetAttribute("aria-disabled"));
        Assert.Null(cut.Find("[data-part=previous-month]").GetAttribute("aria-disabled"));
        Assert.Equal(["November 9999", "December 9999"],
            cut.FindAll("[data-part=title]").Select(title => title.TextContent.Trim()));
        Assert.Equal("9999-12-31", cut.Find("[data-part=day][tabindex='0']").GetAttribute("data-date"));

        await cut.FindAll("[data-part=title]")[0].ClickAsync(new());
        await cut.Find("[data-part=month][data-date='9999-12-01']").ClickAsync(new());

        Assert.Equal(["November 9999", "December 9999"],
            cut.FindAll("[data-part=title]").Select(title => title.TextContent.Trim()));
    }

    [Fact]
    public async Task Calendar_ShouldStopAtTheFirstMonthADateCanHave_WhenTheRangeStartsInYear1()
    {
        var cut = RenderPicker(new DateRange<DateOnly>(DateOnly.MinValue.AddDays(1), DateOnly.MinValue.AddDays(3)));

        await cut.Find("[data-part=previous-month]").ClickAsync(new());

        Assert.Equal("true", cut.Find("[data-part=previous-month]").GetAttribute("aria-disabled"));
        Assert.Null(cut.Find("[data-part=next-month]").GetAttribute("aria-disabled"));
        Assert.Equal("0001-01-02", cut.Find("[data-part=day][tabindex='0']").GetAttribute("data-date"));
        await cut.FindAll("[data-part=title]")[1].ClickAsync(new());
        await cut.Find("[data-part=month][data-date='0001-01-01']").ClickAsync(new());
        Assert.Equal("0001-01-02", cut.Find("[data-part=day][tabindex='0']").GetAttribute("data-date"));
    }

    [Theory]
    [InlineData(0, "2024-02-01", "2024-02-03")]
    [InlineData(1, "2024-01-01", "2024-02-03")]
    public async Task Title_ShouldPutThePickedMonthInItsPlace_WhenTheMonthIsYearsAway(int place, string first,
        string focused)
    {
        var months = new List<DateOnly?>();
        var cut = RenderPicker(June3To10, parameters => parameters
            .Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));
        months.Clear();

        await cut.FindAll("[data-part=title]")[place].ClickAsync(new());
        Assert.Empty(cut.FindAll(".tb-date-range__month"));
        await cut.Find(".tb-calendar [data-part=title]").ClickAsync(new());
        await cut.Find("[data-part=year][data-date='2024-01-01']").ClickAsync(new());
        await cut.Find("[data-part=month][data-date='2024-02-01']").ClickAsync(new());

        Assert.Equal([DateOnly.Parse(first, CultureInfo.InvariantCulture)], months);
        Assert.Equal(2, cut.FindAll(".tb-date-range__month").Count);
        Assert.Equal(focused, cut.Find("[data-part=day][tabindex='0']").GetAttribute("data-date"));
        Assert.Empty(_changes);
    }

    [Fact]
    public async Task Title_ShouldKeepTheFirstDayPicked_WhenTheLastDaysMonthIsPickedFromTheYear()
    {
        var cut = RenderPicker(June3To10);
        await cut.Find("[data-date='2026-06-20']").ClickAsync(new());

        await cut.FindAll("[data-part=title]")[1].ClickAsync(new());
        await cut.Find("[data-part=month][data-date='2026-12-01']").ClickAsync(new());
        await cut.Find("[data-date='2026-12-05']").ClickAsync(new());

        Assert.Equal([new DateRange<DateOnly>(new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 5))], _changes);
    }

    [Fact]
    public async Task Title_ShouldOfferOnlyTheMonthsThatCanBeChosen_WhenMinAndMaxAreSet()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.Min, new DateOnly(2026, 3, 15))
            .Add(picker => picker.Max, new DateOnly(2026, 8, 2)));

        await cut.Find("[data-part=title]").ClickAsync(new());

        Assert.Equal(["2026-03-01", "2026-04-01", "2026-05-01", "2026-06-01", "2026-07-01", "2026-08-01"],
            cut.FindAll("[data-part=month]:not([aria-disabled=true])").Select(month => month.GetAttribute("data-date")));
        Assert.Equal("2026-06-01", cut.Find("[data-part=month][tabindex='0']").GetAttribute("data-date"));
        Assert.Empty(cut.FindAll("[aria-selected=true]"));
    }

    [Fact]
    public async Task Title_ShouldShowTheTwoMonthsAgain_WhenThePickerClosesOnTheYear()
    {
        var (_, events) = SetUpScript();
        var cut = RenderPicker(June3To10);
        await cut.InvokeAsync(() => events().OnToggle(true));
        await cut.Find("[data-part=title]").ClickAsync(new());

        await cut.InvokeAsync(() => events().OnToggle(false));

        Assert.Equal(["June 2026", "July 2026"], cut.FindAll("[data-part=month] [data-part=title]")
            .Select(title => title.TextContent.Trim()));
    }

    [Fact]
    public void Title_ShouldBeAButtonNamedForWhatItDoes_WhenShown()
    {
        var cut = RenderPicker(June3To10, parameters => parameters
            .Add(picker => picker.Labels, new() { Calendar = new() { ChooseMonth = "{0}, pick another" } }));

        Assert.Equal(["June 2026, pick another", "July 2026, pick another"],
            cut.FindAll("[data-part=title]").Select(title => title.GetAttribute("aria-label")));
        Assert.Equal("June 2026", cut.Find($"#{cut.Find("table").GetAttribute("aria-labelledby")}").TextContent);
        Assert.Equal("June 2026", cut.Find("[data-part=panel] [aria-live=polite]").TextContent);
    }

    [Fact]
    public void Render_ShouldDescribeTheClearButtonByTheFieldsLabel_WhenClearable()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.Clearable, true));

        var clear = cut.Find("[data-part=clear]");
        Assert.Equal("Trip dates", cut.Find($"[id='{clear.GetAttribute("aria-describedby")}']").TextContent.Trim());
    }

    [Fact]
    public void Clear_ShouldEmptyTheRange_WhenClicked()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.Clearable, true));

        cut.Find("[data-part=clear]").Click();

        Assert.Equal([default], _changes);
        Assert.Empty(cut.FindAll("[data-part=clear]"));
    }

    [Fact]
    public void Change_ShouldMarkBothBoxes_WhenTheFieldsValidationFails()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.Validation,
            range => range.End is null ? ["Choose an end date."] : []));

        cut.Find("[data-part=end-input]").Change("");

        Assert.Equal("Choose an end date.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Equal(2, cut.FindAll("[aria-invalid=true]").Count);
    }

    [Fact]
    public void Render_ShouldUseTheBrowsersDateBoxesPostingIsoDates_WhenStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderPicker(June3To10, parameters => parameters
            .Add(picker => picker.InputAttributes, new Dictionary<string, object> { ["name"] = "Trip" })
            .Add(picker => picker.Min, new DateOnly(2026, 1, 1)));

        var start = cut.Find("[data-part=start-input]");
        Assert.Equal(["date", "2026-06-03", "Trip.Start", "2026-01-01", "", null],
            new[] { "type", "value", "name", "min", "data-static", "data-prerender" }.Select(start.GetAttribute));
        Assert.Equal("Trip.End", cut.Find("[data-part=end-input]").GetAttribute("name"));
        Assert.Empty(cut.FindAll("[data-part=panel]"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheTypeIsntADate()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Render<TbDateRangePicker<DateTimeOffset>>());

        Assert.Contains("DateTimeOffset", failure.Message);
    }

    [Fact]
    public void DayTemplate_ShouldShowUnderTheDayAndKeepItsNameAndState_WhenGiven()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.IsDateDisabled,
            date => date.Day == 18).Add(picker => picker.DayTemplate,
            date => builder => builder.AddContent(0, $"{date.Day} booked")));

        var booked = Day(cut, "2026-06-18");
        var inRange = Day(cut, "2026-06-05");
        var content = cut.Find($"[id='{booked.GetAttribute("aria-describedby")}']");
        Assert.Equal(("18 booked", "day-content"), (content.TextContent.Trim(), content.GetAttribute("data-part")));
        Assert.Equal("Thursday, June 18, 2026", booked.GetAttribute("aria-label"));
        Assert.Equal("true", booked.GetAttribute("aria-disabled"));
        Assert.Equal("Friday, June 5, 2026, in range", inRange.GetAttribute("aria-label"));
        Assert.Equal("true", inRange.ParentElement!.GetAttribute("aria-selected"));
    }

    [Fact]
    public async Task MonthChanged_ShouldReportTheFirstMonthShown_WhenTheCalendarPagesAndCloses()
    {
        var (_, events) = SetUpScript();
        var months = new List<DateOnly?>();
        var cut = RenderPicker(June3To10, parameters => parameters
            .Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));

        await cut.InvokeAsync(() => events().OnToggle(true));
        await cut.Find("[data-part=next-month]").ClickAsync(new());
        await cut.InvokeAsync(() => events().OnShowDate(new DateOnly(2026, 9, 2)));
        await cut.InvokeAsync(() => events().OnToggle(false));

        Assert.Equal([new DateOnly(2026, 6, 1), new DateOnly(2026, 7, 1), new DateOnly(2026, 8, 1),
            new DateOnly(2026, 6, 1)], months);
    }

    [Fact]
    public void MonthChanged_ShouldReportTheTypedRangesMonth_WhenARangeIsTypedWhileClosed()
    {
        var months = new List<DateOnly?>();
        var cut = RenderPicker(June3To10,
            parameters => parameters.Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));

        cut.Find("[data-part=start-input]").Change("9/1/2026");
        cut.Find("[data-part=end-input]").Change("9/4/2026");

        Assert.Equal([new DateOnly(2026, 6, 1), new DateOnly(2026, 9, 1)], months);
    }

    [Fact]
    public void MonthChanged_ShouldReportTodaysMonth_WhenTheRangeIsCleared()
    {
        var months = new List<DateOnly?>();
        var cut = RenderPicker(September1To4, parameters => parameters.Add(picker => picker.Clearable, true)
            .Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));

        cut.Find("[data-part=clear]").Click();

        Assert.Equal([new DateOnly(2026, 9, 1), new DateOnly(2026, 6, 1)], months);
    }

    [Fact]
    public void DefaultMonth_ShouldShowOnlyWhileTheFieldIsEmpty_WhenTheRangeIsCleared()
    {
        var months = new List<DateOnly?>();
        var cut = RenderPicker(September1To4, parameters => parameters.Add(picker => picker.Clearable, true)
            .Add(picker => picker.DefaultMonth, new DateOnly(2027, 5, 31))
            .Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));

        cut.Find("[data-part=clear]").Click();

        Assert.Equal([new DateOnly(2026, 9, 1), new DateOnly(2027, 5, 1)], months);
    }

    [Theory]
    [InlineData("2028-02-10", "2028-02-01")]
    [InlineData("2026-01-10", "2027-05-01")]
    public void DefaultMonth_ShouldGiveWayToTheNearestAllowedMonth_WhenMinRulesItOut(string min, string shown)
    {
        var months = new List<DateOnly?>();

        RenderPicker(default, parameters => parameters.Add(picker => picker.DefaultMonth, new DateOnly(2027, 5, 31))
            .Add(picker => picker.Min, DateOnly.Parse(min, CultureInfo.InvariantCulture))
            .Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));

        Assert.Equal([DateOnly.Parse(shown, CultureInfo.InvariantCulture)], months);
    }

    [Fact]
    public void MonthChanged_ShouldNotBeRaised_WhenStatic()
    {
        SetRendererInfo(new RendererInfo("Static", false));
        var months = new List<DateOnly?>();

        RenderPicker(June3To10,
            parameters => parameters.Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));

        Assert.Empty(months);
    }

    [Fact]
    public async Task MonthChanged_ShouldNotHoldUpFocusOrOpenChanged_WhenTheAppsHandlerIsStillRunning()
    {
        var (_, events) = SetUpScript();
        var loading = new TaskCompletionSource();
        var opens = new List<bool>();
        var cut = RenderPicker(September1To4, parameters => parameters.Add(picker => picker.Clearable, true)
            .Add(picker => picker.MonthChanged, (DateOnly? month) => loading.Task)
            .Add(picker => picker.OpenChanged, (bool open) => opens.Add(open)));

        await cut.InvokeAsync(() => events().OnToggle(true));
        _ = cut.Find("[data-part=next-month]").ClickAsync(new());
        _ = cut.InvokeAsync(() => events().OnToggle(false));
        _ = cut.Find("[data-part=clear]").ClickAsync(new());

        Assert.Equal([true, false], opens);
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public void NextMonth_ShouldPageOnEachPress_WhenMonthChangedIsStillRunning()
    {
        var loading = new TaskCompletionSource();
        var cut = RenderPicker(June3To10,
            parameters => parameters.Add(picker => picker.MonthChanged, (DateOnly? month) => loading.Task));

        _ = cut.Find("[data-part=next-month]").ClickAsync(new());
        _ = cut.Find("[data-part=next-month]").ClickAsync(new());

        Assert.Equal("August 2026", cut.Find("[data-part=month] div").TextContent.Trim());
    }

    private static AngleSharp.Dom.IElement Day(IRenderedComponent<TbDateRangePicker<DateOnly>> cut, string date) =>
        cut.Find($"[data-part=day][data-date='{date}']");

    [Fact]
    public void Render_ShouldTurnOffItsButtonsAndLeaveOutClear_WhenReadOnlyAndClearable()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.ReadOnly, true)
            .Add(picker => picker.Clearable, true));

        // The panel's own buttons stay hidden, since a read-only field's panel can't open.
        var buttons = cut.FindAll("button").Where(button => button.Closest("[popover]") is null).ToList();
        Assert.NotEmpty(buttons);
        Assert.All(buttons, button => Assert.True(button.HasAttribute("disabled"), button.OuterHtml));
        Assert.Empty(cut.FindAll("[data-part=clear]"));
    }

    [Fact]
    public async Task Typing_ShouldReachEachBox_WhenThePickerRendersBetweenATestReadingItAndRaisingItsEvents()
    {
        var cut = RenderPicker(June3To10);
        var start = HandlerIds.Read(cut.Find("[data-part=start-input]"), "onchange");
        var end = HandlerIds.Read(cut.Find("[data-part=end-input]"), "onchange");

        // Stands in for a background continuation rendering the picker after the test has read its handler ids.
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, start, cut.ComponentId, "6/1/2026",
            new ChangeEventArgs { Value = "6/1/2026" });
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, end, cut.ComponentId, "6/12/2026",
            new ChangeEventArgs { Value = "6/12/2026" });

        Assert.Equal(new DateRange<DateOnly>(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 12)), _changes[^1]);
    }

    [Theory]
    [InlineData(3, 10, null)]
    [InlineData(6, 10, "6/6/2026 can't be chosen.")]
    [InlineData(3, 30, "6/30/2026 can't be chosen.")]
    [InlineData(3, 19, "The range must be at most 10 days long.")]
    [InlineData(10, 3, "The end date is before the start date.")]
    public async Task Submit_ShouldRefuseARangeThatCantBeChosen_WhenTheAppSetIt(int start, int end, string? message)
    {
        var valid = false;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
            .Add(form => form.OnValidSubmit, () => valid = true)
            .AddChildContent<TbDateRangePicker<DateOnly>>(field => field.Add(picker => picker.Label, "Trip dates")
                .Add(picker => picker.Culture, English).Add(picker => picker.MaxDays, 10)
                .Add(picker => picker.Value, new(new DateOnly(2026, 6, start), new DateOnly(2026, 6, end)))
                .Add(picker => picker.Max, new DateOnly(2026, 6, 20))
                .Add(picker => picker.IsDateDisabled, date => date.DayOfWeek == DayOfWeek.Saturday)));

        await cut.Find("form").SubmitAsync();

        Assert.Equal(message, cut.FindAll("[data-part=error]").SingleOrDefault()?.TextContent.Trim());
        Assert.Equal(message is null, valid);
    }

    [Fact]
    public async Task Preset_ShouldShowAMessage_WhenItsRangeCantBeChosen()
    {
        var cut = RenderPicker(June3To10, parameters => parameters.Add(picker => picker.Max, new DateOnly(2026, 6, 20))
            .Add(picker => picker.Presets, [new("This month", new(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30)))]));

        await cut.Find("[data-part=preset]").ClickAsync(new());

        Assert.Equal("6/30/2026 can't be chosen.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    private IRenderedComponent<TbDateRangePicker<DateOnly>> RenderPicker(DateRange<DateOnly> value,
        Action<ComponentParameterCollectionBuilder<TbDateRangePicker<DateOnly>>>? configure = null,
        CultureInfo? culture = null) =>
        Render<TbDateRangePicker<DateOnly>>(parameters =>
        {
            parameters.Add(picker => picker.Value, value).Add(picker => picker.Label, "Trip dates")
                .Add(picker => picker.Culture, culture ?? English)
                .Add(picker => picker.ValueChanged, (DateRange<DateOnly> range) => _changes.Add(range));
            configure?.Invoke(parameters);
        }).DrawPopups();

    [Fact]
    public async Task Open_ShouldLeaveTheCalendarAsTheUserLeftIt_WhenTheParentRendersWithTheSameValue()
    {
        var (handle, events) = SetUpScript();
        var opens = new List<bool>();
        var cut = Render<TbDateRangePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Trip")
            .Add(picker => picker.OpenChanged, (bool open) => opens.Add(open)));

        await cut.InvokeAsync(() => events().OnToggle(true));
        cut.Render(parameters => parameters.Add(picker => picker.Label, "Trip dates"));

        Assert.Equal([true], opens);
        Assert.Empty(handle.Invocations["setOpen"]);
        // A parent that binds Open gives the same value back, which could reopen a calendar closed since.
        cut.Render(parameters => parameters.Add(picker => picker.Open, true));
        Assert.Empty(handle.Invocations["setOpen"]);
        await cut.InvokeAsync(() => events().OnToggle(false));
        cut.Render(parameters => parameters.Add(picker => picker.Label, "Trip"));
        Assert.Equal([true, false], opens);
        Assert.Empty(handle.Invocations["setOpen"]);
    }

    [Fact]
    public async Task Open_ShouldOpenAndCloseTheCalendar_WhenTheParentGivesANewValue()
    {
        var (handle, events) = SetUpScript();
        var cut = Render<TbDateRangePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Trip")
            .Add(picker => picker.Open, true));
        IEnumerable<bool> Calls() => handle.Invocations["setOpen"].Select(call => (bool)call.Arguments[0]!);
        Assert.Equal([true], Calls());

        cut.Render(parameters => parameters.Add(picker => picker.Open, false));
        Assert.Equal([true, false], Calls());

        cut.Render(parameters => parameters.Add(picker => picker.Open, true));
        await cut.InvokeAsync(() => events().OnToggle(false));
        cut.Render(parameters => parameters.Add(picker => picker.Open, false));
        Assert.Equal([true, false, true], Calls());

        cut.Render(parameters => parameters.Add(picker => picker.Open, true));
        Assert.Equal([true, false, true, true], Calls());
    }

    [Fact]
    public async Task OpenChanged_ShouldReportEachOpenAndClose_WhenOnlyItIsBound()
    {
        var (_, events) = SetUpScript();
        var opens = new List<bool>();
        var cut = Render<TbDateRangePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Trip")
            .Add(picker => picker.OpenChanged, (bool open) => opens.Add(open)));

        await cut.InvokeAsync(() => events().OnToggle(true));
        await cut.InvokeAsync(() => events().OnToggle(false));

        Assert.Equal([true, false], opens);
    }

    [Fact]
    public async Task OpenChanged_ShouldNotReportAnOpenFromCode_WhenTheScriptAnswersIt()
    {
        var (_, events) = SetUpScript();
        var opens = new List<bool>();
        var cut = Render<TbDateRangePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Trip")
            .Add(picker => picker.OpenChanged, (bool open) => opens.Add(open)));

        cut.Render(parameters => parameters.Add(picker => picker.Open, true));
        await cut.InvokeAsync(() => events().OnToggle(true));

        Assert.Empty(opens);
    }

    [Fact]
    public async Task Title_ShouldFocusTheYearOnceItsScriptCanTakeKeys_WhenClicked()
    {
        var calendar = JSInterop.SetupModule("./_content/Trailblazor/calendar.js");
        calendar.SetupModule("createCalendar", _ => true).Mode = JSRuntimeMode.Loose;
        calendar.SetupVoid("focusGrid", _ => true).SetVoidResult();
        var cut = RenderPicker(June3To10);

        await cut.Find("[data-part=title]").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.Equal(["createCalendar", "focusGrid"], calendar.Invocations
            .Select(call => call.Identifier).Where(name => name is "createCalendar" or "focusGrid")));
    }

    // The picker's script, with a handle of its own, and the events the picker passes it.
    private (BunitJSModuleInterop Handle, Func<DateRangePickerEvents> Events) SetUpScript()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/date-range-picker.js");
        var handle = module.SetupModule("createDateRangePicker", _ => true);
        handle.Setup<DateOnly?>("today").SetResult(null);
        handle.SetupVoid("setOpen", _ => true).SetVoidResult();
        handle.SetupVoid("focusCurrent").SetVoidResult();
        return (handle, () => ((DotNetObjectReference<DateRangePickerEvents>)module
            .Invocations["createDateRangePicker"].Single().Arguments[1]!).Value);
    }
}
