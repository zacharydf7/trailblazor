using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbInPlaceEditorTests : BunitContext
{
    private readonly BunitJSModuleInterop _handle;
    private readonly List<string?> _saved = [];

    public TbInPlaceEditorTests()
    {
        this.AddTrailblazor();
        _handle = JSInterop.SetupModule("./_content/Trailblazor/in-place-editor.js")
            .SetupModule("attachInPlaceEditor", _ => true);
        _handle.SetupVoid("focusEditor").SetVoidResult();
        _handle.SetupVoid("focusDisplay").SetVoidResult();
        _handle.SetupVoid("focusDisplayIfLost").SetVoidResult();
        _handle.Setup<bool>("movedOn").SetResult(false);
        _handle.SetupVoid("dispose").SetVoidResult();
    }

    // A plain input that edits the draft, as an app's field would.
    private RenderFragment<InPlaceEditorContext<string>> Input => context => builder =>
    {
        builder.OpenElement(0, "input");
        builder.AddAttribute(1, "aria-label", "Trail name");
        builder.AddAttribute(2, "value", context.Draft);
        builder.AddAttribute(3, "onchange",
            EventCallback.Factory.CreateBinder<string?>(this, value => context.Draft = value, context.Draft));
        builder.CloseElement();
    };

    private IRenderedComponent<TbInPlaceEditor<string>> RenderEditor(string? value = "Pine Hollow",
        Action<ComponentParameterCollectionBuilder<TbInPlaceEditor<string>>>? configure = null) =>
        Render<TbInPlaceEditor<string>>(parameters =>
        {
            parameters.Add(editor => editor.Label, "Trail name").Add(editor => editor.Value, value)
                .Add(editor => editor.ValueChanged, saved => _saved.Add(saved)).Add(editor => editor.Editor, Input)
                .Add(editor => editor.Placeholder, "Add a name");
            configure?.Invoke(parameters);
        });

    // A required text field that edits the draft, so an empty draft is one the field rejects.
    private RenderFragment<InPlaceEditorContext<string>> RequiredField => context => builder =>
    {
        builder.OpenComponent<TbTextField<string>>(0);
        builder.AddComponentParameter(1, nameof(TbTextField<string>.AriaLabel), "Trail name");
        builder.AddComponentParameter(2, nameof(TbTextField<string>.Required), true);
        builder.AddComponentParameter(3, nameof(TbTextField<string>.Value), context.Draft);
        builder.AddComponentParameter(4, nameof(TbTextField<string>.ValueChanged),
            EventCallback.Factory.Create<string?>(this, value => context.Draft = value));
        builder.CloseComponent();
    };

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    private InPlaceEditorEvents Events => ((DotNetObjectReference<InPlaceEditorEvents>)JSInterop
        .Invocations["attachInPlaceEditor"].Single().Arguments[1]!).Value;

    // Saves as the save button does, or as Enter does through the script.
    private Task SaveAsync(IRenderedComponent<TbInPlaceEditor<string>> cut, bool byEnter) =>
        byEnter ? cut.InvokeAsync(Events.OnSave) : cut.Tb().InPlaceEditor("Trail name").SaveAsync();

    // The accessible name built from the elements aria-labelledby points at, in order.
    private static string Name(IRenderedComponent<TbInPlaceEditor<string>> cut, AngleSharp.Dom.IElement element) =>
        string.Join(" ", element.GetAttribute("aria-labelledby")!.Split(' ')
            .Select(id => cut.Find($"#{id}").TextContent.Trim()));

    [Fact]
    public void Render_ShouldShowTheValueInAButtonNamedForEditingIt_WhenCalled()
    {
        var cut = RenderEditor();
        var empty = RenderEditor(value: null);

        var display = cut.Find("[data-part=display]");
        Assert.Equal(("button", "Edit Trail name Pine Hollow"), (display.LocalName, Name(cut, display)));
        Assert.Equal("Add a name", empty.Find("[data-part=value]").TextContent.Trim());
        Assert.Contains("tb-in-place-editor__value--empty", empty.Find("[data-part=value]").ClassList);
    }

    [Fact]
    public void Display_ShouldShowTheValueItsWayAndNameTheButtonByIt_WhenGiven()
    {
        RenderFragment<string?> display = value => builder => builder.AddContent(0, $"{value} (loop)");
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.Display, display));
        var empty = RenderEditor(value: null, parameters => parameters.Add(editor => editor.Display, display));

        Assert.Equal("Edit Trail name Pine Hollow (loop)", Name(cut, cut.Find("[data-part=display]")));
        Assert.Equal("Add a name", empty.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public async Task Classes_ShouldHideTheLabelFromSightAndKeepItAsTheName_WhenTheLabelIsVisuallyHidden()
    {
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.Classes,
            new FieldClasses { Label = "tb-visually-hidden" }));
        var editor = cut.Tb().InPlaceEditor("Trail name");

        Assert.Contains("tb-visually-hidden", cut.Find("[data-part=label]").ClassList);
        Assert.Equal("Edit Trail name Pine Hollow", Name(cut, cut.Find("[data-part=display]")));
        Assert.Equal("Pine Hollow", editor.Text);
        await editor.EditAsync();
        Assert.Equal("Trail name", Name(cut, cut.Find("[data-part=editor]")));
    }

    [Fact]
    public async Task Classes_ShouldAddTheErrorClass_WhenOnSaveFails()
    {
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.OnSave,
            _ => Task.FromResult(false)).Add(editor => editor.Classes, new FieldClasses { Error = "my-error" }));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();

        await editor.SaveAsync();

        Assert.Contains("my-error", cut.Find("[data-part=error]").ClassList);
    }

    [Fact]
    public void InPlaceEditor_ShouldBeFoundByItsLabelAsOneLine_WhenTheLabelHoldsLineBreaks()
    {
        var cut = Render<TbInPlaceEditor<string>>(parameters => parameters.Add(editor => editor.Value, "Pine Hollow")
            .Add(editor => editor.Label, "\n    Trail\n    name\n").Add(editor => editor.Editor, Input));

        Assert.Equal("Pine Hollow", cut.Tb().InPlaceEditor("Trail name").Text);
    }

    [Fact]
    public async Task EditAsync_ShouldShowTheEditorWithTheDraft_WhenPressed()
    {
        var cut = RenderEditor();

        await cut.Tb().InPlaceEditor("Trail name").EditAsync();

        var editor = cut.Find("[data-part=editor]");
        Assert.True(cut.Tb().InPlaceEditor("Trail name").IsEditing);
        Assert.Equal(("group", "Trail name"), (editor.GetAttribute("role"),
            cut.Find($"#{editor.GetAttribute("aria-labelledby")}").TextContent));
        Assert.Equal("Pine Hollow", cut.Find("input").GetAttribute("value"));
        Assert.Equal(("Save", "Cancel"), (cut.Find("[data-part=save]").GetAttribute("aria-label"),
            cut.Find("[data-part=cancel]").GetAttribute("aria-label")));
        Assert.Single(_handle.Invocations["focusEditor"]);
    }

    [Fact]
    public async Task SaveAsync_ShouldSetTheValueToTheDraft_WhenPressed()
    {
        var cut = RenderEditor();
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();

        await cut.Find("input").ChangeAsync(new() { Value = "Ridge loop" });
        await editor.SaveAsync();

        Assert.Equal(["Ridge loop"], _saved);
        Assert.Equal(("Ridge loop", false), (editor.Text, editor.IsEditing));
    }

    [Fact]
    public async Task CancelAsync_ShouldKeepTheValue_WhenPressed()
    {
        var cut = RenderEditor();
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();

        await cut.Find("input").ChangeAsync(new() { Value = "Ridge loop" });
        await editor.CancelAsync();

        Assert.Empty(_saved);
        Assert.Equal(("Pine Hollow", false), (editor.Text, editor.IsEditing));
    }

    [Fact]
    public async Task Keys_ShouldSaveOrCancel_WhenTheScriptHearsEnterOrEscape()
    {
        var cut = RenderEditor();
        var editor = cut.Tb().InPlaceEditor("Trail name");
        var events = (DotNetObjectReference<InPlaceEditorEvents>)JSInterop.Invocations["attachInPlaceEditor"]
            .Single().Arguments[1]!;

        await editor.EditAsync();
        await cut.Find("input").ChangeAsync(new() { Value = "Ridge loop" });
        await cut.InvokeAsync(events.Value.OnCancel);
        await editor.EditAsync();
        await cut.Find("input").ChangeAsync(new() { Value = "Eagle Ridge" });
        await cut.InvokeAsync(events.Value.OnSave);

        Assert.Equal(["Eagle Ridge"], _saved);
    }

    [Fact]
    public async Task Render_ShouldNotEdit_WhenDisabled()
    {
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.Disabled, true));

        Assert.True(cut.Find("[data-part=display]").HasAttribute("disabled"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().InPlaceEditor("Trail name").EditAsync());
    }

    [Fact]
    public async Task Editing_ShouldOpenAndCloseTheEditor_WhenTheAppChangesIt()
    {
        var cut = Render<RenamePage>();
        var editor = cut.Tb().InPlaceEditor("Trail name");

        await cut.InvokeAsync(() => cut.Instance.SetEditing(true));
        Assert.True(editor.IsEditing);
        Assert.Single(_handle.Invocations["focusEditor"]);
        await cut.Find("input").ChangeAsync(new() { Value = "Ridge loop" });
        await cut.InvokeAsync(() => cut.Instance.SetEditing(false));

        Assert.Equal(("Pine Hollow", false), (editor.Text, editor.IsEditing));
        Assert.Single(_handle.Invocations["focusDisplayIfLost"]);
        Assert.Empty(cut.Instance.Heard);
    }

    [Fact]
    public async Task Editing_ShouldFollowTheUser_WhenTheyEditSaveAndCancel()
    {
        var cut = Render<RenamePage>();
        var editor = cut.Tb().InPlaceEditor("Trail name");

        await editor.EditAsync();
        await cut.Find("input").ChangeAsync(new() { Value = "Ridge loop" });
        await editor.SaveAsync();
        await editor.EditAsync();
        await editor.CancelAsync();
        // Canceling set the app's Editing back to false, so setting it to true again is a change.
        await cut.InvokeAsync(() => cut.Instance.SetEditing(true));

        Assert.Equal(["editing True", "value Ridge loop", "editing False", "editing True", "editing False"],
            cut.Instance.Heard);
        Assert.True(editor.IsEditing);
    }

    [Fact]
    public async Task Editing_ShouldStartOpenWithFocusAndStayClosedOnceCanceled_WhenSetFromTheStart()
    {
        var cut = RenderEditor(value: null, parameters => parameters.Add(editor => editor.Editing, true));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        Assert.True(editor.IsEditing);
        Assert.Single(_handle.Invocations["focusEditor"]);

        await editor.CancelAsync();
        cut.Render(parameters => parameters.Add(each => each.Label, "Trail name"));

        Assert.Equal(("Add a name", false), (editor.Text, editor.IsEditing));
    }

    [Fact]
    public async Task Editing_ShouldBeSetBack_WhenTheEditorIsDisabled()
    {
        var cut = Render<RenamePage>(parameters => parameters.Add(page => page.Disabled, true));

        await cut.InvokeAsync(() => cut.Instance.SetEditing(true));

        Assert.False(cut.Tb().InPlaceEditor("Trail name").IsEditing);
        Assert.Equal((false, "editing False"), (cut.Instance.Editing, Assert.Single(cut.Instance.Heard)));
    }

    [Fact]
    public async Task Editing_ShouldBeSetBackUntilTheSaveFinishes_WhenTheAppClosesTheEditorDuringOnSave()
    {
        var answer = new TaskCompletionSource<bool>();
        var cut = Render<RenamePage>(parameters => parameters.Add(page => page.OnSave, _ => answer.Task));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();

        var save = editor.SaveAsync();
        await cut.InvokeAsync(() => cut.Instance.SetEditing(false));
        Assert.Equal((true, true), (editor.IsEditing, cut.Instance.Editing));
        await cut.InvokeAsync(() => answer.SetResult(true));
        await save;

        Assert.Equal((false, false), (editor.IsEditing, cut.Instance.Editing));
    }

    [Fact]
    public async Task Editing_ShouldKeepASecondEditOpen_WhenItStartsWhileTheFirstOnesValueChangedStillRuns()
    {
        var handled = new TaskCompletionSource();
        var cut = Render<RenamePage>(parameters => parameters.Add(page => page.Handled, handled.Task));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();

        var save = editor.SaveAsync();
        await editor.EditAsync();
        await cut.InvokeAsync(handled.SetResult);
        await save;

        Assert.Equal((true, true), (editor.IsEditing, cut.Instance.Editing));
        Assert.DoesNotContain("editing False", cut.Instance.Heard);
    }

    // An app's page that binds Editing as @bind-Editing does, and notes what it hears.
    private sealed class RenamePage : ComponentBase
    {
        private string? _name = "Pine Hollow";

        [Parameter]
        public bool Disabled { get; set; }

        [Parameter]
        public Func<string?, Task<bool>>? OnSave { get; set; }

        // What the page's ValueChanged waits for.
        [Parameter]
        public Task Handled { get; set; } = Task.CompletedTask;

        public bool Editing { get; private set; }

        public List<string> Heard { get; } = [];

        public void SetEditing(bool editing)
        {
            Editing = editing;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            RenderFragment<InPlaceEditorContext<string>> input = context => field =>
            {
                field.OpenElement(0, "input");
                field.AddAttribute(1, "onchange",
                    EventCallback.Factory.CreateBinder<string?>(this, value => context.Draft = value, context.Draft));
                field.CloseElement();
            };
            builder.OpenComponent<TbInPlaceEditor<string>>(0);
            builder.AddComponentParameter(1, nameof(TbInPlaceEditor<string>.Label), "Trail name");
            builder.AddComponentParameter(2, nameof(TbInPlaceEditor<string>.Value), _name);
            builder.AddComponentParameter(3, nameof(TbInPlaceEditor<string>.ValueChanged),
                EventCallback.Factory.Create<string?>(this, value =>
                {
                    _name = value;
                    Heard.Add($"value {value}");
                    return Handled;
                }));
            builder.AddComponentParameter(4, nameof(TbInPlaceEditor<string>.Editing), Editing);
            builder.AddComponentParameter(5, nameof(TbInPlaceEditor<string>.EditingChanged),
                EventCallback.Factory.Create<bool>(this, editing =>
                {
                    Editing = editing;
                    Heard.Add($"editing {editing}");
                }));
            builder.AddComponentParameter(6, nameof(TbInPlaceEditor<string>.Disabled), Disabled);
            builder.AddComponentParameter(7, nameof(TbInPlaceEditor<string>.OnSave), OnSave);
            builder.AddComponentParameter(8, nameof(TbInPlaceEditor<string>.Editor), input);
            builder.CloseComponent();
        }
    }

    [Fact]
    public async Task TelemetryName_ShouldCountEditingSavingAndCanceling_WhenGiven()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.TelemetryName, "trail-name"));
        var editor = cut.Tb().InPlaceEditor("Trail name");

        await editor.EditAsync();
        await editor.SaveAsync();
        await editor.EditAsync();
        await editor.CancelAsync();
        // What the app opens and closes from code isn't the user's doing.
        cut.Render(parameters => parameters.Add(each => each.Editing, true));
        cut.Render(parameters => parameters.Add(each => each.Editing, false));

        Assert.Equal(["edit", "save", "edit", "cancel"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
    }

    [Fact]
    public async Task Labels_ShouldNameTheButtons_WhenGiven()
    {
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.Labels,
            new InPlaceEditorLabels { Edit = "Change", Save = "Keep", Cancel = "Undo" }));

        Assert.Equal("Change Trail name Pine Hollow", Name(cut, cut.Find("[data-part=display]")));
        await cut.Tb().InPlaceEditor("Trail name").EditAsync();
        Assert.Equal("Keep", cut.Find("[data-part=save]").GetAttribute("aria-label"));
        Assert.Equal("Undo", cut.Find("[data-part=cancel]").GetAttribute("aria-label"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveAsync_ShouldKeepTheEditorOpen_WhenARequiredFieldIsEmpty(bool byEnter)
    {
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.Editor, RequiredField));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();

        await cut.Tb().TextField("Trail name").EnterAsync("");
        await SaveAsync(cut, byEnter);

        Assert.Empty(_saved);
        Assert.True(editor.IsEditing);
        Assert.Equal("Pine Hollow", cut.Instance.Value);
        Assert.NotNull(cut.Tb().TextField("Trail name").Error);
        var editorId = cut.Find("[data-part=editor]").Id;
        cut.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, call =>
            call.Identifier == "focusFirstError" && Equals(call.Arguments.Single(), editorId)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveAsync_ShouldKeepTheEditorOpen_WhenTheNumberFieldHoldsTextItCantRead(bool byEnter)
    {
        var saved = new List<int>();
        var cut = Render<TbInPlaceEditor<int>>(parameters => parameters.Add(editor => editor.Label, "Length")
            .Add(editor => editor.Value, 4).Add(editor => editor.ValueChanged, value => saved.Add(value))
            .Add(editor => editor.Editor, context => builder =>
            {
                builder.OpenComponent<TbNumberField<int>>(0);
                builder.AddComponentParameter(1, nameof(TbNumberField<int>.AriaLabel), "Length");
                builder.AddComponentParameter(2, nameof(TbNumberField<int>.Value), context.Draft);
                builder.AddComponentParameter(3, nameof(TbNumberField<int>.ValueChanged),
                    EventCallback.Factory.Create<int>(this, value => context.Draft = value));
                builder.CloseComponent();
            }));
        var editor = cut.Tb().InPlaceEditor("Length");
        await editor.EditAsync();

        await cut.Tb().NumberField("Length").EnterAsync("five");
        await (byEnter ? cut.InvokeAsync(Events.OnSave) : editor.SaveAsync());

        Assert.Empty(saved);
        Assert.True(editor.IsEditing);
        Assert.Equal(4, cut.Instance.Value);
    }

    [Fact]
    public async Task OnSave_ShouldKeepTheDraftAndShowTheError_WhenItReturnsFalse()
    {
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.OnSave,
            _ => Task.FromResult(false)));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();

        await cut.Find("input").ChangeAsync(new() { Value = "Ridge loop" });
        await editor.SaveAsync();

        Assert.Empty(_saved);
        Assert.True(editor.IsEditing);
        Assert.Equal("Ridge loop", cut.Find("input").GetAttribute("value"));
        Assert.Equal("Couldn't save. Try again.", editor.Error);
        Assert.Equal(cut.Find("[data-part=error]").Id, cut.Find("[data-part=editor]").GetAttribute("aria-describedby"));
        Assert.Contains("Couldn't save. Try again.", Announcer.Polite);
    }

    [Fact]
    public async Task OnSave_ShouldKeepTheDraftAndShowTheError_WhenItThrows()
    {
        var cut = RenderEditor(configure: parameters => parameters
            .Add(editor => editor.OnSave, _ => throw new HttpRequestException("The trail service didn't answer."))
            .Add(editor => editor.Labels, new InPlaceEditorLabels { SaveFailed = "The name wasn't saved." }));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();

        await cut.Find("input").ChangeAsync(new() { Value = "Ridge loop" });
        await editor.SaveAsync();

        Assert.Empty(_saved);
        Assert.Equal(("The name wasn't saved.", "Ridge loop"), (editor.Error, cut.Find("input").GetAttribute("value")));
    }

    [Fact]
    public async Task OnSave_ShouldSaveOnce_WhenItPasses()
    {
        var sent = new List<string?>();
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.OnSave, draft =>
        {
            sent.Add(draft);
            return Task.FromResult(true);
        }));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();

        await cut.Find("input").ChangeAsync(new() { Value = "Ridge loop" });
        await editor.SaveAsync();

        Assert.Equal(["Ridge loop"], sent);
        Assert.Equal(["Ridge loop"], _saved);
        Assert.Equal(("Ridge loop", false), (editor.Text, editor.IsEditing));
    }

    [Fact]
    public async Task SaveAsync_ShouldIgnoreAnotherSaveOrCancel_WhenOnSaveIsStillRunning()
    {
        var answer = new TaskCompletionSource<bool>();
        var calls = 0;
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.OnSave, _ =>
        {
            calls++;
            return answer.Task;
        }));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();
        await cut.Find("input").ChangeAsync(new() { Value = "Ridge loop" });

        var first = editor.SaveAsync();
        Assert.Equal("true", cut.Find("[data-part=save]").GetAttribute("aria-busy"));
        Task[] more = [cut.InvokeAsync(Events.OnSave), cut.InvokeAsync(Events.OnCancel),
            cut.Find("[data-part=save]").ClickAsync(new() { Detail = 1 })];
        Assert.True(editor.IsEditing);
        await cut.InvokeAsync(() => answer.SetResult(true));
        await Task.WhenAll([first, .. more]);

        Assert.Equal(1, calls);
        Assert.Equal(["Ridge loop"], _saved);
        Assert.False(editor.IsEditing);
    }

    [Fact]
    public async Task OnSave_ShouldMakeTheFieldsReadOnlyUntilItAnswers_WhenRunning()
    {
        var answer = new TaskCompletionSource<bool>();
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.Editor, RequiredField)
            .Add(editor => editor.OnSave, _ => answer.Task));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();
        await cut.Tb().TextField("Trail name").EnterAsync("Ridge loop");

        var save = editor.SaveAsync();
        Assert.True(cut.Tb().TextField("Trail name").IsReadOnly);
        await cut.InvokeAsync(() => answer.SetResult(false));
        await save;

        Assert.False(cut.Tb().TextField("Trail name").IsReadOnly);
    }

    [Fact]
    public async Task SaveOnBlur_ShouldSave_WhenFocusLeavesTheEditor()
    {
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.SaveOnBlur, true));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();
        await cut.Find("input").ChangeAsync(new() { Value = "Ridge loop" });

        await cut.Find("[data-part=editor]").TriggerEventAsync("ontbfocusleave", new FieldFocusEventArgs());
        Assert.True(editor.IsEditing);
        await cut.Find("[data-part=editor]").TriggerEventAsync("ontbfocusleave",
            new FieldFocusEventArgs { CrossesEdit = true });

        Assert.Equal(["Ridge loop"], _saved);
        Assert.False(editor.IsEditing);
        Assert.Empty(_handle.Invocations["focusDisplay"]);
    }

    [Fact]
    public async Task SaveOnBlur_ShouldKeepTheEditorOpenWithoutMovingFocus_WhenARequiredFieldIsEmpty()
    {
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.SaveOnBlur, true)
            .Add(editor => editor.Editor, RequiredField));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();
        await cut.Tb().TextField("Trail name").EnterAsync("");

        await cut.Find("[data-part=editor]").TriggerEventAsync("ontbfocusleave",
            new FieldFocusEventArgs { CrossesEdit = true });

        Assert.Empty(_saved);
        Assert.True(editor.IsEditing);
        Assert.NotNull(cut.Tb().TextField("Trail name").Error);
        Assert.DoesNotContain(JSInterop.Invocations, call => call.Identifier == "focusFirstError");
    }

    [Fact]
    public async Task Render_ShouldNotHearFocusLeaving_WhenSaveOnBlurIsOff()
    {
        var cut = RenderEditor();

        await cut.Tb().InPlaceEditor("Trail name").EditAsync();

        Assert.False(cut.Find("[data-part=editor]").HasAttribute("blazor:ontbfocusleave"));
    }

    [Fact]
    public async Task TelemetryName_ShouldCountARefusedOrFailedSaveApartFromSave_WhenGiven()
    {
        var meters = Services.GetRequiredService<IMeterFactory>();
        using var used = new MetricCollector<long>(meters, "Trailblazor", "trailblazor.control.used");
        using var failed = new MetricCollector<long>(meters, "Trailblazor", "trailblazor.control.failed");
        var passes = false;
        var cut = RenderEditor(configure: parameters => parameters.Add(editor => editor.TelemetryName, "trail-name")
            .Add(editor => editor.Editor, RequiredField).Add(editor => editor.OnSave, _ => Task.FromResult(passes)));
        var editor = cut.Tb().InPlaceEditor("Trail name");
        await editor.EditAsync();

        await cut.Tb().TextField("Trail name").EnterAsync("");
        await editor.SaveAsync();
        await cut.Tb().TextField("Trail name").EnterAsync("Ridge loop");
        await editor.SaveAsync();
        passes = true;
        await editor.SaveAsync();

        Assert.Equal(["edit", "refuse", "save"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
        Assert.Equal(["save"],
            failed.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
    }
}
