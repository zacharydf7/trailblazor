using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbToolbarTests : BunitContext
{
    private static readonly Icon Square = new("<path d=\"M4 4h16v16H4z\" />");

    public TbToolbarTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldBeANamedToolbarWithAnOrientation_WhenCalled()
    {
        var cut = RenderToolbar(vertical: true);

        var toolbar = cut.Find("[role=toolbar]");
        Assert.Equal("Notes", toolbar.GetAttribute("aria-label"));
        Assert.Equal("vertical", toolbar.GetAttribute("aria-orientation"));
        Assert.Empty(cut.FindAll("[data-part=overflow]"));
    }

    [Fact]
    public void Render_ShouldNameAnIconButtonByItsAriaLabel_WhenItHasAnIcon()
    {
        var cut = RenderToolbar();

        var add = cut.Find("button[aria-label='Add a note']");
        Assert.Contains("tb-icon-button", add.ClassList);
        Assert.Equal("Add a note", cut.Find("[role=tooltip]").TextContent);
        Assert.Equal("Delete note", cut.Find("button.tb-button--text:not(.tb-icon-button)").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldDrawASeparatorAcrossTheToolbarsDirection_WhenGivenOne()
    {
        var row = Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Notes")
            .AddChildContent<TbToolbarSeparator>());
        var column = Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Notes")
            .Add(toolbar => toolbar.Vertical, true).AddChildContent<TbToolbarSeparator>());

        Assert.Equal("vertical", row.Find("[role=separator]").GetAttribute("aria-orientation"));
        Assert.Equal("horizontal", column.Find("[role=separator]").GetAttribute("aria-orientation"));
        Assert.NotNull(row.Find("[role=separator]").GetAttribute("data-toolbar-item"));
    }

    [Fact]
    public async Task Overflow_ShouldTurnSeparatorsIntoMenuLinesBetweenItems_WhenTheyMoveWithTheButtons()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/toolbar.js");
        module.SetupModule("attachToolbar", _ => true);
        var cut = Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Notes")
            .AddChildContent<TbToolbarSeparator>()
            .AddChildContent<TbToolbarButton>(button => button.Add(b => b.Label, "Bold"))
            .AddChildContent<TbToolbarSeparator>().AddChildContent<TbToolbarSeparator>()
            .AddChildContent<TbToolbarButton>(button => button.Add(b => b.Label, "Link"))
            .AddChildContent<TbToolbarSeparator>());
        var overflow =
            (DotNetObjectReference<ToolbarOverflow>)module.Invocations["attachToolbar"].Single().Arguments[2]!;
        var moved = cut.FindAll("[data-toolbar-item]").Select(item => item.GetAttribute("data-toolbar-item")!).ToArray();

        await cut.InvokeAsync(() => overflow.Value.OnOverflow(moved));

        // The leading, trailing and doubled separators would draw lines at the menu's edges or twice.
        var menu = cut.Find("[role=menu]").Children.Select(item => item.GetAttribute("role")).ToList();
        Assert.Equal(["menuitem", "separator", "menuitem"], menu);
    }

    [Fact]
    public async Task Overflow_ShouldListTheMovedButtonsInTheMenu_WhenTheBrowserReportsThem()
    {
        var clicks = new List<string>();
        var module = JSInterop.SetupModule("./_content/Trailblazor/toolbar.js");
        module.SetupModule("attachToolbar", _ => true);
        var cut = RenderToolbar(onClick: clicks.Add);
        var overflow =
            (DotNetObjectReference<ToolbarOverflow>)module.Invocations["attachToolbar"].Single().Arguments[2]!;
        var delete = cut.Find("button.tb-button--text:not(.tb-icon-button)").GetAttribute("data-toolbar-item")!;

        await cut.InvokeAsync(() => overflow.Value.OnOverflow([delete]));
        cut.Find("[role=menuitem]").Click();

        Assert.Equal("Delete note", cut.Find("[role=menuitem]").TextContent.Trim());
        Assert.Equal(["Delete note"], clicks);
    }

    [Fact]
    public async Task Overflow_ShouldFollowAMovedButtonsText_WhenTheButtonRendersOnItsOwn()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/toolbar.js");
        module.SetupModule("attachToolbar", _ => true);
        var cut = Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Notes")
            .Add(toolbar => toolbar.ChildContent, builder =>
            {
                builder.OpenComponent<RenamingButton>(0);
                builder.CloseComponent();
            }));
        var overflow =
            (DotNetObjectReference<ToolbarOverflow>)module.Invocations["attachToolbar"].Single().Arguments[2]!;
        await cut.InvokeAsync(() => overflow.Value.OnOverflow([cut.Find("button").GetAttribute("data-toolbar-item")!]));

        await cut.InvokeAsync(() => cut.FindComponent<RenamingButton>().Instance.Rename("Add a trail note"));

        Assert.Equal("Add a trail note", cut.Find("[role=menuitem]").TextContent.Trim());
    }

    [Fact]
    public async Task Overflow_ShouldGiveTheMenuItemsTheButtonsIconsAndStateInTheOrderReported_WhenButtonsMove()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/toolbar.js");
        module.SetupModule("attachToolbar", _ => true);
        var cut = Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Notes")
            .Add(toolbar => toolbar.ChildContent, builder =>
            {
                AddButton(builder, 0, "Add a note", Square, null);
                builder.OpenComponent<TbToolbarButton>(10);
                builder.AddAttribute(11, nameof(TbToolbarButton.Label), "Delete note");
                builder.AddAttribute(12, nameof(TbToolbarButton.Disabled), true);
                builder.CloseComponent();
            }));
        var overflow =
            (DotNetObjectReference<ToolbarOverflow>)module.Invocations["attachToolbar"].Single().Arguments[2]!;
        var ids = cut.FindAll("[data-toolbar-item]").Select(item => item.GetAttribute("data-toolbar-item")!).ToArray();

        await cut.InvokeAsync(() => overflow.Value.OnOverflow(ids));

        var items = cut.FindAll("[role=menuitem]");
        Assert.Equal(["Add a note", "Delete note"], items.Select(item => item.TextContent.Trim()));
        Assert.NotEmpty(items[0].QuerySelectorAll("svg"));
        Assert.Equal("true", items[1].GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task Tone_ShouldColorTheButtonAndItsMenuItem_WhenSet()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/toolbar.js");
        module.SetupModule("attachToolbar", _ => true);
        var cut = Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Notes")
            .AddChildContent<TbToolbarButton>(button => button.Add(b => b.Label, "Delete note")
                .Add(b => b.Tone, Tone.Danger))
            .AddChildContent<TbToolbarButton>(button => button.Add(b => b.AriaLabel, "Discard")
                .Add(b => b.Icon, Square).Add(b => b.Tone, Tone.Danger))
            .AddChildContent<TbToolbarButton>(button => button.Add(b => b.Label, "Add a note")));
        var overflow =
            (DotNetObjectReference<ToolbarOverflow>)module.Invocations["attachToolbar"].Single().Arguments[2]!;
        Assert.Equal([true, true, false], cut.FindComponents<TbToolbarButton>()
            .Select(button => button.Find("button").ClassList.Contains("tb-button--danger")));
        var ids = cut.FindAll("[data-toolbar-item]").Select(item => item.GetAttribute("data-toolbar-item")!).ToArray();

        await cut.InvokeAsync(() => overflow.Value.OnOverflow(ids));

        Assert.Equal([true, true, false],
            cut.FindAll("[role=menuitem]").Select(item => item.ClassList.Contains("tb-menu__item--danger")));
    }

    [Theory]
    [InlineData(false, "tb-button--primary")]
    [InlineData(true, "tb-button--neutral")]
    public void Tone_ShouldGoBackToTheButtonsUsualOne_WhenCleared(bool icon, string usual)
    {
        var cut = Render<TbToolbarButton>(parameters => parameters.Add(button => button.Label, "Delete")
            .Add(button => button.AriaLabel, "Delete").Add(button => button.Icon, icon ? Square : null)
            .Add(button => button.Tone, Tone.Danger));
        Assert.Contains("tb-button--danger", cut.Find("button").ClassList);

        cut.Render(parameters => parameters.Add(button => button.Tone, null));

        Assert.Contains(usual, cut.Find("button").ClassList);
        Assert.DoesNotContain("tb-button--danger", cut.Find("button").ClassList);
    }

    [Fact]
    public void Tone_ShouldTakeThePlaceOfTheGroups_WhenTheButtonHasItsOwn()
    {
        var cut = Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Notes")
            .AddChildContent<TbButtonGroup>(group => group.AddUnmatched("aria-label", "Edit")
                .Add(g => g.Tone, Tone.Primary)
                .AddChildContent<TbToolbarButton>(button => button.Add(b => b.Label, "Add"))
                .AddChildContent<TbToolbarButton>(button => button.Add(b => b.Label, "Delete")
                    .Add(b => b.Tone, Tone.Danger))));

        var classes = cut.FindAll("[data-toolbar-item]").Select(item => item.ClassList).ToList();
        Assert.Contains("tb-button--primary", classes[0]);
        Assert.Contains("tb-button--danger", classes[1]);
    }

    [Fact]
    public void Render_ShouldShowTheKeysAndDescriptionInTheTooltipAndTellScreenReaders_WhenAButtonHasThem()
    {
        var cut = Render<TbToolbarButton>(parameters => parameters.Add(button => button.Icon, Square)
            .Add(button => button.AriaLabel, "Pen").Add(button => button.Description, "Draws freehand lines.")
            .Add(button => button.Shortcut, "Mod+P"));

        var button = cut.Find("button");
        var tooltip = cut.Find("[role=tooltip]");
        var lines = tooltip.QuerySelectorAll(".tb-tooltip__line");
        // Mod's keycap holds both Ctrl and ⌘, and CSS shows the one for the device.
        Assert.Equal(("true", "Ctrl⌘+P", "Draws freehand lines."), (tooltip.GetAttribute("aria-hidden"),
            string.Join("+", lines[0].QuerySelectorAll("[data-part=key]").Select(key => key.TextContent.Trim())),
            lines[1].TextContent));
        Assert.Equal("Control+P Meta+P", button.GetAttribute("aria-keyshortcuts"));
        Assert.Equal("Draws freehand lines.", cut.Find($"#{button.GetAttribute("aria-describedby")}").TextContent);
    }

    [Fact]
    public void Render_ShouldPutTheReasonInTheDescriptionsPlace_WhenTheButtonIsOffWithAReason()
    {
        var cut = Render<TbToolbarButton>(parameters => parameters.Add(button => button.Label, "Undo")
            .Add(button => button.Description, "Takes back the last change.").Add(button => button.Disabled, true)
            .Add(button => button.DisabledReason, "Nothing to undo yet."));

        var lines = cut.FindAll("[role=tooltip] .tb-tooltip__line");
        Assert.Equal(["Undo", "Nothing to undo yet."], lines.Select(line => line.TextContent.Trim()));
        Assert.Single(cut.FindAll("[role=tooltip]"));
        Assert.Empty(cut.FindAll("[data-part=description]"));
        Assert.Equal("Nothing to undo yet.",
            cut.Find($"#{cut.Find("button").GetAttribute("aria-describedby")}").TextContent);
    }

    [Fact]
    public void Render_ShouldShowATextButtonsTooltip_WhenItHasADescriptionOrKeys()
    {
        var plain = Render<TbToolbarButton>(parameters => parameters.Add(button => button.Label, "Undo"));
        var described = Render<TbToolbarButton>(parameters => parameters.Add(button => button.Label, "Undo")
            .Add(button => button.Shortcut, "Mod+Z").Add(button => button.AdditionalAttributes,
                new Dictionary<string, object> { ["aria-keyshortcuts"] = "F2" }));
        var explained = Render<TbToolbarButton>(parameters => parameters.Add(button => button.Label, "Undo")
            .Add(button => button.Description, "Takes back the last change."));

        Assert.Empty(plain.FindAll("[role=tooltip]"));
        Assert.Equal("Takes back the last change.", explained.Find("[role=tooltip] .tb-tooltip__line + *").TextContent);
        Assert.NotNull(described.Find(".tb-tooltip-anchor[data-toolbar-item] [role=tooltip]"));
        Assert.Equal("F2 Control+Z Meta+Z", described.Find("button").GetAttribute("aria-keyshortcuts"));
        Assert.Null(described.Find("button").GetAttribute("aria-describedby"));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Button_ShouldTurnOnAndOff_WhenItIsAToggle(bool icon, bool described)
    {
        var cut = RenderToggle(icon, described, startOn: true);

        Assert.True(cut.Tb().Button("Huts").IsPressed);
        await cut.Tb().Toolbar("Map").ClickAsync("Huts");
        Assert.False(cut.Tb().Button("Huts").IsPressed);
        await cut.Tb().Toolbar("Map").ClickAsync("Huts");

        Assert.Equal(["off", "clicked", "on", "clicked"], cut.FindComponent<HutsToggle>().Instance.Raised);
    }

    [Fact]
    public async Task Overflow_ShouldTurnAToggleIntoACheckboxItem_WhenItMoves()
    {
        var cut = await RenderMovedToggleAsync(startOn: true);

        var item = cut.Find("[role=menuitemcheckbox]");
        Assert.Equal(("true", "Huts", "Alt+H"), (item.GetAttribute("aria-checked"),
            item.QuerySelector("[data-part=label]")!.TextContent.Trim(), item.GetAttribute("aria-keyshortcuts")));
        Assert.Equal("Marks where to sleep", cut.Find($"#{item.GetAttribute("aria-describedby")}").TextContent);
        Assert.NotNull(item.QuerySelector("[data-part=shortcut]"));
        Assert.Empty(cut.FindAll("[role=menuitem]"));
    }

    [Fact]
    public async Task Overflow_ShouldTurnTheToggleOnAndRunItsHandlers_WhenItsItemIsChosen()
    {
        var cut = await RenderMovedToggleAsync();

        await cut.Find("[role=menuitemcheckbox]").ClickAsync(new());

        Assert.Equal(["on", "clicked"], cut.FindComponent<HutsToggle>().Instance.Raised);
        Assert.Equal("true", cut.Find("[role=menuitemcheckbox]").GetAttribute("aria-checked"));
        Assert.Equal("true", cut.Find("[data-toolbar-item] button").GetAttribute("aria-pressed"));
    }

    private IRenderedComponent<TbToolbar> RenderToggle(bool icon, bool described, bool startOn = false) =>
        Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Map")
            .AddChildContent<HutsToggle>(toggle => toggle.Add(huts => huts.IconOnly, icon)
                .Add(huts => huts.Described, described).Add(huts => huts.StartOn, startOn)));

    private async Task<IRenderedComponent<TbToolbar>> RenderMovedToggleAsync(bool startOn = false)
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/toolbar.js");
        module.SetupModule("attachToolbar", _ => true);
        var cut = RenderToggle(icon: false, described: true, startOn);
        var overflow =
            (DotNetObjectReference<ToolbarOverflow>)module.Invocations["attachToolbar"].Single().Arguments[2]!;
        await cut.InvokeAsync(() =>
            overflow.Value.OnOverflow([cut.Find("[data-toolbar-item]").GetAttribute("data-toolbar-item")!]));
        return cut;
    }

    private sealed class HutsToggle : ComponentBase
    {
        private bool _on;

        [Parameter]
        public bool IconOnly { get; set; }

        [Parameter]
        public bool Described { get; set; }

        [Parameter]
        public bool StartOn { get; set; }

        public List<string> Raised { get; } = [];

        protected override void OnInitialized() => _on = StartOn;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbToolbarButton>(0);
            builder.AddComponentParameter(1, IconOnly ? nameof(TbToolbarButton.AriaLabel)
                : nameof(TbToolbarButton.Label), "Huts");
            builder.AddComponentParameter(2, nameof(TbToolbarButton.Icon), IconOnly ? Square : (Icon?)null);
            builder.AddComponentParameter(3, nameof(TbToolbarButton.Description),
                Described ? "Marks where to sleep" : null);
            builder.AddComponentParameter(4, nameof(TbToolbarButton.Shortcut), Described ? "Alt+H" : null);
            builder.AddComponentParameter(5, nameof(TbToolbarButton.Pressed), _on);
            builder.AddComponentParameter(6, nameof(TbToolbarButton.PressedChanged),
                EventCallback.Factory.Create<bool>(this, on =>
                {
                    _on = on;
                    Raised.Add(on ? "on" : "off");
                }));
            builder.AddComponentParameter(7, nameof(TbToolbarButton.OnClick),
                EventCallback.Factory.Create<MouseEventArgs>(this, () => Raised.Add("clicked")));
            builder.CloseComponent();
        }
    }

    [Fact]
    public async Task Overflow_ShouldCarryTheDescriptionAndKeysOver_WhenAButtonMoves()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/toolbar.js");
        module.SetupModule("attachToolbar", _ => true);
        var cut = Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Drawing")
            .Add(toolbar => toolbar.ChildContent, builder =>
            {
                builder.OpenComponent<TbToolbarButton>(0);
                builder.AddAttribute(1, nameof(TbToolbarButton.Label), "Pen");
                builder.AddAttribute(2, nameof(TbToolbarButton.Description), "Draws freehand lines.");
                builder.AddAttribute(3, nameof(TbToolbarButton.Shortcut), "P");
                builder.CloseComponent();
            }));
        var overflow =
            (DotNetObjectReference<ToolbarOverflow>)module.Invocations["attachToolbar"].Single().Arguments[2]!;
        var id = cut.Find("[data-toolbar-item]").GetAttribute("data-toolbar-item")!;

        await cut.InvokeAsync(() => overflow.Value.OnOverflow([id]));

        var item = cut.Find("[role=menuitem]");
        Assert.Equal(("Draws freehand lines.", "P"), (item.QuerySelector("[data-part=description]")!.TextContent,
            item.GetAttribute("aria-keyshortcuts")));
    }

    [Fact]
    public void Render_ShouldThrow_WhenAButtonsShortcutCantBeRead()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbToolbarButton>(parameters => parameters
            .Add(button => button.Label, "Pen").Add(button => button.Shortcut, "Mod+")));

        Assert.Contains("can't read the shortcut", error.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheToolbarHasNoAriaLabel()
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbToolbar>(parameters => parameters
            .Add(toolbar => toolbar.AriaLabel, " ")));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Render_ShouldThrow_WhenAToolbarButtonHasNoLabel(string text)
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbToolbarButton>(parameters => parameters
            .Add(button => button.Label, text)));
    }

    [Fact]
    public void Render_ShouldThrow_WhenAnIconToolbarButtonHasALabelButNoAriaLabel()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbToolbarButton>(parameters => parameters
            .Add(button => button.Icon, Square).Add(button => button.Label, "Add a note")));

        Assert.Contains("AriaLabel", error.Message);
    }

    [Theory]
    [InlineData(Size.Small, "tb-button--small")]
    [InlineData(Size.Large, "tb-button--large")]
    public void Render_ShouldSizeItsButtonsAndOverflowButton_WhenGivenASize(Size size, string modifier)
    {
        var cut = RenderToolbar();

        cut.Render(parameters => parameters.Add(toolbar => toolbar.Size, size));

        var buttons = cut.FindAll("[role=toolbar] button");
        Assert.Equal(3, buttons.Count);
        Assert.All(buttons, button => Assert.Contains(modifier, button.ClassList));
    }

    [Fact]
    public void Render_ShouldResizeATextOnlyButton_WhenTheToolbarsSizeChanges()
    {
        var cut = Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Notes")
            .Add(toolbar => toolbar.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbToolbarButton>(0);
                builder.AddAttribute(1, nameof(TbToolbarButton.Label), "Delete note");
                builder.CloseComponent();
            })));

        cut.Render(parameters => parameters.Add(toolbar => toolbar.Size, Size.Small));

        Assert.Contains("tb-button--small", cut.Find("button[data-toolbar-item]").ClassList);
    }

    [Fact]
    public void Render_ShouldKeepAButtonsOwnSize_WhenTheToolbarHasAnother()
    {
        var cut = Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Notes")
            .Add(toolbar => toolbar.Size, Size.Small)
            .Add(toolbar => toolbar.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbToolbarButton>(0);
                builder.AddAttribute(1, nameof(TbToolbarButton.Label), "Delete note");
                builder.AddAttribute(2, nameof(TbToolbarButton.Size), Size.Large);
                builder.CloseComponent();
            })));

        Assert.Contains("tb-button--large", cut.Find("button[data-toolbar-item]").ClassList);
    }

    private IRenderedComponent<TbToolbar> RenderToolbar(bool vertical = false, Action<string>? onClick = null) =>
        Render<TbToolbar>(parameters => parameters.Add(toolbar => toolbar.AriaLabel, "Notes")
            .Add(toolbar => toolbar.Vertical, vertical)
            .Add(toolbar => toolbar.ChildContent, Buttons(onClick)));

    private RenderFragment Buttons(Action<string>? onClick) => builder =>
    {
        AddButton(builder, 0, "Add a note", Square, onClick);
        AddButton(builder, 10, "Delete note", null, onClick);
    };

    private void AddButton(RenderTreeBuilder builder, int sequence, string text, Icon? icon, Action<string>? onClick)
    {
        builder.OpenComponent<TbToolbarButton>(sequence);
        var name = icon is null ? nameof(TbToolbarButton.Label) : nameof(TbToolbarButton.AriaLabel);
        builder.AddAttribute(sequence + 1, name, text);
        builder.AddAttribute(sequence + 2, nameof(TbToolbarButton.Icon), icon);
        builder.AddAttribute(sequence + 3, nameof(TbToolbarButton.OnClick),
            EventCallback.Factory.Create<MouseEventArgs>(this, () => onClick?.Invoke(text)));
        builder.CloseComponent();
    }

    // A button that re-renders without its toolbar, as one inside a component of its own does.
    private sealed class RenamingButton : ComponentBase
    {
        private string _text = "Add a note";

        public void Rename(string text)
        {
            _text = text;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbToolbarButton>(0);
            builder.AddAttribute(1, nameof(TbToolbarButton.Label), _text);
            builder.CloseComponent();
        }
    }

    [Fact]
    public async Task Vertical_ShouldAttachAgainWithoutAndThenWithOverflow_WhenItTurnsOnAndOff()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/toolbar.js");
        module.SetupModule("attachToolbar", _ => true).Mode = JSRuntimeMode.Loose;
        var cut = RenderToolbar();
        var overflow =
            (DotNetObjectReference<ToolbarOverflow>)module.Invocations["attachToolbar"].Single().Arguments[2]!;
        var delete = cut.Find("button.tb-button--text:not(.tb-icon-button)").GetAttribute("data-toolbar-item")!;
        await cut.InvokeAsync(() => overflow.Value.OnOverflow([delete]));
        Assert.Single(cut.FindAll("[role=menuitem]"));

        cut.Render(parameters => parameters.Add(toolbar => toolbar.Vertical, true));
        cut.Render(parameters => parameters.Add(toolbar => toolbar.Vertical, false));

        var calls = module.Invocations["attachToolbar"];
        Assert.Equal(3, calls.Count);
        Assert.Null(calls[1].Arguments[1]);
        Assert.NotNull(calls[2].Arguments[1]);
        // The button the old script moved is back, so the new menu starts empty.
        Assert.Empty(cut.FindAll("[role=menuitem]"));
    }
}
