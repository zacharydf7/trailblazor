using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Trailblazor.Internal.Events;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Fields checked as focus leaves them.
public class TbFormValidateOnTests : BunitContext
{
    private const string Missing = "Name is required.";

    private readonly Trip _trip = new();
    private readonly EditContext _context;
    private readonly List<string?> _checked = [];
    private bool _touched;

    public TbFormValidateOnTests()
    {
        this.AddTrailblazor();
        _context = new(_trip);
    }

    [Fact]
    public async Task Leave_ShouldShowAndReadOutTheMessageOnce_WhenTheUserTabsPastARequiredField()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderForm();

        await Name(cut).LeaveAsync();
        await Name(cut).LeaveAsync();

        Assert.Equal([Missing], Name(cut).Errors);
        Assert.Single(announcer.FindAll("[role=status] p"), spoken => spoken.TextContent == Missing);
        Assert.False(_touched);
        Assert.False(_context.IsModified());
    }

    [Fact]
    public async Task Leave_ShouldShowTheMessage_WhenTheFieldBecameRequiredAfterItWasLeft()
    {
        var cut = RenderForm();
        await Code(cut).LeaveAsync();
        Assert.Empty(Code(cut).Errors);

        cut.FindComponents<TbTextField<string>>()[1].Render(field => field.Add(code => code.Required, true));
        await Code(cut).LeaveAsync();

        Assert.Equal(["Code is required."], Code(cut).Errors);
    }

    [Fact]
    public async Task Leave_ShouldWaitForTheEdit_WhenTheAppIsStillTakingTheValue()
    {
        this.AddTrailblazor(options => options.Fields.ValidateOn = ValidateOn.Blur);
        var taken = new TaskCompletionSource();
        var checks = 0;
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Name")
            .Add(field => field.Value, "").Add(field => field.ValueChanged, (string _) => taken.Task)
            .Add(field => field.Validation, _ =>
            {
                checks++;
                return [];
            }));

        var change = cut.Find("input").ChangeAsync(new() { Value = "Ada" });
        await cut.Tb().TextField("Name").LeaveAsync();
        Assert.Equal(0, checks);

        taken.SetResult();
        await change;
        Assert.Equal(1, checks);
    }

    [Fact]
    public async Task Leave_ShouldShowNothing_WhenTheUserIsInARichTextEditorsOwnDialog()
    {
        this.AddTrailblazor(options => options.Fields.ValidateOn = ValidateOn.Blur);
        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(field => field.Label, "Name")
            .Add(field => field.Required, true));
        var editor = cut.Tb().RichTextEditor("Name");

        var linking = cut.Find("[data-part=input]").TriggerEventAsync("ontbrichtextlink", new RichTextLinkEventArgs());
        await editor.LeaveAsync();
        Assert.Empty(editor.Errors);

        await cut.InvokeAsync(Services.GetRequiredService<IDialogService>().CloseAllAsync);
        await linking;
        await editor.LeaveAsync();
        Assert.Equal([Missing], editor.Errors);
    }

    [Theory]
    [InlineData(ValidateOn.Change, null, false)]
    [InlineData(ValidateOn.Blur, null, true)]
    [InlineData(ValidateOn.Blur, ValidateOn.Change, false)]
    [InlineData(ValidateOn.Change, ValidateOn.Blur, true)]
    public async Task Leave_ShouldFollowTheFormBeforeTheApp_WhenEitherIsSet(ValidateOn app, ValidateOn? form, bool shows)
    {
        this.AddTrailblazor(options => options.Fields.ValidateOn = app);
        var cut = RenderForm(form);

        await Name(cut).LeaveAsync();

        Assert.Equal(shows, Name(cut).IsInvalid);
    }

    [Fact]
    public async Task Leave_ShouldCheckTheField_WhenTheFormChangesToCheckOnLeaving()
    {
        var cut = RenderForm(ValidateOn.Change);

        cut.Render(parameters => parameters.Add(form => form.ValidateOn, ValidateOn.Blur));
        await Name(cut).LeaveAsync();

        Assert.Equal([Missing], Name(cut).Errors);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Leave_ShouldShowNothing_WhenTheUserCantChangeTheField(bool disabled, bool readOnly)
    {
        var cut = RenderForm();
        cut.Render(parameters => parameters.Add(form => form.Disabled, disabled).Add(form => form.ReadOnly, readOnly));

        await Name(cut).LeaveAsync();

        Assert.Empty(Name(cut).Errors);
        Assert.Empty(_checked);
    }

    [Fact]
    public async Task Leave_ShouldAskTheValidatorOnce_WhenTheFieldWasntCheckedYet()
    {
        var cut = RenderForm();

        await Code(cut).LeaveAsync();
        await Code(cut).LeaveAsync();
        Assert.Equal([nameof(Trip.Code)], _checked);
        cut.FindAll("input")[1].Change("PC12");
        await Code(cut).LeaveAsync();

        Assert.Equal([nameof(Trip.Code), nameof(Trip.Code)], _checked);
    }

    [Fact]
    public async Task Leave_ShouldCheckTheFieldAgain_WhenItsMessagesWereHiddenOrTheAppGaveItAValue()
    {
        var cut = RenderForm();
        await Name(cut).LeaveAsync();

        await cut.InvokeAsync(cut.Instance.ResetValidationAsync);
        Assert.Empty(Name(cut).Errors);
        await Name(cut).LeaveAsync();
        Assert.Equal([Missing], Name(cut).Errors);

        _trip.Name = "Ada";
        cut.Render();
        _trip.Name = "";
        cut.Render();
        Assert.Empty(Name(cut).Errors);
        await Name(cut).LeaveAsync();
        Assert.Equal([Missing], Name(cut).Errors);
    }

    [Fact]
    public async Task Leave_ShouldKeepTheServersMessage_WhenTheFieldShowsOne()
    {
        var cut = RenderForm();
        await cut.InvokeAsync(() => cut.Instance.ShowErrorsAsync(
            new Dictionary<string, string[]> { [nameof(Trip.Code)] = ["That code is taken."] }));

        await Code(cut).LeaveAsync();

        Assert.Equal(["That code is taken."], Code(cut).Errors);
    }

    [Fact]
    public async Task Leave_ShouldCheckTheField_WhenItIsOutsideAForm()
    {
        this.AddTrailblazor(options => options.Fields.ValidateOn = ValidateOn.Blur);
        var cut = Render<TbSelect<string>>(parameters => parameters.Add(field => field.Label, "Name")
            .Add(field => field.Required, true).Add(field => field.Items, ["Ada"]));

        await cut.Tb().Select("Name").LeaveAsync();

        Assert.Equal([Missing], cut.Tb().Select("Name").Errors);
    }

    private static TbTextFieldDriver Name(IRenderedComponent<TbForm> cut) => cut.Tb().TextField("Name");

    private static TbTextFieldDriver Code(IRenderedComponent<TbForm> cut) => cut.Tb().TextField("Code");

    private IRenderedComponent<TbForm> RenderForm(ValidateOn? validateOn = ValidateOn.Blur) =>
        Render<TbForm>(parameters => parameters.Add(form => form.EditContext, _context)
            .Add(form => form.ValidateOn, validateOn)
            .Add(form => form.IsTouchedChanged, (bool touched) => _touched = touched)
            .Add(form => form.Validator, (_, property, _) =>
            {
                _checked.Add(property);
                return Task.FromResult<IDictionary<string, string[]>>(new Dictionary<string, string[]>());
            })
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                AddField(builder, 0, "Name", _trip.Name, () => _trip.Name, required: true);
                AddField(builder, 10, "Code", _trip.Code, () => _trip.Code, required: false);
            })));

    private void AddField(RenderTreeBuilder builder, int sequence, string label, string value,
        Expression<Func<string>> property, bool required)
    {
        builder.OpenComponent<TbTextField<string>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbTextField<string>.Label), label);
        builder.AddComponentParameter(sequence + 2, nameof(TbTextField<string>.Value), value);
        builder.AddComponentParameter(sequence + 3, nameof(TbTextField<string>.ValueExpression), property);
        builder.AddComponentParameter(sequence + 4, nameof(TbTextField<string>.Required), required);
        builder.CloseComponent();
    }

    private sealed class Trip
    {
        public string Name { get; set; } = "";

        public string Code { get; set; } = "";
    }
}
