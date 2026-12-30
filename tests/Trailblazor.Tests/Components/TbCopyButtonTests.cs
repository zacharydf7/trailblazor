using System.Diagnostics.Metrics;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Time.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbCopyButtonTests : BunitContext
{
    private const string Command = "dotnet add package Trailblazor";
    private readonly FakeTimeProvider _time = new();

    public TbCopyButtonTests()
    {
        Services.AddSingleton<TimeProvider>(_time);
        this.AddTrailblazor();
    }

    private FakeBrowserService Browser => Services.GetRequiredService<FakeBrowserService>();

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    private IRenderedComponent<TbCopyButton> RenderButton(
        Action<ComponentParameterCollectionBuilder<TbCopyButton>>? more = null) => Render<TbCopyButton>(parameters =>
        {
            parameters.Add(button => button.Text, Command);
            more?.Invoke(parameters);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_ShouldTakeTheGroupsLook_WhenInAButtonGroupAndGivenNoneOfItsOwn(bool iconOnly)
    {
        var cut = Render<TbButtonGroup>(parameters => parameters.Add(group => group.Variant, Variant.Outlined)
            .Add(group => group.Size, Size.Small)
            .AddChildContent<TbCopyButton>(copy => copy.Add(button => button.Text, Command)
                .Add(button => button.IconOnly, iconOnly))
            .AddChildContent<TbCopyButton>(copy => copy.Add(button => button.Text, Command)
                .Add(button => button.IconOnly, iconOnly).Add(button => button.Variant, Variant.Filled)
                .Add(button => button.Size, Size.Large)));

        var buttons = cut.FindAll("button");
        Assert.Equal(["tb-button--outlined", "tb-button--small"], LookOf(buttons[0]));
        Assert.Equal(["tb-button--filled", "tb-button--large"], LookOf(buttons[1]));

        static IEnumerable<string> LookOf(AngleSharp.Dom.IElement button) => button.ClassList.Intersect(
            ["tb-button--text", "tb-button--outlined", "tb-button--filled", "tb-button--small", "tb-button--medium",
                "tb-button--large"]).Order();
    }

    [Fact]
    public async Task TbCopyButton_ShouldCopyTheTextAndSayItCopied_WhenPressed()
    {
        var cut = RenderButton();
        var button = cut.Tb().CopyButton("Copy");

        await button.CopyAsync();

        Assert.Equal([Command], Browser.Copied);
        Assert.Equal(["Copied"], Announcer.Polite);
        Assert.Equal(("copied", "Copied"), (button.State, cut.Find("button").TextContent.Trim()));
    }

    [Fact]
    public async Task TbCopyButton_ShouldSayItCouldntCopy_WhenTheBrowserRefuses()
    {
        Browser.CanCopy = false;
        var cut = RenderButton();

        await cut.Tb().CopyButton().CopyAsync();

        Assert.Empty(Browser.Copied);
        Assert.Equal(["Couldn't copy"], Announcer.Polite);
        Assert.Equal(("failed", "Couldn't copy"), (cut.Tb().CopyButton().State, cut.Find("button").TextContent.Trim()));
    }

    [Fact]
    public async Task TbCopyButton_ShouldOfferToCopyAgain_WhenTheMomentPasses()
    {
        var cut = RenderButton();
        var button = cut.Tb().CopyButton();
        await button.CopyAsync();

        _time.Advance(TimeSpan.FromSeconds(1.9));
        Assert.Equal("copied", button.State);
        _time.Advance(TimeSpan.FromSeconds(0.1));

        cut.WaitForAssertion(() =>
            Assert.Equal(("idle", "Copy"), (button.State, cut.Find("button").TextContent.Trim())));
    }

    [Fact]
    public async Task TbCopyButton_ShouldShowTheResultForTheWholeMoment_WhenPressedAgainBeforeItResets()
    {
        var cut = RenderButton();
        var button = cut.Tb().CopyButton();
        await button.CopyAsync();
        _time.Advance(TimeSpan.FromSeconds(1.5));

        await button.CopyAsync();
        _time.Advance(TimeSpan.FromSeconds(0.6));

        Assert.Equal("copied", button.State);
        Assert.Equal("2", cut.Find("button").GetAttribute("data-copies"));
    }

    [Fact]
    public async Task IconOnly_ShouldShowAnotherIcon_WhenTheBrowserRefuses()
    {
        Browser.CanCopy = false;
        var cut = RenderButton(parameters => parameters.Add(button => button.IconOnly, true));

        await cut.Tb().CopyButton().CopyAsync();

        // Not by color alone: the icon changes too.
        Assert.Equal(PathOf(BuiltInIcons.Error), cut.Find("svg path").GetAttribute("d"));
    }

    private static string PathOf(Icon icon) => Regex.Match(icon.Svg, "d=\"([^\"]+)\"").Groups[1].Value;

    [Fact]
    public void IconOnly_ShouldShowTheCopyIcon_WhenNothingWasCopiedYet()
    {
        var cut = RenderButton(parameters => parameters.Add(button => button.IconOnly, true));

        Assert.Equal(PathOf(BuiltInIcons.Copy), cut.Find("svg path").GetAttribute("d"));
    }

    [Fact]
    public async Task CopyAsync_ShouldLeaveNothingRunning_WhenTheButtonGoesAwayMidCopy()
    {
        var copying = new TaskCompletionSource<bool>();
        Services.AddSingleton<IBrowserService>(new SlowBrowser(copying.Task));
        var host = Render<ToggleHost>();
        var press = host.Find("button").ClickAsync(new());

        host.Render(parameters => parameters.Add(toggle => toggle.Shown, false));
        await host.InvokeAsync(() => copying.SetResult(true));
        await press;

        Assert.Empty(Announcer.Polite);
    }

    [Fact]
    public async Task CopyAsync_ShouldReturnTheCopiedText_WhenTheCopyWorks()
    {
        var cut = RenderButton();

        Assert.Equal(Command, await cut.Tb().CopyButton().CopyAsync());
    }

    [Fact]
    public async Task CopyAsync_ShouldReturnNull_WhenTheBrowserRefuses()
    {
        var cut = RenderButton();
        await cut.Tb().CopyButton().CopyAsync();
        Browser.CanCopy = false;

        Assert.Null(await cut.Tb().CopyButton().CopyAsync());
    }

    [Fact]
    public async Task CopyAsync_ShouldReturnNull_WhenTheAppHasItsOwnBrowserService()
    {
        Services.AddSingleton<IBrowserService>(new SlowBrowser(Task.FromResult(true)));
        var cut = RenderButton();

        Assert.Null(await cut.Tb().CopyButton().CopyAsync());
    }

    // Shows the button until told not to.
    private sealed class ToggleHost : ComponentBase
    {
        [Parameter]
        public bool Shown { get; set; } = true;

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            if (Shown)
            {
                builder.OpenComponent<TbCopyButton>(0);
                builder.AddComponentParameter(1, nameof(TbCopyButton.Text), Command);
                builder.CloseComponent();
            }
        }
    }

    // A browser whose copy finishes only when the test says so; the rest is the kit's fake.
    private sealed class SlowBrowser(Task<bool> copy) : IBrowserService
    {
        private readonly FakeBrowserService _fake = new();

        public Task<bool> CopyTextAsync(string text) => copy;

        public Task DownloadAsync(Stream content, string fileName, string? contentType = null) =>
            _fake.DownloadAsync(content, fileName, contentType);

        public Task<bool> SaveAsync(Stream content, string fileName, string? contentType = null) =>
            _fake.SaveAsync(content, fileName, contentType);

        public Task<bool> SaveAsync(Stream content, string fileName, SaveFileOptions options) =>
            _fake.SaveAsync(content, fileName, options);

        public Task<bool> CanPickFolderAsync() => _fake.CanPickFolderAsync();

        public Task<IBrowserFolder?> PickFolderAsync() => _fake.PickFolderAsync();

        public Task<bool> CanPickColorAsync() => _fake.CanPickColorAsync();

        public Task<string?> PickColorAsync() => _fake.PickColorAsync();

        public Task ScrollIntoViewAsync(ElementReference element, ScrollAlignment alignment = ScrollAlignment.Nearest,
            bool smooth = false) => _fake.ScrollIntoViewAsync(element, alignment, smooth);

        public Task<bool> ScrollToAsync(string selector, ScrollAlignment alignment = ScrollAlignment.Start,
            bool smooth = false) => _fake.ScrollToAsync(selector, alignment, smooth);

        public Task ScrollToTopAsync(ElementReference? container = null, bool smooth = false) =>
            _fake.ScrollToTopAsync(container, smooth);

        public Task<IAsyncDisposable> LockScrollAsync() => _fake.LockScrollAsync();

        public Task<TimeZoneInfo?> GetTimeZoneAsync() => _fake.GetTimeZoneAsync();

        public Task<Viewport> GetViewportAsync() => _fake.GetViewportAsync();

        public Task<IAsyncDisposable> ObserveViewportAsync(Func<Viewport, Task> onChange) =>
            _fake.ObserveViewportAsync(onChange);

        public Task<IAsyncDisposable> ObserveBreakpointAsync(Func<Breakpoint, Task> onChange) =>
            _fake.ObserveBreakpointAsync(onChange);

        public Task<IAsyncDisposable> ObserveMediaQueryAsync(string query, Func<bool, Task> onChange) =>
            _fake.ObserveMediaQueryAsync(query, onChange);
    }

    [Fact]
    public async Task IconOnly_ShouldNameTheIconByItsWords_WhenSet()
    {
        var cut = RenderButton(parameters => parameters.Add(button => button.IconOnly, true)
            .Add(button => button.Labels,
                new CopyButtonLabels { Copy = "Copy the command", Copied = "Command copied" }));

        await cut.Tb().CopyButton("Copy the command").CopyAsync();

        Assert.Equal("Copy the command", cut.Find("button").GetAttribute("aria-label"));
        Assert.Equal(["Command copied"], Announcer.Polite);
    }

    [Fact]
    public void Render_ShouldBeOff_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderButton();

        Assert.True(cut.Find("button").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Telemetry_ShouldCountCopies_WhenNamed()
    {
        var meters = Services.GetRequiredService<IMeterFactory>();
        using var used = new MetricCollector<long>(meters, "Trailblazor", "trailblazor.control.used");
        var cut = RenderButton(parameters => parameters.Add(button => button.TelemetryName, "install-command"));

        await cut.Tb().CopyButton().CopyAsync();

        var use = Assert.Single(used.GetMeasurementSnapshot());
        Assert.Equal(("copy", "install-command"),
            ((string?)use.Tags["trailblazor.action"], (string?)use.Tags["trailblazor.telemetry_name"]));
    }

    [Fact]
    public async Task Telemetry_ShouldCountAFailureAndNoUse_WhenTheBrowserRefusesTheCopy()
    {
        Browser.CanCopy = false;
        using var telemetry = this.CollectTelemetry();
        var cut = RenderButton(parameters => parameters.Add(button => button.TelemetryName, "install-command"));

        await cut.Tb().CopyButton().CopyAsync();

        var failed = Assert.Single(telemetry.Failed("install-command"));
        Assert.Equal(("copy", "TbCopyButton"), (failed.Action, failed.Component));
        Assert.Empty(telemetry.Used("install-command"));
    }

    [Fact]
    public async Task Copyable_ShouldCopyTheFieldsText_WhenTheTextFieldsButtonIsPressed()
    {
        var cut = Render<TbTextField<string>>(parameters => parameters.Add(field => field.Label, "API key")
            .Add(field => field.Value, "tb_live_4f9a").Add(field => field.ReadOnly, true)
            .Add(field => field.Copyable, true));

        await cut.Tb().CopyButton().CopyAsync();

        Assert.Equal(["tb_live_4f9a"], Browser.Copied);
        // Screen readers hear the button with the field's label.
        var label = cut.Find("label").GetAttribute("id");
        Assert.Equal(label, cut.Find("[data-part=copy]").GetAttribute("aria-describedby"));
    }
}
