using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Trailblazor;

/// <summary>A form's fields, built from <see cref="Model"/>'s public properties: each with an editor that suits its
/// type, named, described, ordered and grouped by its data annotations, and checked by them when it sits in a
/// <see cref="TbForm"/> with <see cref="TbForm.DataAnnotations"/>. A <see cref="TbModelField"/> inside it changes any
/// one field's label, place, width or editor, or hides it.</summary>
/// <typeparam name="TModel">The type of the object the fields edit.</typeparam>
public sealed partial class TbModelFields<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TModel> : TbComponentBase
    where TModel : class
{
    private readonly ModelFieldOverrides _overrides;
    private ControlTelemetry? _telemetry;

    /// <summary>Creates the fields.</summary>
    public TbModelFields() => _overrides = new(StateHasChanged);

    /// <summary>The object the fields edit. Each public property shows as a field, unless
    /// <see cref="System.ComponentModel.BrowsableAttribute"/> or <see cref="DisplayAttribute.AutoGenerateField"/>
    /// hides it. Required.</summary>
    [Parameter, EditorRequired]
    public TModel? Model { get; set; }

    /// <summary>How many columns the fields are laid out in; a <see cref="TbModelField.Span"/> widens one field across
    /// several. The fields stack in one column when there's no room for more. Defaults to 1.</summary>
    [Parameter]
    public int Columns { get; set; } = 1;

    /// <summary>Where the fields' labels sit: above the boxes, the default, or beside them at the start, in a column as
    /// wide as the <c>--tb-field-label-width</c> token (10rem unless set), so the boxes line up. A field without a box,
    /// such as a switch, lines up with the boxes. A field narrower than 20rem, such as in a narrow column, puts its
    /// label back above its box.</summary>
    [Parameter]
    public FieldLabelPosition LabelPosition { get; set; }

    /// <summary><see cref="TbModelField"/> elements that change how single fields show.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Raised after the user changes one of the fields, with its property's name. The new value is already
    /// set. A field from a <see cref="TbModelField.Editor"/> raises its own events instead.</summary>
    [Parameter]
    public EventCallback<string> OnChange { get; set; }

    /// <summary>The words the fields show for a <c>bool?</c>'s choices and a collection's count. Each one left null uses
    /// the app's text.</summary>
    [Parameter]
    public ModelFieldsLabels Labels { get; set; } = new();

    /// <summary>A label the fields' use is counted under, such as <c>"new-trail"</c>, through the
    /// <c>Trailblazor</c> meter: shown when they first render, and used with the action <c>change</c> each time the
    /// user changes one of them. A field from a <see cref="TbModelField.Editor"/> isn't counted here. Which field and
    /// its value are never recorded.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    private FieldSettings Settings => Services.GetRequiredService<IOptions<TrailblazorOptions>>().Value.Fields;

    private ControlTelemetry Telemetry => _telemetry ??= new(Services, GetType());

    private string RootStyle => ClassNames.Join(
        FormattableString.Invariant($"--_tb-model-fields-columns: {Columns};"), Style) ?? "";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Model is null)
        {
            throw new InvalidOperationException($"{nameof(TbModelFields<TModel>)} needs a {nameof(Model)}.");
        }

        if (Columns < 1)
        {
            throw new InvalidOperationException($"{nameof(TbModelFields<TModel>)} needs at least one column.");
        }
    }

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender) => Telemetry.Rendered(TelemetryName);

    // The fields in the order they show, grouped: the ones without a group first, then each group in the order its
    // first field comes.
    private IEnumerable<IGrouping<string?, ModelFieldPlace>> Groups()
    {
        var properties = ModelProperties.Of(typeof(TModel)).ToList();
        if (_overrides.Names.FirstOrDefault(name => properties.All(property => property.Name != name)) is { } unknown)
        {
            throw new InvalidOperationException($"A {nameof(TbModelField)} names {unknown}, but "
                + $"{typeof(TModel).Name} has no public property by that name, or hides it with [Browsable(false)] or "
                + "[Display(AutoGenerateField = false)].");
        }

        return properties
            .Select(property => new ModelFieldPlace(property, _overrides.For(property.Name)))
            .Where(place => place.Override?.Hidden != true)
            .OrderBy(place => place.Override?.Order ?? ModelProperties.OrderOf(place.Property))
            .GroupBy(place => Settings.TextOf(place.Property, ModelProperties.GroupOf(place.Property)))
            .OrderBy(group => group.Key is null ? 0 : 1);
    }

    private string SpanStyle(ModelFieldPlace place) =>
        FormattableString.Invariant($"--_tb-model-fields-span: {Math.Clamp(place.Override?.Span ?? 1, 1, Columns)};");

    private RenderFragment Editor(ModelFieldPlace place)
    {
        var (property, change) = (place.Property, place.Override);
        var field = ModelProperties.FieldOf(property, () => Model).Localized(Settings);
        var label = change?.Label ?? field.LabelText(nested: false);
        var description = change?.HelperText ?? field.Description;
        var readOnly = change?.ReadOnly == true || field.Set is null;
        if (change?.Editor is { } editor)
        {
            return editor(new ModelFieldContext(property.Name, label, description, readOnly));
        }

        var shown = new PropertyEditor(field, label, description, readOnly, field.Get,
            value => ChangeAsync(field, value), Localizer)
        {
            Model = Model,
            Labels = new() { Yes = Labels.Yes, No = Labels.No, ItemCount = Labels.ItemCount },
        };
        return builder => shown.Add(builder, this);
    }

    private async Task ChangeAsync(PropertyGridField field, object? value)
    {
        if (value is "" && ModelProperties.TakesNullForEmptyText(Model!, field.Property!, Services))
        {
            value = null;
        }

        field.Set?.Invoke(value);
        Telemetry.Used(TelemetryName, "change");
        await OnChange.InvokeAsync(field.Name);
    }
}

// One property's field and the TbModelField that changes it, if any.
internal sealed record ModelFieldPlace(PropertyInfo Property, TbModelField? Override);
