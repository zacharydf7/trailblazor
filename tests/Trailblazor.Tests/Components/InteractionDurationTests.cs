using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.JSInterop;

namespace Trailblazor.Tests.Components;

// The browser times clicks on labeled controls and sends the times in batches, which TbRoot records.
public sealed class InteractionDurationTests : BunitContext
{
    private const string Module = "./_content/Trailblazor/interaction-timing.js";
    private BunitJSModuleInterop? _module;

    private sealed class NoClicks : ITelemetryFilter
    {
        public bool ShouldRecord(string telemetryName, string? action) => action != "click";
    }

    [Fact]
    public async Task Root_ShouldRecordEachTimeInTheBatch_WhenTheBrowserSendsOne()
    {
        Start();
        using var times = Collect();
        RenderPage();

        await SendAsync(new("save-draft", false, 120), new("save-draft", true, 300));

        Assert.Equal([(0.12, "pointer"), (0.3, "keyboard")], times.GetMeasurementSnapshot()
            .Select(time => (time.Value, (string?)time.Tags["trailblazor.input"])));
        var tags = times.GetMeasurementSnapshot()[0].Tags;
        Assert.Equal(("save-draft", "TbButton", "click", "server"), (tags["trailblazor.telemetry_name"],
            tags["trailblazor.component"], tags["trailblazor.action"], tags["trailblazor.render_mode"]));
        // The script drops a click the page took longer than this to answer.
        Assert.Equal(10_000.0, _module!.Invocations["watch"].Single().Arguments[1]);
    }

    [Fact]
    public async Task Root_ShouldRecordTheMenuItemsTime_WhenItWasChosen()
    {
        Start();
        using var times = Collect();
        RenderPage();
        var menu = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.Add(menuItem => menuItem.TelemetryName, "archive-trail")
                .AddChildContent("Archive")));
        menu.Find("[role=menuitem]").Click();

        await SendAsync(new InteractionTime("archive-trail", false, 80));

        Assert.Equal("TbMenuItem", Assert.Single(times.GetMeasurementSnapshot()).Tags["trailblazor.component"]);
    }

    [Theory]
    [InlineData("unseen-name", 120)]
    [InlineData("save-draft", -5)]
    [InlineData("save-draft", 10_001)]
    public async Task Root_ShouldRecordNothing_WhenGivenANameNoControlHereHasOrATimeOutOfRange(string name,
        double milliseconds)
    {
        Start();
        using var times = Collect();
        RenderPage();

        await SendAsync(new InteractionTime(name, false, milliseconds));

        Assert.Empty(times.GetMeasurementSnapshot());
    }

    [Fact]
    public async Task Root_ShouldRecordNothing_WhenAFilterRefusesClicks()
    {
        Services.AddScoped<ITelemetryFilter, NoClicks>();
        Start();
        using var times = Collect();
        RenderPage();

        await SendAsync(new InteractionTime("save-draft", false, 120));

        Assert.Empty(times.GetMeasurementSnapshot());
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Root_ShouldStartNoScriptAndMarkNoControl_WhenTimingOrTelemetryIsOff(bool timeInteractions,
        bool enabled)
    {
        Start(timeInteractions, enabled);

        var page = RenderPage();

        Assert.DoesNotContain(JSInterop.Invocations, invocation => invocation.Arguments.Contains(Module));
        Assert.Null(page.Find("button").GetAttribute("data-tb-telemetry"));
    }

    [Fact]
    public void Button_ShouldCarryTheMarkOnlyWithATelemetryName_WhenTimingIsOn()
    {
        Start();

        var page = RenderPage();
        var unnamed = Render<TbButton>(parameters => parameters.AddChildContent("Publish"));

        Assert.Equal("save-draft", page.Find("button").GetAttribute("data-tb-telemetry"));
        Assert.Null(unnamed.Find("button").GetAttribute("data-tb-telemetry"));
    }

    [Fact]
    public void Mark_ShouldBeLeftOff_WhenTheButtonOrMenuItemIsDisabled()
    {
        Start();

        var button = Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "save-draft")
            .Add(button => button.Disabled, true).AddChildContent("Save"));
        var menu = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.Add(menuItem => menuItem.TelemetryName, "archive-trail")
                .Add(menuItem => menuItem.Disabled, true).AddChildContent("Archive")));

        Assert.Null(button.Find("button").GetAttribute("data-tb-telemetry"));
        Assert.Null(menu.Find("[role=menuitem]").GetAttribute("data-tb-telemetry"));
    }

    [Theory]
    [InlineData(false, "terrain-map")]
    [InlineData(true, null)]
    public void Mark_ShouldBeOnARadioItemOnlyWhileItIsOn_WhenItHasATelemetryName(bool disabled, string? mark)
    {
        Start();

        var menu = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Map style")
            .AddChildContent<TbMenuRadioGroup<string>>(group => group.Add(styles => styles.Label, "Style")
                .AddChildContent<TbMenuRadioItem<string>>(item => item.Add(radio => radio.Value, "terrain")
                    .Add(radio => radio.TelemetryName, "terrain-map").Add(radio => radio.Disabled, disabled)
                    .AddChildContent("Terrain"))));

        Assert.Equal(mark, menu.Find("[role=menuitemradio]").GetAttribute("data-tb-telemetry"));
    }

    [Theory]
    [InlineData(false, "show-huts")]
    [InlineData(true, null)]
    public void Mark_ShouldBeOnACheckboxItemOnlyWhileItIsOn_WhenItHasATelemetryName(bool disabled, string? mark)
    {
        Start();

        var menu = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Map layers")
            .AddChildContent<TbMenuCheckboxItem>(item => item.Add(huts => huts.TelemetryName, "show-huts")
                .Add(huts => huts.Disabled, disabled).AddChildContent("Huts")));

        Assert.Equal(mark, menu.Find("[role=menuitemcheckbox]").GetAttribute("data-tb-telemetry"));
    }

    [Fact]
    public void Mark_ShouldBeLeftOff_WhenTheControlsRenderStatically()
    {
        Start();
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var button = Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "save-draft")
            .AddChildContent("Save"));
        var menu = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.Add(menuItem => menuItem.TelemetryName, "archive-trail")
                .AddChildContent("Archive")));

        Assert.Null(button.Find("button").GetAttribute("data-tb-telemetry"));
        Assert.Null(menu.Find("[role=menuitem]").GetAttribute("data-tb-telemetry"));
    }

    [Fact]
    public async Task Root_ShouldRecordTheTabsChipsAndListBoxesTimes_WhenTheyWereShown()
    {
        Start();
        using var times = Collect();
        Render<TbRoot>();
        RenderTabs(new TaskCompletionSource());
        RenderChip();
        RenderListBox();

        await SendAsync(new("billing-tab", false, 90), new("filter-open", false, 60), new("trail-list", true, 120));

        Assert.Equal(["TbTab", "TbChip", "TbListBox"], times.GetMeasurementSnapshot()
            .Select(time => (string?)time.Tags["trailblazor.component"]));
    }

    [Fact]
    public void Tab_ShouldCarryTheMarkOnlyWhenEnabledWithATelemetryName_WhenTimingIsOn()
    {
        Start();

        var tabs = RenderTabs(new TaskCompletionSource());

        Assert.Equal([null, "billing-tab", null], tabs.FindAll("[role=tab]")
            .Select(tab => tab.GetAttribute("data-tb-telemetry")));
    }

    // Each tab counts only its own clicks.
    [Fact]
    public async Task Tab_ShouldCountItsClickOnceItsHandlersHaveRun_WhenClicked()
    {
        Start();
        var clicked = new TaskCompletionSource();
        var tabs = RenderTabs(clicked);
        string? Clicks(int tab) => tabs.FindAll("[role=tab]")[tab].GetAttribute("data-clicks");

        tabs.FindAll("[role=tab]")[1].Click();
        var pending = Clicks(1);
        await tabs.InvokeAsync(clicked.SetResult);

        Assert.Equal(("0", "1", "0"), (pending, Clicks(1), Clicks(0)));
    }

    // The tab list counts the add button and the keys that close and move tabs, which a tab's own count leaves out.
    [Fact]
    public async Task Tab_ShouldKeepItsClickCount_WhenTheAddButtonOrAnotherTabsKeysAreAnsweredWhileItsClickRuns()
    {
        Start();
        var module = JSInterop.SetupModule("./_content/Trailblazor/tabs.js");
        JSInterop.SetupModule("tabs-handle");
        var handle = await JSInterop.JSRuntime.InvokeAsync<IJSObjectReference>("import", "tabs-handle");
        module.Setup<TabsAttachment?>("attachTabs", _ => true).SetResult(new TabsAttachment(handle));
        var clicked = new TaskCompletionSource();
        var tabs = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.Reorderable, true)
            .Add(tabs => tabs.OnReorder, (TabMove _) => { }).Add(tabs => tabs.OnAdd, () => { })
            .Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbTab>(0);
                builder.AddAttribute(1, nameof(TbTab.Text), "Overview");
                builder.AddAttribute(2, nameof(TbTab.OnClose), EventCallback.Factory.Create(this, () => { }));
                builder.CloseComponent();
                builder.OpenComponent<TbTab>(3);
                builder.AddAttribute(4, nameof(TbTab.Text), "Billing");
                builder.AddAttribute(5, nameof(TbTab.OnClick),
                    EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this,
                        () => clicked.Task));
                builder.CloseComponent();
            })));
        var order = (DotNetObjectReference<TabOrder>)module.Invocations["attachTabs"].Single().Arguments[1]!;
        string? Clicks() => tabs.FindAll("[role=tab]")[1].GetAttribute("data-clicks");

        tabs.FindAll("[role=tab]")[1].Click();
        tabs.Find("[data-part=add]").Click();
        var overview = tabs.FindAll("[role=tab]")[0].Id!;
        await tabs.InvokeAsync(() => order.Value.OnMove(overview, "ArrowDown", "Overview", "keyboard"));
        await tabs.InvokeAsync(() => order.Value.OnClose(overview));
        var meanwhile = (Clicks(), tabs.Find("[role=tablist]").GetAttribute("data-commits"));
        await tabs.InvokeAsync(clicked.SetResult);

        Assert.Equal((("0", "3"), "1"), (meanwhile, Clicks()));
    }

    [Fact]
    public async Task Tab_ShouldCountEachCloseMarkClick_WhenAnEarlierCloseStillRuns()
    {
        Start();
        var closed = new TaskCompletionSource();
        var tabs = Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbTab>(0);
            builder.AddAttribute(1, nameof(TbTab.Text), "Billing");
            builder.AddAttribute(2, nameof(TbTab.OnClose), EventCallback.Factory.Create(this, () => closed.Task));
            builder.CloseComponent();
        })));
        string? Clicks() => tabs.Find("[role=tab]").GetAttribute("data-clicks");

        tabs.Find("[data-part=close]").Click();
        var closing = Clicks();
        tabs.Find("[data-part=close]").Click();
        var ignored = Clicks();
        await tabs.InvokeAsync(closed.SetResult);

        Assert.Equal(("0", "1", "2"), (closing, ignored, Clicks()));
    }

    [Fact]
    public void Chip_ShouldCarryTheMarkOnTheButtonsThatRunItsHandlers_WhenTimingIsOn()
    {
        Start();

        var chip = RenderChip();
        var removable = Render<TbChip>(parameters => parameters.Add(chip => chip.Text, "Draft")
            .Add(chip => chip.TelemetryName, "draft-chip").Add(chip => chip.OnRemove, () => { }));
        var link = Render<TbChip>(parameters => parameters.Add(chip => chip.Text, "Guides")
            .Add(chip => chip.TelemetryName, "guides-chip").Add(chip => chip.Href, "guides"));
        var disabled = Render<TbChip>(parameters => parameters.Add(chip => chip.Text, "Closed")
            .Add(chip => chip.TelemetryName, "closed-chip").Add(chip => chip.OnClick, () => { })
            .Add(chip => chip.Disabled, true));

        Assert.Equal(["action", "remove"], chip.FindAll("[data-tb-telemetry=filter-open]")
            .Select(part => part.GetAttribute("data-part")));
        Assert.Equal(["remove"], removable.FindAll("[data-tb-telemetry]")
            .Select(part => part.GetAttribute("data-part")));
        Assert.Empty(link.FindAll("[data-tb-telemetry]"));
        Assert.Empty(disabled.FindAll("[data-tb-telemetry]"));
    }

    // A busy button counts the click it ignores too, so the browser's time for the first waits for both.
    [Fact]
    public async Task Chip_ShouldCountTheRemovalItIgnores_WhenAnEarlierOneStillRuns()
    {
        var removed = new TaskCompletionSource();
        Start();
        var chip = Render<TbChip>(parameters => parameters.Add(chip => chip.Text, "Open")
            .Add(chip => chip.OnRemove, () => removed.Task));
        string? Commits() => chip.Find(".tb-chip").GetAttribute("data-commits");

        chip.Find("[data-part=remove]").Click();
        var removing = Commits();
        chip.Find("[data-part=remove]").Click();
        var ignored = Commits();
        await chip.InvokeAsync(removed.SetResult);

        Assert.Equal(("0", "1", "2"), (removing, ignored, Commits()));
    }

    [Fact]
    public void ListBox_ShouldCarryTheMarkOnlyWhileItTakesOneChoiceAtATime_WhenTimingIsOn()
    {
        Start();

        var list = RenderListBox();
        var disabled = RenderListBox(disabled: true);
        var readOnly = RenderListBox(readOnly: true);
        var multiple = Render<TbMultiListBox<string>>(parameters => parameters.Add(list => list.Label, "Gear")
            .Add(list => list.TelemetryName, "gear-list"));

        Assert.Equal("trail-list", list.Find("[role=listbox]").GetAttribute("data-tb-telemetry"));
        Assert.All([disabled, readOnly],
            other => Assert.Null(other.Find("[role=listbox]").GetAttribute("data-tb-telemetry")));
        Assert.Null(multiple.Find("[role=listbox]").GetAttribute("data-tb-telemetry"));
    }

    [Fact]
    public async Task ListBox_ShouldCountTheChoiceOnceTheAppHasTakenIt_WhenAnOptionIsClicked()
    {
        Start();
        var changed = new TaskCompletionSource();
        var list = RenderListBox(changed: changed);
        string? Commits() => list.Find(".tb-field").GetAttribute("data-commits");

        list.FindAll("[role=option]")[1].Click();
        var pending = Commits();
        await list.InvokeAsync(changed.SetResult);

        Assert.Equal(("0", "1"), (pending, Commits()));
    }

    [Fact]
    public void Mark_ShouldBeLeftOff_WhenTabsChipsAndListBoxesRenderStatically()
    {
        Start();
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var tabs = RenderTabs(new TaskCompletionSource());
        var chip = RenderChip();
        var list = RenderListBox();

        Assert.Empty(tabs.FindAll("[data-tb-telemetry], [data-clicks]"));
        Assert.Empty(chip.FindAll("[data-tb-telemetry]"));
        Assert.Empty(list.FindAll("[data-tb-telemetry]"));
    }

    private void Start(bool timeInteractions = true, bool enabled = true)
    {
        this.AddTrailblazor(options =>
        {
            options.Telemetry.TimeInteractions = timeInteractions;
            options.Telemetry.Enabled = enabled;
        });
        _module = JSInterop.SetupModule(Module);
        _module.SetupModule("watch", _ => true);
    }

    // TbRoot, which starts the script, and a labeled button, shown as it renders.
    private IRenderedComponent<TbButton> RenderPage()
    {
        Render<TbRoot>();
        return Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "save-draft")
            .AddChildContent("Save"));
    }

    // An unlabeled tab, a labeled one whose OnClick waits for clicked, and a labeled one that's disabled.
    private IRenderedComponent<TbTabs> RenderTabs(TaskCompletionSource clicked) =>
        Render<TbTabs>(parameters => parameters.Add(tabs => tabs.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbTab>(0);
            builder.AddAttribute(1, nameof(TbTab.Text), "Overview");
            builder.CloseComponent();
            builder.OpenComponent<TbTab>(2);
            builder.AddAttribute(3, nameof(TbTab.Text), "Billing");
            builder.AddAttribute(4, nameof(TbTab.TelemetryName), "billing-tab");
            builder.AddAttribute(5, nameof(TbTab.OnClick),
                EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this,
                    () => clicked.Task));
            builder.CloseComponent();
            builder.OpenComponent<TbTab>(6);
            builder.AddAttribute(7, nameof(TbTab.Text), "Archive");
            builder.AddAttribute(8, nameof(TbTab.TelemetryName), "archive-tab");
            builder.AddAttribute(9, nameof(TbTab.Disabled), true);
            builder.CloseComponent();
        })));

    private IRenderedComponent<TbChip> RenderChip() => Render<TbChip>(parameters => parameters
        .Add(chip => chip.Text, "Open").Add(chip => chip.TelemetryName, "filter-open")
        .Add(chip => chip.OnClick, () => { }).Add(chip => chip.OnRemove, () => { }));

    private IRenderedComponent<TbListBox<string>> RenderListBox(bool disabled = false, bool readOnly = false,
        TaskCompletionSource? changed = null) =>
        Render<TbListBox<string>>(parameters => parameters.Add(list => list.Label, "Trail")
            .Add(list => list.TelemetryName, "trail-list").Add(list => list.Disabled, disabled)
            .Add(list => list.ReadOnly, readOnly)
            .Add(list => list.ValueChanged, (string _) => changed?.Task ?? Task.CompletedTask)
            .Add(list => list.ChildContent, (RenderFragment)(builder =>
            {
                foreach (var (trail, sequence) in new[] { ("Ridge loop", 0), ("Creek path", 10) })
                {
                    builder.OpenComponent<TbOption<string>>(sequence);
                    builder.AddAttribute(sequence + 1, nameof(TbOption<string>.Value), trail);
                    builder.AddAttribute(sequence + 2, nameof(TbOption<string>.Text), trail);
                    builder.CloseComponent();
                }
            })));

    private Task SendAsync(params InteractionTime[] times)
    {
        var listener = (DotNetObjectReference<BrowserListener<InteractionTime[]>>)
            _module!.Invocations["watch"].Single().Arguments[0]!;
        return listener.Value.OnChange(times);
    }

    // Scoped to this test's meter factory, so tests running alongside it don't add to its times.
    private MetricCollector<double> Collect() =>
        new(Services.GetRequiredService<IMeterFactory>(), "Trailblazor", "trailblazor.interaction.duration");
}
