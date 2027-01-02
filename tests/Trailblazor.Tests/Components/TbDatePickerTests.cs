using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDatePickerTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly DateOnly June3 = new(2026, 6, 3);
    private readonly List<DateOnly?> _changes = [];

    public TbDatePickerTests()
    {
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero)));
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldDescribeTheCalendarButtonByTheFieldsLabel_WhenLabeled()
    {
        var cut = Render<TbDatePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Start date"));

        var open = cut.Find("[data-part=trigger]");
        Assert.Equal("Choose a date", open.GetAttribute("aria-label"));
        Assert.Equal("Start date", cut.Find($"[id='{open.GetAttribute("aria-describedby")}']").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldShowTheDateInTheFormatWithItAsThePlaceholder_WhenGivenADate()
    {
        var cut = RenderPicker(June3);

        var input = cut.Find("input[data-part=input]");
        Assert.Equal("6/3/2026", input.GetAttribute("value"));
        Assert.Equal("MM/DD/YYYY", input.GetAttribute("placeholder"));
        Assert.Equal(input.Id, cut.Find("label").GetAttribute("for"));
        Assert.Equal("2026-06-03", input.GetAttribute("data-value"));
    }

    [Fact]
    public async Task Change_ShouldReadAndShowAGregorianYear_WhenTheCulturesCalendarIsAnother()
    {
        var cut = Render<TbDatePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Start date")
            .Add(picker => picker.Value, June3).Add(picker => picker.Culture, CultureInfo.GetCultureInfo("th-TH"))
            .Add(picker => picker.ValueChanged, (DateOnly? date) => _changes.Add(date)));

        Assert.Equal("3/6/2026", cut.Find("input[data-part=input]").GetAttribute("value"));
        await cut.Find("input[data-part=input]").ChangeAsync(new ChangeEventArgs { Value = "12/6/2026" });

        Assert.Equal([new DateOnly(2026, 6, 12)], _changes);
    }

    [Theory]
    [InlineData("1.5.2026")]
    [InlineData("01.05.26")]
    [InlineData("1.5.26")]
    [InlineData("1.5.99", 1999)]
    public async Task Change_ShouldReadTheDate_WhenItLeavesOutLeadingZerosOrTwoYearDigits(string text, int year = 2026)
    {
        var cut = Render<TbDatePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Start date")
            .Add(picker => picker.Value, June3).Add(picker => picker.Culture, CultureInfo.GetCultureInfo("de-DE"))
            .Add(picker => picker.ValueChanged, (DateOnly? date) => _changes.Add(date)));

        await cut.Find("input[data-part=input]").ChangeAsync(new ChangeEventArgs { Value = text });

        Assert.Equal([new DateOnly(year, 5, 1)], _changes);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("th-TH")]
    public async Task Change_ShouldReadTheDate_WhenItIsWrittenAsABrowserFillsItIn(string culture)
    {
        var cut = Render<TbDatePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Birthday")
            .Add(picker => picker.Culture, CultureInfo.GetCultureInfo(culture))
            .Add(picker => picker.ValueChanged, (DateOnly? date) => _changes.Add(date)));

        await cut.Find("input[data-part=input]").ChangeAsync(new ChangeEventArgs { Value = "1990-05-04" });

        Assert.Equal([new DateOnly(1990, 5, 4)], _changes);
    }

    [Theory]
    [InlineData("ar-EG", "20/3/2026")]
    [InlineData("ar-EG", "٢٠/٣/٢٠٢٦")]
    [InlineData("en-US", "３/２０/２０２６")]
    public async Task Change_ShouldReadTheDate_WhenTypedInTheCulturesOrderWithAnyDigits(string culture, string text)
    {
        var cut = Render<TbDatePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Start date")
            .Add(picker => picker.Value, June3).Add(picker => picker.Culture, CultureInfo.GetCultureInfo(culture))
            .Add(picker => picker.ValueChanged, (DateOnly? date) => _changes.Add(date)));

        await cut.Find("input[data-part=input]").ChangeAsync(new ChangeEventArgs { Value = text });

        Assert.Equal([new DateOnly(2026, 3, 20)], _changes);
    }

    [Fact]
    public async Task Change_ShouldSetTheDate_WhenTheTextIsInTheFormat()
    {
        var cut = RenderPicker(June3);

        await cut.Find("input[data-part=input]").ChangeAsync(new ChangeEventArgs { Value = "6/12/2026" });

        Assert.Equal([new DateOnly(2026, 6, 12)], _changes);
    }

    [Fact]
    public async Task Change_ShouldShowAMessageAndKeepTheDate_WhenTheTextCantBeRead()
    {
        var cut = RenderPicker(June3);

        await cut.Find("input[data-part=input]").ChangeAsync(new ChangeEventArgs { Value = "June 12" });

        Assert.Empty(_changes);
        Assert.Equal("Enter the date as MM/DD/YYYY.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Equal("June 12", cut.Find("input[data-part=input]").GetAttribute("value"));
        Assert.Equal("true", cut.Find("input[data-part=input]").GetAttribute("aria-invalid"));
    }

    [Fact]
    public async Task Change_ShouldRefuseTheDate_WhenItCantBeChosen()
    {
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.Max, new DateOnly(2026, 6, 30)));

        await cut.Find("input[data-part=input]").ChangeAsync(new ChangeEventArgs { Value = "7/1/2026" });

        Assert.Empty(_changes);
        Assert.Equal("7/1/2026 can't be chosen.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Theory]
    [InlineData(3, null)]
    [InlineData(6, "6/6/2026 can't be chosen.")]
    [InlineData(30, "6/30/2026 can't be chosen.")]
    public async Task Submit_ShouldRefuseADateThatCantBeChosen_WhenTheAppSetIt(int day, string? message)
    {
        var valid = false;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
            .Add(form => form.OnValidSubmit, () => valid = true)
            .AddChildContent<TbDatePicker<DateOnly>>(field => field.Add(picker => picker.Label, "Start date")
                .Add(picker => picker.Culture, CultureInfo.GetCultureInfo("en-US"))
                .Add(picker => picker.Value, new DateOnly(2026, 6, day))
                .Add(picker => picker.Max, new DateOnly(2026, 6, 20))
                .Add(picker => picker.IsDateDisabled, date => date.DayOfWeek == DayOfWeek.Saturday)));
        Assert.Empty(cut.FindAll("[data-part=error]"));

        await cut.Find("form").SubmitAsync();

        Assert.Equal(message, cut.FindAll("[data-part=error]").SingleOrDefault()?.TextContent.Trim());
        Assert.Equal(message is null, valid);
    }

    [Fact]
    public async Task Leave_ShouldLeaveTheMessageToThePicker_WhenItsCalendarIsLeft()
    {
        Services.Configure<TrailblazorOptions>(options => options.Fields.ValidateOn = ValidateOn.Blur);
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.IsDateDisabled, _ => true));

        await cut.Find(".tb-calendar").TriggerEventAsync("ontbleave", EventArgs.Empty);

        Assert.Single(cut.FindAll("[data-part=error]"));
        Assert.Empty(cut.FindAll(".tb-calendar [data-part=error]"));
    }

    [Fact]
    public async Task Pick_ShouldSetTheDate_WhenADayIsClicked()
    {
        var cut = RenderPicker(June3);

        await cut.Find("[role=grid] [data-date='2026-06-09']").ClickAsync(new MouseEventArgs());

        Assert.Equal([new DateOnly(2026, 6, 9)], _changes);
        Assert.Equal("6/9/2026", cut.Find("input[data-part=input]").GetAttribute("value"));
    }

    [Fact]
    public async Task Pick_ShouldTakeBackTheMessageAboutTypedText_WhenTheChosenDayIsPickedAgain()
    {
        var cut = RenderPicker(June3);
        await cut.Find("input[data-part=input]").ChangeAsync(new ChangeEventArgs { Value = "6/31/2026" });
        Assert.Single(cut.FindAll("[data-part=error]"));

        await cut.Find("[role=grid] [data-date='2026-06-03']").ClickAsync(new MouseEventArgs());

        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Equal("6/3/2026", cut.Find("input[data-part=input]").GetAttribute("value"));
    }

    [Fact]
    public void Render_ShouldMarkTheGridForThePopoverToFocus_WhenInteractive()
    {
        var cut = RenderPicker(June3);

        var grid = cut.Find("[role=grid]");
        Assert.True(grid.HasAttribute("data-tb-popover-focus"));
        Assert.False(grid.HasAttribute("autofocus"));
        Assert.False(grid.HasAttribute("data-tb-autofocus"));
    }

    [Fact]
    public void Render_ShouldOpenTheCalendarOnTheChosenDayWithItsLimits_WhenGivenADate()
    {
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.IsDateDisabled,
            date => date.Day == 25));

        Assert.Equal("0", cut.Find("[role=grid] [data-date='2026-06-03']").GetAttribute("tabindex"));
        Assert.Equal("true", cut.Find("[role=grid] [data-date='2026-06-25']").GetAttribute("aria-disabled"));
        Assert.Equal("Choose a date", cut.Find("[data-part=popover] [aria-haspopup]").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Clear_ShouldClearTheDateAndFocusTheBox_WhenPressed()
    {
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.Clearable, true));

        await cut.Find("[data-part=clear]").ClickAsync(new MouseEventArgs());

        Assert.Equal([(DateOnly?)null], _changes);
        Assert.Empty(cut.FindAll("[data-part=clear]"));
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public void Render_ShouldTurnOffTheBoxAndButton_WhenReadOnly()
    {
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.ReadOnly, true)
            .Add(picker => picker.Clearable, true));

        Assert.True(cut.Find("input[data-part=input]").HasAttribute("readonly"));
        Assert.True(cut.Find("[data-part=popover] [aria-haspopup]").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("[data-part=clear]"));
    }

    [Fact]
    public void Render_ShouldShowTheBrowsersDateBox_WhenStatic()
    {
        SetRendererInfo(new RendererInfo("Static", false));
        var cut = RenderPicker(June3);

        var input = cut.Find("input[type=date]");
        Assert.Equal("2026-06-03", input.GetAttribute("value"));
        Assert.Empty(cut.FindAll("[role=grid]"));
    }

    [Fact]
    public async Task Change_ShouldKeepTheTimeOfDay_WhenTheSameDayIsTypedForADateTime()
    {
        var changes = new List<DateTime?>();
        var cut = Render<TbDatePicker<DateTime>>(parameters => parameters.Add(picker => picker.Label, "Start")
            .Add(picker => picker.Value, new DateTime(2026, 6, 3, 14, 30, 0)).Add(picker => picker.Culture, English)
            .Add(picker => picker.ValueChanged, (DateTime? date) => changes.Add(date)));

        await cut.Find("input[data-part=input]").ChangeAsync(new ChangeEventArgs { Value = "6/3/2026" });
        await cut.Find("input[data-part=input]").ChangeAsync(new ChangeEventArgs { Value = "6/4/2026" });

        Assert.Equal([new DateTime(2026, 6, 4)], changes);
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheTypeIsntADate()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Render<TbDatePicker<DateTimeOffset>>());

        Assert.Contains("DateTimeOffset", failure.Message);
    }

    [Fact]
    public async Task Open_ShouldFollowOnlyANewValueFromTheParent_WhenTheUserClosesTheCalendar()
    {
        var opens = new List<bool>();
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.Open, true)
            .Add(picker => picker.OpenChanged, (bool open) => opens.Add(open)));
        var popover = cut.FindComponent<TbPopover>();
        Assert.True(popover.Instance.Open);

        await cut.InvokeAsync(() => popover.Instance.OpenChanged.InvokeAsync(false));
        cut.Render(parameters => parameters.Add(picker => picker.Open, true));

        Assert.Equal([false], opens);
        Assert.False(cut.FindComponent<TbPopover>().Instance.Open);
        cut.Render(parameters => parameters.Add(picker => picker.Open, false));
        cut.Render(parameters => parameters.Add(picker => picker.Open, true));
        Assert.True(cut.FindComponent<TbPopover>().Instance.Open);
    }

    [Fact]
    public async Task Pick_ShouldCloseTheCalendarAndReportIt_WhenADayIsPicked()
    {
        var opens = new List<bool>();
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.Open, true)
            .Add(picker => picker.OpenChanged, (bool open) => opens.Add(open)));

        await cut.Find("[role=grid] [data-date='2026-06-09']").ClickAsync(new MouseEventArgs());

        Assert.Equal([false], opens);
        Assert.False(cut.FindComponent<TbPopover>().Instance.Open);
    }

    [Theory]
    [InlineData("en-US", CalendarPick.Month, "3/2027", "MM/YYYY", "2027-03-01")]
    [InlineData("de-DE", CalendarPick.Month, "3.2027", "MM.YYYY", "2027-03-01")]
    [InlineData("ja-JP", CalendarPick.Month, "2027/3", "YYYY/MM", "2027-03-01")]
    [InlineData("en-US", CalendarPick.Year, "2027", "YYYY", "2027-01-01")]
    public async Task Pick_ShouldReadAMonthOrAYearInTheCulturesFormat_WhenTyped(string culture, CalendarPick pick,
        string typed, string hint, string held)
    {
        var cut = Render<TbDatePicker<DateOnly>>(parameters => parameters.Add(picker => picker.Label, "Start date")
            .Add(picker => picker.Culture, CultureInfo.GetCultureInfo(culture)).Add(picker => picker.Pick, pick));
        var field = cut.Tb().DatePicker("Start date");

        await field.EnterAsync(typed);

        Assert.Equal(DateOnly.Parse(held, CultureInfo.InvariantCulture), field.Value);
        Assert.Equal(hint, cut.Find("input[data-part=input]").GetAttribute("placeholder"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public async Task Pick_ShouldRefuseAMonthBeforeMin_WhenTyped()
    {
        var cut = RenderPicker(null, parameters => parameters.Add(picker => picker.Pick, CalendarPick.Month)
            .Add(picker => picker.Min, new DateOnly(2026, 6, 15)));
        var field = cut.Tb().DatePicker("Start date");

        await field.EnterAsync("5/2026");
        var refused = field.Value;
        await field.EnterAsync("6/2026");

        Assert.Null(refused);
        Assert.Equal(new DateOnly(2026, 6, 15), field.Value);
    }

    [Fact]
    public async Task Pick_ShouldRefuseAYearAfterMax_WhenTyped()
    {
        var cut = RenderPicker(null, parameters => parameters.Add(picker => picker.Pick, CalendarPick.Year)
            .Add(picker => picker.Max, new DateOnly(2026, 6, 15)));
        var field = cut.Tb().DatePicker("Start date");

        await field.EnterAsync("2027");

        Assert.Null(field.Value);
        Assert.NotEmpty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Pick_ShouldShowAMonthPickedInTheCalendarInTheBox_WhenItIsMonth()
    {
        var cut = RenderPicker(null, parameters => parameters.Add(picker => picker.Pick, CalendarPick.Month));
        var view = cut.Find("[role=grid]").GetAttribute("data-view");

        cut.Find("[role=grid] [data-part=month][data-date='2026-03-01']").Click();

        Assert.Equal(("months", new DateOnly(2026, 3, 1)), (view, cut.Tb().DatePicker("Start date").Value));
        Assert.Equal("3/2026", cut.Find("input[data-part=input]").GetAttribute("value"));
    }

    [Fact]
    public void ShowWeekNumbers_ShouldShowThemInTheCalendar_WhenSet()
    {
        var cut = RenderPicker(new DateOnly(2026, 6, 3),
            parameters => parameters.Add(picker => picker.ShowWeekNumbers, true));

        Assert.Equal(5, cut.FindAll("[role=grid] [data-part=week]").Count);
    }

    [Fact]
    public void FirstDayOfWeek_ShouldStartEachWeekOnIt_WhenSet()
    {
        var cut = RenderPicker(new DateOnly(2026, 6, 3),
            parameters => parameters.Add(picker => picker.FirstDayOfWeek, DayOfWeek.Monday));

        Assert.Equal("Monday", cut.Find("[role=grid] th").GetAttribute("abbr"));
    }

    [Fact]
    public void DayTemplate_ShouldShowUnderTheDayAndKeepItsNameAndState_WhenGiven()
    {
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.IsDateDisabled,
            date => date.Day == 9).Add(picker => picker.DayTemplate,
            date => builder => builder.AddContent(0, $"{date.Day} booked")));

        var booked = cut.Find("[role=grid] [data-date='2026-06-09']");
        var chosen = cut.Find("[role=grid] [data-date='2026-06-03']");
        Assert.Equal("9 booked", cut.Find($"[id='{booked.GetAttribute("aria-describedby")}']").TextContent.Trim());
        Assert.Equal("Tuesday, June 9, 2026", booked.GetAttribute("aria-label"));
        Assert.Equal("true", booked.GetAttribute("aria-disabled"));
        Assert.Equal("Wednesday, June 3, 2026, selected", chosen.GetAttribute("aria-label"));
        Assert.Equal("true", chosen.ParentElement!.GetAttribute("aria-selected"));
    }

    [Fact]
    public async Task MonthChanged_ShouldReportEachMonthShown_WhenTheCalendarPagesAndCloses()
    {
        var months = new List<DateOnly?>();
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.Open, true)
            .Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));

        await cut.Find("[data-part=popover] [data-part=next]").ClickAsync(new MouseEventArgs());
        await cut.InvokeAsync(() => cut.FindComponent<TbPopover>().Instance.OpenChanged.InvokeAsync(false));

        Assert.Equal([new DateOnly(2026, 6, 1), new DateOnly(2026, 7, 1), new DateOnly(2026, 6, 1)], months);
    }

    [Theory]
    [InlineData(null, null, null, "2026-06-01")]
    [InlineData("2027-03-10", null, null, "2027-03-01")]
    [InlineData(null, "2001-03-10", null, "2001-03-01")]
    [InlineData(null, null, "2027-09-20", "2027-09-01")]
    [InlineData("2027-10-05", null, "2027-09-20", "2027-10-01")]
    public void Calendar_ShouldOpenOnTheNearestAllowedOrDefaultMonth_WhenTheFieldIsEmpty(string? min, string? max,
        string? month, string shown)
    {
        var months = new List<DateOnly?>();

        RenderPicker(null, parameters => parameters.Add(picker => picker.Open, true)
            .Add(picker => picker.Min, Date(min)).Add(picker => picker.Max, Date(max))
            .Add(picker => picker.DefaultMonth, Date(month))
            .Add(picker => picker.MonthChanged, (DateOnly? changed) => months.Add(changed)));

        Assert.Equal([Date(shown)], months);

        static DateOnly? Date(string? text) => text is null ? null : DateOnly.Parse(text, CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task DefaultMonth_ShouldShowAgainOnlyWhileTheFieldIsEmpty_WhenTheCalendarClosesOrTheDateIsCleared()
    {
        var months = new List<DateOnly?>();
        var cut = RenderPicker(null, parameters => parameters.Add(picker => picker.Open, true)
            .Add(picker => picker.DefaultMonth, new DateOnly(2027, 9, 20))
            .Add(picker => picker.MonthChanged, (DateOnly? changed) => months.Add(changed)));

        await cut.Find("[data-part=popover] [data-part=next]").ClickAsync(new MouseEventArgs());
        await cut.InvokeAsync(() => cut.FindComponent<TbPopover>().Instance.OpenChanged.InvokeAsync(false));
        cut.Render(parameters => parameters.Add(picker => picker.Value, June3));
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
        var cut = RenderPicker(new DateOnly(2019, 6, 3), parameters => parameters.Add(picker => picker.Clearable, true)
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
        var cut = RenderPicker(new DateOnly(2019, 6, 3), parameters => parameters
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
        var cut = RenderPicker(new DateOnly(2019, 6, 3), parameters => parameters
            .Add(picker => picker.MonthChanged, (DateOnly? month) => months.Add(month)));

        cut.Render(parameters => parameters.Add(picker => picker.Value, null));

        Assert.Equal([new DateOnly(2019, 6, 1), new DateOnly(2026, 6, 1)], months);
    }

    [Fact]
    public async Task ChoosePreset_ShouldTakeItsDateAndCloseTheCalendar_WhenThePresetIsChosen()
    {
        var opens = new List<bool>();
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.Presets, Presets)
            .Add(picker => picker.OpenChanged, (bool open) => opens.Add(open)));
        cut.Render(parameters => parameters.Add(picker => picker.Open, true));

        await cut.Tb().DatePicker("Start date").ChoosePresetAsync("Next week");

        Assert.Equal([new DateOnly(2026, 6, 22)], _changes);
        Assert.Equal([false], opens);
        Assert.Equal("Presets", cut.Find("[data-part=presets]").GetAttribute("aria-label"));
    }

    [Theory]
    [InlineData("Today")]
    [InlineData("Next week")]
    public async Task ChoosePreset_ShouldShowTheChosenMonthNextTime_WhenTheCalendarWasMovedOrShowsMonths(string preset)
    {
        var cut = RenderPicker(new DateOnly(2026, 6, 15), parameters => parameters.Add(picker => picker.Presets, Presets));

        await cut.Find("[data-part=next]").ClickAsync(new());
        await cut.Find("[data-part=title]").ClickAsync(new());
        Assert.NotEmpty(cut.FindAll("[data-part=month]"));

        await cut.Tb().DatePicker("Start date").ChoosePresetAsync(preset);

        Assert.Empty(cut.FindAll("[data-part=month]"));
        Assert.Equal("June 2026", cut.Find("[data-part=title]").TextContent.Trim());
    }

    [Fact]
    public async Task ChoosePreset_ShouldTurnOffAPreset_WhenItsDateCantBeChosen()
    {
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.Presets, Presets)
            .Add(picker => picker.Max, new DateOnly(2026, 6, 20))
            .Add(picker => picker.Labels, new() { Presets = "Shortcuts" }));

        Assert.Equal([("Today", false), ("Next week", true)], cut.FindAll("[data-part=preset]")
            .Select(preset => (preset.TextContent.Trim(), preset.HasAttribute("disabled"))));
        Assert.Equal("Shortcuts", cut.Find("[data-part=presets]").GetAttribute("aria-label"));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().DatePicker("Start date").ChoosePresetAsync("Next week"));
        Assert.Contains("is turned off", error.Message);
        Assert.Empty(_changes);
    }

    [Fact]
    public async Task ChoosePreset_ShouldTakeTheMonthItsDateIsIn_WhenThePickerPicksMonths()
    {
        var cut = RenderPicker(null, parameters => parameters.Add(picker => picker.Presets, Presets)
            .Add(picker => picker.Pick, CalendarPick.Month));

        await cut.Tb().DatePicker("Start date").ChoosePresetAsync("Next week");

        Assert.Equal([new DateOnly(2026, 6, 1)], _changes);
    }

    [Theory]
    [InlineData("Tomorrow", false, "no preset named")]
    [InlineData("Today", true, "read-only or disabled")]
    public async Task ChoosePreset_ShouldThrow_WhenThePresetIsMissingOrTheFieldIsReadOnly(string preset, bool readOnly,
        string message)
    {
        var cut = RenderPicker(June3, parameters => parameters.Add(picker => picker.Presets, Presets)
            .Add(picker => picker.ReadOnly, readOnly));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().DatePicker("Start date").ChoosePresetAsync(preset));

        Assert.Contains(message, error.Message);
    }

    private static DatePreset<DateOnly>[] Presets =>
        [new("Today", new DateOnly(2026, 6, 15)), new("Next week", new DateOnly(2026, 6, 22))];

    private IRenderedComponent<TbDatePicker<DateOnly>> RenderPicker(DateOnly? value,
        Action<ComponentParameterCollectionBuilder<TbDatePicker<DateOnly>>>? configure = null) =>
        Render<TbDatePicker<DateOnly>>(parameters =>
        {
            parameters.Add(picker => picker.Value, value).Add(picker => picker.Label, "Start date")
                .Add(picker => picker.Culture, English)
                .Add(picker => picker.ValueChanged, (DateOnly? date) => _changes.Add(date));
            configure?.Invoke(parameters);
        }).DrawPopups();
}
