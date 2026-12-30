using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Trailblazor;

// How TbPropertyGrid, TbModelFields and QueryField read a model's properties: which show, in what order, under what
// name, group and description, and which can be changed.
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

    internal static string? LabelOf(PropertyInfo property) =>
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
}
