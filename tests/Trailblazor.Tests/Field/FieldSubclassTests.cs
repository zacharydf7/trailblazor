using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Field;

// An app's own field, built on TbFieldBase's protected members, behaves like the library's fields.
public class FieldSubclassTests : BunitContext
{
    private readonly TelemetryRecorder _telemetry;

    public FieldSubclassTests()
    {
        this.AddTrailblazor();
        _telemetry = this.CollectTelemetry();
    }

    [Fact]
    public void Layout_ShouldTieTheLabelHelperTextAndMessageToTheInput_WhenTheFieldShowsAnError()
    {
        var cut = Render<TypedField>(field => field.Add(each => each.Label, "Trail")
            .Add(each => each.HelperText, "As it appears on the map.").Add(each => each.Error, "That name is taken."));

        var input = cut.Find("input");
        Assert.Equal(input.Id, cut.Find("label").GetAttribute("for"));
        Assert.Equal($"{cut.Find("[data-part=helper]").Id} {cut.Find("[data-part=error]").Id}",
            input.GetAttribute("aria-describedby"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("That name is taken.", cut.Find("[data-part=message]").TextContent.Trim());
    }

    [Fact]
    public async Task Field_ShouldShowTheModelsMessageAndMarkTheInput_WhenItsFormIsSubmittedEmpty()
    {
        var cut = RenderForm(new Trail());
        var input = cut.Find("input");
        Assert.Equal(("true", null), (input.GetAttribute("aria-required"), input.GetAttribute("aria-invalid")));

        await cut.Find("form").SubmitAsync();

        input = cut.Find("input");
        Assert.Equal("Name the trail.", cut.Find(".tb-field [data-part=message]").TextContent.Trim());
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal(cut.Find("[data-part=error]").Id, input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public async Task TbValidationSummary_ShouldLinkTheMessageToTheInput_WhenTheFieldFails()
    {
        var cut = RenderForm(new Trail());

        await cut.Find("form").SubmitAsync();

        Assert.Equal(["Name the trail."], cut.Tb().ValidationSummary().Messages);
        Assert.Equal($"http://localhost/#{cut.Find("input").Id}", cut.Find("[data-part=link]").GetAttribute("href"));
    }

    [Fact]
    public async Task TbForm_ShouldCountTheFieldAsChangedAndPutItBack_WhenTheUserEditsAndTheFormResets()
    {
        var trail = new Trail { Name = "Pine Hollow" };
        var dirty = false;
        var cut = RenderForm(trail, changed => dirty = changed);

        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "Cedar Ridge" });
        Assert.Equal(("Cedar Ridge", true), (trail.Name, dirty));

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());

        Assert.Equal(("Pine Hollow", false), (trail.Name, dirty));
        Assert.Equal("Pine Hollow", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public async Task SetValueAsync_ShouldCountTheTypingAsOneChange_WhenCommitEditEndsIt()
    {
        var cut = Render<TypedField>(field => field.Add(each => each.Label, "Trail")
            .Add(each => each.TelemetryName, "trail-name"));
        var input = cut.Find("input");

        foreach (var typed in new[] { "P", "Pi", "Pine" })
        {
            await input.InputAsync(new ChangeEventArgs { Value = typed });
        }

        Assert.Equal("Pine", cut.Instance.Value);
        Assert.Empty(_telemetry.Used("trail-name"));
        await input.ChangeAsync(new ChangeEventArgs { Value = "Pine" });
        var use = Assert.Single(_telemetry.Used("trail-name"));
        Assert.Equal(("change", nameof(TypedField)), (use.Action, use.Component));
    }

    [Fact]
    public async Task CommitEdit_ShouldCountNothing_WhenTheEditEndsWhereItBegan()
    {
        var cut = Render<TypedField>(field => field.Add(each => each.Label, "Trail")
            .Add(each => each.Value, "Pine").Add(each => each.TelemetryName, "trail-name"));
        var input = cut.Find("input");

        await input.InputAsync(new ChangeEventArgs { Value = "Pines" });
        await input.InputAsync(new ChangeEventArgs { Value = "Pine" });
        await input.ChangeAsync(new ChangeEventArgs { Value = "Pine" });

        Assert.Empty(_telemetry.Used("trail-name"));
    }

    [Fact]
    public void ControlAttributes_ShouldBringTheInputAttributesAndTheAutofocusMark_WhenTheFieldIsGivenThem()
    {
        var cut = Render<TypedField>(field => field.Add(each => each.Label, "Trail").Add(each => each.AutoFocus, true)
            .Add(each => each.InputAttributes, new Dictionary<string, object> { ["autocomplete"] = "off" }));

        var input = cut.Find("input");
        Assert.Equal("off", input.GetAttribute("autocomplete"));
        Assert.True(input.HasAttribute("data-tb-autofocus"));
    }

    [Fact]
    public async Task Dispose_ShouldTakeTheFieldOutOfItsForm_WhenTheFieldsOwnDisposeAsyncCallsIt()
    {
        var cut = Render<TbForm>(form => form.Add(each => each.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<AsyncDisposedField>(0);
            builder.AddComponentParameter(1, nameof(AsyncDisposedField.Label), "Trail");
            builder.AddComponentParameter(2, nameof(AsyncDisposedField.Required), true);
            builder.CloseComponent();
        })));
        Assert.False(await cut.InvokeAsync(() => cut.Instance.ValidateAsync()));

        cut.Render(form => form.Add(each => each.ChildContent, (RenderFragment)(_ => { })));

        Assert.True(await cut.InvokeAsync(() => cut.Instance.ValidateAsync()));
    }

    private IRenderedComponent<TbForm> RenderForm(Trail trail, Action<bool>? dirtyChanged = null) =>
        Render<TbForm>(form => form.Add(each => each.Model, trail).Add(each => each.DataAnnotations, true)
            .Add(each => each.IsDirtyChanged, dirty => dirtyChanged?.Invoke(dirty))
            .Add(each => each.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbValidationSummary>(0);
                builder.CloseComponent();
                builder.OpenComponent<TypedField>(1);
                builder.AddComponentParameter(2, nameof(TypedField.Label), "Trail");
                builder.AddComponentParameter(3, nameof(TypedField.Value), trail.Name);
                builder.AddComponentParameter(4, nameof(TypedField.ValueChanged),
                    EventCallback.Factory.Create<string?>(this, name => trail.Name = name));
                builder.AddComponentParameter(5, nameof(TypedField.ValueExpression),
                    (Expression<Func<string?>>)(() => trail.Name));
                builder.CloseComponent();
            })));

    private sealed class Trail
    {
        [Required(ErrorMessage = "Name the trail.")]
        public string? Name { get; set; }
    }

    // Blazor calls only DisposeAsync on a component that has both, as a field cleaning up a script control would.
    private sealed class AsyncDisposedField : TypedField, IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }

    // A text input that updates the value as the user types and ends the edit when the input changes.
    private class TypedField : TbFieldBase<string?>
    {
        private ElementReference _input;

        public override ValueTask FocusAsync(bool preventScroll = false) => _input.FocusAsync(preventScroll);

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Layout(input =>
        {
            input.OpenElement(0, "input");
            input.AddMultipleAttributes(1, ControlAttributes);
            input.AddAttribute(2, "id", InputId);
            input.AddAttribute(3, "value", Value);
            input.AddAttribute(4, "aria-required", IsRequired ? "true" : null);
            input.AddAttribute(5, "aria-invalid", ShowsInvalid ? "true" : null);
            input.AddAttribute(6, "aria-describedby", InputDescribedBy);
            input.AddAttribute(7, "oninput", EventCallback.Factory.Create<ChangeEventArgs>(this,
                args => SetValueAsync(args.Value as string, ValueEdit.Ongoing)));
            input.AddAttribute(8, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, CommitEdit));
            input.AddElementReferenceCapture(9, element => _input = element);
            input.CloseElement();
        }));
    }
}
