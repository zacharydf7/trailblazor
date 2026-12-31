using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Trailblazor;

// How TbPropertyGrid, TbModelFields, QueryField and the data grid's columns read a model's properties: which show, in
// what order, under what name, group and description, which can be changed, and which values their attributes allow.
internal static class ModelProperties
{
    // ASP.NET Core's default Order for a property without one, so a small Order puts a property before the rest.
    internal const int UnsetOrder = 10000;

    internal static IEnumerable<PropertyInfo> Of(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanRead && property.GetIndexParameters().Length == 0
                && property.GetCustomAttribute<BrowsableAttribute>()?.Browsable != false
                && property.GetCustomAttribute<DisplayAttribute>()?.GetAutoGenerateField() != false)
            .OrderBy(OrderOf);

    internal static int OrderOf(PropertyInfo property) =>
        property.GetCustomAttribute<DisplayAttribute>()?.GetOrder() ?? UnsetOrder;

    // An init accessor sets a property only as its object is made, so it doesn't make the property editable.
    internal static bool IsEditable(PropertyInfo property) => property.SetMethod is { IsPublic: true } setter
        && !setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit))
        && !IsMarkedReadOnly(property);

    internal static bool IsMarkedReadOnly(PropertyInfo property) =>
        property.GetCustomAttribute<ReadOnlyAttribute>()?.IsReadOnly == true
        || property.GetCustomAttribute<EditableAttribute>()?.AllowEdit == false;

    // WinForms' mark for an object that lists its properties; a struct is left out, since setting one changes a copy.
    internal static bool IsExpandable(PropertyInfo property) => !property.PropertyType.IsValueType
        && (property.GetCustomAttribute<TypeConverterAttribute>()
            ?? property.PropertyType.GetCustomAttribute<TypeConverterAttribute>())?.ConverterTypeName
            == typeof(ExpandableObjectConverter).AssemblyQualifiedName;

    internal static string? LabelOf(MemberInfo property) =>
        property.GetCustomAttribute<DisplayAttribute>()?.GetName()
        ?? property.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName;

    internal static string? DescriptionOf(PropertyInfo property) =>
        property.GetCustomAttribute<DisplayAttribute>()?.GetDescription()
        ?? property.GetCustomAttribute<DescriptionAttribute>()?.Description;

    // DataType has no member for a color, so a color is marked with the custom name "Color".
    internal static bool IsColor(PropertyInfo property) => property.GetCustomAttributes<DataTypeAttribute>()
        .Any(dataType => string.Equals(dataType.CustomDataType, "Color", StringComparison.OrdinalIgnoreCase));

    internal static string? GroupOf(PropertyInfo property) =>
        property.GetCustomAttribute<DisplayAttribute>()?.GetGroupName()
        ?? property.GetCustomAttribute<CategoryAttribute>()?.Category;

    internal static string? PromptOf(PropertyInfo property) =>
        property.GetCustomAttribute<DisplayAttribute>()?.GetPrompt();

    // The property as a field, built from its attributes; owner returns the object it belongs to.
    internal static PropertyGridField FieldOf(PropertyInfo property, Func<object?> owner)
    {
        // [EmailAddress], [Phone] and [Url] are DataType attributes too, so a property can carry several.
        var dataTypes = property.GetCustomAttributes<DataTypeAttribute>().Select(found => found.DataType).ToList();
        var range = property.GetCustomAttribute<RangeAttribute>();
        return new()
        {
            Name = property.Name,
            Type = property.PropertyType,
            Get = () => owner() is { } value ? property.GetValue(value) : null,
            Set = IsEditable(property) ? value => property.SetValue(owner(), value) : null,
            Label = LabelOf(property),
            Description = DescriptionOf(property),
            Group = GroupOf(property),
            Placeholder = PromptOf(property),
            TextType = dataTypes.Select(TextTypeOf).FirstOrDefault(type => type != TextFieldType.Text),
            Lines = dataTypes.Contains(DataType.MultilineText) ? 3 : 1,
            IsColor = IsColor(property),
            Min = Limit(range?.Minimum),
            Max = Limit(range?.Maximum),
            Required = property.GetCustomAttribute<RequiredAttribute>() is { AllowEmptyStrings: false },
            Property = property,
            HasAsyncAnnotation = AsyncAnnotations.HasAsyncAnnotation(property),
            Owner = owner,
        };
    }

    // The first message of the property's validation attributes about a value, if one of them refuses it. An emptied text
    // counts as no value, which attributes such as [EmailAddress] accept, so an optional property can be emptied.
    // .NET 11's async annotations are left to ErrorOfAsync.
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The attributes come from a property that is "
        + "read already; Getting Started tells a trimmed app to keep any other properties an attribute reads, such as "
        + "[Compare]'s.")]
    internal static string? ErrorOf(object owner, PropertyInfo property, object? value, string label,
        FieldSettings settings, IServiceProvider services)
    {
        var context = new ValidationContext(owner, services, items: null)
        {
            MemberName = property.Name,
            DisplayName = label,
        };
        foreach (var attribute in property.GetCustomAttributes<ValidationAttribute>(inherit: true)
            .Where(attribute => !AsyncAnnotations.Waits(attribute))
            .OrderBy(attribute => attribute is RequiredAttribute ? 0 : 1))
        {
            if (attribute.GetValidationResult(value, context) is { } refused && (value is not ""
                || attribute is RequiredAttribute || attribute.GetValidationResult(null, context) is not null))
            {
                return MessageOf(attribute, refused, property, label, settings);
            }
        }

        return null;
    }

    // Whether the property can be null, and its attributes refuse an empty text but take null, as an optional
    // [EmailAddress] does.
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "As above.")]
    internal static bool TakesNullForEmptyText(object owner, PropertyInfo property, IServiceProvider services)
    {
        if (!CanBeNull(property))
        {
            return false;
        }

        var context = new ValidationContext(owner, services, null) { MemberName = property.Name };
        var attributes = property.GetCustomAttributes<ValidationAttribute>(inherit: true)
            .Where(attribute => !AsyncAnnotations.Waits(attribute)).ToList();
        return attributes.Any(attribute => attribute.GetValidationResult("", context) is not null)
            && attributes.All(attribute => attribute.GetValidationResult(null, context) is null);
    }

    // A trimmed app can leave this information out, and then a property counts as one that can't be null.
    private static bool CanBeNull(PropertyInfo property) =>
        (!AppContext.TryGetSwitch("System.Reflection.NullabilityInfoContext.IsSupported", out var kept) || kept)
        && new NullabilityInfoContext().Create(property).WriteState != NullabilityState.NotNull;

    // The first message of the property's async annotations about a value the others accept.
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The attributes come from a property that is "
        + "read already, as in ErrorOf.")]
    internal static async Task<string?> ErrorOfAsync(object owner, PropertyInfo property, object? value, string label,
        FieldSettings settings, IServiceProvider services, CancellationToken token)
    {
        var context = new ValidationContext(owner, services, items: null)
        {
            MemberName = property.Name,
            DisplayName = label,
        };
        foreach (var annotation in property.GetCustomAttributes<ValidationAttribute>(inherit: true)
            .Where(AsyncAnnotations.Waits))
        {
            if (await AsyncAnnotations.ResultOf(annotation, value, context, token) is { } refused && (value is not ""
                || await AsyncAnnotations.ResultOf(annotation, null, context, token) is not null))
            {
                return MessageOf(annotation, refused, property, label, settings);
            }
        }

        return null;
    }

    private static string? MessageOf(ValidationAttribute attribute, ValidationResult refused, PropertyInfo property,
        string label, FieldSettings settings) =>
        settings.Localize(attribute, property) ? attribute.FormatErrorMessage(label) : refused.ErrorMessage;

    // The property's own message from one of its attributes; the default ones give way to the app's texts.
    internal static string? MessageOf<TAttribute>(PropertyInfo? property, string label, FieldSettings settings)
        where TAttribute : ValidationAttribute =>
        property?.GetCustomAttribute<TAttribute>() is { } attribute && (settings.Localize(attribute, property)
            || attribute is { ErrorMessage: not null } or { ErrorMessageResourceType: not null })
            ? attribute.FormatErrorMessage(label) : null;

    private static TextFieldType TextTypeOf(DataType dataType) => dataType switch
    {
        DataType.Password => TextFieldType.Password,
        DataType.EmailAddress => TextFieldType.Email,
        DataType.PhoneNumber => TextFieldType.Tel,
        DataType.Url => TextFieldType.Url,
        _ => TextFieldType.Text,
    };

    // A RangeAttribute's limit, as a number field takes it; a limit outside decimal's range, such as double.MaxValue,
    // sets none.
    private static decimal? Limit(object? value) => value switch
    {
        int number => number,
        double number when Math.Abs(number) < 7.9e28 => NumberTypes.ToDecimal(number),
        string text when decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
            => number,
        _ => null,
    };
}
