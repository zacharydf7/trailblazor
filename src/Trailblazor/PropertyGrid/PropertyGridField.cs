using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>One property a <see cref="TbPropertyGrid{TModel}"/> shows: how to read it, how to change it, and what to
/// call it. <see cref="For{TModel}"/> builds them from a model's properties; build your own for anything else, such
/// as a dictionary of settings.</summary>
public sealed record PropertyGridField
{
    /// <summary>The property's name, which tells it apart in <see cref="TbPropertyGrid{TModel}.OnChange"/>: for a
    /// property of a nested object, its path, such as <c>Address.City</c>.</summary>
    public required string Name { get; init; }

    /// <summary>The property's type, which picks its editor: text, a number, a switch, a list of an enum's values,
    /// checkboxes for a <see cref="FlagsAttribute"/> enum (whose value can combine several of its names), a date, a
    /// date and time, a time, or a color picker with opacity for a <see cref="System.Drawing.Color"/>. Any other type
    /// shows as read-only text, unless <see cref="Fields"/> lists its object's properties.</summary>
    public required Type Type { get; init; }

    /// <summary>Reads the property's value.</summary>
    public required Func<object?> Get { get; init; }

    /// <summary>Sets the property's value. Leave it null for a property that can only be read.</summary>
    public Action<object?>? Set { get; init; }

    /// <summary>The editor's label. Defaults to <see cref="Name"/> split into words, as
    /// "Trail name" for <c>TrailName</c>.</summary>
    public string? Label { get; init; }

    /// <summary>Text shown under the editor, such as what the property does.</summary>
    public string? Description { get; init; }

    /// <summary>The heading the property is listed under. Properties without one come first.</summary>
    public string? Group { get; init; }

    /// <summary>Edits a <see cref="string"/> property with a color picker, which sets it to hex such as
    /// <c>#336699</c>. <see cref="For{TModel}"/> sets it for a property marked <c>[DataType("Color")]</c>.</summary>
    public bool IsColor { get; init; }

    /// <summary>The editor to show in place of the one <see cref="Type"/> picks, such as a <c>TbRating</c> or a lookup
    /// of your own. Its context holds the value, and the label, description and read-only state the grid's own editor
    /// would have had; pass them to the editor so it is labeled and locked as the others are, and call
    /// <see cref="PropertyEditorContext.SetAsync"/> with each new value.</summary>
    public RenderFragment<PropertyEditorContext>? EditorTemplate { get; init; }

    /// <summary>The properties of the object this field holds, listed under it behind a button that shows and hides
    /// them. Name each by its path, such as <c>Address.City</c>, which <see cref="TbPropertyGrid{TModel}.OnChange"/>
    /// reports. They are listed in order, without group headings. While <see cref="Get"/> returns null, the field
    /// shows an empty read-only value instead, and an <see cref="EditorTemplate"/> always replaces them.</summary>
    public IReadOnlyList<PropertyGridField>? Fields { get; init; }

    /// <summary>The fields for <paramref name="model"/>'s public properties, sorted by
    /// <see cref="DisplayAttribute.Order"/>, where a property without one counts as 10000, and in declaration order
    /// among equal orders. <see cref="DisplayAttribute"/>,
    /// <see cref="DisplayNameAttribute"/>, <see cref="DescriptionAttribute"/> and <see cref="CategoryAttribute"/>
    /// name, describe and group them; <see cref="ReadOnlyAttribute"/>, <see cref="EditableAttribute"/> and a missing
    /// public setter or an <c>init</c> one make them read-only; and <see cref="BrowsableAttribute"/> or
    /// <see cref="DisplayAttribute.AutoGenerateField"/> set to false hides them. A class-typed property whose type,
    /// or the property itself, is marked <c>[TypeConverter(typeof(ExpandableObjectConverter))]</c> gets
    /// <see cref="Fields"/> for its object's properties, named by their path, unless it is nested inside another
    /// object of its type; marking it read-only makes them read-only too. A trimmed app has to keep that type's public
    /// properties, for example with <see cref="DynamicDependencyAttribute"/>.</summary>
    public static IReadOnlyList<PropertyGridField> For<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TModel>(TModel model)
        where TModel : class
    {
        ArgumentNullException.ThrowIfNull(model);
        return FieldsOf(typeof(TModel), () => model, null, [typeof(TModel)], readOnly: false);
    }

    // inside holds the types the object is nested in, so a type that holds itself isn't expanded without end.
    private static IReadOnlyList<PropertyGridField> FieldsOf(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type type, Func<object?> owner,
        string? path, Type[] inside, bool readOnly) =>
        [.. ModelProperties.Of(type).Select(property => FieldOf(property, owner, path, inside, readOnly))];

    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "A nested object's properties are read by "
        + "reflection, as DataAnnotations reads a form's model; the property grid's page and the trimming guide tell a "
        + "trimmed app to keep them.")]
    private static PropertyGridField FieldOf(PropertyInfo property, Func<object?> owner, string? path, Type[] inside,
        bool readOnly)
    {
        var name = path is null ? property.Name : $"{path}.{property.Name}";
        Func<object?> get = () => owner() is { } value ? property.GetValue(value) : null;
        var type = property.PropertyType;
        return new()
        {
            Name = name,
            Type = type,
            Get = get,
            Set = !readOnly && ModelProperties.IsEditable(property) ? value => property.SetValue(owner(), value) : null,
            Label = ModelProperties.LabelOf(property),
            Description = ModelProperties.DescriptionOf(property),
            Group = ModelProperties.GroupOf(property),
            IsColor = ModelProperties.IsColor(property),
            Fields = ModelProperties.IsExpandable(property) && !inside.Contains(type)
                ? FieldsOf(type, get, name, [.. inside, type], readOnly || ModelProperties.IsMarkedReadOnly(property))
                : null,
        };
    }

    // Under an object, a name is its path, so the label comes from its last part.
    internal string LabelText(bool nested) =>
        Label ?? NameWords.Of(nested ? Name[(Name.LastIndexOf('.') + 1)..] : Name);
}
