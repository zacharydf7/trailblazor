using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor.Tests.Components;

public class TbStepperTests : BunitContext
{
    public TbStepperTests()
    {
        this.AddTrailblazor();
    }

    private IRenderedComponent<TbStepper> RenderStepper(string active,
        Action<ComponentParameterCollectionBuilder<TbStepper>>? configure = null) => Render<TbStepper>(parameters =>
    {
        parameters.Add(stepper => stepper.ActiveKey, active)
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Trip").Add(s => s.Completed, true)
                .Add(s => s.Description, "Where and when").AddChildContent("Pick the dates"))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Gear").Add(s => s.Optional, true)
                .AddChildContent("Pack light"))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Payment").Add(s => s.Key, "pay"));
        configure?.Invoke(parameters);
    });

    private static string Header(IRenderedComponent<TbStepper> cut, int step) =>
        cut.FindAll("[data-part=step]")[step].Children[0].GetAttribute("data-part")!;

    [Fact]
    public void Render_ShouldListTheStepsAndMarkTheCurrentOne_WhenGivenSteps()
    {
        var cut = RenderStepper("Gear");

        var list = cut.Find("ol[data-part=stepper]");
        var current = cut.Find("[aria-current=step]");

        Assert.Equal(("list", "Progress"), (list.GetAttribute("role"), list.GetAttribute("aria-label")));
        Assert.Equal(("BUTTON", "Gear"), (current.TagName, current.QuerySelector("[data-part=title]")!.TextContent));
        Assert.Equal(["step-button", "step-button", "step-header"], [Header(cut, 0), Header(cut, 1), Header(cut, 2)]);
        Assert.Equal("Optional", cut.Find("[data-part=optional]").TextContent);
        Assert.Equal("Where and when", cut.Find("[data-part=description]").TextContent);
        Assert.Contains("Completed", cut.FindAll("[data-part=step]")[0].TextContent);
        Assert.Contains("tb-stepper__step--completed", cut.FindAll("[data-part=step]")[0].ClassList);
        Assert.Equal("true", cut.Find("[data-part=indicator]").GetAttribute("aria-hidden"));
    }

    [Fact]
    public void StepButton_ShouldMoveToACompletedStep_WhenPressed()
    {
        var changes = new List<string?>();
        var cut = RenderStepper("Gear", parameters => parameters.Add(stepper => stepper.ActiveKeyChanged,
            (string? active) => changes.Add(active)));

        cut.FindAll("[data-part=step-button]")[0].Click();

        Assert.Equal(["Trip"], changes);
        Assert.Equal("Trip", cut.Find("[aria-current=step] [data-part=title]").TextContent);
        Assert.Equal("step-button", Header(cut, 0));
    }

    [Fact]
    public async Task StepButton_ShouldCountTheMoveOnceActiveKeyChangedHasFinished_WhenTheHandlerIsSlow()
    {
        var changed = new TaskCompletionSource();
        var cut = RenderStepper("Gear", parameters => parameters.Add(stepper => stepper.ActiveKeyChanged,
            (string? _) => changed.Task));

        cut.FindAll("[data-part=step-button]")[0].Click();
        var pending = cut.Find("[data-part=stepper]").GetAttribute("data-commits");
        await cut.InvokeAsync(changed.SetResult);

        Assert.Equal(("0", "1"), (pending, cut.Find("[data-part=stepper]").GetAttribute("data-commits")));
    }

    [Fact]
    public void StepButton_ShouldDoNothing_WhenItIsTheCurrentStep()
    {
        var changes = new List<string?>();
        var cut = RenderStepper("Gear", parameters => parameters.Add(stepper => stepper.ActiveKeyChanged,
            (string? active) => changes.Add(active)));

        cut.Find("[aria-current=step]").Click();

        Assert.Empty(changes);
    }

    [Fact]
    public void StepButton_ShouldEndItsTextWithItsState_WhenItIsCompleted()
    {
        var cut = RenderStepper("Gear");

        var trip = cut.FindAll("[data-part=step-button]")[0];

        Assert.Equal(["Trip", "Where and when", "Completed"], trip.QuerySelectorAll(".tb-stepper__text > span")
            .Select(part => part.TextContent));
    }

    [Fact]
    public void Render_ShouldLetPeopleGoToAnyStep_WhenNotLinear()
    {
        var cut = RenderStepper("Trip", parameters => parameters.Add(stepper => stepper.Linear, false));

        cut.FindAll("[data-part=step-button]")[2].Click();

        Assert.Equal("Payment", cut.Find("[aria-current=step] [data-part=title]").TextContent);
    }

    [Fact]
    public void Render_ShouldKeepPeopleFromAStep_WhenItIsDisabled()
    {
        var cut = Render<TbStepper>(parameters => parameters.Add(stepper => stepper.ActiveKey, "Trip")
            .Add(stepper => stepper.Linear, false)
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Trip"))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Gear").Add(s => s.Disabled, true)));

        Assert.Equal("step-header", Header(cut, 1));
        Assert.Contains("tb-stepper__step--disabled", cut.FindAll("[data-part=step]")[1].ClassList);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadOnly_ShouldShowEveryStepAsAStatusAndKeepTheCurrentMark_WhenSet(bool linear)
    {
        var cut = RenderStepper("Gear", parameters => parameters.Add(stepper => stepper.ReadOnly, true)
            .Add(stepper => stepper.Linear, linear));

        Assert.Empty(cut.FindAll("button"));
        Assert.Equal(["step-header", "step-header", "step-header"], [Header(cut, 0), Header(cut, 1), Header(cut, 2)]);
        Assert.Equal("Gear", cut.Find("div[aria-current=step] [data-part=title]").TextContent);
        Assert.Contains("tb-stepper__step--completed", cut.FindAll("[data-part=step]")[0].ClassList);
        Assert.Equal("Pack light", cut.Find("[data-part=content]").TextContent.Trim());
        Assert.Equal("", cut.Find("ol[data-part=stepper]").GetAttribute("data-readonly"));

        cut.Render(parameters => parameters.Add(stepper => stepper.ActiveKey, "pay"));

        Assert.Equal("Payment", cut.Tb().Stepper().Current);
    }

    [Fact]
    public void Render_ShouldShowTheErrorInPlaceOfTheCheck_WhenAStepHasOne()
    {
        var cut = Render<TbStepper>(parameters => parameters.Add(stepper => stepper.ActiveKey, "Gear")
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Trip").Add(s => s.Completed, true)
                .Add(s => s.Error, "Pick a date."))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Gear")));

        var step = cut.FindAll("[data-part=step]")[0];

        Assert.Equal("Pick a date.", step.QuerySelector("[data-part=error]")!.TextContent);
        Assert.Contains("tb-stepper__step--error", step.ClassList);
        Assert.DoesNotContain("tb-stepper__step--completed", step.ClassList);
        Assert.DoesNotContain("Completed", step.TextContent);
    }

    [Theory]
    [InlineData(true, "[data-part=step] > [data-part=content]")]
    [InlineData(false, "ol + [data-part=content]")]
    public void Render_ShouldShowOnlyTheCurrentStepsContent_WhenGivenALayout(bool vertical, string place)
    {
        var cut = RenderStepper("Gear", parameters => parameters.Add(stepper => stepper.Vertical, vertical));

        Assert.Equal(["Pack light"], cut.FindAll("[data-part=content]").Select(content => content.TextContent.Trim()));
        Assert.Single(cut.FindAll(place));
    }

    [Fact]
    public void Labels_ShouldWordTheOptionalCompletedAndCurrentStep_WhenGiven()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderStepper("Gear", parameters => parameters.Add(stepper => stepper.Labels,
            new() { Optional = "Can skip", Completed = "Done", Current = "Now on {0}" }));

        cut.Render(parameters => parameters.Add(stepper => stepper.ActiveKey, "pay"));

        Assert.Equal("Can skip", cut.Find("[data-part=optional]").TextContent);
        Assert.Contains("Done", cut.FindAll("[data-part=step]")[0].TextContent);
        announcer.WaitForAssertion(() =>
            Assert.Equal("Now on Payment", announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public void ActiveKey_ShouldAnnounceTheNewStep_WhenItChangesAfterTheFirstRender()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderStepper("Gear");
        Assert.Empty(announcer.FindAll("[role=status] p"));

        cut.Render(parameters => parameters.Add(stepper => stepper.ActiveKey, "pay"));

        announcer.WaitForAssertion(() =>
            Assert.Equal("Current step: Payment", announcer.Find("[role=status] p").TextContent));
    }

    [Fact]
    public void Render_ShouldPutAStepsClassStyleAndAttributesOnItsListItem_WhenTheyArePassed()
    {
        var cut = Render<TbStepper>(parameters => parameters.AddChildContent<TbStep>(step => step
            .Add(s => s.Title, "Trip").Add(s => s.Class, "trip").Add(s => s.Style, "color: teal")
            .AddUnmatched("data-kind", "first")));

        var item = cut.Find("li");

        Assert.Contains("trip", item.ClassList);
        Assert.Equal(("color: teal", "first"), (item.GetAttribute("style"), item.GetAttribute("data-kind")));
    }

    private IRenderedComponent<TbStepper> RenderWizard(string active, List<string?> changes,
        Action<ComponentParameterCollectionBuilder<TbStepper>>? configure = null) => Render<TbStepper>(parameters =>
    {
        parameters.Add(stepper => stepper.ActiveKey, active).Add(stepper => stepper.AriaLabel, "Sign-up")
            .Add(stepper => stepper.ShowNavigation, true)
            .Add(stepper => stepper.ActiveKeyChanged, (string? key) => changes.Add(key))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Account").AddChildContent("Choose a name"))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Profile").AddChildContent("Add a photo"))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Plan").AddChildContent("Pick a plan"));
        configure?.Invoke(parameters);
    });

    private static string[] Buttons(IRenderedComponent<TbStepper> cut) =>
        [.. cut.FindAll("[data-part=navigation] > button").Select(button => button.GetAttribute("data-part")!)];

    [Fact]
    public async Task Navigation_ShouldMoveThroughTheStepsAndShowTheCompletedContent_WhenItsButtonsArePressed()
    {
        var changes = new List<string?>();
        var finished = 0;
        var cut = RenderWizard("Account", changes, parameters => parameters
            .Add(stepper => stepper.OnFinish, () => finished++)
            .Add(stepper => stepper.CompletedContent, "You're signed up."));
        var stepper = cut.Tb().Stepper("Sign-up");
        Assert.Equal(["next"], Buttons(cut));

        await stepper.NextAsync();
        Assert.Equal("Profile", stepper.Current);
        Assert.Equal(["back", "next"], Buttons(cut));
        Assert.Contains("tb-stepper__step--completed", cut.FindAll("[data-part=step]")[0].ClassList);
        Assert.Equal("step-button", Header(cut, 0));

        await stepper.NextAsync();
        Assert.Equal("Plan", stepper.Current);
        Assert.Equal(["back", "finish"], Buttons(cut));
        Assert.Equal("Pick a plan", cut.Find("ol + [data-part=content]").TextContent.Trim());

        await stepper.BackAsync();
        Assert.Equal("Profile", stepper.Current);
        await stepper.NextAsync();
        await stepper.FinishAsync();

        Assert.Equal(["Profile", "Plan", "Profile", "Plan"], changes);
        Assert.Equal(1, finished);
        Assert.Equal("You're signed up.", cut.Find("ol + [data-part=completed]").TextContent);
        Assert.Equal("-1", cut.Find("[data-part=completed]").GetAttribute("tabindex"));
        Assert.Empty(cut.FindAll("[data-part=navigation], [data-part=content], [data-part=step-button]"));
        Assert.Equal(3, cut.FindAll(".tb-stepper__step--completed").Count);
    }

    [Fact]
    public async Task ActiveKey_ShouldStartTheStepperOver_WhenTheAppSetsItAfterFinish()
    {
        var cut = RenderWizard("Plan", [], parameters => parameters
            .Add(stepper => stepper.CompletedContent, "You're signed up."));
        await cut.Tb().Stepper("Sign-up").FinishAsync();

        cut.Render(parameters => parameters.Add(stepper => stepper.ActiveKey, "Account"));

        Assert.Empty(cut.FindAll("[data-part=completed], .tb-stepper__step--completed"));
        Assert.Equal("Choose a name", cut.Find("ol + [data-part=content]").TextContent.Trim());
        Assert.Equal(["next"], Buttons(cut));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KeepAlive_ShouldKeepWhatWasTypedUnbound_WhenPeopleLeaveAStepAndComeBack(bool vertical)
    {
        var cut = RenderKeptSteps(vertical);
        var stepper = cut.Tb().Stepper("Sign-up");
        await cut.Tb().TextField("Account note").EnterAsync("Ada");
        Assert.Single(cut.FindAll("[data-part=content]"));

        await stepper.NextAsync();

        Assert.Equal([true, false], Hidden(cut));
        Assert.Single(cut.FindAll("[data-part=navigation]"));

        await stepper.BackAsync();

        Assert.Equal([false, true], Hidden(cut));
        Assert.Equal("Ada", cut.Tb().TextField("Account note").Text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KeepAlive_ShouldKeepTheContentUntilTheStepperStartsOver_WhenPeopleFinish(bool vertical)
    {
        var cut = RenderKeptSteps(vertical);
        cut.Render(parameters => parameters.Add(wizard => wizard.CompletedContent, "You're signed up."));
        var stepper = await FillInAndFinishAsync(cut);
        Assert.Equal("You're signed up.", cut.Find("[data-part=completed]").TextContent);
        Assert.Equal([true, true], Hidden(cut));

        cut.Render(parameters => parameters.Add(wizard => wizard.ActiveKey, "Plan"));

        Assert.Equal([false], Hidden(cut));
        Assert.True(string.IsNullOrEmpty(cut.Tb().TextField("Plan note").Text));
        await stepper.BackAsync();
        Assert.True(string.IsNullOrEmpty(cut.Tb().TextField("Account note").Text));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KeepAlive_ShouldKeepTheContentAfterFinish_WhenThereIsNoCompletedContent(bool vertical)
    {
        var cut = RenderKeptSteps(vertical);
        var stepper = await FillInAndFinishAsync(cut);

        cut.Render(parameters => parameters.Add(wizard => wizard.ActiveKey, "Plan"));

        Assert.Equal("Yearly", cut.Tb().TextField("Plan note").Text);
        await stepper.BackAsync();
        Assert.Equal("Ada", cut.Tb().TextField("Account note").Text);
    }

    private static async Task<TbStepperDriver> FillInAndFinishAsync(IRenderedComponent<TbStepper> cut)
    {
        var stepper = cut.Tb().Stepper("Sign-up");
        await cut.Tb().TextField("Account note").EnterAsync("Ada");
        await stepper.NextAsync();
        await cut.Tb().TextField("Plan note").EnterAsync("Yearly");
        await stepper.FinishAsync();
        return stepper;
    }

    private IRenderedComponent<TbStepper> RenderKeptSteps(bool vertical) => Render<TbStepper>(parameters => parameters
        .Add(stepper => stepper.AriaLabel, "Sign-up").Add(stepper => stepper.ShowNavigation, true)
        .Add(stepper => stepper.KeepAlive, true).Add(stepper => stepper.Vertical, vertical)
        .Add(stepper => stepper.ActiveKey, "Account")
        .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Account")
            .AddChildContent<TbTextField<string>>(field => field.Add(f => f.Label, "Account note")))
        .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Plan")
            .AddChildContent<TbTextField<string>>(field => field.Add(f => f.Label, "Plan note"))));

    private static IEnumerable<bool> Hidden(IRenderedComponent<TbStepper> cut) =>
        cut.FindAll("[data-part=content]").Select(content => content.HasAttribute("hidden"));

    [Fact]
    public async Task Back_ShouldKeepTheStepsLeftWithNext_WhenPressedAfterFinishWithABoundActiveKey()
    {
        var cut = Render<BoundWizard>();
        var stepper = cut.Tb().Stepper("Sign-up");
        await stepper.NextAsync();
        await stepper.NextAsync();
        await stepper.FinishAsync();

        await stepper.BackAsync();

        Assert.Equal("Profile", stepper.Current);
        Assert.Equal(3, cut.FindAll(".tb-stepper__step--completed").Count);
    }

    // A stepper whose ActiveKey is bound, so each move comes back as a new ActiveKey.
    private sealed class BoundWizard : ComponentBase
    {
        private string? _step = "Account";

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbStepper>(0);
            builder.AddComponentParameter(1, nameof(TbStepper.AriaLabel), "Sign-up");
            builder.AddComponentParameter(2, nameof(TbStepper.ShowNavigation), true);
            builder.AddComponentParameter(3, nameof(TbStepper.ActiveKey), _step);
            builder.AddComponentParameter(4, nameof(TbStepper.ActiveKeyChanged),
                EventCallback.Factory.Create<string?>(this, key => _step = key));
            builder.AddComponentParameter(5, nameof(TbStepper.ChildContent), (RenderFragment)(steps =>
            {
                AddStep(steps, 0, "Account", disabled: false);
                AddStep(steps, 10, "Profile", disabled: false);
                AddStep(steps, 20, "Plan", disabled: false);
            }));
            builder.CloseComponent();
        }
    }

    [Fact]
    public void Navigation_ShouldBeLeftOut_WhenNoStepIsCurrent()
    {
        var cut = RenderWizard("Somewhere else", []);

        Assert.Empty(cut.FindAll("[data-part=navigation], [data-part=content]"));
    }

    [Fact]
    public async Task Render_ShouldStartOnTheFirstStepThatIsntDisabled_WhenNoActiveKeyIsGiven()
    {
        List<string?> moves = [];
        var announcer = Render<AnnouncerHost>();
        var cut = Render<TbStepper>(parameters => parameters.Add(stepper => stepper.AriaLabel, "Sign-up")
            .Add(stepper => stepper.ShowNavigation, true).Add(stepper => stepper.ActiveKeyChanged, moves.Add)
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Account").Add(s => s.Disabled, true))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Profile").AddChildContent("Add a photo"))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Plan").AddChildContent("Pick a plan")));
        var stepper = cut.Tb().Stepper("Sign-up");
        Assert.Equal(("Profile", "Add a photo"),
            (stepper.Current, cut.Find("ol + [data-part=content]").TextContent.Trim()));
        Assert.Empty(announcer.FindAll("[role=status] p"));

        await stepper.NextAsync();
        cut.Render(parameters => parameters.Add(shown => shown.AriaLabel, "Sign-up"));

        Assert.Equal(("Plan", "Pick a plan"),
            (stepper.Current, cut.Find("ol + [data-part=content]").TextContent.Trim()));
        Assert.Equal(["Plan"], moves);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldStartOnceItCan_WhenEveryStepWasDisabledOrTheStepperWasReadOnly(bool readOnly)
    {
        void Show(ComponentParameterCollectionBuilder<TbStepper> parameters, bool loading) => parameters
            .Add(stepper => stepper.ShowNavigation, true).Add(stepper => stepper.ReadOnly, loading && readOnly)
            .Add(stepper => stepper.ChildContent, builder =>
            {
                foreach (var title in new[] { "Account", "Plan" })
                {
                    builder.OpenComponent<TbStep>(0);
                    builder.AddComponentParameter(1, nameof(TbStep.Title), title);
                    builder.AddComponentParameter(2, nameof(TbStep.Disabled), loading && !readOnly);
                    builder.AddComponentParameter(3, nameof(TbStep.ChildContent),
                        (RenderFragment)(content => content.AddContent(0, $"Fill in {title}")));
                    builder.CloseComponent();
                }
            });
        var cut = Render<TbStepper>(parameters => Show(parameters, loading: true));
        Assert.Empty(cut.FindAll("[aria-current], [data-part=content], [data-part=next]"));

        cut.Render(parameters => Show(parameters, loading: false));

        Assert.Equal("Fill in Account", cut.Find("ol + [data-part=content]").TextContent.Trim());
        Assert.Single(cut.FindAll("[aria-current]"));
        Assert.Single(cut.FindAll("[data-part=next]"));
    }

    // In a loop without keys, Blazor gives a removed step's component the next one's title and removes the last.
    [Theory]
    [InlineData("Plan", "Account,Gear,Plan,Pay", "Pay", false)]
    [InlineData("Plan", "Account,Gear,Plan,Pay", "Pay", true)]
    [InlineData("Plan", "Account,Gear,Plan", "Account", false)]
    [InlineData("Plan", "Account,Gear,Plan", "Account", true)]
    [InlineData("Plan", "Plan", null, false)]
    [InlineData("Account", "Account,Plan", "Plan", false)]
    public async Task Step_ShouldGiveItsPlaceToTheOneAfterItOrBefore_WhenTheAppRemovesTheCurrentOne(string current,
        string titles, string? next, bool loop)
    {
        var all = titles.Split(',');
        var cut = await RenderOrderAsync(all, current, loop);

        cut.Render(parameters => parameters
            .Add(stepper => stepper.ChildContent, OrderSteps(all, all.Where(title => title != current), loop)));

        Assert.Equal(next is null ? [] : [$"{next} content"], Contents(cut));
    }

    [Fact]
    public async Task Step_ShouldBeCurrent_WhenItComesInTheCurrentOnesPlace()
    {
        string[] all = ["Cart", "Delivery", "Pickup", "Pay"];
        var order = JSInterop.SetupModule("./_content/Trailblazor/markup-order.js");
        order.Setup<int[]>("orderOf", _ => true).SetResult([0, 2, 1]);
        var cut = await RenderOrderAsync(all, "Delivery", loop: false, without: "Pickup");

        cut.Render(parameters => parameters
            .Add(stepper => stepper.ChildContent, OrderSteps(all, ["Cart", "Pickup", "Pay"], loop: false)));

        Assert.Equal(["Pickup content"], Contents(cut));
    }

    [Fact]
    public async Task Step_ShouldBeCurrentAgain_WhenAllTheStepsGoAndComeBack()
    {
        string[] all = ["Cart", "Delivery", "Pay"];
        var cut = await RenderOrderAsync(all, "Delivery", loop: false);

        cut.Render(parameters => parameters.Add(stepper => stepper.ChildContent, OrderSteps(all, [], loop: false)));
        Assert.Empty(Contents(cut));
        cut.Render(parameters => parameters.Add(stepper => stepper.ChildContent, OrderSteps(all, all, loop: false)));

        Assert.Equal(["Delivery content"], Contents(cut));
    }

    private async Task<IRenderedComponent<TbStepper>> RenderOrderAsync(string[] all, string current, bool loop,
        string? without = null)
    {
        var cut = Render<TbStepper>(parameters => parameters.Add(stepper => stepper.Linear, false)
            .Add(stepper => stepper.AriaLabel, "Order")
            .Add(stepper => stepper.ChildContent, OrderSteps(all, all.Where(title => title != without), loop)));
        if (current != all[0])
        {
            await cut.Tb().Stepper("Order").GoToAsync(current);
        }

        Assert.Equal([$"{current} content"], Contents(cut));
        return cut;
    }

    // Gear is disabled, so it can't be the current step. Outside a loop, each step keeps its own component.
    private static RenderFragment OrderSteps(string[] all, IEnumerable<string> shown, bool loop) => builder =>
    {
        foreach (var title in shown)
        {
            AddStep(builder, loop ? 0 : 10 * Array.IndexOf(all, title), title, title == "Gear");
        }
    };

    private static IEnumerable<string> Contents(IRenderedComponent<TbStepper> cut) =>
        cut.FindAll("[data-part=content]").Select(content => content.TextContent.Trim());

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldHaveNoCurrentStep_WhenActiveKeyIsNullOrTheStepperIsReadOnly(bool bound)
    {
        var cut = Render<TbStepper>(parameters =>
        {
            parameters.AddChildContent<TbStep>(step => step.Add(s => s.Title, "Sent").AddChildContent("On its way"));
            if (bound)
            {
                parameters.Add(stepper => stepper.ActiveKey, null);
            }
            else
            {
                parameters.Add(stepper => stepper.ReadOnly, true);
            }
        });

        Assert.Empty(cut.FindAll("[aria-current], [data-part=content]"));
    }

    [Fact]
    public void Render_ShouldShowTheIconUntilTheStepIsDoneOrHasAnError_WhenAStepHasOne()
    {
        var cart = new Icon("<path d=\"M3 3h18v18H3z\" />");
        var cut = Render<TbStepper>(parameters => parameters
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Cart").Add(s => s.Icon, cart))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Delivery").Add(s => s.Icon, cart)
                .Add(s => s.Completed, true))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Payment").Add(s => s.Icon, cart)
                .Add(s => s.Error, "Card declined"))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Review")));

        var steps = cut.FindAll("[data-part=step]");
        Assert.Equal([true, false, false], steps.Take(3).Select(step =>
            step.QuerySelector("[data-part=indicator]")!.InnerHtml.Contains("M3 3h18v18H3z")));
        Assert.All(steps.Take(3), step => Assert.Single(step.QuerySelectorAll("[data-part=indicator] svg")));
        // The stylesheet numbers the steps without this class.
        Assert.Equal([true, true, true, false], steps.Select(step => step.ClassList.Contains("tb-stepper__step--icon")));
    }

    [Fact]
    public void Error_ShouldBeReadOutWithTheStepsTitle_WhenItAppears()
    {
        var cut = Render<TbStepper>(parameters => parameters
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Payment")));

        cut.FindComponent<TbStep>().Render(parameters => parameters.Add(step => step.Error, "Card declined"));

        Assert.Equal(["Payment: Card declined"], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Enter_ShouldDoWhatNextAndFinishDo_WhenAStepHasAForm()
    {
        var finished = 0;
        var submitted = 0;
        var cut = Render<TbStepper>(parameters => parameters.Add(stepper => stepper.AriaLabel, "Sign-up")
            .Add(stepper => stepper.ShowNavigation, true).Add(stepper => stepper.OnFinish, () => finished++)
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Account").AddChildContent<TbForm>(form => form
                .Add(f => f.OnValidSubmit, () => submitted++)
                .AddChildContent<TbTextField<string>>(field => field.Add(f => f.Label, "Name")
                    .Add(f => f.Required, true))))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Plan").AddChildContent<TbForm>()));
        var stepper = cut.Tb().Stepper("Sign-up");

        await cut.Find("form [data-part=enter]").ClickAsync();
        Assert.Equal(("Account", "Name is required."),
            (stepper.Current, cut.Find("[data-part=error]").TextContent.Trim()));
        await cut.Tb().TextField("Name").EnterAsync("Ada");
        await cut.Find("form [data-part=enter]").ClickAsync();
        Assert.Equal(("Plan", 0), (stepper.Current, finished));
        await cut.Find("form [data-part=enter]").ClickAsync();

        Assert.Equal((1, 0), (finished, submitted));
    }

    [Fact]
    public void Enter_ShouldPressTheFormsOwnButton_WhenItHasOne()
    {
        var cut = Render<TbStepper>(parameters => parameters.Add(stepper => stepper.ShowNavigation, true)
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Account").AddChildContent<TbForm>(form => form
                .AddChildContent<TbButton>(button => button.Add(b => b.Type, ButtonType.Submit)
                    .AddChildContent("Check the name")))));

        // Browsers press a form's first submit button for Enter.
        Assert.Equal("Check the name", cut.Find("form [type=submit]").TextContent.Trim());
    }

    [Theory]
    [InlineData("no buttons")]
    [InlineData("dialog")]
    [InlineData("popover")]
    public void Enter_ShouldBeLeftToTheForm_WhenItIsntPartOfAStepWithButtons(string place)
    {
        var cut = Render<TbStepper>(parameters => parameters.Add(stepper => stepper.ShowNavigation, place != "no buttons")
            .AddChildContent<TbStep>(step =>
            {
                step.Add(s => s.Title, "Account");
                switch (place)
                {
                    case "dialog":
                        step.AddChildContent<TbDialog>(dialog => dialog.Add(d => d.Title, "Add a guest")
                            .Add(d => d.Open, true).AddChildContent<TbForm>());
                        break;
                    case "popover":
                        step.AddChildContent<TbPopover>(popover => popover.Add(p => p.Open, true)
                            .Add(p => p.Label, "Add a guest").AddChildContent<TbForm>());
                        break;
                    default:
                        step.AddChildContent<TbForm>();
                        break;
                }
            }));

        Assert.Single(cut.FindAll("form"));
        Assert.Empty(cut.FindAll("[data-part=enter]"));
    }

    [Fact]
    public void Navigation_ShouldFollowTheSteps_WhenTheAppDisablesTheLastOne()
    {
        var cut = RenderSteps("Profile");

        cut.Render(parameters => parameters.Add(stepper => stepper.ChildContent, (RenderFragment)(builder =>
        {
            AddStep(builder, 0, "Account", disabled: false);
            AddStep(builder, 10, "Profile", disabled: false);
            AddStep(builder, 20, "Plan", disabled: true);
        })));

        Assert.Equal(["back", "finish"], Buttons(cut));
    }

    [Fact]
    public async Task Panel_ShouldShowTheStepsNewContent_WhenTheStepRendersAgainOnItsOwn()
    {
        var cut = Render<TbStepper>(parameters => parameters.Add(stepper => stepper.ActiveKey, "Profile")
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Account"))
            .AddChildContent<StepHolder>());

        await cut.InvokeAsync(() => cut.FindComponent<StepHolder>().Instance.Show("Pick a nickname"));

        Assert.Equal("Pick a nickname", cut.Find("ol + [data-part=content]").TextContent.Trim());
    }

    // A step inside a component of the app's that renders again by itself, with content that captures a local.
    private sealed class StepHolder : ComponentBase
    {
        private string _text = "Add a photo";

        public void Show(string text)
        {
            _text = text;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            var text = _text;
            builder.OpenComponent<TbStep>(0);
            builder.AddComponentParameter(1, nameof(TbStep.Title), "Profile");
            builder.AddComponentParameter(2, nameof(TbStep.ChildContent),
                (RenderFragment)(inner => inner.AddContent(0, text)));
            builder.CloseComponent();
        }
    }

    [Fact]
    public async Task Next_ShouldGoToAStepInsertedLater_WhenThePageSaysWhereItSits()
    {
        var order = JSInterop.SetupModule("./_content/Trailblazor/markup-order.js");
        order.Setup<int[]>("orderOf", _ => true).SetResult([0, 1, 3, 2]);
        var cut = RenderSteps("Profile");

        cut.Render(parameters => parameters.Add(stepper => stepper.ChildContent, (RenderFragment)(builder =>
        {
            AddStep(builder, 0, "Account", disabled: false);
            AddStep(builder, 10, "Profile", disabled: false);
            AddStep(builder, 15, "Shipping", disabled: false);
            AddStep(builder, 20, "Plan", disabled: false);
        })));
        await cut.Tb().Stepper("Sign-up").NextAsync();

        Assert.Equal("Shipping", cut.Tb().Stepper("Sign-up").Current);
        Assert.Equal(["back", "next"], Buttons(cut));
    }

    // A step in another component registers once the steps beside that component have.
    [Theory]
    [InlineData(null, "Account", "next")]
    [InlineData("Profile", "Profile", "back,finish")]
    public void Render_ShouldStartInMarkupOrder_WhenTheFirstStepIsInAnotherComponent(string? active, string start,
        string buttons)
    {
        var order = JSInterop.SetupModule("./_content/Trailblazor/markup-order.js");
        order.Setup<int[]>("orderOf", _ => true).SetResult([1, 0]);

        var cut = Render<TbStepper>(parameters =>
        {
            parameters.Add(stepper => stepper.AriaLabel, "Sign-up").Add(stepper => stepper.ShowNavigation, true)
                .Add(stepper => stepper.ChildContent, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<AccountStep>(0);
                    builder.CloseComponent();
                    AddStep(builder, 10, "Profile", disabled: false);
                }));
            if (active is not null)
            {
                parameters.Add(stepper => stepper.ActiveKey, active);
            }
        });

        Assert.Equal(start, cut.Tb().Stepper("Sign-up").Current);
        Assert.Equal(buttons.Split(','), Buttons(cut));
    }

    // The first step is a component deeper than the second, so it registers later.
    [Fact]
    public async Task Render_ShouldMoveTheStartWithoutSayingSo_WhenThePageAnswersLate()
    {
        var order = JSInterop.SetupModule("./_content/Trailblazor/markup-order.js").Setup<int[]>("orderOf", _ => true);
        var cut = Render<TbStepper>(parameters => parameters.Add(stepper => stepper.AriaLabel, "Sign-up")
            .Add(stepper => stepper.KeepAlive, true)
            .AddChildContent<DynamicComponent>(step => step.Add(component => component.Type, typeof(AccountStep)))
            .AddChildContent<ProfileStep>());
        Assert.Equal("Profile", cut.Tb().Stepper("Sign-up").Current);

        await cut.InvokeAsync(() => order.SetResult([1, 0]));

        cut.WaitForAssertion(() => Assert.Equal("Account", cut.Tb().Stepper("Sign-up").Current));
        Assert.Equal(["Account content"], Contents(cut));
        Assert.Empty(Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    private sealed class AccountStep : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) =>
            AddStep(builder, 0, "Account", disabled: false);
    }

    private sealed class ProfileStep : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) =>
            AddStep(builder, 0, "Profile", disabled: false);
    }

    // The same sequences as each test's later render, so the steps it keeps stay the same components.
    private IRenderedComponent<TbStepper> RenderSteps(string active) => Render<TbStepper>(parameters => parameters
        .Add(stepper => stepper.ActiveKey, active).Add(stepper => stepper.AriaLabel, "Sign-up")
        .Add(stepper => stepper.ShowNavigation, true).Add(stepper => stepper.ChildContent, (RenderFragment)(builder =>
        {
            AddStep(builder, 0, "Account", disabled: false);
            AddStep(builder, 10, "Profile", disabled: false);
            AddStep(builder, 20, "Plan", disabled: false);
        })));

    private static void AddStep(RenderTreeBuilder builder, int sequence, string title, bool disabled,
        string? content = null)
    {
        builder.OpenComponent<TbStep>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbStep.Title), title);
        builder.AddComponentParameter(sequence + 2, nameof(TbStep.Disabled), disabled);
        builder.AddComponentParameter(sequence + 3, nameof(TbStep.ChildContent),
            (RenderFragment)(inner => inner.AddContent(0, content ?? $"{title} content")));
        builder.CloseComponent();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadOnly_ShouldLeaveOutTheButtonsButKeepTheContent_WhenShowNavigationIsSet(bool vertical)
    {
        var cut = RenderWizard("Profile", [], parameters => parameters.Add(stepper => stepper.ReadOnly, true)
            .Add(stepper => stepper.Vertical, vertical));

        Assert.Empty(cut.FindAll("[data-part=navigation]"));
        Assert.Equal("Add a photo", cut.Find("[data-part=content]").TextContent.Trim());
        var stepper = cut.Tb().Stepper("Sign-up");
        Assert.Equal("The step \"Account\" can't be chosen: the stepper is read-only.",
            (await Assert.ThrowsAsync<InvalidOperationException>(() => stepper.GoToAsync("Account"))).Message);
        Assert.Contains("Next", (await Assert.ThrowsAsync<InvalidOperationException>(stepper.NextAsync)).Message);
    }

    [Fact]
    public async Task Navigation_ShouldSitInTheCurrentStepsContent_WhenTheStepperIsVertical()
    {
        var cut = RenderWizard("Profile", [], parameters => parameters.Add(stepper => stepper.Vertical, true));

        await cut.Tb().Stepper("Sign-up").NextAsync();

        var content = cut.Find("[aria-current=step] + [data-part=content]");
        Assert.Contains("Pick a plan", content.TextContent);
        Assert.Equal(["back", "finish"], [.. content.QuerySelectorAll("[data-part=navigation] > button")
            .Select(button => button.GetAttribute("data-part")!)]);
    }

    [Fact]
    public async Task Navigation_ShouldFocusTheNewStepAndAnnounceIt_WhenNextOrBackIsPressed()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = RenderWizard("Account", []);

        await cut.Tb().Stepper("Sign-up").NextAsync();
        announcer.WaitForAssertion(() =>
            Assert.Equal("Current step: Profile", announcer.Find("[role=status] p").TextContent));
        var profile = cut.Find("[aria-current=step]").GetAttribute("blazor:elementreference");
        await cut.Tb().Stepper("Sign-up").BackAsync();

        var focused = JSInterop.Invocations.Where(call => call.Identifier.EndsWith(".focus"))
            .Select(call => ((ElementReference)call.Arguments[0]!).Id);
        // A reference shows in the markup only in the render that captured it, so the first step's isn't there now.
        Assert.Equal(2, focused.Count());
        Assert.Equal(profile, focused.First());
        Assert.NotEqual(profile, focused.Last());
        announcer.WaitForAssertion(() =>
            Assert.Equal("Current step: Account", announcer.FindAll("[role=status] p")[^1].TextContent));
    }

    [Fact]
    public async Task Next_ShouldStayAndFocusTheFirstError_WhenTheStepsFormIsInvalid()
    {
        var changes = new List<string?>();
        var asked = 0;
        var cut = Render<TbStepper>(parameters => parameters.Add(stepper => stepper.AriaLabel, "Sign-up")
            .Add(stepper => stepper.ActiveKey, "Account").Add(stepper => stepper.ShowNavigation, true)
            .Add(stepper => stepper.ActiveKeyChanged, (string? key) => changes.Add(key))
            .Add(stepper => stepper.CanChange, _ =>
            {
                asked++;
                return Task.FromResult(true);
            })
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Account").AddChildContent<TbForm>(form => form
                .AddChildContent<TbTextField<string>>(field => field.Add(f => f.Label, "Email")
                    .Add(f => f.Required, true))))
            .AddChildContent<TbStep>(step => step.Add(s => s.Title, "Profile")));

        await cut.Tb().Stepper("Sign-up").NextAsync();

        Assert.Equal(("Account", 0), (cut.Tb().Stepper("Sign-up").Current, asked));
        Assert.Empty(changes);
        Assert.Equal("Email is required.", cut.Find("[data-part=error]").TextContent.Trim());
        cut.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, call => call.Identifier == "focusFirstError"));
    }

    [Theory]
    [InlineData("Profile", "next", 1, 2, "Profile", "Plan")]
    [InlineData("Profile", "back", 1, 0, "Profile", "Account")]
    [InlineData("Profile", "step", 1, 0, "Profile", "Account")]
    [InlineData("Plan", "finish", 2, 3, "Plan", null)]
    public async Task CanChange_ShouldKeepTheStep_WhenItRefusesAMove(string active, string route, int fromIndex,
        int toIndex, string fromKey, string? toKey)
    {
        var changes = new List<string?>();
        var asked = new List<StepChange>();
        var finished = 0;
        var cut = RenderWizard(active, changes, parameters => parameters
            .Add(stepper => stepper.OnFinish, () => finished++).Add(stepper => stepper.Linear, false)
            .Add(stepper => stepper.CanChange, change =>
            {
                asked.Add(change);
                return Task.FromResult(false);
            }));

        await (route == "step" ? cut.FindAll("[data-part=step-button]")[0]
            : cut.Find($"[data-part=navigation] > [data-part={route}]")).ClickAsync(new());

        Assert.Equal([new StepChange(fromIndex, toIndex, fromKey, toKey)], asked);
        Assert.Equal((active, 0), (cut.Tb().Stepper("Sign-up").Current, finished));
        Assert.Empty(changes);
        Assert.Empty(cut.FindAll(".tb-stepper__step--completed"));
    }

    [Fact]
    public async Task CanChange_ShouldIgnoreAStepClick_WhenItIsStillAskedAboutNext()
    {
        var answer = new TaskCompletionSource<bool>();
        var asked = 0;
        var changes = new List<string?>();
        var cut = RenderWizard("Profile", changes, parameters => parameters.Add(stepper => stepper.Linear, false)
            .Add(stepper => stepper.CanChange, _ =>
            {
                asked++;
                return answer.Task;
            }));

        _ = cut.Find("[data-part=next]").ClickAsync(new());
        _ = cut.FindAll("[data-part=step-button]")[0].ClickAsync(new());
        await cut.InvokeAsync(() => answer.SetResult(true));

        Assert.Equal(1, asked);
        Assert.Equal(["Plan"], changes);
    }

    [Fact]
    public void CanChange_ShouldNotBeAsked_WhenTheAppSetsActiveKey()
    {
        var asked = 0;
        var cut = RenderWizard("Account", [], parameters => parameters.Add(stepper => stepper.CanChange, _ =>
        {
            asked++;
            return Task.FromResult(false);
        }));

        cut.Render(parameters => parameters.Add(stepper => stepper.ActiveKey, "Plan"));

        Assert.Equal(("Plan", 0), (cut.Tb().Stepper("Sign-up").Current, asked));
    }

    [Fact]
    public async Task Finish_ShouldKeepTheStepsAndButtons_WhenThereIsNoCompletedContent()
    {
        var finished = 0;
        var cut = RenderWizard("Plan", [], parameters => parameters.Add(stepper => stepper.OnFinish, () => finished++));

        await cut.Tb().Stepper("Sign-up").FinishAsync();

        Assert.Equal(1, finished);
        Assert.Equal(["back", "finish"], Buttons(cut));
        Assert.Empty(cut.FindAll("[data-part=completed]"));
    }

    [Fact]
    public async Task GoToAsync_ShouldThrow_WhenCanChangeRefusesTheStep()
    {
        var cut = RenderWizard("Profile", [], parameters => parameters.Add(stepper => stepper.Linear, false)
            .Add(stepper => stepper.CanChange, _ => Task.FromResult(false)));

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Stepper("Sign-up").GoToAsync("Account"));

        Assert.Contains("CanChange refused it", refused.Message);
    }

    [Fact]
    public async Task Navigation_ShouldThrow_WhenTheButtonIsNotShown()
    {
        var cut = RenderWizard("Account", []);
        var plain = RenderStepper("Gear");

        Assert.Contains("Back", (await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Stepper("Sign-up").BackAsync())).Message);
        Assert.Contains("Finish", (await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Stepper("Sign-up").FinishAsync())).Message);
        Assert.Contains("Next", (await Assert.ThrowsAsync<InvalidOperationException>(
            () => plain.Tb().Stepper().NextAsync())).Message);
    }

    [Fact]
    public void Labels_ShouldWordTheNavigation_WhenGiven()
    {
        var cut = RenderWizard("Profile", [], parameters => parameters.Add(stepper => stepper.Labels,
            new() { Back = "Previous", Next = "Continue", Finish = "Done" }));

        Assert.Equal(["Previous", "Continue"],
            cut.FindAll("[data-part=navigation] > button").Select(button => button.TextContent.Trim()));
    }

    [Fact]
    public void Render_ShouldThrow_WhenAStepIsOutsideAStepperOrHasNoTitle()
    {
        Assert.Contains(nameof(TbStepper), Assert.Throws<InvalidOperationException>(() =>
            Render<TbStep>(parameters => parameters.Add(step => step.Title, "Trip"))).Message);
        Assert.Contains(nameof(TbStep.Title), Assert.Throws<InvalidOperationException>(() =>
            Render<TbStepper>(parameters => parameters.AddChildContent<TbStep>())).Message);
    }
}
