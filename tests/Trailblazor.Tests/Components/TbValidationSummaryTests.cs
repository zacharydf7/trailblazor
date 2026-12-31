using System.ComponentModel.DataAnnotations;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbValidationSummaryTests : BunitContext
{
    public TbValidationSummaryTests() => this.AddTrailblazor();

    [Fact]
    public async Task TbValidationSummary_ShouldListEachFieldsMessageAsALinkToIt_WhenTheFormFailsToSubmit()
    {
        // A bare #id would be read against the page's base address, and lead away from this one.
        Services.GetRequiredService<NavigationManager>().NavigateTo("sign-up?plan=family#terms");
        var cut = Render<ValidationSummaryExample>();
        Assert.Empty(cut.FindAll(".tb-validation-summary"));

        await cut.Find("form").SubmitAsync();

        Assert.Equal(["Name is required.", "Email is required.", "Emergency contact is required."],
            cut.Tb().ValidationSummary().Messages);
        var summary = cut.Find(".tb-validation-summary");
        Assert.Equal("Fix these to continue", summary.QuerySelector("[data-part=title]")!.TextContent);
        Assert.Equal(summary.QuerySelector("[data-part=title]")!.Id, summary.GetAttribute("aria-labelledby"));
        Assert.Equal(cut.FindAll("input").Select(input => $"http://localhost/sign-up?plan=family#{input.Id}"),
            summary.QuerySelectorAll("[data-part=link]").Select(link => link.GetAttribute("href")));
    }

    [Fact]
    public async Task TbValidationSummary_ShouldDropAMessage_WhenItsFieldIsFixed()
    {
        var cut = Render<ValidationSummaryExample>();
        await cut.Find("form").SubmitAsync();

        await cut.Tb().TextField("Email").EnterAsync("robin@example.com");

        Assert.Equal(["Name is required.", "Emergency contact is required."], cut.Tb().ValidationSummary().Messages);
    }

    [Fact]
    public async Task TbValidationSummary_ShouldListTheFormsOwnMessagesWithoutALink_WhenTheyBelongToNoField()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new Booking())
            .Add(form => form.DataAnnotations, true).Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbValidationSummary>(0);
                builder.AddComponentParameter(1, nameof(TbValidationSummary.Title), "Before you book");
                builder.CloseComponent();
            })));

        await cut.Find("form").SubmitAsync();

        Assert.Equal(["Pick at least one trail."], cut.Tb().ValidationSummary().Messages);
        Assert.Empty(cut.FindAll("[data-part=link]"));
        Assert.Equal("Before you book", cut.Find("[data-part=title]").TextContent);
    }

    [Fact]
    public async Task TbValidationSummary_ShouldKeepAFormMessage_WhenAFieldShowsTheSameText()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new Booking())
            .Add(form => form.DataAnnotations, true).Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbValidationSummary>(0);
                builder.CloseComponent();
                builder.OpenComponent<TbTextField<string>>(1);
                builder.AddComponentParameter(2, nameof(TbTextField<string>.Label), "Trail");
                builder.AddComponentParameter(3, nameof(TbTextField<string>.Error), "Pick at least one trail.");
                builder.CloseComponent();
            })));

        await cut.Find("form").SubmitAsync();

        Assert.Equal(["Pick at least one trail.", "Pick at least one trail."], cut.Tb().ValidationSummary().Messages);
        Assert.Single(cut.FindAll("[data-part=link]"));
    }

    [Fact]
    public async Task FollowAsync_ShouldFindALinkByItsMessageAsOneLine_WhenTheMessageHoldsLineBreaks()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new Booking())
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbValidationSummary>(0);
                builder.CloseComponent();
                builder.OpenComponent<TbTextField<string>>(1);
                builder.AddComponentParameter(2, nameof(TbTextField<string>.Label), "Trail");
                builder.AddComponentParameter(3, nameof(TbTextField<string>.Error), "Pick a\n    trail.");
                builder.CloseComponent();
            })));
        await cut.Find("form").SubmitAsync();

        await cut.Tb().ValidationSummary().FollowAsync("Pick a trail.");

        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public async Task Link_ShouldPointAtTheGroup_WhenTheFieldIsARadioGroup()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbValidationSummary>(0);
            builder.CloseComponent();
            builder.OpenComponent<TbRadioGroup<string>>(1);
            builder.AddComponentParameter(2, nameof(TbRadioGroup<string>.Label), "Difficulty");
            builder.AddComponentParameter(3, nameof(TbRadioGroup<string>.Required), true);
            builder.AddComponentParameter(4, nameof(TbRadioGroup<string>.ChildContent), (RenderFragment)(radios =>
            {
                radios.OpenComponent<TbRadio<string>>(0);
                radios.AddComponentParameter(1, nameof(TbRadio<string>.Value), "easy");
                radios.AddComponentParameter(2, nameof(TbRadio<string>.Text), "Easy");
                radios.CloseComponent();
            }));
            builder.CloseComponent();
        })));

        await cut.Find("form").SubmitAsync();

        var target = cut.Find("[data-part=link]").GetAttribute("href")!.Split('#')[1];
        Assert.Equal("fieldset", cut.Find($"[id='{target}']").LocalName);
    }

    public static MatrixTheoryData<Type, bool> Fields => new(
    [
        typeof(TbTextField<string>), typeof(TbNumberField<int>), typeof(TbDatePicker<DateOnly>),
        typeof(TbDateRangePicker<DateOnly>), typeof(TbDateTimePicker<DateTime>), typeof(TbTimePicker<TimeOnly>),
        typeof(TbDurationField<TimeSpan?>), typeof(TbCodeField), typeof(TbColorPicker), typeof(TbCheckbox<bool>),
        typeof(TbCheckboxGroup<string>), typeof(TbRadioGroup<string>), typeof(TbRating), typeof(TbSelect<string>),
        typeof(TbMultiSelect<string>), typeof(TbListBox<string>), typeof(TbSlider<int>), typeof(TbTagInput),
        typeof(TbMentionInput), typeof(TbMarkdownEditor), typeof(TbRichTextEditor), typeof(TbSignaturePad),
        typeof(TbFileUpload), typeof(TbCalendar<DateOnly>), typeof(TbTransferList<string>),
    ], [false, true]);

    [Theory, MemberData(nameof(Fields))]
    public async Task Link_ShouldPointAtAnElementOfTheField_WhenGivenEachField(Type field, bool interactive)
    {
        if (!interactive)
        {
            SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        }

        var cut = Render<TbForm>(parameters => parameters.Add(form => form.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbValidationSummary>(0);
            builder.CloseComponent();
            builder.OpenComponent(1, field);
            builder.AddComponentParameter(2, "Label", "Trail");
            builder.AddComponentParameter(3, "Error", "Fix the trail.");
            builder.CloseComponent();
        })));

        await cut.Find("form").SubmitAsync();

        var target = cut.Find("[data-part=link]").GetAttribute("href")!.Split('#')[1];
        Assert.Contains(target, cut.FindAll("[id]").Select(element => element.Id));
    }

    [Fact]
    public void HeadingLevel_ShouldSetTheHeadingsElement_WhenGiven()
    {
        var cut = Render<ValidationSummaryServerExample>();

        Assert.Equal("H3", cut.Find("[data-part=title]").TagName);
        Assert.Equal("The trail wasn't saved", cut.Find("[data-part=title]").TextContent);
    }

    [Fact]
    public void Render_ShouldListTheMessages_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<ValidationSummaryServerExample>();

        Assert.Equal(["That name is taken.", "New trails close for the winter on December 1."],
            cut.Tb().ValidationSummary().Messages);
    }

    [Fact]
    public void Render_ShouldThrow_WhenOutsideAForm()
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbValidationSummary>());
    }

    // A booking that's invalid as a whole, with a message that names no member.
    private sealed class Booking : IValidatableObject
    {
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
            [new("Pick at least one trail.")];
    }
}
