using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Testing;
using Trailblazor.Tests.Contract;

namespace Trailblazor.Tests;

// Every field's driver reads the field's messages and whether it's marked invalid, the same way.
public class FieldDriverTests : BunitContext
{
    public FieldDriverTests() => this.AddTrailblazor();

    public static TheoryData<Type> FieldsWithDrivers => new(ComponentContractTests.Fields.Select(row => row.Data)
        .Where(type => DriverParityTests.Helpers.ContainsKey(type.Name.Split('`')[0])));

    [Theory, MemberData(nameof(FieldsWithDrivers))]
    public void Driver_ShouldReadTheMessageAndInvalidMark_WhenTheFieldShowsTheParentsError(Type field)
    {
        var driver = Drive(field, error: "That name is taken.");

        Assert.Equal(("That name is taken.", true), (driver.Error, driver.IsInvalid));
        Assert.Equal(["That name is taken."], driver.Errors);
    }

    [Theory, MemberData(nameof(FieldsWithDrivers))]
    public void Element_ShouldHoldTheLabelAndTheMessage_WhenTheFieldShowsTheParentsError(Type field)
    {
        var element = Drive(field, error: "That name is taken.").Element;

        Assert.Equal(["Trail", "That name is taken."], [element.QuerySelector("[data-part=label]")?.TextContent.Trim(),
            element.QuerySelector("[data-part=message]")?.TextContent.Trim()]);
    }

    [Theory, MemberData(nameof(FieldsWithDrivers))]
    public void Driver_ShouldReadNoMessage_WhenTheFieldIsValid(Type field)
    {
        var driver = Drive(field, error: null);

        Assert.Equal((null, false), (driver.Error, driver.IsInvalid));
        Assert.Empty(driver.Errors);
    }

    [Theory, MemberData(nameof(FieldsWithDrivers))]
    public void Driver_ShouldReadTheInvalidMarkWithoutAMessage_WhenTheParentSetsInvalid(Type field)
    {
        var driver = Drive(field, error: null, invalid: true);

        Assert.Equal((null, true), (driver.Error, driver.IsInvalid));
    }

    [Theory, MemberData(nameof(FieldsWithDrivers))]
    public async Task LeaveAsync_ShouldRaiseOnBlur_WhenTheFieldListensForIt(Type field)
    {
        var left = 0;
        var driver = Drive(field, error: null, onBlur: () => left++);

        await driver.LeaveAsync();

        Assert.Equal(1, left);
    }

    [Theory, MemberData(nameof(FieldsWithDrivers))]
    public async Task LeaveAsync_ShouldNotThrow_WhenTheFieldDoesntListenForIt(Type field)
    {
        var driver = Drive(field, error: null);

        var failure = await Record.ExceptionAsync(driver.LeaveAsync);

        Assert.Null(failure);
    }

    [Theory, MemberData(nameof(FieldsWithDrivers))]
    public void Driver_ShouldReadNoState_WhenTheFieldIsPlain(Type field)
    {
        var driver = Drive(field, error: null);

        Assert.Equal((false, false, false), (driver.IsDisabled, driver.IsReadOnly, driver.IsRequired));
    }

    [Theory, MemberData(nameof(FieldsWithDrivers))]
    public void Driver_ShouldReadEachState_WhenTheFieldIsDisabledReadOnlyOrRequired(Type field)
    {
        var disabled = Drive(field, error: null, state: nameof(TbTextField<string>.Disabled));
        var readOnly = Drive(field, error: null, state: nameof(TbTextField<string>.ReadOnly));
        var required = Drive(field, error: null, state: nameof(TbTextField<string>.Required));

        Assert.Equal((true, false, false), (disabled.IsDisabled, disabled.IsReadOnly, disabled.IsRequired));
        Assert.Equal((false, true, false), (readOnly.IsDisabled, readOnly.IsReadOnly, readOnly.IsRequired));
        Assert.Equal((false, false, true), (required.IsDisabled, required.IsReadOnly, required.IsRequired));
    }

    [Fact]
    public void Value_ShouldReadTheNumberWhateverItsCulture_WhenTheFieldIsGroupedOrEmpty()
    {
        var grouped = Render<TbNumberField<decimal?>>(parameters => parameters.Add(field => field.Label, "Fee")
            .Add(field => field.Value, 1234.5m).Add(field => field.Format, "N2")
            .Add(field => field.Culture, CultureInfo.GetCultureInfo("de-DE")));
        var plain = Render<TbNumberField<int?>>(parameters => parameters.Add(field => field.Label, "Nights")
            .Add(field => field.Value, 3));
        var empty = Render<TbNumberField<int?>>(parameters => parameters.Add(field => field.Label, "Hikers"));

        Assert.Equal("1.234,50", grouped.Tb().NumberField("Fee").Text);
        Assert.Equal((1234.5m, 3m, null), (grouped.Tb().NumberField("Fee").Value,
            plain.Tb().NumberField("Nights").Value, empty.Tb().NumberField("Hikers").Value));
    }

    [Fact]
    public void Value_ShouldBeNull_WhenAFormattedFieldShowsTextThatIsntANumber()
    {
        var cut = Render<TbNumberField<decimal?>>(parameters => parameters.Add(field => field.Label, "Fee")
            .Add(field => field.Value, 1234.5m).Add(field => field.Format, "N2"));

        cut.Find("input").Change("abc");

        var fee = cut.Tb().NumberField("Fee");
        Assert.Equal(("abc", (decimal?)null), (fee.Text, fee.Value));
    }

    [Fact]
    public void Driver_ShouldReadTheFormsAndModelsStates_WhenTheyMarkTheField()
    {
        var permit = new Permit();
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Disabled, true)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Holder");
                builder.AddAttribute(2, nameof(TbTextField<string>.Value), permit.Holder);
                builder.AddAttribute(3, nameof(TbTextField<string>.ValueExpression),
                    (Expression<Func<string?>>)(() => permit.Holder));
                builder.CloseComponent();
            })));

        var holder = cut.Tb().TextField("Holder");

        Assert.Equal((true, false, true), (holder.IsDisabled, holder.IsReadOnly, holder.IsRequired));
    }

    [Fact]
    public async Task EnterAsync_ShouldLeaveTheFieldOnceTheTextIsCommitted_WhenTypingIntoATextOrNumberField()
    {
        var heard = new List<string>();
        string? trail = null;
        var text = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.ValueChanged, (string value) => trail = value)
            .Add(field => field.OnBlur, () => heard.Add($"trail {trail}")));
        var number = Render<TbNumberField<int?>>(parameters => parameters.Add(field => field.Label, "Nights")
            .Add(field => field.OnBlur, () => heard.Add("nights")));

        await text.Tb().TextField("Trail").EnterAsync("Pine Hollow");
        await number.Tb().NumberField("Nights").EnterAsync("3");

        Assert.Equal(["trail Pine Hollow", "nights"], heard);
    }

    [Fact]
    public void Invalid_ShouldBeTrue_WhenOnlyADateRangesEndIsMarkedInvalid()
    {
        var cut = Render<TbDateRangePicker<DateOnly>>(parameters => parameters.Add(field => field.Label, "Trip")
            .Add(field => field.Culture, CultureInfo.GetCultureInfo("en-US")));
        cut.Find("[data-part=start-input]").Change("6/10/2026");
        cut.Find("[data-part=end-input]").Change("6/1/2026");

        var driver = cut.Tb().DateRangePicker("Trip");

        // Only the end box is marked, which the first box the error describes doesn't show.
        Assert.Null(cut.Find("[data-part=start-input]").GetAttribute("aria-invalid"));
        Assert.Equal(("The end date is before the start date.", true), (driver.Error, driver.IsInvalid));
    }

    [Fact]
    public void Errors_ShouldListEachMessageInOrder_WhenTheFieldShowsSeveral()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Value, "x").Add(field => field.Error, "That name is taken.")
            .Add(field => field.Validation, _ => ["Use at least 3 letters."]));
        cut.Find("input").Change("y");

        Assert.Equal(["That name is taken.", "Use at least 3 letters."], cut.Tb().TextField("Trail").Errors);
    }

    private TbFieldDriver Drive(Type field, string? error, bool invalid = false, Action? onBlur = null,
        string? state = null)
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent(0, field);
            builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Trail");
            builder.AddAttribute(2, nameof(TbTextField<string>.Error), error);
            builder.AddAttribute(3, nameof(TbTextField<string>.Invalid), invalid);
            if (onBlur is not null)
            {
                builder.AddAttribute(4, nameof(TbTextField<string>.OnBlur),
                    EventCallback.Factory.Create<FocusEventArgs>(this, onBlur));
            }

            if (state is not null)
            {
                builder.AddAttribute(5, state, true);
            }

            var sequence = 6;
            foreach (var (name, value) in ComponentContractTests.RequiredParameters(field))
            {
                builder.AddAttribute(sequence++, name, value);
            }

            builder.CloseComponent();
        });
        var helper = DriverParityTests.Helpers[field.Name.Split('`')[0]];
        return (TbFieldDriver)typeof(TrailblazorMarkup).GetMethod(helper, [typeof(string)])!
            .Invoke(cut.Tb(), ["Trail"])!;
    }

    private sealed class Permit
    {
        [Required]
        public string? Holder { get; set; }
    }
}
