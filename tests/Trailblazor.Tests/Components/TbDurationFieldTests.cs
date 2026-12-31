using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDurationFieldTests : BunitContext
{
    private const string NotADuration = "Time worked must be a duration, such as 1 h 30 min.";
    private static readonly CultureInfo UsEnglish = CultureInfo.GetCultureInfo("en-US");

    public TbDurationFieldTests() => this.AddTrailblazor();

    [Fact]
    public void Render_ShouldBeASpinButtonThatSaysTheDurationInWords_WhenInteractive()
    {
        var cut = RenderField(new TimeSpan(2, 30, 0), parameters => parameters.Add(field => field.Max,
            TimeSpan.FromHours(8)));

        var input = cut.Find("input");
        Assert.Equal(["text", "spinbutton", "2 h 30 min", "9000", "0", "28800", "2 hours 30 minutes", ""],
            new[] { "type", "role", "value", "aria-valuenow", "aria-valuemin", "aria-valuemax", "aria-valuetext",
                "data-ready" }.Select(input.GetAttribute));
        Assert.Equal(cut.Find("label").GetAttribute("for"), input.Id);
    }

    [Theory]
    [InlineData(28, 0, 0, false, false, "28 h", "28 hours")]
    [InlineData(28, 0, 0, true, false, "1 d 4 h", "1 day 4 hours")]
    [InlineData(49, 1, 0, true, false, "2 d 1 h 1 min", "2 days 1 hour 1 minute")]
    [InlineData(0, 1, 30, false, true, "1 min 30 s", "1 minute 30 seconds")]
    [InlineData(0, 0, 1, false, true, "1 s", "1 second")]
    [InlineData(0, 0, 0, false, false, "0 min", "0 minutes")]
    [InlineData(0, 2, 40, false, false, "3 min", "3 minutes")]
    [InlineData(-1, -30, 0, false, false, "-1 h 30 min", "-1 hour 30 minutes")]
    public void Render_ShouldWriteAndSayTheUnitsItShows_WhenShowDaysOrShowSecondsIsSet(int hours, int minutes,
        int seconds, bool days, bool showSeconds, string shown, string said)
    {
        var cut = RenderField(new TimeSpan(hours, minutes, seconds), parameters => parameters
            .Add(field => field.ShowDays, days).Add(field => field.ShowSeconds, showSeconds)
            .Add(field => field.Min, null));

        var input = cut.Find("input");
        Assert.Equal([shown, said], [input.GetAttribute("value"), input.GetAttribute("aria-valuetext")]);
    }

    [Theory]
    [InlineData(2, 30, 0, false, "2:30")]
    [InlineData(26, 0, 0, false, "1.02:00")]
    [InlineData(-1, -5, 0, false, "-1:05")]
    [InlineData(1, 2, 3, true, "1:02:03")]
    public void Render_ShouldBeATextBoxInTimeSpansOwnForm_WhenStatic(int hours, int minutes, int seconds,
        bool showSeconds, string shown)
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderField(new TimeSpan(hours, minutes, seconds), parameters => parameters
            .Add(field => field.ShowSeconds, showSeconds).Add(field => field.Min, null));

        var input = cut.Find("input");
        Assert.Equal([shown, null, ""], [input.GetAttribute("value"), input.GetAttribute("role"),
            input.GetAttribute("data-static")]);
        // What the browser lets a static form post is what TimeSpan reads back.
        Assert.Equal(new TimeSpan(hours, minutes, seconds), TimeSpan.Parse(shown, CultureInfo.InvariantCulture));
        Assert.Matches($"^(?:{input.GetAttribute("pattern")})$", shown);
        Assert.DoesNotMatch($"^(?:{input.GetAttribute("pattern")})$", "90");
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheValueIsntATimeSpan()
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbDurationField<int>>());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(-60, false)]
    [InlineData(30, false)]
    [InlineData(0, true)]
    public void Render_ShouldThrow_WhenTheStepIsntAWholeNumberOfTheUnitsShown(int seconds, bool showSeconds)
    {
        Assert.Throws<InvalidOperationException>(() => RenderField(TimeSpan.Zero, parameters => parameters
            .Add(field => field.Step, TimeSpan.FromSeconds(seconds)).Add(field => field.ShowSeconds, showSeconds)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    public void Render_ShouldThrow_WhenTheLargeStepIsntAWholeNumberOfTheUnitsShown(int seconds)
    {
        Assert.Throws<InvalidOperationException>(() => RenderField(TimeSpan.Zero, parameters => parameters
            .Add(field => field.LargeStep, TimeSpan.FromSeconds(seconds))));
    }

    [Theory]
    [InlineData("2 h 30 min", 150)]
    [InlineData("2h30m", 150)]
    [InlineData("2 hours 30 minutes", 150)]
    [InlineData("  45 MIN ", 45)]
    [InlineData("1 d 4 h", 1680)]
    [InlineData("1 day", 1440)]
    [InlineData("90 min", 90)]
    [InlineData("1.5 h", 90)]
    [InlineData("1.5", 90)]
    [InlineData("2", 120)]
    [InlineData("2:30", 150)]
    [InlineData("26:15", 1575)]
    [InlineData("1.02:30", 1590)]
    [InlineData("90 s", 2)]
    [InlineData("1 min 29 s", 1)]
    [InlineData("-0:30", -30)]
    [InlineData("-2 h", -120)]
    public void Change_ShouldReadTheDuration_WhenTypedInWordsInHoursOrInTimeSpansForm(string text, int minutes)
    {
        TimeSpan? changed = null;
        var cut = RenderField(TimeSpan.FromMinutes(5), parameters => parameters.Add(field => field.Min, null)
            .Add(field => field.ValueChanged, (TimeSpan value) => changed = value));

        cut.Find("input").Change(text);

        Assert.Equal(TimeSpan.FromMinutes(minutes), changed);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Theory]
    [InlineData("90 s", 90)]
    [InlineData("1:02:03", 3723)]
    [InlineData("1.5 min", 90)]
    public void Change_ShouldKeepTheSeconds_WhenShowSecondsIsSet(string text, int seconds)
    {
        TimeSpan? changed = null;
        var cut = RenderField(TimeSpan.Zero, parameters => parameters.Add(field => field.ShowSeconds, true)
            .Add(field => field.ValueChanged, (TimeSpan value) => changed = value));

        cut.Find("input").Change(text);

        Assert.Equal(TimeSpan.FromSeconds(seconds), changed);
    }

    [Theory]
    [InlineData("de-DE", "1,5 h", 90)]
    [InlineData("de-DE", "1,25", 75)]
    [InlineData("de-DE", "١٫٥ h", 90)]
    [InlineData("fa-IR", "۱٫۵", 90)]
    [InlineData("fa-IR", "1.5", 90)]
    [InlineData("fa-IR", "۲:۳۰", 150)]
    [InlineData("fa-IR", "1.02:30", 1590)]
    public void Change_ShouldReadNumbersInTheFieldsCulture_WhenGivenOne(string culture, string text, int minutes)
    {
        TimeSpan? changed = null;
        var cut = Render<TbDurationField<TimeSpan>>(parameters => parameters.Add(field => field.Label, "Time worked")
            .Add(field => field.Culture, CultureInfo.GetCultureInfo(culture))
            .Add(field => field.ValueChanged, (TimeSpan value) => changed = value));

        cut.Find("input").Change(text);

        Assert.Equal(TimeSpan.FromMinutes(minutes), changed);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("2 x")]
    [InlineData("2 h 30")]
    [InlineData("h 2")]
    [InlineData("1,5 h")]
    [InlineData("2:75")]
    [InlineData("99999999999999 d")]
    [InlineData("99999999999999999999999999999999 h")]
    public void Change_ShouldExplainAndKeepTheText_WhenTheTextIsntADuration(string text)
    {
        var changes = 0;
        var cut = RenderField(TimeSpan.FromHours(1), parameters => parameters
            .Add(field => field.ValueChanged, (TimeSpan _) => changes++));

        cut.Find("input").Change(text);

        var input = cut.Find("input");
        Assert.Equal(0, changes);
        Assert.Equal(NotADuration, cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Equal([text, "true", null, text], [input.GetAttribute("value"), input.GetAttribute("aria-invalid"),
            input.GetAttribute("aria-valuenow"), input.GetAttribute("aria-valuetext")]);
    }

    [Fact]
    public void Change_ShouldClearTheValue_WhenANullableFieldIsEmptied()
    {
        TimeSpan? changed = TimeSpan.FromHours(1);
        var cut = Render<TbDurationField<TimeSpan?>>(parameters => parameters.Add(field => field.Label, "Estimate")
            .Add(field => field.Value, TimeSpan.FromHours(1))
            .Add(field => field.ValueChanged, (TimeSpan? value) => changed = value));

        cut.Find("input").Change(" ");

        Assert.Null(changed);
        Assert.Equal([null, null], [cut.Find("input").GetAttribute("aria-valuenow"),
            cut.Find("input").GetAttribute("aria-valuetext")]);
    }

    [Fact]
    public void Change_ShouldAskForADuration_WhenANonNullableFieldIsEmptied()
    {
        var cut = RenderField(TimeSpan.FromHours(1));

        cut.Find("input").Change("");

        Assert.Equal("Time worked is required.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Required_ShouldAskForADuration_WhenANullableFieldIsEmptied()
    {
        var cut = Render<TbDurationField<TimeSpan?>>(parameters => parameters.Add(field => field.Label, "Estimate")
            .Add(field => field.Required, true).Add(field => field.Value, TimeSpan.FromHours(1))
            .Add(field => field.ValueChanged, (TimeSpan? _) => { }));

        cut.Find("input").Change("");

        Assert.Equal("true", cut.Find("input").GetAttribute("aria-required"));
        Assert.Equal("Estimate is required.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Theory]
    [InlineData("10 h", 15, 480, "Time worked must be from 15 min to 8 h.")]
    [InlineData("10 min", 15, 480, "Time worked must be from 15 min to 8 h.")]
    [InlineData("10 min", 15, null, "Time worked must be at least 15 min.")]
    [InlineData("10 h", null, 480, "Time worked must be at most 8 h.")]
    public void Change_ShouldExplainTheLimitsAndKeepTheValue_WhenATypedDurationIsOutsideThem(string text,
        int? minMinutes, int? maxMinutes, string message)
    {
        var changes = 0;
        var cut = RenderField(TimeSpan.FromHours(1), parameters => parameters
            .Add(field => field.Min, minMinutes is { } min ? TimeSpan.FromMinutes(min) : null)
            .Add(field => field.Max, maxMinutes is { } max ? TimeSpan.FromMinutes(max) : null)
            .Add(field => field.ValueChanged, (TimeSpan _) => changes++));

        cut.Find("input").Change(text);

        Assert.Equal(0, changes);
        Assert.Equal(message, cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Change_ShouldRefuseANegativeDuration_WhenMinIsLeftAtZero()
    {
        var cut = RenderField(TimeSpan.FromHours(1));

        cut.Find("input").Change("-1 h");

        Assert.Equal("Time worked must be at least 0 min.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Labels_ShouldWordTheMessagesWithTheLabel_WhenGiven()
    {
        var cut = RenderField(TimeSpan.FromHours(1), parameters => parameters.Add(field => field.Max,
                TimeSpan.FromHours(8))
            .Add(field => field.Labels, new DurationFieldLabels
            {
                NotADuration = "Type {0} like {1}.", Range = "{0}: {1} to {2}.",
            }));

        cut.Find("input").Change("soon");
        var notADuration = cut.Find("[data-part=error]").TextContent.Trim();
        cut.Find("input").Change("9 h");

        Assert.Equal(["Type Time worked like 1 h 30 min.", "Time worked: 0 min to 8 h."],
            [notADuration, cut.Find("[data-part=error]").TextContent.Trim()]);
    }

    [Theory]
    [InlineData("ArrowUp", false, 75)]
    [InlineData("ArrowDown", false, 45)]
    [InlineData("ArrowUp", true, 60)]
    public void KeyDown_ShouldStepByTheStep_WhenAnArrowIsPressedAndTheFieldIsntReadOnly(string key, bool readOnly,
        int expected)
    {
        var value = TimeSpan.FromHours(1);
        var cut = RenderField(value, parameters => parameters.Add(field => field.Step, TimeSpan.FromMinutes(15))
            .Add(field => field.ReadOnly, readOnly).Add(field => field.ValueChanged, (TimeSpan next) => value = next));

        cut.Find("input").KeyDown(key);

        Assert.Equal(TimeSpan.FromMinutes(expected), value);
    }

    [Theory]
    [InlineData("ArrowUp", 75)]
    [InlineData("ArrowDown", 60)]
    public void KeyDown_ShouldLandOnTheStep_WhenTheDurationIsOffIt(string key, int expected)
    {
        var value = TimeSpan.FromMinutes(70);
        var cut = RenderField(value, parameters => parameters.Add(field => field.Step, TimeSpan.FromMinutes(15))
            .Add(field => field.ValueChanged, (TimeSpan next) => value = next));

        cut.Find("input").KeyDown(key);

        Assert.Equal(TimeSpan.FromMinutes(expected), value);
    }

    [Theory]
    [InlineData(0, "ArrowDown", 0)]
    [InlineData(470, "ArrowUp", 480)]
    public void KeyDown_ShouldStopAtTheLimit_WhenAStepWouldPassIt(int start, string key, int expected)
    {
        var value = TimeSpan.FromMinutes(start);
        var cut = RenderField(value, parameters => parameters.Add(field => field.Step, TimeSpan.FromMinutes(15))
            .Add(field => field.Max, TimeSpan.FromHours(8)).Add(field => field.ValueChanged,
                (TimeSpan next) => value = next));

        cut.Find("input").KeyDown(key);

        Assert.Equal(TimeSpan.FromMinutes(expected), value);
    }

    [Theory]
    [InlineData(30, 45)]
    [InlineData(null, 15)]
    public void KeyDown_ShouldStepFromTheMinimum_WhenTheFieldIsEmpty(int? minMinutes, int expected)
    {
        TimeSpan? value = null;
        var cut = Render<TbDurationField<TimeSpan?>>(parameters => parameters.Add(field => field.Label, "Estimate")
            .Add(field => field.Step, TimeSpan.FromMinutes(15))
            .Add(field => field.Min, minMinutes is { } min ? TimeSpan.FromMinutes(min) : null)
            .Add(field => field.ValueChanged, (TimeSpan? next) => value = next));

        cut.Find("input").KeyDown("ArrowUp");

        Assert.Equal(TimeSpan.FromMinutes(expected), value);
    }

    [Fact]
    public void KeyDown_ShouldLeaveTheDuration_WhenAnImeIsComposing()
    {
        var changes = 0;
        var cut = RenderField(TimeSpan.FromHours(1), parameters => parameters
            .Add(field => field.ValueChanged, (TimeSpan _) => changes++));

        cut.Find("input").KeyDown(new KeyboardEventArgs { Key = "ArrowUp", IsComposing = true });

        Assert.Equal(0, changes);
    }

    [Theory]
    [InlineData(15, null, 1, 135)]
    [InlineData(15, null, -1, 15)]
    [InlineData(15, 30, 1, 105)]
    [InlineData(120, null, 1, 1200)]
    [InlineData(25, null, 1, 150)]
    public async Task Step_ShouldTakeALargeStep_WhenPageUpOrPageDownAsksForOne(int stepMinutes, int? largeMinutes,
        int direction, int expected)
    {
        var value = TimeSpan.FromMinutes(75);
        var cut = RenderField(value, parameters => parameters
            .Add(field => field.Step, TimeSpan.FromMinutes(stepMinutes))
            .Add(field => field.LargeStep, largeMinutes is { } large ? TimeSpan.FromMinutes(large) : null)
            .Add(field => field.ValueChanged, (TimeSpan next) => value = next));

        await cut.Find("input").TriggerEventAsync("ontbnumberstep",
            new NumberStepEventArgs { Direction = direction, Large = true });

        Assert.Equal(TimeSpan.FromMinutes(expected), value);
    }

    [Fact]
    public async Task Step_ShouldLeaveTheDuration_WhenTheFieldIsReadOnly()
    {
        var changes = 0;
        var cut = RenderField(TimeSpan.FromHours(1), parameters => parameters.Add(field => field.ReadOnly, true)
            .Add(field => field.ValueChanged, (TimeSpan _) => changes++));

        await cut.Find("input").TriggerEventAsync("ontbnumberstep",
            new NumberStepEventArgs { Direction = 1, Large = true });

        Assert.Equal(0, changes);
        var input = cut.Find("input");
        Assert.Equal(["1 h", ""], [input.GetAttribute("value"), input.GetAttribute("readonly")]);
    }

    [Fact]
    public void Submit_ShouldExplainALimitAndRefuse_WhenTheAppSetADurationPastIt()
    {
        var submitted = 0;
        var cut = Render<TbForm>(parameters => parameters
            .Add(form => form.OnValidSubmit, (EditContext _) => submitted++)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbDurationField<TimeSpan>>(0);
                builder.AddAttribute(1, "Label", "Time worked");
                builder.AddAttribute(2, "Value", TimeSpan.FromHours(10));
                builder.AddAttribute(3, "Max", (TimeSpan?)TimeSpan.FromHours(8));
                builder.AddAttribute(4, "Culture", UsEnglish);
                builder.CloseComponent();
            })));
        Assert.Empty(cut.FindAll("[data-part=error]"));

        cut.Find("form").Submit();

        Assert.Equal(0, submitted);
        Assert.Equal("Time worked must be from 0 min to 8 h.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Reset_ShouldPutTheDurationBack_WhenTheFormResets()
    {
        var worked = TimeSpan.FromHours(2);
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbDurationField<TimeSpan>>(0);
            builder.AddAttribute(1, "Label", "Time worked");
            builder.AddAttribute(2, "Value", worked);
            builder.AddAttribute(3, "ValueChanged",
                EventCallback.Factory.Create<TimeSpan>(this, (TimeSpan next) => worked = next));
            builder.AddAttribute(4, "Culture", UsEnglish);
            builder.CloseComponent();
        })));
        cut.Find("input").Change("soon");

        cut.Find("form").Reset();

        Assert.Equal(TimeSpan.FromHours(2), worked);
        Assert.Equal("2 h", cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Theory]
    [InlineData("de-DE", "2 Std. 30 Min.", "2 Stunden 30 Minuten", "2 Std 30 min")]
    [InlineData("fr-FR", "2 h 30 min", "2 heures 30 minutes", "2h30m")]
    [InlineData("ja-JP", "2時間 30分", "2時間 30分", "2時間30分")]
    [InlineData("pl-PL", "2 godz. 30 min", "2 godziny 30 minut", "2 godz 30 minut")]
    public void Render_ShouldWriteSayAndReadTheAppsWords_WhenTheAppIsInAnotherLanguage(string culture, string shown,
        string said, string typed)
    {
        Services.AddTrailblazorLocalization();
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        TimeSpan? changed = null;
        var cut = Render<TbDurationField<TimeSpan>>(parameters => parameters.Add(field => field.Label, "Time worked")
            .Add(field => field.Value, new TimeSpan(2, 30, 0))
            .Add(field => field.ValueChanged, (TimeSpan value) => changed = value));
        var input = cut.Find("input");
        var (before, beforeSaid) = (input.GetAttribute("value"), input.GetAttribute("aria-valuetext"));

        cut.Find("input").Change(typed.Replace("30", "45", StringComparison.Ordinal));

        Assert.Equal([shown, said], [before, beforeSaid]);
        Assert.Equal(new TimeSpan(2, 45, 0), changed);
    }

    public static TheoryData<string> Languages => new(TbResourceLocalizer.Languages);

    [Theory]
    [MemberData(nameof(Languages))]
    public void Change_ShouldReadBackWhatTheFieldWritesAndSays_WhenTheAppIsInAnyLanguageItShips(string language)
    {
        Services.AddTrailblazorLocalization();
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        TimeSpan[] durations = [new(1, 1, 1, 1), new(2, 2, 2, 2), new(5, 5, 5, 5), new(22, 22, 22), TimeSpan.Zero];
        var read = new List<TimeSpan>();
        var cut = Render<TbDurationField<TimeSpan>>(parameters => parameters.Add(field => field.Label, "Time worked")
            .Add(field => field.ShowDays, true).Add(field => field.ShowSeconds, true)
            .Add(field => field.ValueChanged, (TimeSpan value) => read.Add(value)));

        var texts = durations.SelectMany(duration =>
        {
            cut.Render(parameters => parameters.Add(field => field.Value, duration));
            var input = cut.Find("input");
            return new[] { input.GetAttribute("value")!, input.GetAttribute("aria-valuetext")! };
        }).ToList();
        foreach (var text in texts)
        {
            cut.Render(parameters => parameters.Add(field => field.Value, TimeSpan.FromDays(9)));
            cut.Find("input").Change(text);
        }

        Assert.Equal(durations.SelectMany(duration => new[] { duration, duration }), read);
    }

    [Fact]
    public async Task Driver_ShouldTypeStepAndReadTheDuration_WhenTheFieldIsInteractive()
    {
        var value = TimeSpan.FromHours(1);
        var cut = RenderField(value, parameters => parameters.Add(field => field.Step, TimeSpan.FromMinutes(15))
            .Add(field => field.ValueChanged, (TimeSpan next) => value = next));
        var field = cut.Tb().DurationField("Time worked");

        await field.EnterAsync("2:30");
        cut.Render(parameters => parameters.Add(component => component.Value, value));
        await field.StepAsync(-2);

        Assert.Equal((TimeSpan.FromMinutes(120), TimeSpan.FromMinutes(120), "2 h"), (value, field.Value, field.Text));
    }

    [Fact]
    public void Driver_ShouldReadTheDurationAndRefuseToType_WhenTheFieldIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = RenderField(new TimeSpan(26, 15, 0));
        var field = cut.Tb().DurationField("Time worked");

        Assert.Equal((new TimeSpan(26, 15, 0), "1.02:15"), (field.Value, field.Text));
        Assert.Throws<InvalidOperationException>(() => field.EnterAsync("3 h").GetAwaiter().GetResult());
        Assert.Throws<InvalidOperationException>(() => field.StepAsync(1).GetAwaiter().GetResult());
    }

    [Fact]
    public void Driver_ShouldRefuseToTypeOrStep_WhenTheFieldIsReadOnly()
    {
        var field = RenderField(TimeSpan.FromHours(1), parameters => parameters.Add(component => component.ReadOnly,
            true)).Tb().DurationField("Time worked");

        Assert.Throws<InvalidOperationException>(() => field.EnterAsync("3 h").GetAwaiter().GetResult());
        Assert.Throws<InvalidOperationException>(() => field.StepAsync(1).GetAwaiter().GetResult());
    }

    [Fact]
    public async Task Telemetry_ShouldCountEachStepAndATypedDurationOnce_WhenTheUserChangesIt()
    {
        var telemetry = this.CollectTelemetry();
        var value = TimeSpan.FromHours(1);
        var cut = RenderField(value, parameters => parameters.Add(field => field.TelemetryName, "time-worked")
            .Add(field => field.ValueChanged, (TimeSpan next) => value = next));
        var field = cut.Tb().DurationField("Time worked");

        await field.StepAsync(2);
        await field.EnterAsync("3 h");
        cut.Render(parameters => parameters.Add(component => component.Value, TimeSpan.FromHours(4)));

        Assert.Equal(["change", "change", "change"], telemetry.Used("time-worked").Select(use => use.Action));
    }

    [Fact]
    public async Task Clear_ShouldEmptyTheField_WhenTheClearButtonIsClicked()
    {
        TimeSpan? value = new TimeSpan(1, 30, 0);
        var cut = Render<TbDurationField<TimeSpan?>>(parameters => parameters.Add(field => field.Label, "Drive time")
            .Add(field => field.Clearable, true).Add(field => field.Placeholder, "2 h 30 min")
            .Bind(field => field.Value, value, next => value = next));
        Assert.Equal("2 h 30 min", cut.Find("input").GetAttribute("placeholder"));

        await cut.Find("[data-part=clear]").ClickAsync(new());

        Assert.Null(value);
        Assert.Null(cut.Tb().DurationField("Drive time").Error);
        Assert.Empty(cut.FindAll("[data-part=clear]"));
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public void Render_ShouldThrow_WhenAClearableFieldsTypeIsNotNullable()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            RenderField(TimeSpan.Zero, parameters => parameters.Add(field => field.Clearable, true)));

        Assert.Contains("TimeSpan?", failure.Message);
    }

    private IRenderedComponent<TbDurationField<TimeSpan>> RenderField(TimeSpan value,
        Action<ComponentParameterCollectionBuilder<TbDurationField<TimeSpan>>>? configure = null) =>
        Render<TbDurationField<TimeSpan>>(parameters =>
        {
            parameters.Add(field => field.Label, "Time worked").Add(field => field.Value, value)
                .Add(field => field.Culture, UsEnglish);
            configure?.Invoke(parameters);
        });
}
