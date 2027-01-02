using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests.Field;

public class AutofillTests : BunitContext
{
    public AutofillTests() => this.AddTrailblazor();

    public static TheoryData<Type, string> FieldsWithOneBox => new()
    {
        { typeof(TbAutocomplete<string>), "off" }, { typeof(TbCascader<string>), "off" },
        { typeof(TbCodeField), "one-time-code" }, { typeof(TbColorPicker), "off" },
        { typeof(TbDatePicker<DateOnly>), "off" }, { typeof(TbDurationField<TimeSpan?>), "off" },
        { typeof(TbMentionInput), "off" }, { typeof(TbNumberField<decimal>), "off" },
        { typeof(TbSignaturePad), "name" }, { typeof(TbTimePicker<TimeOnly>), "off" },
    };

    [Theory, MemberData(nameof(FieldsWithOneBox))]
    public void Field_ShouldGiveItsInputTheAppsAutocomplete_WhenTheAppSetsOne(Type field, string byDefault)
    {
        Assert.Equal([byDefault], AutocompletesOf(field, []));
        Assert.Equal(["bday"], AutocompletesOf(field, new() { ["autocomplete"] = "bday" }));
        Assert.Equal(["bday"], AutocompletesOf(field, InputAttributes));
    }

    [Theory]
    [InlineData(typeof(TbDateRangePicker<DateOnly>), new[] { "bday", "bday" })]
    [InlineData(typeof(TbDateTimePicker<DateTime>), new[] { "bday", "off" })]
    public void TwoBoxes_ShouldTakeTheAppsAutocomplete_WhenItIsInTheInputAttributes(Type field, string[] expected)
    {
        Assert.Equal(["off", "off"], AutocompletesOf(field, []));
        Assert.Equal(expected, AutocompletesOf(field, InputAttributes));
    }

    private static Dictionary<string, object> InputAttributes =>
        new() { ["InputAttributes"] = new Dictionary<string, object> { ["autocomplete"] = "bday" } };

    private IEnumerable<string?> AutocompletesOf(Type field, Dictionary<string, object> parameters)
    {
        parameters["AriaLabel"] = "Field";
        if (field == typeof(TbNumberField<decimal>))
        {
            parameters["Format"] = "N2";
        }
        else if (field == typeof(TbSignaturePad))
        {
            // The name's box shows once the signer chooses to type.
            parameters["Value"] = new Signature([], "Robin");
        }

        return Render<DynamicComponent>(dynamic => dynamic.Add(each => each.Type, field)
            .Add(each => each.Parameters, parameters)).FindAll("input[autocomplete], textarea[autocomplete]")
            .Select(input => input.GetAttribute("autocomplete"));
    }
}
