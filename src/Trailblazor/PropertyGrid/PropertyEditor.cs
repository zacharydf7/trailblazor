using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using DrawingColor = System.Drawing.Color;

namespace Trailblazor;

// One property's editor, as TbPropertyGrid and TbModelFields draw it: a field that suits the property's type, labeled
// and described, which calls Change with the value the user sets.
internal sealed record PropertyEditor(Type Type, string Label, string? Description, bool ReadOnly, Func<object?> Get,
    Func<object?, Task> Change)
{
    private const DynamicallyAccessedMemberTypes Component = DynamicallyAccessedMemberTypes.All;

    internal const string ReportsForCascade = "Trailblazor.PropertyEditor.ReportsFor";

    // The model and property the field's validation messages belong to. A field whose value isn't the property's own
    // type, such as a date picker's nullable date for a DateOnly, can't bind its ValueExpression to the property, so
    // it gets the property through ReportsForCascade instead; Required still marks it and checks it's set.
    public object? Model { get; init; }

    public PropertyInfo? Property { get; init; }

    public bool Required { get; init; }

    public string? RequiredMessage { get; init; }

    public string? Placeholder { get; init; }

    public TextFieldType TextType { get; init; }

    public int Lines { get; init; } = 1;

    public decimal? Min { get; init; }

    public decimal? Max { get; init; }

    // A string property holding a color as hex, edited with a color picker.
    public bool IsColor { get; init; }

    // Each editor is named here, rather than made from the type at run time, so trimming keeps them.
    public void Add(RenderTreeBuilder builder, object receiver)
    {
        if (Type == typeof(string) && IsColor) Add<string>(builder, receiver, typeof(TbColorPicker));
        else if (Type == typeof(string)) AddText(builder, receiver);
        else if (Type == typeof(bool)) Add<bool>(builder, receiver, typeof(TbSwitch));
        else if (Type == typeof(int)) AddNumber<int>(builder, receiver);
        else if (Type == typeof(int?)) AddNumber<int?>(builder, receiver);
        else if (Type == typeof(long)) AddNumber<long>(builder, receiver);
        else if (Type == typeof(long?)) AddNumber<long?>(builder, receiver);
        else if (Type == typeof(double)) AddNumber<double>(builder, receiver);
        else if (Type == typeof(double?)) AddNumber<double?>(builder, receiver);
        else if (Type == typeof(decimal)) AddNumber<decimal>(builder, receiver);
        else if (Type == typeof(decimal?)) AddNumber<decimal?>(builder, receiver);
        // The pickers take a nullable value for a property of either kind.
        else if (Type == typeof(DateOnly) || Type == typeof(DateOnly?))
        {
            Add<DateOnly?>(builder, receiver, typeof(TbDatePicker<DateOnly>));
        }
        else if (Type == typeof(DateTime) || Type == typeof(DateTime?))
        {
            Add<DateTime?>(builder, receiver, typeof(TbDateTimePicker<DateTime>));
        }
        else if (Type == typeof(TimeOnly) || Type == typeof(TimeOnly?))
        {
            Add<TimeOnly?>(builder, receiver, typeof(TbTimePicker<TimeOnly>));
        }
        else if (Type == typeof(DrawingColor) || Type == typeof(DrawingColor?)) AddDrawingColor(builder, receiver);
        else if ((Nullable.GetUnderlyingType(Type) ?? Type) is { IsEnum: true } enumType)
        {
            if (enumType.IsDefined(typeof(FlagsAttribute), inherit: false)) AddFlags(builder, receiver);
            else AddEnum(builder, receiver);
        }
        else AddReadOnlyText(builder);
    }

    // An emptied editor leaves a property that can't hold null as it was.
    private Task ChangeAsync(object? value) =>
        value is null && Type.IsValueType && Nullable.GetUnderlyingType(Type) is null
            ? Task.CompletedTask : Change(value);

    private void Add<TValue>(RenderTreeBuilder builder, object receiver,
        [DynamicallyAccessedMembers(Component)] Type component, Action<RenderTreeBuilder>? extras = null) =>
        ReportingFor(builder, field => AddField<TValue>(field, receiver, component, extras));

    private void ReportingFor(RenderTreeBuilder builder, RenderFragment field)
    {
        if (Model is null || Property is null)
        {
            field(builder);
            return;
        }

        builder.OpenComponent<CascadingValue<FieldIdentifier?>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<FieldIdentifier?>.Name), ReportsForCascade);
        builder.AddComponentParameter(2, nameof(CascadingValue<FieldIdentifier?>.Value),
            (FieldIdentifier?)new FieldIdentifier(Model, Property.Name));
        builder.AddComponentParameter(3, nameof(CascadingValue<FieldIdentifier?>.IsFixed), true);
        builder.AddComponentParameter(4, nameof(CascadingValue<FieldIdentifier?>.ChildContent), field);
        builder.CloseComponent();
    }

    private void AddField<TValue>(RenderTreeBuilder builder, object receiver,
        [DynamicallyAccessedMembers(Component)] Type component, Action<RenderTreeBuilder>? extras)
    {
        builder.OpenComponent(0, component);
        builder.AddComponentParameter(1, nameof(TbFieldBase<TValue>.Label), Label);
        builder.AddComponentParameter(2, nameof(TbFieldBase<TValue>.HelperText), Description);
        builder.AddComponentParameter(3, nameof(TbFieldBase<TValue>.ReadOnly), ReadOnly);
        builder.AddComponentParameter(10, nameof(TbFieldBase<TValue>.Value), (TValue?)Get());
        builder.AddComponentParameter(11, nameof(TbFieldBase<TValue>.ValueChanged),
            EventCallback.Factory.Create<TValue>(receiver, value => ChangeAsync(value)));
        if (Model is not null && Property?.PropertyType == typeof(TValue))
        {
            builder.AddComponentParameter(12, nameof(TbFieldBase<TValue>.ValueExpression),
                Expression.Lambda<Func<TValue>>(Expression.Property(Expression.Constant(Model), Property)));
        }
        else if (Required)
        {
            builder.AddComponentParameter(13, nameof(TbFieldBase<TValue>.Required), true);
            builder.AddComponentParameter(14, nameof(TbFieldBase<TValue>.RequiredMessage), RequiredMessage);
        }

        extras?.Invoke(builder);
        builder.CloseComponent();
    }

    private void AddText(RenderTreeBuilder builder, object receiver) =>
        Add<string>(builder, receiver, typeof(TbTextField<string>), field =>
        {
            field.AddComponentParameter(20, nameof(TbTextField<string>.Placeholder), Placeholder);
            field.AddComponentParameter(21, nameof(TbTextField<string>.Type), TextType);
            field.AddComponentParameter(22, nameof(TbTextField<string>.Lines), Lines);
        });

    private void AddNumber<[DynamicallyAccessedMembers(Component)] TValue>(RenderTreeBuilder builder, object receiver) =>
        Add<TValue>(builder, receiver, typeof(TbNumberField<TValue>), field =>
        {
            field.AddComponentParameter(20, nameof(TbNumberField<TValue>.Min), Min);
            field.AddComponentParameter(21, nameof(TbNumberField<TValue>.Max), Max);
        });

    // A System.Drawing.Color is picked as hex, with its opacity; an empty Color shows as no color.
    private void AddDrawingColor(RenderTreeBuilder builder, object receiver) =>
        (this with { Get = () => HexOf(Get()), Change = hex => Change(DrawingColorOf((string?)hex)) })
            .Add<string>(builder, receiver, typeof(TbColorPicker),
                picker => picker.AddComponentParameter(20, nameof(TbColorPicker.Alpha), true));

    private static string? HexOf(object? value) => value is DrawingColor { IsEmpty: false } color
        ? new ColorValue(color.R, color.G, color.B, color.A).ToHex(alpha: true) : null;

    private static DrawingColor? DrawingColorOf(string? hex) => ColorValue.TryParse(hex, alpha: true, out var color)
        ? DrawingColor.FromArgb(color.A, color.R, color.G, color.B) : null;

    // An enum is a select of its values, each shown as its name split into words. A nullable enum can also be cleared.
    private void AddEnum(RenderTreeBuilder builder, object receiver) =>
        ReportingFor(builder, field => AddEnumField(field, receiver));

    private void AddEnumField(RenderTreeBuilder builder, object receiver)
    {
        var type = Nullable.GetUnderlyingType(Type) ?? Type;
        builder.OpenComponent<TbSelect<string>>(0);
        builder.AddComponentParameter(1, nameof(TbSelect<string>.Label), Label);
        builder.AddComponentParameter(2, nameof(TbSelect<string>.HelperText), Description);
        builder.AddComponentParameter(3, nameof(TbSelect<string>.ReadOnly), ReadOnly);
        builder.AddComponentParameter(10, nameof(TbSelect<string>.Value), Get()?.ToString());
        builder.AddComponentParameter(11, nameof(TbSelect<string>.ValueChanged), EventCallback.Factory.Create<string?>(
            receiver, name => ChangeAsync(name is null ? null : Enum.Parse(type, name))));
        builder.AddComponentParameter(12, nameof(TbSelect<string>.Clearable), Type != type);
        builder.AddComponentParameter(13, nameof(TbSelect<string>.ChildContent), (RenderFragment)(options =>
        {
            foreach (var name in Enum.GetNames(type))
            {
                options.OpenComponent<TbOption<string>>(0);
                options.SetKey(name);
                options.AddComponentParameter(1, nameof(TbOption<string>.Value), name);
                options.AddComponentParameter(2, nameof(TbOption<string>.Text), NameWords.Of(name));
                options.CloseComponent();
            }
        }));
        // An enum that can't be null always holds one of its values, so it's never missing.
        builder.AddComponentParameter(14, nameof(TbSelect<string>.Required), Required && Type != type);
        builder.AddComponentParameter(15, nameof(TbSelect<string>.RequiredMessage), RequiredMessage);
        builder.CloseComponent();
    }

    // A [Flags] enum is a checkbox group of its names. A name is checked while the value holds all its bits, and a
    // name worth 0, such as None, while it holds none; checking that name clears the rest.
    private void AddFlags(RenderTreeBuilder builder, object receiver) =>
        ReportingFor(builder, field => AddFlagsField(field, receiver));

    private void AddFlagsField(RenderTreeBuilder builder, object receiver)
    {
        var type = Nullable.GetUnderlyingType(Type) ?? Type;
        builder.OpenComponent<TbCheckboxGroup<string>>(0);
        builder.AddComponentParameter(1, nameof(TbCheckboxGroup<string>.Label), Label);
        builder.AddComponentParameter(2, nameof(TbCheckboxGroup<string>.HelperText), Description);
        builder.AddComponentParameter(3, nameof(TbCheckboxGroup<string>.ReadOnly), ReadOnly);
        builder.AddComponentParameter(10, nameof(TbCheckboxGroup<string>.Value), CheckedNames(type, Get()));
        builder.AddComponentParameter(11, nameof(TbCheckboxGroup<string>.ValueChanged),
            EventCallback.Factory.Create<IReadOnlyList<string>>(receiver, names => ChangeFlagsAsync(type, names)));
        builder.AddComponentParameter(12, nameof(TbCheckboxGroup<string>.ChildContent), (RenderFragment)(options =>
        {
            foreach (var name in Enum.GetNames(type))
            {
                options.OpenComponent<TbCheckboxItem<string>>(0);
                options.SetKey(name);
                options.AddComponentParameter(1, nameof(TbCheckboxItem<string>.Value), name);
                options.AddComponentParameter(2, nameof(TbCheckboxItem<string>.Text), NameWords.Of(name));
                options.CloseComponent();
            }
        }));
        builder.AddComponentParameter(13, nameof(TbCheckboxGroup<string>.Required), Required && Type != type);
        builder.AddComponentParameter(14, nameof(TbCheckboxGroup<string>.RequiredMessage), RequiredMessage);
        builder.CloseComponent();
    }

    private static IReadOnlyList<string> CheckedNames(Type type, object? value) =>
        value is null ? [] : [.. Enum.GetNames(type).Where(name => Holds(BitsOf(value), FlagBits(type, name)))];

    private static bool Holds(ulong bits, ulong flag) => flag == 0 ? bits == 0 : (bits & flag) == flag;

    // The names checked or unchecked since the value was set: a check sets the name's bits, an uncheck clears them.
    private Task ChangeFlagsAsync(Type type, IReadOnlyList<string> names)
    {
        var current = Get();
        var was = CheckedNames(type, current);
        var added = names.Except(was).Select(name => FlagBits(type, name)).ToList();
        var removed = was.Except(names).Aggregate(0UL, (bits, name) => bits | FlagBits(type, name));
        var before = current is null ? 0 : BitsOf(current);
        var after = added.Count > 0 && added.All(flag => flag == 0) ? 0
            : (before & ~removed) | added.Aggregate(0UL, (bits, flag) => bits | flag);
        return current is not null && after == before ? Task.CompletedTask : ChangeAsync(Enum.ToObject(type, after));
    }

    private static ulong FlagBits(Type type, string name) => BitsOf(Enum.Parse(type, name));

    // An enum's value as bits, whatever its underlying type; a negative value keeps its two's-complement bits.
    private static ulong BitsOf(object value) => Convert.GetTypeCode(value) == TypeCode.UInt64
        ? Convert.ToUInt64(value, CultureInfo.InvariantCulture)
        : unchecked((ulong)Convert.ToInt64(value, CultureInfo.InvariantCulture));

    // A type with no editor of its own shows its text, read-only.
    private void AddReadOnlyText(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbTextField<string>>(0);
        builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), Label);
        builder.AddComponentParameter(2, nameof(TbTextField<string>.HelperText), Description);
        builder.AddComponentParameter(3, nameof(TbTextField<string>.ReadOnly), true);
        builder.AddComponentParameter(10, nameof(TbTextField<string>.Value), Get()?.ToString());
        builder.CloseComponent();
    }
}
