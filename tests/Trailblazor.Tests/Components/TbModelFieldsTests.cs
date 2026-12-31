using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbModelFieldsTests : BunitContext
{
    private readonly Hike _hike = new();

    public TbModelFieldsTests() => this.AddTrailblazor();

    public enum Pace
    {
        Easy,
        Brisk,
    }

    [Flags]
    public enum Gear
    {
        None = 0,
        Map = 1,
        Water = 2,
    }

    public sealed class Hike
    {
        [Required, Display(Name = "Trail name", Order = 1, Prompt = "Ridge loop")]
        public string? Name { get; set; }

        [Range(1, 50), Display(Name = "Length (km)", Order = 2)]
        public int Length { get; set; } = 5;

        [Range(0.15, 0.95), Display(Order = 3)]
        public double Grade { get; set; } = 0.5;

        [EmailAddress, DataType(DataType.EmailAddress), Display(GroupName = "Contact", Order = 0)]
        public string? Email { get; set; }

        [DataType(DataType.MultilineText)]
        public string? Notes { get; set; }

        [Description("Shown to everyone.")]
        public bool Public { get; set; }

        [Browsable(false)]
        public int Id { get; set; }

        public string Code { get; init; } = "H1";

        [Required(ErrorMessage = "Pick a pace")]
        public Pace? Speed { get; set; }

        [Required]
        public DateOnly Start { get; set; } = new(2026, 5, 1);

        [Required]
        public Pace Mode { get; set; }

        public Gear Packed { get; set; } = Gear.Map;

        [DataType("Color")]
        public string? Badge { get; set; }
    }

    public sealed class Contact
    {
        [EmailAddress]
        public string? Email { get; set; } = "robin@example.com";

        [Required, EmailAddress]
        public string? Login { get; set; } = "robin@example.com";

        [EmailAddress]
        public string Work { get; set; } = "robin@example.com";

        public string? Notes { get; set; } = "Steep";
    }

    public sealed class Outing
    {
        [AllowedValues(Pace.Brisk, ErrorMessage = "Only brisk outings")]
        public Pace Mode { get; set; }

        [Range(typeof(DateOnly), "2026-06-01", "2026-12-31", ErrorMessage = "Pick a summer date")]
        public DateOnly Start { get; set; } = new(2026, 5, 1);
    }

    public sealed class Trip
    {
        public bool? Guided { get; set; }

        public float Grade { get; set; }

        public short Climb { get; set; }

        public byte? Hikers { get; set; }

        public DateTimeOffset? Leaves { get; set; }

        public TimeSpan Duration { get; set; }

        [Range(1, 9, ErrorMessage = "{0} runs from {1} to {2}"), Display(Name = "Nights away")]
        public int Nights { get; set; } = 2;

        [Required]
        public TimeSpan? Break { get; set; }

        public List<string> Stops { get; set; } = ["Lake", "Hut"];
    }

    private readonly Outing _outing = new();

    private IRenderedComponent<TbForm> RenderOuting() =>
        Render<TbForm>(parameters => parameters.Add(form => form.Model, _outing).Add(form => form.DataAnnotations, true)
            .Add(form => form.ChildContent, builder =>
            {
                builder.OpenComponent<TbModelFields<Outing>>(0);
                builder.AddComponentParameter(1, nameof(TbModelFields<Outing>.Model), _outing);
                builder.CloseComponent();
            }));

    private readonly List<string> _changed = [];
    private IReadOnlyList<string> _errors = [];

    private IRenderedComponent<TbForm> RenderForm(RenderFragment? overrides = null, int columns = 1) =>
        Render<TbForm>(parameters => parameters.Add(form => form.Model, _hike).Add(form => form.DataAnnotations, true)
            .Add(form => form.ChildContent, Fields(overrides, columns))
            .Add(form => form.ErrorsChanged, errors => _errors = errors));

    private RenderFragment Fields(RenderFragment? overrides, int columns = 1) => builder =>
    {
        builder.OpenComponent<TbModelFields<Hike>>(0);
        builder.AddComponentParameter(1, nameof(TbModelFields<Hike>.Model), _hike);
        builder.AddComponentParameter(2, nameof(TbModelFields<Hike>.Columns), columns);
        builder.AddComponentParameter(3, nameof(TbModelFields<Hike>.ChildContent), overrides);
        builder.AddComponentParameter(4, nameof(TbModelFields<Hike>.OnChange),
            EventCallback.Factory.Create<string>(this, _changed.Add));
        builder.CloseComponent();
    };

    private static RenderFragment Override(string name, Action<Action<string, object?>> set) => builder =>
    {
        builder.OpenComponent<TbModelField>(0);
        builder.AddComponentParameter(1, nameof(TbModelField.Name), name);
        var sequence = 2;
        set((parameter, value) => builder.AddComponentParameter(sequence++, parameter, value));
        builder.CloseComponent();
    };

    private static string[] Names(IRenderedComponent<TbForm> cut) =>
        [.. cut.FindAll("[data-part=field]").Select(field => field.GetAttribute("data-name")!)];

    [Fact]
    public void Fields_ShouldShowTheShownPropertiesInTheirOrder_WhenGivenAModel()
    {
        var cut = RenderForm();

        Assert.Equal(["Name", "Length", "Grade", "Notes", "Public", "Code", "Speed", "Start", "Mode", "Packed", "Badge",
            "Email"], Names(cut));
        Assert.Equal("Contact", cut.Find("[data-part=group] > [data-part=group-label]").TextContent);
        Assert.Equal("Email", cut.Find("[data-part=group] [data-part=field]").GetAttribute("data-name"));
    }

    [Fact]
    public void Fields_ShouldFollowTheAnnotations_WhenTheyNameDescribeAndLimitAProperty()
    {
        var cut = RenderForm();

        Assert.Equal("Ridge loop", cut.Find("[data-name=Name] input").GetAttribute("placeholder"));
        Assert.Equal("1", cut.Find("[data-name=Length] input").GetAttribute("min"));
        Assert.Equal("50", cut.Find("[data-name=Length] input").GetAttribute("max"));
        Assert.Equal("0.15", cut.Find("[data-name=Grade] input").GetAttribute("min"));
        Assert.Equal("email", cut.Find("[data-name=Email] input").GetAttribute("type"));
        Assert.Equal("Notes", cut.Find("[data-name=Notes] label").TextContent.Trim());
        Assert.Single(cut.FindAll("[data-name=Notes] textarea"));
        Assert.Contains("Shown to everyone.", cut.Find("[data-name=Public]").TextContent);
        Assert.True(cut.Find("[data-name=Code] input").HasAttribute("readonly"));
    }

    [Fact]
    public async Task Fields_ShouldSetTheModel_WhenTheUserChangesAField()
    {
        var cut = RenderForm();

        await cut.Tb().TextField("Trail name").EnterAsync("Ridge loop");
        await cut.Tb().NumberField("Length (km)").EnterAsync("12");
        await cut.Tb().CheckboxGroup("Packed").CheckAsync("Water");
        await cut.Tb().ColorPicker("Badge").ChooseAsync("#ff8800");

        Assert.Equal("Ridge loop", _hike.Name);
        Assert.Equal(12, _hike.Length);
        Assert.Equal(Gear.Map | Gear.Water, _hike.Packed);
        Assert.Equal("#ff8800", _hike.Badge);
        Assert.Equal(["Name", "Length", "Packed", "Badge"], _changed);
    }

    [Fact]
    public async Task Fields_ShouldSetTheModel_WhenAPropertyIsOneOfTheLessCommonTypes()
    {
        var trip = new Trip();
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, trip)
            .Add(form => form.DataAnnotations, true).Add(form => form.ChildContent, builder =>
            {
                builder.OpenComponent<TbModelFields<Trip>>(0);
                builder.AddComponentParameter(1, nameof(TbModelFields<Trip>.Model), trip);
                builder.CloseComponent();
            }));
        Assert.Equal(["Yes", "No"], cut.Tb().Select("Guided").Options);
        Assert.Equal("2 items", cut.Tb().TextField("Stops").Text);
        await cut.Find("form").SubmitAsync();
        Assert.Equal(["Break is required."], cut.Tb().DurationField("Break").Errors);

        await cut.Tb().Select("Guided").ChooseAsync("Yes");
        await cut.Tb().NumberField("Grade").EnterAsync("3.5");
        await cut.Tb().NumberField("Climb").EnterAsync("300");
        await cut.Tb().NumberField("Hikers").EnterAsync("6");
        await cut.InvokeAsync(() => cut.FindComponent<TbDateTimePicker<DateTimeOffset>>().Instance.ValueChanged
            .InvokeAsync(new DateTimeOffset(2026, 5, 2, 9, 30, 0, TimeSpan.Zero)));
        await cut.Tb().DurationField("Duration").EnterAsync("2 h 30 min");
        await cut.Tb().DurationField("Break").EnterAsync("90 s");
        await cut.Tb().NumberField("Nights away").EnterAsync("20");

        Assert.Equal((true, 3.5f, 300, 6, new DateTimeOffset(2026, 5, 2, 9, 30, 0, TimeSpan.Zero),
            TimeSpan.FromMinutes(150), TimeSpan.FromSeconds(90), 2), (trip.Guided, trip.Grade, (int)trip.Climb,
                (int?)trip.Hikers, trip.Leaves, trip.Duration, trip.Break, trip.Nights));
        Assert.Empty(cut.Tb().DurationField("Break").Errors);
        Assert.Equal(["Nights away runs from 1 to 9"], cut.Tb().NumberField("Nights away").Errors);
    }

    [Theory]
    [InlineData(nameof(Contact.Email), null)]
    [InlineData(nameof(Contact.Login), "")]
    [InlineData(nameof(Contact.Work), "")]
    [InlineData(nameof(Contact.Notes), "")]
    public void Field_ShouldGiveNullForAnEmptiedText_WhenItsAnnotationsTakeOnlyThat(string property, string? expected)
    {
        var contact = new Contact();
        var cut = Render<TbForm>(form => form.Add(self => self.Model, contact).Add(self => self.DataAnnotations, true)
            .AddChildContent<TbModelFields<Contact>>(fields => fields.Add(self => self.Model, contact)));

        cut.Find($"[data-name={property}] input").Change("");

        Assert.Equal(expected, typeof(Contact).GetProperty(property)!.GetValue(contact));
        Assert.Equal(property is nameof(Contact.Login) or nameof(Contact.Work),
            cut.FindAll("[data-part=error]").Count > 0);
    }

    [Fact]
    public void Fields_ShouldUseTheGivenWords_WhenLabelsNameTheChoicesAndTheCount()
    {
        var cut = Render<TbModelFields<Trip>>(parameters => parameters.Add(fields => fields.Model, new Trip())
            .Add(fields => fields.Labels, new() { Yes = "On", No = "Off", ItemCount = "{0} in all" }));

        Assert.Equal(["On", "Off"], cut.Tb().Select("Guided").Options);
        Assert.Equal("2 in all", cut.Tb().TextField("Stops").Text);
    }

    [Fact]
    public async Task Fields_ShouldShowTheAnnotationsMessages_WhenTheFormIsSubmitted()
    {
        _hike.Length = 80;
        var cut = RenderForm();

        await cut.Find("form").SubmitAsync();

        Assert.Contains("Trail name is required", cut.Find("[data-name=Name]").TextContent);
        Assert.Contains("must be between 1 and 50", cut.Find("[data-name=Length]").TextContent);
        Assert.Contains("Pick a pace", cut.Find("[data-name=Speed]").TextContent);
        Assert.Equal("true", cut.Find("[data-name=Start] input").GetAttribute("aria-required"));
        Assert.Empty(cut.FindAll("[data-name=Mode] [aria-required=true]"));
        Assert.Equal("true", cut.Find("[data-name=Name] input").GetAttribute("aria-required"));
    }

    [Theory]
    [InlineData("Mode", "Only brisk outings")]
    [InlineData("Start", "Pick a summer date")]
    public async Task Fields_ShouldShowAndPointToAnAnnotationsMessage_WhenAFieldThatCantBindToItsPropertyFails(
        string name, string message)
    {
        var cut = RenderOuting();

        await cut.Find("form").SubmitAsync();

        // A failed submit focuses the first field that is invalid and described by an error message.
        var control = cut.Find($"[data-name={name}] [aria-invalid=true]");
        var errors = control.GetAttribute("aria-describedby")!.Split(' ')
            .SelectMany(id => cut.FindAll($"[id='{id}'][data-part=error]"));
        Assert.Contains(errors, error => error.TextContent.Contains(message));
    }

    [Fact]
    public async Task Fields_ShouldClearAnAnnotationsMessage_WhenAnEnumFieldThatFailedIsFixed()
    {
        var cut = RenderOuting();
        await cut.Find("form").SubmitAsync();
        Assert.Contains("Only brisk outings", cut.Find("[data-name=Mode]").TextContent);

        await cut.Tb().Select("Mode").ChooseAsync("Brisk");

        Assert.Equal(Pace.Brisk, _outing.Mode);
        Assert.DoesNotContain("Only brisk outings", cut.Find("[data-name=Mode]").TextContent);
        Assert.Empty(cut.FindAll("[data-name=Mode] [aria-invalid=true]"));
    }

    [Fact]
    public async Task Fields_ShouldClearAPropertysMessage_WhenAFieldThatCantBindToItIsFixed()
    {
        _hike.Name = "Ridge loop";
        var cut = RenderForm();
        await cut.Find("form").SubmitAsync();
        Assert.Contains(_errors, error => error.Contains("Pick a pace"));

        await cut.Tb().Select("Speed").ChooseAsync("Brisk");

        Assert.Equal(Pace.Brisk, _hike.Speed);
        Assert.Empty(_errors);
    }

    [Fact]
    public void Fields_ShouldApplyAnOverride_WhenAModelFieldChangesALabelPlaceOrWidth()
    {
        var cut = RenderForm(builder =>
        {
            builder.AddContent(0, Override("Notes", set =>
            {
                set(nameof(TbModelField.Label), "Trip notes");
                set(nameof(TbModelField.HelperText), "Anything worth remembering.");
                set(nameof(TbModelField.Order), 0);
                set(nameof(TbModelField.Span), 5);
            }));
            builder.AddContent(1, Override("Public", set => set(nameof(TbModelField.Hidden), true)));
            builder.AddContent(2, Override("Name", set => set(nameof(TbModelField.ReadOnly), true)));
        }, columns: 2);

        Assert.Equal(["Notes", "Name", "Length", "Grade", "Code", "Speed", "Start", "Mode", "Packed", "Badge", "Email"],
            Names(cut));
        Assert.Equal("Trip notes", cut.Find("[data-name=Notes] label").TextContent.Trim());
        Assert.Contains("Anything worth remembering.", cut.Find("[data-name=Notes]").TextContent);
        Assert.Contains("--_tb-model-fields-span: 2;", cut.Find("[data-name=Notes]").GetAttribute("style"));
        Assert.Contains("--_tb-model-fields-columns: 2;", cut.Find(".tb-model-fields").GetAttribute("style"));
        Assert.True(cut.Find("[data-name=Name] input").HasAttribute("readonly"));
    }

    [Fact]
    public void Fields_ShouldFollowAnOverride_WhenItsLabelOrNameChangesAfterTheFirstRender()
    {
        var cut = RenderForm(Override("Notes", set => set(nameof(TbModelField.Label), "Trip notes")));

        cut.Render(parameters => parameters.Add(form => form.ChildContent,
            Fields(Override("Notes", set => set(nameof(TbModelField.Label), "Trail notes")))));
        Assert.Equal("Trail notes", cut.Find("[data-name=Notes] label").TextContent.Trim());
        cut.Render(parameters => parameters.Add(form => form.ChildContent,
            Fields(Override("Code", set => set(nameof(TbModelField.Label), "Trail notes")))));

        Assert.Equal("Notes", cut.Find("[data-name=Notes] label").TextContent.Trim());
        Assert.Equal("Trail notes", cut.Find("[data-name=Code] label").TextContent.Trim());
    }

    [Fact]
    public void Fields_ShouldDrawTheOverridesEditor_WhenAModelFieldGivesOne()
    {
        RenderFragment<ModelFieldContext> editor = context => builder =>
        {
            builder.OpenElement(0, "output");
            builder.AddAttribute(1, "data-custom", context.Name);
            builder.AddContent(2, $"{context.Label} | {context.HelperText} | {context.ReadOnly}");
            builder.CloseElement();
        };

        var cut = RenderForm(Override("Public", set => set(nameof(TbModelField.Editor), editor)));

        Assert.Equal("Public | Shown to everyone. | False",
            cut.Find("[data-name=Public] output[data-custom=Public]").TextContent);
        Assert.Empty(cut.FindAll("[data-name=Public] [role=switch]"));
    }

    [Fact]
    public void Fields_ShouldThrow_WhenAModelFieldNamesNoShownProperty()
    {
        var error = Assert.Throws<InvalidOperationException>(() => RenderForm(Override("Id", _ => { })));

        Assert.Contains("names Id", error.Message);
    }

    [Fact]
    public void ModelField_ShouldThrow_WhenItIsOutsideModelFields()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            Render<TbModelField>(parameters => parameters.Add(field => field.Name, "Name")));

        Assert.Contains("must be inside a TbModelFields", error.Message);
    }

    [Fact]
    public void LabelPosition_ShouldMarkTheFields_WhenTheLabelsSitAtTheStart()
    {
        var cut = Render<TbModelFields<Hike>>(parameters => parameters.Add(fields => fields.Model, _hike)
            .Add(fields => fields.LabelPosition, FieldLabelPosition.Start));
        var plain = Render<TbModelFields<Hike>>(parameters => parameters.Add(fields => fields.Model, _hike));

        Assert.Contains("tb-model-fields--labels-start", cut.Find(".tb-model-fields").ClassList);
        Assert.DoesNotContain("tb-model-fields--labels-start", plain.Find(".tb-model-fields").ClassList);
    }
}
