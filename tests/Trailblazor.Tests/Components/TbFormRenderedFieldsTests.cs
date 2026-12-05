using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor.Tests.Components;

// One step of a wizard whose steps share a model: the form renders the Hut field, and Leader belongs to a later step.
public class TbFormRenderedFieldsTests : BunitContext
{
    private readonly Booking _booking = new();
    private readonly List<string?> _validatorCalls = [];
    private int _validSubmits;
    private int _invalidSubmits;
    private bool _valid;
    private IReadOnlyList<string> _errors = [];

    public TbFormRenderedFieldsTests() => this.AddTrailblazor();

    [Fact]
    public void Submit_ShouldRaiseOnValidSubmit_WhenTheRenderedFieldPassesAndAnotherStepsPropertyIsEmpty()
    {
        _booking.Hut = "Alder hut";
        var context = new EditContext(_booking);
        var cut = RenderStep(context);

        cut.Find("form").Submit();

        Assert.Equal((1, 0), (_validSubmits, _invalidSubmits));
        Assert.Empty(context.GetValidationMessages());
    }

    [Fact]
    public void Submit_ShouldShowOnlyTheRenderedFieldsMessageAndFocusIt_WhenTheRenderedFieldFails()
    {
        var context = new EditContext(_booking);
        var cut = RenderStep(context);

        cut.Find("form").Submit();

        Assert.Equal((0, 1), (_validSubmits, _invalidSubmits));
        Assert.Equal(["Hut is required."], _errors);
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));
        Assert.Empty(context.GetValidationMessages(new FieldIdentifier(_booking, nameof(Booking.Leader))));
        cut.WaitForAssertion(() =>
            Assert.Contains(JSInterop.Invocations, call => call.Identifier == "focusFirstError"));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void IsValid_ShouldCountOnlyTheRenderedFieldsWithTheOption_WhenGivenEachSetting(bool renderedOnly,
        bool valid)
    {
        _booking.Hut = "Alder hut";

        RenderStep(new EditContext(_booking), renderedOnly);

        Assert.Equal(valid, _valid);
    }

    [Fact]
    public void Submit_ShouldAskTheValidatorAboutTheRenderedPropertyOnly_WhenValidateRenderedFieldsOnlyIsSet()
    {
        _booking.Hut = "Alder hut";

        var cut = RenderStep(new EditContext(_booking), annotations: false, validator: Validate);
        cut.Find("form").Submit();

        Assert.Equal([nameof(Booking.Hut)], _validatorCalls);
        Assert.Equal(1, _validSubmits);
    }

    [Fact]
    public void Submit_ShouldRaiseOnValidSubmit_WhenOnlyAPropertyNoFieldRendersHasAMessage()
    {
        _booking.Hut = "Alder hut";
        var context = new EditContext(_booking);
        var cut = RenderStep(context);
        var server = new ValidationMessageStore(context);
        server.Add(new FieldIdentifier(_booking, nameof(Booking.Leader)), "That name is already booked.");

        cut.Find("form").Submit();

        Assert.Equal(1, _validSubmits);
        Assert.Empty(_errors);
    }

    [Fact]
    public void Submit_ShouldRaiseOnInvalidSubmit_WhenTheValidatorRejectsTheRenderedProperty()
    {
        _booking.Hut = "Closed hut";

        var cut = RenderStep(new EditContext(_booking), annotations: false, validator: (_, property, _) =>
            Task.FromResult<IDictionary<string, string[]>>(new Dictionary<string, string[]>
            {
                [property!] = ["Choose a hut that's open."],
            }));
        cut.Find("form").Submit();

        Assert.Equal((0, 1), (_validSubmits, _invalidSubmits));
        Assert.Equal(["Choose a hut that's open."], _errors);
    }

    [Fact]
    public void Submit_ShouldRaiseOnInvalidSubmit_WhenTheWholeModelHasAMessage()
    {
        _booking.Hut = "Alder hut";
        var context = new EditContext(_booking);
        var cut = RenderStep(context);
        var server = new ValidationMessageStore(context);
        server.Add(new FieldIdentifier(_booking, string.Empty), "The hut is full that night.");

        cut.Find("form").Submit();

        Assert.Equal((0, 1), (_validSubmits, _invalidSubmits));
        Assert.Equal(["The hut is full that night."], _errors);
    }

    [Fact]
    public void Submit_ShouldNotRaiseOnValidSubmit_WhenTheValidatorThrowsForTheRenderedProperty()
    {
        _booking.Hut = "Alder hut";
        var cut = RenderStep(new EditContext(_booking), annotations: false,
            validator: (_, _, _) => throw new InvalidOperationException("The rules service is down."));

        Assert.Throws<InvalidOperationException>(() => cut.Find("form").Submit());

        Assert.Equal(0, _validSubmits);
    }

    [Fact]
    public void Submit_ShouldLeaveTheFieldUntouched_WhenTheFormChecksItsRenderedFields()
    {
        var context = new EditContext(_booking);
        var cut = RenderStep(context);

        cut.Find("form").Submit();

        Assert.False(context.IsModified());
    }

    [Fact]
    public void Submit_ShouldKeepTheFieldModified_WhenTheUserEditedItBeforeTheCheck()
    {
        var context = new EditContext(_booking);
        var cut = RenderStep(context);
        cut.Find("input").Change("Alder hut");

        cut.Find("form").Submit();

        Assert.True(context.IsModified(new FieldIdentifier(_booking, nameof(Booking.Hut))));
    }

    private Task<IDictionary<string, string[]>> Validate(object model, string? property, CancellationToken token)
    {
        _validatorCalls.Add(property);
        return Task.FromResult<IDictionary<string, string[]>>(new Dictionary<string, string[]>
        {
            [nameof(Booking.Leader)] = ["Enter a name for the booking."],
        });
    }

    private IRenderedComponent<TbForm> RenderStep(EditContext context, bool renderedOnly = true,
        bool annotations = true,
        Func<object, string?, CancellationToken, Task<IDictionary<string, string[]>>>? validator = null) =>
        Render<TbForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.DataAnnotations, annotations).Add(form => form.ValidateRenderedFieldsOnly, renderedOnly)
            .Add(form => form.Validator, validator)
            .Add(form => form.IsValidChanged, (bool valid) => _valid = valid)
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
            .Add(form => form.OnValidSubmit, (EditContext _) => _validSubmits++)
            .Add(form => form.OnInvalidSubmit, (EditContext _) => _invalidSubmits++)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Hut");
                builder.AddAttribute(2, nameof(TbTextField<string>.Value), _booking.Hut);
                builder.AddAttribute(3, nameof(TbTextField<string>.ValueChanged),
                    EventCallback.Factory.Create<string>(this, value => _booking.Hut = value));
                builder.AddAttribute(4, nameof(TbTextField<string>.ValueExpression),
                    (Expression<Func<string>>)(() => _booking.Hut!));
                builder.CloseComponent();
            })));

    private sealed class Booking
    {
        [Required]
        public string? Hut { get; set; }

        [Required]
        public string? Leader { get; set; }
    }
}
