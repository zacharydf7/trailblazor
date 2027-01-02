using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using DrawingColor = System.Drawing.Color;

namespace Trailblazor;

// A grid's check of an edit's values. Every editor that waits for it shows so, and the first to ask reads it out.
internal sealed class EditCheck
{
    private bool _taken;

    public bool TakeAnnouncement() => !_taken && (_taken = true);
}

// One property's editor, as TbPropertyGrid and TbModelFields draw it: a field that suits the property's type, labeled
// and described, which shows the value from Get and calls Change with the one the user sets.
internal sealed record PropertyEditor(PropertyGridField Field, string Label, string? Description, bool ReadOnly,
    Func<object?> Get, Func<object?, Task> Change, ITbLocalizer Localizer)
{
    private const DynamicallyAccessedMemberTypes Component = DynamicallyAccessedMemberTypes.All;

    internal const string ReportsForCascade = "Trailblazor.PropertyEditor.ReportsFor";
    internal const string ErrorsAreAboutValuesCascade = "Trailblazor.PropertyGrid.ErrorsAreAboutValues";
    internal const string IsCheckingCascade = "Trailblazor.PropertyEditor.IsChecking";

    // The model whose property the field's validation messages belong to. A field whose value isn't the property's own
    // type, such as a date picker's nullable date for a DateOnly, can't bind its ValueExpression to the property, so
    // it gets the property through ReportsForCascade instead; Required still marks it and checks it's set.
    public object? Model { get; init; }

    // Why the value the editor shows was refused.
    public string? Error { get; init; }

    // Gets the field drawn, which can hold text it couldn't read in place of the value it was given.
    public Action<IFormField>? OnField { get; init; }

    // The words the component was given in place of the app's texts.
    public PropertyGridLabels Labels { get; init; } = new();

    private Type Type => Field.Type;

    // Each editor is named here, rather than made from the type at run time, so trimming keeps them.
    public void Add(RenderTreeBuilder builder, object receiver)
    {
        if (Type == typeof(string) && Field.IsColor) Add<string>(builder, receiver, typeof(TbColorPicker));
        else if (Type == typeof(string)) AddText(builder, receiver);
        else if (Type == typeof(bool)) Add<bool>(builder, receiver, typeof(TbSwitch));
        else if (Type == typeof(bool?)) AddYesOrNo(builder, receiver);
        else if (Type == typeof(int)) AddNumber<int>(builder, receiver);
        else if (Type == typeof(int?)) AddNumber<int?>(builder, receiver);
        else if (Type == typeof(long)) AddNumber<long>(builder, receiver);
        else if (Type == typeof(long?)) AddNumber<long?>(builder, receiver);
        else if (Type == typeof(double)) AddNumber<double>(builder, receiver);
        else if (Type == typeof(double?)) AddNumber<double?>(builder, receiver);
        else if (Type == typeof(decimal)) AddNumber<decimal>(builder, receiver);
        else if (Type == typeof(decimal?)) AddNumber<decimal?>(builder, receiver);
        else if (Type == typeof(float)) AddNumber<float>(builder, receiver);
        else if (Type == typeof(float?)) AddNumber<float?>(builder, receiver);
        else if (Type == typeof(short)) AddNumber<short>(builder, receiver);
        else if (Type == typeof(short?)) AddNumber<short?>(builder, receiver);
        else if (Type == typeof(byte)) AddNumber<byte>(builder, receiver);
        else if (Type == typeof(byte?)) AddNumber<byte?>(builder, receiver);
        else if (Type == typeof(TimeSpan)) AddDuration<TimeSpan>(builder, receiver);
        else if (Type == typeof(TimeSpan?)) AddDuration<TimeSpan?>(builder, receiver);
        // The pickers take a nullable value for a property of either kind.
        else if (Type == typeof(DateOnly) || Type == typeof(DateOnly?))
        {
            Add<DateOnly?>(builder, receiver, typeof(TbDatePicker<DateOnly>));
        }
        else if (Type == typeof(DateTime) || Type == typeof(DateTime?))
        {
            Add<DateTime?>(builder, receiver, typeof(TbDateTimePicker<DateTime>));
        }
        else if (Type == typeof(DateTimeOffset) || Type == typeof(DateTimeOffset?))
        {
            Add<DateTimeOffset?>(builder, receiver, typeof(TbDateTimePicker<DateTimeOffset>));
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
        if (Model is null || Field.Property is null)
        {
            field(builder);
            return;
        }

        builder.OpenComponent<CascadingValue<FieldIdentifier?>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<FieldIdentifier?>.Name), ReportsForCascade);
        builder.AddComponentParameter(2, nameof(CascadingValue<FieldIdentifier?>.Value),
            (FieldIdentifier?)new FieldIdentifier(Model, Field.Property.Name));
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
        builder.AddComponentParameter(12, nameof(TbFieldBase<TValue>.Error), Error);
        if (Model is not null && Field.Property?.PropertyType == typeof(TValue))
        {
            builder.AddComponentParameter(13, nameof(TbFieldBase<TValue>.ValueExpression),
                Expression.Lambda<Func<TValue>>(Expression.Property(Expression.Constant(Model), Field.Property)));
        }
        // A bool always has a value, so marking its switch required would tell the user it has to be on.
        else if (Field.Required && Type != typeof(bool))
        {
            builder.AddComponentParameter(14, nameof(TbFieldBase<TValue>.Required), true);
            builder.AddComponentParameter(15, nameof(TbFieldBase<TValue>.RequiredMessage),
                Field.RequiredMessageFor(Label));
        }

        extras?.Invoke(builder);
        if (OnField is not null)
        {
            builder.AddComponentReferenceCapture(40, field => OnField((IFormField)field));
        }

        builder.CloseComponent();
    }

    private void AddText(RenderTreeBuilder builder, object receiver) =>
        Add<string>(builder, receiver, typeof(TbTextField<string>), field =>
        {
            field.AddComponentParameter(20, nameof(TbTextField<string>.Placeholder), Field.Placeholder);
            field.AddComponentParameter(21, nameof(TbTextField<string>.Type), Field.TextType);
            field.AddComponentParameter(22, nameof(TbTextField<string>.Lines), Field.Lines);
            // The property may not take null, whatever the app's option says.
            field.AddComponentParameter(23, nameof(TbTextField<string>.ConvertEmptyStringToNull), false);
        });

    private void AddNumber<[DynamicallyAccessedMembers(Component)] TValue>(RenderTreeBuilder builder, object receiver) =>
        Add<TValue>(builder, receiver, typeof(TbNumberField<TValue>), field =>
        {
            field.AddComponentParameter(20, nameof(TbNumberField<TValue>.Min), Field.Min);
            field.AddComponentParameter(21, nameof(TbNumberField<TValue>.Max), Field.Max);
            if (Field.RangeMessageFor(Label) is { } finished)
            {
                // The number field formats this text again, so its braces are doubled to come out as they are.
                var message = finished.Replace("{", "{{").Replace("}", "}}");
                field.AddComponentParameter(22, nameof(TbNumberField<TValue>.Labels),
                    new NumberFieldLabels { Range = message, AtLeast = message, AtMost = message });
            }
        });

    // A TimeSpan can have days or seconds or be negative, all of which the field leaves out by default.
    private void AddDuration<[DynamicallyAccessedMembers(Component)] TValue>(RenderTreeBuilder builder,
        object receiver) =>
        Add<TValue>(builder, receiver, typeof(TbDurationField<TValue>), field =>
        {
            field.AddComponentParameter(20, nameof(TbDurationField<TValue>.Min), null);
            field.AddComponentParameter(21, nameof(TbDurationField<TValue>.ShowDays), true);
            field.AddComponentParameter(22, nameof(TbDurationField<TValue>.ShowSeconds), true);
        });

    // A bool that can be null is a list of Yes and No, which can also be cleared.
    private void AddYesOrNo(RenderTreeBuilder builder, object receiver) =>
        Add<bool?>(builder, receiver, typeof(TbSelect<bool?>), select =>
        {
            select.AddComponentParameter(20, nameof(TbSelect<bool?>.Clearable), true);
            select.AddComponentParameter(21, nameof(TbSelect<bool?>.ChildContent), (RenderFragment)(options =>
            {
                AddOption(options, 0, true, Labels.Yes ?? Localizer[TbStrings.DataGridFilterYes]);
                AddOption(options, 10, false, Labels.No ?? Localizer[TbStrings.DataGridFilterNo]);
            }));
        });

    private static void AddOption(RenderTreeBuilder options, int sequence, bool value, string text)
    {
        options.OpenComponent<TbOption<bool?>>(sequence);
        options.AddComponentParameter(sequence + 1, nameof(TbOption<bool?>.Value), (bool?)value);
        options.AddComponentParameter(sequence + 2, nameof(TbOption<bool?>.Text), text);
        options.CloseComponent();
    }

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
        builder.AddComponentParameter(14, nameof(TbSelect<string>.Required), Field.Required && Type != type);
        builder.AddComponentParameter(15, nameof(TbSelect<string>.RequiredMessage), Field.RequiredMessageFor(Label));
        builder.AddComponentParameter(16, nameof(TbSelect<string>.Error), Error);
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
        builder.AddComponentParameter(13, nameof(TbCheckboxGroup<string>.Required), Field.Required && Type != type);
        builder.AddComponentParameter(14, nameof(TbCheckboxGroup<string>.RequiredMessage),
            Field.RequiredMessageFor(Label));
        builder.AddComponentParameter(15, nameof(TbCheckboxGroup<string>.Error), Error);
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
        if (current is not null && after == before)
        {
            return Task.CompletedTask;
        }

        // With nothing checked, a required value is missing, unless a name such as None stands for that.
        var missing = Field.Required && Type != type && after == 0
            && !Enum.GetNames(type).Any(name => FlagBits(type, name) == 0);
        return ChangeAsync(missing ? null : Enum.ToObject(type, after));
    }

    private static ulong FlagBits(Type type, string name) => BitsOf(Enum.Parse(type, name));

    // An enum's value as bits, whatever its underlying type; a negative value keeps its two's-complement bits.
    private static ulong BitsOf(object value) => Convert.GetTypeCode(value) == TypeCode.UInt64
        ? Convert.ToUInt64(value, CultureInfo.InvariantCulture)
        : unchecked((ulong)Convert.ToInt64(value, CultureInfo.InvariantCulture));

    // A type with no editor of its own shows its text, or a collection how many items it holds, read-only.
    private void AddReadOnlyText(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbTextField<string>>(0);
        builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), Label);
        builder.AddComponentParameter(2, nameof(TbTextField<string>.HelperText), Description);
        builder.AddComponentParameter(3, nameof(TbTextField<string>.ReadOnly), true);
        builder.AddComponentParameter(10, nameof(TbTextField<string>.Value), TextOf(Get()));
        builder.CloseComponent();
    }

    // A query or another sequence that would have to run to be counted shows as text.
    private string? TextOf(object? value) => value switch
    {
        ICollection collection => CountText(collection.Count),
        IEnumerable items when HasCount(items) => CountText(items.Cast<object?>().Count()),
        _ => value?.ToString(),
    };

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "An interface that trimming took off a "
        + "collection only makes it show as text.")]
    private static bool HasCount(IEnumerable items) => items.GetType().GetInterfaces().Any(implemented =>
        implemented.IsGenericType && (implemented.GetGenericTypeDefinition() == typeof(ICollection<>)
            || implemented.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>)));

    private string CountText(int count) => string.Format(CultureInfo.CurrentCulture,
        Labels.ItemCount ?? Localizer.Plural(TbStrings.PropertyGridItemCount, count), count);
}
