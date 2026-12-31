using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// How dialogs, toasts, forms and choices with a TelemetryName say how they ended.
public class TelemetryOutcomeTests : BunitContext
{
    private readonly FakeTimeProvider _time = new();
    private readonly IMeterFactory _meters;

    public TelemetryOutcomeTests()
    {
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor();
        _meters = Services.GetRequiredService<IMeterFactory>();
    }

    private sealed class EditTrail : TbDialogContent<bool>;

    private sealed class PickTrail<TTrail> : TbDialogContent<bool>;

    private sealed class KeptTrail : TbDialogContent<bool>
    {
        protected override ValueTask OnDismissAsync(DialogDismissReason reason) => ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Dialog_ShouldCountItsOpenHowItClosedAndHowLongItStayed_WhenItHasATelemetryName()
    {
        using var shown = Collect("trailblazor.control.shown");
        using var closed = Collect("trailblazor.dialog.closed");
        using var duration = new MetricCollector<double>(_meters, "Trailblazor", "trailblazor.dialog.duration");
        var dialogs = Services.GetRequiredService<IDialogService>();
        DialogOptions options = new() { TelemetryName = "edit-trail" };

        var confirmed = dialogs.Show<EditTrail, bool>("Edit Pine Hollow", options: options);
        _time.Advance(TimeSpan.FromSeconds(3));
        await confirmed.CloseAsync(true);
        var escaped = dialogs.Show<EditTrail, bool>("Edit Pine Hollow", options: options);
        await escaped.DismissAsync(DialogDismissReason.Escape);
        await dialogs.Show<EditTrail, bool>("Edit Pine Hollow", options: options).CancelAsync();
        dialogs.Show<EditTrail, bool>("Unlabeled");

        Assert.Equal(3, shown.GetMeasurementSnapshot().Count);
        Assert.Equal(["confirmed", "closed_by_escape", "canceled"], Outcomes(closed));
        Assert.All(closed.GetMeasurementSnapshot(), measurement =>
            Assert.Equal(nameof(EditTrail), measurement.Tags["trailblazor.component"]));
        Assert.Equal(3, duration.GetMeasurementSnapshot()[0].Value);
    }

    [Fact]
    public async Task Ask_ShouldCountTheDenyButtonAsDenied_WhenItHasATelemetryName()
    {
        using var closed = Collect("trailblazor.dialog.closed");
        var dialogs = Services.GetRequiredService<IDialogService>();

        var denying = dialogs.AskAsync("Close the plan?", "Unsaved.", "Save", "Don't save", telemetryName: "close");
        await ((DialogReference<bool>)dialogs.OpenDialogs.Single()).CloseAsync(false);
        var saving = dialogs.AskAsync("Close the plan?", "Unsaved.", "Save", "Don't save", telemetryName: "close");
        await ((DialogReference<bool>)dialogs.OpenDialogs.Single()).CloseAsync(true);

        Assert.Equal((false, true), (await denying, await saving));
        Assert.Equal(["denied", "confirmed"], Outcomes(closed));
    }

    [Fact]
    public async Task Dialog_ShouldCountItAsCanceled_WhenItsContentKeptItOpenOnEscapeAndCodeCancelsItLater()
    {
        using var closed = Collect("trailblazor.dialog.closed");
        var host = Render<DialogHost>();
        var dialog = Services.GetRequiredService<IDialogService>().Show<KeptTrail, bool>("Edit Pine Hollow",
            options: new() { TelemetryName = "edit-trail" });
        host.WaitForComponent<KeptTrail>();

        await host.InvokeAsync(() => dialog.DismissAsync(DialogDismissReason.Escape));
        await host.InvokeAsync(dialog.CancelAsync);

        Assert.Equal(["canceled"], Outcomes(closed));
    }

    [Fact]
    public async Task Dialog_ShouldCountItsWindowButtons_WhenItHasATelemetryName()
    {
        using var used = Collect("trailblazor.control.used");
        var host = Render<DialogHost>();
        Services.GetRequiredService<IDialogService>().Show<EditTrail, bool>("Edit Pine Hollow",
            options: new() { TelemetryName = "edit-trail", Minimizable = true, Maximizable = true });

        await host.WaitForElement("[data-part=minimize]").ClickAsync(new());
        await host.Find("[data-part=minimize]").ClickAsync(new());
        await host.Find("[data-part=maximize]").ClickAsync(new());

        Assert.Equal(["minimize", "restore", "maximize"], used.GetMeasurementSnapshot()
            .Select(measurement => measurement.Tags["trailblazor.action"]));
    }

    [Fact]
    public async Task Dialog_ShouldNameAGenericContentTypeWithoutItsArity_WhenItCloses()
    {
        using var closed = Collect("trailblazor.dialog.closed");
        var dialogs = Services.GetRequiredService<IDialogService>();

        await dialogs.Show<PickTrail<int>, bool>("Pick a trail", options: new() { TelemetryName = "pick-trail" })
            .CancelAsync();

        Assert.Equal("PickTrail", Assert.Single(closed.GetMeasurementSnapshot()).Tags["trailblazor.component"]);
    }

    [Fact]
    public async Task Confirm_ShouldCountHowItWasAnswered_WhenGivenATelemetryName()
    {
        using var closed = Collect("trailblazor.dialog.closed");
        var dialogs = Services.GetRequiredService<IDialogService>();

        var answer = dialogs.ConfirmAsync("Delete the trail?", "It can't be undone.", telemetryName: "delete-trail");
        await dialogs.OpenDialogs.Single().CancelAsync();
        await answer;

        var measurement = Assert.Single(closed.GetMeasurementSnapshot());
        Assert.Equal("delete-trail", measurement.Tags["trailblazor.telemetry_name"]);
        Assert.Equal("ConfirmDialog", measurement.Tags["trailblazor.component"]);
        Assert.Equal("canceled", measurement.Tags["trailblazor.outcome"]);
    }

    [Fact]
    public async Task Toast_ShouldCountItsShowingAndHowItClosed_WhenItHasATelemetryName()
    {
        using var shown = Collect("trailblazor.control.shown");
        using var closed = Collect("trailblazor.toast.closed");
        var toasts = Services.GetRequiredService<IToastService>();
        var host = Render<ToastHost>();
        ToastOptions options = new() { TelemetryName = "trail-saved" };
        toasts.Show("Saved.", options: options);
        toasts.Show("Copied.", options: options);
        toasts.Show("Deleted.", options: options with { Action = new("Undo", EventCallback.Empty) });
        host.WaitForAssertion(() => Assert.Equal(3, host.FindAll("[data-part=toast]").Count));

        host.FindAll("[data-part=close]")[1].Click();
        await host.Find("[data-part=action]").ClickAsync(new());
        _time.Advance(TimeSpan.FromSeconds(5));
        toasts.Show("Moved.", options: options).Dismiss();
        toasts.Show("Unlabeled.").Dismiss();

        Assert.Equal(4, shown.GetMeasurementSnapshot().Count);
        Assert.Equal(["closed_by_button", "action_taken", "timed_out", "closed_by_app"], Outcomes(closed));
    }

    [Fact]
    public void Form_ShouldCountEachSubmitAndTheFieldsWithErrors_WhenTheyHaveTelemetryNames()
    {
        using var submitted = Collect("trailblazor.form.submitted");
        using var invalid = Collect("trailblazor.field.invalid");
        using var shown = Collect("trailblazor.control.shown");
        string? name = null;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.TelemetryName, "new-trail")
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTextField<string>>(0);
                builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Name");
                builder.AddAttribute(2, nameof(TbTextField<string>.TelemetryName), "trail-name");
                builder.AddAttribute(3, nameof(TbTextField<string>.Value), name);
                builder.AddAttribute(4, nameof(TbTextField<string>.ValueChanged),
                    EventCallback.Factory.Create<string>(this, value => name = value));
                builder.AddAttribute(5, nameof(TbTextField<string>.Validation),
                    (Func<string?, IEnumerable<string>>)(value => string.IsNullOrWhiteSpace(value) ? ["Enter a name."]
                        : []));
                builder.CloseComponent();
            })));

        cut.Find("form").Submit();
        cut.Find("input").Change("Pine Hollow");
        cut.Find("form").Submit();

        Assert.Equal(["invalid", "valid"], Outcomes(submitted));
        Assert.Equal("trail-name", Assert.Single(invalid.GetMeasurementSnapshot()).Tags["trailblazor.telemetry_name"]);
        Assert.Equal(["new-trail", "trail-name"], shown.GetMeasurementSnapshot()
            .Select(measurement => measurement.Tags["trailblazor.telemetry_name"]).Order());
    }

    [Fact]
    public async Task Form_ShouldCountItsStartAndTheTimeToThePassingSubmit_WhenItsFieldsAreFilledIn()
    {
        using var started = Collect("trailblazor.form.started");
        using var abandoned = Collect("trailblazor.form.abandoned");
        using var duration = new MetricCollector<double>(_meters, "Trailblazor", "trailblazor.form.duration");
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.TelemetryName, "new-trail")
            .Add(form => form.ChildContent, NameField));

        await cut.Tb().TextField("Name").EnterAsync(" ");
        _time.Advance(TimeSpan.FromSeconds(30));
        await cut.Find("form").SubmitAsync();
        await cut.Tb().TextField("Name").EnterAsync("Pine Hollow");
        _time.Advance(TimeSpan.FromSeconds(12));
        await cut.Find("form").SubmitAsync();
        await cut.Find("form").SubmitAsync();
        await DisposeComponentsAsync();

        var start = Assert.Single(started.GetMeasurementSnapshot());
        Assert.Equal(("new-trail", "TbForm"),
            (start.Tags["trailblazor.telemetry_name"], start.Tags["trailblazor.component"]));
        Assert.Equal(42, Assert.Single(duration.GetMeasurementSnapshot()).Value);
        Assert.Empty(abandoned.GetMeasurementSnapshot());
    }

    [Fact]
    public async Task Form_ShouldCountAsAbandoned_WhenItLeavesThePageWithAChangeNoSubmitTook()
    {
        using var abandoned = Collect("trailblazor.form.abandoned");
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.TelemetryName, "new-trail")
            .Add(form => form.ChildContent, NameField));

        await cut.Tb().TextField("Name").EnterAsync("Pine Hollow");
        await DisposeComponentsAsync();

        Assert.Equal("new-trail",
            Assert.Single(abandoned.GetMeasurementSnapshot()).Tags["trailblazor.telemetry_name"]);
    }

    [Fact]
    public async Task Form_ShouldCountAsAbandonedAndStartAgain_WhenItGetsAnotherModelBeforeASubmitPasses()
    {
        using var started = Collect("trailblazor.form.started");
        using var abandoned = Collect("trailblazor.form.abandoned");
        using var duration = new MetricCollector<double>(_meters, "Trailblazor", "trailblazor.form.duration");
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.TelemetryName, "edit-trail")
            .Add(form => form.Model, new object()).Add(form => form.ChildContent, NameField));

        await cut.Tb().TextField("Name").EnterAsync("Pine Hollow");
        _time.Advance(TimeSpan.FromSeconds(30));
        cut.Render(parameters => parameters.Add(form => form.Model, new object()));
        await cut.Tb().TextField("Name").EnterAsync("Cedar Flats");
        _time.Advance(TimeSpan.FromSeconds(12));
        await cut.Find("form").SubmitAsync();

        Assert.Equal((2, 1), (started.GetMeasurementSnapshot().Count, abandoned.GetMeasurementSnapshot().Count));
        Assert.Equal(12, Assert.Single(duration.GetMeasurementSnapshot()).Value);
    }

    [Fact]
    public async Task Form_ShouldCountNoSecondStart_WhenTheAppClearsItsUploadAfterThePassingSubmit()
    {
        using var started = Collect("trailblazor.form.started");
        using var abandoned = Collect("trailblazor.form.abandoned");
        IRenderedComponent<TbForm>? cut = null;
        cut = Render<TbForm>(parameters => parameters.Add(form => form.TelemetryName, "new-trail")
            .Add(form => form.OnValidSubmit, _ => cut!.FindComponent<TbFileUpload>().Instance.ClearAsync())
            .AddChildContent<TbFileUpload>(field => field.Add(photos => photos.Label, "Photos")));

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("map", "map.txt"));
        await cut.Find("form").SubmitAsync();
        await DisposeComponentsAsync();

        Assert.Single(started.GetMeasurementSnapshot());
        Assert.Empty(abandoned.GetMeasurementSnapshot());
    }

    [Theory, InlineData("untouched"), InlineData("reset"), InlineData("saved")]
    public async Task Form_ShouldNotCountAsAbandoned_WhenItHoldsNothingUnsaved(string state)
    {
        using var abandoned = Collect("trailblazor.form.abandoned");
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.TelemetryName, "new-trail")
            .Add(form => form.ChildContent, NameField));

        if (state != "untouched")
        {
            await cut.Tb().TextField("Name").EnterAsync("Pine Hollow");
            await cut.InvokeAsync(() => state == "reset" ? cut.Instance.ResetAsync() : cut.Instance.MarkAsSavedAsync());
        }

        await DisposeComponentsAsync();

        Assert.Empty(abandoned.GetMeasurementSnapshot());
    }

    [Fact]
    public async Task Form_ShouldCountNoStart_WhenTheAppChecksItsSubmitsOrAStepperItsFields()
    {
        using var started = Collect("trailblazor.form.started");
        var own = Render<TbForm>(parameters => parameters.Add(form => form.TelemetryName, "new-trail")
            .Add(form => form.OnSubmit, _ => { }).Add(form => form.ChildContent, NameField));
        var stepper = Render<TbStepper>(parameters => parameters.Add(steps => steps.AriaLabel, "Booking")
            .AddChildContent<TbStep>(step => step.Add(first => first.Title, "Trail")
                .AddChildContent<TbForm>(form => form.Add(inner => inner.TelemetryName, "new-trail")
                    .Add(inner => inner.ChildContent, NameField))));

        await own.Tb().TextField("Name").EnterAsync("Pine Hollow");
        await stepper.Tb().TextField("Name").EnterAsync("Pine Hollow");

        Assert.Empty(started.GetMeasurementSnapshot());
    }

    [Fact]
    public void Option_ShouldSayWhetherAPointerOrTheKeyboardChoseIt_WhenItHasATelemetryName()
    {
        using var used = Collect("trailblazor.control.used");
        var cut = Render<TbSelect<string>>(parameters => parameters.Add(select => select.Label, "Size")
            .AddChildContent<TbOption<string>>(option => option.Add(choice => choice.Value, "L")
                .Add(choice => choice.TelemetryName, "size-large").AddChildContent("Large")));

        cut.Find("[role=option]").Click(new MouseEventArgs { Detail = 1 });
        cut.Find("[role=option]").Click(new MouseEventArgs { Detail = 0 });

        Assert.Equal(["pointer", "keyboard"], used.GetMeasurementSnapshot()
            .Select(measurement => measurement.Tags["trailblazor.input"]));
    }

    [Fact]
    public void ListBox_ShouldCountEachChoiceAndHowItWasMade_WhenItHasATelemetryName()
    {
        using var used = Collect("trailblazor.control.used");
        var cut = Render<TbListBox<string>>(parameters => parameters.Add(listbox => listbox.Label, "Size")
            .Add(listbox => listbox.TelemetryName, "trail-size")
            .AddChildContent<TbOption<string>>(option => option.Add(choice => choice.Value, "L").AddChildContent("L")));

        cut.Find("[role=option]").Click(new MouseEventArgs { Detail = 1 });

        var use = Assert.Single(used.GetMeasurementSnapshot());
        Assert.Equal("TbListBox", use.Tags["trailblazor.component"]);
        Assert.Equal("pointer", use.Tags["trailblazor.input"]);
    }

    [Fact]
    public async Task MultiListBox_ShouldCountOneUseWithItsAction_WhenSeveralOptionsAreChosenAtOnce()
    {
        using var used = Collect("trailblazor.control.used");
        var cut = Render<TbMultiListBox<string>>(parameters => parameters.Add(listbox => listbox.Label, "Size")
            .Add(listbox => listbox.TelemetryName, "trail-size")
            .AddChildContent<TbOption<string>>(option => option.Add(choice => choice.Value, "L").AddChildContent("L")));
        var events = ListBoxEvents();

        await cut.InvokeAsync(() => events.OnChooseAll());

        var use = Assert.Single(used.GetMeasurementSnapshot());
        Assert.Equal("select_all", use.Tags["trailblazor.action"]);
        Assert.Equal("keyboard", use.Tags["trailblazor.input"]);
    }

    [Theory]
    [InlineData(false, "pointer")]
    [InlineData(true, "keyboard")]
    public async Task MultiListBox_ShouldCountOneUseWithItsAction_WhenARangeIsChosen(bool keyboard, string input)
    {
        using var used = Collect("trailblazor.control.used");
        var cut = Render<TbMultiListBox<string>>(parameters => parameters.Add(listbox => listbox.Label, "Size")
            .Add(listbox => listbox.TelemetryName, "trail-size")
            .AddChildContent<TbOption<string>>(option => option.Add(choice => choice.Value, "L").AddChildContent("L")));
        var events = ListBoxEvents();

        await cut.InvokeAsync(() => events.OnChooseRange([cut.Find("[role=option]").Id!], true, false, keyboard));

        var use = Assert.Single(used.GetMeasurementSnapshot());
        Assert.Equal("select_range", use.Tags["trailblazor.action"]);
        Assert.Equal(input, use.Tags["trailblazor.input"]);
    }

    [Fact]
    public async Task MultiListBox_ShouldCountASelectAllFromTheKeyboard_WhenCtrlAChoosesTheOptionsAFilterShows()
    {
        using var used = Collect("trailblazor.control.used");
        var cut = Render<TbMultiListBox<string>>(parameters => parameters.Add(listbox => listbox.Label, "Size")
            .Add(listbox => listbox.TelemetryName, "trail-size").Add(listbox => listbox.Filterable, true)
            .AddChildContent<TbOption<string>>(option => option.Add(choice => choice.Value, "L").AddChildContent("L")));
        var events = ListBoxEvents();

        await cut.InvokeAsync(() => events.OnChooseRange([cut.Find("[role=option]").Id!], true, true, true));

        var use = Assert.Single(used.GetMeasurementSnapshot());
        Assert.Equal("select_all", use.Tags["trailblazor.action"]);
        Assert.Equal("keyboard", use.Tags["trailblazor.input"]);
    }

    // A required name, kept by the field itself.
    private static readonly RenderFragment NameField = builder =>
    {
        builder.OpenComponent<TbTextField<string>>(0);
        builder.AddAttribute(1, nameof(TbTextField<string>.Label), "Name");
        builder.AddAttribute(2, nameof(TbTextField<string>.Validation), (Func<string?, IEnumerable<string>>)(value =>
            string.IsNullOrWhiteSpace(value) ? ["Enter a name."] : []));
        builder.CloseComponent();
    };

    private ListBoxEvents ListBoxEvents() =>
        ((DotNetObjectReference<ListBoxEvents>)JSInterop.Invocations["attachListBox"].Single().Arguments[1]!).Value;

    private MetricCollector<long> Collect(string instrument) => new(_meters, "Trailblazor", instrument);

    private static List<object?> Outcomes(MetricCollector<long> collector) =>
        [.. collector.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.outcome"])];
}
