using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor.Tests.Components;

public class TbMenuTests : BunitContext
{
    private readonly BunitJSModuleInterop _handle;

    public TbMenuTests()
    {
        this.AddTrailblazor();
        _handle = JSInterop.SetupModule("./_content/Trailblazor/menu.js").SetupModule("createMenu", _ => true);
        _handle.SetupVoid("open").SetVoidResult();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldMarkTheTriggerStatic_WhenTheRendererIsntInteractive(bool interactive)
    {
        SetRendererInfo(new RendererInfo(interactive ? "Server" : "Static", interactive));

        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        Assert.Equal(!interactive, cut.Find("[data-part=trigger]").HasAttribute("data-static"));
    }

    [Fact]
    public async Task Items_ShouldCountTheirFinishedHandlersOnTheMenu_WhenChosen()
    {
        var checks = new List<bool>();
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.Add(i => i.OnClick, () => { }).AddChildContent("Rename"))
            .AddChildContent<TbMenuCheckboxItem>(item => item.Add(i => i.CheckedChanged, (bool on) => checks.Add(on))
                .AddChildContent("Wrap lines"))
            .AddChildContent<TbMenuRadioGroup<string>>(group => group.AddChildContent<TbMenuRadioItem<string>>(item =>
                item.Add(i => i.Value, "name").AddChildContent("Name"))));
        var before = cut.Find("[data-part=menu]").GetAttribute("data-commits");

        await cut.Find("[role=menuitem]").ClickAsync(new());
        await cut.Find("[role=menuitemcheckbox]").ClickAsync(new());
        await cut.Find("[role=menuitemradio]").ClickAsync(new());

        Assert.Equal(("0", "3"), (before, cut.Find("[data-part=menu]").GetAttribute("data-commits")));
    }

    [Fact]
    public async Task Item_ShouldDescribeItselfAndShowItsShortcut_WhenGivenADescriptionAndAShortcut()
    {
        var saves = 0;
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "File")
            .AddChildContent<TbMenuItem>(item => item.Add(i => i.Description, "Keeps a copy on this device")
                .Add(i => i.Shortcut, "Mod+S").Add(i => i.OnClick, () => saves++)
                .AddUnmatched("aria-describedby", "trip-hint").AddChildContent("Save")));
        var item = cut.Find("[role=menuitem]");
        var description = cut.Find("[data-part=description]");

        await cut.Tb().Menu("File").ChooseAsync("Save");

        // The description and keycaps are hidden from the item's name, which stays "Save".
        Assert.Equal($"trip-hint {description.Id}", item.GetAttribute("aria-describedby"));
        Assert.Equal(("true", "Keeps a copy on this device"), (description.GetAttribute("aria-hidden"),
            description.TextContent));
        Assert.Equal("Control+S Meta+S", item.GetAttribute("aria-keyshortcuts"));
        Assert.Equal("true", cut.Find("[data-part=shortcut]").GetAttribute("aria-hidden"));
        Assert.Single(cut.FindAll("[data-part=shortcut] kbd.tb-kbd"));
        Assert.Equal(1, saves);
    }

    [Fact]
    public void Driver_ShouldReadWhetherAnItemIsChecked_WhenItIsInASubmenuOfAClosedMenu()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "View")
            .AddChildContent<TbMenuCheckboxItem>(item => item.Add(i => i.Checked, true).AddChildContent("Map"))
            .AddChildContent<TbMenuCheckboxItem>(item => item.Add(i => i.Checked, true).AddChildContent("Huts"))
            .AddChildContent<TbSubMenu>(submenu => submenu.Add(s => s.Label, "Layers")
                .AddChildContent<TbMenuCheckboxItem>(item => item.Add(i => i.Checked, true).AddChildContent("Trails"))
                .AddChildContent<TbMenuCheckboxItem>(item => item.AddChildContent("Huts"))));
        var view = cut.Tb().Menu("View");

        Assert.Equal((false, true, true, false, true), (view.IsOpen, view.IsChecked("Map"),
            view.IsChecked("Layers", "Trails"), view.IsChecked("Layers", "Huts"), view.IsChecked("Huts")));
        Assert.Throws<InvalidOperationException>(() => view.IsChecked("Trails"));
    }

    [Fact]
    public void Driver_ShouldReadWhetherAnItemIsDisabled_WhenItIsInASubmenuOfAClosedMenu()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Trip")
            .AddChildContent<TbMenuItem>(item => item.Add(i => i.Disabled, true).AddChildContent("Archive"))
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename"))
            .AddChildContent<TbSubMenu>(submenu => submenu.Add(s => s.Label, "Export")
                .AddChildContent<TbMenuCheckboxItem>(item => item.Add(i => i.Disabled, true).AddChildContent("PDF"))
                .AddChildContent<TbMenuItem>(item => item.AddChildContent("CSV"))));
        var trip = cut.Tb().Menu("Trip");

        Assert.Equal((true, false, false, true, false), (trip.IsDisabled("Archive"), trip.IsDisabled("Rename"),
            trip.IsDisabled("Export"), trip.IsDisabled("Export", "PDF"), trip.IsDisabled("Export", "CSV")));
        Assert.Throws<InvalidOperationException>(() => trip.IsDisabled("PDF"));
    }

    [Fact]
    public async Task SubMenu_ShouldStayClosedAndSayWhy_WhenDisabledWithAReason()
    {
        var exported = false;
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Trip")
            .AddChildContent<TbSubMenu>(submenu => submenu.Add(s => s.Label, "Export").Add(s => s.Disabled, true)
                .Add(s => s.Description, "As PDF or CSV").Add(s => s.DisabledReason, "Save the trip first.")
                .AddChildContent<TbMenuItem>(item => item.Add(i => i.OnClick, () => exported = true)
                    .AddChildContent("CSV"))));
        var trip = cut.Tb().Menu("Trip");

        var item = cut.Find("[data-part=submenu-trigger]");
        Assert.Equal("true", item.GetAttribute("aria-disabled"));
        Assert.False(item.HasAttribute("popovertarget"));
        Assert.Equal("Save the trip first.", cut.Find($"[id='{item.GetAttribute("aria-describedby")}']").TextContent);
        Assert.True(trip.IsDisabled("Export"));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => trip.ChooseAsync("Export", "CSV"));
        Assert.Equal("The menu item \"Export\" is disabled.", error.Message);
        Assert.False(exported);
    }

    [Fact]
    public void SubMenu_ShouldShowItsDescriptionAndOpen_WhenItIsOn()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Trip")
            .AddChildContent<TbSubMenu>(submenu => submenu.Add(s => s.Label, "Export")
                .Add(s => s.Description, "As PDF or CSV").Add(s => s.DisabledReason, "Save the trip first.")));

        var item = cut.Find("[data-part=submenu-trigger]");
        Assert.Equal("As PDF or CSV", cut.Find($"[id='{item.GetAttribute("aria-describedby")}']").TextContent);
        Assert.Equal(item.GetAttribute("aria-controls"), item.GetAttribute("popovertarget"));
        Assert.False(item.HasAttribute("aria-disabled"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldTellTheScriptToKeepTheMenuOpen_WhenTheItemHasKeepOpen(bool keepOpen)
    {
        var cut = Render<TbMenuItem>(parameters => parameters.Add(item => item.KeepOpen, keepOpen)
            .AddChildContent("Zoom in"));

        Assert.Equal(keepOpen, cut.Find("button").HasAttribute("data-keep-open"));
    }

    [Fact]
    public void Driver_ShouldReadAnItemsTone_WhenItHasOneOrNone()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Trip")
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename"))
            .AddChildContent<TbSubMenu>(submenu => submenu.Add(s => s.Label, "Remove")
                .AddChildContent<TbMenuItem>(item => item.Add(i => i.Tone, Tone.Danger).AddChildContent("Delete"))));
        var trip = cut.Tb().Menu("Trip");

        Assert.Equal((null, Tone.Danger), (trip.Tone("Rename"), trip.Tone("Remove", "Delete")));
    }

    [Theory]
    [InlineData("ctrl+shift+K", "Control+Shift+K")]
    [InlineData("alt+META+Delete", "Alt+Meta+Delete")]
    [InlineData("mod+alt+S", "Control+Alt+S Meta+Alt+S")]
    public void Item_ShouldNameTheModifiersAsAriaDoes_WhenGivenAShortcutInAnyCase(string shortcut, string expected)
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "File")
            .AddChildContent<TbMenuItem>(item => item.Add(i => i.Shortcut, shortcut).AddChildContent("Save")));

        Assert.Equal(expected, cut.Find("[role=menuitem]").GetAttribute("aria-keyshortcuts"));
    }

    [Fact]
    public void Item_ShouldThrow_WhenGivenAShortcutItCantRead()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbMenu>(parameters => parameters
            .Add(menu => menu.Label, "File")
            .AddChildContent<TbMenuItem>(item => item.Add(i => i.Shortcut, "S+Mod").AddChildContent("Save"))));

        Assert.Contains("can't read the shortcut \"S+Mod\"", error.Message);
    }

    [Fact]
    public void Item_ShouldLeaveTheConsumersDescriptionAlone_WhenItHasNoDescriptionOfItsOwn()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "File")
            .AddChildContent<TbMenuItem>(item => item.AddUnmatched("aria-describedby", "trip-hint")
                .AddUnmatched("aria-keyshortcuts", "F2").AddChildContent("Rename")));

        var item = cut.Find("[role=menuitem]");

        Assert.Equal(("trip-hint", "F2"),
            (item.GetAttribute("aria-describedby"), item.GetAttribute("aria-keyshortcuts")));
        Assert.Empty(cut.FindAll("[data-part=description], [data-part=shortcut]"));
    }

    [Fact]
    public void Render_ShouldAddPartClasses_WhenClassesAreSet()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.Classes, new MenuClasses
            {
                Trigger = "my-trigger", Menu = "my-menu", Item = "my-item", Icon = "my-icon", Label = "my-label",
                Chevron = "my-chevron", Indicator = "my-indicator", GroupLabel = "my-group-label",
            })
            .AddChildContent<TbMenuItem>(item => item.Add(i => i.Icon, BuiltInIcons.Plus).AddChildContent("Rename"))
            .AddChildContent<TbMenuGroup>(group => group.Add(g => g.Label, "View")
                .AddChildContent<TbMenuCheckboxItem>(item => item.AddChildContent("Wrap lines")))
            .AddChildContent<TbSubMenu>(submenu => submenu.Add(s => s.Label, "Sort").Add(s => s.Icon, BuiltInIcons.Plus)
                .AddChildContent<TbMenuRadioGroup<string>>(group => group.Add(g => g.Label, "By")
                    .AddChildContent<TbMenuRadioItem<string>>(item => item.Add(i => i.Value, "name")
                        .AddChildContent("Name")))));

        Assert.Contains("my-trigger", cut.Find("[data-part=trigger]").ClassList);
        AssertEachHas(cut, "[data-part=menu]", 2, "my-menu");
        AssertEachHas(cut, "[role^=menuitem]", 4, "my-item");
        AssertEachHas(cut, "[role=menu] [data-part=icon]", 2, "my-icon");
        AssertEachHas(cut, "[role=menu] [data-part=label]", 4, "my-label");
        AssertEachHas(cut, "[data-part=chevron]", 1, "my-chevron");
        AssertEachHas(cut, "[data-part=indicator]", 2, "my-indicator");
        AssertEachHas(cut, "[data-part=group-label]", 2, "my-group-label");
    }

    [Fact]
    public void Render_ShouldAddPartClasses_WhenTheTriggerIsAnIconAndAnItemALink()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Icon, BuiltInIcons.Plus)
            .Add(menu => menu.AriaLabel, "Actions")
            .Add(menu => menu.Classes, new MenuClasses { Trigger = "my-trigger", Item = "my-item" })
            .AddChildContent<TbMenuItem>(item => item.Add(i => i.Href, "/help").AddChildContent("Help")));

        Assert.Contains("my-trigger", cut.Find("[data-part=trigger]").ClassList);
        Assert.Contains("my-item", cut.Find("a[role=menuitem]").ClassList);
    }

    [Fact]
    public void Render_ShouldShowTheFontIconInTheItem_WhenGivenALigatureIcon()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.Add(i => i.Icon, Icon.FromLigature("edit", "material-symbols"))
                .AddChildContent("Rename")));

        var item = cut.Find("[role=menuitem]");
        Assert.Contains("tb-icon--small", item.QuerySelector("[data-part=icon]")!.ClassList);
        Assert.Equal("edit", item.QuerySelector("[data-part=glyph]")!.GetAttribute("data-ligature"));
        // Type-ahead reads the item's text, so the word mustn't be part of it.
        Assert.Equal("Rename", item.TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldShowTheIconBeforeTheLabel_WhenGivenBoth()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Export")
            .Add(menu => menu.Icon, BuiltInIcons.Plus)
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("CSV")));

        var trigger = cut.Find("[data-part=trigger]");
        Assert.Equal("Export", trigger.TextContent.Trim());
        Assert.NotNull(trigger.QuerySelector("[data-part=start] svg"));
        Assert.Null(trigger.GetAttribute("aria-label"));
    }

    [Fact]
    public void Render_ShouldColorTheTriggerByItsToneOrElseItsGroups_WhenATriggerToneIsSetOrLeftOut()
    {
        var cut = Render<TbButtonGroup>(parameters => parameters.Add(group => group.Tone, Tone.Success)
            .AddChildContent<TbMenu>(menu => menu.Add(m => m.Label, "Grouped"))
            .AddChildContent<TbMenu>(menu => menu.Add(m => m.Label, "Own").Add(m => m.Tone, Tone.Danger)));

        var triggers = cut.FindAll("[data-part=trigger]");
        Assert.Contains("tb-button--success", triggers[0].ClassList);
        Assert.Contains("tb-button--danger", triggers[1].ClassList);
    }

    [Fact]
    public void Render_ShouldKeepAnIconTriggerNeutral_WhenNoToneIsSet()
    {
        var plain = Render<TbMenu>(parameters => parameters.Add(menu => menu.Icon, BuiltInIcons.Close)
            .Add(menu => menu.AriaLabel, "More"));
        var toned = Render<TbMenu>(parameters => parameters.Add(menu => menu.Icon, BuiltInIcons.Close)
            .Add(menu => menu.AriaLabel, "Remove").Add(menu => menu.Tone, Tone.Danger));

        Assert.Contains("tb-button--neutral", plain.Find("[data-part=trigger]").ClassList);
        Assert.Contains("tb-button--danger", toned.Find("[data-part=trigger]").ClassList);
    }

    [Fact]
    public void Render_ShouldPutAnItemsEndContentAfterItsText_WhenGivenEnd()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Inbox")
                .Add(i => i.End, (RenderFragment)(end => end.AddContent(0, "12")))));

        var parts = cut.Find("[role=menuitem]").Children.Select(part => part.GetAttribute("data-part"));
        Assert.Equal(["label", "end"], parts);
        Assert.Equal("12", cut.Find("[role=menuitem] [data-part=end]").TextContent);
    }

    [Fact]
    public async Task ChooseAsync_ShouldFindAnItemByItsTextAndEnd_WhenTheItemHasEndContent()
    {
        var chosen = false;
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Delete")
                .Add(i => i.End, (RenderFragment)(end => end.AddContent(0, "3")))
                .Add(i => i.OnClick, () => chosen = true)));

        await cut.Tb().Menu("Actions").ChooseAsync("Delete 3");

        Assert.True(chosen);
    }

    private static void AssertEachHas(IRenderedComponent<TbMenu> cut, string selector, int count, string className)
    {
        var parts = cut.FindAll(selector);
        Assert.Equal(count, parts.Count);
        Assert.All(parts, part => Assert.Contains(className, part.ClassList));
    }

    [Fact]
    public void Render_ShouldPutAGivenIdOnACustomTriggerAndNameTheMenuByIt_WhenTheMenuHasOne()
    {
        var cut = Render<TbMenu>(parameters => parameters.AddUnmatched("id", "account")
            .Add(menu => menu.Trigger, trigger => builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddMultipleAttributes(1, trigger.Attributes);
                builder.AddContent(2, "RB");
                builder.CloseElement();
            })
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Sign out")));

        Assert.Equal("RB", Assert.Single(cut.FindAll("#account")).TextContent);
        Assert.Equal("account", cut.Find("[role=menu]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void AttachOnFirstUse_ShouldStartTheScriptOnlyOnceTheTriggerTakesFocus_WhenSet()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.AttachOnFirstUse, true)
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));
        Assert.Empty(JSInterop.Invocations["createMenu"]);
        var trigger = cut.Find("[data-part=trigger]");
        Assert.True(trigger.HasAttribute("data-attach-on-use"));
        Assert.Equal(2, trigger.Attributes.Count(attribute =>
            attribute.Name is "blazor:onfocus" or "blazor:onpointerenter"));

        trigger.Focus();

        Assert.Single(JSInterop.Invocations["createMenu"]);
        Assert.Empty(_handle.Invocations["open"]);
        Assert.False(cut.Find("[data-part=trigger]").HasAttribute("data-attach-on-use"));
        // The trigger listened for its first use only, so later focus and hovers stay in the browser.
        Assert.DoesNotContain(cut.Find("[data-part=trigger]").Attributes, attribute =>
            attribute.Name is "blazor:onfocus" or "blazor:onpointerenter");
    }

    [Fact]
    public void AttachOnFirstUse_ShouldStartTheScript_WhenThePointerReachesTheTrigger()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.AttachOnFirstUse, true)
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        cut.Find("[data-part=trigger]").PointerEnter();

        Assert.Single(JSInterop.Invocations["createMenu"]);
    }

    [Fact]
    public void AttachOnFirstUse_ShouldDrawOnlyTheTrigger_WhenNotUsedYet()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.AttachOnFirstUse, true)
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        Assert.Empty(cut.FindAll("[role=menu], [role=menuitem]"));
        var trigger = cut.Find("[data-part=trigger]");
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.False(trigger.HasAttribute("popovertarget"));
        Assert.False(trigger.HasAttribute("aria-controls"));

        trigger.PointerEnter();

        var menu = cut.Find("[role=menu]").Id;
        trigger = cut.Find("[data-part=trigger]");
        Assert.Equal((menu, menu), (trigger.GetAttribute("popovertarget"), trigger.GetAttribute("aria-controls")));
        Assert.False(trigger.HasAttribute("aria-expanded"));
        Assert.Equal("Rename", cut.Find("[role=menuitem]").TextContent.Trim());
    }

    [Fact]
    public void AttachOnFirstUse_ShouldDrawTheMenuAtOnce_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.AttachOnFirstUse, true)
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        Assert.Equal(cut.Find("[role=menu]").Id, cut.Find("[data-part=trigger]").GetAttribute("popovertarget"));
    }

    [Fact]
    public void AttachOnFirstUse_ShouldOpenTheMenuOnce_WhenTheTriggerIsClickedBeforeItIsDrawn()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.AttachOnFirstUse, true)
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        cut.Find("[data-part=trigger]").Click();
        cut.Render();
        // The browser opens and closes the menu itself from here on.
        cut.Find("[data-part=trigger]").Click();

        Assert.Single(JSInterop.Invocations["createMenu"]);
        Assert.Single(_handle.Invocations["open"]);
    }

    [Fact]
    public void AttachOnFirstUse_ShouldStartTheScript_WhenTheTriggerIsClickedWithoutFocus()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.AttachOnFirstUse, true)
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        cut.Find("[data-part=trigger]").Click();

        Assert.Single(JSInterop.Invocations["createMenu"]);
    }

    [Fact]
    public void AttachOnFirstUse_ShouldStartTheScriptAndOpen_WhenTheParentOpensItBeforeUse()
    {
        var handle = JSInterop.SetupModule("./_content/Trailblazor/menu.js").SetupModule("createMenu", _ => true);
        handle.SetupVoid("setOpen", _ => true);
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.AttachOnFirstUse, true).Add(menu => menu.Open, true)
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        Assert.Single(JSInterop.Invocations["createMenu"]);
        Assert.Equal([true], handle.Invocations["setOpen"].Select(call => call.Arguments[0]));
        Assert.False(cut.Find("[data-part=trigger]").HasAttribute("data-attach-on-use"));
    }

    [Fact]
    public void AttachOnFirstUse_ShouldStartTheScript_WhenTurnedOffBeforeUse()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.AttachOnFirstUse, true)
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        cut.Render(parameters => parameters.Add(menu => menu.AttachOnFirstUse, false));

        Assert.Single(JSInterop.Invocations["createMenu"]);
    }

    [Fact]
    public void Render_ShouldWireTheTriggerToTheMenu_WhenCalled()
    {
        var cut = Render<TbMenu>(parameters => parameters
            .Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        var trigger = cut.Find("[data-part=trigger]");
        var menu = cut.Find("[role=menu]");
        Assert.Equal("menu", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal(menu.Id, trigger.GetAttribute("popovertarget"));
        Assert.Equal(menu.Id, trigger.GetAttribute("aria-controls"));
        Assert.Equal("auto", menu.GetAttribute("popover"));
        Assert.Equal(trigger.Id, menu.GetAttribute("aria-labelledby"));
        Assert.Contains("Actions", trigger.TextContent);
    }

    [Fact]
    public void Render_ShouldWireASubMenusItemToItsList_WhenCalled()
    {
        var cut = Render<TbMenu>(parameters => parameters
            .Add(menu => menu.Label, "Actions")
            .AddChildContent<TbSubMenu>(submenu => submenu
                .Add(sub => sub.Label, "Share")
                .AddChildContent<TbMenuItem>(item => item.AddChildContent("Email"))));

        var item = cut.Find("[data-part=submenu-trigger]");
        var list = cut.Find(".tb-submenu [role=menu]");
        Assert.Equal("none", cut.Find(".tb-submenu").GetAttribute("role"));
        Assert.Equal("menuitem", item.GetAttribute("role"));
        Assert.Equal("menu", item.GetAttribute("aria-haspopup"));
        Assert.Equal("false", item.GetAttribute("aria-expanded"));
        Assert.Equal(list.Id, item.GetAttribute("popovertarget"));
        Assert.Equal(list.Id, item.GetAttribute("aria-controls"));
        Assert.Equal("auto", list.GetAttribute("popover"));
        Assert.Equal(item.Id, list.GetAttribute("aria-labelledby"));
        Assert.Equal("Share", item.QuerySelector("[data-part=label]")!.TextContent);
        Assert.Equal("Email", list.QuerySelector("[role=menuitem]")!.TextContent.Trim());
    }

    [Theory]
    [InlineData(Placement.Bottom, PlacementAlign.Start, "Bottom", "Start")]
    [InlineData(Placement.Top, PlacementAlign.Center, "Top", "Center")]
    [InlineData(Placement.Start, PlacementAlign.End, "Start", "End")]
    [InlineData(Placement.End, PlacementAlign.Start, "End", "Start")]
    public void Render_ShouldSetUpTheMenuOnTheRequestedSide_WhenGivenAPlacementAndAlignment(Placement placement,
        PlacementAlign align, string side, string alignment)
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/menu.js");
        module.SetupModule("createMenu", _ => true);

        Render<TbMenu>(parameters => parameters
            .Add(menu => menu.Label, "Actions")
            .Add(menu => menu.Placement, placement)
            .Add(menu => menu.Align, align));

        var options = Assert.IsType<AnchoredPositionOptions>(module.VerifyInvoke("createMenu").Arguments[2]);
        Assert.Equal(side, options.Side.ToString());
        Assert.Equal(alignment, options.Align.ToString());
    }

    [Fact]
    public void Render_ShouldMarkTheMenuFullWidth_WhenFullWidthIsSet()
    {
        var cut = Render<TbMenu>(parameters => parameters
            .Add(menu => menu.Label, "Actions")
            .Add(menu => menu.FullWidth, true));

        Assert.Contains("tb-menu--full-width", cut.Find(".tb-menu").ClassList);
    }

    [Fact]
    public void Render_ShouldNameTheIconTriggerWithTheAriaLabel_WhenAnIconIsSet()
    {
        var cut = Render<TbMenu>(parameters => parameters
            .Add(menu => menu.AriaLabel, "More options")
            .Add(menu => menu.Icon, new Icon("<path d=\"M4 4h16v16H4z\" />")));

        Assert.Equal("More options", cut.Find("[data-part=trigger]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenAnIconTriggerHasABlankLabelAndNoAriaLabel()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbMenu>(parameters => parameters
            .Add(menu => menu.Label, " ")
            .Add(menu => menu.Icon, new Icon("<path d=\"M4 4h16v16H4z\" />"))));

        Assert.Contains("AriaLabel", error.Message);
    }

    [Fact]
    public void Render_ShouldDescribeTheTrigger_WhenGivenADescription()
    {
        var cut = Render<TbMenu>(parameters => parameters
            .Add(menu => menu.Label, "Move")
            .Add(menu => menu.Description, "Arrow keys move it."));

        var trigger = cut.Find("[data-part=trigger]");
        Assert.Equal("Arrow keys move it.", cut.Find($"#{trigger.GetAttribute("aria-describedby")}").TextContent);
    }

    [Fact]
    public void Render_ShouldLeaveTheTriggerUndescribed_WhenGivenNoDescription()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions"));

        Assert.Null(cut.Find("[data-part=trigger]").GetAttribute("aria-describedby"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_ShouldSizeTheTrigger_WhenGivenASize(bool icon)
    {
        var cut = Render<TbMenu>(parameters => parameters
            .Add(menu => menu.Label, icon ? null : "Actions").Add(menu => menu.AriaLabel, icon ? "Actions" : null)
            .Add(menu => menu.Icon, icon ? new Icon("<path d=\"M4 4h16v16H4z\" />") : null)
            .Add(menu => menu.Size, Size.Small));

        Assert.Contains("tb-button--small", cut.Find("[data-part=trigger]").ClassList);
    }

    [Theory]
    [InlineData(Size.Small, "tb-menu__list--small")]
    [InlineData(Size.Medium, "tb-menu__list--medium")]
    [InlineData(Size.Large, "tb-menu__list--large")]
    public void ItemSize_ShouldSizeTheListThatHoldsItsSubmenusAndLeaveTheTrigger_WhenGiven(Size size, string sized)
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.ItemSize, size).AddChildContent<TbSubMenu>(submenu => submenu
                .Add(each => each.Label, "More").AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename"))));

        var list = cut.Find(".tb-menu > [data-part=menu]");
        Assert.Equal(sized, list.ClassList.Single(name => name.StartsWith("tb-menu__list--")));
        // A submenu's list has no class of its own: it sits inside the menu's, whose size it takes.
        var inner = list.QuerySelector("[data-part=menu]")!;
        Assert.DoesNotContain(inner.ClassList, name => name.StartsWith("tb-menu__list--"));
        Assert.Contains("tb-button--medium", cut.Find("[data-part=trigger]").ClassList);
    }

    [Fact]
    public void Click_ShouldRaiseOnClick_WhenTheItemIsEnabled()
    {
        var chosen = false;
        var cut = Render<TbMenuItem>(parameters => parameters
            .Add(item => item.OnClick, () => chosen = true)
            .AddChildContent("Rename"));

        var item = cut.Find("button");
        item.Click();

        Assert.True(chosen);
        Assert.Equal("menuitem", item.GetAttribute("role"));
        Assert.Equal("-1", item.GetAttribute("tabindex"));
    }

    [Fact]
    public void Click_ShouldDoNothing_WhenTheItemIsDisabled()
    {
        var chosen = false;
        var cut = Render<TbMenuItem>(parameters => parameters
            .Add(item => item.Disabled, true)
            .Add(item => item.OnClick, () => chosen = true));

        cut.Find("button").Click();

        Assert.False(chosen);
        Assert.Equal("true", cut.Find("button").GetAttribute("aria-disabled"));
    }

    [Fact]
    public void Render_ShouldHandTheTriggerAttributesToACustomTrigger_WhenGivenATrigger()
    {
        var cut = Render<TbMenu>(parameters => parameters
            .Add(menu => menu.Trigger, context => builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddMultipleAttributes(1, context.Attributes);
                builder.AddContent(2, "RB");
                builder.CloseElement();
            })
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Profile")));

        var trigger = cut.Find("button[data-part=trigger]");
        var menu = cut.Find("[role=menu]");
        Assert.Equal(("menu", menu.Id, menu.Id), (trigger.GetAttribute("aria-haspopup"),
            trigger.GetAttribute("popovertarget"), trigger.GetAttribute("aria-controls")));
        Assert.Equal(trigger.Id, menu.GetAttribute("aria-labelledby"));
        Assert.False(trigger.HasAttribute("disabled"));
    }

    [Fact]
    public void Render_ShouldDisableTheTrigger_WhenDisabled()
    {
        var builtIn = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.Disabled, true));
        var custom = Render<TbMenu>(parameters => parameters.Add(menu => menu.Disabled, true)
            .Add(menu => menu.Trigger, context => builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddMultipleAttributes(1, context.Attributes);
                builder.CloseElement();
            }));

        Assert.True(builtIn.Find("[data-part=trigger]").HasAttribute("disabled"));
        Assert.True(custom.Find("[data-part=trigger]").HasAttribute("disabled"));
    }

    [Fact]
    public void Render_ShouldKeepTheTriggerATabStopAndSayWhy_WhenDisabledWithAReason()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.Disabled, true).Add(menu => menu.DisabledReason, "Sign in first.")
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        var trigger = cut.Find("[data-part=trigger]");

        Assert.False(trigger.HasAttribute("disabled"));
        Assert.Equal("true", trigger.GetAttribute("aria-disabled"));
        Assert.Equal("Sign in first.", cut.Find("[data-part=reason]").TextContent);
        Assert.False(trigger.HasAttribute("popovertarget"));
    }

    [Fact]
    public void Render_ShouldDisableATbButtonTrigger_WhenItTakesOnlyTheTriggerAttributes()
    {
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Disabled, true)
            .Add(menu => menu.Trigger, context => builder =>
            {
                builder.OpenComponent<TbButton>(0);
                builder.AddMultipleAttributes(1, context.Attributes);
                builder.CloseComponent();
            }));

        Assert.True(cut.Find("[data-part=trigger]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Toggle_ShouldDrawTheItemsAgain_WhenAMenuWithNoBindingOpens()
    {
        var label = "Export";
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbMenuItem>(0);
                builder.AddAttribute(1, nameof(TbMenuItem.ChildContent),
                    (RenderFragment)(item => item.AddContent(0, label)));
                builder.CloseComponent();
            })));
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;

        label = "Export the report";
        await cut.InvokeAsync(() => events.OnToggle(true));

        Assert.Equal("Export the report", cut.Find("[role=menuitem]").TextContent.Trim());
        Assert.True(cut.Find("[role=menu]").HasAttribute("data-open"));
    }

    [Fact]
    public async Task Toggle_ShouldReportEachOpenAndClose_WhenOpenIsBound()
    {
        var reported = new List<bool>();
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.OpenChanged, (bool open) => reported.Add(open))
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Export")));
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;

        await cut.InvokeAsync(() => events.OnToggle(true));
        await cut.InvokeAsync(() => events.OnToggle(false));

        Assert.Equal([true, false], reported);
    }

    [Fact]
    public async Task Open_ShouldLeaveTheMenuAsTheUserLeftIt_WhenTheParentPassesTheSameValueAgain()
    {
        var handle = JSInterop.SetupModule("./_content/Trailblazor/menu.js").SetupModule("createMenu", _ => true);
        handle.SetupVoid("setOpen", _ => true);
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.Open, true).AddChildContent<TbMenuItem>(item => item.AddChildContent("Export")));
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;

        await cut.InvokeAsync(() => events.OnToggle(false));
        cut.Render(parameters => parameters.Add(menu => menu.Open, true));

        Assert.Equal([true], handle.Invocations["setOpen"].Select(call => call.Arguments[0]));
        Assert.False(cut.Find("[role=menu]").HasAttribute("data-open"));
    }

    [Fact]
    public void Open_ShouldOpenTheMenu_WhenTheParentSetsIt()
    {
        var handle = JSInterop.SetupModule("./_content/Trailblazor/menu.js").SetupModule("createMenu", _ => true);
        handle.SetupVoid("setOpen", _ => true);
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Export")));

        cut.Render(parameters => parameters.Add(menu => menu.Open, true));

        Assert.Equal([true], handle.Invocations["setOpen"].Select(call => call.Arguments[0]));
    }

    [Fact]
    public void Render_ShouldThrow_WhenThereIsNoLabelOrTrigger()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Render<TbMenu>());

        Assert.Equal("TbMenu needs a Label or a Trigger.", failure.Message);
    }

    [Fact]
    public void Render_ShouldDrawALinkThatOpensANewTabAndSaysSo_WhenGivenAnHrefAndNewTab()
    {
        var cut = Render<TbMenuItem>(parameters => parameters.Add(item => item.Href, "/reports")
            .Add(item => item.NewTab, true).AddChildContent("Reports"));

        var link = cut.Find("a");
        Assert.Equal(("menuitem", "-1", "/reports"), (link.GetAttribute("role"), link.GetAttribute("tabindex"),
            link.GetAttribute("href")));
        Assert.Equal(("_blank", "noopener noreferrer"), (link.GetAttribute("target"), link.GetAttribute("rel")));
        Assert.Equal("(opens in a new tab)", link.QuerySelector(".tb-visually-hidden")!.TextContent.Trim());
    }

    [Theory]
    [InlineData(false, "_top", "nofollow")]
    [InlineData(true, "_blank", "nofollow noopener noreferrer")]
    public void Render_ShouldKeepTheConsumersTargetAndRel_WhenGivenThem(bool newTab, string target, string rel)
    {
        var cut = Render<TbMenuItem>(parameters => parameters.Add(item => item.Href, "/reports")
            .Add(item => item.NewTab, newTab).AddUnmatched("target", "_top").AddUnmatched("rel", "nofollow")
            .AddChildContent("Reports"));

        var link = cut.Find("a");
        Assert.Equal((target, rel), (link.GetAttribute("target"), link.GetAttribute("rel")));
    }

    [Fact]
    public void Render_ShouldDropTheLinksAddress_WhenTheLinkItemIsDisabled()
    {
        var cut = Render<TbMenuItem>(parameters => parameters.Add(item => item.Href, "/reports")
            .Add(item => item.Disabled, true).AddChildContent("Reports"));

        var link = cut.Find("a");
        Assert.False(link.HasAttribute("href"));
        Assert.Equal("true", link.GetAttribute("aria-disabled"));
    }

    [Fact]
    public void Render_ShouldNameTheGroupByItsLabel_WhenGivenALabel()
    {
        var cut = Render<TbMenuGroup>(parameters => parameters.Add(group => group.Label, "Show")
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Map")));

        var group = cut.Find("[role=group]");
        var label = cut.Find("[data-part=group-label]");
        Assert.Equal(label.Id, group.GetAttribute("aria-labelledby"));
        Assert.Equal(("Show", "presentation"), (label.TextContent, label.GetAttribute("role")));
    }

    [Fact]
    public void Render_ShouldLeaveTheGroupUnnamed_WhenGivenNoLabel()
    {
        var cut = Render<TbMenuGroup>(parameters => parameters
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Map")));

        Assert.False(cut.Find("[role=group]").HasAttribute("aria-labelledby"));
        Assert.Empty(cut.FindAll("[data-part=group-label]"));
    }

    [Fact]
    public void Render_ShouldDrawASeparator_WhenCalled()
    {
        var cut = Render<TbMenuSeparator>();

        Assert.Equal("separator", cut.Find(".tb-menu__separator").GetAttribute("role"));
    }

    [Fact]
    public void Placement_ShouldAttachTheScriptAgainWithTheNewOptions_WhenPlacementOrAlignChanges()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/menu.js");
        module.SetupModule("createMenu", _ => true).Mode = JSRuntimeMode.Loose;
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        cut.Render(parameters => parameters.Add(menu => menu.Placement, Placement.Top));
        cut.Render(parameters => parameters.Add(menu => menu.Placement, Placement.Top));
        cut.Render(parameters => parameters.Add(menu => menu.Align, PlacementAlign.End));

        var calls = module.Invocations["createMenu"];
        Assert.Equal(3, calls.Count);
        Assert.Equal(AnchorSide.Top, ((AnchoredPositionOptions)calls[1].Arguments[2]!).Side);
        Assert.Equal(Anchors.Align(PlacementAlign.End), ((AnchoredPositionOptions)calls[2].Arguments[2]!).Align);
    }

    [Fact]
    public void Placement_ShouldOpenTheMenuAgain_WhenItChangesWhileOpen()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/menu.js");
        var handle = module.SetupModule("createMenu", _ => true);
        handle.Mode = JSRuntimeMode.Loose;
        var cut = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .Add(menu => menu.Open, true)
            .AddChildContent<TbMenuItem>(item => item.AddChildContent("Rename")));

        cut.Render(parameters => parameters.Add(menu => menu.Placement, Placement.Top));

        Assert.Equal(2, module.Invocations["createMenu"].Count);
        Assert.Equal([true, true], handle.Invocations["setOpen"].Select(call => (bool)call.Arguments[0]!));
    }
}
