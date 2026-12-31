using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>A field a <see cref="TbQueryBuilder"/> lets the user write conditions on. <see cref="For{T}"/> builds them
/// from a type's properties.</summary>
/// <param name="Key">What a condition's <see cref="GridFilter.Column"/> holds: the name of the property
/// <see cref="QueryGroup.ToExpression{T}"/> compares, or a path to one inside another, such as <c>Shipping.City</c>.
/// </param>
/// <param name="Label">The field's name in the list of fields.</param>
/// <param name="Kind">What the field holds.</param>
public sealed record QueryField(string Key, string Label, QueryFieldKind Kind)
{
    /// <summary>The values a <see cref="QueryFieldKind.Choice"/> field offers, in order.</summary>
    public IReadOnlyList<QueryChoice> Choices { get; init; } = [];

    /// <summary>Whether an item can have no value for the field, so a <see cref="QueryFieldKind.Choice"/> or
    /// <see cref="QueryFieldKind.YesNo"/> field offers "Is empty" and "Isn't empty", as the other kinds always do.
    /// </summary>
    public bool CanBeEmpty { get; init; }

    /// <summary>Draws the condition's value editor, such as a lookup or a control of your own, in place of the
    /// built-in one for <see cref="Kind"/>. It gets a <see cref="QueryValueContext"/> with the value, the comparison,
    /// the name to give the editor, whether it's read-only or disabled, and a way to set the value.
    /// <see cref="Kind"/> still picks the comparisons. A <see cref="FilterOperator.Between"/> condition draws it twice,
    /// once for each end of its range.</summary>
    public RenderFragment<QueryValueContext>? ValueTemplate { get; init; }

    /// <summary>A field for each of <typeparamref name="T"/>'s public properties that holds text, a number, a date,
    /// yes or no, or an enum's values. As in a <see cref="TbPropertyGrid{TModel}"/>, <see cref="DisplayAttribute"/>
    /// sets a field's name and order, <see cref="DisplayNameAttribute"/> can name it too, and
    /// <see cref="BrowsableAttribute"/> or <see cref="DisplayAttribute.AutoGenerateField"/> set to false leaves it out.
    /// A field without a name takes its property's, split into words, and an enum's choices are its values, named the
    /// same way. <see cref="CanBeEmpty"/> is true for text and for a nullable type.</summary>
    public static IReadOnlyList<QueryField> For<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>() =>
        [.. ModelProperties.Of(typeof(T))
            .Select(property => (Property: property, Kind: KindOf(property.PropertyType)))
            .Where(field => field.Kind is not null)
            .Select(field => new QueryField(field.Property.Name, LabelOf(field.Property), field.Kind!.Value)
            {
                Property = field.Property,
                Choices = field.Kind == QueryFieldKind.Choice ? ChoicesOf(field.Property.PropertyType) : [],
                CanBeEmpty = Nullable.GetUnderlyingType(field.Property.PropertyType) is not null
                    || !field.Property.PropertyType.IsValueType,
            })];

    // The property that For built the field from. Its display name can be a key to the app's text.
    private PropertyInfo? Property { get; init; }

    internal string LabelIn(FieldSettings settings) => Property is { } property
        && Label == ModelProperties.LabelOf(property) ? settings.TextOf(property, Label)! : Label;

    private static string LabelOf(PropertyInfo property) =>
        ModelProperties.LabelOf(property) ?? NameWords.Of(property.Name);

    private static QueryFieldKind? KindOf(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type == typeof(string) ? QueryFieldKind.Text
            : type == typeof(bool) ? QueryFieldKind.YesNo
            : type.IsEnum ? QueryFieldKind.Choice
            : type == typeof(DateOnly) || type == typeof(DateTime) || type == typeof(DateTimeOffset)
                ? QueryFieldKind.Date
            : NumberTypes.IsNumber(type) ? QueryFieldKind.Number
            : null;
    }

    private static IReadOnlyList<QueryChoice> ChoicesOf(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return [.. Enum.GetNames(type).Select(name => new QueryChoice(Enum.Parse(type, name), NameWords.Of(name)))];
    }
}

/// <summary>One value a <see cref="QueryFieldKind.Choice"/> field offers.</summary>
/// <param name="Value">The value a condition compares with, such as an enum value.</param>
/// <param name="Label">The value's name in the list.</param>
public sealed record QueryChoice(object Value, string Label);
