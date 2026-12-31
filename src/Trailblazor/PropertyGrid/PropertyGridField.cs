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

    /// <summary>The property's type, which picks its editor: text, a number, a switch, a list of Yes and No for a
    /// <c>bool?</c>, a list of an enum's values, checkboxes for a <see cref="FlagsAttribute"/> enum (whose value can
    /// combine several of its names), a date, a date and time, a time, a duration for a <see cref="TimeSpan"/>, or a
    /// color picker with opacity for a <see cref="System.Drawing.Color"/>. A collection shows how many items it holds,
    /// and any other type shows as text, both read-only, unless <see cref="Fields"/> lists its object's
    /// properties.</summary>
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

    /// <summary>Text shown in an empty text editor, such as an example of what to type.</summary>
    public string? Placeholder { get; init; }

    /// <summary>The kind of text a <see cref="string"/> property takes, such as a password.</summary>
    public TextFieldType TextType { get; init; }

    /// <summary>How many lines tall a <see cref="string"/> property's editor is. Defaults to 1; from 2 up, it takes
    /// line breaks.</summary>
    public int Lines { get; init; } = 1;

    /// <summary>The lowest number the grid's own number field takes; it refuses a lower one. A value from an
    /// <see cref="EditorTemplate"/> isn't checked against it, so use <see cref="Validate"/> there.</summary>
    public decimal? Min { get; init; }

    /// <summary>The highest number the grid's own number field takes, checked as <see cref="Min"/> is.</summary>
    public decimal? Max { get; init; }

    /// <summary>Marks the editor as required. The property isn't set to an empty value, and the editor shows
    /// <see cref="RequiredMessage"/> instead.</summary>
    public bool Required { get; init; }

    /// <summary>The message for a <see cref="Required"/> property left empty. Leave it null for the one a
    /// <see cref="RequiredAttribute"/> on the property sets, or else the app's text for
    /// <see cref="TbStrings.FieldRequired"/>.</summary>
    public string? RequiredMessage { get; init; }

    /// <summary>Checks a new value before the property is set, and returns the message to show under the editor when it
    /// isn't allowed, or null when it is. The editor keeps showing a refused value, for the user to fix, and the
    /// property keeps the one it had. It isn't called for an empty value of a <see cref="Required"/> property, or
    /// for one that the validation attributes of a property from <see cref="For{TModel}"/> refuse.</summary>
    public Func<object?, string?>? Validate { get; init; }

    /// <summary>The editor to show in place of the one <see cref="Type"/> picks, such as a <c>TbRating</c> or a lookup
    /// of your own. Its context holds the value, and the label, description, read-only state and error the grid's own
    /// editor would have had; pass them to the editor so it is labeled and locked as the others are and says why a
    /// value is refused, and call <see cref="PropertyEditorContext.SetAsync"/> with each new value.</summary>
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
    /// <see cref="DisplayAttribute.AutoGenerateField"/> set to false hides them. Validation attributes, such as
    /// <see cref="RequiredAttribute"/> and <see cref="StringLengthAttribute"/>, check each new value. On .NET 11, that
    /// includes those built on <c>AsyncValidationAttribute</c>. <see cref="DataTypeAttribute"/> picks a text editor's
    /// kind. A class-typed property whose type,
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
        var type = property.PropertyType;
        var field = ModelProperties.FieldOf(property, owner);
        return field with
        {
            Name = name,
            Set = readOnly ? null : field.Set,
            Fields = ModelProperties.IsExpandable(property) && !inside.Contains(type)
                ? FieldsOf(type, field.Get, name, [.. inside, type],
                    readOnly || ModelProperties.IsMarkedReadOnly(property))
                : null,
        };
    }

    // The property For read, whose attributes check its new values.
    internal PropertyInfo? Property { get; init; }

    // Whether that property has one of .NET 11's async annotations.
    internal bool HasAsyncAnnotation { get; init; }

    // The object that property belongs to, so a value refused for one object doesn't show on another.
    internal Func<object?>? Owner { get; init; }

    private static readonly FieldSettings WithoutTexts = new();

    // Where the app's texts for the property's attributes come from, set by the component that shows the field.
    private FieldSettings Settings { get; init; } = WithoutTexts;

    // The field with the app's texts for its attributes. A text the app set on the field itself stays.
    internal PropertyGridField Localized(FieldSettings settings)
    {
        if (settings.AnnotationText is null)
        {
            return this;
        }

        var nested = this with { Fields = Fields?.Select(field => field.Localized(settings)).ToList() };
        return Property is not { } property ? nested : nested with
        {
            Settings = settings,
            Label = Label == ModelProperties.LabelOf(property) ? settings.TextOf(property, Label) : Label,
            Description = Description == ModelProperties.DescriptionOf(property)
                ? settings.TextOf(property, Description) : Description,
            Group = Group == ModelProperties.GroupOf(property) ? settings.TextOf(property, Group) : Group,
            Placeholder = Placeholder == ModelProperties.PromptOf(property)
                ? settings.TextOf(property, Placeholder) : Placeholder,
        };
    }

    // These take the label the editor shows, which can differ from the attributes' own.
    internal string? RequiredMessageFor(string label) =>
        RequiredMessage ?? ModelProperties.MessageOf<RequiredAttribute>(Property, label, Settings);

    internal string? RangeMessageFor(string label) =>
        ModelProperties.MessageOf<RangeAttribute>(Property, label, Settings);

    // The attributes take only values of the property's own type, which an app can change here with its Get and Set.
    private bool TakesAttributes => Property?.PropertyType == Type;

    internal string? ErrorOf(object? value, string label, IServiceProvider services) =>
        (TakesAttributes ? ModelProperties.ErrorOf(Owner!()!, Property!, value, label, Settings, services) : null)
        ?? Validate?.Invoke(value);

    // Whether a value ErrorOf accepts has to wait for ErrorOfAsync too.
    internal bool Waits => HasAsyncAnnotation && TakesAttributes;

    internal Task<string?> ErrorOfAsync(object? value, string label, IServiceProvider services,
        CancellationToken token) =>
        ModelProperties.ErrorOfAsync(Owner!()!, Property!, value, label, Settings, services, token);

    // Under an object, a name is its path, so the label comes from its last part.
    internal string LabelText(bool nested) =>
        Label ?? NameWords.Of(nested ? Name[(Name.LastIndexOf('.') + 1)..] : Name);
}
