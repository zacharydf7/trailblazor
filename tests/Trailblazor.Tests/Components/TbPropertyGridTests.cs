using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using Bunit;
using Microsoft.AspNetCore.Components;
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
