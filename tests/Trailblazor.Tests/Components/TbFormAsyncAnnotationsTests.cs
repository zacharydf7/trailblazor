#if NET11_0_OR_GREATER
using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Validation;

namespace Trailblazor.Tests.Components;

// Only .NET 11 has async annotations, so CI's dotnet11 job is the one that runs these.
public class TbFormAsyncAnnotationsTests : BunitContext
{
    private const string Taken = "That name is taken.";

    private readonly NameChecks _checks = new();
    private readonly Hike _hike = new();
    private int _submitted;
    private int _refused;
    private TbForm? _form;
    private Func<string?, CancellationToken, Task<IEnumerable<string>>>? _validationAsync;
    private readonly List<FieldValidationStatus> _statuses = [];
    // Whether the form said it was validating as the field reported each status.
    private readonly List<bool> _validating = [];

    public TbFormAsyncAnnotationsTests()
    {
        // "Checking…" is read out after this, so a slow run never hears it.
        this.AddTrailblazor(options => options.Busy.ShowDelay = TimeSpan.FromMinutes(1));
        Services.AddSingleton(_checks);
        // Only SharedHike is marked for it, so Hike is checked as in an app without it.
        Services.AddValidation();
    }

    [Fact]
    public void Edit_ShouldShowTheFieldBeingCheckedAndThenItsMessage_WhenAnAsyncAnnotationRefusesTheValue()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderForm();

        cut.Find("input").Change("Robin");

        Assert.Equal("true", cut.Find("input").GetAttribute("aria-busy"));
        Assert.True(cut.Instance.IsValidating);
        _checks.Answer(free: false);
        cut.WaitForAssertion(() => Assert.Equal(Taken, cut.Find("[data-part=error]").TextContent.Trim()));
        cut.WaitForAssertion(() => Assert.Null(cut.Find("input").GetAttribute("aria-busy")));
        Assert.False(cut.Instance.IsValidating);
        Assert.Equal([true, false], _validating);
        Assert.False(cut.Instance.IsValid);
        announcer.WaitForAssertion(() =>
            Assert.Single(announcer.FindAll("[role=status] p"), spoken => spoken.TextContent == Taken));
    }

    [Fact]
    public void Edit_ShouldShowThatTheValuePassedAndReadItOut_WhenAnAsyncAnnotationAcceptsIt()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderForm();

        cut.Find("input").Change("Robin");
        _checks.Answer(free: true);

        cut.WaitForAssertion(() => Assert.Equal(FieldValidationStatus.Valid, Name(cut).ValidationStatus));
        Assert.Contains("That name is free.", cut.Markup);
        Assert.True(cut.Instance.IsValid);
        announcer.WaitForAssertion(() => Assert.Single(announcer.FindAll("[role=status] p"),
            spoken => spoken.TextContent == "That name is free."));
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Submit_ShouldWaitForTheAnswer_WhenAnAsyncAnnotationChecksTheModel(bool free)
    {
        _hike.Name = "Robin";
        var cut = RenderForm();

        var submit = cut.Find("form").SubmitAsync();

        Assert.True(cut.Instance.IsSubmitting);
        Assert.True(cut.Instance.IsValidating);
        Assert.Equal(FieldValidationStatus.Checking, Name(cut).ValidationStatus);
        Assert.Equal((0, 0), (_submitted, _refused));
        _checks.Answer(free);
        await Finish(submit);
        Assert.Equal(free ? (1, 0) : (0, 1), (_submitted, _refused));
        Assert.Equal(free ? [] : [Taken], cut.Instance.Errors);
    }

    [Fact]
    public async Task Submit_ShouldBeRefusedUntilTheCheckAnswers_WhenAnAsyncAnnotationThrows()
    {
        _hike.Name = "Robin";
        var cut = RenderForm();

        var submit = cut.Find("form").SubmitAsync();
        _checks.Fail();
        await Finish(submit);

        Assert.Equal((0, 1), (_submitted, _refused));
        Assert.Equal(FieldValidationStatus.None, Name(cut).ValidationStatus);
        submit = cut.Find("form").SubmitAsync();
        _checks.Answer(free: true);
        await Finish(submit);
        Assert.Equal((1, 1), (_submitted, _refused));
    }

    [Fact]
    public async Task Submit_ShouldCheckTheNewValue_WhenTheFieldIsEditedWhileTheOldOneIsChecked()
    {
        _hike.Name = "Robin";
        var cut = RenderForm();
        var submit = cut.Find("form").SubmitAsync();

        cut.Find("input").Change("Sam");
        _checks.Answer(free: true, "Robin");
        cut.WaitForState(() => _checks.Asked == 3 && _checks.Waiting is ["Sam"]);
        _checks.Answer(free: false);

        await Finish(submit);
        Assert.Equal((0, 1), (_submitted, _refused));
        Assert.Equal([Taken], cut.Instance.Errors);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Submit_ShouldShowAndSayNothingUntilTheAnswer_WhenItComesWhileAnEditIsChecked(bool inTbForm)
    {
        var announcer = Services.GetRequiredService<FakeAnnouncer>();
        IRenderedComponent<IComponent> cut = inTbForm ? RenderForm()
            : Render<EditForm>(form => form.Add(self => self.Model, _hike)
                .Add(self => self.ChildContent, _ => builder =>
                {
                    builder.OpenComponent<DataAnnotationsValidator>(0);
                    builder.CloseComponent();
                    builder.AddContent(1, NameField);
                }));
        cut.Find("input").Change("Robin");

        var submit = cut.Find("form").SubmitAsync();
        cut.WaitForState(() => _checks.Asked == 2 && _checks.Waiting.Count == 1);
        // Time for a wrong answer to show.
        await Task.Delay(50, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal([FieldValidationStatus.Checking], _statuses);
        _checks.Answer(free: false);
        await Finish(submit);
        cut.WaitForAssertion(() => Assert.Equal(FieldValidationStatus.Invalid, _statuses[^1]));
        Assert.DoesNotContain(FieldValidationStatus.Valid, _statuses);
        Assert.Empty(announcer.Polite);
    }

    [Fact]
    public async Task Validate_ShouldShowNoPass_WhenItTakesTheRunningCallsPlaceAndItsCheckThrows()
    {
        _hike.Name = "Robin";
        var cut = RenderForm();
        var first = cut.InvokeAsync(() => cut.Instance.ValidateAsync());

        var second = cut.InvokeAsync(() => cut.Instance.ValidateAsync());
        cut.WaitForState(() => _checks.Asked == 2);
        _checks.Fail();

        await Finish(Task.WhenAll(first, second));
        Assert.False(await second);
        Assert.Equal([FieldValidationStatus.Checking, FieldValidationStatus.None], _statuses);
    }

    [Fact]
    public async Task Submit_ShouldWaitForTheRenderedFields_WhenOnlyThoseAreValidated()
    {
        _hike.Name = "Robin";
        var cut = RenderForm(form => form.Add(self => self.DataAnnotations, true)
            .Add(self => self.ValidateRenderedFieldsOnly, true));

        var refused = cut.Find("form").SubmitAsync();
        _checks.Answer(free: false);
        await Finish(refused);
        Assert.Equal((0, 1), (_submitted, _refused));

        var failed = cut.Find("form").SubmitAsync();
        _checks.Fail();
        await Finish(failed);
        Assert.Equal((0, 2), (_submitted, _refused));

        var accepted = cut.Find("form").SubmitAsync();
        _checks.Answer(free: true);
        await Finish(accepted);
        Assert.Equal((1, 2), (_submitted, _refused));
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Reset_ShouldDropTheAnswer_WhenAnAsyncAnnotationIsStillChecking(bool submitting)
    {
        _hike.Name = "Robin";
        var cut = RenderForm();
        cut.Find("input").Change("Sam");
        var validate = submitting ? cut.InvokeAsync(() => cut.Instance.ValidateAsync()) : Task.FromResult(false);

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.False(await validate.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
        Assert.Empty(_checks.Waiting);
        Assert.False(cut.Instance.IsValidating);
        Assert.Equal(FieldValidationStatus.None, Name(cut).ValidationStatus);
        Assert.Empty(cut.Instance.Errors);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Reset_ShouldDropTheAnswer_WhenTheAnnotationIgnoresItsCancellation(bool submitting)
    {
        _checks.IgnoresCancellation = true;
        _hike.Name = "Robin";
        var cut = RenderForm();
        cut.Find("input").Change("Sam");
        var validate = submitting ? cut.InvokeAsync(() => cut.Instance.ValidateAsync()) : Task.FromResult(false);

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        await Finish(validate);
        Assert.False(await validate);
        _checks.AnswerAll(free: false);
        var submit = cut.Find("form").SubmitAsync();
        _checks.Answer(free: true, "Robin");
        await Finish(submit);
        Assert.Empty(cut.Instance.Errors);
        Assert.Equal((1, 0), (_submitted, _refused));
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task DataAnnotations_ShouldTakeTheirAnswerWithThem_WhenTurnedOffDuringACheck(bool submitting)
    {
        _checks.IgnoresCancellation = true;
        var cut = RenderForm();
        cut.Find("input").Change("Sam");
        var submit = submitting ? cut.Find("form").SubmitAsync() : Task.CompletedTask;

        cut.Render(form => form.Add(self => self.DataAnnotations, false));

        Assert.Equal(submitting, cut.Instance.IsValidating);
        Assert.Equal(FieldValidationStatus.None, _statuses[^1]);
        _checks.AnswerAll(free: false);
        await Finish(submitting ? submit : cut.Find("form").SubmitAsync());
        Assert.Empty(cut.Instance.Errors);
        Assert.Equal((1, 0), (_submitted, _refused));
    }

    [Fact]
    public async Task Submit_ShouldNotWaitForTheOldModel_WhenTheFormGetsANewOneDuringItsCheck()
    {
        _checks.IgnoresCancellation = true;
        _hike.Name = "Robin";
        var cut = RenderForm();
        var old = cut.Find("form").SubmitAsync();

        cut.Render(form => form.Add(self => self.Model, new Hike { Name = "Sam" }));
        await Finish(old);
        var submit = cut.Find("form").SubmitAsync();
        _checks.Answer(free: true, "Sam");

        await Finish(submit);
        Assert.Equal((1, 1), (_submitted, _refused));
        Assert.Equal(["Robin"], _checks.Waiting);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Field_ShouldShowNoPass_WhenItsValidationAsyncPassesAndItsAnnotationThrows(bool submitting)
    {
        _validationAsync = (_, _) => Task.FromResult<IEnumerable<string>>([]);
        _hike.Name = "Robin";
        var cut = RenderForm();
        var submit = Task.CompletedTask;
        if (submitting)
        {
            submit = cut.Find("form").SubmitAsync();
        }
        else
        {
            cut.Find("input").Change("Sam");
        }

        _checks.Fail();

        await Finish(submit);
        cut.WaitForState(() => !cut.Instance.IsValidating);
        cut.WaitForAssertion(() => Assert.Equal(FieldValidationStatus.None, Name(cut).ValidationStatus));
        Assert.DoesNotContain(FieldValidationStatus.Valid, _statuses);
    }

    [Fact]
    public void Edit_ShouldShowOnlyTheNewValuesAnswer_WhenItComesWhileTheLastOneIsChecked()
    {
        var cut = RenderForm();
        cut.Find("input").Change("Robin");

        cut.Find("input").Change("Sam");
        _checks.Answer(free: true, "Sam");

        cut.WaitForAssertion(() => Assert.Equal(FieldValidationStatus.Valid, Name(cut).ValidationStatus));
        Assert.Equal([FieldValidationStatus.Checking, FieldValidationStatus.Valid], _statuses);
    }

    [Fact]
    public async Task Edit_ShouldShowThatTheValuePassed_WhenTheCheckOfTheLastOneAndASubmitThrew()
    {
        var cut = RenderForm();
        cut.Find("input").Change("Robin");
        _checks.Fail();
        cut.WaitForState(() => !cut.Instance.IsValidating);
        Assert.Equal(FieldValidationStatus.None, Name(cut).ValidationStatus);
        Assert.False(cut.Instance.IsValid);
        Assert.Empty(cut.Instance.Errors);
        var submit = cut.Find("form").SubmitAsync();
        _checks.Fail();
        await Finish(submit);

        cut.Find("input").Change("Sam");
        _checks.Answer(free: true);

        cut.WaitForAssertion(() => Assert.Equal(FieldValidationStatus.Valid, Name(cut).ValidationStatus));
    }

    [Fact]
    public void Edit_ShouldShowNoPassForTheNewValue_WhenTheParentChangesItDuringTheCheck()
    {
        var announcer = Services.GetRequiredService<FakeAnnouncer>();
        var cut = RenderForm();
        cut.Find("input").Change("Robin");

        _hike.Name = "Sam";
        cut.Render();
        _checks.Answer(free: true);

        cut.WaitForState(() => _checks.Waiting.Count == 0 && !cut.Instance.IsValidating);
        cut.WaitForAssertion(() => Assert.Null(cut.Find("input").GetAttribute("aria-busy")));
        Assert.Equal(FieldValidationStatus.None, Name(cut).ValidationStatus);
        Assert.Empty(announcer.Polite);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Edit_ShouldShowAPassOnlyFromAnAnnotationThatWasAsked_WhenItAnswersAtOnce(bool dataAnnotations)
    {
        _checks.AnswerAtOnce = () => true;
        var cut = RenderForm(form => form.Add(self => self.DataAnnotations, dataAnnotations));

        cut.Find("input").Change("Robin");

        if (dataAnnotations)
        {
            cut.WaitForAssertion(() => Assert.Equal(FieldValidationStatus.Valid, Name(cut).ValidationStatus));
        }
        else
        {
            Assert.Equal(FieldValidationStatus.None, Name(cut).ValidationStatus);
            Assert.Empty(_statuses);
        }
    }

    [Fact]
    public void IsValid_ShouldFollowTheOtherAnnotations_WhenAnAsyncOneCannotAnswerAtOnce()
    {
        _hike.Region = null;
        var cut = RenderForm();

        Assert.False(cut.Instance.IsValid);
        _hike.Region = "North";
        cut.Render();

        Assert.True(cut.Instance.IsValid);
        Assert.Equal(0, _checks.Asked);
    }

    [Fact]
    public async Task NestedField_ShouldBeCheckedOnEditAndOnSubmit_WhenItsAnnotationIsAsync()
    {
        var hike = new SharedHike();
        var cut = Render<TbForm>(form => form.Add(self => self.Model, hike).Add(self => self.DataAnnotations, true)
            .Add(self => self.OnValidSubmit, () => _submitted++).Add(self => self.OnInvalidSubmit, () => _refused++)
            .AddChildContent<TbTextField<string>>(field => field.Add(self => self.Label, "Camp")
                .Bind(self => self.Value, hike.Camp.Name, name => hike.Camp.Name = name, () => hike.Camp.Name)));

        cut.Find("input").Change("Robin");
        _checks.Answer(free: false);
        cut.WaitForAssertion(() => Assert.Equal(Taken, cut.Find("[data-part=error]").TextContent.Trim()));

        var submit = cut.Find("form").SubmitAsync();
        _checks.Answer(free: false);
        await Finish(submit);
        Assert.Equal((0, 1), (_submitted, _refused));
        Assert.Equal(Taken, cut.Find("[data-part=error]").TextContent.Trim());

        submit = cut.Find("form").SubmitAsync();
        _checks.Answer(free: true);
        await Finish(submit);
        Assert.Equal((1, 1), (_submitted, _refused));
    }

    [Fact]
    public async Task NestedField_ShouldShowNoPass_WhenASubmitDoesNotAskItsAnnotation()
    {
        var trail = new Trail();
        var cut = Render<TbForm>(form => form.Add(self => self.Model, trail).Add(self => self.DataAnnotations, true)
            .AddChildContent<TbTextField<string>>(field => field.Add(self => self.Label, "Camp")
                .Bind(self => self.Value, trail.Camp.Name, name => trail.Camp.Name = name, () => trail.Camp.Name)));
        cut.Find("input").Change("Robin");
        _checks.Answer(free: false);
        cut.WaitForAssertion(() => Assert.Equal(FieldValidationStatus.Invalid, Name(cut).ValidationStatus));

        await Finish(cut.Find("form").SubmitAsync());

        Assert.Equal(1, _checks.Asked);
        cut.WaitForAssertion(() => Assert.Equal(FieldValidationStatus.None, Name(cut).ValidationStatus));
    }

    [Fact]
    public async Task ModelFields_ShouldShowAnEnumBeingChecked_WhenItsAnnotationIsAsync()
    {
        var season = new Season();
        var cut = Render<TbForm>(form => form.Add(self => self.Model, season).Add(self => self.DataAnnotations, true)
            .AddChildContent<TbModelFields<Season>>(fields => fields.Add(self => self.Model, season)));
        var month = cut.FindComponent<TbSelect<string>>().Instance;

        var submit = cut.Find("form").SubmitAsync();

        Assert.Equal(FieldValidationStatus.Checking, month.ValidationStatus);
        _checks.Answer(free: true);
        await Finish(submit);
        cut.WaitForAssertion(() => Assert.Equal(FieldValidationStatus.Valid, month.ValidationStatus));
    }

    [Fact]
    public async Task ModelFields_ShouldShowTheMessageAndBlockTheSubmit_WhenAPropertysAnnotationIsAsync()
    {
        var cut = Render<TbForm>(form => form.Add(self => self.Model, _hike).Add(self => self.DataAnnotations, true)
            .Add(self => self.OnValidSubmit, () => _submitted++).Add(self => self.OnInvalidSubmit, () => _refused++)
            .AddChildContent<TbModelFields<Hike>>(fields => fields.Add(self => self.Model, _hike)));

        cut.Find("input").Change("Robin");
        _checks.Answer(free: true);
        cut.WaitForState(() => !cut.Instance.IsValidating);
        var submit = cut.Find("form").SubmitAsync();
        _checks.Answer(free: false);
        await Finish(submit);

        Assert.Equal((0, 1), (_submitted, _refused));
        Assert.Equal(Taken, cut.Find("[data-part=error]").TextContent.Trim());
    }

    private static Task Finish(Task submit) =>
        submit.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);

    private static TbTextField<string> Name(IRenderedComponent<TbForm> cut) =>
        cut.FindComponent<TbTextField<string>>().Instance;

    private IRenderedComponent<TbForm> RenderForm(Action<ComponentParameterCollectionBuilder<TbForm>>? more = null)
    {
        var cut = Render<TbForm>(form =>
        {
            form.Add(self => self.Model, _hike).Add(self => self.OnValidSubmit, () => _submitted++)
                .Add(self => self.OnInvalidSubmit, () => _refused++);
            if (more is null)
            {
                form.Add(self => self.DataAnnotations, true);
            }

            more?.Invoke(form);
            form.AddChildContent(NameField);
        });
        _form = cut.Instance;
        return cut;
    }

    private void NameField(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbTextField<string>>(0);
        builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), "Name");
        builder.AddComponentParameter(2, nameof(TbTextField<string>.Value), _hike.Name);
        builder.AddComponentParameter(3, nameof(TbTextField<string>.ValueChanged),
            EventCallback.Factory.Create<string?>(this, name => _hike.Name = name));
        builder.AddComponentParameter(4, nameof(TbTextField<string>.ValueExpression),
            (Expression<Func<string?>>)(() => _hike.Name));
        builder.AddComponentParameter(5, nameof(TbTextField<string>.ShowValidationStatus), true);
        builder.AddComponentParameter(6, nameof(TbTextField<string>.ValidMessage), "That name is free.");
        builder.AddComponentParameter(7, nameof(TbTextField<string>.ValidationStatusChanged),
            EventCallback.Factory.Create<FieldValidationStatus>(this, status =>
            {
                _statuses.Add(status);
                _validating.Add(_form?.IsValidating ?? false);
            }));
        builder.AddComponentParameter(8, nameof(TbTextField<string>.ValidationAsync), _validationAsync);
        builder.CloseComponent();
    }

    private sealed class Hike
    {
        [FreeName]
        public string? Name { get; set; }

        [Required]
        public string? Region { get; set; } = "North";
    }

    // Without [ValidatableType], a submit doesn't check the nested object.
    private sealed class Trail
    {
        public SharedCamp Camp { get; } = new();
    }

    private sealed class Season
    {
        [FreeName]
        public DayOfWeek Opens { get; set; }
    }
}

// The names being checked, each until the test answers.
public sealed class NameChecks
{
    private readonly ConcurrentQueue<(string? Name, TaskCompletionSource<bool> Answer)> _asked = [];

    public int Asked => _asked.Count;

    // Answers without waiting, as a cached result does.
    public Func<bool>? AnswerAtOnce { get; set; }

    // Goes on after the form cancels a check, as a call made without the token does.
    public bool IgnoresCancellation { get; set; }

    public IReadOnlyList<string?> Waiting =>
        [.. _asked.Where(check => !check.Answer.Task.IsCompleted).Select(check => check.Name)];

    public async Task<bool> IsFreeAsync(string? name, CancellationToken token)
    {
        if (AnswerAtOnce is not null)
        {
            return AnswerAtOnce();
        }

        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _asked.Enqueue((name, answer));
        await using var canceled =
            (IgnoresCancellation ? CancellationToken.None : token).Register(() => answer.TrySetCanceled(token));
        return await answer.Task;
    }

    // Answers the check that waits, the only one unless a name says which.
    public void Answer(bool free, string? name = null) => Next(name).SetResult(free);

    public void AnswerAll(bool free)
    {
        foreach (var (_, answer) in _asked)
        {
            answer.TrySetResult(free);
        }
    }

    public void Fail() => Next().SetException(new HttpRequestException("Offline."));

    // The form can still be busy with the last answer, so its next check may take a moment to come.
    private TaskCompletionSource<bool> Next(string? name = null)
    {
        SpinWait.SpinUntil(() => Waiting.Any(waiting => name is null || waiting == name), TimeSpan.FromSeconds(5));
        return Assert.Single(_asked, check => !check.Answer.Task.IsCompleted && (name is null || check.Name == name))
            .Answer;
    }
}

public sealed class FreeNameAttribute : AsyncValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
        throw new NotImplementedException();

    protected override async Task<ValidationResult?> IsValidAsync(object? value, ValidationContext validationContext,
        CancellationToken cancellationToken) =>
        await validationContext.GetRequiredService<NameChecks>().IsFreeAsync(value?.ToString(), cancellationToken)
            ? ValidationResult.Success : new ValidationResult("That name is taken.", [validationContext.MemberName!]);
}

// AddValidation reaches nested objects only in public, top-level types marked for its source generator.
[ValidatableType]
public sealed class SharedHike
{
    public SharedCamp Camp { get; set; } = new();
}

public sealed class SharedCamp
{
    [FreeName]
    public string? Name { get; set; }
}
#endif
