using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Errors found after a submit, such as a server's, shown with ShowErrorsAsync.
public class TbFormShowErrorsTests : BunitContext
{
    private const string Taken = "That email is taken.";
    private const string Wrong = "Wrong password.";
    private const string Down = "The server is down.";

    private readonly Account _account = new();
    private readonly string? _password = null;
    private bool _valid = true;
    private IReadOnlyList<string> _errors = [];
    private int _submits;

    public TbFormShowErrorsTests() => this.AddTrailblazor();

    [Theory]
    [InlineData("Email", "Email")]
    [InlineData("email", "Email")]
    [InlineData("Address.City", "City")]
    [InlineData("stops[1].address.city", "Second stop")]
    [InlineData("Password", "Password")]
    public async Task ShowErrors_ShouldShowTheMessageUnderTheField_WhenGivenItsName(string name, string label)
    {
        var cut = RenderForm();

        await ShowAsync(cut, (name, Taken));

        Assert.Equal(Taken, cut.Tb().TextField(label).Error);
        Assert.Equal([Taken], Shown(cut));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Zip")]
    [InlineData("City")]
    [InlineData("Address.Zip")]
    [InlineData("Address.Email")]
    [InlineData("Stops[7].Address.City")]
    public async Task ShowErrors_ShouldListAndReadOutTheMessage_WhenNoFieldHasTheName(string name)
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderForm(renderedOnly: true);

        await ShowAsync(cut, (name, Down));

        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Equal([Down], _errors);
        Assert.Equal(Down, cut.Find(".tb-validation-summary [data-part=item]").TextContent.Trim());
        Assert.Contains(Down, announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent));
    }

    [Fact]
    public async Task ShowErrors_ShouldFocusTheFirstField_WhenCalled()
    {
        var cut = RenderForm();

        await ShowAsync(cut, ("Email", Taken));

        cut.WaitForAssertion(() => JSInterop.VerifyInvoke("focusFirstError"));
    }

    [Fact]
    public async Task ShowErrors_ShouldReplaceTheEarlierMessages_WhenCalledAgain()
    {
        var cut = RenderForm();
        await ShowAsync(cut, ("Email", Taken));

        await ShowAsync(cut, ("Password", Wrong));

        Assert.Equal([Wrong], Shown(cut));
    }

    [Fact]
    public async Task Change_ShouldDropOnlyThatFieldsMessage_WhenErrorsAreShown()
    {
        var cut = RenderForm();
        await ShowAsync(cut, ("Email", Taken), ("Password", Wrong), ("", Down));

        await cut.Tb().TextField("Password").EnterAsync("trail");

        Assert.Equal([Taken], Shown(cut));
        Assert.Equal([Taken, Down], _errors.Order());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Submit_ShouldGoThroughAndDropTheMessages_WhenErrorsAreShown(bool onSubmit)
    {
        var cut = RenderForm(onSubmit);
        await ShowAsync(cut, ("Password", Wrong), ("", Down));
        Assert.True(_valid);

        await cut.Find("form").SubmitAsync();

        Assert.Equal(1, _submits);
        Assert.Empty(Shown(cut));
        Assert.Empty(_errors);
    }

    [Fact]
    public async Task Reset_ShouldDropTheMessages_WhenErrorsAreShown()
    {
        var cut = RenderForm();
        await ShowAsync(cut, ("Password", Wrong));

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Empty(Shown(cut));
    }

    [Fact]
    public async Task ResetValidation_ShouldDropTheMessages_WhenErrorsAreShown()
    {
        var cut = RenderForm();
        await ShowAsync(cut, ("Password", Wrong));

        await cut.InvokeAsync(() => cut.Instance.ResetValidationAsync());

        Assert.Empty(Shown(cut));
    }

    [Fact]
    public async Task Reset_ShouldNotCheckTheField_WhenItShowedAnErrorAndAValidatorIsInTheForm()
    {
        var model = new Required();
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, model)
            .Add(form => form.ChildContent, builder =>
            {
                builder.OpenComponent<DataAnnotationsValidator>(0);
                builder.CloseComponent();
                builder.OpenComponent<TbTextField<string>>(1);
                builder.AddComponentParameter(2, nameof(TbTextField<>.Label), "Email");
                builder.AddComponentParameter(3, nameof(TbTextField<>.Value), model.Email);
                builder.AddComponentParameter(4, nameof(TbTextField<>.ValueChanged),
                    EventCallback.Factory.Create<string>(this, value => model.Email = value));
                builder.AddComponentParameter(5, nameof(TbTextField<>.ValueExpression),
                    (Expression<Func<string?>>)(() => model.Email));
                builder.CloseComponent();
            }));
        await cut.Tb().TextField("Email").EnterAsync("robin");
        await ShowAsync(cut, ("Email", Taken));

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Empty(Shown(cut));
    }

    [Fact]
    public async Task Validate_ShouldDropTheMessages_WhenTheAppValidatesItsOwnEditContext()
    {
        var context = new EditContext(_account);
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, Fields));
        await ShowAsync(cut, ("Password", Wrong), ("", Down));

        Assert.True(await cut.InvokeAsync(context.Validate));
    }

    [Fact]
    public async Task Dispose_ShouldDropTheMessages_WhenTheEditContextOutlivesTheForm()
    {
        var context = new EditContext(_account);
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, Fields));
        var form = cut.Instance;
        await ShowAsync(cut, ("", Down));

        await DisposeComponentsAsync();
        Assert.Empty(context.GetValidationMessages());

        await form.ShowErrorsAsync(new Dictionary<string, string[]> { [""] = [Down] });
        Assert.Empty(context.GetValidationMessages());
    }

    [Fact]
    public async Task ShowErrors_ShouldReadOutTheMessage_WhenFocusIsAlreadyInTheField()
    {
        JSInterop.SetupModule("./_content/Trailblazor/form.js").Setup<string?>("focusFirstError", _ => true)
            .SetResult(Wrong);
        var announcer = Render<AnnouncerHost>();
        var cut = RenderForm();

        await ShowAsync(cut, ("Password", Wrong));

        announcer.WaitForAssertion(() => Assert.Equal(Wrong, announcer.Find("[role=status] p").TextContent));
    }

    private static IEnumerable<string> Shown(IRenderedComponent<TbForm> cut) =>
        cut.FindAll("[data-part=error]").Select(error => error.TextContent.Trim());

    private static Task ShowAsync(IRenderedComponent<TbForm> cut, params (string Name, string Message)[] errors) =>
        cut.InvokeAsync(() => cut.Instance.ShowErrorsAsync(
            errors.ToDictionary(error => error.Name, error => new[] { error.Message })));

    private IRenderedComponent<TbForm> RenderForm(bool onSubmit = false, bool renderedOnly = false) =>
        Render<TbForm>(parameters =>
        {
            parameters.Add(form => form.Model, _account).Add(form => form.ValidateRenderedFieldsOnly, renderedOnly)
                .Add(form => form.IsValidChanged, (bool valid) => _valid = valid)
                .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
                .Add(form => form.ChildContent, Fields);
            if (onSubmit)
            {
                parameters.Add(form => form.OnSubmit, (EditContext _) => _submits++);
            }
            else
            {
                parameters.Add(form => form.OnValidSubmit, (EditContext _) => _submits++);
            }
        });

    private void Fields(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbValidationSummary>(0);
        builder.CloseComponent();
        Add(builder, 1, "Email", () => _account.Email);
        Add(builder, 2, "City", () => _account.Address.City);
        Add(builder, 3, "Second stop", () => _account.Stops[1].Address.City);
        Add(builder, 4, "Password", () => _password);
    }

    private static void Add(RenderTreeBuilder builder, int region, string label, Expression<Func<string?>> value)
    {
        builder.OpenRegion(region);
        builder.OpenComponent<TbTextField<string>>(0);
        builder.AddComponentParameter(1, nameof(TbTextField<>.Label), label);
        builder.AddComponentParameter(2, nameof(TbTextField<>.ValueExpression), value);
        builder.CloseComponent();
        builder.CloseRegion();
    }

    private sealed class Required
    {
        [Required]
        public string? Email { get; set; }
    }

    private sealed class Account
    {
        public string? Email { get; set; }

        // No field shows it, though one shows the address's.
        public string? City { get; set; }

        public Address Address { get; } = new();

        public List<Stop> Stops { get; } = [new(), new()];
    }

    private sealed class Address
    {
        public string? City { get; set; }
    }

    private sealed class Stop
    {
        public Address Address { get; } = new();
    }
}
