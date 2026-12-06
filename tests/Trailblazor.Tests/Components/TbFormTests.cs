using System.ComponentModel.DataAnnotations;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Validation;

namespace Trailblazor.Tests.Components;

public class TbFormTests : BunitContext
{
    private string? _name;
    private string? _nameError;
    private bool _valid = true;
    private IReadOnlyList<string> _errors = [];

    public TbFormTests()
    {
        this.AddTrailblazor();
        Services.AddSingleton(new TakenNames("Robin"));
        // Only Expedition is marked for it, so Trip is still checked the way an app without it would be.
        Services.AddValidation();
    }

    [Fact]
    public void Render_ShouldReportInvalidWithoutShowingMessages_WhenAFieldWouldFail()
    {
        var cut = RenderForm();

        Assert.False(_valid);
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Empty(_errors);
    }

    [Fact]
    public void Change_ShouldReportValid_WhenEveryFieldPasses()
    {
        var cut = RenderForm();

        cut.Find("input").Change("Robin");

        Assert.True(_valid);
    }

    [Fact]
    public void Submit_ShouldShowTheMessagesAndRaiseOnInvalidSubmit_WhenAFieldFails()
    {
        var invalid = 0;
        var cut = RenderForm(onInvalid: () => invalid++);

        cut.Find("form").Submit();

        Assert.Equal(1, invalid);
        Assert.Equal("Enter a name.", cut.Find("[data-part=error]").TextContent.Trim());
        Assert.Equal(["Enter a name."], _errors);
    }

    [Fact]
    public void Render_ShouldHideTheRequiredMarksButKeepTheFieldsRequired_WhenRequiredMarkersIsOff()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, builder =>
        {
            builder.OpenComponent<TbTextField<string>>(0);
            builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Name");
            builder.AddAttribute(2, nameof(TbTextField<string>.Required), true);
            builder.CloseComponent();
            builder.OpenComponent<TbLabel>(3);
            builder.AddAttribute(4, nameof(TbLabel.Text), "Trail");
            builder.AddAttribute(5, nameof(TbLabel.Required), true);
            builder.CloseComponent();
        }));
        Assert.Equal(2, cut.FindAll(".tb-field__required, .tb-label__required").Count);

        cut.Render(parameters => parameters.Add(form => form.RequiredMarkers, false));
        cut.Find("form").Submit();

        Assert.Empty(cut.FindAll(".tb-field__required, .tb-label__required"));
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-required"));
        Assert.Equal("Name is required.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Submit_ShouldDoNothingAndTurnOffItsButtons_WhenTheFormIsDisabled()
    {
        var valid = 0;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Disabled, true)
            .Add(form => form.OnValidSubmit, (EditContext _) => valid++)
            .Add(form => form.ChildContent, builder =>
            {
                foreach (var (sequence, type) in new[] { (0, ButtonType.Submit), (10, ButtonType.Reset),
                             (20, ButtonType.Button) })
                {
                    builder.OpenComponent<TbButton>(sequence);
                    builder.AddAttribute(sequence + 1, nameof(TbButton.Type), type);
                    builder.AddAttribute(sequence + 2, nameof(TbButton.ChildContent),
                        (RenderFragment)(text => text.AddContent(0, type.ToString())));
                    builder.CloseComponent();
                }
            }));

        cut.Find("form").Submit();

        Assert.Equal(0, valid);
        Assert.Equal([true, true, false], cut.FindAll("button").Select(button => button.HasAttribute("disabled")));
    }

    [Fact]
    public void Submit_ShouldTurnItsButtonBackOn_WhenTheFormIsEnabledAndTheButtonsParentDoesntRender()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Disabled, true)
            .Add(form => form.ChildContent, builder =>
            {
                builder.OpenComponent<FormActions>(0);
                builder.CloseComponent();
            }));
        Assert.True(cut.Find("button").HasAttribute("disabled"));

        cut.Render(parameters => parameters.Add(form => form.Disabled, false));

        Assert.False(cut.Find("button").HasAttribute("disabled"));
    }

    [Fact]
    public void Submit_ShouldRaiseOnValidSubmit_WhenEveryFieldPasses()
    {
        var valid = 0;
        var cut = RenderForm(onValid: () => valid++);
        cut.Find("input").Change("Robin");

        cut.Find("form").Submit();

        Assert.Equal(1, valid);
    }

    [Fact]
    public async Task ResetValidation_ShouldHideTheMessages_WhenTheyWereShown()
    {
        var cut = RenderForm();
        Assert.False(await cut.InvokeAsync(() => cut.Instance.ValidateAsync()));
        Assert.NotEmpty(cut.FindAll("[data-part=error]"));

        await cut.InvokeAsync(() => cut.Instance.ResetValidationAsync());

        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Empty(_errors);
    }

    [Fact]
    public void Reset_ShouldPutTheValueBackAndHideTheMessages_WhenTheFormResets()
    {
        _name = "Robin";
        var resets = 0;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.IsValid, _valid)
            .Add(form => form.IsValidChanged, (bool valid) => _valid = valid)
            .Add(form => form.OnReset, () => resets++)
            .Add(form => form.ChildContent, (RenderFragment)AddNameField));
        cut.Find("input").Change("");
        cut.Find("form").Submit();
        Assert.NotEmpty(cut.FindAll("[data-part=error]"));

        cut.Find("form").Reset();

        Assert.Equal("Robin", _name);
        Assert.Equal("Robin", cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.True(_valid);
        Assert.Equal(1, resets);
    }

    [Fact]
    public async Task Reset_ShouldShowNoMessage_WhenTheFirstValueWouldFail()
    {
        var cut = RenderForm();
        cut.Find("input").Change("Robin");

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Null(_name);
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.False(_valid);
    }

    [Fact]
    public async Task Reset_ShouldGoBackToTheParentsLatestValue_WhenTheParentSetOneAfterTheFirstRender()
    {
        var cut = RenderForm();
        _name = "Loaded";
        cut.Render();
        cut.Find("input").Change("Typed");

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Equal("Loaded", _name);
    }

    [Fact]
    public async Task Reset_ShouldKeepTheParentsError_WhenTheParentSetOne()
    {
        _name = "Robin";
        _nameError = "That name is taken.";
        var cut = RenderForm();

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Equal("That name is taken.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public async Task Reset_ShouldHideTheAnnotationsMessages_WhenGivenDataAnnotations()
    {
        var cut = RenderModelForm(new Trip());
        await cut.InvokeAsync(() => cut.Instance.ValidateAsync());
        Assert.NotEmpty(_errors);

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());
        Assert.Empty(_errors);

        Assert.False(await cut.InvokeAsync(() => cut.Instance.ValidateAsync()));
        Assert.NotEmpty(_errors);
    }

    [Fact]
    public async Task Reset_ShouldLeaveAValidatorsMessages_WhenTheValidatorAddedThem()
    {
        var model = new Trip();
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, model)
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<DataAnnotationsValidator>(0);
                builder.CloseComponent();
            })));
        await cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.NotEmpty(_errors);
    }

    [Fact]
    public async Task Reset_ShouldMarkTheFormUnmodified_WhenAFieldHadChanged()
    {
        var context = new EditContext(new Trip());
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, (RenderFragment)AddNameField));
        cut.Find("input").Change("Robin");
        Assert.True(context.IsModified());

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.False(context.IsModified());
    }

    [Fact]
    public async Task Reset_ShouldClearUnreadableDates_WhenCalledFromCode()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbDateRangePicker<DateOnly>>(0);
            builder.AddAttribute(1, nameof(TbDateRangePicker<DateOnly>.Label), "Dates");
            builder.AddAttribute(2, nameof(TbDateRangePicker<DateOnly>.Value),
                new DateRange<DateOnly>(new(2026, 6, 1), new(2026, 6, 5)));
            builder.CloseComponent();
        })));
        var first = cut.Find("[data-part=start-input]").GetAttribute("value");
        cut.Find("[data-part=start-input]").Change("not a date");
        Assert.Equal("not a date", cut.Find("[data-part=start-input]").GetAttribute("value"));

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Equal(first, cut.Find("[data-part=start-input]").GetAttribute("value"));
    }

    [Fact]
    public async Task Reset_ShouldClearAnAutocompletesUnreadableText_WhenItsValueStaysTheSame()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbAutocomplete<double?>>(0);
            builder.AddAttribute(1, nameof(TbAutocomplete<double?>.FreeText), true);
            builder.AddAttribute(2, nameof(TbAutocomplete<double?>.Value), (double?)5);
            builder.AddAttribute(3, nameof(TbAutocomplete<double?>.Items), (IEnumerable<double?>)[5, 10]);
            builder.CloseComponent();
        })));
        cut.Find("input").Input("abc");
        cut.Find("input").Change("abc");
        Assert.NotEmpty(cut.FindAll("[data-part=error]"));

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Equal("5", cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public async Task Reset_ShouldLetAValidatorCheckAgain_WhenTheValueChanged()
    {
        var trip = new Trip { Leader = "Sam" };
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, trip)
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<DataAnnotationsValidator>(0);
                builder.CloseComponent();
                builder.OpenComponent<TbTextField<string>>(1);
                builder.AddAttribute(2, nameof(TbTextField<string>.Value), trip.Leader);
                builder.AddAttribute(3, nameof(TbTextField<string>.ValueChanged),
                    EventCallback.Factory.Create<string>(this, value => trip.Leader = value));
                builder.AddAttribute(4, nameof(TbTextField<string>.ValueExpression),
                    (System.Linq.Expressions.Expression<Func<string>>)(() => trip.Leader!));
                builder.CloseComponent();
            })));
        cut.Find("input").Change("");
        Assert.NotEmpty(_errors);

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Equal("Sam", trip.Leader);
        Assert.Empty(_errors);
    }

    [Fact]
    public async Task Reset_ShouldNotAddAValidatorsMessage_WhenItWasntShowingOne()
    {
        var trip = new Trip();
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, trip)
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<DataAnnotationsValidator>(0);
                builder.CloseComponent();
                builder.OpenComponent<TbTextField<string>>(1);
                builder.AddAttribute(2, nameof(TbTextField<string>.Value), trip.Leader);
                builder.AddAttribute(3, nameof(TbTextField<string>.ValueChanged),
                    EventCallback.Factory.Create<string>(this, value => trip.Leader = value));
                builder.AddAttribute(4, nameof(TbTextField<string>.ValueExpression),
                    (System.Linq.Expressions.Expression<Func<string>>)(() => trip.Leader!));
                builder.CloseComponent();
            })));
        cut.Find("input").Change("Sam");

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Null(trip.Leader);
        Assert.Empty(_errors);
    }

    [Fact]
    public async Task Reset_ShouldNotAddAValidatorsMessage_WhenOnlyTheParentsErrorIsShowing()
    {
        var trip = new Trip();
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, trip)
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<DataAnnotationsValidator>(0);
                builder.CloseComponent();
                builder.OpenComponent<TbTextField<string>>(1);
                builder.AddAttribute(2, nameof(TbTextField<string>.Value), trip.Leader);
                builder.AddAttribute(3, nameof(TbTextField<string>.ValueChanged),
                    EventCallback.Factory.Create<string>(this, value => trip.Leader = value));
                builder.AddAttribute(4, nameof(TbTextField<string>.ValueExpression),
                    (System.Linq.Expressions.Expression<Func<string>>)(() => trip.Leader!));
                builder.AddAttribute(5, nameof(TbTextField<string>.Error), "That name is taken.");
                builder.CloseComponent();
            })));
        cut.Find("input").Change("Sam");

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Equal(["That name is taken."], _errors);
    }

    [Fact]
    public async Task Reset_ShouldNotFail_WhenAnEarlierFieldsResetRemovesAnAutocomplete()
    {
        var cut = Render<KindForm>();
        cut.Find("input").Change("Other");
        cut.FindAll("input")[1].Input("Rid");

        await cut.InvokeAsync(() => cut.FindComponent<TbForm>().Instance.ResetAsync());

        Assert.Single(cut.FindAll("input"));
        Assert.Equal("Trail", cut.Find("input").GetAttribute("value"));
    }

    // Takes no parameters, so nothing renders it again after the first time.
    private sealed class FormActions : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbButton>(0);
            builder.AddAttribute(1, nameof(TbButton.Type), ButtonType.Submit);
            builder.AddAttribute(2, nameof(TbButton.ChildContent),
                (RenderFragment)(text => text.AddContent(0, "Save")));
            builder.CloseComponent();
        }
    }

    // A field that shows another for one of its values, so resetting it can remove the other mid-reset.
    private sealed class KindForm : ComponentBase
    {
        private string? _kind = "Trail";

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbForm>(0);
            builder.AddComponentParameter(1, nameof(TbForm.ChildContent), (RenderFragment)(content =>
            {
                content.OpenComponent<TbTextField<string>>(0);
                content.AddComponentParameter(1, nameof(TbTextField<string>.Value), _kind);
                content.AddComponentParameter(2, nameof(TbTextField<string>.ValueChanged),
                    EventCallback.Factory.Create<string>(this, value => _kind = value));
                content.CloseComponent();
                if (_kind == "Other")
                {
                    content.OpenComponent<TbAutocomplete<string>>(3);
                    content.AddComponentParameter(4, nameof(TbAutocomplete<string>.Items),
                        (IEnumerable<string>)["Ridge"]);
                    content.CloseComponent();
                }
            }));
            builder.CloseComponent();
        }
    }

    [Fact]
    public async Task Reset_ShouldGoBackToAValueTheParentRewrote_WhenItAnsweredAnEdit()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbTextField<string>>(0);
            builder.AddAttribute(1, nameof(TbTextField<string>.Value), _name);
            builder.AddAttribute(2, nameof(TbTextField<string>.ValueChanged),
                EventCallback.Factory.Create<string>(this, value => _name = value?.Trim()));
            builder.CloseComponent();
        })));
        cut.Find("input").Change(" Sam ");
        cut.Render();

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Equal("Sam", _name);
        Assert.Equal("Sam", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public async Task Reset_ShouldReadOutNothing_WhenTheValueItGoesBackToWouldFail()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderForm();
        cut.Find("input").Change("Robin");

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Empty(announcer.FindAll("[role=status] p"));
    }

    [Fact]
    public async Task Reset_ShouldEmptyAFileUploadsPickerAndItsRejections_WhenCalled()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbFileUpload>(0);
            builder.AddAttribute(1, nameof(TbFileUpload.Label), "Map");
            builder.AddAttribute(2, nameof(TbFileUpload.Accept), ".pdf");
            builder.CloseComponent();
        })));
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("notes", "notes.txt"));
        Assert.NotEmpty(cut.FindAll("[data-part=rejected]"));

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Empty(cut.FindAll("[data-part=rejected]"));
        Assert.Single(JSInterop.Invocations["clearPicker"]);
    }

    [Fact]
    public void Submit_ShouldRaiseOnInvalidSubmitWithTheParentsError_WhenTheParentSetsOne()
    {
        _name = "Robin";
        _nameError = "That name is taken.";
        var invalid = 0;
        var valid = 0;
        var cut = RenderForm(onValid: () => valid++, onInvalid: () => invalid++);

        cut.Find("form").Submit();

        Assert.Equal((0, 1), (valid, invalid));
        Assert.False(_valid);
        Assert.Equal(["That name is taken."], _errors);
    }

    [Fact]
    public async Task ResetValidation_ShouldKeepTheParentsError_WhenTheParentSetOne()
    {
        _nameError = "That name is taken.";
        var cut = RenderForm();
        await cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        await cut.InvokeAsync(() => cut.Instance.ResetValidationAsync());

        Assert.Equal("That name is taken.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldReportValidAndHideTheError_WhenTheParentClearsItsError()
    {
        _name = "Robin";
        _nameError = "That name is taken.";
        var cut = RenderForm();
        Assert.False(_valid);

        _nameError = null;
        cut.Render();

        Assert.True(_valid);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public async Task Validate_ShouldShowTheModelsValidatorMessages_WhenGivenAModel()
    {
        var cut = RenderModelForm(new Trip());

        Assert.False(await cut.InvokeAsync(() => cut.Instance.ValidateAsync()));

        Assert.Equal(["The Leader field is required."], _errors);
    }

    [Fact]
    public void Render_ShouldCheckTheModelsAnnotationsWithoutShowingMessages_WhenGivenAModel()
    {
        RenderModelForm(new Trip());

        Assert.False(_valid);
        Assert.Empty(_errors);
    }

    [Fact]
    public async Task ResetValidation_ShouldLeaveAValidatorsMessages_WhenTheValidatorAddedThem()
    {
        var cut = RenderModelForm(new Trip());
        await cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        await cut.InvokeAsync(() => cut.Instance.ResetValidationAsync());

        Assert.Equal(["The Leader field is required."], _errors);
    }

    [Fact]
    public void Render_ShouldReportInvalid_WhenTheParentEmptiesAField()
    {
        _name = "Robin";
        var cut = RenderForm();
        Assert.True(_valid);

        _name = null;
        cut.Render(parameters => parameters.Add(form => form.IsValid, _valid));

        Assert.False(_valid);
    }

    [Fact]
    public void Change_ShouldPassAFailingCallbackToTheRenderer_WhenAFieldChanges()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.IsValid, false)
            .Add(form => form.IsValidChanged, (bool _) => throw new InvalidOperationException("Callback failed."))
            .Add(form => form.ChildContent, (RenderFragment)AddNameField));

        var failure = Assert.Throws<InvalidOperationException>(() => cut.Find("input").Change("Robin"));

        Assert.Equal("Callback failed.", failure.Message);
    }

    [Theory]
    [InlineData(Binding.None)]
    [InlineData(Binding.Sync)]
    [InlineData(Binding.Async)]
    public void Input_ShouldReportOnceAndCheckTheModelOnce_WhenAKeystrokeChangesAFieldThatUpdatesOnInput(Binding binding)
    {
        var cut = Render<CountedHikeForm>(parameters => parameters.Add(form => form.Binding, binding));
        var host = cut.Instance;
        var (reports, checks) = (host.Reports, host.Hike.Checks);

        cut.Find("input").Input("R");

        Assert.Equal("R", host.Hike.Name);
        Assert.Equal((reports + 2, checks + 1), (host.Reports, host.Hike.Checks));
    }

    [Fact]
    public async Task Input_ShouldReportAnotherFieldsChange_WhenAFieldsEditWaitsOnItsHandler()
    {
        var cut = Render<CountedHikeForm>(parameters => parameters.Add(form => form.Binding, Binding.Async));
        var host = cut.Instance;
        host.Hold = new TaskCompletionSource();
        var held = cut.Find("input").InputAsync(new ChangeEventArgs { Value = "R" });
        Assert.True(host.Valid);

        cut.FindAll("input")[1].Change("Far too long a note");

        Assert.False(host.Valid);
        host.Hold.SetResult();
        await held;
    }

    [Fact]
    public async Task Reset_ShouldReportOnceAndCheckTheModelOnce_WhenTheFormIsBound()
    {
        var cut = Render<CountedHikeForm>(parameters => parameters.Add(form => form.Binding, Binding.Sync));
        cut.Find("input").Input("R");
        var host = cut.Instance;
        var (reports, checks) = (host.Reports, host.Hike.Checks);

        await cut.InvokeAsync(() => cut.FindComponent<TbForm>().Instance.ResetAsync());

        Assert.Equal((reports + 1, checks + 1), (host.Reports, host.Hike.Checks));
    }

    [Fact]
    public async Task Validate_ShouldReportOnce_WhenTheValidatorAndTheFormBothRaiseEvents()
    {
        var cut = Render<CountedHikeForm>(parameters => parameters.Add(form => form.Binding, Binding.Sync));
        var host = cut.Instance;
        var (reports, checks) = (host.Reports, host.Hike.Checks);

        await cut.InvokeAsync(() => cut.FindComponent<TbForm>().Instance.ValidateAsync());

        Assert.Equal((reports + 2, checks + 2), (host.Reports, host.Hike.Checks));
    }

    [Fact]
    public async Task ResetValidation_ShouldReuseTheModelsCheck_WhenOnlyTheShownMessagesChange()
    {
        var cut = Render<CountedHikeForm>();
        var (reports, checks) = (cut.Instance.Reports, cut.Instance.Hike.Checks);

        await cut.InvokeAsync(() => cut.FindComponent<TbForm>().Instance.ResetValidationAsync());

        Assert.Equal((reports + 1, checks), (cut.Instance.Reports, cut.Instance.Hike.Checks));
    }

    [Fact]
    public async Task Validate_ShouldCheckTheModelAgain_WhenCodeChangedItWithoutAFieldReportingIt()
    {
        var cut = Render<CountedHikeForm>(parameters => parameters.Add(form => form.Binding, Binding.Sync));
        var hike = cut.Instance.Hike;
        hike.Blocked = true;
        cut.Render();
        Assert.False(cut.Instance.Valid);
        hike.Blocked = false;

        var valid = await cut.InvokeAsync(() => cut.FindComponent<TbForm>().Instance.ValidateAsync());

        Assert.True(valid);
        Assert.True(cut.Instance.Valid);
    }

    [Fact]
    public void Submit_ShouldLeaveValidatingToTheHandler_WhenGivenOnSubmit()
    {
        var submitted = 0;
        var cut = RenderForm(onSubmit: () => submitted++);

        cut.Find("form").Submit();

        Assert.Equal(1, submitted);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void FocusFirstError_ShouldFocusTheFirstFieldWithAMessage_WhenOnSubmitCallsItOnAnInteractivePage()
    {
        var cut = RenderFormThatFocusesItsFirstError();

        cut.Find("form").Submit();

        var id = cut.Find("form").Id;
        cut.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations,
            call => call.Identifier == "focusFirstError" && Equals(call.Arguments.Single(), id)));
    }

    [Fact]
    public void FocusFirstError_ShouldMarkTheFormForTheStaticScript_WhenOnSubmitCallsItOnAStaticPage()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = RenderFormThatFocusesItsFirstError();

        cut.Find("form").Submit();

        Assert.True(cut.Find("form").HasAttribute("data-tb-focus-error"));
        Assert.Equal("Enter a name.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Render_ShouldThrow_WhenGivenOnSubmitWithOnValidSubmitOrOnInvalidSubmit(bool valid, bool invalid)
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            RenderForm(onValid: valid ? () => { } : null, onInvalid: invalid ? () => { } : null, onSubmit: () => { }));

        Assert.Contains("takes OnSubmit or the other two, not both", error.Message);
    }

    [Fact]
    public void Render_ShouldCheckTheModelWithTheAppsServices_WhenAnAnnotationNeedsOne()
    {
        RenderModelForm(new Trip { Leader = "Robin" });

        Assert.False(_valid);
    }

    [Fact]
    public async Task Validate_ShouldAgreeWithIsValid_WhenTheModelsAnnotationsArentValidated()
    {
        var cut = RenderModelForm(new Trip(), annotations: false);

        Assert.True(_valid);
        Assert.True(await cut.InvokeAsync(() => cut.Instance.ValidateAsync()));
    }

    [Fact]
    public void Validate_ShouldCountAFieldWithNoBinding_WhenItIsInAPlainEditForm()
    {
        var context = new EditContext(new object());
        Render<EditForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.ChildContent, (RenderFragment<EditContext>)(_ => AddNameField)));

        Assert.False(context.Validate());

        Assert.Equal(["Enter a name."], context.GetValidationMessages());
    }

    [Fact]
    public async Task Render_ShouldCheckNestedObjectsAsTheValidatorDoes_WhenTheModelIsRegisteredForValidation()
    {
        var cut = RenderModelForm(new Expedition());

        Assert.False(_valid);
        Assert.False(await cut.InvokeAsync(() => cut.Instance.ValidateAsync()));
        Assert.Equal(["The Site field is required."], _errors);
    }

    [Fact]
    public void Render_ShouldReportValid_WhenARegisteredModelsNestedObjectsPass()
    {
        RenderModelForm(new Expedition { Camp = { Site = "Lakeshore" } });

        Assert.True(_valid);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Validate_ShouldShowTheFieldsRequiredMessage_WhenTheModelRequiresAFieldTheUserCantChange(
        bool disabled, bool readOnly)
    {
        _leaderDisabled = disabled;
        var cut = RenderLeaderForm(new EditContext(new Trip()), readOnly);

        await cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        Assert.Equal("Leader is required.", cut.Find("[data-part=error]").TextContent);
        Assert.Equal(["Leader is required."], _errors);
    }

    [Fact]
    public async Task Field_ShouldShowItsRequiredMessage_WhenCodeEmptiesTheModelBeforeTheFieldChecksIt()
    {
        var trip = new Trip { Leader = "Sam" };
        var context = new EditContext(trip);
        var cut = RenderLeaderForm(context);

        trip.Leader = null;
        await cut.InvokeAsync(() => context.NotifyFieldChanged(new FieldIdentifier(trip, nameof(Trip.Leader))));

        Assert.Equal("Leader is required.", cut.Find("[data-part=error]").TextContent);
        Assert.Equal(["Leader is required."], _errors);
    }

    [Fact]
    public async Task Field_ShouldShowOneRequiredMessage_WhenItBecomesDisabledAfterItCheckedItself()
    {
        var context = new EditContext(new Trip());
        var cut = RenderLeaderForm(context);
        await cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        _leaderDisabled = true;
        cut.Render();

        Assert.Equal(["Leader is required."], cut.FindAll("[data-part=error]").Select(error => error.TextContent));
        Assert.Equal(["Leader is required."], _errors);
        Assert.Single(context.GetValidationMessages());
    }

    [Fact]
    public async Task Errors_ShouldWordEachFieldsMessageItsOwnWay_WhenTwoFieldsMembersShareAName()
    {
        var first = new Trip();
        var second = new Trip();
        var context = new EditContext(first);
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.DataAnnotations, true)
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                AddLeaderField(builder, 0, first, "First leader");
                AddLeaderField(builder, 10, second, "Second leader");
            })));

        await cut.InvokeAsync(() => context.NotifyFieldChanged(new FieldIdentifier(first, nameof(Trip.Leader))));
        await cut.InvokeAsync(() => context.NotifyFieldChanged(new FieldIdentifier(second, nameof(Trip.Leader))));

        Assert.Equal(["First leader is required.", "Second leader is required."], _errors.Order());
    }

    [Fact]
    public async Task Field_ShouldShowItsRequiredMessage_WhenTheModelNamesTheMemberWithDisplay()
    {
        var trip = new NamedTrip();
        var context = new EditContext(trip);
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.DataAnnotations, true)
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Leader");
                builder.AddAttribute(2, nameof(TbTextField<string>.Value), trip.Leader);
                builder.AddAttribute(3, nameof(TbTextField<string>.ValueExpression),
                    (System.Linq.Expressions.Expression<Func<string>>)(() => trip.Leader!));
                builder.AddAttribute(4, nameof(TbTextField<string>.Disabled), true);
                builder.CloseComponent();
            })));

        await cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        Assert.Equal(["Leader is required."], _errors);
    }

    private bool _leaderDisabled;

    // A field bound to Trip.Leader in a form that checks the model's annotations.
    private IRenderedComponent<TbForm> RenderLeaderForm(EditContext context, bool readOnly = false) =>
        Render<TbForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.DataAnnotations, true)
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
                AddLeaderField(builder, 0, (Trip)context.Model, "Leader", readOnly))));

    private void AddLeaderField(RenderTreeBuilder builder, int sequence, Trip trip, string label, bool readOnly = false)
    {
        builder.OpenComponent<TbTextField<string>>(sequence);
        builder.AddAttribute(sequence + 1, nameof(TbTextField<string>.Label), label);
        builder.AddAttribute(sequence + 2, nameof(TbTextField<string>.Value), trip.Leader);
        builder.AddAttribute(sequence + 3, nameof(TbTextField<string>.ValueChanged),
            EventCallback.Factory.Create<string>(this, value => trip.Leader = value));
        builder.AddAttribute(sequence + 4, nameof(TbTextField<string>.ValueExpression),
            (System.Linq.Expressions.Expression<Func<string>>)(() => trip.Leader!));
        builder.AddAttribute(sequence + 5, nameof(TbTextField<string>.Disabled), _leaderDisabled);
        builder.AddAttribute(sequence + 6, nameof(TbTextField<string>.ReadOnly), readOnly);
        builder.CloseComponent();
    }

    private IRenderedComponent<TbForm> RenderModelForm(object model, bool annotations = true) =>
        Render<TbForm>(parameters => parameters.Add(form => form.Model, model).Add(form => form.IsValid, _valid)
            .Add(form => form.DataAnnotations, annotations)
            .Add(form => form.IsValidChanged, (bool valid) => _valid = valid)
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors));

    [Fact]
    public void Submit_ShouldSayWhichRequiredFieldsAreEmptyAndNotSubmit_WhenTheyAreLeftEmpty()
    {
        var valid = 0;
        var cut = Render<TbForm>(parameters => parameters
            .Add(form => form.OnValidSubmit, (EditContext _) => valid++)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Name");
                builder.AddAttribute(2, nameof(TbTextField<string>.Required), true);
                builder.CloseComponent();
                builder.OpenComponent<TbCheckbox<bool>>(3);
                builder.AddAttribute(4, nameof(TbCheckbox<bool>.Label), "Terms");
                builder.AddAttribute(5, nameof(TbCheckbox<bool>.Required), true);
                builder.AddAttribute(6, nameof(TbCheckbox<bool>.RequiredMessage), "Accept the terms to go on.");
                builder.CloseComponent();
            })));
        Assert.Empty(cut.FindAll("[data-part=error]"));

        cut.Find("form").Submit();

        Assert.Equal(0, valid);
        Assert.Equal(["Name is required.", "Accept the terms to go on."],
            cut.FindAll("[data-part=error]").Select(error => error.TextContent.Trim()));
    }

    [Fact]
    public void Submit_ShouldCountAnEmptyListAndAHalfRangeAsMissing_WhenTheirFieldsAreRequired()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbMultiSelect<string>>(0);
            builder.AddAttribute(1, nameof(TbMultiSelect<string>.Label), "Trails");
            builder.AddAttribute(2, nameof(TbMultiSelect<string>.Required), true);
            builder.AddAttribute(3, nameof(TbMultiSelect<string>.Value), (IReadOnlyList<string>)[]);
            builder.CloseComponent();
            builder.OpenComponent<TbDateRangePicker<DateOnly>>(4);
            builder.AddAttribute(5, nameof(TbDateRangePicker<DateOnly>.Label), "Trip");
            builder.AddAttribute(6, nameof(TbDateRangePicker<DateOnly>.Required), true);
            builder.AddAttribute(7, nameof(TbDateRangePicker<DateOnly>.Value),
                new DateRange<DateOnly>(new DateOnly(2026, 7, 2), null));
            builder.CloseComponent();
        })));

        cut.Find("form").Submit();

        Assert.Equal(["Trails is required.", "Trip is required."],
            cut.FindAll("[data-part=error]").Select(error => error.TextContent.Trim()));
    }

    [Fact]
    public void Render_ShouldReportInvalidUntilARequiredFieldIsFilled_WhenItStartsEmpty()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.IsValid, _valid)
            .Add(form => form.IsValidChanged, (bool valid) => _valid = valid)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Name");
                builder.AddAttribute(2, nameof(TbTextField<string>.Required), true);
                builder.CloseComponent();
            })));
        Assert.False(_valid);
        Assert.Empty(cut.FindAll("[data-part=error]"));

        cut.Find("input").Change("Robin");

        Assert.True(_valid);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Submit_ShouldSubmit_WhenAnEmptyRequiredFieldIsDisabledOrReadOnly(bool disabled, bool readOnly)
    {
        var valid = 0;
        var cut = Render<TbForm>(parameters => parameters
            .Add(form => form.OnValidSubmit, (EditContext _) => valid++)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Name");
                builder.AddAttribute(2, nameof(TbTextField<string>.Required), true);
                builder.AddAttribute(3, nameof(TbTextField<string>.Disabled), disabled);
                builder.AddAttribute(4, nameof(TbTextField<string>.ReadOnly), readOnly);
                builder.CloseComponent();
            })));

        cut.Find("form").Submit();

        Assert.Equal(1, valid);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Submit_ShouldRefuseANumberSetByCodePastItsLimit_WhenTheFieldCanBeChanged()
    {
        var valid = 0;
        var cut = RenderHikersPastTheirLimit(disabled: false, readOnly: false, () => valid++);
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.False(_valid);

        cut.Find("form").Submit();

        Assert.Equal(0, valid);
        Assert.Equal(["Hikers must be at most 12."],
            cut.FindAll("[data-part=error]").Select(error => error.TextContent.Trim()));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Submit_ShouldAllowANumberPastItsLimit_WhenTheFieldIsDisabledOrReadOnly(bool disabled, bool readOnly)
    {
        var valid = 0;
        var cut = RenderHikersPastTheirLimit(disabled, readOnly, () => valid++);
        Assert.True(_valid);

        cut.Find("form").Submit();

        Assert.Equal(1, valid);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    private IRenderedComponent<TbForm> RenderHikersPastTheirLimit(bool disabled, bool readOnly, Action onValidSubmit) =>
        Render<TbForm>(parameters => parameters.Add(form => form.IsValid, _valid)
            .Add(form => form.IsValidChanged, (bool next) => _valid = next)
            .Add(form => form.OnValidSubmit, (EditContext _) => onValidSubmit())
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbNumberField<int>>(0);
                builder.AddAttribute(1, nameof(TbNumberField<int>.Label), "Hikers");
                builder.AddAttribute(2, nameof(TbNumberField<int>.Value), 14);
                builder.AddAttribute(3, nameof(TbNumberField<int>.Max), 12m);
                builder.AddAttribute(4, nameof(TbNumberField<int>.Disabled), disabled);
                builder.AddAttribute(5, nameof(TbNumberField<int>.ReadOnly), readOnly);
                builder.CloseComponent();
            })));

    [Fact]
    public void Submit_ShouldSubmit_WhenAFieldIsMarkedInvalidWithoutAMessage()
    {
        var valid = 0;
        var cut = Render<TbForm>(parameters => parameters
            .Add(form => form.OnValidSubmit, (EditContext _) => valid++)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Name");
                builder.AddAttribute(2, nameof(TbTextField<string>.Invalid), true);
                builder.CloseComponent();
            })));

        cut.Find("form").Submit();

        Assert.Equal(1, valid);
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-invalid"));
    }

    private IRenderedComponent<TbForm> RenderForm(Action? onValid = null, Action? onInvalid = null,
        Action? onSubmit = null) =>
        Render<TbForm>(parameters =>
        {
            parameters.Add(form => form.IsValid, _valid)
                .Add(form => form.IsValidChanged, (bool valid) => _valid = valid)
                .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
                .Add(form => form.ChildContent, (RenderFragment)AddNameField);
            if (onValid is not null)
            {
                parameters.Add(form => form.OnValidSubmit, (EditContext _) => onValid());
            }

            if (onInvalid is not null)
            {
                parameters.Add(form => form.OnInvalidSubmit, (EditContext _) => onInvalid());
            }

            if (onSubmit is not null)
            {
                parameters.Add(form => form.OnSubmit, (EditContext _) => onSubmit());
            }
        });

    // A form that checks itself in OnSubmit, as a page does when some posts skip the check.
    private IRenderedComponent<TbForm> RenderFormThatFocusesItsFirstError()
    {
        IRenderedComponent<TbForm>? cut = null;
        cut = Render<TbForm>(parameters => parameters
            .Add(form => form.ChildContent, (RenderFragment)AddNameField)
            .Add(form => form.OnSubmit, async (EditContext _) =>
            {
                if (!await cut!.Instance.ValidateAsync())
                {
                    cut.Instance.FocusFirstError();
                }
            }));
        return cut;
    }

    // A field with no binding, which the form still counts.
    private void AddNameField(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbTextField<string>>(0);
        builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Name");
        builder.AddAttribute(2, nameof(TbTextField<string>.Value), _name);
        builder.AddAttribute(3, nameof(TbTextField<string>.ValueChanged),
            EventCallback.Factory.Create<string>(this, value => _name = value));
        builder.AddAttribute(4, nameof(TbTextField<string>.Validation),
            (Func<string?, IEnumerable<string>>)(name => string.IsNullOrWhiteSpace(name) ? ["Enter a name."] : []));
        builder.AddAttribute(5, nameof(TbTextField<string>.Error), _nameError);
        builder.CloseComponent();
    }

    private sealed class NamedTrip
    {
        [Required]
        [Display(Name = "Trip leader")]
        public string? Leader { get; set; }
    }

    private sealed class Trip
    {
        [Required]
        [NotTaken]
        public string? Leader { get; set; }
    }

    private sealed record TakenNames(params string[] Names);

    // Counts how often the whole model is checked; Blocked fails it without any field changing.
    private sealed class CountedHike : IValidatableObject
    {
        public string? Name { get; set; }

        public bool Blocked { get; set; }

        public int Checks { get; private set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            Checks++;
            return Blocked ? [new ValidationResult("Blocked.")] : [];
        }
    }

    public enum Binding
    {
        None,
        Sync,
        Async,
    }

    // A form whose field counts its checks: one by the field itself on each edit, and one per report, since the form
    // asks every field for its problems. With Binding.Sync it re-renders as the field's value and the form's validity
    // change, as @bind would; with Binding.Async the handler yields, so it re-renders while the field's edit is still under
    // way.
    private sealed class CountedHikeForm : ComponentBase
    {
        private readonly object _unbound = new();

        [Parameter]
        public Binding Binding { get; set; }

        public CountedHike Hike { get; } = new();

        public int Reports { get; private set; }

        public bool Valid { get; private set; }

        public string? Note { get; private set; }

        // When set, the name field's handler waits for it to complete, keeping the edit open as a slow ValueChanged
        // handler would.
        public TaskCompletionSource? Hold { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            var receiver = Binding == Binding.None ? _unbound : this;
            builder.OpenComponent<TbForm>(0);
            builder.AddComponentParameter(1, nameof(TbForm.Model), Hike);
            builder.AddComponentParameter(2, nameof(TbForm.DataAnnotations), true);
            builder.AddComponentParameter(3, nameof(TbForm.IsValid), Valid);
            builder.AddComponentParameter(4, nameof(TbForm.IsValidChanged),
                EventCallback.Factory.Create<bool>(receiver, valid => Valid = valid));
            builder.AddComponentParameter(5, nameof(TbForm.ChildContent), (RenderFragment)(field =>
            {
                field.OpenComponent<TbTextField<string>>(0);
                field.AddComponentParameter(1, nameof(TbTextField<string>.Label), "Name");
                field.AddComponentParameter(2, nameof(TbTextField<string>.UpdateOnInput), true);
                field.AddComponentParameter(3, nameof(TbTextField<string>.Value), Hike.Name);
                field.AddComponentParameter(4, nameof(TbTextField<string>.ValueChanged),
                    Binding == Binding.Async ? EventCallback.Factory.Create<string>(receiver, async value =>
                    {
                        if (Hold is null)
                        {
                            await Task.Yield();
                        }
                        else
                        {
                            await Hold.Task;
                        }

                        Hike.Name = value;
                    }) : EventCallback.Factory.Create<string>(receiver, value => Hike.Name = value));
                field.AddComponentParameter(5, nameof(TbTextField<string>.ValueExpression),
                    (System.Linq.Expressions.Expression<Func<string>>)(() => Hike.Name!));
                field.AddComponentParameter(6, nameof(TbTextField<string>.Validation),
                    (Func<string?, IEnumerable<string>>)(_ =>
                    {
                        Reports++;
                        return [];
                    }));
                field.CloseComponent();
                field.OpenComponent<TbTextField<string>>(10);
                field.AddComponentParameter(11, nameof(TbTextField<string>.Label), "Note");
                field.AddComponentParameter(12, nameof(TbTextField<string>.Value), Note);
                field.AddComponentParameter(13, nameof(TbTextField<string>.ValueChanged),
                    EventCallback.Factory.Create<string>(receiver, value => Note = value));
                field.AddComponentParameter(14, nameof(TbTextField<string>.Validation),
                    (Func<string?, IEnumerable<string>>)(note => note?.Length > 10 ? ["Keep the note short."] : []));
                field.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    // Checks a name against a service, as a uniqueness rule would.
    private sealed class NotTakenAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
            validationContext.GetService(typeof(TakenNames)) is TakenNames taken && taken.Names.Contains(value)
                ? new ValidationResult("That name is taken.") : ValidationResult.Success;
    }
}

// AddValidation reaches nested objects only in public, top-level types marked for its source generator.
#pragma warning disable ASP0029 // The validation types are experimental.
[ValidatableType]
#pragma warning restore ASP0029
public sealed class Expedition
{
    [Required]
    public string? Name { get; set; } = "Ridge loop";

    public Camp Camp { get; set; } = new();
}

public sealed class Camp
{
    [Required]
    public string? Site { get; set; }
}
