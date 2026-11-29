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
    /// <summary>The property's name, which tells it apart in <see cref="TbPropertyGrid{TModel}.OnChange"/>.</summary>
    public required string Name { get; init; }

    /// <summary>The property's type, which picks its editor: text, a number, a switch, a list of an enum's values,
    /// checkboxes for a <see cref="FlagsAttribute"/> enum, whose value can combine several of its names, a date, a date
    /// and time, a time, or a color picker for a <see cref="System.Drawing.Color"/>, with its opacity. Any other type
    /// shows as read-only text.</summary>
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

    /// <summary>The fields for <paramref name="model"/>'s public properties, sorted by
    /// <see cref="DisplayAttribute.Order"/>, where a property without one counts as 10000, and in declaration order
    /// among equal orders. <see cref="DisplayAttribute"/>,
    /// <see cref="DisplayNameAttribute"/>, <see cref="DescriptionAttribute"/> and <see cref="CategoryAttribute"/>
    /// name, describe and group them; <see cref="ReadOnlyAttribute"/>, <see cref="EditableAttribute"/> and a missing
    /// public setter or an <c>init</c> one make them read-only; and <see cref="BrowsableAttribute"/> or
    /// <see cref="DisplayAttribute.AutoGenerateField"/> set to false hides them.</summary>
    public static IReadOnlyList<PropertyGridField> For<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TModel>(TModel model)
        where TModel : class
    {
        ArgumentNullException.ThrowIfNull(model);
        return [.. ModelProperties.Of(typeof(TModel)).Select(property => FieldOf(property, model))];
    }

    private static PropertyGridField FieldOf(PropertyInfo property, object model) => new()
    {
        Name = property.Name,
        Type = property.PropertyType,
        Get = () => property.GetValue(model),
        Set = ModelProperties.IsEditable(property) ? value => property.SetValue(model, value) : null,
        Label = ModelProperties.LabelOf(property),
        Description = ModelProperties.DescriptionOf(property),
        Group = ModelProperties.GroupOf(property),
        IsColor = ModelProperties.IsColor(property),
    };

    internal string LabelText => Label ?? NameWords.Of(Name);
}
