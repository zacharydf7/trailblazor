using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbHotkeyTests : BunitContext
{
    private int _presses;

    public TbHotkeyTests() => this.AddTrailblazor();

    [Fact]
    public async Task Press_ShouldCountThePressOnceOnPressHasFinished_WhenTheHandlerIsSlow()
    {
        var pressed = new TaskCompletionSource();
        var cut = Render<TbHotkey>(parameters => parameters.Add(hotkey => hotkey.Keys, "Mod+S")
            .Add(hotkey => hotkey.OnPress, () => pressed.Task));

        var pressing = cut.Find("[data-part=hotkey]").TriggerEventAsync("ontbhotkey", EventArgs.Empty);
        var pending = cut.Find("[data-part=hotkey]").GetAttribute("data-commits");
        await cut.InvokeAsync(pressed.SetResult);
        await pressing;

        Assert.Equal(("0", "1"), (pending, cut.Find("[data-part=hotkey]").GetAttribute("data-commits")));
    }

    [Fact]
    public void Render_ShouldDrawAHiddenMarkerAndStartTheScriptWithItsKeysAndScope_WhenGivenKeys()
    {
        Render<TbHotkey>(parameters => parameters.Add(hotkey => hotkey.Keys, "Mod+S")
            .Add(hotkey => hotkey.Scope, HotkeyScope.Parent));

        var call = Assert.Single(JSInterop.Invocations["attachHotkey"]);
        Assert.Equal(["Mod+S", "Parent"], call.Arguments.Skip(1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_ShouldMarkTheHotkeyForItsScript_WhenGivenIgnoreInTextFields(bool ignore)
    {
        var cut = Render<TbHotkey>(parameters => parameters.Add(hotkey => hotkey.Keys, "Mod+D")
            .Add(hotkey => hotkey.IgnoreInTextFields, ignore));

        Assert.Equal(ignore, cut.Find("[data-part=hotkey]").HasAttribute("data-ignore-in-text-fields"));
    }

    [Theory]
    [InlineData("Mod+", "can't read the keys")]
    [InlineData("Hyper+S", "can't read the keys")]
    [InlineData("g", "is a key people type")]
    [InlineData("Shift+?", "is a key people type")]
    [InlineData("Space", "is a key people type")]
    [InlineData("Mod+S Hyper+K", "can't read the keys \"Hyper+K\"")]
    [InlineData("Mod+S ?", "\"?\" is a key people type")]
    public void Render_ShouldThrow_WhenTheKeysCantBeReadOrAreACharacterKeyNotAllowed(string keys, string message)
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            Render<TbHotkey>(parameters => parameters.Add(hotkey => hotkey.Keys, keys)));

        Assert.Contains(message, error.Message);
    }

    [Theory]
    [InlineData("Escape")]
    [InlineData("Shift+Enter")]
    [InlineData("F2")]
    public void Render_ShouldAcceptANamedKeyWithoutLeave_WhenItIsntACharacterPeopleType(string keys)
    {
        var cut = Render<TbHotkey>(parameters => parameters.Add(hotkey => hotkey.Keys, keys));

        Assert.Equal(keys, cut.Find("[data-part=hotkey]").GetAttribute("data-keys"));
    }

    [Theory]
    [InlineData("Mod+S", true)]
    [InlineData("E Ctrl+E", true)]
    [InlineData("Ctrl + Shift + P", true)]
    [InlineData("", false)]
    [InlineData("Mod+", false)]
    [InlineData("Hyper+S", false)]
    public void ReadKeys_ShouldSayWhetherAHotkeyCanReadThem_WhenGivenKeys(string keys, bool valid)
    {
        Assert.Equal(valid, TbHotkey.ReadKeys(keys) is not null);
    }

    [Fact]
    public void ReadKeys_ShouldWriteEachChordOneWay_WhenGivenModifiersInAnyOrder()
    {
        Assert.Equal(["Mod+Shift+S", "Ctrl+Alt+P"], TbHotkey.ReadKeys("shift + mod+S Alt+ctrl+P"));
    }

    [Fact]
    public void Render_ShouldAcceptACharacterKey_WhenAllowed()
    {
        var cut = Render<TbHotkey>(parameters => parameters.Add(hotkey => hotkey.Keys, "?")
            .Add(hotkey => hotkey.AllowCharacterKey, true));

        Assert.Equal("?", cut.Find("[data-part=hotkey]").GetAttribute("data-keys"));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task Press_ShouldRunOnPressUnlessDisabled_WhenTheScriptReportsTheKeys(bool disabled, int expected)
    {
        var cut = RenderHotkey(disabled);

        await cut.Find("[data-part=hotkey]").TriggerEventAsync("ontbhotkey", EventArgs.Empty);

        Assert.Equal(expected, _presses);
        Assert.Equal(disabled, cut.Find("[data-part=hotkey]").HasAttribute("data-disabled"));
    }

    [Fact]
    public void Render_ShouldStartTheScriptAgain_WhenTheKeysChange()
    {
        var cut = RenderHotkey(false);

        cut.Render(parameters => parameters.Add(hotkey => hotkey.Keys, "Mod+Shift+S"));
        cut.Render(parameters => parameters.Add(hotkey => hotkey.Keys, "Mod+Shift+S"));

        Assert.Equal(["Mod+S", "Mod+Shift+S"], JSInterop.Invocations["attachHotkey"].Select(call => call.Arguments[1]));
    }

    [Fact]
    public async Task Driver_ShouldPressTheHotkeyOrThrow_WhenFoundByItsKeys()
    {
        var cut = RenderHotkey(false);

        await cut.Tb().Hotkey("Mod+S").PressAsync();
        cut.Render(parameters => parameters.Add(hotkey => hotkey.Disabled, true));

        Assert.Equal(1, _presses);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Hotkey("Mod+S").PressAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Hotkey("Mod+K").PressAsync());
    }

    [Fact]
    public void Help_ShouldListTheDescribedHotkeysThatFireByGroup_WhenOpen()
    {
        var cut = Render(builder =>
        {
            // A group's hotkey first, so the order shown isn't the order they came in.
            Hotkey(builder, 0, "Mod+B", "Bold", "Editing");
            Hotkey(builder, 10, "Mod+S", "Save", null);
            Hotkey(builder, 20, "Mod+I", null, "Editing");
            Hotkey(builder, 30, "Mod+P", "Print", null, disabled: true);
            builder.OpenComponent<TbHotkeysHelp>(40);
            builder.AddComponentParameter(41, nameof(TbHotkeysHelp.Open), true);
            builder.AddComponentParameter(42, nameof(TbHotkeysHelp.Keys), "?");
            builder.CloseComponent();
        });

        var groups = cut.FindAll("[data-part=group]");
        Assert.Equal(["General", "Editing"], groups.Select(group => group.QuerySelector("caption")!.TextContent));
        Assert.Equal(["Save", "Show keyboard shortcuts"], Descriptions(groups[0]));
        Assert.Equal(["Bold"], Descriptions(groups[1]));
        Assert.Contains("Keyboard shortcuts", cut.Markup);
    }

    [Fact]
    public void Help_ShouldKeepItsCloseButton_WhenTheAppTurnsItOffForItsDialogs()
    {
        Services.Configure<TrailblazorOptions>(options => options.Dialogs.CloseButton = false);

        var cut = Render<TbHotkeysHelp>(parameters => parameters.Add(help => help.Open, true));

        Assert.Single(cut.FindAll("dialog [data-part=close]"));
    }

    [Fact]
    public async Task Help_ShouldListAlternatesInOneRowAndEntriesThatNeverFire_WhenOpen()
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent<TbHotkey>(0);
            builder.AddComponentParameter(1, nameof(TbHotkey.Keys), "e  Ctrl + E");
            builder.AddComponentParameter(2, nameof(TbHotkey.AllowCharacterKey), true);
            builder.AddComponentParameter(3, nameof(TbHotkey.Description), "Edit");
            builder.AddComponentParameter(4, nameof(TbHotkey.OnPress),
                EventCallback.Factory.Create(this, () => _presses++));
            builder.CloseComponent();
            builder.OpenComponent<TbHotkeyEntry>(10);
            builder.AddComponentParameter(11, nameof(TbHotkeyEntry.Keys), "Ctrl+Wheel");
            builder.AddComponentParameter(12, nameof(TbHotkeyEntry.Description), "Zoom");
            builder.AddComponentParameter(13, nameof(TbHotkeyEntry.Group), "Map");
            builder.CloseComponent();
            builder.OpenComponent<TbHotkeysHelp>(20);
            builder.AddComponentParameter(21, nameof(TbHotkeysHelp.Open), true);
            builder.CloseComponent();
        });

        await cut.Tb().Hotkey("Ctrl+E").PressAsync();
        await cut.Tb().Hotkey("e  Ctrl + E").PressAsync();

        Assert.Equal([new HotkeyInfo("General", "e Ctrl+E", "Edit"), new HotkeyInfo("Map", "Ctrl+Wheel", "Zoom")],
            cut.Tb().HotkeysHelp().Hotkeys);
        Assert.Equal(["e Ctrl+E"], JSInterop.Invocations["attachHotkey"].Select(call => call.Arguments[1]));
        Assert.Equal(2, _presses);
        Assert.Contains(" or ", cut.Find("[data-part=row] .tb-hotkeys-help__keys").TextContent);
    }

    [Fact]
    public void Entry_ShouldThrow_WhenItsKeysCantBeRead()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbHotkeyEntry>(parameters => parameters
            .Add(entry => entry.Keys, "Ctrl+").Add(entry => entry.Description, "Zoom")));

        Assert.Contains("TbHotkeyEntry can't read the keys", error.Message);
    }

    [Theory]
    [InlineData(14, 2, false)]
    [InlineData(15, 2, true)]
    [InlineData(15, 1, false)]
    public void Help_ShouldOpenExtraLarge_WhenItListsManyHotkeysInSeveralGroups(int hotkeys, int groups, bool large)
    {
        RenderEntries(hotkeys, groups);

        var help = Render<TbHotkeysHelp>(parameters => parameters.Add(help => help.Open, true));

        Assert.Equal(large, help.Find("dialog").ClassList.Contains("tb-dialog--extralarge"));
    }

    [Fact]
    public void Help_ShouldKeepTheAppsDialogSize_WhenItIsAsLargeAlready()
    {
        Services.Configure<TrailblazorOptions>(options => options.Dialogs.Size = DialogSize.Full);
        RenderEntries(count: 15, groups: 2);

        var help = Render<TbHotkeysHelp>(parameters => parameters.Add(help => help.Open, true));

        Assert.False(help.Find("dialog").ClassList.Contains("tb-dialog--extralarge"));
    }

    private void RenderEntries(int count, int groups)
    {
        for (var entry = 0; entry < count; entry++)
        {
            Render<TbHotkeyEntry>(parameters => parameters.Add(row => row.Keys, $"Ctrl+Alt+{(char)('A' + entry)}")
                .Add(row => row.Description, $"Step {entry}").Add(row => row.Group, $"Group {entry % groups}"));
        }
    }

    [Fact]
    public void TelemetryName_ShouldCountTheHelpShownAsADialog_WhenGiven()
    {
        using var shown = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.shown");

        Render<TbHotkeysHelp>(parameters => parameters.Add(help => help.Open, true)
            .Add(help => help.TelemetryName, "shortcut-help"));

        Assert.Equal(["shortcut-help"],
            shown.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.telemetry_name"]));
    }

    [Fact]
    public async Task Help_ShouldOpenAndClose_WhenItsOwnHotkeyIsPressed()
    {
        var changes = new List<bool>();
        var cut = Render<TbHotkeysHelp>(parameters => parameters.Add(help => help.Keys, "?")
            .Add(help => help.OpenChanged, open => changes.Add(open)));

        await cut.Tb().Hotkey("?").PressAsync();
        Assert.NotEmpty(cut.FindAll("[data-part=group]"));
        // The open dialog has its own hotkey for the same keys, as the page's don't fire under it.
        await cut.FindAll("[data-part=hotkey][data-keys='?']")[^1].TriggerEventAsync("ontbhotkey", EventArgs.Empty);

        Assert.Equal([true, false], changes);
    }

    [Fact]
    public async Task DialogDriver_ShouldCloseTheHotkeysHelp_WhenCanceled()
    {
        var changes = new List<bool>();
        var cut = Render<TbHotkeysHelp>(parameters => parameters.Add(help => help.Open, true)
            .Add(help => help.OpenChanged, open => changes.Add(open)));

        await cut.Tb().Dialog("Keyboard shortcuts").CancelAsync();

        Assert.Equal([false], changes);
    }

    private IRenderedComponent<TbHotkey> RenderHotkey(bool disabled) => Render<TbHotkey>(parameters => parameters
        .Add(hotkey => hotkey.Keys, "Mod+S").Add(hotkey => hotkey.Disabled, disabled)
        .Add(hotkey => hotkey.OnPress, () => _presses++));

    private static void Hotkey(RenderTreeBuilder builder, int sequence, string keys, string? description, string? group,
        bool disabled = false)
    {
        builder.OpenComponent<TbHotkey>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbHotkey.Keys), keys);
        builder.AddComponentParameter(sequence + 2, nameof(TbHotkey.Description), description);
        builder.AddComponentParameter(sequence + 3, nameof(TbHotkey.Group), group);
        builder.AddComponentParameter(sequence + 4, nameof(TbHotkey.Disabled), disabled);
        builder.CloseComponent();
    }

    private static IEnumerable<string> Descriptions(AngleSharp.Dom.IElement group) =>
        group.QuerySelectorAll("[data-part=row] td:last-child").Select(cell => cell.TextContent.Trim());
}
