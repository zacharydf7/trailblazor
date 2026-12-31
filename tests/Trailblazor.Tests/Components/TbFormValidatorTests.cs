using System.Linq.Expressions;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace Trailblazor.Tests.Components;

// A validation library such as FluentValidation plugs in through an edit context validator component or through the
// form's Validator; the tests write both by hand, so the test project needs no FluentValidation package.
public class TbFormValidatorTests : BunitContext
{
    private const string ShortName = "Enter a name of 3 letters or more.";
    private const string BadCode = "Enter two letters and a number, such as PC12.";

    private readonly Trip _trip = new();
    private readonly List<(string? Property, CancellationToken Token,
        TaskCompletionSource<IDictionary<string, string[]>> Answer)> _calls = [];

    private bool _valid = true;
    private IReadOnlyList<string> _errors = [];

    public TbFormValidatorTests() => this.AddTrailblazor();

    [Fact]
    public void ValidatorComponent_ShouldShowItsMessageOnTheFieldAndMakeTheFormInvalid_WhenAFieldChanges()
    {
        var cut = RenderForm(validator: null, child: builder =>
        {
            builder.OpenComponent<TripRulesValidator>(0);
            builder.CloseComponent();
        });

        cut.Find("input").Change("Al");

        Assert.Equal(ShortName, cut.Find("[data-part=error]").TextContent.Trim());
        Assert.False(_valid);
    }

    [Fact]
    public void ValidatorComponent_ShouldShowEveryMessageAndFocusTheFirstError_WhenASubmitFails()
    {
        var invalid = 0;
        var cut = RenderForm(validator: null, onInvalid: () => invalid++, child: builder =>
        {
            builder.OpenComponent<TripRulesValidator>(0);
            builder.CloseComponent();
        });

        cut.Find("form").Submit();

        Assert.Equal(1, invalid);
        Assert.Equal([ShortName, BadCode], cut.FindAll("[data-part=error]").Select(error => error.TextContent.Trim()));
        cut.WaitForAssertion(() =>
            Assert.Contains(JSInterop.Invocations, call => call.Identifier == "focusFirstError"));
    }

    [Fact]
    public async Task Validator_ShouldCheckOnlyTheChangedProperty_WhenAFieldChanges()
    {
        var cut = RenderForm();

        cut.Find("input").Change("Al");
        await cut.InvokeAsync(() => _calls.Single().Answer.SetResult(Found((nameof(Trip.Name), ShortName))));

        Assert.Equal(nameof(Trip.Name), _calls.Single().Property);
        Assert.Equal(ShortName, cut.Find("[data-part=error]").TextContent.Trim());
        Assert.False(_valid);
    }

    [Fact]
    public async Task Validator_ShouldCheckTheWholeModelAndShowEveryMessage_WhenTheFormIsSubmitted()
    {
        var invalid = 0;
        var cut = RenderForm(onInvalid: () => invalid++);

        var submitting = cut.Find("form").SubmitAsync();
        Assert.Null(_calls.Single().Property);
        Assert.False(submitting.IsCompleted);
        await cut.InvokeAsync(() => _calls.Single().Answer.SetResult(Found((nameof(Trip.Name), ShortName),
            (nameof(Trip.Code), BadCode), ("", "Pick a trip that starts after today."))));
        await submitting;

        Assert.Equal(1, invalid);
        Assert.Equal([ShortName, BadCode], cut.FindAll("[data-part=error]").Select(error => error.TextContent.Trim()));
        Assert.Equal([ShortName, BadCode, "Pick a trip that starts after today."], _errors);
    }

    [Fact]
    public async Task Validator_ShouldCancelTheEarlierCallAndDropItsAnswer_WhenTheSamePropertyChangesAgain()
    {
        var cut = RenderForm();

        cut.Find("input").Change("Al");
        cut.Find("input").Change("Alma");
        await cut.InvokeAsync(() => _calls[1].Answer.SetResult(Found()));
        await cut.InvokeAsync(() => _calls[0].Answer.SetResult(Found((nameof(Trip.Name), ShortName))));

        Assert.True(_calls[0].Token.IsCancellationRequested);
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.True(_valid);
    }

    [Fact]
    public async Task Validator_ShouldKeepTheNewerCallsAnswer_WhenTheWholeModelsAnswerArrivesAfterIt()
    {
        var cut = RenderForm();
        var validating = cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        cut.Find("input").Change("Alma");
        await cut.InvokeAsync(() => _calls[1].Answer.SetResult(Found()));
        Assert.False(validating.IsCompleted);
        await cut.InvokeAsync(() => _calls[0].Answer.SetResult(Found((nameof(Trip.Name), ShortName),
            (nameof(Trip.Code), BadCode))));

        Assert.False(await validating);
        Assert.Equal([BadCode], cut.FindAll("[data-part=error]").Select(error => error.TextContent.Trim()));
    }

    [Fact]
    public async Task Validator_ShouldShowAnAsyncRulesMessage_WhenValidateAsyncFinishes()
    {
        var cut = RenderForm(validator: async (model, property, token) =>
        {
            // Stands in for an async rule, such as FluentValidation's MustAsync asking the server.
            await Task.Delay(10, token);
            return ((Trip)model).Code is null ? Found((nameof(Trip.Code), BadCode)) : Found();
        });

        var valid = await cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        Assert.False(valid);
        Assert.Equal(BadCode, cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public async Task Validator_ShouldReadOutTheMessage_WhenTheCallAnswersAfterAnEdit()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderForm();

        cut.Find("input").Change("Al");
        await cut.InvokeAsync(() => _calls.Single().Answer.SetResult(Found((nameof(Trip.Name), ShortName))));

        Assert.Equal([ShortName], announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent));
    }

    [Fact]
    public async Task Validator_ShouldWithdrawWhatItReadOut_WhenANewerCallFindsTheMessageFixed()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderForm();
        cut.Find("input").Change("Al");
        await cut.InvokeAsync(() => _calls[0].Answer.SetResult(Found((nameof(Trip.Name), ShortName))));
        Assert.Contains(ShortName, announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent));

        cut.Find("input").Change("Alma");
        await cut.InvokeAsync(() => _calls[1].Answer.SetResult(Found()));

        cut.WaitForAssertion(() => Assert.DoesNotContain(ShortName,
            announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent)));
    }

    [Fact]
    public void Validator_ShouldReadOutTheMessageOnce_WhenTheCallAnswersAtOnce()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderForm(validator: (_, _, _) =>
            Task.FromResult<IDictionary<string, string[]>>(Found((nameof(Trip.Name), ShortName))));

        cut.Find("input").Change("Al");

        cut.WaitForAssertion(() => Assert.Equal([ShortName],
            announcer.FindAll("[role=status] p").Select(spoken => spoken.TextContent)));
    }

    [Fact]
    public async Task Validator_ShouldSendTheFailureToTheRenderer_WhenACallForAPropertyThrows()
    {
        var cut = RenderForm(validator: async (_, _, _) =>
        {
            await Task.Yield();
            throw new HttpRequestException("Offline.");
        });

        cut.Find("input").Change("Al");

        Assert.Equal("Offline.", (await Renderer.UnhandledException.WaitAsync(TimeSpan.FromSeconds(5),
            Xunit.TestContext.Current.CancellationToken)).Message);
    }

    [Fact]
    public async Task Validate_ShouldFailAndSendTheFailureToTheRenderer_WhenTheWholeModelsCheckThrows()
    {
        var cut = RenderForm(validator: (_, _, _) =>
            Task.FromException<IDictionary<string, string[]>>(new HttpRequestException("Offline.")));

        var valid = await cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        Assert.False(valid);
        Assert.Equal("Offline.", (await Renderer.UnhandledException.WaitAsync(TimeSpan.FromSeconds(5),
            Xunit.TestContext.Current.CancellationToken)).Message);
    }

    [Fact]
    public async Task Validate_ShouldPass_WhenTheValidatorWhoseCheckThrewIsTakenAway()
    {
        var cut = RenderForm(validator: (_, _, _) =>
            Task.FromException<IDictionary<string, string[]>>(new HttpRequestException("Offline.")));
        Assert.False(await cut.InvokeAsync(() => cut.Instance.ValidateAsync()));

        // bUnit rethrows the failure the form sent to the renderer once the next render is done.
        Assert.IsType<HttpRequestException>(Record.Exception(() => cut.Render(parameters => parameters.Add(
            form => form.Validator, (Func<object, string?, CancellationToken, Task<IDictionary<string, string[]>>>?)null))));

        Assert.True(await cut.InvokeAsync(() => cut.Instance.ValidateAsync()));
    }

    [Fact]
    public async Task Render_ShouldDropTheValidatorsMessagesAndRunningCall_WhenTheValidatorIsTakenAway()
    {
        var cut = RenderForm();
        cut.Find("input").Change("Al");
        await cut.InvokeAsync(() => _calls[0].Answer.SetResult(Found((nameof(Trip.Name), ShortName))));
        cut.FindAll("input")[1].Change("12");

        cut.Render(parameters => parameters.Add(form => form.Validator,
            (Func<object, string?, CancellationToken, Task<IDictionary<string, string[]>>>?)null));

        Assert.True(_calls[1].Token.IsCancellationRequested);
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.True(_valid);
    }

    [Fact]
    public async Task ResetValidation_ShouldHideTheValidatorsMessagesAndDropARunningCall_WhenCalled()
    {
        var cut = RenderForm();
        cut.Find("input").Change("Al");
        await cut.InvokeAsync(() => _calls[0].Answer.SetResult(Found((nameof(Trip.Name), ShortName))));
        cut.FindAll("input")[1].Change("12");

        await cut.InvokeAsync(() => cut.Instance.ResetValidationAsync());
        await cut.InvokeAsync(() => _calls[1].Answer.SetResult(Found((nameof(Trip.Code), BadCode))));

        Assert.True(_calls[1].Token.IsCancellationRequested);
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Empty(_errors);
    }

    [Fact]
    public async Task Reset_ShouldHideTheValidatorsMessagesAndDropARunningCall_WhenTheFormResets()
    {
        var cut = RenderForm();
        cut.Find("input").Change("Al");
        await cut.InvokeAsync(() => _calls[0].Answer.SetResult(Found((nameof(Trip.Name), ShortName))));
        cut.FindAll("input")[1].Change("12");

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());
        await cut.InvokeAsync(() => _calls[1].Answer.SetResult(Found((nameof(Trip.Code), BadCode))));

        Assert.True(_calls[1].Token.IsCancellationRequested);
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.Empty(_errors);
    }

    [Fact]
    public async Task Validate_ShouldFail_WhenAResetEndsTheCallItWaitsFor()
    {
        var cut = RenderForm();
        var validate = cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());
        await cut.InvokeAsync(() => _calls[0].Answer.SetResult(Found()));

        Assert.False(await validate);
    }

    [Fact]
    public async Task Validate_ShouldFailAtOnce_WhenAFieldTakesTimeToGoBackDuringTheReset()
    {
        var changed = Task.CompletedTask;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, _trip)
            .Add(form => form.Validator, Check).AddChildContent<TbTextField<string>>(field => field
                .Add(self => self.Label, "Name").Add(self => self.Value, _trip.Name)
                .Add(self => self.ValueChanged, async name =>
                {
                    _trip.Name = name;
                    await changed;
                })));
        cut.Find("input").Change("Albany");
        var validate = cut.InvokeAsync(() => cut.Instance.ValidateAsync());
        var loading = new TaskCompletionSource();
        changed = loading.Task;

        var reset = cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.False(await validate.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
        Assert.False(reset.IsCompleted);
        loading.SetResult();
        await reset;
    }

    [Fact]
    public async Task Validate_ShouldFail_WhenTheFormGetsANewModelDuringTheCall()
    {
        var cut = RenderForm();
        var validate = cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        cut.Render(parameters => parameters.Add(form => form.Model, new Trip()));

        Assert.False(await validate.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Submit_ShouldRaiseNeitherCallback_WhenTheUserLeavesTheFormDuringTheCall()
    {
        var raised = 0;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, _trip)
            .Add(form => form.Validator, Check).Add(form => form.OnValidSubmit, () => raised++)
            .Add(form => form.OnInvalidSubmit, () => raised++));
        var submit = cut.Find("form").SubmitAsync();

        await DisposeComponentsAsync();
        _calls.Single().Answer.SetResult(Found());

        await submit;
        Assert.Equal(0, raised);
    }

    [Fact]
    public async Task Validate_ShouldAskTheValidatorsOnce_WhenOneOfThemReportsAChangeAsItIsAsked()
    {
        var context = new EditContext(_trip);
        var asked = 0;
        context.OnValidationRequested += (_, _) =>
        {
            // Stops by itself, so a form that asks again for each change fails the test and doesn't hang it.
            if (++asked < 5)
            {
                context.NotifyFieldChanged(context.Field(nameof(Trip.Name)));
            }
        };
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.EditContext, context));

        await cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        Assert.Equal(1, asked);
    }

    [Fact]
    public async Task Dispose_ShouldDropTheValidatorsMessages_WhenTheEditContextOutlivesTheForm()
    {
        var context = new EditContext(_trip);
        var first = Render<TbForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.Validator, Check)
            .Add(form => form.ChildContent, builder =>
                AddField(builder, 0, "Name", _trip.Name, value => _trip.Name = value, () => _trip.Name)));
        first.Find("input").Change("Al");
        await first.InvokeAsync(() => _calls[0].Answer.SetResult(Found((nameof(Trip.Name), ShortName))));

        await DisposeComponentsAsync();
        var submitted = 0;
        var second = Render<TbForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.OnValidSubmit, (EditContext _) => submitted++));
        await second.Find("form").SubmitAsync();

        Assert.Equal(1, submitted);
    }

    [Fact]
    public async Task Dispose_ShouldMakeAnotherFormOnTheEditContextValid_WhenTheValidatorFoundAProblem()
    {
        var context = new EditContext(_trip);
        var first = Render<Shown>(parameters => parameters.Add(shown => shown.ChildContent, builder =>
        {
            builder.OpenComponent<TbForm>(0);
            builder.AddComponentParameter(1, nameof(TbForm.EditContext), context);
            builder.AddComponentParameter(2, nameof(TbForm.Validator),
                (Func<object, string?, CancellationToken, Task<IDictionary<string, string[]>>>)Check);
            builder.AddComponentParameter(3, nameof(TbForm.ChildContent), (RenderFragment)(field =>
                AddField(field, 0, "Name", _trip.Name, value => _trip.Name = value, () => _trip.Name)));
            builder.CloseComponent();
        }));
        var valid = true;
        Render<TbForm>(parameters => parameters.Add(form => form.EditContext, context)
            .Add(form => form.IsValid, valid)
            .Add(form => form.IsValidChanged, (bool now) => valid = now));
        first.Find("input").Change("Al");
        await first.InvokeAsync(() => _calls[0].Answer.SetResult(Found((nameof(Trip.Name), ShortName))));
        Assert.False(valid);

        first.Render(parameters => parameters.Add(shown => shown.Show, false));

        Assert.True(valid);
    }

    [Fact]
    public void Render_ShouldThrow_WhenGivenAValidatorWithoutAModel()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbForm>(parameters => parameters
            .Add(form => form.Validator, Check)));

        Assert.Contains(nameof(TbForm.Validator), thrown.Message);
    }

    private static Dictionary<string, string[]> Found(params (string Property, string Message)[] messages) =>
        messages.ToDictionary(found => found.Property, found => new[] { found.Message });

    private Task<IDictionary<string, string[]>> Check(object model, string? property, CancellationToken token)
    {
        var answer = new TaskCompletionSource<IDictionary<string, string[]>>();
        _calls.Add((property, token, answer));
        return answer.Task;
    }

    // Check answers when a test says.
    private IRenderedComponent<TbForm> RenderForm(Action? onInvalid = null) => RenderForm(Check, onInvalid);

    private IRenderedComponent<TbForm> RenderForm(
        Func<object, string?, CancellationToken, Task<IDictionary<string, string[]>>>? validator,
        Action? onInvalid = null, RenderFragment? child = null) =>
        Render<TbForm>(parameters => parameters.Add(form => form.Model, _trip)
            .Add(form => form.Validator, validator)
            .Add(form => form.IsValid, _valid)
            .Add(form => form.IsValidChanged, (bool valid) => _valid = valid)
            .Add(form => form.ErrorsChanged, (IReadOnlyList<string> errors) => _errors = errors)
            .Add(form => form.OnInvalidSubmit, (EditContext _) => onInvalid?.Invoke())
            .Add(form => form.ChildContent, builder =>
            {
                builder.AddContent(0, child);
                AddField(builder, 10, "Name", _trip.Name, value => _trip.Name = value, () => _trip.Name);
                AddField(builder, 20, "Code", _trip.Code, value => _trip.Code = value, () => _trip.Code);
            }));

    private void AddField(RenderTreeBuilder builder, int sequence, string label, string? value, Action<string?> set,
        Expression<Func<string?>> bound)
    {
        builder.OpenComponent<TbTextField<string>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbTextField<string>.Label), label);
        builder.AddComponentParameter(sequence + 2, nameof(TbTextField<string>.Value), value);
        builder.AddComponentParameter(sequence + 3, nameof(TbTextField<string>.ValueChanged),
            EventCallback.Factory.Create(this, set));
        builder.AddComponentParameter(sequence + 4, nameof(TbTextField<string>.ValueExpression), bound);
        builder.CloseComponent();
    }

    private sealed class Trip
    {
        public string? Name { get; set; }

        public string? Code { get; set; }
    }

    // Takes its content away when Show turns false, as a stepper does with a step's form.
    private sealed class Shown : ComponentBase
    {
        [Parameter]
        public bool Show { get; set; } = true;

        [Parameter]
        public RenderFragment? ChildContent { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (Show)
            {
                builder.AddContent(0, ChildContent);
            }
        }
    }

    // Checks the trip whenever the edit context asks, as an edit context validator component does.
    private sealed class TripRulesValidator : ComponentBase, IDisposable
    {
        private ValidationMessageStore _messages = default!;

        [CascadingParameter]
        private EditContext Context { get; set; } = default!;

        protected override void OnInitialized()
        {
            _messages = new ValidationMessageStore(Context);
            Context.OnFieldChanged += OnFieldChanged;
            Context.OnValidationRequested += OnValidationRequested;
        }

        public void Dispose()
        {
            Context.OnFieldChanged -= OnFieldChanged;
            Context.OnValidationRequested -= OnValidationRequested;
        }

        private void OnFieldChanged(object? sender, FieldChangedEventArgs e)
        {
            Check(e.FieldIdentifier);
            Context.NotifyValidationStateChanged();
        }

        private void OnValidationRequested(object? sender, ValidationRequestedEventArgs e)
        {
            Check(Context.Field(nameof(Trip.Name)));
            Check(Context.Field(nameof(Trip.Code)));
        }

        private void Check(FieldIdentifier field)
        {
            var trip = (Trip)Context.Model;
            _messages.Clear(field);
            if (field.FieldName == nameof(Trip.Name) && (trip.Name?.Length ?? 0) < 3)
            {
                _messages.Add(field, ShortName);
            }
            else if (field.FieldName == nameof(Trip.Code)
                && !Regex.IsMatch(trip.Code ?? "", "^[A-Za-z]{2}[0-9]+$"))
            {
                _messages.Add(field, BadCode);
            }
        }
    }
}
