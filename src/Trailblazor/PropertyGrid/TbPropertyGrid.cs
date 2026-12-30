using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor;

/// <summary>A list of an object's properties, each with an editor that suits its type, grouped under headings: by
/// reflection over <see cref="Model"/>, or from <see cref="Fields"/> for anything else.</summary>
/// <typeparam name="TModel">The type of the object whose properties are edited.</typeparam>
public sealed partial class TbPropertyGrid<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TModel> : TbComponentBase
    where TModel : class
{
    private ControlTelemetry? _telemetry;
    private IReadOnlyList<PropertyGridField> _fields = [];
    private readonly HashSet<string> _open = [];
    private readonly Dictionary<string, string> _objectIds = [];
    private readonly Dictionary<string, bool> _openWhileSearching = [];
    // Values that failed their check, each shown in its editor with the reason until the user or the app changes it.
    private readonly Dictionary<string, RefusedValue> _refused = [];
    // The field each property's editor draws, by the property's name.
    private readonly Dictionary<string, IFormField> _editors = [];
    private string _search = "";

    /// <summary>The object whose public properties are listed, as <see cref="PropertyGridField.For{T}"/> reads them.
    /// Required unless <see cref="Fields"/> lists them.</summary>
    [Parameter]
    public TModel? Model { get; set; }

    /// <summary>The properties to list in place of <see cref="Model"/>'s, such as the keys of a dictionary, or a
    /// model's fields with some changed. When you switch fields you wrote yourself to another object, change the
    /// grid's <c>@key</c> too, so a value refused for the old object doesn't stay in its editor.</summary>
    [Parameter]
    public IReadOnlyList<PropertyGridField>? Fields { get; set; }

    /// <summary>The grid's accessible name, such as "Trail properties". Required.</summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    /// <summary>Raised after the user changes a property, with the field that changed. The new value is already set.
    /// A value that fails the field's check isn't set and doesn't raise it, until a change to another property makes it
    /// allowed: it is set then, and raises it.</summary>
    [Parameter]
    public EventCallback<PropertyGridField> OnChange { get; set; }

    /// <summary>Makes every property read-only.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Adds a search box above the properties, which shows only those whose labels contain what's typed,
    /// ignoring case and accents, once typing pauses for 300 ms, or at once on Enter. Each match keeps its group and
    /// the objects it is nested in, which open to show it, and an object whose own label matches keeps all its
    /// properties, which show once its button is pressed. An object's button pressed during a search changes it only until the search's text changes, so
    /// clearing the box shows every property again, with each object as open or closed as it was before the search.
    /// </summary>
    [Parameter]
    public bool Searchable { get; set; }

    /// <summary>The words the grid shows and says to screen readers: the search box's name, what shows when nothing
    /// matches, the number of matches read out, the choices for a <c>bool?</c>, and a collection's count. Each one left
    /// null uses the app's text.</summary>
    [Parameter]
    public PropertyGridLabels Labels { get; set; } = new();

    /// <summary>A label the grid's use is counted under, such as <c>"trail-settings"</c>, through the
    /// <c>Trailblazor</c> meter: shown when it first renders, and used with the action <c>change</c> each time the
    /// user changes a property, and <c>search</c> each time the grid searches for new text (spaces around it don't
    /// count). Which property, its value and the search's text are never recorded.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IAnnouncer Announcer { get; set; } = default!;

    private ControlTelemetry Telemetry => _telemetry ??= new(Services, GetType());

    private string Id => field ??= $"tb-property-grid-{ElementIds.For(Services).Next()}";

    private static readonly Icon Chevron = BuiltInIcons.ChevronEnd with { MirrorsInRightToLeft = true };

    private static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(300);

    // The properties without a group come first, then each group in the order its first property comes.
    private IEnumerable<IGrouping<string?, PropertyGridField>> Groups => Shown(_fields, nested: false, Searching)
        .GroupBy(property => property.Group).OrderBy(group => group.Key is null ? 0 : 1);

    private string Searched => _search.Trim();

    private bool Searching => Searchable && Searched.Length > 0;

    private string SearchLabel => Labels.Search ?? Localizer[TbStrings.PropertyGridSearch];

    private string NoResultsText => Labels.NoResults ?? Localizer[TbStrings.SelectNoResults];

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Label))
        {
            throw new InvalidOperationException($"{nameof(TbPropertyGrid<TModel>)} needs a {nameof(Label)}, which "
                + "names it for screen readers.");
        }

        _fields = Fields ?? (Model is null
            ? throw new InvalidOperationException($"{nameof(TbPropertyGrid<TModel>)} needs a {nameof(Model)} or "
                + $"{nameof(Fields)}.")
            : PropertyGridField.For(Model));
    }

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender) => Telemetry.Rendered(TelemetryName);

    private async Task ChangeAsync(PropertyGridField field, string label, object? value)
    {
        if (ErrorOf(field, label, value) is { } message)
        {
            _refused[field.Name] = new(value, message, label, field.Get(), field.Owner?.Invoke());
            return;
        }

        // Going back to the value the property kept changes nothing.
        if (_refused.Remove(field.Name, out var refused) && Equals(refused.Kept, value))
        {
            return;
        }

        await SetAsync(field, value);
        await CheckRefusedAsync();
    }

    private Task SetAsync(PropertyGridField field, object? value)
    {
        field.Set?.Invoke(value);
        Telemetry.Used(TelemetryName, "change");
        return OnChange.InvokeAsync(field);
    }

    // A change can settle what was wrong with another value, such as an end that came before the start.
    private async Task CheckRefusedAsync()
    {
        foreach (var field in WithNested(_fields).Where(field => _refused.ContainsKey(field.Name)).ToList())
        {
            // The user has since replaced a value whose editor holds text it couldn't read.
            if (RefusedFor(field, readOnly: false) is not { } refused
                || _editors.GetValueOrDefault(field.Name)?.HasParseError == true)
            {
                continue;
            }

            if (ErrorOf(field, refused.Label, refused.Value) is { } message)
            {
                _refused[field.Name] = refused with { Message = message };
            }
            else
            {
                _refused.Remove(field.Name);
                await SetAsync(field, refused.Value);
            }
        }
    }

    private static IEnumerable<PropertyGridField> WithNested(IEnumerable<PropertyGridField> fields) =>
        fields.SelectMany(field => IsObject(field) ? WithNested(field.Fields!) : [field]);

    // Why the property can't take a value, if it can't.
    private string? ErrorOf(PropertyGridField field, string label, object? value) =>
        field.Required && (value is null || (value is string text && string.IsNullOrWhiteSpace(text)))
            ? field.RequiredMessageFor(label)
                ?? string.Format(CultureInfo.CurrentCulture, Localizer[TbStrings.FieldRequired], label)
            : field.ErrorOf(value, label);

    // A refused value gives way once the app sets the property itself or the field turns to another object.
    private RefusedValue? RefusedFor(PropertyGridField field, bool readOnly)
    {
        if (_refused.TryGetValue(field.Name, out var refused) && (readOnly || !Equals(refused.Kept, field.Get())
            || !ReferenceEquals(refused.Owner, field.Owner?.Invoke())))
        {
            _refused.Remove(field.Name);
            return null;
        }

        return refused;
    }

    // A value the user set that failed its check, the one the property kept, and the object it belongs to.
    private sealed record RefusedValue(object? Value, string Message, string Label, object? Kept, object? Owner);

    // A null object has no properties to show, so it shows as an empty value.
    private static bool IsObject(PropertyGridField field) =>
        field is { Fields: not null, EditorTemplate: null } && field.Get() is not null;

    private string ObjectId(PropertyGridField field) => _objectIds.TryGetValue(field.Name, out var id) ? id
        : _objectIds[field.Name] = $"{Id}-{_objectIds.Count}";

    // A search opens each object holding a match; a button pressed during it overrides that until the text changes,
    // so clearing the box restores the objects as they were.
    private bool IsOpen(PropertyGridField field) => Searching
        ? (_openWhileSearching.TryGetValue(field.Name, out var open) ? open
            : _open.Contains(field.Name) || HoldsMatch(field))
        : _open.Contains(field.Name);

    private void Toggle(PropertyGridField field)
    {
        if (!Searching)
        {
            if (!_open.Remove(field.Name))
            {
                _open.Add(field.Name);
            }

            return;
        }

        _openWhileSearching[field.Name] = !IsOpen(field);
    }

    private void Search(string? text)
    {
        var before = Searched;
        _search = text ?? "";
        if (Searched == before)
        {
            return;
        }

        _openWhileSearching.Clear();
        Telemetry.Used(TelemetryName, "search");
        if (Searching)
        {
            var count = MatchCount(_fields, nested: false);
            Announcer.Polite(count == 0 ? NoResultsText
                : string.Format(CultureInfo.CurrentCulture, Labels.Results ?? Localizer[TbStrings.SelectResults],
                    count));
        }
    }

    private bool Matches(PropertyGridField field, bool nested) => TextFold.Contains(field.LabelText(nested), Searched);

    private bool HoldsMatch(PropertyGridField field) =>
        IsObject(field) && field.Fields!.Any(inner => Matches(inner, nested: true) || HoldsMatch(inner));

    // While filtering, the fields that match or hold a match; an object whose own label matches stops the filtering
    // inside it.
    private IEnumerable<PropertyGridField> Shown(IEnumerable<PropertyGridField> fields, bool nested, bool filtering) =>
        filtering ? fields.Where(field => Matches(field, nested) || HoldsMatch(field)) : fields;

    private int MatchCount(IEnumerable<PropertyGridField> fields, bool nested) => fields.Sum(field =>
        (Matches(field, nested) ? 1 : 0) + (IsObject(field) ? MatchCount(field.Fields!, nested: true) : 0));

    private void AddEditor(RenderTreeBuilder builder, PropertyGridField field, bool nested)
    {
        var label = field.LabelText(nested);
        var readOnly = ReadOnly || field.Set is null;
        var refused = RefusedFor(field, readOnly);
        Func<object?> get = refused is null ? field.Get : () => refused.Value;
        if (field.EditorTemplate is { } template)
        {
            // Raised as an event of the grid's, so it renders again and the template gets the new value or its error.
            var change = EventCallback.Factory.Create<object?>(this, value => ChangeAsync(field, label, value));
            builder.AddContent(0, template(new PropertyEditorContext(field.Name, get(), label, field.Description,
                readOnly, refused?.Message, readOnly ? _ => Task.CompletedTask : change.InvokeAsync)));
            return;
        }

        new PropertyEditor(field, label, field.Description, readOnly, get, value => ChangeAsync(field, label, value),
            Localizer)
        {
            Error = refused?.Message,
            OnField = editor => _editors[field.Name] = editor,
            Labels = Labels,
        }.Add(builder, this);
    }
}
