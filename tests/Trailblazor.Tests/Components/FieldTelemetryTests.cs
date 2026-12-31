using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// A field counts the user's committed changes as uses with the action change, once each, and never what code does.
public class FieldTelemetryTests : BunitContext
{
    private readonly TelemetryRecorder _telemetry;

    public FieldTelemetryTests()
    {
        this.AddTrailblazor();
        JSInterop.Mode = JSRuntimeMode.Loose;
        _telemetry = this.CollectTelemetry();
    }

    [Fact]
    public async Task TextField_ShouldCountOneChangeWithoutTheValue_WhenTheUserCommitsANewValue()
    {
        var cut = RenderTextField();

        await cut.Tb().TextField("Trail").EnterAsync("Pine Hollow");

        var use = Assert.Single(_telemetry.Used("trail-name"));
        Assert.Equal(("change", "TbTextField"), (use.Action, use.Component));
        Assert.Equal(["trailblazor.action", "trailblazor.component", "trailblazor.telemetry_name"],
            use.Tags.Keys.Order());
    }

    [Fact]
    public async Task TextField_ShouldCountNothing_WhenTheUserCommitsTheValueItAlreadyHas()
    {
        var cut = RenderTextField(field => field.Add(each => each.Value, "Pine Hollow"));

        await cut.Tb().TextField("Trail").EnterAsync("Pine Hollow");

        Assert.Empty(_telemetry.Used("trail-name"));
    }

    [Fact]
    public void TextField_ShouldCountNothing_WhenTheAppSetsTheValue()
    {
        var cut = RenderTextField(field => field.Add(each => each.Value, "Pine Hollow"));

        cut.Render(field => field.Add(each => each.Value, "Cedar Ridge"));

        Assert.Empty(_telemetry.Used("trail-name"));
    }

    [Fact]
    public async Task TextField_ShouldCountTheTypingOnceOnCommitNotPerKey_WhenItUpdatesOnInput()
    {
        var cut = RenderTextField(field => field.Add(each => each.UpdateOnInput, true));
        var input = cut.Find("input");

        foreach (var typed in new[] { "P", "Pi", "Pin", "Pine" })
        {
            await input.InputAsync(new ChangeEventArgs { Value = typed });
        }

        Assert.Equal("Pine", cut.Instance.Value);
        Assert.Empty(_telemetry.Used("trail-name"));
        await input.ChangeAsync(new ChangeEventArgs { Value = "Pine" });
        Assert.Single(_telemetry.Used("trail-name", "change"));
    }

    [Fact]
    public async Task Autocomplete_ShouldCountOneChangeForEachEdit_WhenUpdateOnInput()
    {
        var cut = Render<TbAutocomplete<string?>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.Items, ["Pine Hollow"]).Add(field => field.FreeText, true)
            .Add(field => field.UpdateOnInput, true).Add(field => field.TelemetryName, "trail-name"));
        var input = cut.Find("input");

        await input.InputAsync(new ChangeEventArgs { Value = "B" });
        await input.InputAsync(new ChangeEventArgs { Value = "Bear" });
        Assert.Empty(_telemetry.Used("trail-name"));
        await input.ChangeAsync(new ChangeEventArgs { Value = "Bear" });
        Assert.Single(_telemetry.Used("trail-name", "change"));
        await input.InputAsync(new ChangeEventArgs { Value = "pine hollow" });
        await input.ChangeAsync(new ChangeEventArgs { Value = "pine hollow" });

        Assert.Equal("Pine Hollow", cut.Instance.Value);
        Assert.Equal(2, _telemetry.Used("trail-name", "change").Count);
    }

    [Fact]
    public async Task TextField_ShouldCountNothing_WhenTypingIsUndoneBeforeTheCommit()
    {
        var cut = RenderTextField(field => field.Add(each => each.UpdateOnInput, true).Add(each => each.Value, "Pine"));
        var input = cut.Find("input");

        await input.InputAsync(new ChangeEventArgs { Value = "Pines" });
        await input.InputAsync(new ChangeEventArgs { Value = "Pine" });
        await input.ChangeAsync(new ChangeEventArgs { Value = "Pine" });

        Assert.Empty(_telemetry.Used("trail-name"));
    }

    [Fact]
    public async Task TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort()
    {
        var cut = Render<TbForm>(form => form.Add(each => each.ChildContent, builder =>
        {
            builder.OpenComponent<TbTextField<string>>(0);
            builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Trail");
            builder.AddAttribute(2, nameof(TbTextField<string>.Value), "Pine");
            builder.AddAttribute(3, nameof(TbTextField<string>.UpdateOnInput), true);
            builder.AddAttribute(4, nameof(TbTextField<string>.TelemetryName), "trail-name");
            builder.CloseComponent();
        }));
        var field = cut.Tb().TextField("Trail");
        await field.EnterAsync("Cedar");
        await cut.Find("input").InputAsync(new ChangeEventArgs { Value = "Oak" });

        await cut.InvokeAsync(() => cut.Instance.ResetAsync());
        Assert.Equal("Pine", cut.Find("input").GetAttribute("value"));
        Assert.Single(_telemetry.Used("trail-name"));
        // The reset ends the typing it cut short, so typing Cedar again changes Pine, the value the reset left.
        await field.EnterAsync("Cedar");

        Assert.Equal(2, _telemetry.Used("trail-name", "change").Count);
    }

    [Fact]
    public async Task TextField_ShouldCountNothing_WhenASmartPasteFillsIt()
    {
        var cut = RenderTextField();

        var taken = await cut.InvokeAsync(() => ((IFormField)cut.Instance).PasteAsync("Pine Hollow"));

        Assert.True(taken);
        Assert.Empty(_telemetry.Used("trail-name"));
    }

    [Fact]
    public async Task TextField_ShouldCountTheChangeButNoFailure_WhenItsValidationFails()
    {
        var cut = RenderTextField(field => field.Add(each => each.Validation,
            value => value?.Length > 3 ? ["Use three letters or fewer."] : []));

        await cut.Tb().TextField("Trail").EnterAsync("Pine Hollow");

        Assert.Equal("Use three letters or fewer.", cut.Tb().TextField("Trail").Error);
        Assert.Single(_telemetry.Used("trail-name", "change"));
        Assert.Empty(_telemetry.Failed("trail-name"));
    }

    [Fact]
    public async Task CodeField_ShouldCountACompleteCodeOnce_WhenItIsTypedAndTheFieldIsLeftLater()
    {
        var cut = Render<TbCodeField>(field => field.Add(each => each.Label, "Verification code")
            .Add(each => each.TelemetryName, "sign-in-code"));
        var input = cut.Find("[data-part=input]");

        await input.InputAsync(new ChangeEventArgs { Value = "12" });
        await input.InputAsync(new ChangeEventArgs { Value = "123456" });
        Assert.Single(_telemetry.Used("sign-in-code", "change"));
        await input.ChangeAsync(new ChangeEventArgs { Value = "123456" });

        Assert.Single(_telemetry.Used("sign-in-code", "change"));
    }

    [Fact]
    public async Task Slider_ShouldCountADragOnceWhenLetGo_WhenItMovesThroughSeveralValues()
    {
        var cut = Render<TbSlider<int>>(slider => slider.Add(each => each.Label, "Distance")
            .Add(each => each.TelemetryName, "distance"));
        var thumb = cut.Find("input[type=range]");

        foreach (var value in new[] { "10", "20", "30" })
        {
            await thumb.InputAsync(new ChangeEventArgs { Value = value });
        }

        Assert.Empty(_telemetry.Used("distance"));
        await thumb.ChangeAsync(new ChangeEventArgs { Value = "30" });
        Assert.Single(_telemetry.Used("distance", "change"));
    }

    [Fact]
    public async Task ColorPicker_ShouldCountASliderDragOnceWhenLetGo_WhenTheHueMovesThroughSeveralValues()
    {
        var cut = Render<TbColorPicker>(picker => picker.Add(each => each.Label, "Color")
            .Add(each => each.Value, "#1F5FAD").Add(each => each.TelemetryName, "trail-color"));
        var hue = cut.Find("input[data-part=hue]");

        foreach (var value in new[] { "40", "80", "120" })
        {
            await hue.InputAsync(new ChangeEventArgs { Value = value });
        }

        Assert.Empty(_telemetry.Used("trail-color"));
        await cut.Find("input[data-part=hue]").ChangeAsync(new ChangeEventArgs { Value = "120" });
        Assert.Single(_telemetry.Used("trail-color", "change"));
    }

    [Fact]
    public async Task ColorPicker_ShouldCountAPadDragOnce_WhenItsScriptReportsTheDragsEnd()
    {
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var module = JSInterop.SetupModule("./_content/Trailblazor/color-picker.js");
        module.Mode = JSRuntimeMode.Loose;
        var cut = Render<TbColorPicker>(picker => picker.Add(each => each.Label, "Color")
            .Add(each => each.TelemetryName, "trail-color"));
        var pad = ((DotNetObjectReference<ColorPickerEvents>)module.Invocations["createColorPad"].Single()
            .Arguments[1]!).Value;

        await cut.InvokeAsync(() => pad.OnPad(0.2, 0.8, done: false));
        await cut.InvokeAsync(() => pad.OnPad(0.4, 0.6, done: false));
        Assert.Empty(_telemetry.Used("trail-color"));
        await cut.InvokeAsync(() => pad.OnPad(0.5, 0.5, done: true));

        Assert.Single(_telemetry.Used("trail-color", "change"));
    }

    [Fact]
    public async Task MarkdownEditor_ShouldCountTheTypingOnce_WhenTheUserLeavesIt()
    {
        var cut = Render<TbMarkdownEditor>(editor => editor.Add(each => each.Label, "Notes")
            .Add(each => each.TelemetryName, "trail-notes"));

        await cut.Find("textarea").InputAsync(new ChangeEventArgs { Value = "Muddy" });
        await cut.Find("textarea").InputAsync(new ChangeEventArgs { Value = "Muddy by the bridge" });
        Assert.Empty(_telemetry.Used("trail-notes"));
        await cut.Tb().MarkdownEditor("Notes").LeaveAsync();

        Assert.Single(_telemetry.Used("trail-notes", "change"));
    }

    [Fact]
    public async Task RichTextEditor_ShouldCountItsUpdatesOnce_WhenItUpdatesOnInputAndTheUserLeaves()
    {
        var cut = Render<TbRichTextEditor>(editor => editor.Add(each => each.Label, "Story")
            .Add(each => each.UpdateOnInput, true).Add(each => each.TelemetryName, "trail-story"));
        var editor = cut.Tb().RichTextEditor("Story");

        await editor.EnterAsync("<p>Muddy</p>");
        await editor.EnterAsync("<p>Muddy by the bridge</p>");
        Assert.Empty(_telemetry.Used("trail-story"));
        await editor.LeaveAsync();

        Assert.Single(_telemetry.Used("trail-story", "change"));
    }

    [Fact]
    public async Task RichTextEditor_ShouldCountTheLastUpdateWithTheLeave_WhenItArrivesWhileTheParentStillStoresOne()
    {
        var stored = new TaskCompletionSource();
        var cut = Render<TbRichTextEditor>(editor => editor.Add(each => each.Label, "Story")
            .Add(each => each.UpdateOnInput, true).Add(each => each.TelemetryName, "trail-story")
            .Add(each => each.ValueChanged, (string _) => stored.Task));
        var editor = cut.Tb().RichTextEditor("Story");

        var first = editor.EnterAsync("<p>Muddy</p>");
        var last = editor.EnterAsync("<p>Muddy by the bridge</p>");
        var leave = editor.LeaveAsync();
        stored.SetResult();
        await Task.WhenAll(first, last, leave);
        await editor.LeaveAsync();

        Assert.Single(_telemetry.Used("trail-story", "change"));
    }

    [Fact]
    public async Task RichTextEditor_ShouldCountEachValueItSends_WhenItSendsOnlyOnLeaving()
    {
        var cut = Render<TbRichTextEditor>(editor => editor.Add(each => each.Label, "Story")
            .Add(each => each.TelemetryName, "trail-story"));

        await cut.Tb().RichTextEditor("Story").EnterAsync("<p>Muddy</p>");

        Assert.Single(_telemetry.Used("trail-story", "change"));
    }

    [Fact]
    public async Task Select_ShouldCountAChoiceWithItsInputOnlyWhenItChangesTheValue_WhenAnOptionIsChosenTwice()
    {
        var cut = Render<TbSelect<string>>(select => select.Add(each => each.Label, "Size")
            .Add(each => each.TelemetryName, "trail-size")
            .AddChildContent<TbOption<string>>(option => option.Add(each => each.Value, "L").AddChildContent("Large")));

        await cut.Tb().Select("Size").ChooseAsync("Large");
        await cut.Tb().Select("Size").ChooseAsync("Large");

        var use = Assert.Single(_telemetry.Used("trail-size"));
        Assert.Equal(("change", "pointer"), (use.Action, use.Input));
    }

    [Fact]
    public async Task TagInput_ShouldCountAddAndRemoveButNotChange_WhenTheUserAddsAndRemovesATag()
    {
        var cut = Render<TbTagInput>(tags => tags.Add(each => each.Label, "Tags").Add(each => each.Clearable, true)
            .Add(each => each.TelemetryName, "trail-tags"));

        await cut.Tb().TagInput("Tags").AddAsync("muddy");
        await cut.Tb().TagInput("Tags").RemoveAsync("muddy");
        await cut.Tb().TagInput("Tags").AddAsync("steep");
        await cut.Tb().TagInput("Tags").ClearAsync();

        Assert.Equal(["add", "remove", "add", "remove"], _telemetry.Used("trail-tags").Select(use => use.Action));
    }

    [Fact]
    public async Task FileUpload_ShouldCountTheClearButtonButNotClearAsync_WhenTheFieldIsEmptied()
    {
        var cut = Render<TbFileUpload>(upload => upload.Add(each => each.Label, "Map")
            .Add(each => each.TelemetryName, "trail-map"));
        var upload = cut.Tb().FileUpload("Map");

        await upload.ChooseAsync(InputFileContent.CreateFromText("Pine", "map.txt"));
        await cut.InvokeAsync(cut.Instance.ClearAsync);
        await upload.ChooseAsync(InputFileContent.CreateFromText("Pine", "map.txt"));
        await cut.Find("[data-part=clear]").ClickAsync(new());

        Assert.Equal(3, _telemetry.Used("trail-map", "change").Count);
    }

    [Fact]
    public async Task NumberField_ShouldCountEachStepAndAHeldButtonOnceWhenLetGo_WhenTheUserSteps()
    {
        var cut = Render<TbNumberField<int>>(field => field.Add(each => each.Label, "Hikers")
            .Add(each => each.TelemetryName, "hikers"));
        var stepper = cut.Find("[blazor\\:ontbnumberstep]");

        await stepper.TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs { Direction = 1 });
        Assert.Single(_telemetry.Used("hikers", "change"));
        foreach (var _ in Enumerable.Range(0, 3))
        {
            await stepper.TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs { Direction = 1, Held = true });
        }

        Assert.Single(_telemetry.Used("hikers", "change"));
        await stepper.TriggerEventAsync("ontbnumberstep", new NumberStepEventArgs { Direction = 0 });

        Assert.Equal(2, _telemetry.Used("hikers", "change").Count);
        Assert.Equal(4, cut.Instance.Value);
    }

    [Fact]
    public async Task MentionInput_ShouldCountTheTypingOnce_WhenTheUserLeavesIt()
    {
        var cut = Render<TbMentionInput>(field => field.Add(each => each.Label, "Note")
            .Add(each => each.TelemetryName, "trail-note"));
        var input = cut.Find("[data-part=input]");

        await input.InputAsync(new ChangeEventArgs { Value = "Muddy" });
        await input.InputAsync(new ChangeEventArgs { Value = "Muddy by the bridge" });
        Assert.Empty(_telemetry.Used("trail-note"));
        await cut.Tb().MentionInput("Note").LeaveAsync();

        Assert.Single(_telemetry.Used("trail-note", "change"));
    }

    [Fact]
    public async Task FileUpload_ShouldCountRemovingAFile_WhenTheUserRemovesOne()
    {
        var cut = Render<TbFileUpload>(upload => upload.Add(each => each.Label, "Maps")
            .Add(each => each.Multiple, true).Add(each => each.TelemetryName, "trail-maps"));
        await cut.Tb().FileUpload("Maps").ChooseAsync(InputFileContent.CreateFromText("Pine", "pine.txt"),
            InputFileContent.CreateFromText("Cedar", "cedar.txt"));

        await cut.Find("[data-part=file] [data-part=remove]").ClickAsync(new());

        Assert.Single(cut.FindAll("[data-part=file]"));
        Assert.Equal(2, _telemetry.Used("trail-maps", "change").Count);
    }

    [Fact]
    public async Task FileUpload_ShouldCountRemovingASavedFile_WhenTheAppTakesItOff()
    {
        IReadOnlyList<SavedFile> saved = [new() { Name = "pine.pdf" }, new() { Name = "cedar.pdf" }];
        IRenderedComponent<TbFileUpload>? cut = null;
        cut = Render<TbFileUpload>(upload => upload.Add(each => each.Label, "Maps")
            .Add(each => each.SavedFiles, saved).Add(each => each.TelemetryName, "trail-maps")
            .Add(each => each.OnSavedFileRemove, remove =>
            {
                if (remove.File.Name == "pine.pdf")
                {
                    cut!.Render(upload => upload.Add(each => each.SavedFiles, [saved[1]]));
                }
            }));

        await cut.Tb().FileUpload("Maps").RemoveAsync("cedar.pdf");
        Assert.Empty(_telemetry.Used("trail-maps", "change"));

        await cut.Tb().FileUpload("Maps").RemoveAsync("pine.pdf");
        Assert.Single(_telemetry.Used("trail-maps", "change"));
    }

    [Fact]
    public async Task Autocomplete_ShouldCountAChoiceButNotTheTyping_WhenTheUserTypesAndChooses()
    {
        var cut = Render<TbAutocomplete<string>>(field => field.Add(each => each.Label, "Trail")
            .Add(each => each.Items, ["Pine", "Cedar"]).Add(each => each.TelemetryName, "trail-pick"));
        var field = cut.Tb().Autocomplete("Trail");

        await field.TypeAsync("Pi");
        Assert.Empty(_telemetry.Used("trail-pick"));
        await field.ChooseAsync("Pi", "Pine");

        Assert.Single(_telemetry.Used("trail-pick", "change"));
    }

    [Fact]
    public async Task SignaturePad_ShouldCountATypedNameAsAChange_WhenItsBoxIsLeft()
    {
        var cut = Render<TbSignaturePad>(pad => pad.Add(each => each.Label, "Signature")
            .Add(each => each.TelemetryName, "waiver-signature"));

        await cut.Tb().SignaturePad("Signature").TypeNameAsync("Ada Lovelace");

        Assert.Equal(["type", "change"], _telemetry.Used("waiver-signature").Select(use => use.Action));
    }

    [Fact]
    public async Task ColorPicker_ShouldCountOneChange_WhenASwatchIsChosen()
    {
        var cut = Render<TbColorPicker>(picker => picker.Add(each => each.Label, "Color")
            .Add(each => each.Palette, ["#112233", "#445566"]).Add(each => each.TelemetryName, "trail-color"));

        await cut.FindAll("[data-part=swatch]")[1].ChangeAsync(new ChangeEventArgs { Value = true });

        Assert.Equal("#445566", cut.Instance.Value);
        Assert.Single(_telemetry.Used("trail-color", "change"));
    }

    [Fact]
    public async Task DateRangePicker_ShouldCountOnce_WhenTheEndOfARangeIsPicked()
    {
        var cut = Render<TbDateRangePicker<DateOnly>>(picker => picker.Add(each => each.Label, "Trip")
            .Add(each => each.Value, new DateRange<DateOnly>(new DateOnly(2026, 6, 3), new DateOnly(2026, 6, 10)))
            .Add(each => each.TelemetryName, "trip-dates")).DrawPopups();

        await cut.Find("[data-part=day][data-date='2026-06-15']").ClickAsync(new());
        Assert.Empty(_telemetry.Used("trip-dates"));
        await cut.Find("[data-part=day][data-date='2026-06-20']").ClickAsync(new());

        Assert.Single(_telemetry.Used("trip-dates", "change"));
    }

    private IRenderedComponent<TbTextField<string>> RenderTextField(
        Action<ComponentParameterCollectionBuilder<TbTextField<string>>>? configure = null) =>
        Render<TbTextField<string>>(field =>
        {
            field.Add(each => each.Label, "Trail").Add(each => each.TelemetryName, "trail-name");
            configure?.Invoke(field);
        });

    protected override void Dispose(bool disposing)
    {
        _telemetry.Dispose();
        base.Dispose(disposing);
    }
}
