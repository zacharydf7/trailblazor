using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbPropertyGridTests : BunitContext
{
    private readonly Trail _trail = new();
    private readonly List<string> _changed = [];

    public TbPropertyGridTests() => this.AddTrailblazor();

    public enum Difficulty
    {
        Easy,
        Moderate,
        VeryHard,
    }

    [Flags]
    public enum Access
    {
        None = 0,
        Read = 1,
        Write = 2,
        Share = 4,
        ReadWrite = Read | Write,
    }

    [Flags]
    public enum Reach : ulong
    {
        None = 0,
        Far = 1UL << 63,
    }

    public sealed class Trail
    {
        public int Id { get; } = 7;

        public string Name { get; set; } = "Ridge loop";

        [Display(Name = "Length (km)", GroupName = "Route", Description = "Out and back.", Order = 1)]
        public double LengthKm { get; set; } = 12.5;

        [Category("Route")]
        public Difficulty Difficulty { get; set; } = Difficulty.Moderate;

        [Category("Status")]
        public bool Open { get; set; } = true;

        public DateOnly? Opened { get; set; }

        public string TrailURL { get; set; } = "trails/ridge";

        public bool IsAMember { get; set; }

        [ReadOnly(true)]
        public DateTime Created { get; set; } = new(2026, 1, 2, 3, 4, 0);

        public string Code { get; init; } = "R1";

        public Access Access { get; set; } = Access.Read | Access.Write;

        [Category("Status")]
        public Difficulty? Rating { get; set; } = Difficulty.Easy;

        public List<string> Tags { get; set; } = ["views"];

        [DataType("Color")]
        public string MapColor { get; set; } = "#336699";

        [Browsable(false)]
        public string Secret { get; set; } = "hidden";
    }

    public sealed class Address
    {
        public string City { get; set; } = "Boulder";

        [Display(Name = "Postal code")]
        public string PostalCode { get; set; } = "80302";
    }

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class Place
    {
        public string Name { get; set; } = "Trailhead";

        public Address Address { get; set; } = new();

        public Place? Next { get; set; }
    }

    public struct Spot
    {
        public double Latitude { get; set; }
    }

    public sealed class Hike
    {
        [Description("Where the hike starts.")]
        public Place Start { get; set; } = new() { Next = new() };

        [TypeConverter(typeof(ExpandableObjectConverter))]
        public Address Base { get; } = new();

        public Address Mail { get; set; } = new();

        public Place? End { get; set; }

        [ReadOnly(true), TypeConverter(typeof(ExpandableObjectConverter))]
        public Address Office { get; set; } = new();

        [TypeConverter(typeof(ExpandableObjectConverter))]
        public Spot Summit { get; set; }
    }

    [Fact]
    public void Render_ShouldListEachVisiblePropertyWithAnEditorForItsTypeUnderItsGroup_WhenGivenAModel()
    {
        var cut = RenderGrid();

        Assert.Equal("Trail", cut.Find("[role=group]").GetAttribute("aria-label"));
        Assert.Equal(["Id", "Name", "Opened", "TrailURL", "IsAMember", "Created", "Code", "Access", "Tags", "MapColor"],
            Names(cut.Find(".tb-property-grid"), direct: true));
        Assert.Equal(["Route", "Status"], cut.FindAll("[data-part=group-label]").Select(label => label.TextContent));
        // LengthKm has an Order, which puts it before a property without one.
        Assert.Equal(["LengthKm", "Difficulty"], Names(cut.FindAll("[data-part=group]")[0], direct: false));
        Assert.Equal(["Easy", "Moderate", "Very hard"], cut.Tb().PropertyGrid("Trail").Select("Difficulty").Options);
        Assert.Equal("Trail URL", Label(cut, "TrailURL"));
        Assert.Equal("Is a member", Label(cut, "IsAMember"));
        Assert.Equal("Length (km)", Label(cut, "LengthKm"));
        Assert.Contains("Out and back.", Property(cut, "LengthKm").TextContent);
        Assert.NotNull(Property(cut, "LengthKm").QuerySelector("input[type=number], input[role=spinbutton]"));
        Assert.NotNull(Property(cut, "Open").QuerySelector("[role=switch]"));
        Assert.NotNull(Property(cut, "Difficulty").QuerySelector("[role=combobox], select"));
        Assert.Empty(cut.FindAll("[data-name=Secret]"));
    }

    [Theory]
    [InlineData("Id")]
    [InlineData("Created")]
    [InlineData("Tags")]
    [InlineData("Code")]
    public void Render_ShouldMakeThePropertyReadOnly_WhenItHasNoSetterIsMarkedReadOnlyOrHasNoEditor(string name)
    {
        var cut = RenderGrid();

        Assert.True(Property(cut, name).QuerySelector("input")!.HasAttribute("readonly"));
    }

    [Fact]
    public async Task Change_ShouldSetThePropertyAndRaiseOnChange_WhenTheUserEditsIt()
    {
        var cut = RenderGrid();

        await cut.Tb().PropertyGrid("Trail").TextField("Name").EnterAsync("Lake path");
        await cut.Tb().PropertyGrid("Trail").NumberField("Length (km)").EnterAsync("8");
        await cut.Tb().PropertyGrid("Trail").Select("Difficulty").ChooseAsync("Very hard");
        await cut.Find("[data-name=Open] input").ChangeAsync(new ChangeEventArgs { Value = false });
        await cut.Tb().PropertyGrid("Trail").Select("Rating").ClearAsync();

        Assert.Equal(("Lake path", 8d, Difficulty.VeryHard, false, (Difficulty?)null),
            (_trail.Name, _trail.LengthKm, _trail.Difficulty, _trail.Open, _trail.Rating));
        Assert.Equal(["Name", "LengthKm", "Difficulty", "Open", "Rating"], _changed);
    }

    [Fact]
    public async Task Flags_ShouldCombineAndClearTheEnumsNames_WhenTheirBoxesAreCheckedAndUnchecked()
    {
        var cut = RenderGrid();
        var access = cut.Tb().PropertyGrid("Trail").CheckboxGroup("Access");
        Assert.Equal(["Read", "Write", "Read write"], access.Checked);

        await access.UncheckAsync("Write");
        Assert.Equal(Access.Read, _trail.Access);
        Assert.Equal(["Read"], access.Checked);
        await access.CheckAsync("Share");
        Assert.Equal(Access.Read | Access.Share, _trail.Access);
        await access.CheckAsync("Read write");
        Assert.Equal(Access.ReadWrite | Access.Share, _trail.Access);
        Assert.Equal(["Read", "Write", "Read write", "Share"], access.Checked);
        await access.UncheckAsync("Read write");
        Assert.Equal(Access.Share, _trail.Access);
        await access.CheckAsync("None");

        Assert.Equal(Access.None, _trail.Access);
        Assert.Equal(["None"], access.Checked);
        Assert.Equal(["Access", "Access", "Access", "Access", "Access"], _changed);
    }

    [Fact]
    public async Task Flags_ShouldLeaveTheValue_WhenNoneIsUncheckedWhileNothingElseIs()
    {
        _trail.Access = Access.None;
        var cut = RenderGrid();

        await cut.Tb().PropertyGrid("Trail").CheckboxGroup("Access").UncheckAsync("None");

        Assert.Equal(Access.None, _trail.Access);
        Assert.Empty(_changed);
    }

    [Fact]
    public async Task Flags_ShouldSetTheValue_WhenANullableEnumOrOneOnUlongIsChecked()
    {
        var values = new Dictionary<string, object?> { ["Access"] = null, ["Reach"] = Reach.None };
        Type[] types = [typeof(Access?), typeof(Reach)];
        var cut = Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Sharing")
            .Add(grid => grid.Fields, values.Keys.Zip(types, (name, type) => new PropertyGridField
            {
                Name = name, Type = type, Get = () => values[name], Set = value => values[name] = value,
            }).ToList()));
        Assert.Empty(cut.Tb().CheckboxGroup("Access").Checked);

        await cut.Tb().CheckboxGroup("Access").CheckAsync("None");
        await cut.Tb().CheckboxGroup("Reach").CheckAsync("Far");

        Assert.Equal(Access.None, values["Access"]);
        Assert.Equal(Reach.Far, values["Reach"]);
    }

    [Fact]
    public async Task Color_ShouldSetTheHex_WhenAColorIsChosenForAStringMarkedAsAColor()
    {
        var cut = RenderGrid();
        var color = cut.Tb().PropertyGrid("Trail").ColorPicker("Map color");
        Assert.Equal("#336699", color.Value);

        await color.ChooseAsync("#2f7d32");

        Assert.Equal("#2f7d32", _trail.MapColor);
        Assert.Equal(["MapColor"], _changed);
    }

    [Fact]
    public async Task Color_ShouldSetADrawingColorWithItsOpacity_WhenAColorIsChosen()
    {
        var marker = Color.FromArgb(128, 255, 0, 0);
        var cut = Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Map")
            .Add(grid => grid.Fields, [new PropertyGridField
            {
                Name = "Marker", Type = typeof(Color), Get = () => marker, Set = value => marker = (Color)value!,
            }]));
        var color = cut.Tb().ColorPicker("Marker");
        Assert.Equal("#ff000080", color.Value);

        await color.ChooseAsync("#33669940");

        Assert.Equal(Color.FromArgb(0x40, 0x33, 0x66, 0x99), marker);
    }

    [Fact]
    public async Task Color_ShouldClearANullableColorButLeaveAColor_WhenThePickerIsEmptied()
    {
        var values = new Dictionary<string, object?> { ["Fill"] = Color.Red, ["Stroke"] = (Color?)Color.Blue };
        Type[] types = [typeof(Color), typeof(Color?)];
        var cut = Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Map")
            .Add(grid => grid.Fields, values.Keys.Zip(types, (name, type) => new PropertyGridField
            {
                Name = name, Type = type, Get = () => values[name], Set = value => values[name] = value,
            }).ToList()));

        foreach (var picker in cut.FindComponents<TbColorPicker>())
        {
            await cut.InvokeAsync(() => picker.Instance.ValueChanged.InvokeAsync(null));
        }

        Assert.Equal(Color.Red, values["Fill"]);
        Assert.Null(values["Stroke"]);
    }

    [Fact]
    public async Task EditorTemplate_ShouldReplaceTheBuiltInEditorAndRaiseOnChange_WhenAFieldGivesOne()
    {
        var stars = 3;
        PropertyEditorContext? given = null;
        var cut = RenderTemplated(() => stars, value => stars = (int)value!, readOnly: false,
            context => given = context);
        Assert.Equal(("StarCount", 3, "Star count", "Out of five.", false),
            (given!.Name, given.Value, given.Label, given.Description, given.ReadOnly));

        await cut.Tb().PropertyGrid("Review").Rating("Star count").RateAsync(5);

        Assert.Empty(cut.FindComponents<TbNumberField<int>>());
        Assert.Equal(5, stars);
        Assert.Equal(["StarCount"], _changed);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task EditorTemplate_ShouldBeToldItIsReadOnlyAndSetNothing_WhenTheGridIsReadOnlyOrTheFieldCantBeSet(
        bool readOnly, bool canSet)
    {
        var stars = 3;
        PropertyEditorContext? given = null;
        RenderTemplated(() => stars, canSet ? value => stars = (int)value! : null, readOnly,
            context => given = context);

        await given!.SetAsync(5);

        Assert.True(given.ReadOnly);
        Assert.Equal(3, stars);
        Assert.Empty(_changed);
    }

    [Fact]
    public void Render_ShouldMakeEveryPropertyReadOnly_WhenReadOnlyIsSet()
    {
        var cut = RenderGrid(parameters => parameters.Add(grid => grid.ReadOnly, true));

        // A switch can't take readonly, so it uses aria-readonly; a color picker's panel turns its controls off.
        Assert.All(cut.FindAll("[data-part=property] input:not([type=hidden])"),
            input => Assert.True(input.HasAttribute("readonly") || input.GetAttribute("aria-readonly") == "true"
                || (input.Closest(".tb-popover__panel") is not null && input.HasAttribute("disabled"))));
    }

    [Fact]
    public async Task Fields_ShouldListAndSetTheGivenProperties_WhenGivenInPlaceOfReflection()
    {
        var settings = new Dictionary<string, object?> { ["units"] = "km", ["maxResults"] = 20 };
        var cut = Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Settings")
            .Add(grid => grid.Fields, settings.Select(setting => new PropertyGridField
            {
                Name = setting.Key, Type = setting.Value!.GetType(), Get = () => settings[setting.Key],
                Set = value => settings[setting.Key] = value, Group = setting.Key == "units" ? "Display" : null,
            }).ToList()));

        await cut.Tb().NumberField("Max results").EnterAsync("50");

        // The field without a group comes first, though it was listed second.
        Assert.Equal(["maxResults"], Names(cut.Find(".tb-property-grid"), direct: true));
        Assert.Equal(["maxResults", "units"], Names(cut.Find(".tb-property-grid"), direct: false));
        Assert.Equal(50, settings["maxResults"]);
    }

    [Fact]
    public async Task Change_ShouldSetADateButLeaveIt_WhenAnEditorForAValueThatCantBeEmptyIsCleared()
    {
        var day = new DateOnly(2026, 5, 1);
        var cut = Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Dates")
            .Add(grid => grid.Fields, [new PropertyGridField
            {
                Name = "Start", Type = typeof(DateOnly), Get = () => day, Set = value => day = (DateOnly)value!,
            }]));

        var picker = cut.FindComponent<TbDatePicker<DateOnly>>().Instance;
        await cut.InvokeAsync(() => picker.ValueChanged.InvokeAsync(null));
        Assert.Equal(new DateOnly(2026, 5, 1), day);
        await cut.InvokeAsync(() => picker.ValueChanged.InvokeAsync(new DateOnly(2026, 6, 1)));

        Assert.Equal(new DateOnly(2026, 6, 1), day);
    }

    [Fact]
    public async Task Change_ShouldSetTheValue_WhenTheEditorForItsTypeChanges()
    {
        var values = new Dictionary<string, object?>
        {
            ["Crew"] = 3, ["Distance"] = (long?)4, ["Fee"] = 1.5m, ["Start"] = new DateTime(2026, 5, 1, 8, 0, 0),
            ["Meet"] = null,
        };
        Type[] types = [typeof(int), typeof(long?), typeof(decimal), typeof(DateTime), typeof(TimeOnly?)];
        var cut = Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Shift")
            .Add(grid => grid.Fields, values.Keys.Zip(types, (name, type) => new PropertyGridField
            {
                Name = name, Type = type, Get = () => values[name], Set = value => values[name] = value,
            }).ToList()));

        await cut.InvokeAsync(() => cut.FindComponent<TbNumberField<int>>().Instance.ValueChanged.InvokeAsync(5));
        await cut.InvokeAsync(() => cut.FindComponent<TbNumberField<long?>>().Instance.ValueChanged.InvokeAsync(null));
        await cut.InvokeAsync(() => cut.FindComponent<TbNumberField<decimal>>().Instance.ValueChanged
            .InvokeAsync(2.25m));
        await cut.InvokeAsync(() => cut.FindComponent<TbDateTimePicker<DateTime>>().Instance.ValueChanged
            .InvokeAsync(new DateTime(2026, 5, 2, 9, 30, 0)));
        await cut.InvokeAsync(() => cut.FindComponent<TbTimePicker<TimeOnly>>().Instance.ValueChanged
            .InvokeAsync(new TimeOnly(7, 15)));

        Assert.Equal((5, (long?)null, 2.25m, new DateTime(2026, 5, 2, 9, 30, 0), (TimeOnly?)new TimeOnly(7, 15)),
            ((int)values["Crew"]!, (long?)values["Distance"], (decimal)values["Fee"]!, (DateTime)values["Start"]!,
                (TimeOnly?)values["Meet"]));
    }

    public sealed class Outing
    {
        public bool? Guided { get; set; }

        public float Grade { get; set; } = 2.5f;

        public short? Climb { get; set; } = 300;

        public byte Hikers { get; set; } = 4;

        public DateTimeOffset Leaves { get; set; } = new(2026, 5, 1, 8, 0, 0, TimeSpan.Zero);

        public TimeSpan Duration { get; set; } = new(1, 2, 30, 15);

        public TimeSpan? Delay { get; set; } = TimeSpan.FromMinutes(-5);
    }

    private static readonly string[] OutingChanges = ["Guided", "Grade", "Climb", "Hikers", "Leaves", "Duration", "Delay"];

    [Fact]
    public async Task Change_ShouldSetTheProperty_WhenItIsOneOfTheLessCommonTypes()
    {
        var outing = new Outing();
        var cut = Render<TbPropertyGrid<Outing>>(parameters => parameters.Add(grid => grid.Label, "Outing")
            .Add(grid => grid.Model, outing).Add(grid => grid.OnChange, field => _changed.Add(field.Name)));
        var grid = cut.Tb().PropertyGrid("Outing");
        Assert.Equal(["Yes", "No"], grid.Select("Guided").Options);
        Assert.Equal("1 d 2 h 30 min 15 s", grid.DurationField("Duration").Text);

        await grid.Select("Guided").ChooseAsync("No");
        await grid.NumberField("Grade").EnterAsync("3.5");
        await grid.NumberField("Climb").EnterAsync("");
        await grid.NumberField("Hikers").EnterAsync("6");
        await cut.InvokeAsync(() => cut.FindComponent<TbDateTimePicker<DateTimeOffset>>().Instance.ValueChanged
            .InvokeAsync(new DateTimeOffset(2026, 5, 2, 9, 30, 0, TimeSpan.Zero)));
        await grid.DurationField("Duration").EnterAsync("45 s");
        await grid.DurationField("Delay").EnterAsync("-10 min");

        Assert.Equal((false, 3.5f, null, 6, new DateTimeOffset(2026, 5, 2, 9, 30, 0, TimeSpan.Zero),
            TimeSpan.FromSeconds(45), TimeSpan.FromMinutes(-10)), (outing.Guided, outing.Grade, outing.Climb,
                (int)outing.Hikers, outing.Leaves, outing.Duration, outing.Delay));
        Assert.Equal(OutingChanges, _changed);
        await grid.Select("Guided").ClearAsync();
        Assert.Null(outing.Guided);
    }

    public sealed class Hut
    {
        public string[] Photos { get; set; } = ["door", "stove"];

        public HashSet<string> Rules { get; set; } = ["Boots off"];

        public IReadOnlyDictionary<string, int> Beds { get; } = new Dictionary<string, int>();

        public IQueryable<string> Guests { get; } = new[] { "Ada" }.AsQueryable();

        public List<string>? Notes { get; set; }

        public object Keeper { get; set; } = "Ada";

        public IEnumerable<string> Visitors { get; } = new[] { "Ben" }.Where(_ =>
            throw new InvalidOperationException("Counting the visitors would run this."));
    }

    [Fact]
    public void Render_ShouldCountACollectionsItems_WhenAPropertyHoldsOne()
    {
        var cut = Render<TbPropertyGrid<Hut>>(parameters => parameters.Add(grid => grid.Label, "Hut")
            .Add(grid => grid.Model, new Hut()));
        var grid = cut.Tb().PropertyGrid("Hut");

        Assert.Equal(("2 items", "1 item", "0 items", null), (grid.TextField("Photos").Text,
            grid.TextField("Rules").Text, grid.TextField("Beds").Text, grid.TextField("Notes").Text));
        Assert.True(grid.TextField("Photos").IsReadOnly);
        // Counting a query would run it.
        Assert.DoesNotContain("item", grid.TextField("Guests").Text);
        Assert.DoesNotContain("item", grid.TextField("Visitors").Text);
        Assert.Equal("Ada", grid.TextField("Keeper").Text);
    }

    [Fact]
    public void Render_ShouldUseTheGivenWords_WhenLabelsNameTheChoicesAndTheCount()
    {
        var cut = Render<TbPropertyGrid<Outing>>(parameters => parameters.Add(grid => grid.Label, "Outing")
            .Add(grid => grid.Model, new Outing()).Add(grid => grid.Labels, new() { Yes = "On", No = "Off" }));
        var hut = Render<TbPropertyGrid<Hut>>(parameters => parameters.Add(grid => grid.Label, "Hut")
            .Add(grid => grid.Model, new Hut()).Add(grid => grid.Labels, new() { ItemCount = "{0} in all" }));

        Assert.Equal(["On", "Off"], cut.Tb().Select("Guided").Options);
        Assert.Equal("2 in all", hut.Tb().TextField("Photos").Text);
    }

    public sealed class Booking
    {
        [Required, StringLength(10, ErrorMessage = "Keep the name to 10 letters"), Display(Prompt = "Lake hut")]
        public string Name { get; set; } = "Ridge";

        [Range(1, 12)]
        public int People { get; set; } = 2;

        [Range(1, 9, ErrorMessage = "{0} runs from {1} to {2} {{nights}}")]
        public int Nights { get; set; } = 1;

        [EmailAddress(ErrorMessage = "Not an email address"), DataType(DataType.EmailAddress)]
        public string? Contact { get; set; }

        [DataType(DataType.MultilineText)]
        public string? Notes { get; set; }

        [AllowedValues(true, ErrorMessage = "Agree to the rules first")]
        public bool Agreed { get; set; } = true;

        [Required(ErrorMessage = "Say whether you bring a dog")]
        public bool? Dog { get; set; } = false;

        [AllowedValues(Difficulty.Easy, ErrorMessage = "Only easy trails")]
        public Difficulty Trail { get; set; }

        [Range(typeof(DateOnly), "2026-06-01", "2026-09-30", ErrorMessage = "Open June to September")]
        public DateOnly Day { get; set; } = new(2026, 7, 1);

        [Required(ErrorMessage = "Pick an arrival time")]
        public TimeOnly? Arrives { get; set; } = new(15, 0);

        [Required(ErrorMessage = "Pick a meal")]
        public Meals? Meals { get; set; } = TbPropertyGridTests.Meals.Dinner;
    }

    [Flags]
    public enum Meals
    {
        Breakfast = 1,
        Dinner = 2,
    }

    private readonly Booking _booking = new();

    private IRenderedComponent<TbPropertyGrid<Booking>> RenderBooking(
        Action<ComponentParameterCollectionBuilder<TbPropertyGrid<Booking>>>? configure = null) =>
        Render<TbPropertyGrid<Booking>>(parameters =>
        {
            parameters.Add(grid => grid.Model, _booking).Add(grid => grid.Label, "Booking")
                .Add(grid => grid.OnChange, field => _changed.Add(field.Name));
            configure?.Invoke(parameters);
        });

    [Fact]
    public void Render_ShouldFollowTheAnnotations_WhenTheyHintAtOrLimitAValue()
    {
        var cut = RenderBooking();

        Assert.Equal("Lake hut", cut.Find("[data-name=Name] input").GetAttribute("placeholder"));
        Assert.Equal("true", cut.Find("[data-name=Name] input").GetAttribute("aria-required"));
        Assert.Equal(("1", "12"), (cut.Find("[data-name=People] input").GetAttribute("min"),
            cut.Find("[data-name=People] input").GetAttribute("max")));
        Assert.Equal("email", cut.Find("[data-name=Contact] input").GetAttribute("type"));
        Assert.Single(cut.FindAll("[data-name=Notes] textarea"));
    }

    [Fact]
    public async Task Change_ShouldKeepThePropertyAndSayWhy_WhenATextFailsItsAnnotations()
    {
        var cut = RenderBooking();
        var grid = cut.Tb().PropertyGrid("Booking");

        await grid.TextField("Name").EnterAsync("Ridge above the lake");
        await grid.TextField("Contact").EnterAsync("ada");

        Assert.Equal(("Ridge", null), (_booking.Name, _booking.Contact));
        Assert.Equal(("Ridge above the lake", "Keep the name to 10 letters"),
            (grid.TextField("Name").Text, grid.TextField("Name").Error));
        Assert.Equal(("ada", "Not an email address"), (grid.TextField("Contact").Text, grid.TextField("Contact").Error));
        Assert.Empty(_changed);

        await grid.TextField("Name").EnterAsync("Lake");
        Assert.Equal(("Lake", null), (_booking.Name, grid.TextField("Name").Error));
        Assert.Equal(["Name"], _changed);
    }

    [Fact]
    public async Task Change_ShouldSayTheValueIsRequiredOnce_WhenARequiredTextIsEmptied()
    {
        var cut = RenderBooking();
        var name = cut.Tb().PropertyGrid("Booking").TextField("Name");

        await name.EnterAsync("");

        Assert.Equal("Ridge", _booking.Name);
        Assert.Equal(["Name is required."], name.Errors);
    }

    // The grid's own editors leave out the app's ConvertEmptyStringToNull, which their property may not take.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Change_ShouldEmptyAnOptionalText_WhenItsAnnotationRefusesEmptyText(bool appConverts)
    {
        this.AddTrailblazor(options => options.Fields.ConvertEmptyStringToNull = appConverts);
        _booking.Contact = "ada@example.com";
        var cut = RenderBooking();
        var contact = cut.Tb().PropertyGrid("Booking").TextField("Contact");
        await contact.EnterAsync("ada");
        Assert.Equal("Not an email address", contact.Error);

        await contact.EnterAsync("");

        Assert.Null(contact.Error);
        Assert.Equal("", _booking.Contact);
        Assert.Equal(["Contact"], _changed);
    }

    [Fact]
    public async Task Search_ShouldKeepTheMessage_WhenAnEmptiedRequiredPropertyComesBack()
    {
        var cut = RenderBooking(parameters => parameters.Add(grid => grid.Searchable, true));
        var grid = cut.Tb().PropertyGrid("Booking");
        await grid.TextField("Name").EnterAsync("");

        await grid.TextField("Search properties").EnterAsync("People");
        await grid.TextField("Search properties").EnterAsync("");

        Assert.Equal(["Name is required."], grid.TextField("Name").Errors);
    }

    [Fact]
    public async Task Change_ShouldSetARefusedValueToo_WhenAChangeToAnotherPropertyMakesItAllowed()
    {
        int start = 6, end = 9;
        var cut = Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Hours")
            .Add(grid => grid.OnChange, field => _changed.Add(field.Name)).Add(grid => grid.Fields,
            [
                new() { Name = "Start", Type = typeof(int), Get = () => start, Set = value => start = (int)value! },
                new()
                {
                    Name = "End", Type = typeof(int), Get = () => end, Set = value => end = (int)value!,
                    Validate = value => (int)value! > start ? null : $"End after {start}",
                },
            ]));
        var grid = cut.Tb().PropertyGrid("Hours");
        await grid.NumberField("End").EnterAsync("4");
        await grid.NumberField("Start").EnterAsync("5");
        Assert.Equal((5, 9, "End after 5"), (start, end, grid.NumberField("End").Error));

        await grid.NumberField("Start").EnterAsync("3");

        Assert.Equal((3, 4, null), (start, end, grid.NumberField("End").Error));
        Assert.Equal(["Start", "Start", "End"], _changed);
    }

    [Fact]
    public async Task Change_ShouldLeaveARefusedValueAlone_WhenItsEditorHoldsOtherTextByThen()
    {
        int start = 6, end = 9;
        var cut = Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Hours")
            .Add(grid => grid.OnChange, field => _changed.Add(field.Name)).Add(grid => grid.Fields,
            [
                new() { Name = "Start", Type = typeof(int), Get = () => start, Set = value => start = (int)value! },
                new()
                {
                    Name = "End", Type = typeof(int), Get = () => end, Set = value => end = (int)value!,
                    Validate = value => (int)value! > start ? null : $"End after {start}",
                },
            ]));
        var grid = cut.Tb().PropertyGrid("Hours");
        await grid.NumberField("End").EnterAsync("4");
        await grid.NumberField("End").EnterAsync("lots");

        await grid.NumberField("Start").EnterAsync("3");

        Assert.Equal((3, 9), (start, end));
        Assert.Equal(["End must be a number."], grid.NumberField("End").Errors);
        Assert.Equal(["Start"], _changed);
    }

    [Fact]
    public async Task Change_ShouldReadOutEachMessageOnce_WhenValuesAreRefusedAndFixed()
    {
        object? size = 4;
        var cut = Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Tent")
            .Add(grid => grid.Fields, [new PropertyGridField
            {
                Name = "Size", Type = typeof(int?), Get = () => size, Set = value => size = value, Required = true,
                Max = 8, Validate = value => (int)value! % 2 == 0 ? null : "Tents sleep an even number",
            }]));
        var field = cut.Tb().PropertyGrid("Tent").NumberField("Size");

        await field.EnterAsync("");
        await field.EnterAsync("3");
        await field.EnterAsync("10");
        await field.EnterAsync("6");

        Assert.Equal(["Size is required.", "Tents sleep an even number", "Size must be at most 8."],
            Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Change_ShouldLeaveTheCheckToTheApp_WhenAModelsFieldIsGivenAnotherType()
    {
        var cut = RenderBooking(parameters => parameters.Add(grid => grid.Fields, [.. PropertyGridField.For(_booking)
            .Where(field => field.Name == "Name").Select(field => field with
            {
                Type = typeof(int?), Get = () => _booking.Name.Length, Set = value => _booking.Name = $"Hut {value}",
                Validate = value => value is 13 ? "Nobody books hut 13" : null,
            })]));
        var name = cut.Tb().PropertyGrid("Booking").NumberField("Name");

        await name.EnterAsync("13");
        Assert.Equal(["Nobody books hut 13"], name.Errors);
        await name.EnterAsync("7");

        Assert.Equal("Hut 7", _booking.Name);
    }

    [Fact]
    public async Task Change_ShouldNameTheFieldAndRunItsOwnCheckToo_WhenAModelsFieldIsGivenALabelAndACheck()
    {
        var cut = RenderBooking(parameters => parameters.Add(grid => grid.Fields, [.. PropertyGridField.For(_booking)
            .Select(field => field with
            {
                Label = $"The {field.Name}",
                Validate = value => value is "Lake" ? "Lake is full" : null,
            })]));
        var grid = cut.Tb().PropertyGrid("Booking");

        await grid.NumberField("The Nights").EnterAsync("20");
        Assert.Equal(["The Nights runs from 1 to 9 {nights}"], grid.NumberField("The Nights").Errors);
        await grid.TextField("The Name").EnterAsync("");
        Assert.Equal(["The Name is required."], grid.TextField("The Name").Errors);
        await grid.TextField("The Name").EnterAsync("Ridge above the lake");
        Assert.Equal(["Keep the name to 10 letters"], grid.TextField("The Name").Errors);
        await grid.TextField("The Name").EnterAsync("Lake");
        Assert.Equal(["Lake is full"], grid.TextField("The Name").Errors);
    }

    [Theory]
    [InlineData("People", "20", "People must be from 1 to 12.")]
    [InlineData("Nights", "20", "Nights runs from 1 to 9 {nights}")]
    public async Task Change_ShouldKeepTheNumberAndSayWhy_WhenItIsOutOfRange(string property, string typed,
        string message)
    {
        var cut = RenderBooking();
        var number = cut.Tb().PropertyGrid("Booking").NumberField(property);

        await number.EnterAsync(typed);

        Assert.Equal((2, 1), (_booking.People, _booking.Nights));
        Assert.Equal([message], number.Errors);
        Assert.Empty(_changed);
    }

    [Fact]
    public async Task Change_ShouldKeepThePropertyAndSayWhy_WhenAnotherKindOfEditorFailsItsAnnotations()
    {
        var cut = RenderBooking();
        var grid = cut.Tb().PropertyGrid("Booking");

        await cut.Find("[data-name=Agreed] input").ChangeAsync(new ChangeEventArgs { Value = false });
        await grid.Select("Dog").ClearAsync();
        await grid.Select("Trail").ChooseAsync("Very hard");
        await grid.DatePicker("Day").ChooseAsync(new DateOnly(2026, 12, 1));
        await grid.TimePicker("Arrives").EnterAsync("");
        await grid.CheckboxGroup("Meals").UncheckAsync("Dinner");

        Assert.Equal((true, (bool?)false, Difficulty.Easy, new DateOnly(2026, 7, 1), (TimeOnly?)new TimeOnly(15, 0),
            (Meals?)Meals.Dinner), (_booking.Agreed, _booking.Dog, _booking.Trail, _booking.Day, _booking.Arrives,
                _booking.Meals));
        Assert.Equal(["Agree to the rules first", "Say whether you bring a dog", "Only easy trails",
            "Open June to September", "Pick an arrival time", "Pick a meal"],
            cut.FindAll("[data-part=error]").Select(error => error.TextContent.Trim()));
        Assert.Empty(_changed);
    }

    [Fact]
    public async Task Change_ShouldClearTheMessageWithoutRaisingOnChange_WhenTheUserGoesBackToTheOldValue()
    {
        var cut = RenderBooking();
        var name = cut.Tb().PropertyGrid("Booking").TextField("Name");
        await name.EnterAsync("Ridge above the lake");

        await name.EnterAsync("Ridge");

        Assert.Null(name.Error);
        Assert.Empty(_changed);
    }

    [Fact]
    public async Task Render_ShouldDropARefusedValue_WhenTheAppSetsThePropertyOrShowsAnotherObject()
    {
        var cut = RenderBooking();
        var name = cut.Tb().PropertyGrid("Booking").TextField("Name");
        await name.EnterAsync("Ridge above the lake");
        cut.Render();
        Assert.Equal("Ridge above the lake", name.Text);

        _booking.Name = "Lake";
        cut.Render();
        Assert.Equal(("Lake", null), (name.Text, name.Error));

        await name.EnterAsync("Ridge above the lake");
        cut.Render(parameters => parameters.Add(grid => grid.Model, new Booking { Name = "Lake" }));
        Assert.Equal(("Lake", null), (name.Text, name.Error));
    }

    [Fact]
    public async Task Change_ShouldFollowTheFieldsOwnChecks_WhenAFieldIsWrittenByHand()
    {
        object? size = 4;
        var cut = Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Tent")
            .Add(grid => grid.Fields, [new PropertyGridField
            {
                Name = "Size", Type = typeof(int?), Get = () => size, Set = value => size = value, Required = true,
                RequiredMessage = "Say how many it sleeps", Max = 8,
                Validate = value => (int)value! % 2 == 0 ? null : "Tents sleep an even number",
            }]));
        var field = cut.Tb().PropertyGrid("Tent").NumberField("Size");

        await field.EnterAsync("3");
        Assert.Equal(["Tents sleep an even number"], field.Errors);
        await field.EnterAsync("10");
        Assert.Equal(["Size must be at most 8."], field.Errors);
        await field.EnterAsync("");
        Assert.Equal(["Say how many it sleeps"], field.Errors);
        await field.EnterAsync("lots");
        Assert.Equal(["Size must be a number."], field.Errors);
        Assert.Equal(4, size);
        await field.EnterAsync("6");

        Assert.Empty(field.Errors);
        Assert.Equal(6, size);
    }

    [Fact]
    public async Task EditorTemplate_ShouldBeToldWhyAValueIsRefused_WhenSetAsyncFailsTheCheck()
    {
        object? stars = 3;
        PropertyEditorContext? given = null;
        var cut = Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Review")
            .Add(grid => grid.Fields, [new PropertyGridField
            {
                Name = "Stars", Type = typeof(int?), Get = () => stars, Set = value => stars = value, Required = true,
                Validate = value => value is 1 ? "Say what went wrong first" : null,
                EditorTemplate = context => _ => given = context,
            }]));

        await cut.InvokeAsync(() => given!.SetAsync(1));
        Assert.Equal((1, "Say what went wrong first", 3), (given!.Value, given.Error, stars));
        await cut.InvokeAsync(() => given.SetAsync(null));
        Assert.Equal((null, "Stars is required.", 3), (given.Value, given.Error, stars));
        await cut.InvokeAsync(() => given.SetAsync(5));

        Assert.Equal((5, null, 5), (given.Value, given.Error, stars));
    }

    [Theory]
    [InlineData(null, true, "needs a Model or Fields")]
    [InlineData("", false, "needs a Label")]
    public void Render_ShouldNameWhatIsMissing_WhenTheModelOrLabelIsLeftOut(string? label, bool noModel, string message)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbPropertyGrid<Trail>>(parameters =>
            parameters.Add(grid => grid.Label, label ?? "Trail").Add(grid => grid.Model, noModel ? null : _trail)));

        Assert.Contains(message, error.Message);
    }

    [Fact]
    public void Render_ShouldGiveOnlyMarkedObjectsAButton_WhenTheirTypeOrPropertyIsMarkedExpandable()
    {
        var cut = RenderHike(new Hike());

        Assert.Equal(["Start", "Base", "Office"], cut.FindAll("[data-part=object-toggle]").Select(Choices.NameOf));
        Assert.Equal(["Start", "Base", "Mail", "End", "Office", "Summit"],
            Names(cut.Find(".tb-property-grid"), direct: true));
        // An unmarked class and a null object each show as one read-only value, as a type without an editor does.
        Assert.Equal((true, true, null), (cut.Tb().TextField("Mail").IsReadOnly, cut.Tb().TextField("End").IsReadOnly,
            cut.Tb().TextField("End").Text));
    }

    [Fact]
    public async Task Toggle_ShouldShowAndHideTheObjectsProperties_WhenItsButtonIsClicked()
    {
        var cut = RenderHike(new Hike());
        var start = cut.Tb().PropertyGrid("Hike", "Start");
        var button = start.Button("Start");
        var properties = cut.Find("[data-name=Start] > [data-part=object-properties]");
        Assert.Equal(("false", true),
            (button.Element.GetAttribute("aria-expanded"), properties.HasAttribute("hidden")));
        Assert.Empty(properties.Children);

        await button.ClickAsync();

        properties = cut.Find("[data-name=Start] > [data-part=object-properties]");
        Assert.Equal(("true", false),
            (button.Element.GetAttribute("aria-expanded"), properties.HasAttribute("hidden")));
        Assert.Equal((properties.Id, "group", "Start"),
            (button.Element.GetAttribute("aria-controls"), properties.GetAttribute("role"),
                properties.GetAttribute("aria-label")));
        Assert.Equal("Where the hike starts.",
            cut.Find($"[id='{button.Element.GetAttribute("aria-describedby")}']").TextContent);
        Assert.Equal(["Start.Name", "Start.Address", "Start.Next"], Names(properties, direct: true));
        await button.ClickAsync();
        Assert.Equal("false", button.Element.GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll("[data-name='Start.Name']"));
    }

    [Fact]
    public async Task Render_ShouldShowATypeAsAValueInsideItself_WhenAnObjectHoldsAnotherOfItsType()
    {
        var cut = RenderHike(new Hike());

        await cut.Tb().Button("Start").ClickAsync();

        // Start.Next is a Place inside a Place, so it isn't expanded again.
        Assert.Equal(["Start", "Base", "Office"], cut.FindAll("[data-part=object-toggle]").Select(Choices.NameOf));
        Assert.True(cut.Tb().PropertyGrid("Hike", "Start.Next").TextField("Next").IsReadOnly);
        Assert.Null(PropertyGridField.For(new Hike()).Single(field => field.Name == "Start").Fields!
            .Single(field => field.Name == "Start.Next").Fields);
    }

    [Fact]
    public async Task Change_ShouldSetTheNestedPropertyAndReportItsPath_WhenAFieldInsideAnObjectIsEdited()
    {
        var hike = new Hike();
        var cut = RenderHike(hike);
        await cut.Tb().Button("Base").ClickAsync();
        await cut.Tb().Button("Start").ClickAsync();

        // Both objects have a City, so the path tells them apart.
        await cut.Tb().PropertyGrid("Hike", "Base.City").TextField("City").EnterAsync("Denver");
        await cut.Tb().PropertyGrid("Hike", "Base.PostalCode").TextField("Postal code").EnterAsync("80202");
        await cut.Tb().PropertyGrid("Hike", "Start.Name").TextField("Name").EnterAsync("Lake gate");

        Assert.Equal(("Denver", "80202", "Lake gate", "Boulder"),
            (hike.Base.City, hike.Base.PostalCode, hike.Start.Name, hike.Office.City));
        Assert.Equal(["Base.City", "Base.PostalCode", "Start.Name"], _changed);
    }

    [Fact]
    public async Task Render_ShouldMakeAnObjectsPropertiesReadOnly_WhenTheObjectIsMarkedReadOnly()
    {
        var cut = RenderHike(new Hike());

        await cut.Tb().Button("Office").ClickAsync();
        await cut.Tb().Button("Base").ClickAsync();

        Assert.True(cut.Tb().PropertyGrid("Hike", "Office.City").TextField("City").IsReadOnly);
        // Base has no setter, but its object's properties can still be set.
        Assert.False(cut.Tb().PropertyGrid("Hike", "Base.City").TextField("City").IsReadOnly);
    }

    [Fact]
    public void Render_ShouldShowAStructAsOneReadOnlyValue_WhenItsPropertyIsMarkedExpandable()
    {
        var cut = RenderHike(new Hike());

        Assert.Empty(cut.FindAll("[data-name=Summit] [data-part=object-toggle]"));
        Assert.True(cut.Tb().TextField("Summit").IsReadOnly);
    }

    [Fact]
    public async Task Fields_ShouldListAHandBuiltObjectsFieldsInOrderAndReportTheirPath_WhenItsButtonIsClicked()
    {
        var city = "Boulder";
        var cut = RenderHandBuilt(new PropertyGridField
        {
            Name = "Trailhead", Type = typeof(object), Get = () => new object(),
            Fields =
            [
                new()
                {
                    Name = "Trailhead.City", Type = typeof(string), Get = () => city,
                    Set = value => city = (string)value!, Group = "Place",
                },
                new() { Name = "Trailhead.PostalCode", Type = typeof(string), Get = () => "80302" },
            ],
        });

        await cut.Tb().Button("Trailhead").ClickAsync();
        // A name that is a path is labeled by its last part.
        await cut.Tb().TextField("City").EnterAsync("Lyons");

        // Groups aren't shown inside an object.
        Assert.Equal(["Trailhead.City", "Trailhead.PostalCode"],
            Names(cut.Find("[data-part=object-properties]"), direct: true));
        Assert.Empty(cut.FindAll("[data-part=group-label]"));
        Assert.Equal("Lyons", city);
        Assert.Equal(["Trailhead.City"], _changed);
    }

    [Fact]
    public void Fields_ShouldShowAnEmptyReadOnlyValue_WhenTheObjectIsNull()
    {
        var cut = RenderHandBuilt(new PropertyGridField
        {
            Name = "Trailhead", Type = typeof(object), Get = () => null,
            Fields = [new() { Name = "Trailhead.City", Type = typeof(string), Get = () => "Boulder" }],
        });

        Assert.Empty(cut.FindAll("[data-part=object-toggle]"));
        Assert.Equal((true, null), (cut.Tb().TextField("Trailhead").IsReadOnly, cut.Tb().TextField("Trailhead").Text));
    }

    [Fact]
    public void Fields_ShouldGiveWayToTheTemplate_WhenAFieldHasBothFieldsAndAnEditorTemplate()
    {
        var cut = RenderHandBuilt(new PropertyGridField
        {
            Name = "Trailhead", Type = typeof(object), Get = () => new object(),
            Fields = [new() { Name = "Trailhead.City", Type = typeof(string), Get = () => "Boulder" }],
            EditorTemplate = context => builder => builder.AddMarkupContent(0, $"<p>{context.Label} summary</p>"),
        });

        Assert.Empty(cut.FindAll("[data-part=object-toggle]"));
        Assert.Equal("Trailhead summary", cut.Find("[data-name=Trailhead] p").TextContent);
    }

    [Fact]
    public void PropertyGrid_ShouldSayToOpenTheObject_WhenNoPropertyShownHasThePath()
    {
        var cut = RenderHike(new Hike());

        var error = Assert.Throws<InvalidOperationException>(() =>
            cut.Tb().PropertyGrid("Hike", "Start.Name").TextField("Name").Text);

        Assert.Contains("shows no property \"Start.Name\"; click the button of each object it is in first",
            error.Message);
    }

    [Fact]
    public async Task Search_ShouldShowOnlyThePropertiesWhoseLabelsHoldTheTextUnderTheirGroup_WhenTextIsTyped()
    {
        var cut = RenderGrid(parameters => parameters.Add(grid => grid.Searchable, true));
        var search = cut.Tb().PropertyGrid("Trail").TextField("Search properties");

        // Case and accents don't matter, and neither do the spaces around the text.
        await search.EnterAsync(" LÉNGTH ");

        Assert.Equal(["LengthKm"], Names(cut.Find(".tb-property-grid"), direct: false));
        Assert.Equal("Route", cut.Find("[data-part=group-label]").TextContent);
        Assert.Equal(["Results: 1"], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Search_ShouldLeaveThePauseToTheBrowserAndSearchAtOnceOnEnter_WhenTextIsTyped()
    {
        var cut = RenderGrid(parameters => parameters.Add(grid => grid.Searchable, true));
        var input = cut.Find("[data-part=search] input");

        Assert.Equal("300", input.GetAttribute("data-input-delay"));
        // Enter commits the text with a change event, which skips the wait.
        await input.ChangeAsync(new ChangeEventArgs { Value = "length" });

        Assert.Equal(["LengthKm"], Names(cut.Find(".tb-property-grid"), direct: false));
    }

    [Fact]
    public async Task Search_ShouldOpenTheObjectsAMatchIsInAndShowOnlyTheMatch_WhenANestedPropertyMatches()
    {
        var cut = RenderHike(new Hike(), searchable: true);

        await cut.Tb().PropertyGrid("Hike").TextField("Search properties").EnterAsync("postal");

        Assert.Equal(["Base", "Base.PostalCode", "Office", "Office.PostalCode"],
            Names(cut.Find(".tb-property-grid"), direct: false));
        Assert.Equal(["true", "true"],
            cut.FindAll("[data-part=object-toggle]").Select(button => button.GetAttribute("aria-expanded")));
        Assert.Equal("80302", cut.Tb().PropertyGrid("Hike", "Base.PostalCode").TextField("Postal code").Text);
        Assert.Equal(["Results: 2"], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Search_ShouldKeepEveryPropertyOfTheObject_WhenTheObjectsOwnLabelMatches()
    {
        var cut = RenderHike(new Hike(), searchable: true);

        await cut.Tb().PropertyGrid("Hike").TextField("Search properties").EnterAsync("start");
        // Nothing inside Start matches, so it stays closed until its button is clicked.
        Assert.Equal("false", cut.Tb().Button("Start").Element.GetAttribute("aria-expanded"));
        await cut.Tb().Button("Start").ClickAsync();

        Assert.Equal(["Start", "Start.Name", "Start.Address", "Start.Next"],
            Names(cut.Find(".tb-property-grid"), direct: false));
    }

    [Fact]
    public async Task Search_ShouldShowAndSayNoMatches_WhenNoPropertyMatches()
    {
        var cut = RenderGrid(parameters => parameters.Add(grid => grid.Searchable, true));

        await cut.Tb().PropertyGrid("Trail").TextField("Search properties").EnterAsync("altitude");

        Assert.Empty(cut.FindAll("[data-part=property], [data-part=group]"));
        Assert.Equal("No matches", cut.Find("[data-part=no-results]").TextContent);
        Assert.Equal(["No matches"], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Search_ShouldShowEveryPropertyWithItsObjectsAsTheyWere_WhenTheBoxIsCleared()
    {
        var cut = RenderHike(new Hike(), searchable: true);
        await cut.Tb().Button("Start").ClickAsync();
        var search = cut.Tb().PropertyGrid("Hike").TextField("Search properties");
        await search.EnterAsync("city");
        // Closing an object the search opened hides its match until the search changes.
        await cut.Tb().Button("Office").ClickAsync();
        Assert.Equal(["Base", "Base.City", "Office"], Names(cut.Find(".tb-property-grid"), direct: false));

        await search.EnterAsync("");

        Assert.Equal(["Start", "Start.Name", "Start.Address", "Start.Next", "Base", "Mail", "End", "Office", "Summit"],
            Names(cut.Find(".tb-property-grid"), direct: false));
        Assert.Empty(cut.FindAll("[data-part=no-results]"));
        // Nothing is said once the box is empty.
        Assert.Equal(["Results: 2"], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Search_ShouldPutAnObjectBackAsItWasBeforeTheSearch_WhenItsButtonWasPressedDuringIt(bool open)
    {
        var cut = RenderHike(new Hike(), searchable: true);
        if (open)
        {
            await cut.Tb().Button("Start").ClickAsync();
        }

        var search = cut.Tb().PropertyGrid("Hike").TextField("Search properties");
        // Start's own label matches and nothing inside it does, so the search leaves it as it was.
        await search.EnterAsync("start");
        await cut.Tb().Button("Start").ClickAsync();
        Assert.Equal(open ? "false" : "true", cut.Tb().Button("Start").Element.GetAttribute("aria-expanded"));
        await search.EnterAsync("");

        Assert.Equal(open ? "true" : "false", cut.Tb().Button("Start").Element.GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task Search_ShouldOpenEachObjectWithAMatchAgain_WhenTheTextChangesAfterOneWasClosed()
    {
        var cut = RenderHike(new Hike(), searchable: true);
        var search = cut.Tb().PropertyGrid("Hike").TextField("Search properties");
        await search.EnterAsync("city");

        // Its button opens a closed one again, and spaces around the text change no search.
        await cut.Tb().Button("Base").ClickAsync();
        await cut.Tb().Button("Base").ClickAsync();
        await cut.Tb().Button("Office").ClickAsync();
        await search.EnterAsync("city ");
        Assert.Equal(("true", "false"), (cut.Tb().Button("Base").Element.GetAttribute("aria-expanded"),
            cut.Tb().Button("Office").Element.GetAttribute("aria-expanded")));
        await search.EnterAsync("cit");

        Assert.Equal(["Base", "Base.City", "Office", "Office.City"],
            Names(cut.Find(".tb-property-grid"), direct: false));
    }

    [Fact]
    public async Task Search_ShouldUseTheGivenWordsAndCountEachSearch_WhenLabelsAndATelemetryNameAreGiven()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderGrid(parameters => parameters.Add(grid => grid.Searchable, true)
            .Add(grid => grid.TelemetryName, "trail-settings")
            .Add(grid => grid.Labels, new PropertyGridLabels
            {
                Search = "Find a setting", NoResults = "Nothing found", Results = "{0} found",
            }));
        var search = cut.Tb().PropertyGrid("Trail").TextField("Find a setting");

        await search.EnterAsync("open");
        await search.EnterAsync("open ");
        await search.EnterAsync("altitude");

        Assert.Equal("Find a setting", cut.Find("[data-part=search] input").GetAttribute("placeholder"));
        Assert.Equal("Nothing found", cut.Find("[data-part=no-results]").TextContent);
        Assert.Equal(["2 found", "Nothing found"], Services.GetRequiredService<FakeAnnouncer>().Polite);
        Assert.Equal(2, telemetry.Used("trail-settings", "search").Count);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Render_ShouldOfferTheSearchBoxOnlyOnceInteractive_WhenSearchableIsSet(bool interactive,
        bool disabled)
    {
        SetRendererInfo(new RendererInfo(interactive ? "Server" : "Static", interactive));

        var cut = RenderGrid(parameters => parameters.Add(grid => grid.Searchable, true));

        Assert.Equal(disabled, cut.Tb().PropertyGrid("Trail").TextField("Search properties").IsDisabled);
        Assert.Equal("search", cut.Find("[data-part=search] input").GetAttribute("type"));
    }

    [Fact]
    public void Render_ShouldOfferNoSearchBox_WhenSearchableIsLeftOff()
    {
        var cut = RenderGrid();

        Assert.Empty(cut.FindAll("[data-part=search]"));
    }

    [Fact]
    public void Grid_ShouldKeepTheAppsOwnFocusHandler_WhenGivenOne()
    {
        var left = 0;
        var cut = RenderGrid(grid => grid.AddUnmatched("onfocusout",
            EventCallback.Factory.Create<FocusEventArgs>(this, () => left++)));

        cut.Find("[data-part=property] input").FocusOut();

        Assert.Equal(1, left);
    }

    private IRenderedComponent<TbPropertyGrid<Hike>> RenderHike(Hike hike, bool searchable = false) =>
        Render<TbPropertyGrid<Hike>>(parameters => parameters.Add(grid => grid.Model, hike)
            .Add(grid => grid.Label, "Hike").Add(grid => grid.Searchable, searchable)
            .Add(grid => grid.OnChange, (PropertyGridField field) => _changed.Add(field.Name)));

    private IRenderedComponent<TbPropertyGrid<object>> RenderHandBuilt(PropertyGridField field) =>
        Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Trail")
            .Add(grid => grid.OnChange, (PropertyGridField changed) => _changed.Add(changed.Name))
            .Add(grid => grid.Fields, [field]));

    private IRenderedComponent<TbPropertyGrid<Trail>> RenderGrid(
        Action<ComponentParameterCollectionBuilder<TbPropertyGrid<Trail>>>? configure = null) =>
        Render<TbPropertyGrid<Trail>>(parameters =>
        {
            parameters.Add(grid => grid.Model, _trail).Add(grid => grid.Label, "Trail")
                .Add(grid => grid.OnChange, (PropertyGridField field) => _changed.Add(field.Name));
            configure?.Invoke(parameters);
        });

    private IRenderedComponent<TbPropertyGrid<object>> RenderTemplated(Func<object?> get, Action<object?>? set,
        bool readOnly, Action<PropertyEditorContext> seen) =>
        Render<TbPropertyGrid<object>>(parameters => parameters.Add(grid => grid.Label, "Review")
            .Add(grid => grid.ReadOnly, readOnly)
            .Add(grid => grid.OnChange, (PropertyGridField field) => _changed.Add(field.Name))
            .Add(grid => grid.Fields, [new PropertyGridField
            {
                Name = "StarCount", Type = typeof(int), Get = get, Set = set, Description = "Out of five.",
                EditorTemplate = context => builder =>
                {
                    seen(context);
                    builder.OpenComponent<TbRating>(0);
                    builder.AddComponentParameter(1, nameof(TbRating.Label), context.Label);
                    builder.AddComponentParameter(2, nameof(TbRating.Value), (int)context.Value!);
                    builder.AddComponentParameter(3, nameof(TbRating.ValueChanged),
                        EventCallback.Factory.Create<int>(this, value => context.SetAsync(value)));
                    builder.CloseComponent();
                },
            }]));

    private static AngleSharp.Dom.IElement Property(IRenderedComponent<TbPropertyGrid<Trail>> cut, string name) =>
        cut.Find($"[data-part=property][data-name={name}]");

    private static string Label(IRenderedComponent<TbPropertyGrid<Trail>> cut, string name) =>
        Property(cut, name).QuerySelector("label")!.TextContent.Trim();

    private static IEnumerable<string?> Names(AngleSharp.Dom.IElement scope, bool direct) =>
        scope.QuerySelectorAll(direct ? ":scope > [data-part=property]" : "[data-part=property]")
            .Select(property => property.GetAttribute("data-name"));
}
