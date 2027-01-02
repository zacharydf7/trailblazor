using System.Reflection;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests.Contract;

// What every component promises about its values. A value the parent sets is never echoed back through its Changed
// callback, so a parent that handles the callback doesn't see its own change as the user's; a component may still
// report a value it corrected or refused, such as the last page when it's set past it. A disabled or read-only field
// never changes its value, and a field goes back to its value when the app refuses a new one. All are checked for every
// public component.
public class ValueContractTests : BunitContext
{
    // Pairs that only report state, which the parent never sets.
    private static readonly HashSet<string> ReportOnly = ["TbForm.Errors", "TbForm.IsValid", "TbMediaQuery.Matches"];

    // Pairs of components that only render inside their parent, whose own tests set them there.
    private static readonly HashSet<string> InsideParent =
    [
        "TbTreeItem`1.Expanded", "TbNavGroup.Expanded", "TbSplitterPane.Size", "TbSplitterPane.Collapsed",
        "TbLineSeries`1.Hidden", "TbBarSeries`1.Hidden", "TbAreaSeries`1.Hidden", "TbScatterSeries`1.Hidden",
        "TbXAxis.View",
    ];

    // Files come only from the browser, so there is no sample to set.
    private static readonly HashSet<string> NoSample = ["TbFileUpload.Value"];

    // Fields that say the sample is wrong once it's edited, such as text that's no repeat rule.
    private static readonly HashSet<string> WrongSample =
        ["TbCodeField.Value", "TbColorPicker.Value", "TbRecurrenceEditor.Value"];

    // Fields whose controls come from their children, items or presets get one of each, so those controls are used too.
    internal static readonly Dictionary<Type, (string Name, object Value)> Content = new()
    {
        [typeof(TbSelect<string>)] = Child<TbOption<string>>(),
        [typeof(TbMultiSelect<string>)] = Child<TbOption<string>>(),
        [typeof(TbListBox<string>)] = Child<TbOption<string>>(),
        [typeof(TbMultiListBox<string>)] = Child<TbOption<string>>(),
        [typeof(TbRadioGroup<string>)] = Child<TbRadio<string>>(),
        [typeof(TbCheckboxGroup<string>)] = Child<TbCheckboxItem<string>>(),
        [typeof(TbAutocomplete<string>)] = (nameof(TbAutocomplete<string>.Items), new[] { "Pine" }),
        [typeof(TbDateRangePicker<DateOnly>)] = (nameof(TbDateRangePicker<DateOnly>.Presets),
            new[] { new DateRangePreset<DateOnly>("June", new(new(2026, 6, 1), new(2026, 6, 30))) }),
    };

    public ValueContractTests() => this.AddTrailblazor();

    public static TheoryData<Type, string> Pairs => new(Candidates()
        .Where(pair => !Skipped(Name(pair.Component, pair.Parameter)))
        .Select(pair => (pair.Component, pair.Parameter)));

    [Theory, MemberData(nameof(Pairs))]
    public void Parameter_ShouldNotRaiseItsChangedCallback_WhenTheParentSetsIt(Type component, string parameter)
    {
        var property = component.GetProperty(parameter)!;
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        var (first, second) = ContractRules.Samples(type) ?? throw new NotSupportedException(
            $"Add a sample {type.Name} to the contract kit, or list the parameter with a reason.");

        Assert.Empty(ContractRules.CheckEcho(this, component, parameter, BaseParameters(component), first, second));
    }

    public static TheoryData<Type, string> FieldsTurnedOff => new(ComponentContractTests.Fields
        .SelectMany(row => new[] { (row.Data, "Disabled"), (row.Data, "ReadOnly") }));

    [Theory, MemberData(nameof(FieldsTurnedOff))]
    public async Task Field_ShouldNotChangeItsValue_WhenTurnedOffAndEveryControlIsUsed(Type field, string state)
    {
        var values = BaseParameters(field);
        if (Content.TryGetValue(field, out var content))
        {
            values[content.Name] = content.Value;
        }

        Assert.Empty(await ContractRules.CheckTurnedOffAsync(this, field, state, values));
    }

    public static TheoryData<Type> FieldsWithSamples =>
        new(ComponentContractTests.Fields.Select(row => row.Data).Where(type => !NoSample.Contains(Name(type, "Value"))));

    [Theory, MemberData(nameof(FieldsWithSamples))]
    public async Task Field_ShouldGoBackToItsValue_WhenTheAppRefusesANewOne(Type field)
    {
        var type = field.GetProperty("Value")!.PropertyType;
        await (Task)GetType().GetMethod(nameof(RefuseAsync), BindingFlags.Instance | BindingFlags.NonPublic)!
            .MakeGenericMethod(type).Invoke(this, [field])!;
    }

    private async Task RefuseAsync<TValue>(Type field)
    {
        var (first, second) = ContractRules.Samples(Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue))!.Value;
        TValue? asked = default;
        var cut = Render<ValuePage<TValue>>(parameters => parameters.Add(page => page.Initial, (TValue)first)
            .Add(page => page.OnChange, (kept, next) =>
            {
                asked = next;
                return kept;
            })
            .Add(page => page.Content, (page, builder) =>
            {
                builder.OpenComponent(0, field);
                builder.AddMultipleAttributes(1, BaseParameters(field)!);
                builder.AddAttribute(2, "Value", (object?)page.Kept);
                builder.AddAttribute(3, "ValueChanged", (object)page.Changed);
                builder.CloseComponent();
            }));
        // The commit count has gone up, and a tag drawn again has a new key.
        var shown = Regex.Replace(cut.Markup, "(data-commits|data-key)=\"[^\"]*\"", "$1:ignore");
        var component = cut.FindComponents<TbFieldBase<TValue>>().Single(found => found.Instance.GetType() == field);

        await cut.InvokeAsync(() => (Task)typeof(TbFieldBase<TValue>).GetMethod("SetValueAsync",
            BindingFlags.Instance | BindingFlags.NonPublic, [typeof(TValue), typeof(ValueEdit)])!
            .Invoke(component.Instance, [second, ValueEdit.Committed])!);

        Assert.Equal((TValue)second, asked);
        Assert.Equal((TValue)first, component.Instance.Value);
        if (!WrongSample.Contains(Name(field, "Value")))
        {
            cut.MarkupMatches(shown);
        }
    }

    [Fact]
    public void Pairs_ShouldEachBeCheckedOrListedWithAReason_WhenFound()
    {
        var found = Candidates().Select(pair => Name(pair.Component, pair.Parameter)).ToHashSet();

        Assert.Empty(ReportOnly.Concat(InsideParent).Concat(NoSample).Except(found));
    }

    private static bool Skipped(string name) =>
        ReportOnly.Contains(name) || InsideParent.Contains(name) || NoSample.Contains(name);

    private static IEnumerable<(Type Component, string Parameter)> Candidates() =>
        ComponentContractTests.Components.Select(row => row.Data).Concat(ComponentContractTests.NotRenderedAlone)
            .SelectMany(component => ContractRules.BoundParameters(component).Select(name => (component, name)));

    private static string Name(Type component, string parameter) =>
        $"{(component.IsGenericType ? component.GetGenericTypeDefinition().Name : component.Name)}.{parameter}";

    internal static Dictionary<string, object> BaseParameters(Type component)
    {
        var values = ComponentContractTests.RequiredParameters(component)
            .ToDictionary(pair => pair.Name, pair => pair.Value);
        if (ComponentContractTests.Setup.TryGetValue(component, out var setup))
        {
            values[setup.Name] = setup.Value;
        }

        return values;
    }

    private static (string Name, object Value) Child<TChild>() where TChild : IComponent =>
        ("ChildContent", (RenderFragment)(builder =>
        {
            builder.OpenComponent<TChild>(0);
            builder.AddAttribute(1, "Value", "Pine");
            builder.CloseComponent();
        }));
}
