using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;

namespace Trailblazor;

/// <summary>What every Trailblazor form field shares: <c>@bind-Value</c>, a label, helper text and validation
/// messages, inside or outside an <see cref="EditForm"/>. An <c>id</c> given to a field names its control, such as the
/// input of a text field or the box of a checkbox, as on a native input; its other attributes go on the field's root.
/// A field with two controls, such as a range, keeps the <c>id</c> on its root, as do checkbox and radio groups.
/// </summary>
public abstract partial class TbFieldBase<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue>
    : TbComponentBase, IFormField, IDisposable
{
    private readonly List<string> _messages = [];
    // The bound property's [Required], for its message; _modelRequired is the same one where it makes the field required.
    private RequiredAttribute? _requiredAttribute;
    private RequiredAttribute? _modelRequired;
    // What a validator says for the model's [Required], in its own words and in the app's; the field shows RequiredText
    // in their place.
    private string[] _modelRequiredCopies = [];
    private EditContext? _editContext;
    private ValidationMessageStore? _messageStore;
    private FieldIdentifier? _field;
    private ControlTelemetry? _telemetry;
    private string[]? _parseErrors;
    // Counts the commits the field has finished handling, whether it took a new value, kept the same one or refused
    // the text, so a test can wait until its own lands. Updates while typing don't count: leaving the field commits.
    private int _commits;

    private protected int Commits => _commits;

    // A field with a commit event of its own, as a slider's thumb has when let go, counts that one too.
    private protected void CountCommit() => _commits++;
    // The change a typed update is still delivering, which the commit on leaving the field waits for before it counts.
    private Task _typedChange = Task.CompletedTask;
    private string? _unparsedText;
    private TValue? _valueAtParseError;
    private string? _typedText;
    private TValue? _typedValue;
    private TValue? _lastValue;
    private TValue? _valueToResetTo;
    // The Value the parent last gave, if it gave one, which the field goes back to when ValueChanged leaves it alone.
    private TValue? _givenValue;
    private bool _isGivenValue;
    // Whether the parent has given that Value again since the user's edit.
    private bool _givenAgain;
    // How many ValueChanged calls are still running.
    private int _delivering;
    // Whether the app may still be answering the user's last edit, so a new Value is its answer.
    private bool _edited;
    // Whether the field has drawn since ValueChanged last ran. A server holds renders back on a slow connection.
    private bool _drawn;
    // The value before the user's ongoing edit, such as typing in a field that updates as they type, which counts as
    // one change once committed.
    private bool _editing;
    private TValue? _editedFrom;
    private string? _inputName;
    private string? _shownError;

    // Each message this field announced and the errors it named, so the message is withdrawn once any is fixed.
    private readonly List<(AnnouncementHandle Handle, List<string> Errors)> _announced = [];
    private TbForm? _form;
    private InPlaceEditorFields? _editorFields;
    private bool _ownDisabled;
    private bool _ownReadOnly;
    private bool _disposed;
    private CancellationTokenSource? _checking;
    private Task _check = Task.CompletedTask;
    // Whether the bound property has an annotation that can wait, which only .NET 11 has.
    private bool _hasAsyncAnnotation;
    // Completes once the async annotations checking the property finish; null while none run.
    private TaskCompletionSource? _annotationsDone;
    // The value they are checking, and the errors from before they answer when it's the user's edit, so only new ones
    // are read out.
    private (TValue? Value, List<string>? Before) _annotating;
    // The value they last finished checking, and whether it passed.
    private (TValue? Value, bool Passed)? _annotated;
    private TValue? _checkingValue;
    private bool _answered;
    // What ValidationAsync last found, and the value it checked; Messages is null when the check threw.
    private (TValue? Value, List<string>? Messages)? _checked;
    // Whether the field has been checked since its value was given or its messages were hidden.
    private bool _validated;
    // A check that a form's validation starts says nothing aloud, as the rest of that validation doesn't.
    private bool _validationRequested;
    private FieldValidationStatus _reportedStatus;
    private int _statusChanges;
    // Whether the user's edit started the checks that run now, rather than a form that validates.
    private bool _checksEdit;
    private IReadOnlyDictionary<string, object>? _controlAttributes;

    /// <summary>The field's value.</summary>
    [Parameter]
    public TValue? Value { get; set; }

    /// <summary>Raised, and awaited, when the user changes the value. If the handler leaves <see cref="Value"/> as it
    /// was, as when it refuses the change, the field goes back to it. Setting <see cref="Value"/> never raises it, and
    /// neither does the user choosing a value that <c>Equals</c> the current one, unless the field was showing text it
    /// couldn't read.</summary>
    [Parameter]
    public EventCallback<TValue> ValueChanged { get; set; }

    /// <summary>The bound property, supplied by <c>@bind-Value</c>. It ties the field to its validation messages in
    /// an <see cref="EditForm"/> and names the input for static-SSR form posts.</summary>
    [Parameter]
    public Expression<Func<TValue>>? ValueExpression { get; set; }

    /// <summary>The field's visible label, which is also its accessible name.</summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>A hint shown under the field and read by screen readers with it.</summary>
    [Parameter]
    public string? HelperText { get; set; }

    /// <summary>Content shown instead of <see cref="HelperText"/>, such as a hint with a link. Screen readers read its
    /// text with the field.</summary>
    [Parameter]
    public RenderFragment? HelperContent { get; set; }

    /// <summary>Text an info button beside the label shows, explaining the field. Line breaks are kept. It needs a
    /// <see cref="Label"/>, which also names the button; the field's own name is still just the label. It stays in the
    /// page while the button's popover is closed.</summary>
    [Parameter]
    public string? Info { get; set; }

    /// <summary>Content the info button shows instead of <see cref="Info"/>, such as a link to more help. It stays in
    /// the page while the button's popover is closed.</summary>
    [Parameter]
    public RenderFragment? InfoContent { get; set; }

    /// <summary>The info button's name, with <c>{0}</c> for <see cref="Label"/>. Defaults to the app's text for
    /// <see cref="TbStrings.LabelInfo"/>, "Information about {0}" in English.</summary>
    [Parameter]
    public string? InfoButtonLabel { get; set; }

    /// <summary>Turns the field off: it can't be focused or changed, and it isn't posted with its form. A
    /// <see cref="TbForm"/> with <see cref="TbForm.Disabled"/> turns it off too.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Lets the user focus the field and read or copy its value, but not change it. Unlike
    /// <see cref="Disabled"/>, the value still posts with its form. A file upload, whose input can't be read only,
    /// turns its picker off instead. A <see cref="TbForm"/> with <see cref="TbForm.ReadOnly"/> makes it read only too.
    /// </summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Marks the field as required: screen readers hear it, the label shows a marker, and an empty value
    /// shows <see cref="RequiredMessage"/> once the user changes the field, its form validates or, with
    /// <see cref="ValidateOn.Blur"/>, the user leaves the field. A disabled or read-only field isn't checked, since the
    /// user can't fill it in. A bound property with <see cref="RequiredAttribute"/> marks the field the same way when
    /// the attribute rejects the value a cleared field holds, as it does for text or a nullable value but not for a
    /// list. While the field shows its required message, it shows no other, such as the same message from a
    /// <c>DataAnnotationsValidator</c>.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>The message for a <see cref="Required"/> field left empty, or for an emptied number or duration field
    /// whose type isn't nullable. Defaults to the bound property's <see cref="RequiredAttribute"/> message when it sets
    /// one, or else the app's text for <see cref="TbStrings.FieldRequired"/>, "{label} is required." in English.
    /// </summary>
    [Parameter]
    public string? RequiredMessage { get; set; }

    /// <summary>Shows the field as invalid, with its styling and <c>aria-invalid</c>, without a message of its own,
    /// as when a summary elsewhere lists the form's errors. Unlike <see cref="Error"/>, it doesn't keep a form from
    /// submitting.</summary>
    [Parameter]
    public bool Invalid { get; set; }

    /// <summary>An error from the parent, such as one the server returned. It shows and is announced with the field's
    /// own messages, and keeps the form from submitting until the parent clears it. Line breaks are kept.</summary>
    [Parameter]
    public string? Error { get; set; }

    /// <summary>Checks a new value and returns its error messages, if any. It runs when the value changes, when
    /// the surrounding <see cref="EditForm"/> validates, and with <see cref="ValidateOn.Blur"/> when the user leaves the
    /// field, but not while the field shows <see cref="RequiredMessage"/>, so that message is the only one then.
    /// </summary>
    [Parameter]
    public Func<TValue?, IEnumerable<string>>? Validation { get; set; }

    /// <summary>Checks a value with a slow call, such as asking the server whether a name is already taken, and
    /// returns its error messages, if any. It runs once <see cref="Validation"/> and the field's own checks pass. A
    /// newer value cancels the check still running by canceling its token. <see cref="TbForm.ValidateAsync()"/> and a
    /// submit wait for it. A value that passes isn't checked again until it changes, the form's messages are reset, or
    /// <see cref="TbForm.ValidateAsync(bool)"/> asks for a recheck. If the check fails or throws, the next submit runs
    /// it again.</summary>
    [Parameter]
    public Func<TValue?, CancellationToken, Task<IEnumerable<string>>>? ValidationAsync { get; set; }

    /// <summary>Shows the field's validation status: a spinner and <see cref="CheckingMessage"/> under the field while
    /// <see cref="ValidationAsync"/> runs, with <c>aria-busy</c> on the input; a check mark and
    /// <see cref="ValidMessage"/> once that check passes; and an icon beside each error. On .NET 11, an
    /// <c>AsyncValidationAttribute</c> on the bound property counts as such a check. Defaults to the app's
    /// <see cref="FieldSettings.ShowValidationStatus"/>.</summary>
    [Parameter]
    public bool? ShowValidationStatus { get; set; }

    /// <summary>The text under the field while its <see cref="ValidationAsync"/> check, or on .NET 11 its property's
    /// <c>AsyncValidationAttribute</c>, runs, with <see cref="ShowValidationStatus"/>. It's read out once the check of
    /// an edit has run for the app's <see cref="BusySettings.ShowDelay"/>. Defaults to "Checking…".</summary>
    [Parameter]
    public string? CheckingMessage { get; set; }

    /// <summary>The text under the field once its <see cref="ValidationAsync"/> check, or on .NET 11 its property's
    /// <c>AsyncValidationAttribute</c>, passes, such as "That name is free.", with <see cref="ShowValidationStatus"/>.
    /// It's read out when it appears. Without it, only the check mark shows.</summary>
    [Parameter]
    public string? ValidMessage { get; set; }

    /// <summary>The validation status icons in place of the app's <see cref="FieldSettings.StatusIcons"/>; each one
    /// left null falls back to the app's.</summary>
    [Parameter]
    public FieldStatusIcons? StatusIcons { get; set; }

    /// <summary>Draws the checking and valid status in place of the built-in icon and text, with
    /// <see cref="ShowValidationStatus"/>. The input's <c>aria-describedby</c> includes what it draws.</summary>
    [Parameter]
    public RenderFragment<FieldValidationStatus>? StatusTemplate { get; set; }

    /// <summary>Raised when <see cref="ValidationStatus"/> changes, such as to turn off a submit button while a
    /// check runs. A field removed from the page goes back to <see cref="FieldValidationStatus.None"/>.</summary>
    [Parameter]
    public EventCallback<FieldValidationStatus> ValidationStatusChanged { get; set; }

    /// <summary>Where the field's validation stands: invalid while it shows an error, checking while its
    /// <see cref="ValidationAsync"/>, or on .NET 11 its property's <c>AsyncValidationAttribute</c>, runs, valid once
    /// that check has passed the field's current value, and none otherwise.</summary>
    public FieldValidationStatus ValidationStatus => ShowsInvalid ? FieldValidationStatus.Invalid
        : IsChecking || AnnotationsChecking || GridIsChecking ? FieldValidationStatus.Checking
        : ChecksPass ? FieldValidationStatus.Valid : FieldValidationStatus.None;

    /// <summary>Attributes for the input element itself, such as <c>name</c> or <c>data-*</c> ones. On a field with
    /// one input, the attributes only an input takes, <c>autocomplete</c>, <c>maxlength</c>, <c>minlength</c>,
    /// <c>pattern</c>, <c>inputmode</c>, <c>enterkeyhint</c>, <c>spellcheck</c> and <c>autocapitalize</c>, reach it
    /// when written on the field too; when one is set both ways, the value here wins.</summary>
    [Parameter]
    public IReadOnlyDictionary<string, object>? InputAttributes { get; set; }

    /// <summary>The control's accessible name when the field shows no <see cref="Label"/>, such as a search box marked
    /// only by an icon. It is read like a label but not shown; a visible <see cref="Label"/> is better where there is
    /// room.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Raised when focus moves into the field from outside it. Moves between the field's own parts, such as a
    /// range's two boxes, a select's filter or a group's items, don't count.</summary>
    [Parameter]
    public EventCallback<FocusEventArgs> OnFocus { get; set; }

    /// <summary>Raised when focus leaves the field for somewhere outside it, for example to check or save what was
    /// entered when the user moves on. Moves between the field's own parts don't count; a field placed in another
    /// field's slot counts as outside it.</summary>
    [Parameter]
    public EventCallback<FocusEventArgs> OnBlur { get; set; }

    /// <summary>Moves focus to the control when it appears, as the page loads or later, the way a dialog or a search
    /// page does with its first field, unless the user is typing in another field by then. It works on a static page
    /// too. In a dialog or focus scope it takes focus as that opens. Give it to one field at most.</summary>
    [Parameter]
    public bool AutoFocus { get; set; }

    /// <summary>A label this field's use is counted under, such as <c>"email"</c>, so the app can see how people use
    /// it through the <c>Trailblazor</c> meter: counted in <c>trailblazor.control.shown</c> when it first renders, in
    /// <c>trailblazor.field.invalid</c> each time its <see cref="TbForm"/> is submitted while it has an error, and in
    /// <c>trailblazor.control.used</c> with the action <c>change</c> each time the user commits a new value: a text box
    /// when it's left, or a single-line one when Enter is pressed, even with <c>UpdateOnInput</c>; an editor when focus
    /// leaves it; a slider when it's let go; and a picker or checkbox with each change. A field with actions of its
    /// own, such as a tag input's <c>add</c> and <c>remove</c>, counts those instead. A value set by the app's code
    /// isn't counted. A field that calls the app's code, such
    /// as an autocomplete's search, a tree select's lazy load, a file upload or a rich text editor's image upload,
    /// counts a call that fails in <c>trailblazor.control.failed</c>, runs each call in a span from the
    /// <c>Trailblazor</c> source and times it in <c>trailblazor.load.duration</c>. Its value is never recorded. It
    /// names what the field holds, never the user.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [CascadingParameter]
    private EditContext? CascadedEditContext { get; set; }

    [CascadingParameter]
    private TbForm? Form { get; set; }

    [CascadingParameter]
    private InPlaceEditorFields? EditorFields { get; set; }

    [CascadingParameter(Name = TbForm.HiddenMarkersCascade)]
    private bool MarkersHidden { get; set; }

    [CascadingParameter]
    private FormMappingContext? MappingContext { get; set; }

    // The model property whose messages this field shows when its value can't bind to it, as with an enum's select in
    // TbModelFields.
    [CascadingParameter(Name = PropertyEditor.ReportsForCascade)]
    private FieldIdentifier? ReportsFor { get; set; }

    // Whether Error is about the value it was given with, as in a property grid, and so not about text that isn't one.
    [CascadingParameter(Name = PropertyEditor.ErrorsAreAboutValuesCascade)]
    private bool ErrorIsAboutValue { get; set; }

    // Whether the grid around the field is waiting for .NET 11's async annotations on the value. The app can't turn on
    // the status of a field the grid draws, so it shows either way.
    [CascadingParameter(Name = PropertyEditor.IsCheckingCascade)]
    private EditCheck? GridCheck { get; set; }

    private bool GridIsChecking => GridCheck is not null;

    [Inject]
    private protected IAnnouncer Announcer { get; set; } = default!;

    [Inject]
    private protected ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private protected IServiceProvider Services { get; set; } = default!;

    [Inject]
    private IOptions<TrailblazorOptions> Options { get; set; } = default!;

    [CascadingParameter]
    private FieldHost? Host { get; set; }

    [CascadingParameter]
    private TbFocusScope? FocusScope { get; set; }

    private protected ControlTelemetry Telemetry => _telemetry ??= new(Services, GetType());

    private protected string FieldId => field ??= $"tb-field-{ElementIds.For(Services).Next()}";

    /// <summary>The id for the field's input, which the label's <c>for</c> names. It's the <c>id</c> given to the
    /// field, so styles, scripts and tests that use it reach the input, or one the field makes when none is given.</summary>
    protected string InputId => IdOfControl ?? $"{FieldId}-input";

    // A field with two controls, such as a range, keeps an id on its root. Groups do too, since their roots don't use
    // RootAttributes.
    private protected virtual bool IdNamesControl => true;

    // Whether smart paste can fill the field from text alone: yes for a value written as text, such as words, a
    // number, a date, a yes or no, or a tag input's tags; no for a field that picks from a range, which the model
    // can't see.
    private protected virtual bool Pastable => false;

    // The options smart paste can choose, each with the text the model names it by, for a field that picks from
    // options; null for any other field. Disabled options stay out, and an option whose text isn't known has none.
    private protected virtual IEnumerable<(string? Text, object? Value)>? PasteChoices => null;

    // Whether smart paste gives the field several values at once: several of the PasteChoices, or several texts.
    private protected virtual bool PastesSeveral => false;

    // The value once smart paste has chosen the options with these values, out of all those it offered.
    private protected virtual TValue? ChoosePasted(IReadOnlyList<object?> named, IReadOnlyList<object?> offered) =>
        (TValue?)named[0];

    // Takes the model's text, written in the invariant culture (such as 2026-11-17 and 1234.5), the way the field
    // takes typed text, so its limits, such as a date picker's Min, apply. False when the field refuses it.
    private protected virtual bool TryTakePasted(string text, out TValue? taken)
    {
        taken = default;
        return TryReadPasted(text, out var value) && TryParse(FormatValue(value), out taken, out _);
    }

    private protected static bool TryReadPasted(string text, out TValue? value)
    {
        // A date-time keeps the time as written, whatever offset follows it; BindConverter would convert it to local time.
        if ((Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue)) == typeof(DateTime)
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var read))
        {
            value = (TValue)(object)read.DateTime;
            return true;
        }

        return BindConverter.TryConvertTo(text, CultureInfo.InvariantCulture, out value);
    }

    private string? IdOfControl => IdNamesControl ? GivenId : null;

    // Attributes only an input takes, which people write on the field itself; a field with one control passes them on.
    private static readonly HashSet<string> InputOnly = new(StringComparer.OrdinalIgnoreCase)
    {
        "autocomplete", "maxlength", "minlength", "pattern", "inputmode", "enterkeyhint", "spellcheck", "autocapitalize",
    };

    // The root's attributes, less an id that names the control and the attributes the control takes.
    private protected IReadOnlyDictionary<string, object>? RootAttributes
    {
        get
        {
            var attributes = IdOfControl is null ? AdditionalAttributes : AttributesWithoutId;
            return WithStates(WithFocusEvents(IdNamesControl && attributes?.Keys.Any(InputOnly.Contains) == true
                ? attributes.Where(attribute => !InputOnly.Contains(attribute.Key)).ToDictionary() : attributes));
        }
    }

    // A group's root keeps its id, since its items each have their own, and carries the group's autofocus.
    private protected IReadOnlyDictionary<string, object>? GroupRootAttributes =>
        WithStates(WithFocusEvents(AutoFocus ? WithAutofocus(AdditionalAttributes) : AdditionalAttributes));

    // A field with two boxes names each from the id it's given, which its root keeps, or from one of its own.
    private protected string BoxesId => GivenId ?? InputId;

    private protected string LabelId => $"{FieldId}-label";

    // An AriaLabel is drawn as a label only screen readers see, so every part named by the label is named by it too.
    private protected string? ShownLabel => Label ?? AriaLabel;

    private protected bool HasInfo => Info is not null || InfoContent is not null;

    private protected RenderFragment? InfoButton => HasInfo
        ? LabelInfo.Render(string.Format(CultureInfo.CurrentCulture, InfoButtonLabel ?? Localizer[TbStrings.LabelInfo],
            Label), Info, InfoContent)
        : null;

    // With an info button, the label and button share a row, and a long label wraps instead of pushing the button down.
    private protected RenderFragment WithInfo(RenderFragment label) => builder =>
    {
        if (!HasInfo)
        {
            builder.AddContent(0, label);
            return;
        }

        builder.OpenElement(1, "div");
        builder.AddAttribute(2, "class", "tb-field__label-row");
        builder.AddContent(3, label);
        builder.AddContent(4, InfoButton);
        builder.CloseElement();
    };

    private protected string? LabelHiddenClass => Label is null && AriaLabel is not null ? "tb-visually-hidden" : null;

    // A clear button is described by the field's label, so a screen reader says which field it clears; its name stays
    // "Clear", since a name holding the label would also match a test looking the field up by its label.
    private protected string? ClearDescribedBy => ShownLabel is null ? null : LabelId;

    // The autofocus mark is what the library's autofocus script, dialogs and focus scopes look for. It isn't the native
    // autofocus, which browsers act on even where a closed dialog or a focus scope should place focus. A field with
    // several controls marks one itself: a group its root, a range its first part.
    /// <summary>The attributes for the field's input: <see cref="InputAttributes"/>; any attributes only an input
    /// takes, such as <c>autocomplete</c>, that are written on the field; the mark <see cref="AutoFocus"/> needs;
    /// and <c>aria-busy</c> while a check runs with <see cref="ShowValidationStatus"/>, or while a grid around the
    /// field waits for a .NET 11 async annotation. Spread them on the input before its own attributes.</summary>
    protected IReadOnlyDictionary<string, object>? ControlAttributes
    {
        get
        {
            // A field an app wrote may draw its own root.
            _drawn = true;
            return ShownStatus is FieldValidationStatus.Checking
                ? new Dictionary<string, object>(_controlAttributes ?? new Dictionary<string, object>())
                {
                    ["aria-busy"] = "true",
                }
                : _controlAttributes;
        }
    }

    private protected string? AutoFocusMark => AutoFocus ? "" : null;

    // A label's for attribute works only on form controls; other inputs name themselves with aria-labelledby.
    private protected virtual bool LabelTargetsInput => true;

    // A field drawn in a box adds its look and size.
    private protected virtual string? FieldModifiers => null;

    // What a field shows under its helper text and messages, such as a text field's counter.
    private protected virtual RenderFragment? AfterMessages => null;

    private bool HasHelper => HelperText is not null || HelperContent is not null;

    private protected string HelperId => $"{FieldId}-helper";

    private protected string ErrorId => $"{FieldId}-error";

    private protected string StatusId => $"{FieldId}-status";

    private protected bool ShowsStatus => ShowValidationStatus ?? FieldSettings.ShowValidationStatus;

    private protected FieldSettings FieldSettings => Options.Value.Fields;

    private bool ValidatesOnBlur => (Form?.ValidateOn ?? FieldSettings.ValidateOn) == ValidateOn.Blur;

    // The status shown under the field: checking or valid, while the field shows its status.
    private protected FieldValidationStatus? ShownStatus => (ShowsStatus || GridIsChecking)
        && ValidationStatus is FieldValidationStatus.Checking or FieldValidationStatus.Valid ? ValidationStatus : null;

    // No checking icon means the built-in spinner.
    private protected Icon? StatusIcon(FieldValidationStatus status) => status == FieldValidationStatus.Checking
        ? StatusIcons?.Checking ?? FieldSettings.StatusIcons.Checking
        : StatusIcons?.Valid ?? FieldSettings.StatusIcons.Valid ?? BuiltInIcons.Check;

    private protected Icon ErrorIcon => StatusIcons?.Invalid ?? FieldSettings.StatusIcons.Invalid ?? BuiltInIcons.Error;

    private protected string? StatusText(FieldValidationStatus status) => status == FieldValidationStatus.Checking
        ? CheckingMessage ?? Localizer[TbStrings.FieldChecking] : ValidMessage;

    private protected string RequiredId => $"{FieldId}-required";

    /// <summary>The ids in <paramref name="describedBy"/>, followed by the id of <see cref="RequiredDescription"/>
    /// while the field is required.</summary>
    /// <param name="describedBy">The ids the input is described by otherwise, such as
    /// <see cref="InputDescribedBy"/>.</param>
    protected string? DescribedWithRequired(string? describedBy) =>
        !IsRequired ? describedBy : describedBy is null ? RequiredId : $"{describedBy} {RequiredId}";

    // A name the consumer gives wins, as on Blazor's own inputs.
    private protected object? InputNameAttribute => InputAttributes?.GetValueOrDefault("name") ?? _inputName;

    // The app's own autocomplete value, such as "bday", or else the field's default.
    private protected object AutocompleteOr(string token) =>
        _controlAttributes?.GetValueOrDefault("autocomplete") ?? token;

    /// <summary>The <c>name</c> for the field's input, so a static form posts its value: the <c>name</c> in
    /// <see cref="InputAttributes"/>, or else the path of the property bound with <c>@bind-Value</c>, such as
    /// <c>Model.Name</c> or <c>Model.Stops[0].Name</c>.</summary>
    protected string? InputName => InputNameAttribute?.ToString();

    // Radios group by their shared name; only a static form post needs that name to be the bound field path.
    private protected string RadioGroupName => (RendererInfo.IsInteractive
        ? InputAttributes?.GetValueOrDefault("name")?.ToString()
        : InputNameAttribute?.ToString()) ?? FieldId;

    /// <summary>The ids for the input's <c>aria-describedby</c>: the helper text, the validation status and the
    /// messages while each shows, then any <c>aria-describedby</c> in <see cref="InputAttributes"/>. Null when there
    /// are none.</summary>
    protected string? InputDescribedBy => InputDescribedByLeavingOut(null);

    // The input's ids, leaving out a message about another input, such as the other box of a range.
    private protected string? InputDescribedByLeavingOut(string? message) =>
        (DescribedByLeavingOut(message), InputAttributes?.GetValueOrDefault("aria-describedby")) switch
        {
            (null, var theirs) => theirs as string,
            (var ours, string theirs) => $"{ours} {theirs}",
            (var ours, _) => ours,
        };

    // Typing that has updated the value stays as typed until the field commits it, unless the value has moved on.
    private protected string? Text => _unparsedText
        ?? (_typedText is not null && EqualityComparer<TValue>.Default.Equals(Value, _typedValue) ? _typedText
            : FormatValue(Value));

    private protected bool HasParseError => _parseErrors is not null;

    bool IFormField.HasParseError => HasParseError;

    FieldIdentifier? IFormField.Field => _field;

    // Inside an EditForm the context holds every validator's messages for this field, including ours. While the field
    // shows its required message it shows only its own, so a model's [Required] or [EmailAddress] doesn't add another.
    private protected IReadOnlyList<string> Errors =>
        _messageStore is null || ShowsRequiredMessage ? OwnMessages
            : [.. _editContext!.GetValidationMessages(_field!.Value).Select(ShownAs).Distinct()];

    // A validator's [Required] message shows as the field's own, even when the field skipped its own check.
    private string ShownAs(string message) => _modelRequiredCopies.Contains(message) ? RequiredText
        : FieldSettings.Reworded(_field!.Value, message);

    // What a script can check on the input the field posts from a static page.
    private protected virtual InputChecks InputChecks => InputChecks.None;

    // What .NET 11's script checks before a static form posts, or null when only the server checks the field.
    private BrowserCheck? BrowserCheck => InputChecks != InputChecks.None && Form?.ChecksInBrowser == true
        && _field is { } bound && InputName is { } name
            ? new(bound, name, IsRequired && !CantChange && !ReadOnly ? RequiredText : null,
                InputChecks == InputChecks.Annotations ? ShownAs : null)
            : null;

    // FormBrowserCheck is internal, so Razor can't name it.
    private RenderFragment CheckedInBrowser(BrowserCheck check, RenderFragment place) => builder =>
    {
        builder.OpenComponent<FormBrowserCheck>(0);
        builder.AddComponentParameter(1, nameof(FormBrowserCheck.Form), Form);
        builder.AddComponentParameter(2, nameof(FormBrowserCheck.Check), check);
        builder.AddComponentParameter(3, nameof(FormBrowserCheck.ChildContent), place);
        builder.CloseComponent();
    };

    // Once the field has checked itself while empty and required, its messages hold the required one.
    private bool ShowsRequiredMessage => MissesRequired && _messages.Count > 0;

    private List<string> OwnMessages => ParentError is null || _messages.Contains(ParentError) ? _messages
        : [ParentError, .. _messages];

    /// <summary>Whether the field shows as invalid: it has a message to show, or the parent set
    /// <see cref="Invalid"/>. Set <c>aria-invalid="true"</c> on the input while this is true.</summary>
    protected bool ShowsInvalid => Errors.Count > 0 || Invalid;

    // What counts as no value for Required: null, blank text or an empty list.
    private protected virtual bool IsMissing(TValue? value) => value switch
    {
        null => true,
        string text => string.IsNullOrWhiteSpace(text),
        System.Collections.IEnumerable items => !items.GetEnumerator().MoveNext(),
        _ => false,
    };

    /// <summary>Whether the field is required, through <see cref="Required"/> or a <see cref="RequiredAttribute"/> on
    /// its bound property, as <see cref="Required"/> describes. Set <c>aria-required="true"</c> on the input, where its
    /// role allows, while this is true.</summary>
    protected bool IsRequired => Required || ModelRequires;

    private protected bool ModelRequires => _modelRequired is not null;

    // A list field clears to an empty list, which [Required] accepts; one that clears to null overrides this.
    private protected virtual bool ClearsToEmptyList =>
        typeof(TValue) != typeof(string) && typeof(System.Collections.IEnumerable).IsAssignableFrom(typeof(TValue));

    private protected object? AriaRequired => IsRequired ? "true" : InputAttributes?.GetValueOrDefault("aria-required");

    // A field the user can't change isn't asked of them, as the browser's own validation skips one.
    // The model's [Required] judges a value as the model does, so it never fails a false or a zero. It accepts an empty
    // list, but a field that clears to null can start with one, and it's still missing its value then.
    private bool MissesRequired => !CantChange && !ReadOnly && _parseErrors is null
        && ((Required && IsMissing(Value)) || _modelRequired?.IsValid(Value) == false
            || (ModelRequires && Value is System.Collections.ICollection && IsMissing(Value)));

    // A [Required] that sets its own message keeps it; the default one gives way to the app's text.
    private protected string RequiredText => RequiredMessage
        ?? (_requiredAttribute is { ErrorMessage: not null } or { ErrorMessageResourceType: not null }
            ? _requiredAttribute.FormatErrorMessage(ShownLabel ?? Localizer[TbStrings.FieldUnnamed])
            : Message(TbStrings.FieldRequired));

    // What's wrong with a value however it arrived (typed, posted or set by code), such as a number past a limit.
    private protected virtual string? ValueError(TValue? value) => null;

    private string? ValueProblem => CantChange || ReadOnly || _parseErrors is not null ? null : ValueError(Value);

    // Disabled, or held to one value some other way, such as a slider whose Min equals its Max.
    private protected virtual bool CantChange => Disabled;

    // A blank error from the parent is no error, so it doesn't mark the field invalid.
    private string? ParentError =>
        string.IsNullOrWhiteSpace(Error) || (ErrorIsAboutValue && _parseErrors is not null) ? null : Error;

    private protected string? DescribedBy => DescribedByLeavingOut(null);

    private string MessageId(int index) => $"{ErrorId}-{index}";

    // With a message left out, the rest are named one by one instead of by the error's id.
    private string? DescribedByLeavingOut(string? message)
    {
        var errors = Errors;
        string?[] messages = message is null || !errors.Contains(message) ? [errors.Count == 0 ? null : ErrorId]
            : [.. errors.Select((error, index) => error == message ? null : MessageId(index))];
        return ClassNames.Joined([HasHelper ? HelperId : null, ShownStatus is null ? null : StatusId,
            .. messages], " ");
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (HasInfo && string.IsNullOrWhiteSpace(Label))
        {
            throw new InvalidOperationException(
                $"{NameInErrors(AriaLabel)} needs a {nameof(Label)} to show an info button.");
        }

        var control = InputAttributes;
        if (IdNamesControl && AdditionalAttributes?.Where(attribute => InputOnly.Contains(attribute.Key)).ToList() is
            { Count: > 0 } forwarded)
        {
            // HTML attribute names ignore case, and InputAttributes wins when an attribute is set both ways.
            var merged = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, value) in
                forwarded.Concat(InputAttributes ?? Enumerable.Empty<KeyValuePair<string, object>>()))
            {
                merged[name] = value;
            }

            control = merged;
        }

        _controlAttributes = AutoFocus ? WithAutofocus(control) : control;
        // A value the field didn't report itself came from the parent, and a form reset goes back to it unless it
        // answers the user's edit.
        var isNewValue = !SameValue(Value, _lastValue);
        if (!EqualityComparer<TValue>.Default.Equals(Value, _lastValue))
        {
            _lastValue = Value;
            _valueToResetTo = _edited ? _valueToResetTo : Value;
            _checking?.Cancel();
        }

        // A new value from the parent replaces text the user typed that didn't parse.
        if (_parseErrors is not null && !EqualityComparer<TValue>.Default.Equals(Value, _valueAtParseError))
        {
            _parseErrors = null;
            _unparsedText = null;
            _messages.Clear();
            _messageStore?.Clear();
            _editContext?.NotifyValidationStateChanged();
        }

        _inputName = FieldNames.From(ValueExpression);
        var member = (ValueExpression?.Body as MemberExpression)?.Member;
        _requiredAttribute = member?.GetCustomAttribute<RequiredAttribute>();
        // [Required] marks the field only where it rejects what a cleared field holds, so not a value type that is
        // never null, an empty list, or empty text it allows.
        _modelRequired = default(TValue) is null && !ClearsToEmptyList
            && _requiredAttribute is { AllowEmptyStrings: false } ? _requiredAttribute : null;
        _modelRequiredCopies = [];
        if (_requiredAttribute is not null)
        {
            var copies = AnnotationTexts.ValidatorNamesOf(member!)
                .Select(_requiredAttribute.FormatErrorMessage).ToList();
            FieldSettings.Localize(_requiredAttribute, member!);
            _modelRequiredCopies = _modelRequired is null ? []
                : [.. copies, _requiredAttribute.FormatErrorMessage(FieldSettings.NameOf(member!))];
        }

        // Only a form needs the identifier, and outside one an expression it can't parse must not throw. A field
        // without a binding names the property it's given through ReportsFor, or else itself, so the form still counts
        // its messages.
        FieldIdentifier? field = CascadedEditContext is null ? null
            : ValueExpression is not null ? FieldIdentifier.Create(ValueExpression)
            : ReportsFor ?? new FieldIdentifier(this, nameof(Value));
        if (!field.Equals(_field))
        {
            // A field rebound to another property, as in a list without @key, drops the old property's messages.
            _field = field;
            _parseErrors = null;
            _unparsedText = null;
            _validated = false;
            _messages.Clear();
            _messageStore?.Clear();
            _hasAsyncAnnotation = field is { } property && AsyncAnnotations.HasAsyncAnnotation(property);
            DropAnnotations();
        }

        // A static form post whose text didn't convert keeps the model's old value, so the field shows what was typed.
        // Only the model the error belongs to, inside a form that reports it, gets the text back. RendererInfo is read
        // last, since a test renderer that never sets it throws.
        if (MappingContext is { } mapping && _field is { } bound && !RendererInfo.IsInteractive
            && mapping.GetAllErrors().FirstOrDefault(error => ReferenceEquals(error.Container, bound.Model)
                && error.Name == bound.FieldName) is { AttemptedValue: { } attempted })
        {
            _unparsedText = attempted;
        }

        if (!ReferenceEquals(CascadedEditContext, _editContext))
        {
            DetachEditContext();
            _editContext = CascadedEditContext;
            if (_editContext is not null)
            {
                _editContext.OnValidationRequested += OnValidationRequested;
                _editContext.OnValidationStateChanged += OnValidationStateChanged;
            }
        }

        if (_editContext is null)
        {
            _messageStore?.Clear();
            _messageStore = null;
        }
        else
        {
            _messageStore ??= new ValidationMessageStore(_editContext);
            Store();
        }

        // While ValueChanged runs, the edit itself checks the value once it's done.
        if (isNewValue && _delivering == 0)
        {
            UpdateMessages();
        }

        // The parent's error usually arrives after a submit, so it's read out as soon as it shows.
        if (ParentError != _shownError)
        {
            _shownError = ParentError;
            _editContext?.NotifyValidationStateChanged();
            // The field may have read out a message with the same words, such as that it's required, a moment ago.
            if (_shownError is not null && !_announced.Any(announced => announced.Errors.Contains(_shownError)))
            {
                Announce(_shownError, [_shownError]);
            }
        }

        if (!ReferenceEquals(Form, _form))
        {
            _form?.Remove(this);
            _form = Form;
            _form?.Add(this);
        }

        if (!ReferenceEquals(EditorFields, _editorFields))
        {
            _editorFields?.Remove(this);
            _editorFields = EditorFields;
            _editorFields?.Add(this);
        }
    }

    // A value that answers the user's edit, such as one ValueChanged corrected, is checked as the edit was. Any other new
    // value drops the messages, which were about the old one.
    private void UpdateMessages()
    {
        var before = Errors.ToList();
        _validated = false;
        if (_edited)
        {
            Validate();
        }
        else if (_messages.Count > 0)
        {
            _messages.Clear();
            Store();
        }
        else
        {
            return;
        }

        _editContext?.NotifyValidationStateChanged();
        AnnounceNewErrors(before);
    }

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        var edit = Value;
        var given = parameters.TryGetValue<TValue>(nameof(Value), out var value);
        if (given)
        {
            _givenAgain = _edited && _isGivenValue && SameValue(value, _givenValue);
            (_givenValue, _isGivenValue) = (value, true);
        }

        // Keeps the field's own Disabled and ReadOnly so they can be combined with the form's again whenever the
        // form's change.
        if (parameters.TryGetValue<bool>(nameof(Disabled), out var disabled))
        {
            _ownDisabled = disabled;
        }

        if (parameters.TryGetValue<bool>(nameof(ReadOnly), out var readOnly))
        {
            _ownReadOnly = readOnly;
        }

        parameters.SetParameterProperties(this);
        CheckCallbacks(parameters);
        // The edit stays until ValueChanged has run and the edit has rendered: going back is then a change of its own,
        // so the browser follows it, even for a checkbox it has already checked.
        if (_givenAgain)
        {
            Value = edit;
        }

        Disabled = _ownDisabled || Form?.Disabled == true;
        ReadOnly = _ownReadOnly || Form?.ReadOnly == true || EditorFields?.ReadOnly == true;
        var set = base.SetParametersAsync(ParameterView.Empty);
        // Once ValueChanged has run, the first new value is the app's answer, and any after it is the app's own.
        if (given && !_givenAgain && _delivering == 0)
        {
            _edited = false;
        }

        return set;
    }

    /// <summary>Moves focus to the field's input, such as to the field to fix after a failed save.</summary>
    /// <param name="preventScroll">Whether to keep the page from scrolling the field into view.</param>
    public abstract ValueTask FocusAsync(bool preventScroll = false);

    // Blazor reads a static form's post in the invariant culture, so a static page writes its numbers and dates that
    // way. Text needs no culture, which also leaves RendererInfo unread where a test renderer never sets it.
    private protected CultureInfo CultureFor(Type type) =>
        typeof(IFormattable).IsAssignableFrom(Nullable.GetUnderlyingType(type) ?? type) && PostsInvariant
            ? CultureInfo.InvariantCulture : CultureInfo.CurrentCulture;

    private protected bool PostsInvariant => AssignedRenderMode is null && !RendererInfo.IsInteractive;

    /// <summary>Turns a value into the text the input shows.</summary>
    private protected virtual string? FormatValue(TValue? value) =>
        BindConverter.FormatValue(value, CultureFor(typeof(TValue)))?.ToString();

    /// <summary>Turns the input's text into a value, or explains why it can't.</summary>
    private protected virtual bool TryParse(string? text, out TValue? value, out string? error)
    {
        if (TryConvert(text, CultureFor(typeof(TValue)), out value))
        {
            error = null;
            return true;
        }

        error = Message(TbStrings.FieldInvalid);
        return false;
    }

    // A number, date or time is read in any script's digits.
    private protected static bool TryConvert(string? text, CultureInfo culture, out TValue? value)
    {
        var type = Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue);
        if (string.IsNullOrEmpty(text))
        {
            return BindConverter.TryConvertTo(text, culture, out value);
        }

        if (type == typeof(TimeOnly))
        {
            return Took(TimeList.TryRead(text, culture, out var time), time, out value);
        }

        if (type == typeof(DateTime))
        {
            return Took(CalendarDates.TryReadMoment(text, null, culture, out DateTime moment), moment, out value);
        }

        if (type == typeof(DateTimeOffset))
        {
            return Took(CalendarDates.TryReadMoment(text, null, culture, TimeZoneInfo.Local, out var instant), instant,
                out value);
        }

        if (type == typeof(DateOnly) || NumberTypes.IsNumber(type))
        {
            text = type == typeof(DateOnly) ? TypedText.Plain(text) : TypedText.PlainNumber(text, culture);
            culture = TypedText.Plain(culture);
        }

        return BindConverter.TryConvertTo(text, culture, out value);
    }

    private protected static bool Took(bool read, object date, out TValue? value)
    {
        value = read ? (TValue)date : default;
        return read;
    }

    // A message about the field: the key's text with the field's label, or a stand-in, first and then the args.
    private protected string Message(string key, params object?[] args) => FormatMessage(Localizer[key], args);

    // The same for a template the app may have given in place of the key's text.
    private protected string FormatMessage(string template, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, template, [ShownLabel ?? Localizer[TbStrings.FieldUnnamed], .. args]);

    // The same for a message whose words change with a count, which goes in {1} after the label.
    private protected string CountedMessage(string key, int count) => string.Format(CultureInfo.CurrentCulture,
        Localizer.Plural(key, count), ShownLabel ?? Localizer[TbStrings.FieldUnnamed], count);

    /// <summary>Takes a value the user gave the field: raises <see cref="ValueChanged"/>, checks the new value and
    /// reads out any new message, and tells the surrounding <see cref="EditForm"/> the field changed. With a
    /// <see cref="TelemetryName"/>, the change counts in <c>trailblazor.control.used</c> as <paramref name="edit"/>
    /// says. A value that <c>Equals</c> the current one raises nothing.</summary>
    /// <param name="value">The new value.</param>
    /// <param name="edit">Whether the user finished the change (<see cref="ValueEdit.Committed"/>), is still
    /// making it (<see cref="ValueEdit.Ongoing"/>), or made one that isn't counted as a change
    /// (<see cref="ValueEdit.Uncounted"/>).</param>
    protected Task SetValueAsync(TValue? value, ValueEdit edit = ValueEdit.Committed) =>
        SetValueAsync(value, null, edit);

    // Takes a value the app's code sets, which counts neither as a change nor as the user starting the form.
    private protected Task SetFromCodeAsync(TValue? value) =>
        SetValueAsync(value, null, ValueEdit.Uncounted, byUser: false);

    // Typed text, from a field that updates as the user types, stays with the value it was typed for.
    private async Task SetValueAsync(TValue? value, string? typedText, ValueEdit edit, bool byUser = true)
    {
        CountChange(value, edit);
        (_typedText, _typedValue) = (typedText, value);
        if (_parseErrors is null && EqualityComparer<TValue>.Default.Equals(value, Value))
        {
            if (typedText is null)
            {
                await _typedChange;
                CountWhenReported();
            }

            return;
        }

        var before = Errors.ToList();
        _parseErrors = null;
        _unparsedText = null;
        _lastValue = Value = value;
        _edited = true;
        if (byUser)
        {
            _form?.CountStart();
        }

        var change = _form is null ? ChangeAsync(value) : _form.EditAsync(() => ChangeAsync(value));
        if (typedText is not null)
        {
            _typedChange = change;
        }

        await change;
        if (typedText is null)
        {
            CountWhenReported();
        }

        if (!_disposed)
        {
            AnnounceNewErrors(before);
            if (IsRefused)
            {
                StateHasChanged();
            }
        }
    }

    // Whether the parent gives the field its value and hasn't given the one it shows.
    private bool ShowsAnotherValue => _isGivenValue && !EqualityComparer<TValue>.Default.Equals(Value, _givenValue);

    // Whether that value is refused, once everything has rendered: the parent gave its own again, or had no need to,
    // since Blazor leaves a component alone when none of its parameters change. A ValueExpression, as @bind sets, always
    // changes.
    private bool IsRefused => ShowsAnotherValue && (_givenAgain
        || (ValueExpression is null && CallbackReceiver?.GetValue(ValueChanged) is IComponent));

    // The component that handles ValueChanged, which renders afterward. A handler that isn't a component's, such as a
    // test's, has none, so nothing would give the field its new value. Blazor doesn't make the receiver public.
    private static readonly FieldInfo? CallbackReceiver = typeof(EventCallback<TValue>)
        .GetField("Receiver", BindingFlags.Instance | BindingFlags.NonPublic);

    private async Task RaiseValueChangedAsync(TValue? value)
    {
        _delivering++;
        try
        {
            await ValueChanged.InvokeAsync(value!);
        }
        finally
        {
            _delivering--;
        }

        _drawn = false;
        // An async handler's answer can be here already.
        _edited = _delivering > 0 || ShowsAnotherValue;
        if (!_disposed && ShowsAnotherValue)
        {
            Host?.Render();
        }
    }

    // The app has had its say on the user's edit: if it gave no new value, the field goes back to the one it was given.
    private async Task SettleAsync()
    {
        if (_disposed || _delivering > 0 || !_drawn)
        {
            return;
        }

        var goBack = Task.CompletedTask;
        if (IsRefused)
        {
            Value = _givenValue;
            goBack = SetParametersAsync(ParameterView.Empty);
        }

        _edited = _givenAgain = false;
        await goBack;
    }

    // In a form, the commit counts once the form's report has run, the app's IsValidChanged included, without holding
    // up what the field does next, such as closing a picker or moving focus.
    private void CountWhenReported()
    {
        if (_form?.Reported is not { IsCompleted: false } report)
        {
            _commits++;
            return;
        }

        _ = CountAfterAsync(report);
    }

    private async Task CountAfterAsync(Task report)
    {
        await report;
        _commits++;
        if (!_disposed)
        {
            StateHasChanged();
        }
    }

    // A commit counts against the value from before the edit it ends, so typing that updated the value counts once.
    private void CountChange(TValue? value, ValueEdit edit)
    {
        if (edit == ValueEdit.Ongoing && !_editing)
        {
            (_editing, _editedFrom) = (true, Value);
        }

        if (edit != ValueEdit.Committed)
        {
            return;
        }

        var from = _editing ? _editedFrom : Value;
        _editing = false;
        if (TelemetryName is not null && !SameValue(value, from))
        {
            Telemetry.Used(TelemetryName, "change");
        }
    }

    /// <summary>Ends the user's edit made through <see cref="ValueEdit.Ongoing"/> changes, such as a slider's drag when
    /// the thumb is let go, and counts it as one change, unless the value is back where the edit began.</summary>
    protected void CommitEdit() => CountChange(Value, ValueEdit.Committed);

    // Runs once the app has a new value, before the field validates it and counts the commit, such as to raise a
    // callback that goes with the value.
    private protected virtual Task ValueDeliveredAsync(TValue? value) => Task.CompletedTask;

    private async Task ChangeAsync(TValue? value)
    {
        await RaiseValueChangedAsync(value);
        await ValueDeliveredAsync(value);
        if (_disposed)
        {
            return;
        }

        Validate();
        if (_messageStore is not null)
        {
            _editContext!.NotifyFieldChanged(_field!.Value);
            // The edit reads out what the validators found at once.
            FollowAnnotations(Errors.ToList());
        }
    }

    // Text that doesn't parse leaves the value alone and stays in the input, so the user can fix it.
    private protected async Task SetTextAsync(string? text, ValueEdit edit = ValueEdit.Committed)
    {
        _typedText = null;
        if (TryParse(text, out var value, out var error))
        {
            await SetValueAsync(value, edit: edit);
            return;
        }

        ShowParseError(error!, text);
    }

    // A field that updates as the user types takes text that parses; all of it stays as typed until the field commits,
    // and an error the last commit showed stays with it.
    private protected async Task SetTypedTextAsync(string? text, bool parse = true)
    {
        if (parse && TryParse(text, out var value, out _))
        {
            await SetValueAsync(value, text, ValueEdit.Ongoing);
        }
        else if (_unparsedText is not null)
        {
            _unparsedText = text;
        }
        else
        {
            (_typedText, _typedValue) = (text, Value);
        }
    }

    private protected void ShowParseError(string error, string? text) => ShowParseErrors([error], text);

    // The text stays in the input for the user to fix, and rendering what the browser sent doesn't write over it.
    private protected void ShowParseErrors(string[] errors, string? text)
    {
        _commits++;
        var before = Errors.ToList();
        _unparsedText = text;
        _parseErrors = errors;
        _shownError = ParentError;
        _valueAtParseError = Value;
        Validate();
        _editContext?.NotifyValidationStateChanged();
        AnnounceNewErrors(before);
    }

    // Takes back the message the last commit showed, for when the text it was about is gone.
    private protected void ClearParseError()
    {
        _commits++;
        if (_parseErrors is null)
        {
            return;
        }

        _parseErrors = null;
        _unparsedText = null;
        Validate();
        _editContext?.NotifyValidationStateChanged();
    }

    // Checks the field again when something besides its value changes whether it's valid, such as a file upload's saved
    // files. After the user's own change, pass the errors from before it: a message then shows even in a field that
    // wasn't checked yet, and a new one is read out.
    private protected void CheckAgain(List<string>? before = null)
    {
        if (before is not null || _validated)
        {
            Validate();
        }

        _editContext?.NotifyValidationStateChanged();
        if (before is not null)
        {
            AnnounceNewErrors(before);
        }
    }

    // Only edits speak, and only new messages, so a submit with several errors doesn't read them all out at once. The
    // parent's error is read out as the parent sets it.
    private void AnnounceNewErrors(List<string> before)
    {
        var added = Errors.Except(before).Where(error => error != ParentError).ToList();
        if (added.Count > 0)
        {
            Announce(string.Join(" ", added), added);
        }
    }

    private void Announce(string message, List<string> errors)
    {
        _announced.Add((Announcer.Polite(message), errors));
    }

    // A message about an error that's gone would mislead whoever finds it in the live region later.
    private void WithdrawFixedErrors(IReadOnlyList<string> errors)
    {
        foreach (var announced in _announced.Where(announced => announced.Errors.Except(errors).Any()).ToList())
        {
            Announcer.Withdraw(announced.Handle);
            _announced.Remove(announced);
        }
    }

    private void OnValidationRequested(object? sender, ValidationRequestedEventArgs e)
    {
        _validationRequested = true;
        Validate();
        _validationRequested = false;
        FollowAnnotations(null);
    }

    // A validator may have added or dropped its [Required] message, which decides whether the field stores its own.
    private void OnValidationStateChanged(object? sender, ValidationStateChangedEventArgs e)
    {
        if (_annotationsDone is not null)
        {
            _ = InvokeAsync(SettleAnnotationsAsync);
        }
        else if (AnnotationsRun)
        {
            FollowAnnotations(null);
        }

        if (_messages.Contains(RequiredText))
        {
            Store();
        }

        StateHasChanged();
    }

    private void Validate()
    {
        _validated = true;
        _messages.Clear();
        if (_parseErrors is not null)
        {
            _messages.AddRange(_parseErrors);
        }

        if (ValueProblem is { } problem)
        {
            _messages.Add(problem);
        }

        if (MissesRequired)
        {
            _messages.Add(RequiredText);
        }
        else if (Validation is not null)
        {
            _messages.AddRange(Validation(Value));
        }

        if (_messages.Count > 0)
        {
            // The value fails before ValidationAsync would run, so a check of an older value has nothing to say.
            _checking?.Cancel();
        }
        else if (ValidationAsync is not null)
        {
            var found = CheckedMessages;
            _messages.AddRange(found ?? []);
            // A form that validates asks again about a value that failed, but waits for a check that's still running.
            if ((found is null || (_validationRequested && found.Count > 0))
                && (_check.IsCompleted || _checking!.IsCancellationRequested || !SameValue(_checkingValue, Value)))
            {
                Check(Value);
            }
        }

        Store();
    }

    // What ValidationAsync found for the value the field holds now, or null if it hasn't checked that value or threw.
    private List<string>? CheckedMessages =>
        _checked is { } found && SameValue(found.Value, Value) ? found.Messages : null;

    // A check has started for the value the field holds and hasn't answered. This reads the field's state, not the
    // check's task, which is still finishing when its answer first renders.
    private bool IsChecking => ValidationAsync is not null && _checking?.IsCancellationRequested == false
        && SameValue(_checkingValue, Value) && !_answered;

    private bool CheckFailed => _checked is { Messages: null } found && SameValue(found.Value, Value);

    private void Check(TValue? value)
    {
        _checking?.Cancel();
        _checking = new CancellationTokenSource();
        _checkingValue = value;
        _answered = false;
        _checksEdit = !_validationRequested;
        _check = CheckAsync(value, announce: !_validationRequested, _checking.Token);
    }

    private async Task CheckAsync(TValue? value, bool announce, CancellationToken token)
    {
        // A check that answers at once would otherwise finish inside Validate, before the edit that started it does.
        await Task.Yield();
        if (token.IsCancellationRequested)
        {
            return;
        }

        List<string>? messages = null;
        try
        {
            messages = (await ValidationAsync!(value, token)).ToList();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // A newer value took its place.
            return;
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }

        // An answer for a value the field no longer holds, such as after a reset, has nothing to say.
        if (token.IsCancellationRequested || _disposed || !SameValue(value, Value))
        {
            return;
        }

        var before = Errors.ToList();
        _checked = (value, messages);
        _answered = true;
        Validate();
        _editContext?.NotifyValidationStateChanged();
        if (announce)
        {
            AnnounceNewErrors(before);
            AnnouncePass();
        }

        StateHasChanged();
    }

    // A quick check's answer says enough, so "Checking…" is read out only once a check has run for a moment.
    private async Task AnnounceSlowCheckAsync(int change)
    {
        if (ShownStatus is not FieldValidationStatus.Checking)
        {
            return;
        }

        await Task.Delay(Options.Value.Busy.ShowDelay, Services.GetService<TimeProvider>() ?? TimeProvider.System);
        if (change == _statusChanges && !_disposed && (GridCheck?.TakeAnnouncement() ?? _checksEdit))
        {
            Announcer.Polite(StatusText(FieldValidationStatus.Checking)!);
        }
    }

    // A pass is read out only with a ValidMessage, such as that a name is free; a bare check mark has nothing to say.
    private void AnnouncePass()
    {
        if (ShownStatus is FieldValidationStatus.Valid && ValidMessage is not null)
        {
            Announcer.Polite(ValidMessage);
        }
    }

    // Whether the edit context is running async annotations on the property: after an edit, or with the whole model as
    // the form validates.
    private bool AnnotationsRun => _editContext is { } context && _field is { } bound
        && (AsyncAnnotations.IsChecking(context, bound) || (_hasAsyncAnnotation
            && AsyncAnnotations.IsChecking(context) && _form?.RunsStoppedModelCheck != true));

    private bool AnnotationsChecking => _annotationsDone is not null && SameValue(_annotating.Value, Value);

    // What the annotations last said about the value the field holds now, or null if none was asked about it.
    private bool? AnnotationsPass => AnnotationsFailed ? false
        : _annotated is { } found && SameValue(found.Value, Value) ? found.Passed : null;

    // A field that shows no error can still have a check that threw, so each kind it has must have passed the value.
    private bool ChecksPass => ValidationAsync is null ? AnnotationsPass == true
        : CheckedMessages is { Count: 0 } && AnnotationsPass != false;

    private bool AnnotationsFailed => _editContext is { } context && _field is { } bound
        && AsyncAnnotations.Failed(context, bound);

    // Follows the async annotations that now check the field's value, for a user's edit with the errors from before
    // they answer. Those that answer at once never look as if they run, but a form with DataAnnotations asked them.
    private void FollowAnnotations(List<string>? before)
    {
        if (_annotationsDone is null && !AnnotationsRun && !(_hasAsyncAnnotation && _form?.DataAnnotations == true))
        {
            return;
        }

        _annotating = (Value, before);
        _checksEdit = before is not null;
        _annotationsDone ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = InvokeAsync(SettleAnnotationsAsync);
    }

    // The edit context says only that something changed, so this looks whether the annotations have finished.
    private async Task SettleAnnotationsAsync()
    {
        // A form that validates stops the check of an edit and starts one of the whole model, and in between nothing
        // seems to run.
        await Task.Yield();
        if (_form is not null)
        {
            await _form.ModelCheckedAsync();
        }

        if (_annotationsDone is not { } done || AnnotationsRun)
        {
            return;
        }

        var (value, before) = _annotating;
        var failed = AnnotationsFailed || (before is null && AsyncAnnotations.Failed(_editContext!));
        _annotationsDone = null;
        var passed = !failed && Errors.Count == 0;
        // The check of the whole model can pass without asking about a nested object's property.
        if (!passed || before is not null || ReferenceEquals(_field!.Value.Model, _editContext!.Model))
        {
            _annotated = (value, passed);
        }

        // An answer to an edit is read out. A form that validates reads out nothing, since focus moves to an error.
        if (before is not null)
        {
            AnnounceNewErrors(before);
            AnnouncePass();
        }

        done.SetResult();
        StateHasChanged();
    }

    // Whoever waits for the annotations stops waiting, and their answer doesn't count.
    private void DropAnnotations()
    {
        _annotationsDone?.SetResult();
        _annotationsDone = null;
        _annotated = null;
    }

    bool IFormField.HasAsyncAnnotation => _hasAsyncAnnotation;

    void IFormField.CancelAnnotations()
    {
        if (_editContext is { } context && _field is { } field)
        {
            AsyncAnnotations.Cancel(context, field);
        }

        DropAnnotations();
    }

    private void Store()
    {
        _messageStore?.Clear();
        _messageStore?.Add(_field!.Value, StoredMessages());
    }

    // A validator reporting the model's [Required] already holds the required message, so don't store a second copy.
    private List<string> StoredMessages()
    {
        var held = HeldMessages();
        var stored = OwnMessages.ToList();
        if (held.Contains(RequiredText) || ValidatorRequiredCopy() is not null)
        {
            stored.Remove(RequiredText);
        }

        return stored;
    }

    private void DetachEditContext()
    {
        if (_editContext is not null)
        {
            _editContext.OnValidationRequested -= OnValidationRequested;
            _editContext.OnValidationStateChanged -= OnValidationStateChanged;
            _messageStore?.Clear();
            _messageStore = null;
            DropAnnotations();
        }
    }

    IEnumerable<string> IFormField.HiddenMessages()
    {
        if (!ShowsRequiredMessage)
        {
            // The field's own required message is still listed, so drop the validator's copy, not reword it.
            return ValidatorRequiredCopy() is { } copy && HeldMessages().Contains(RequiredText) ? [copy] : [];
        }

        // Remove one copy of each message the field shows, so a validator's duplicate of the same text stays hidden.
        var hidden = HeldMessages();
        foreach (var shown in OwnMessages)
        {
            hidden.Remove(shown);
        }

        // The validator's copy that stands for the field's required message is reworded, not hidden.
        if (ValidatorRequiredCopy() is { } standsFor && !HeldMessages().Contains(RequiredText))
        {
            hidden.Remove(standsFor);
        }

        return hidden;
    }

    IEnumerable<(string From, string To)> IFormField.RenamedMessages()
    {
        var held = HeldMessages();
        if (ValidatorRequiredCopy() is { } copy && !held.Contains(RequiredText))
        {
            yield return (copy, RequiredText);
        }

        // While the field shows its required message, the others are hidden.
        foreach (var message in held.Where(message => !ShowsRequiredMessage && !_modelRequiredCopies.Contains(message)))
        {
            if (ShownAs(message) is var shown && shown != message)
            {
                yield return (message, shown);
            }
        }
    }

    // The validator's [Required] message in its own words, if this field's edit-context messages hold it.
    private string? ValidatorRequiredCopy() => _modelRequiredCopies.Length == 0 ? null : HeldMessages()
        .FirstOrDefault(message => message != RequiredText && _modelRequiredCopies.Contains(message));

    private List<string> HeldMessages() => [.. _editContext!.GetValidationMessages(_field!.Value)];

    IReadOnlyList<string> IFormField.ShownErrors() => Errors;

    void IFormField.EndEdit()
    {
        // A ValueChanged still running answers the edit when it ends.
        if (_delivering == 0)
        {
            _edited = false;
        }
    }

    void IFormField.AnnounceNewErrors(List<string> before) => AnnounceNewErrors(before);

    string IFormField.ControlId => ControlId;

    // The element a link to the field points at: the input, or what a field without one input renders instead.
    private protected virtual string ControlId => InputId;

    bool IFormField.IsDirty() => _parseErrors is not null || !SameValue(Value, _valueToResetTo);

    SmartPasteField? IFormField.DescribeForPaste()
    {
        if (Disabled || ReadOnly || ShownLabel is not { } label)
        {
            return null;
        }

        var field = new SmartPasteField(label, HelperText, typeof(TValue)) { Multiple = PastesSeveral };
        if (OfferedChoices() is not { } choices)
        {
            return Pastable ? field : null;
        }

        // A field that picks from options is left out while it has none to offer.
        return choices.Count == 0 ? null : field with { Choices = [.. choices.Select(choice => choice.Text)] };
    }

    // The PasteChoices that have a text, and the first of those that share one, since the model answers with the text.
    private List<(string Text, object? Value)>? OfferedChoices() => PasteChoices?
        .Where(choice => !string.IsNullOrWhiteSpace(choice.Text))
        .Select(choice => (Text: choice.Text!.Trim(), choice.Value))
        .DistinctBy(choice => choice.Text, StringComparer.OrdinalIgnoreCase).ToList();

    async Task<bool> IFormField.PasteAsync(string text)
    {
        text = text.Trim();
        TValue? value;
        if (OfferedChoices() is { } choices)
        {
            // Several choices come one to a line.
            var names = PastesSeveral
                ? text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : [text];
            var named = names.Select(name => choices.FindIndex(choice =>
                    choice.Text.Equals(name, StringComparison.OrdinalIgnoreCase)))
                .Where(index => index >= 0).Distinct().Select(index => choices[index].Value).ToList();
            if (named.Count == 0)
            {
                return false;
            }

            value = ChoosePasted(named, [.. choices.Select(choice => choice.Value)]);
        }
        // A yes or no skips TryTakePasted, since it has no limits.
        else if ((Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue)) == typeof(bool))
        {
            if (!bool.TryParse(text, out var flag))
            {
                return false;
            }

            value = (TValue)(object)flag;
        }
        else if (!TryTakePasted(text, out value))
        {
            return false;
        }

        // The smart paste counts its own use.
        await SetValueAsync(value, edit: ValueEdit.Uncounted);
        return true;
    }

    void IFormField.MarkAsSaved() => _lastValue = _valueToResetTo = Value;

    // Whether two values are the same, as for IsDirty; a field whose Comparer decides sameness overrides this to use it.
    private protected virtual bool SameValue(TValue? value, TValue? other) =>
        EqualityComparer<TValue>.Default.Equals(value, other);

    // A multiple choice builds a new list on each change and keeps the order things were picked in, so two lists hold
    // the same value when they hold the same items in any order.
    private protected static bool SameItems<TItem>(IReadOnlyList<TItem>? items, IReadOnlyList<TItem>? other,
        IEqualityComparer<TItem>? comparer) =>
        ReferenceEquals(items, other) || items is not null && other is not null && items.Count == other.Count
            // Mostly the order is the same too, and then a list of thousands is read only once.
            && (items.Zip(other).All(pair => OptionValues.Same(comparer, pair.First, pair.Second))
                || items.All(item => other.Any(match => OptionValues.Same(comparer, item, match))));

    bool IFormField.HasProblems() =>
        _parseErrors is not null || ValueProblem is not null || MissesRequired
        || (Validation?.Invoke(Value).Any() ?? false) || CheckedMessages is { Count: > 0 } || CheckFailed
        || AnnotationsFailed;

    // A canceled check's answer is dropped, so a form has no reason to wait for it.
    Task IFormField.CheckingAsync() => Task.WhenAll(
        _checking?.IsCancellationRequested == true ? Task.CompletedTask : _check,
        _annotationsDone?.Task ?? Task.CompletedTask);

    // A message ends the check as it shows, a moment before the annotations settle, as ValidationStatus says.
    bool IFormField.IsChecking() => IsChecking || (AnnotationsChecking && !ShowsInvalid);

    bool IFormField.AwaitsCheck() => AnnotationsFailed
        || (ValidationAsync is not null && _messages.Count == 0 && CheckedMessages is null);

    void IFormField.CountIfInvalid()
    {
        if (Errors.Count > 0)
        {
            Telemetry.Invalid(TelemetryName);
        }
    }

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender)
    {
        Telemetry.Rendered(TelemetryName);

        // Every way an error goes away ends in a render, whether an edit, a form reset or another validator did it.
        if (_announced.Count > 0)
        {
            WithdrawFixedErrors(Errors);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await SettleAsync();
        if (ValidationStatus is var status && status != _reportedStatus)
        {
            _reportedStatus = status;
            _ = AnnounceSlowCheckAsync(++_statusChanges);
            await ValidationStatusChanged.InvokeAsync(status);
        }

        // A focus scope decides when its field takes focus; elsewhere the browser focuses the marked control as it is
        // added (autofocus.js), or an opening dialog does.
        if (firstRender && AutoFocus && RendererInfo.IsInteractive && FocusScope is not null)
        {
            try
            {
                await FocusScope.FocusWhenActiveAsync(() => FocusAsync());
            }
            catch (JSDisconnectedException)
            {
                // The circuit is gone, so there is nothing to focus.
            }
        }
    }

    // The browser tells whether focus crossed the root, since .NET's focus events don't say where focus went.
    private IReadOnlyDictionary<string, object>? WithFocusEvents(IReadOnlyDictionary<string, object>? attributes)
    {
        var commits = CommitsOnLeaving && TelemetryName is not null;
        var crosses = OnFocus.HasDelegate || OnBlur.HasDelegate || commits;
        if (!crosses && !ValidatesOnBlur)
        {
            return attributes;
        }

        var withEvents = attributes?.ToDictionary() ?? [];
        if (ValidatesOnBlur)
        {
            withEvents["data-tb-leave"] = "";
            withEvents["ontbleave"] = EventCallback.Factory.Create(this, ValidateOnLeavingAsync);
        }

        if (!crosses)
        {
            return withEvents;
        }

        // "field" tells a test helper this is the field's own root, not a grid's editor or row around it.
        withEvents["data-tb-focus-root"] = "field";
        if (OnFocus.HasDelegate)
        {
            withEvents["ontbfocusenter"] = EventCallback.Factory.Create<FieldFocusEventArgs>(this, crossing =>
                crossing.CrossesField ? OnFocus.InvokeAsync(new() { Type = "focus" }) : Task.CompletedTask);
        }

        if (OnBlur.HasDelegate || commits)
        {
            withEvents["ontbfocusleave"] = EventCallback.Factory.Create<FieldFocusEventArgs>(this, async crossing =>
            {
                if (!crossing.CrossesField)
                {
                    return;
                }

                await EditSettledAsync();
                CommitEdit();
                await OnBlur.InvokeAsync(new() { Type = "blur" });
            });
        }

        return withEvents;
    }

    // A field that shows a message, such as a server's, keeps it, and an edit still being delivered checks itself after.
    private async Task ValidateOnLeavingAsync()
    {
        await EditSettledAsync();
        if (_disposed || _delivering > 0 || CantChange || ReadOnly || InOwnDialog || Errors.Count > 0)
        {
            return;
        }

        // The form's validators, which can be slow, check a value once; the field's own checks can have changed.
        var asksForm = !_validated;
        Validate();
        // The form reports once, after the field is marked as unmodified again.
        await (_form is null ? ValidateInContext(asksForm) : _form.EditAsync(() => ValidateInContext(asksForm)));
        AnnounceNewErrors([]);
    }

    private Task ValidateInContext(bool asksForm)
    {
        if (asksForm)
        {
            _editContext?.ValidateField(_field!.Value);
            FollowAnnotations(Errors.ToList());
        }

        _editContext?.NotifyValidationStateChanged();
        return Task.CompletedTask;
    }

    // Whether the user is in a dialog the field opened, as a rich text editor does for a link, so hasn't left it.
    private protected virtual bool InOwnDialog => false;

    // A field that updates its value while the user edits, with no commit event of its own, commits on being left.
    private protected virtual bool CommitsOnLeaving => false;

    // Finishes taking what the user edited before focus left, so leaving commits it too.
    private protected virtual Task EditSettledAsync() => Task.CompletedTask;

    // Marks the root disabled, read-only or required, so testing helpers can read it whatever parts the field has.
    // Every field draws its root, so this also notes that it has.
    private IReadOnlyDictionary<string, object>? WithStates(IReadOnlyDictionary<string, object>? attributes)
    {
        _drawn = true;
        if (!Disabled && !ReadOnly && !IsRequired)
        {
            return attributes;
        }

        var marked = attributes?.ToDictionary() ?? [];
        if (Disabled)
        {
            marked["data-disabled"] = "";
        }

        if (ReadOnly)
        {
            marked["data-readonly"] = "";
        }

        if (IsRequired)
        {
            marked["data-required"] = "";
        }

        return marked;
    }

    private static Dictionary<string, object> WithAutofocus(IReadOnlyDictionary<string, object>? attributes)
    {
        var marked = attributes?.ToDictionary() ?? [];
        marked["data-tb-autofocus"] = "";
        return marked;
    }

    Task IFormField.FollowFormAsync() => SetParametersAsync(ParameterView.Empty);

    // The parent's error stays: only the parent can clear it.
    void IFormField.HideMessages()
    {
        _validated = false;
        _checking?.Cancel();
        _checked = null;
        _messages.Clear();
        Store();
    }

    void IFormField.ForgetPass()
    {
        if (_checked is { Messages.Count: 0 })
        {
            _checked = null;
        }
    }

    void IFormField.ShowMessages()
    {
        OnValidationRequested(this, ValidationRequestedEventArgs.Empty);
        _editContext?.NotifyValidationStateChanged();
        StateHasChanged();
    }

    // The field runs no check of its own and announces nothing: a reset field looks untouched, even if the value it goes
    // back to would fail.
    async Task IFormField.ResetAsync()
    {
        (_parseErrors, _unparsedText, _typedText, _editing) = (null, null, null, false);
        ((IFormField)this).HideMessages();
        var changed = !EqualityComparer<TValue>.Default.Equals(Value, _valueToResetTo);
        if (changed)
        {
            _lastValue = Value = _valueToResetTo;
            await RaiseValueChangedAsync(Value);
            // A value the app gives as the form resets is its own.
            _edited = false;
        }

        // An earlier field's reset can remove this one.
        if (_disposed)
        {
            return;
        }

        // A message a validator inside the form is still showing may no longer hold, so it checks the field again.
        if (changed && Errors.Except(OwnMessages).Any())
        {
            _editContext!.NotifyFieldChanged(_field!.Value);
        }

        await OnResetAsync();
    }

    // Override to clear what a field holds beside its value when a form resets.
    private protected virtual Task OnResetAsync() => Task.CompletedTask;

    // Override to stop work a field started, such as an upload, when it goes away.
    private protected virtual void OnDisposed()
    {
    }

    private protected bool IsDisposed => _disposed;

    /// <summary>Takes the field out of its form and stops its checks. A derived field that cleans up in a
    /// <c>DisposeAsync</c> of its own must call this one from it: a field left in its form still counts toward the
    /// form's validity and changes, and Blazor calls only <c>DisposeAsync</c> when a component has both.</summary>
    public void Dispose()
    {
        _disposed = true;
        OnDisposed();
        _checking?.Cancel();
        _editorFields?.Remove(this);
        DetachEditContext();
        _form?.Remove(this);
        WithdrawFixedErrors([]);
        if (_reportedStatus != FieldValidationStatus.None)
        {
            _reportedStatus = FieldValidationStatus.None;
            _ = ValidationStatusChanged.InvokeAsync(FieldValidationStatus.None);
        }
    }
}
