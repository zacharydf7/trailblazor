using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;
#if NET11_0_OR_GREATER
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Validation;
#endif

namespace Trailblazor.Tests.Components;

// Models whose annotations hold resource keys, which options.Fields.AnnotationText finds the texts for.
public class AnnotationTextTests : BunitContext
{
    private readonly Dictionary<string, string> _texts = new()
    {
        ["StayName"] = "Nombre", ["StayNameHelp"] = "Como lo verán todos.", ["StayNameHint"] = "Costa norte",
        ["StayBasics"] = "Datos", ["NameNeeded"] = "Escribe {0}.", ["StayEmail"] = "Correo",
        ["EmailWrong"] = "{0} no es válido.", ["StringLengthAttribute_Error"] = "{0}: {1} letras como máximo.",
        ["KeyedStay_Nights_RangeAttribute_Error"] = "Entre {1} y {2}.",
        ["ConfirmName"] = "Repetir", ["CompareAttribute_Error"] = "{0} no coincide.",
        ["PhoneAttribute_Error"] = "{0} no es un teléfono.", ["TakenKey"] = "{0} ya existe.",
    };

    private readonly KeyedStay _stay = new();
    private readonly List<string> _asked = [];
    private IReadOnlyList<string> _errors = [];

    public AnnotationTextTests()
    {
        this.AddTrailblazor(options => options.Fields.AnnotationText = (model, key) =>
        {
            _asked.Add(key);
            return model.Name.StartsWith("Keyed", StringComparison.Ordinal) ? _texts.GetValueOrDefault(key) : null;
        });
#if NET11_0_OR_GREATER
        Services.AddValidation();
#endif
    }

    // .NET 11's own validation finds the texts too, once the app has a localizer; .NET 10's shows the keys.
    public static TheoryData<bool> Localizers =>
#if NET11_0_OR_GREATER
        [true, false];
#else
        [false];
#endif

    [Theory, MemberData(nameof(Localizers))]
    public async Task Fields_ShouldShowTheAppsMessages_WhenAFormChecksKeyedAnnotations(bool validatorLocalizes)
    {
        AddLocalizer(validatorLocalizes);
        (_stay.Email, _stay.Code) = ("nobody", "ABCDEF");
        var cut = RenderForm(form =>
        {
            AddText(form, 0, "Name", () => _stay.Name);
            AddText(form, 10, "Email", () => _stay.Email);
            AddText(form, 20, "Code", () => _stay.Code);
            form.OpenComponent<TbValidationSummary>(30);
            form.CloseComponent();
        });

        await cut.Find("form").SubmitAsync();

        string[] messages = ["Escribe Name.", "Correo no es válido.", "Code: 5 letras como máximo."];
        Assert.Equal(messages, new[] { "Name", "Email", "Code" }.Select(name => cut.Tb().TextField(name))
            .Select(field => Assert.Single(field.Errors)));
        Assert.Equal(messages, _errors);
        Assert.All(messages, message => Assert.Contains(message, cut.FindComponent<TbValidationSummary>().Markup));
    }

    [Theory, MemberData(nameof(Localizers))]
    public async Task Fields_ShouldShowTheAppsMessages_WhenTheyNameTheirProperties(bool validatorLocalizes)
    {
        AddLocalizer(validatorLocalizes);
        var account = new KeyedAccount { Password = "one", Confirm = "two", Phone = "none" };
        var cut = RenderForm(form =>
        {
            AddText(form, 0, "Confirm", () => account.Confirm);
            AddText(form, 10, "Phone", () => account.Phone);
        }, account);

        await cut.Find("form").SubmitAsync();
        // The message stays until the field is checked again, though the passwords match by now.
        account.Password = "two";
        cut.Render();

        Assert.Equal(["Repetir no coincide."], cut.Tb().TextField("Confirm").Errors);
        Assert.Equal(["Correo no es un teléfono."], cut.Tb().TextField("Phone").Errors);
        Assert.Equal(["Correo no es un teléfono.", "Repetir no coincide."], _errors.Order());
    }

    [Theory, MemberData(nameof(Localizers))]
    public async Task Errors_ShouldShowTheAppsMessage_WhenItsPropertyHasNoField(bool validatorLocalizes)
    {
        AddLocalizer(validatorLocalizes);
        var cut = RenderForm(form => AddText(form, 0, "Email", () => _stay.Email));

        await cut.Find("form").SubmitAsync();

        Assert.Equal(["Escribe Nombre."], _errors);
    }

    [Theory, MemberData(nameof(Localizers))]
    public async Task ModelFields_ShouldShowTheAppsTexts_WhenTheModelsAnnotationsUseKeys(bool validatorLocalizes)
    {
        AddLocalizer(validatorLocalizes);
        _stay.Email = "nobody";
        var cut = RenderForm(form =>
        {
            form.OpenComponent<TbModelFields<KeyedStay>>(0);
            form.AddComponentParameter(1, "Model", _stay);
            form.CloseComponent();
        });
        var name = cut.Tb().TextField("Nombre");

        await cut.Find("form").SubmitAsync();

        Assert.Equal("Datos", cut.Find("[data-part=group-label]").TextContent);
        Assert.Contains("Como lo verán todos.", name.Element.TextContent);
        Assert.Equal("Costa norte", name.Element.QuerySelector("input")!.GetAttribute("placeholder"));
        Assert.Equal(["Escribe Nombre."], name.Errors);
        Assert.Equal(["Correo no es válido."], cut.Tb().TextField("Correo").Errors);
        Assert.Equal(["Correo no es válido.", "Escribe Nombre."], _errors.Order());
    }

    [Fact]
    public async Task PropertyGrid_ShouldShowTheAppsTexts_WhenTheModelsAnnotationsUseKeys()
    {
        _stay.Name = "Ridge";
        var cut = Render<TbPropertyGrid<KeyedStay>>(parameters => parameters
            .Add(grid => grid.Model, _stay).Add(grid => grid.Label, "Stay"));
        var (name, email, code) =
            (cut.Tb().TextField("Nombre"), cut.Tb().TextField("Correo"), cut.Tb().TextField("Code"));

        await name.EnterAsync("");
        await email.EnterAsync("nobody");
        await code.EnterAsync("ABCDEF");
        await cut.Tb().NumberField("Nights").EnterAsync("12");

        Assert.Contains("Datos", cut.Find("[data-part=group-label]").TextContent);
        Assert.Contains("Como lo verán todos.", name.Element.TextContent);
        Assert.Equal(("Escribe Nombre.", "Correo no es válido.", "Code: 5 letras como máximo.", "Entre 1 y 9."),
            (name.Error, email.Error, code.Error, cut.Tb().NumberField("Nights").Error));
    }

    [Fact]
    public void PropertyGrid_ShouldKeepTheAppsOwnTexts_WhenItsFieldsSetThem()
    {
        // Texts that are also keys, which would change if they were looked up.
        var fields = PropertyGridField.For(_stay).Select(field => field.Name != "Name" ? field : field with
        {
            Label = "StayBasics", Description = "NameNeeded", Group = "EmailWrong", Placeholder = "TakenKey",
        });
        var cut = Render<TbPropertyGrid<KeyedStay>>(parameters => parameters
            .Add(grid => grid.Fields, [.. fields]).Add(grid => grid.Label, "Stay"));

        var name = cut.Tb().TextField("StayBasics").Element;
        Assert.Contains("NameNeeded", name.TextContent);
        Assert.Equal("TakenKey", name.QuerySelector("input")!.GetAttribute("placeholder"));
        Assert.Contains("EmailWrong", cut.Find("[data-part=group-label]").TextContent);
        Assert.NotNull(cut.Tb().TextField("Correo"));
    }

    [Fact]
    public async Task PropertyGrid_ShouldShowTheAppsTexts_WhenTheyAreForAnObjectInsideTheModel()
    {
        var cut = Render<TbPropertyGrid<KeyedBooking>>(parameters => parameters
            .Add(grid => grid.Model, new()).Add(grid => grid.Label, "Booking"));
        await cut.Find("[data-name=Account] button").ClickAsync();
        var confirm = cut.Tb().TextField("Repetir");

        await confirm.EnterAsync("two");

        Assert.Equal("Repetir no coincide.", confirm.Error);
    }

    [Theory, InlineData("nobody", "Email no es válido."), InlineData("", null)]
    public async Task DataGrid_ShouldShowTheAppsMessage_WhenAnEditFailsAKeyedAnnotation(string email, string? error)
    {
        _stay.Email = "ann@example.com";
        var cut = Render<TbDataGrid<KeyedStay>>(parameters => parameters.Add(grid => grid.Items, [_stay])
            .Add(grid => grid.AriaLabel, "Stays").Add(grid => grid.EditMode, GridEditMode.Cell)
            .Add(grid => grid.OnCellEdit, _ => { }).AddChildContent<TbColumn<KeyedStay, string?>>(column => column
                .Add(self => self.Field, stay => stay.Email).Add(self => self.Editable, true)));

        await cut.Tb().Grid("Stays").EditCellAsync("ann@example.com", "Email", cell => cell.TextField("Email")
            .EnterAsync(email));

        Assert.Equal(error, cut.FindAll("[data-part=editor]").Count == 0 ? null : cut.Tb().TextField("Email").Error);
    }

    [Fact]
    public void QueryBuilder_ShouldNameItsFieldsInTheAppsWords_WhenTheTypesAnnotationsUseKeys()
    {
        var cut = Render<TbQueryBuilder>(parameters => parameters.Add(builder => builder.Label, "Stays")
            .Add(builder => builder.Fields, QueryField.For<KeyedStay>())
            .Add(builder => builder.Value, new() { Conditions = [new("Name", FilterOperator.Contains, "Ridge")] }));

        Assert.Equal(["Nombre", "Correo", "Code", "Nights", "Site"], cut.Tb().Select("Field").Options);
    }

    [Fact]
    public void QueryBuilder_ShouldKeepTheAppsOwnName_WhenItsFieldSetsOne()
    {
        var name = QueryField.For<KeyedStay>().Single(field => field.Key == "Name");
        var cut = Render<TbQueryBuilder>(parameters => parameters.Add(builder => builder.Label, "Stays")
            .Add(builder => builder.Fields, [name with { Label = "StayEmail" }])
            .Add(builder => builder.Value, new() { Conditions = [new("Name", FilterOperator.Contains, "Ridge")] }));

        Assert.Equal(["StayEmail"], cut.Tb().Select("Field").Options);
    }

    [Theory]
    [InlineData("Falta", "NameNeeded", "KeyedStay_Name_RequiredAttribute_Error", "RequiredAttribute_Error")]
    [InlineData("Falta", "KeyedStay_Name_RequiredAttribute_Error", "KeyedStay_RequiredAttribute_Error")]
    [InlineData("Falta", "KeyedStay_RequiredAttribute_Error", "RequiredAttribute_Error")]
    [InlineData("Falta", "RequiredAttribute_Error")]
    [InlineData("NameNeeded")]
    public async Task Message_ShouldComeFromTheMostSpecificKey_WhenTheAppHasSeveral(string message,
        params string[] keys)
    {
        _texts.Remove("NameNeeded");
        foreach (var key in keys)
        {
            _texts[key] = key == keys[0] ? "Falta" : "Otro";
        }

        var cut = RenderForm(form => AddText(form, 0, "Name", () => _stay.Name));

        await cut.Find("form").SubmitAsync();

        Assert.Equal([message], cut.Tb().TextField("Name").Errors);
    }

    [Fact]
    public async Task Message_ShouldBeTheAnnotationsOwn_WhenTheKeysTextIsEmpty()
    {
        _texts["NameNeeded"] = "";
        var cut = RenderForm(form => AddText(form, 0, "Name", () => _stay.Name));

        await cut.Find("form").SubmitAsync();

        Assert.Equal(["NameNeeded"], cut.Tb().TextField("Name").Errors);
    }

#if NET11_0_OR_GREATER
    [Fact]
    public void PropertyGrid_ShouldShowTheAppsMessage_WhenAnAsyncAnnotationUsesAKey()
    {
        var checks = new NameChecks();
        Services.AddSingleton(checks);
        var cut = Render<TbPropertyGrid<KeyedLogin>>(parameters => parameters
            .Add(grid => grid.Model, new()).Add(grid => grid.Label, "Login"));

        cut.Find("[data-name=Name] input").Change("Lake");
        checks.Answer(free: false);

        cut.WaitForAssertion(() => Assert.Equal("Name ya existe.", cut.Tb().TextField("Name").Error));
    }

    private sealed class KeyedLogin
    {
        [FreeName(ErrorMessage = "TakenKey")]
        public string? Name { get; set; } = "Ridge";
    }
#endif

    [Fact]
    public void AnnotationText_ShouldNotBeAsked_WhenTheAnnotationHasAResourceType()
    {
        var cut = Render<TbPropertyGrid<KeyedStay>>(parameters => parameters
            .Add(grid => grid.Model, _stay).Add(grid => grid.Label, "Stay"));

        Assert.NotNull(cut.Tb().TextField("Site"));
        Assert.DoesNotContain(_asked, key => key is "Site" or "SiteLabel");
    }

    private void AddLocalizer(bool used)
    {
#if NET11_0_OR_GREATER
        if (used)
        {
            Services.AddSingleton<IStringLocalizerFactory>(new Localizers11(_texts));
        }
#endif
    }

    private IRenderedComponent<TbForm> RenderForm(RenderFragment content, object? model = null) =>
        Render<TbForm>(parameters => parameters.Add(form => form.Model, model ?? _stay)
            .Add(form => form.DataAnnotations, true)
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
            .AddChildContent(content));

    private static void AddText(RenderTreeBuilder form, int sequence, string label, Expression<Func<string?>> bound)
    {
        form.OpenRegion(sequence);
        form.OpenComponent<TbTextField<string?>>(0);
        form.AddComponentParameter(1, "Label", label);
        form.AddComponentParameter(2, "Value", bound.Compile()());
        form.AddComponentParameter(3, "ValueExpression", bound);
        form.CloseComponent();
        form.CloseRegion();
    }
}

public static class StayTexts
{
    public static string SiteLabel => "Site";
}

#if NET11_0_OR_GREATER
// AddValidation reads public, top-level types marked for its source generator.
[ValidatableType]
#endif
public sealed class KeyedStay
{
    [Required(ErrorMessage = "NameNeeded")]
    [Display(Name = "StayName", Description = "StayNameHelp", GroupName = "StayBasics", Prompt = "StayNameHint")]
    public string? Name { get; set; }

    [EmailAddress(ErrorMessage = "EmailWrong"), DisplayName("StayEmail")]
    public string? Email { get; set; }

    [StringLength(5)]
    public string? Code { get; set; }

    [Range(1, 9)]
    public int Nights { get; set; } = 1;

    [Display(Name = nameof(StayTexts.SiteLabel), ResourceType = typeof(StayTexts))]
    public string? Site { get; set; }
}

#if NET11_0_OR_GREATER
[ValidatableType]
#endif
public sealed class KeyedAccount
{
    [Display(Name = "PasswordName")]
    public string? Password { get; set; }

    [Compare(nameof(Password)), Display(Name = "ConfirmName")]
    public string? Confirm { get; set; }

    [Phone, DisplayName("StayEmail")]
    public string? Phone { get; set; }
}

public sealed class KeyedBooking
{
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public KeyedAccount Account { get; set; } = new() { Password = "one" };
}

#if NET11_0_OR_GREATER
file sealed class Localizers11(IReadOnlyDictionary<string, string> texts)
    : IStringLocalizerFactory, IStringLocalizer
{
    public LocalizedString this[string name] =>
        new(name, texts.GetValueOrDefault(name) ?? name, resourceNotFound: !texts.ContainsKey(name));

    public LocalizedString this[string name, params object[] arguments] => this[name];

    public IStringLocalizer Create(Type resourceSource) => this;

    public IStringLocalizer Create(string baseName, string location) => this;

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}
#endif
