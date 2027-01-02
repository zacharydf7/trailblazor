using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Tests.Components;

public class TbNumberFieldTests : BunitContext
{
    public TbNumberFieldTests() => this.AddTrailblazor();

    [Fact]
    public void Render_ShouldKeepStartAndEndNextToTheNumber_WhenTheFieldHasStepButtons()
    {
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Trail fee")
            .Add(field => field.Start, "$").Add(field => field.End, "a day"));

        // A prefix before the minus button would read as a negative amount.
        Assert.Equal(["decrement", "start", "input", "end", "increment"],
            cut.Find("[data-part=control]").Children.Select(part => part.GetAttribute("data-part")));
    }

    [Theory]
    [InlineData(null, "ontbnumberchange")]
    [InlineData("N0", "onchange")]
    public async Task Change_ShouldReachTheField_WhenItRendersBetweenATestReadingTheInputAndRaisingItsEvent(
        string? format, string committing)
    {
        int? copies = null;
        var cut = Render<TbNumberField<int?>>(parameters => parameters.Add(field => field.Format, format)
            .Add(field => field.ValueChanged, (int? value) => copies = value));
        var handler = HandlerIds.Read(cut.Find("[data-part=input]"), committing);

        // As when a background continuation renders the field while a test is raising the event it found.
        cut.Render();
        EventArgs change = format is null ? new NumberChangeEventArgs { Value = "12" }
            : new ChangeEventArgs { Value = "12" };
        await HandlerIds.DispatchAsync(Renderer, handler, cut.ComponentId, "12", change);

        Assert.Equal(12, copies);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("N0")]
    public void Render_ShouldShowThePlaceholderInTheInput_WhenOneIsSet(string? format)
    {
        var cut = Render<TbNumberField<int?>>(parameters => parameters.Add(field => field.Label, "Copy limit")
            .Add(field => field.Format, format).Add(field => field.Placeholder, "No limit"));

        Assert.Equal("No limit", cut.Find("[data-part=input]").GetAttribute("placeholder"));
    }

    [Fact]
    public void Render_ShouldBeANumberInputWithItsLimits_WhenMinMaxAndStepAreSet()
    {
        var cut = Render<TbNumberField<double>>(parameters => parameters
            .Add(field => field.Label, "Weight")
            .Add(field => field.Value, 2.5)
            .Add(field => field.Min, 0m)
            .Add(field => field.Max, 10m)
            .Add(field => field.Step, 0.25m));

        var input = cut.Find("[data-part=input]");
        Assert.Equal("number", input.GetAttribute("type"));
        Assert.Equal("2.5", input.GetAttribute("value"));
        Assert.Equal("0", input.GetAttribute("min"));
        Assert.Equal("10", input.GetAttribute("max"));
        // A step of its own would make the browser refuse a number between two steps.
        Assert.Equal(("any", "0.25"), (input.GetAttribute("step"), input.GetAttribute("data-step")));
    }

    [Fact]
    public void Render_ShouldWriteTheValueWithAPeriod_WhenTheCultureUsesACommaForDecimals()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var cut = Render<TbNumberField<decimal>>(parameters => parameters.Add(field => field.Value, 1.5m));

            Assert.Equal("1.5", cut.Find("input").GetAttribute("value"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData("increment", 5)]
    [InlineData("decrement", -5)]
    public void Click_ShouldStepTheValue_WhenAStepButtonIsClicked(string button, int expected)
    {
        var value = 0;
        var cut = Render<TbNumberField<int>>(parameters => parameters
            .Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (int number) => value = number)
            .Add(field => field.Step, 5m));

        cut.Find($"[data-part={button}]").Click();

        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData(1.5, null, "increment", 2)]
    [InlineData(1.5, null, "decrement", 1)]
    [InlineData(-1.5, null, "increment", -1)]
    [InlineData(-1.5, null, "decrement", -2)]
    [InlineData(2, 0.5, "increment", 2.5)]
    [InlineData(2, 0.5, "decrement", 1.5)]
    public void Click_ShouldLandOnTheStepCountedFromMin_WhenTheValueIsOffTheStep(double start, double? min,
        string button, double expected)
    {
        var value = (decimal)start;
        var cut = Render<TbNumberField<decimal>>(parameters => parameters.Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (decimal number) => value = number)
            .Add(field => field.Min, (decimal?)min));

        cut.Find($"[data-part={button}]").Click();

        Assert.Equal((decimal)expected, value);
    }

    [Fact]
    public void Click_ShouldNotThrow_WhenTheValueIsNearTheLimitOfADecimal()
    {
        var value = 1e27m;
        var cut = Render<TbNumberField<decimal>>(parameters => parameters.Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (decimal number) => value = number).Add(field => field.Step, 0.01m));

        cut.Find("[data-part=increment]").Click();

        // A decimal can't hold 1e27 plus 0.01, so the step leaves the value as it was.
        Assert.Equal(1e27m, value);
    }

    [Fact]
    public void Click_ShouldLandOnTheStepBelow_WhenTheStepAboveIsPastTheLargestDecimal()
    {
        // The step above this value is past decimal.MaxValue, so finding the step below mustn't work it out first.
        var value = decimal.MaxValue - 1e19m;
        var cut = Render<TbNumberField<decimal>>(parameters => parameters.Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (decimal number) => value = number).Add(field => field.Step, 1e20m));

        cut.Find("[data-part=decrement]").Click();

        Assert.Equal(79228162500000000000000000000m, value);
    }

    [Theory]
    [InlineData("increment", 2)]
    [InlineData("decrement", 1)]
    public void Click_ShouldLandOnTheStep_WhenMinIsTheSmallestDecimal(string button, int expected)
    {
        // The distance from this Min to 1.5 is more than a decimal can hold.
        var value = 1.5m;
        var cut = Render<TbNumberField<decimal>>(parameters => parameters.Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (decimal number) => value = number)
            .Add(field => field.Min, decimal.MinValue));

        cut.Find($"[data-part={button}]").Click();

        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData(1, 6)]
    [InlineData(-1, 4)]
    public async Task Step_ShouldMoveByTheLargeStep_WhenItIsSmallerThanTheStep(int direction, int expected)
    {
        var value = 5;
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (int number) => value = number).Add(field => field.Step, 10m)
            .Add(field => field.LargeStep, 1m));

        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep",
            new NumberStepEventArgs { Direction = direction, Large = true });

        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Render_ShouldThrow_WhenTheStepIsntPositive(int step)
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Step, (decimal)step)));

        Assert.Equal($"Step must be greater than 0, not {step}.", error.Message);
    }

    [Fact]
    public void Render_ShouldTurnOffTheStepButtonsAndMakeTheInputReadOnly_WhenReadOnly()
    {
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Value, 5)
            .Add(field => field.ReadOnly, true));

        Assert.True(cut.Find("input").HasAttribute("readonly"));
        Assert.True(cut.Find("[data-part=decrement]").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-part=increment]").HasAttribute("disabled"));
    }

    [Fact]
    public void Render_ShouldDisableDecrease_WhenAnUnsignedValueIsAtZero()
    {
        var cut = Render<TbNumberField<byte>>(parameters => parameters.Add(field => field.Value, (byte)0));

        Assert.True(cut.Find("[data-part=decrement]").HasAttribute("disabled"));
    }

    [Fact]
    public void Click_ShouldStopAtTheTypesLimit_WhenAStepWouldPassIt()
    {
        var value = int.MaxValue - 1;
        var cut = Render<TbNumberField<int>>(parameters => parameters
            .Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (int number) => value = number)
            .Add(field => field.Step, 5m));

        cut.Find("[data-part=increment]").Click();

        Assert.Equal(int.MaxValue, value);
        Assert.True(cut.Find("[data-part=increment]").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(1e30)]
    public void Render_ShouldDisableTheStepButtons_WhenADoubleCannotBeStepped(double number)
    {
        var cut = Render<TbNumberField<double>>(parameters => parameters
            .Add(field => field.Value, number)
            .Add(field => field.Min, 0m));

        Assert.True(cut.Find("[data-part=increment]").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-part=decrement]").HasAttribute("disabled"));
    }

    [Fact]
    public void Change_ShouldAcceptAHugeDouble_WhenItIsWithinTheLimits()
    {
        var value = 0.0;
        var cut = Render<TbNumberField<double>>(parameters => parameters
            .Add(field => field.Value, value)
            .Add(field => field.Min, 0m)
            .Add(field => field.ValueChanged, (double number) => value = number));

        Commit(cut, "1e29");

        Assert.Equal(1e29, value);
    }

    [Fact]
    public void Click_ShouldStopAtTheLimitAndDisableTheButton_WhenAStepWouldPassIt()
    {
        var cut = Render<TbNumberField<int>>(parameters => parameters
            .Add(field => field.Value, 9)
            .Add(field => field.Max, 10m)
            .Add(field => field.Step, 5m));

        cut.Find("[data-part=increment]").Click();

        Assert.Equal("10", cut.Find("input").GetAttribute("value"));
        Assert.True(cut.Find("[data-part=increment]").HasAttribute("disabled"));
        Assert.False(cut.Find("[data-part=decrement]").HasAttribute("disabled"));
    }

    [Fact]
    public void Click_ShouldStartFromTheMinimum_WhenTheFieldIsEmpty()
    {
        int? value = null;
        var cut = Render<TbNumberField<int?>>(parameters => parameters
            .Add(field => field.Min, 3m)
            .Add(field => field.ValueChanged, (int? number) => value = number));

        cut.Find("[data-part=increment]").Click();

        Assert.Equal(4, value);
    }

    [Theory]
    [InlineData("12", 0, 10, "Pick 0 to 10 for Quantity.")]
    [InlineData("-1", 0, null, "Pick 0 or more for Quantity.")]
    [InlineData("12", null, 10, "Pick 10 or less for Quantity.")]
    [InlineData("many", 0, 10, "Quantity takes digits.")]
    public void Labels_ShouldWordTheMessagesWithTheLabel_WhenGiven(string text, int? min, int? max, string message)
    {
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Quantity")
            .Add(field => field.Min, min).Add(field => field.Max, max).Add(field => field.Labels, new()
            {
                Range = "Pick {1} to {2} for {0}.", AtLeast = "Pick {1} or more for {0}.",
                AtMost = "Pick {1} or less for {0}.", NotANumber = "{0} takes digits.",
            }));

        Commit(cut, text);

        Assert.Equal(message, cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Labels_ShouldNameTheButtons_WhenGiven()
    {
        var cut = Render<TbNumberField<int?>>(parameters => parameters.Add(field => field.Label, "Quantity")
            .Add(field => field.Labels, new() { Decrease = "One fewer", Increase = "One more", Clear = "No limit" })
            .Add(field => field.Clearable, true).Add(field => field.Value, 4));

        Assert.Equal(("One fewer", "One more", "No limit"), (
            cut.Find("[data-part=decrement]").GetAttribute("aria-label"),
            cut.Find("[data-part=increment]").GetAttribute("aria-label"),
            cut.Find("[data-part=clear]").GetAttribute("aria-label")));
    }

    [Theory]
    [InlineData("12", 0, 10, "Quantity must be from 0 to 10.")]
    [InlineData("-1", 0, 10, "Quantity must be from 0 to 10.")]
    [InlineData("-1", 0, null, "Quantity must be at least 0.")]
    [InlineData("12", null, 10, "Quantity must be at most 10.")]
    public void Change_ShouldShowAnErrorAndKeepTheValue_WhenGivenANumberOutsideTheLimits(string text, int? min,
        int? max, string message)
    {
        var raised = false;
        var cut = Render<TbNumberField<int>>(parameters => parameters
            .Add(field => field.Label, "Quantity")
            .Add(field => field.Value, 5)
            .Add(field => field.Min, min)
            .Add(field => field.Max, max)
            .Add(field => field.ValueChanged, (int _) => raised = true));

        Commit(cut, text);

        Assert.Equal(message, cut.Find("[data-part=error]").TextContent.Trim());
        Assert.False(raised);
    }

    [Theory]
    [InlineData("P0", "en-US", 0.0, 1.0, "150%", "Rate must be from 0% to 100%.")]
    [InlineData("N1", "fr-FR", 0.0, 1.5, "2,5", "Rate must be from 0,0 to 1,5.")]
    public void Change_ShouldGiveTheLimitsAsTheFieldShowsNumbers_WhenAFormattedFieldGetsANumberOutsideThem(
        string format, string culture, double min, double max, string text, string message)
    {
        var cut = RenderFormatted(format, culture, 0.5m, parameters => parameters.Add(field => field.Label, "Rate")
            .Add(field => field.Min, (decimal)min).Add(field => field.Max, (decimal)max));

        cut.Find("input").Change(text);

        Assert.Equal(message, cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Theory]
    [InlineData(null, "Quantity is required.")]
    [InlineData("Say how many.", "Say how many.")]
    public void Change_ShouldAskForAValueAndKeepTheOldOne_WhenANonNullableFieldIsEmptied(string? required,
        string message)
    {
        var changed = false;
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Quantity")
            .Add(field => field.Value, 4).Add(field => field.RequiredMessage, required)
            .Add(field => field.ValueChanged, (int _) => changed = true));

        Commit(cut, "");

        Assert.False(changed);
        Assert.Equal(message, cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("N0")]
    public void Clear_ShouldEmptyTheFieldAndFocusIt_WhenClicked(string? format)
    {
        List<int?> values = [];
        var cut = Render<TbNumberField<int?>>(parameters => parameters.Add(field => field.Clearable, true)
            .Add(field => field.Label, "Copies").Add(field => field.Value, 4).Add(field => field.Format, format)
            .Add(field => field.ValueChanged, (int? value) => values.Add(value)));
        var input = cut.Find("input").GetAttribute("blazor:elementreference");
        var clear = cut.Find("[data-part=clear]");
        Assert.Equal("Clear", clear.GetAttribute("aria-label"));
        Assert.Equal("Copies", cut.Find($"[id='{clear.GetAttribute("aria-describedby")}']").TextContent.Trim());

        clear.Click();

        Assert.Equal([null], values);
        Assert.Equal(input, ((ElementReference)JSInterop.VerifyFocusAsyncInvoke().Arguments[0]!).Id);
        Assert.Empty(cut.FindAll("[data-part=clear]"));
    }

    [Theory]
    [InlineData(0, false, false, true)]
    [InlineData(null, false, false, false)]
    [InlineData(4, true, false, false)]
    [InlineData(4, false, true, false)]
    public void Render_ShouldShowTheClearButtonOnlyForANumberThatCanChange_WhenClearable(int? value, bool disabled,
        bool readOnly, bool shown)
    {
        var cut = Render<TbNumberField<int?>>(parameters => parameters.Add(field => field.Clearable, true)
            .Add(field => field.Value, value).Add(field => field.Disabled, disabled)
            .Add(field => field.ReadOnly, readOnly));

        Assert.Equal(shown, cut.FindAll("[data-part=clear]").Count == 1);
    }

    [Fact]
    public void Render_ShouldKeepTheEndContentsComponents_WhenTheClearButtonComesAndGoes()
    {
        var cut = Render<TbNumberField<int?>>(parameters => parameters.Add(field => field.Clearable, true)
            .Add(field => field.End, builder =>
            {
                builder.OpenComponent<TbButton>(0);
                builder.CloseComponent();
            }));
        var button = cut.FindComponent<TbButton>().Instance;

        cut.Render(parameters => parameters.Add(field => field.Value, 4));

        Assert.Single(cut.FindAll("[data-part=clear]"));
        Assert.Same(button, cut.FindComponent<TbButton>().Instance);

        cut.Render(parameters => parameters.Add(field => field.Value, null));

        Assert.Empty(cut.FindAll("[data-part=clear]"));
        Assert.Same(button, cut.FindComponent<TbButton>().Instance);
    }

    [Fact]
    public void Change_ShouldShowTheModelsOwnRequiredMessage_WhenANonNullableFieldIsEmptied()
    {
        var model = new Package { Width = 4 };
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Width")
            .Add(field => field.Value, model.Width).Add(field => field.ValueExpression, () => model.Width));

        Commit(cut, "");

        Assert.Equal("Enter a width.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.False(cut.Find("input").HasAttribute("aria-required"));
    }

    private sealed class Package
    {
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Enter a width.")]
        public int Width { get; set; }
    }

    [Fact]
    public void Render_ShouldLeaveOutTheClearButton_WhenThePageIsStatic()
    {
        Renderer.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbNumberField<int?>>(parameters => parameters.Add(field => field.Clearable, true)
            .Add(field => field.Value, 4));

        Assert.Empty(cut.FindAll("[data-part=clear]"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenAClearableFieldsTypeIsNotNullable()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbNumberField<decimal>>(parameters =>
            parameters.Add(field => field.Clearable, true)));

        Assert.Equal("TbNumberField is Clearable, so it needs a nullable type, such as Decimal?.", error.Message);
    }

    [Fact]
    public void Change_ShouldShowAnErrorAndKeepTheValue_WhenTheBrowserCannotReadTheText()
    {
        int? value = 4;
        var cut = Render<TbNumberField<int?>>(parameters => parameters
            .Add(field => field.Label, "Copies")
            .Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (int? number) => value = number));

        cut.Find("input").TriggerEvent("ontbnumberchange", new NumberChangeEventArgs { Value = "", BadInput = true });

        Assert.Equal(4, value);
        Assert.Equal("Copies must be a number.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Change_ShouldClearTheValue_WhenANullableFieldIsEmptied()
    {
        int? value = 4;
        var cut = Render<TbNumberField<int?>>(parameters => parameters
            .Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (int? number) => value = number));

        Commit(cut, "");

        Assert.Null(value);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Leave_ShouldShowAnError_WhenTheBrowserCannotReadTheText()
    {
        var cut = Render<TbNumberField<int?>>(parameters => parameters.Add(field => field.Label, "Copies"));

        cut.Find("input").TriggerEvent("ontbnumberleave", new NumberChangeEventArgs { Value = "", BadInput = true });

        Assert.Equal("Copies must be a number.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Leave_ShouldClearTheErrorAndTheValue_WhenUnreadableTextIsDeleted()
    {
        int? value = 4;
        var cut = Render<TbNumberField<int?>>(parameters => parameters
            .Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (int? number) => value = number));
        cut.Find("input").TriggerEvent("ontbnumberchange", new NumberChangeEventArgs { Value = "", BadInput = true });

        cut.Find("input").TriggerEvent("ontbnumberleave", new NumberChangeEventArgs { Value = "" });

        Assert.Null(value);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Theory]
    [InlineData("1e3", 1000)]
    [InlineData("-3E2", -300)]
    [InlineData("1.5e1", 15)]
    [InlineData("0e5", 0)]
    public void Change_ShouldReadAnExponent_WhenAnIntegerFieldIsGivenOne(string text, int expected)
    {
        var value = 0;
        var cut = Render<TbNumberField<int>>(parameters => parameters
            .Add(field => field.ValueChanged, (int number) => value = number));

        Commit(cut, text);

        Assert.Equal(expected, value);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Change_ShouldReadAnExponent_WhenADecimalFieldIsGivenOne()
    {
        var value = 0m;
        var cut = Render<TbNumberField<decimal>>(parameters => parameters
            .Add(field => field.ValueChanged, (decimal number) => value = number));

        Commit(cut, "2.5e-2");

        Assert.Equal(0.025m, value);
    }

    [Theory]
    [InlineData("1.5e0")]
    [InlineData("1e10")]
    [InlineData("1e40")]
    [InlineData("1e-30")]
    [InlineData("-5e-400")]
    public void Change_ShouldShowAnError_WhenAnExponentGivesAFractionOrANumberPastTheType(string text)
    {
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Copies"));

        Commit(cut, text);

        Assert.Equal("Copies must be a number.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Change_ShouldReadTheNumber_WhenTheFieldHoldsASmallWholeType()
    {
        Assert.Equal((byte)7, Committed<byte>("7"));
        Assert.Equal((byte)0, Committed<byte>("0"));
        Assert.Equal((sbyte)-7, Committed<sbyte>("-7"));
        Assert.Equal((short)1000, Committed<short>("1e3"));
        Assert.Equal((ushort)1000, Committed<ushort>("1,000"));
        Assert.Equal(7u, Committed<uint>(" 7 "));
        Assert.Equal(70ul, Committed<ulong>("7e1"));
    }

    [Fact]
    public void Change_ShouldShowAnErrorInsteadOfThrowing_WhenASmallWholeTypeGetsTextItCantHold()
    {
        string[] errors =
        [
            ErrorAfter<byte>("abc"), ErrorAfter<byte>("1.5"), ErrorAfter<byte>("300"), ErrorAfter<byte>("1e3"),
            ErrorAfter<byte>("-1"), ErrorAfter<sbyte>("abc"), ErrorAfter<sbyte>("1.5"), ErrorAfter<sbyte>("200"),
            ErrorAfter<short>("abc"), ErrorAfter<short>("1.5"), ErrorAfter<short>("40000"), ErrorAfter<ushort>("abc"),
            ErrorAfter<ushort>("1.5"), ErrorAfter<ushort>("70000"), ErrorAfter<uint>("abc"), ErrorAfter<uint>("1.5"),
            ErrorAfter<uint>("5000000000"), ErrorAfter<ulong>("abc"), ErrorAfter<ulong>("1.5"), ErrorAfter<ulong>("-1"),
            ErrorAfter<ulong>("100000000000000000000000000000"), ErrorAfter<long>("-100000000000000000000000000000"),
        ];

        Assert.All(errors, error => Assert.Equal("Copies must be a number.", error));
    }

    [Theory]
    [InlineData("0.000000000000000000000000000001")]
    [InlineData("0.99999999999999999999999999999")]
    public void Change_ShouldShowAnError_WhenAWholeNumberFieldGetsAFractionTooLongForADecimal(string text)
    {
        Assert.Equal("Copies must be a number.", ErrorAfter<int>(text));
    }

    [Fact]
    public void Change_ShouldShowAnError_WhenAFloatIsTooLargeForItsType()
    {
        var cut = Render<TbNumberField<float>>(parameters => parameters.Add(field => field.Label, "Ratio"));

        Commit(cut, "1e39");

        Assert.Equal("Ratio must be a number.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldHideTheStepButtons_WhenHideStepButtonsIsSet()
    {
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.HideStepButtons, true));

        Assert.Empty(cut.FindAll("button"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenGivenANonNumberType()
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbNumberField<string>>());
    }

    [Fact]
    public void Render_ShouldThrow_WhenGivenAnEnumType()
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbNumberField<DayOfWeek>>());
    }

    [Fact]
    public void Render_ShouldBeASpinButtonShowingTheFormattedValue_WhenGivenAFormat()
    {
        var cut = RenderFormatted<decimal>("N2", "en-US", 1234.5m, parameters => parameters.Add(field => field.Min, 0m)
            .Add(field => field.Max, 5000m));

        var input = cut.Find("input");
        Assert.Equal(["text", "decimal", "spinbutton", "1,234.50", "1234.5", "0", "5000", "1,234.50"],
            new[] { "type", "inputmode", "role", "value", "aria-valuenow", "aria-valuemin", "aria-valuemax",
                "aria-valuetext" }.Select(input.GetAttribute));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(29)]
    public void Render_ShouldThrow_WhenDecimalsIsMoreThanADecimalCanHold(int decimals)
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbNumberField<decimal>>(parameters => parameters
            .Add(field => field.Decimals, decimals)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldMarkTheInputReadyOrStatic_WhenTheRendererIsOrIsntInteractive(bool interactive)
    {
        SetRendererInfo(new RendererInfo(interactive ? "Server" : "Static", interactive));

        var input = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Copies"))
            .Find("input");

        Assert.Equal([interactive, !interactive],
            [input.HasAttribute("data-ready"), input.HasAttribute("data-static")]);
    }

    [Fact]
    public void Render_ShouldStayTheBrowsersNumberBox_WhenAFormattedFieldRendersWithoutACircuit()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderFormatted<decimal>("C2", "en-US", 1234.5m);

        var input = cut.Find("input");
        Assert.Equal(["number", "1234.5"], [input.GetAttribute("type"), input.GetAttribute("value")]);
    }

    [Theory]
    [InlineData("N2", "en-US", "2,500.75", 2500.75)]
    [InlineData("C2", "en-US", "$1,200.00", 1200)]
    [InlineData("C2", "en-US", "($5.00)", -5)]
    [InlineData("P0", "en-US", "15%", 0.15)]
    [InlineData("P0", "en-US", "15", 0.15)]
    [InlineData("E2", "en-US", "1.25E+003", 1250)]
    [InlineData("N1", "de-DE", "1.234,5", 1234.5)]
    [InlineData("N2", "en-US", "٢٬٥٠٠٫٧٥", 2500.75)]
    [InlineData("N1", "fa-IR", "۱٬۲۳۴٫۵", 1234.5)]
    [InlineData("N1", "fa-IR", "1234.5", 1234.5)]
    [InlineData("N0", "he-IL", "-5", -5)]
    [InlineData("N0", "ar-EG", "-٥", -5)]
    [InlineData("P0", "ar-EG", "١٥٪", 0.15)]
    [InlineData("P0", "ar-EG", "15%", 0.15)]
    [InlineData("P0", "en-US", "١٥٪", 0.15)]
    [InlineData("N0", "ar-EG", "+5", 5)]
    [InlineData("E2", "he-IL", "1.25E\u200E+003", 1250)]
    public void Change_ShouldReadTheTextInTheFieldsCulture_WhenGivenAFormat(string format, string culture, string text,
        double expected)
    {
        decimal? value = null;
        var cut = RenderFormatted<decimal?>(format, culture, null, parameters => parameters
            .Add(field => field.ValueChanged, (decimal? number) => value = number));

        cut.Find("input").Change(text);

        Assert.Equal(NumberTypes.ToDecimal(expected), value);
    }

    [Fact]
    public void Change_ShouldExplainAndKeepTheText_WhenAWholeNumberFieldGetsAFraction()
    {
        var cut = RenderFormatted<int>("N0", "en-US", 3);

        cut.Find("input").Change("1.5");

        Assert.Equal("1.5", cut.Find("input").GetAttribute("value"));
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));
    }

    [Theory]
    [InlineData("N0", "en-US", "1e-30")]
    [InlineData("N0", "en-US", "-5e-400")]
    [InlineData("C0", "en-SZ", "E1e-30")]
    [InlineData("C0", "en-SZ", "1E-30")]
    [InlineData("C0", "en-SZ", "E1E-30")]
    [InlineData("N0", "en-US", "1.e-30")]
    [InlineData("N0", "de-DE", "1,e-30")]
    [InlineData("N0", "sv-SE", "1 e-30")]
    public void Change_ShouldExplainAndKeepTheText_WhenAFormattedWholeNumberFieldGetsATinyExponent(string format,
        string culture, string text)
    {
        var value = 3;
        var cut = RenderFormatted<int>(format, culture, value, parameters => parameters
            .Add(field => field.ValueChanged, (int number) => value = number));

        cut.Find("input").Change(text);

        Assert.Equal((3, text, "true"), (value, cut.Find("input").GetAttribute("value"),
            cut.Find("input").GetAttribute("aria-invalid")));
    }

    [Theory]
    [InlineData("/", ",", ".", ",", "1/e-30")]
    [InlineData(".", "_", ".", ",", "1_e-30")]
    [InlineData(".", ",", "/", ",", "1/e-30")]
    [InlineData(".", ",", ".", "_", "1_e-30")]
    public void Change_ShouldExplainAndKeepTheText_WhenATinyExponentFollowsTheCulturesOwnSeparator(string point,
        string group, string currencyPoint, string currencyGroup, string text)
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        (culture.NumberFormat.NumberDecimalSeparator, culture.NumberFormat.NumberGroupSeparator) = (point, group);
        (culture.NumberFormat.CurrencyDecimalSeparator, culture.NumberFormat.CurrencyGroupSeparator) =
            (currencyPoint, currencyGroup);
        var value = 3;
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Format, "N0")
            .Add(field => field.Culture, culture).Add(field => field.Value, value)
            .Add(field => field.ValueChanged, (int number) => value = number));

        cut.Find("input").Change(text);

        Assert.Equal((3, text, "true"), (value, cut.Find("input").GetAttribute("value"),
            cut.Find("input").GetAttribute("aria-invalid")));
    }

    [Theory]
    [InlineData("N0", "en-US", "0e5")]
    [InlineData("C0", "sq-AL", "0 Lekë")]
    [InlineData("C0", "en-SZ", "E0")]
    [InlineData("C0", "en-SL", "Le 0e5")]
    [InlineData("C0", "en-US", "($0e5)")]
    public void Change_ShouldReadAZero_WhenAFormattedWholeNumberFieldGetsOneWithAnEInIt(string format, string culture,
        string text)
    {
        var value = 3;
        var cut = RenderFormatted<int>(format, culture, value, parameters => parameters
            .Add(field => field.ValueChanged, (int number) => value = number));

        cut.Find("input").Change(text);

        Assert.Equal(0, value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("N3")]
    public void Change_ShouldRoundToTheDecimalPlaces_WhenDecimalsIsSet(string? format)
    {
        decimal value = 0;
        var cut = Render<TbNumberField<decimal>>(parameters => parameters.Add(field => field.Format, format)
            .Add(field => field.Culture, CultureInfo.InvariantCulture).Add(field => field.Decimals, 2)
            .Add(field => field.ValueChanged, (decimal number) => value = number));

        if (format is null)
        {
            Commit(cut, "3.14159");
        }
        else
        {
            cut.Find("input").Change("3.145");
        }

        Assert.Equal(format is null ? 3.14m : 3.15m, value);
    }

    [Theory]
    [InlineData("25", 10)]
    [InlineData("-3", 1)]
    public void Change_ShouldMoveAValueOutsideTheRangeToTheNearerLimit_WhenClampToRangeIsSet(string text, int expected)
    {
        var value = 5;
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Value, value)
            .Add(field => field.Min, 1m).Add(field => field.Max, 10m).Add(field => field.ClampToRange, true)
            .Add(field => field.ValueChanged, (int number) => value = number));

        Commit(cut, text);

        Assert.Equal(expected, value);
        Assert.Null(cut.Find("input").GetAttribute("aria-invalid"));
    }

    [Theory]
    [InlineData(null, "99999999999", int.MaxValue)]
    [InlineData(null, "-99999999999", int.MinValue)]
    [InlineData(null, "1e400", int.MaxValue)]
    [InlineData("N0", "99,999,999,999", int.MaxValue)]
    [InlineData("P0", "-1e20", int.MinValue)]
    public void Change_ShouldMoveANumberBeyondTheTypeToItsLimit_WhenClampToRangeIsSet(string? format, string text,
        int expected)
    {
        var value = 5;
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Value, value)
            .Add(field => field.Format, format).Add(field => field.Culture, new CultureInfo("en-US"))
            .Add(field => field.ClampToRange, true).Add(field => field.ValueChanged, (int number) => value = number));

        if (format is null)
        {
            Commit(cut, text);
        }
        else
        {
            cut.Find("input").Change(text);
        }

        Assert.Equal(expected, value);
        Assert.Null(cut.Find("input").GetAttribute("aria-invalid"));
    }

    [Theory]
    [InlineData(true, "3.5")]
    [InlineData(true, "NaN")]
    [InlineData(false, "99999999999")]
    public void Change_ShouldSayItNeedsANumber_WhenTheTextIsAFractionOrBeyondTheTypeWithoutClampToRange(bool clamp,
        string text)
    {
        var changed = false;
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Copies")
            .Add(field => field.ClampToRange, clamp).Add(field => field.ValueChanged, (int _) => changed = true));

        Commit(cut, text);

        Assert.False(changed);
        Assert.Equal("Copies must be a number.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Commits_ShouldCountLeavingTheFieldButNotTyping_WhenUpdateOnInputIsSet()
    {
        var cut = Render<TbNumberField<double?>>(parameters => parameters.Add(field => field.UpdateOnInput, true)
            .Add(field => field.ValueChanged, (double? _) => { }));
        var input = cut.Find("input");

        input.TriggerEvent("ontbnumberinput", new NumberChangeEventArgs { Value = "7" });
        Assert.Equal("0", cut.Find(".tb-field").GetAttribute("data-commits"));
        input.TriggerEvent("ontbnumberchange", new NumberChangeEventArgs { Value = "7" });

        Assert.Equal("1", cut.Find(".tb-field").GetAttribute("data-commits"));
    }

    [Fact]
    public async Task Commits_ShouldWaitForTheTypedChange_WhenTheAppStoresTheValueLate()
    {
        var stored = new TaskCompletionSource();
        var cut = Render<TbNumberField<double?>>(parameters => parameters.Add(field => field.UpdateOnInput, true)
            .Add(field => field.ValueChanged, (double? _) => stored.Task));
        var input = cut.Find("input");
        var typing = input.TriggerEventAsync("ontbnumberinput", new NumberChangeEventArgs { Value = "7" });

        var leaving = input.TriggerEventAsync("ontbnumberchange", new NumberChangeEventArgs { Value = "7" });
        Assert.Equal("0", cut.Find(".tb-field").GetAttribute("data-commits"));
        stored.SetResult();
        await Task.WhenAll(typing, leaving);

        Assert.Equal("1", cut.Find(".tb-field").GetAttribute("data-commits"));
    }

    [Fact]
    public void Input_ShouldUpdateTheValueAndKeepTheTextAsTyped_WhenUpdateOnInputIsSetOnAPlainField()
    {
        double? value = null;
        var cut = Render<TbNumberField<double?>>(parameters => parameters.Add(field => field.UpdateOnInput, true)
            .Add(field => field.ValueChanged, (double? number) => value = number));
        var input = cut.Find("input");

        input.TriggerEvent("ontbnumberinput", new NumberChangeEventArgs { Value = "1.50" });
        Assert.Equal(1.5, value);
        Assert.Equal("1.50", cut.Find("input").GetAttribute("value"));

        input.TriggerEvent("ontbnumberinput", new NumberChangeEventArgs { Value = "", BadInput = true });
        Assert.Equal(1.5, value);
        Assert.Equal("", cut.Find("input").GetAttribute("value"));
        Assert.Null(cut.Find("input").GetAttribute("aria-invalid"));
    }

    [Fact]
    public void Input_ShouldUpdateTheValueAndFormatItOnlyOnChange_WhenUpdateOnInputIsSetOnAFormattedField()
    {
        var value = 0m;
        var cut = RenderFormatted("C2", "en-US", value, parameters => parameters.Add(field => field.UpdateOnInput, true)
            .Add(field => field.ValueChanged, (decimal number) => value = number));

        cut.Find("input").Input("12");
        Assert.Equal(12m, value);
        Assert.Equal("12", cut.Find("input").GetAttribute("value"));
        cut.Find("input").Input("12x");
        Assert.Equal(12m, value);
        Assert.Equal("12x", cut.Find("input").GetAttribute("value"));
        Assert.Null(cut.Find("input").GetAttribute("aria-invalid"));

        cut.Find("input").Change("12");
        Assert.Equal("$12.00", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Clamp_ShouldMoveANumberPastTheTypesEndToIt_WhenTheTypeIsLongOrDouble()
    {
        var whole = 0L;
        var wide = 0d;
        var capped = 0d;
        var longField = Render<TbNumberField<long>>(parameters => parameters.Add(field => field.ClampToRange, true)
            .Add(field => field.ValueChanged, (long number) => whole = number));
        var doubleField = Render<TbNumberField<double>>(parameters => parameters.Add(field => field.ClampToRange, true)
            .Add(field => field.ValueChanged, (double number) => wide = number));
        var cappedField = Render<TbNumberField<double>>(parameters => parameters.Add(field => field.ClampToRange, true)
            .Add(field => field.Max, 100m).Add(field => field.ValueChanged, (double number) => capped = number));

        Commit(longField, "9223372036854775808");
        Commit(doubleField, "1e400");
        Commit(cappedField, "1e300");

        Assert.Equal((long.MaxValue, double.MaxValue, 100d), (whole, wide, capped));
    }

    [Theory]
    [InlineData("N0", "1e30", 1e30)]
    [InlineData("P0", "1e32", 1e30)]
    public void Clamp_ShouldKeepANumberAFormattedDoubleHolds_WhenItIsPastDecimalsRange(string format, string text,
        double expected)
    {
        var value = 0d;
        var cut = RenderFormatted(format, "en-US", value, parameters => parameters
            .Add(field => field.ClampToRange, true)
            .Add(field => field.ValueChanged, (double number) => value = number));

        cut.Find("input").Change(text);

        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData(null, "15", "150")]
    [InlineData("C2", "abc", "ab")]
    public void Input_ShouldKeepTheTypedTextAndTheError_WhenTypingFollowsACommitThatShowedOne(string? format,
        string committed, string typed)
    {
        var cut = Render<TbNumberField<decimal>>(parameters => parameters.Add(field => field.Label, "Budget")
            .Add(field => field.UpdateOnInput, true).Add(field => field.Max, 10m).Add(field => field.Format, format)
            .Add(field => field.Culture, new CultureInfo("en-US")));

        if (format is null)
        {
            Commit(cut, committed);
            cut.Find("input").TriggerEvent("ontbnumberinput", new NumberChangeEventArgs { Value = typed });
        }
        else
        {
            cut.Find("input").Change(committed);
            cut.Find("input").Input(typed);
        }

        Assert.Equal(typed, cut.Find("input").GetAttribute("value"));
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));
    }

    [Fact]
    public void Input_ShouldShowTheFormattedValue_WhenTheArrowsStepAwayAndBack()
    {
        var cut = RenderFormatted("C2", "en-US", 0m, parameters => parameters.Add(field => field.UpdateOnInput, true));

        cut.Find("input").Input("12");
        cut.Find("input").KeyDown("ArrowUp");
        cut.Find("input").KeyDown("ArrowDown");

        Assert.Equal("$12.00", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public async Task Input_ShouldShowTheFormattedValue_WhenTheParentChangesWhatWasTypedAfterAnAwait()
    {
        var cut = Render<CappingHost>();

        cut.Find("input").Input("12");
        await cut.InvokeAsync(() => cut.Instance.Checked.SetResult());

        Assert.Equal("$10.00", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Input_ShouldShowTheValue_WhenTheParentSetsAnotherAfterTyping()
    {
        var cut = RenderFormatted("C2", "en-US", 0m, parameters => parameters.Add(field => field.UpdateOnInput, true));

        cut.Find("input").Input("12");
        cut.Render(parameters => parameters.Add(field => field.Value, 30m));

        Assert.Equal("$30.00", cut.Find("input").GetAttribute("value"));
    }

    [Theory]
    [InlineData("ArrowUp", false, 6)]
    [InlineData("ArrowDown", false, 4)]
    [InlineData("ArrowUp", true, 5)]
    public void KeyDown_ShouldStepAFormattedField_WhenAnArrowIsPressedAndItIsntReadOnly(string key, bool readOnly,
        int expected)
    {
        var value = 5;
        var cut = RenderFormatted<int>("N0", "en-US", value, parameters => parameters
            .Add(field => field.ReadOnly, readOnly).Add(field => field.ValueChanged, (int number) => value = number));

        cut.Find("input").KeyDown(key);

        Assert.Equal(expected, value);
    }

    [Fact]
    public void KeyDown_ShouldLeaveTheNumber_WhenAnImeIsComposing()
    {
        var value = 5;
        var cut = RenderFormatted<int>("N0", "en-US", value, parameters => parameters
            .Add(field => field.ValueChanged, (int number) => value = number));

        cut.Find("input").KeyDown(new KeyboardEventArgs { Key = "ArrowUp", IsComposing = true });

        Assert.Equal(5, value);
    }

    private IRenderedComponent<TbNumberField<TValue>> RenderFormatted<TValue>(string format, string culture,
        TValue value, Action<ComponentParameterCollectionBuilder<TbNumberField<TValue>>>? configure = null) =>
        Render<TbNumberField<TValue>>(parameters =>
        {
            parameters.Add(field => field.Format, format).Add(field => field.Culture, new CultureInfo(culture))
                .Add(field => field.Value, value);
            configure?.Invoke(parameters);
        });

    // Caps what is typed at 10 once the test lets its await pass, as a handler that checks with a service would.
    private sealed class CappingHost : ComponentBase
    {
        private decimal _budget;

        public TaskCompletionSource Checked { get; } = new();

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbNumberField<decimal>>(0);
            builder.AddAttribute(1, nameof(TbNumberField<decimal>.Format), "C2");
            builder.AddAttribute(2, nameof(TbNumberField<decimal>.Culture), new CultureInfo("en-US"));
            builder.AddAttribute(3, nameof(TbNumberField<decimal>.UpdateOnInput), true);
            builder.AddAttribute(4, nameof(TbNumberField<decimal>.Value), _budget);
            builder.AddAttribute(5, nameof(TbNumberField<decimal>.ValueChanged),
                EventCallback.Factory.Create<decimal>(this, async budget =>
                {
                    await Checked.Task;
                    _budget = Math.Min(budget, 10);
                }));
            builder.CloseComponent();
        }
    }

    private TValue Committed<TValue>(string text) where TValue : struct
    {
        var value = default(TValue);
        var cut = Render<TbNumberField<TValue>>(parameters => parameters
            .Add(field => field.ValueChanged, (TValue number) => value = number));
        Commit(cut, text);
        Assert.Empty(cut.FindAll("[data-part=error]"));
        return value;
    }

    private string ErrorAfter<TValue>(string text) where TValue : struct
    {
        var cut = Render<TbNumberField<TValue>>(parameters => parameters.Add(field => field.Label, "Copies"));
        Commit(cut, text);
        return cut.Find("[data-part=error]").TextContent.Trim();
    }

    private static void Commit<TValue>(IRenderedComponent<TbNumberField<TValue>> cut, string text) =>
        cut.Find("input").TriggerEvent("ontbnumberchange", new NumberChangeEventArgs { Value = text });

    [Fact]
    public async Task Step_ShouldShowEachHeldStepAndChangeTheValueOnce_WhenAStepButtonIsHeldAndLetGo()
    {
        var changes = new List<int>();
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Seats")
            .Add(field => field.Value, 5).Add(field => field.Max, 7)
            .Add(field => field.ValueChanged, (int value) => changes.Add(value)));
        var input = cut.Find("[data-part=input]");

        for (var held = 0; held < 3; held++)
        {
            await input.TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs { Direction = 1, Held = true });
        }

        Assert.Equal("7", cut.Find("[data-part=input]").GetAttribute("value"));
        Assert.Empty(changes);
        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs());
        Assert.Equal([7], changes);
    }

    [Fact]
    public async Task Step_ShouldCommitWhatItShowed_WhenAHeldStepStopsAtALimitOffTheStep()
    {
        // An sbyte stops at -128, which isn't a whole number of steps of 3 from zero.
        var changes = new List<sbyte>();
        var cut = Render<TbNumberField<sbyte>>(parameters => parameters.Add(field => field.Label, "Offset")
            .Add(field => field.Value, (sbyte)0).Add(field => field.Step, 3m)
            .Add(field => field.ValueChanged, (sbyte value) => changes.Add(value)));

        for (var held = 0; held < 50; held++)
        {
            await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep",
                new NumberStepEventArgs { Direction = -1, Held = true });
        }

        var shown = cut.Find("[data-part=input]").GetAttribute("value");
        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs());

        Assert.Equal("-128", shown);
        Assert.Equal([(sbyte)-128], changes);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Step_ShouldLeaveTheValue_WhenTheFieldTurnsOffOrReadOnlyWhileAStepButtonIsHeld(bool disabled,
        bool readOnly)
    {
        var changes = new List<int>();
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Seats")
            .Add(field => field.Value, 5).Add(field => field.ValueChanged, (int value) => changes.Add(value)));
        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep",
            new NumberStepEventArgs { Direction = 1, Held = true });

        cut.Render(parameters => parameters.Add(field => field.Disabled, disabled)
            .Add(field => field.ReadOnly, readOnly));

        Assert.Equal("5", cut.Find("[data-part=input]").GetAttribute("value"));
        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs());
        Assert.Empty(changes);
    }

    [Fact]
    public async Task Step_ShouldGoOnFromTheAppsValue_WhenTheAppSetsOneWhileAStepButtonIsHeld()
    {
        var changes = new List<int>();
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Seats")
            .Add(field => field.Value, 5).Add(field => field.ValueChanged, (int value) => changes.Add(value)));
        var held = new NumberStepEventArgs { Direction = 1, Held = true };
        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep", held);

        cut.Render(parameters => parameters.Add(field => field.Value, 20));

        Assert.Equal("20", cut.Find("[data-part=input]").GetAttribute("value"));
        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep", held);
        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs());
        Assert.Equal([21], changes);
    }

    [Fact]
    public async Task Step_ShouldKeepWhatAHeldButtonShows_WhenTheAppRendersTheSameValueAgain()
    {
        var changes = new List<int>();
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Seats")
            .Add(field => field.Value, 5).Add(field => field.ValueChanged, (int value) => changes.Add(value)));
        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep",
            new NumberStepEventArgs { Direction = 1, Held = true });

        cut.Render(parameters => parameters.Add(field => field.Value, 5));

        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs());
        Assert.Equal([6], changes);
    }

    [Theory]
    [InlineData(null, 1, 15)]
    [InlineData(null, -1, -5)]
    [InlineData(4, 1, 9)]
    public async Task Step_ShouldTakeALargeStep_WhenPageUpOrPageDownAsksForOne(int? largeStep, int direction,
        int expected)
    {
        int? changed = null;
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Seats")
            .Add(field => field.Value, 5).Add(field => field.LargeStep, largeStep)
            .Add(field => field.ValueChanged, (int value) => changed = value));

        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep",
            new NumberStepEventArgs { Direction = direction, Large = true });

        Assert.Equal(expected, changed);
    }

    [Fact]
    public async Task Step_ShouldLeaveTheValue_WhenTheFieldIsReadOnly()
    {
        var changes = 0;
        var cut = Render<TbNumberField<int>>(parameters => parameters.Add(field => field.Label, "Seats")
            .Add(field => field.Value, 5).Add(field => field.ReadOnly, true)
            .Add(field => field.ValueChanged, (int _) => changes++));
        var input = cut.Find("[data-part=input]");

        await input.TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs { Direction = 1, Large = true });
        await input.TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs { Direction = 1, Held = true });
        await cut.Find("[data-part=input]").TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs());

        Assert.Equal(0, changes);
        Assert.Equal("5", cut.Find("[data-part=input]").GetAttribute("value"));
    }
}
