using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// What a field shows once the app answers the user's edit with another value, refuses it, or gives a value of its own.
public class FieldNewValueTests : BunitContext
{
    private bool _valid = true;
    private bool _dirty;

    public FieldNewValueTests() => this.AddTrailblazor();

    public static TheoryData<string, string, bool> Messages => new(
        from rule in new[] { ("Validation", "bad"), ("Required", ""), ("ValidationAsync", "bad"), ("MaxLength", "long") }
        from inForm in new[] { false, true }
        select (rule.Item1, rule.Item2, inForm));

    // Whether the app takes the change, and whether the field has the ValueExpression that @bind gives it.
    public static TheoryData<bool, bool> Answers => new() { { true, true }, { true, false }, { false, true }, { false, false } };

    [Theory, MemberData(nameof(Messages))]
    public void Value_ShouldDropTheFieldsMessage_WhenTheAppGivesAnotherValue(string rule, string bad, bool inForm)
    {
        var cut = RenderName(rule, inForm);
        cut.Find("input").Change(bad);
        cut.WaitForElement("[data-part=error]");

        cut.InvokeAsync(() => cut.Instance.Give("ok"));

        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.True(_valid);
    }

    [Theory, MemberData(nameof(Messages))]
    public void Change_ShouldShowNoMessage_WhenTheAppCorrectsTheValue(string rule, string bad, bool inForm)
    {
        var cut = RenderName(rule, inForm, (_, _) => "yes");

        cut.Find("input").Change(bad);

        Assert.Equal("yes", cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.True(_valid);
    }

    [Theory, MemberData(nameof(Messages))]
    public void Change_ShouldShowNoMessage_WhenTheAppRefusesTheValue(string rule, string bad, bool inForm)
    {
        var cut = RenderName(rule, inForm, (kept, _) => kept);

        cut.Find("input").Change(bad);

        Assert.Equal("ok", cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.True(_valid);
    }

    [Theory, MemberData(nameof(Messages))]
    public void Change_ShouldShowTheMessage_WhenTheAppAnswersWithABadValue(string rule, string bad, bool inForm)
    {
        var cut = RenderName(rule, inForm, (_, _) => bad);

        cut.Find("input").Change("yes");

        cut.WaitForElement("[data-part=error]");
    }

    [Fact]
    public void Value_ShouldLeaveTheFormInvalidWithNoMessage_WhenTheAppGivesABadValue()
    {
        var cut = RenderName("Validation", inForm: true);

        cut.InvokeAsync(() => cut.Instance.Give("bad"));

        Assert.False(_valid);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public async Task Reset_ShouldGoBackToTheFirstValue_WhenTheAppCorrectedTheUsersEdit()
    {
        var cut = RenderName("Validation", inForm: true, (_, next) => next?.Trim());
        cut.Find("input").Change(" yes ");
        Assert.True(_dirty);

        await cut.InvokeAsync(() => cut.FindComponent<TbForm>().Instance.ResetAsync());

        Assert.Equal("ok", cut.Find("input").GetAttribute("value"));
        Assert.False(_dirty);
    }

    [Fact]
    public void Reset_ShouldLeaveTheFormCleanWithNoMessage_WhenTheAppEmptiesTheValueAsItResets()
    {
        var cut = RenderName("Required", inForm: true, onReset: page => page.Kept = "");
        cut.Find("input").Change("yes");

        cut.Find("form").Reset();

        Assert.Equal("", cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-part=error]"));
        Assert.False(_dirty);
    }

    [Fact]
    public void Change_ShouldLeaveTheFormClean_WhenTheAppRefusesTheValue()
    {
        var cut = RenderName("Validation", inForm: true, (kept, _) => kept);

        cut.Find("input").Change("yes");

        Assert.False(_dirty);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Change_ShouldKeepTheEdit_WhenTheAppIsStillDeciding(bool bound)
    {
        var answer = new TaskCompletionSource();
        var cut = Render<SlowPage>(parameters => parameters.Add(page => page.Answer, answer.Task)
            .Add(page => page.Bound, bound));

        var change = cut.Find("input").ChangeAsync(new() { Value = "yes" });
        cut.Render();
        Assert.Equal("yes", cut.Find("input").GetAttribute("value"));
        answer.SetResult();
        await change;

        Assert.Equal("ok", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public async Task Submit_ShouldKeepTheEdit_WhenTheAppIsStillDecidingAboutIt()
    {
        var answer = new TaskCompletionSource();
        var cut = Render<SlowFormPage>(parameters => parameters.Add(page => page.Answer, answer.Task));
        var change = cut.Find("input").ChangeAsync(new() { Value = "yes" });

        await cut.Find("form").SubmitAsync();
        cut.Render();
        Assert.Equal("yes", cut.FindComponent<TbTextField<string>>().Instance.Value);
        answer.SetResult();
        await change;

        Assert.Equal("ok", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public async Task Change_ShouldKeepTheEdit_WhenTheAppMakesTheSameListAgainWhileItDecides()
    {
        var answer = new TaskCompletionSource();
        var cut = Render<ValuePage<IReadOnlyList<string>>>(parameters => parameters
            .Add(page => page.Content, (page, builder) =>
            {
                builder.OpenComponent<TbCheckboxGroup<string>>(0);
                builder.AddComponentParameter(1, nameof(TbCheckboxGroup<>.Label), "Trees");
                builder.AddComponentParameter(2, nameof(TbCheckboxGroup<>.Value),
                    (IReadOnlyList<string>)new List<string> { "Pine" });
                builder.AddComponentParameter(3, nameof(TbCheckboxGroup<>.ValueChanged),
                    EventCallback.Factory.Create<IReadOnlyList<string>>(page, _ => answer.Task));
                builder.AddComponentParameter(4, nameof(TbCheckboxGroup<>.ChildContent), (RenderFragment)(items =>
                {
                    items.OpenComponent<TbCheckboxItem<string>>(0);
                    items.AddComponentParameter(1, nameof(TbCheckboxItem<>.Value), "Oak");
                    items.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        var change = cut.Find("input").ChangeAsync(new() { Value = true });
        cut.Render();
        Assert.True(cut.Find("input").HasAttribute("checked"));
        answer.SetResult();
        await change;

        Assert.False(cut.Find("input").HasAttribute("checked"));
    }

    [Fact]
    public void Change_ShouldKeepTheEdit_WhenTheHandlerIsNotAComponents()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "Name")
            .Add(field => field.Value, "ok").Add(field => field.ValueChanged, (string _) => { }));

        cut.Find("input").Change("yes");

        Assert.Equal("yes", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Change_ShouldKeepTheEdit_WhenTheAppGivesNoValue()
    {
        var cut = Render<ValuePage<string>>(parameters => parameters.Add(page => page.Content, (page, builder) =>
        {
            builder.OpenComponent<TbTextField<string>>(0);
            builder.AddComponentParameter(1, nameof(TbTextField<string>.Label), "Name");
            builder.AddComponentParameter(2, nameof(TbTextField<string>.ValueChanged), page.Changed);
            builder.CloseComponent();
        }));

        cut.Find("input").Change("yes");

        Assert.Equal("yes", cut.Find("input").GetAttribute("value"));
    }

    [Theory, MemberData(nameof(Answers))]
    public void Change_ShouldShowWhatTheAppKept_WhenTheFieldIsInAGridsRow(bool accepts, bool bound)
    {
        var trail = new Trail();
        var cut = Render<ValuePage<bool>>(parameters => parameters
            .Add(page => page.OnChange, (_, next) => trail.Open = accepts ? next : trail.Open)
            .Add(page => page.Content, (page, builder) =>
            {
                builder.OpenComponent<TbDataGrid<Trail>>(0);
                builder.AddComponentParameter(1, nameof(TbDataGrid<>.Items), new[] { trail });
                builder.AddComponentParameter(2, nameof(TbDataGrid<>.ChildContent), (RenderFragment)(columns =>
                {
                    columns.OpenComponent<TbTemplateColumn<Trail>>(0);
                    columns.AddComponentParameter(1, nameof(TbTemplateColumn<>.Title), "Open");
                    columns.AddComponentParameter(2, nameof(TbTemplateColumn<>.CellTemplate),
                        (RenderFragment<Trail>)(row => cell => AddSwitch(cell, row.Open, page.Changed, bound)));
                    columns.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        cut.Find("[role=switch]").Change(true);

        Assert.Equal(accepts, cut.FindComponent<TbSwitch>().Instance.Value);
    }

    [Theory, MemberData(nameof(Answers))]
    public void Change_ShouldShowWhatTheAppKept_WhenTheFieldIsInATreesRow(bool accepts, bool bound)
    {
        var trail = new Trail();
        var cut = Render<ValuePage<bool>>(parameters => parameters
            .Add(page => page.OnChange, (_, next) => trail.Open = accepts ? next : trail.Open)
            .Add(page => page.Content, (page, builder) =>
            {
                builder.OpenComponent<TbTreeView<Trail, string>>(0);
                builder.AddComponentParameter(1, nameof(TbTreeView<,>.Items), new[] { trail });
                builder.AddComponentParameter(2, nameof(TbTreeView<,>.KeySelector), (Func<Trail, string>)(_ => "ridge"));
                builder.AddComponentParameter(3, nameof(TbTreeView<,>.ItemEndTemplate),
                    (RenderFragment<TreeItemContext<Trail, string>>)(row => cell =>
                        AddSwitch(cell, row.Item.Open, page.Changed, bound)));
                builder.CloseComponent();
            }));

        cut.Find("[role=switch]").Change(true);

        Assert.Equal(accepts, cut.FindComponent<TbSwitch>().Instance.Value);
    }

    [Theory, MemberData(nameof(Answers))]
    public void Change_ShouldShowWhatTheAppKept_WhenTheFieldIsInAConfirmsMessage(bool accepts, bool bound)
    {
        var host = Render<DialogHost>();
        var page = RenderAnswering(accepts);
        _ = Services.GetRequiredService<IDialogService>().ConfirmAsync("Delete trail?",
            message => AddSwitch(message, page.Kept, page.Changed, bound));

        host.WaitForElement("[role=switch]").Change(true);

        Assert.Equal(accepts, host.FindComponent<TbSwitch>().Instance.Value);
    }

    [Theory, MemberData(nameof(Answers))]
    public void Change_ShouldShowWhatTheAppKept_WhenTheFieldIsInAToast(bool accepts, bool bound)
    {
        var host = Render<ToastHost>();
        var page = RenderAnswering(accepts);
        Services.GetRequiredService<IToastService>().Show("Trail saved", options: new()
        {
            Content = content => AddSwitch(content, page.Kept, page.Changed, bound),
        });

        host.WaitForElement("[role=switch]").Change(true);

        Assert.Equal(accepts, host.FindComponent<TbSwitch>().Instance.Value);
    }

    private ValuePage<bool> RenderAnswering(bool accepts) => Render<ValuePage<bool>>(parameters => parameters
        .Add(page => page.OnChange, (kept, next) => accepts ? next : kept)).Instance;

    private static void AddSwitch(RenderTreeBuilder builder, bool value, EventCallback<bool> changed, bool bound)
    {
        builder.OpenComponent<TbSwitch>(0);
        builder.AddComponentParameter(1, nameof(TbSwitch.AriaLabel), "Open");
        builder.AddComponentParameter(2, nameof(TbSwitch.Value), value);
        builder.AddComponentParameter(3, nameof(TbSwitch.ValueChanged), changed);
        if (bound)
        {
            builder.AddComponentParameter(4, nameof(TbSwitch.ValueExpression), (Expression<Func<bool>>)(() => value));
        }

        builder.CloseComponent();
    }

    private IRenderedComponent<ValuePage<string>> RenderName(string rule, bool inForm,
        Func<string?, string?, string?>? onChange = null, Action<ValuePage<string>>? onReset = null) =>
        Render<ValuePage<string>>(parameters => parameters.Add(page => page.Initial, "ok")
            .Add(page => page.OnChange, onChange ?? ((_, next) => next))
            .Add(page => page.Content, (page, builder) =>
            {
                if (!inForm)
                {
                    AddName(builder, page, rule);
                    return;
                }

                builder.OpenComponent<TbForm>(0);
                builder.AddComponentParameter(1, nameof(TbForm.IsValidChanged),
                    EventCallback.Factory.Create<bool>(page, valid => _valid = valid));
                builder.AddComponentParameter(2, nameof(TbForm.IsDirtyChanged),
                    EventCallback.Factory.Create<bool>(page, dirty => _dirty = dirty));
                builder.AddComponentParameter(3, nameof(TbForm.OnReset),
                    EventCallback.Factory.Create(page, () => onReset?.Invoke(page)));
                builder.AddComponentParameter(4, nameof(TbForm.ChildContent),
                    (RenderFragment)(form => AddName(form, page, rule)));
                builder.CloseComponent();
            }));

    private static void AddName(RenderTreeBuilder builder, ValuePage<string> page, string rule)
    {
        builder.OpenComponent<TbTextField<string>>(0);
        builder.AddComponentParameter(1, nameof(TbTextField<>.Label), "Name");
        builder.AddComponentParameter(2, nameof(TbTextField<>.Value), page.Kept);
        builder.AddComponentParameter(3, nameof(TbTextField<>.ValueChanged), page.Changed);
        builder.AddComponentParameter(4, rule, rule switch
        {
            "Validation" => (Func<string?, IEnumerable<string>>)Problems,
            "ValidationAsync" => (Func<string?, CancellationToken, Task<IEnumerable<string>>>)((value, _) =>
                Task.FromResult(Problems(value))),
            "MaxLength" => 3,
            _ => (object)true,
        });
        builder.CloseComponent();
    }

    private static IEnumerable<string> Problems(string? value) => value == "bad" ? ["Try another."] : [];

    private sealed class Trail
    {
        public bool Open { get; set; }
    }

    // Refuses every change, once Answer completes.
    private sealed class SlowPage : ComponentBase
    {
        [Parameter]
        public Task Answer { get; set; } = Task.CompletedTask;

        [Parameter]
        public bool Bound { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbTextField<string>>(0);
            builder.AddComponentParameter(1, nameof(TbTextField<>.Label), "Name");
            builder.AddComponentParameter(2, nameof(TbTextField<>.Value), "ok");
            builder.AddComponentParameter(3, nameof(TbTextField<>.ValueChanged),
                EventCallback.Factory.Create<string>(this, WaitAsync));
            if (Bound)
            {
                builder.AddComponentParameter(4, nameof(TbTextField<>.ValueExpression),
                    (Expression<Func<string>>)(() => "ok"));
            }

            builder.CloseComponent();
        }

        private Task WaitAsync(string value) => Answer;
    }

    // A form whose field, bound as @bind binds it, waits for Answer in ValueChanged and then keeps its value.
    private sealed class SlowFormPage : ComponentBase
    {
        private readonly string _name = "ok";

        [Parameter]
        public Task Answer { get; set; } = Task.CompletedTask;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbForm>(0);
            builder.AddComponentParameter(1, nameof(TbForm.ChildContent), (RenderFragment)(form =>
            {
                form.OpenComponent<TbTextField<string>>(0);
                form.AddComponentParameter(1, nameof(TbTextField<>.Label), "Name");
                form.AddComponentParameter(2, nameof(TbTextField<>.Value), _name);
                form.AddComponentParameter(3, nameof(TbTextField<>.ValueChanged),
                    EventCallback.Factory.Create<string>(this, WaitAsync));
                form.AddComponentParameter(4, nameof(TbTextField<>.ValueExpression),
                    (Expression<Func<string>>)(() => _name));
                form.CloseComponent();
            }));
            builder.CloseComponent();
        }

        private Task WaitAsync(string value) => Answer;
    }
}
