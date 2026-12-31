using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// On .NET 11, Blazor's script checks a static form before it posts, by rules TbForm puts in the page.
public class TbFormBrowserChecksTests : BunitContext
{
    private readonly Outing _outing = new();
#if NET11_0_OR_GREATER
    private readonly Provider _provider = new();
#endif

    public TbFormBrowserChecksTests()
    {
        this.AddTrailblazor();
#if NET11_0_OR_GREATER
        Services.AddSingleton<ClientValidationProvider>(_provider);
#endif
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
    }

    private sealed class Outing
    {
        [Required, StringLength(5)]
        public string? Name { get; set; }

        [Phone(ErrorMessage = "Not a phone number.")]
        public string? Phone { get; set; }

        [Range(1, 9)]
        public int? People { get; set; }

        public string? Leader { get; set; }

        public string? Backup { get; set; }

        [Required]
        public bool Dogs { get; set; }

        [Required(AllowEmptyStrings = true)]
        public string? Notes { get; set; }
    }

    private const string Checks = "[data-valmsg-for], blazor-client-validation-data, .tb-validation-summary";

    [Theory, InlineData(false)]
#if !NET11_0_OR_GREATER
    [InlineData(true)]
#endif
    public void Render_ShouldLeaveThePageAsItWas_WhenTheBrowserChecksNothing(bool annotations)
    {
        var cut = RenderForm(annotations);

        Assert.Empty(cut.FindAll(Checks));
    }

#if NET11_0_OR_GREATER
    [Fact]
    public void Render_ShouldGiveTheRulesInTheFieldsOwnWordsAndOrder_WhenTheFormChecksItsAnnotations()
    {
        var cut = RenderForm();

        Assert.Equal(
        [
            "Leader required Say who leads.",
            "Name required Name is required.",
            "Name length The field Name must be a string with a maximum length of 5.",
            "Phone phone Not a phone number.",
        ], Rules(cut));
    }

    [Fact]
    public void Render_ShouldHoldAHiddenPlaceForEachMessage_WhenGivenFieldsAScriptCanCheck()
    {
        var cut = RenderForm();

        var places = cut.FindAll("[data-valmsg-for]");
        Assert.Equal(["Leader", "Name", "Phone", "People", "Notes"],
            places.Select(place => place.GetAttribute("data-valmsg-for")!.Split('.')[^1]));
        Assert.All(places, place => Assert.True(place.HasAttribute("hidden")));
        Assert.True(cut.Find(".tb-validation-summary").HasAttribute("hidden"));
    }

    [Fact]
    public async Task Submit_ShouldShowTheServersMessageAndLeaveTheScriptsPlaceEmpty_WhenAFieldFails()
    {
        var cut = RenderForm();

        await cut.Find("form").SubmitAsync();

        Assert.Equal(["Name is required."], cut.Tb().TextField("Name").Errors);
        Assert.Equal("", cut.Find("[data-valmsg-for$='.Name'][hidden]").TextContent);
        Assert.False(cut.Find(".tb-validation-summary").HasAttribute("hidden"));
        Assert.Equal("", cut.Find("[data-tb-checks][hidden]").TextContent);
    }

    // Blazor's script finds each input by the name its rules come under. The model has no annotations.
    [Fact]
    public async Task Render_ShouldNameAnInputForEachRule_WhenGivenEachKindOfField()
    {
        (Type Field, Expression Bound)[] fields =
        [
            (typeof(TbTextField<string>), () => _kinds.Text), (typeof(TbMentionInput), () => _kinds.Mention),
            (typeof(TbMarkdownEditor), () => _kinds.Markdown), (typeof(TbCodeField), () => _kinds.Code),
            (typeof(TbNumberField<int?>), () => _kinds.Number), (typeof(TbDatePicker<DateOnly>), () => _kinds.Date),
            (typeof(TbTimePicker<TimeOnly>), () => _kinds.Time),
            (typeof(TbDateTimePicker<DateTime>), () => _kinds.DateTime),
            (typeof(TbDurationField<TimeSpan?>), () => _kinds.Duration), (typeof(TbColorPicker), () => _kinds.Color),
            (typeof(TbSelect<string>), () => _kinds.Select), (typeof(TbMultiSelect<string>), () => _kinds.Selects),
            (typeof(TbListBox<string>), () => _kinds.Listed), (typeof(TbMultiListBox<string>), () => _kinds.Listeds),
            (typeof(TbAutocomplete<string>), () => _kinds.Completed), (typeof(TbCascader<string>), () => _kinds.Nested),
        ];

        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, _kinds)
            .Add(form => form.DataAnnotations, true).AddChildContent(form =>
            {
                foreach (var (field, bound) in fields)
                {
                    form.OpenRegion(0);
                    form.OpenComponent(0, field);
                    form.AddComponentParameter(1, "Label", "Field");
                    form.AddComponentParameter(2, "Required", true);
                    form.AddComponentParameter(3, "ValueExpression", bound);
                    if (field == typeof(TbCascader<string>))
                    {
                        form.AddComponentParameter(4, "Items", Array.Empty<CascaderItem<string>>());
                    }

                    form.CloseComponent();
                    form.CloseRegion();
                }
            }));

        Assert.Equal(typeof(Kinds).GetProperties().Select(property => $"{property.Name} required Field is required."),
            Rules(cut));
        await cut.Find("form").SubmitAsync();
        Assert.All(cut.FindAll("[data-valmsg-for]"), place => Assert.Equal("true",
            cut.Find($"[name='{place.GetAttribute("data-valmsg-for")}'][id]").GetAttribute("aria-invalid")));
    }

    [Fact]
    public void Render_ShouldGiveNoRequiredRule_WhenTheUserCantFillTheFieldIn()
    {
        var cut = RenderForm(readOnly: true);

        Assert.DoesNotContain(Rules(cut), rule => rule.Contains("required", StringComparison.Ordinal));
    }

    [Fact]
    public void Render_ShouldGiveRulesForALaterField_WhenItJoinsTheFormOnItsOwn()
    {
        var added = false;
        var cut = RenderForm(more: form => AddLate(form, late =>
        {
            if (added)
            {
                AddText(late, 0, "Backup", () => _outing.Backup, "Say who steps in.");
            }
        }));
        Assert.DoesNotContain(Rules(cut), rule => rule.StartsWith("Backup", StringComparison.Ordinal));

        added = true;
        cut.FindComponent<LateContent>().Render();

        Assert.Contains("Backup required Say who steps in.", Rules(cut));
    }

    [Fact]
    public void Render_ShouldDropTheRule_WhenTheFieldIsNoLongerRequired()
    {
        var required = "Say who leads.";
        var cut = RenderForm(leader: false, more: form => AddText(form, 0, "Leader", () => _outing.Leader, required));
        Assert.Contains("Leader required Say who leads.", Rules(cut));

        required = null;
        cut.Render();

        Assert.DoesNotContain(Rules(cut), rule => rule.StartsWith("Leader", StringComparison.Ordinal));
    }

    // Such a field was drawn before the form knew that the browser checks it.
    [Fact]
    public void Render_ShouldGiveNoRuleWithoutAPlaceForItsMessage_WhenAFieldRendersBeforeTheValidator()
    {
        var cut = RenderForm(annotations: false, more: form => AddLate(form, late =>
        {
            late.OpenComponent<DataAnnotationsValidator>(0);
            late.CloseComponent();
            AddLate(late, later => AddText(later, 0, "Backup", () => _outing.Backup, "Say who steps in."));
        }));

        Assert.Equal(["Backup required Say who steps in."], Rules(cut));
        Assert.EndsWith("Backup", cut.Find("[data-valmsg-for]").GetAttribute("data-valmsg-for"));
        Assert.Single(cut.FindAll(".tb-validation-summary[hidden] [data-tb-checks]"));
    }

    [Fact]
    public void Render_ShouldLeaveThePageAsItWas_WhenTheFormStopsCheckingItsAnnotations()
    {
        var cut = RenderForm();

        cut.Render(parameters => parameters.Add(form => form.DataAnnotations, false));

        Assert.Empty(cut.FindAll(Checks));
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Render_ShouldLeaveThePageAsItWas_WhenTheAppOrTheValidatorTurnsBrowserChecksOff(bool app)
    {
        _provider.Disabled = app;

        var cut = RenderForm(annotations: app, more: builder =>
        {
            builder.OpenComponent<DataAnnotationsValidator>(0);
            builder.AddComponentParameter(1, "DisableClientValidation", !app);
            builder.CloseComponent();
        });

        Assert.Empty(cut.FindAll(Checks));
    }

    [Fact]
    public void Render_ShouldGiveTheRules_WhenTheFormHoldsADataAnnotationsValidator()
    {
        var cut = RenderForm(annotations: false, more: builder =>
        {
            builder.OpenComponent<DataAnnotationsValidator>(0);
            builder.CloseComponent();
        });

        Assert.Contains("Leader required Say who leads.", Rules(cut));
    }

    [Fact]
    public void Render_ShouldGiveNoRules_WhenThePageIsInteractive()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        var cut = RenderForm();

        Assert.Empty(cut.FindAll(Checks));
    }

    private readonly Kinds _kinds = new();

    private sealed class Kinds
    {
        public string? Text { get; set; }

        public string? Mention { get; set; }

        public string? Markdown { get; set; }

        public string? Code { get; set; }

        public int? Number { get; set; }

        public DateOnly? Date { get; set; }

        public TimeOnly? Time { get; set; }

        public DateTime? DateTime { get; set; }

        public TimeSpan? Duration { get; set; }

        public string? Color { get; set; }

        public string? Select { get; set; }

        public IReadOnlyList<string> Selects { get; set; } = [];

        public string? Listed { get; set; }

        public IReadOnlyList<string> Listeds { get; set; } = [];

        public string? Completed { get; set; }

        public string? Nested { get; set; }
    }

    // Stands in for the provider an app's server registers, which StaticFormChecksTests runs with. Like that one, it
    // answers null when it's off and when no field has a rule.
    private sealed class Provider : ClientValidationProvider
    {
        public bool Disabled { get; set; }

        public override RenderFragment? RenderClientValidationRules(EditContext editContext,
            IReadOnlyDictionary<FieldIdentifier, string> renderedFields)
        {
            var fields = renderedFields.Select(field => new
            {
                name = field.Value,
                rules = field.Key.Model.GetType().GetProperty(field.Key.FieldName)!
                    .GetCustomAttributes<ValidationAttribute>().Select(annotation => new
                    {
                        name = annotation.GetType().Name.Replace("Attribute", "").Replace("String", "")
                            .ToLowerInvariant(),
                        message = annotation.FormatErrorMessage(field.Key.FieldName),
                    }),
            }).Where(field => field.rules.Any()).ToList();
            return Disabled || fields.Count == 0 ? null : builder =>
            {
                builder.OpenElement(0, "blazor-client-validation-data");
                builder.AddAttribute(1, "data-rules", JsonSerializer.Serialize(new { fields }));
                builder.CloseElement();
            };
        }
    }

    // Each rule as the field's property, the rule's name and its message.
    private static List<string> Rules(IRenderedComponent<TbForm> cut)
    {
        var rules = JsonDocument.Parse(cut.Find("blazor-client-validation-data").GetAttribute("data-rules")!);
        return [.. from field in rules.RootElement.GetProperty("fields").EnumerateArray()
            from rule in field.GetProperty("rules").EnumerateArray()
            select string.Join(' ', field.GetProperty("name").GetString()!.Split('.')[^1], rule.GetProperty("name"),
                rule.GetProperty("message"))];
    }
#endif

    private IRenderedComponent<TbForm> RenderForm(bool annotations = true, bool readOnly = false, bool leader = true,
        RenderFragment? more = null) => Render<TbForm>(parameters => parameters
            .Add(form => form.Model, _outing).Add(form => form.DataAnnotations, annotations)
            .Add(form => form.ReadOnly, readOnly).AddChildContent(form =>
            {
                form.OpenComponent<TbValidationSummary>(0);
                form.CloseComponent();
                if (leader)
                {
                    AddText(form, 10, "Leader", () => _outing.Leader, "Say who leads.");
                }

                AddText(form, 20, "Name", () => _outing.Name);
                AddText(form, 30, "Phone", () => _outing.Phone);
                form.OpenComponent<TbNumberField<int?>>(40);
                form.AddComponentParameter(41, "Label", "People");
                form.AddComponentParameter(42, "ValueExpression", (Expression<Func<int?>>)(() => _outing.People));
                form.CloseComponent();
                form.OpenComponent<TbCheckbox<bool>>(50);
                form.AddComponentParameter(51, "Label", "Dogs allowed");
                form.AddComponentParameter(52, "ValueExpression", (Expression<Func<bool>>)(() => _outing.Dogs));
                form.CloseComponent();
                AddText(form, 60, "Notes", () => _outing.Notes);
                form.AddContent(70, more);
            }));

    // With a message, the field is required by its own parameter.
    private static void AddText(RenderTreeBuilder form, int sequence, string label, Expression<Func<string?>> bound,
        string? required = null)
    {
        form.OpenRegion(sequence);
        form.OpenComponent<TbTextField<string?>>(0);
        form.AddComponentParameter(1, "Label", label);
        form.AddComponentParameter(2, "ValueExpression", bound);
        form.AddComponentParameter(3, "Required", required is not null);
        form.AddComponentParameter(4, "RequiredMessage", required);
        form.CloseComponent();
        form.CloseRegion();
    }

    private static void AddLate(RenderTreeBuilder builder, RenderFragment content)
    {
        builder.OpenComponent<LateContent>(100);
        builder.AddComponentParameter(101, "Content", content);
        builder.CloseComponent();
    }

    // Renders on its own, as a part of the form that loads its fields does.
    private sealed class LateContent : ComponentBase
    {
        [Parameter]
        public RenderFragment? Content { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Content);
    }
}
