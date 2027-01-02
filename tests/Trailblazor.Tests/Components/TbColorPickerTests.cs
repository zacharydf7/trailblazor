using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbColorPickerTests : BunitContext
{
    private readonly List<string?> _changes = [];

    public TbColorPickerTests() => this.AddTrailblazor();

    private FakeBrowserService Browser => Services.GetRequiredService<FakeBrowserService>();

    [Fact]
    public void Render_ShouldShowTheColorNormalizedAndCheckItsSwatch_WhenGivenAColor()
    {
        var cut = RenderPicker("#CC3333", parameters => parameters
            .Add(picker => picker.Palette, ["#336699", "#cc3333"]));

        Assert.Equal("#cc3333", cut.Find("[data-part=input]").GetAttribute("value"));
        Assert.False(cut.FindAll("[data-part=swatch]")[0].HasAttribute("checked"));
        Assert.True(cut.FindAll("[data-part=swatch]")[1].HasAttribute("checked"));
        Assert.Empty(_changes);
    }

    [Fact]
    public void Render_ShouldTurnOffEveryControlInThePanel_WhenReadOnly()
    {
        var cut = RenderPicker("#CC3333", parameters => parameters.Add(picker => picker.ReadOnly, true)
            .Add(picker => picker.Palette, ["#336699", "#cc3333"]));

        var controls = cut.FindAll("[data-part=swatch], .tb-color-picker__body input[type=range], "
            + ".tb-color-picker__body input[type=number]");
        Assert.NotEmpty(controls);
        Assert.All(controls, control => Assert.True(control.HasAttribute("disabled"), control.OuterHtml));
    }

    [Fact]
    public void Swatch_ShouldChooseItsColor_WhenChanged()
    {
        var cut = RenderPicker("#336699", parameters => parameters
            .Add(picker => picker.Palette, ["#336699", "#cc3333"])
            .Add(picker => picker.SwatchName, swatch => swatch == "#cc3333" ? "Brick" : "Ocean"));

        cut.Find("[data-part=swatch][aria-label=Brick]").Change(true);

        Assert.Equal(["#cc3333"], _changes);
    }

    [Fact]
    public void Change_ShouldTakeAnRgbColor_WhenTyped()
    {
        var cut = RenderPicker("#336699");

        cut.Find("[data-part=input]").Change("rgb(255, 0, 0)");

        Assert.Equal(["#ff0000"], _changes);
        Assert.Equal("0", cut.Find("[data-part=hue]").GetAttribute("value"));
    }

    [Fact]
    public void Change_ShouldExplainAndKeepTheValue_WhenTheTextIsntAColor()
    {
        var cut = RenderPicker("#336699");

        cut.Find("[data-part=input]").Change("#33669980");

        Assert.Empty(_changes);
        Assert.Equal("Enter a color as #RRGGBB.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void Brightness_ShouldKeepTheHueAndSaturation_WhenItGoesToBlackAndBack()
    {
        var cut = RenderPicker("#336699");

        cut.Find("[data-part=brightness]").Input("0");
        cut.Find("[data-part=brightness]").Input("100");

        Assert.Equal(["#000000", "#55aaff"], _changes);
        Assert.Equal("210", cut.Find("[data-part=hue]").GetAttribute("value"));
    }

    [Theory]
    [InlineData("red", "Red", "51", "255", "#ff6699")]
    [InlineData("green", "Green", "102", "0", "#330099")]
    [InlineData("blue", "Blue", "153", "0", "#336600")]
    public void Channel_ShouldShowAndChangeOnlyItsPart_WhenANumberIsEntered(string part, string label, string shown,
        string entered, string color)
    {
        var cut = RenderPicker("#336699");
        var channel = cut.Find($"[data-part={part}]");
        Assert.Equal(label, channel.ParentElement!.QuerySelector(".tb-color-picker__row-label")!.TextContent);
        Assert.Equal(shown, channel.GetAttribute("value"));

        channel.Change(entered);

        Assert.Equal([color], _changes);
    }

    [Fact]
    public void Alpha_ShouldShowTheOpacityAndWriteItIntoTheHex_WhenOn()
    {
        var cut = RenderPicker("#ff000080", parameters => parameters.Add(picker => picker.Alpha, true));

        Assert.Equal("50", cut.Find("[data-part=alpha]").GetAttribute("value"));
        cut.Find("[data-part=alpha]").Input("25");

        Assert.Equal(["#ff000040"], _changes);
    }

    [Fact]
    public void Render_ShouldDescribeTheEyedropperAndPaletteButtonsByTheFieldsLabel_WhenLabeled()
    {
        var cut = RenderPicker("#336699");

        foreach (var name in new[] { "Pick a color from the screen", "Choose a color" })
        {
            var button = cut.Find($"button[aria-label='{name}']");
            Assert.Equal("Accent", cut.Find($"[id='{button.GetAttribute("aria-describedby")}']").TextContent.Trim());
        }
    }

    [Fact]
    public void Eyedropper_ShouldTakeTheColorThePickerReturns_WhenClicked()
    {
        Browser.PickedColor = "#123456";
        var cut = RenderPicker("#336699");

        cut.Find("[data-part=eyedropper]").Click();

        Assert.Equal(["#123456"], _changes);
    }

    [Fact]
    public async Task Eyedropper_ShouldTellTheAppBeforeItOpensAndAfterTheColorIsSet_WhenAColorIsPicked()
    {
        List<string> events = [];
        var cut = RenderPicker("#336699", parameters => parameters
            .Add(picker => picker.EyedropperOpenChanged, (bool open) =>
            {
                events.Add(open ? "opened" : $"closed after [{string.Join(", ", _changes)}]");
                // A color set here is picked only if the eyedropper opens after the app hears it will.
                Browser.PickedColor = open ? "#123456" : null;
            }));

        await cut.Find("[data-part=eyedropper]").ClickAsync(new());

        Assert.Equal(["opened", "closed after [#123456]"], events);
    }

    [Fact]
    public async Task Eyedropper_ShouldTellTheAppItClosed_WhenNothingIsPicked()
    {
        List<bool> events = [];
        var cut = RenderPicker("#336699", parameters => parameters
            .Add(picker => picker.EyedropperOpenChanged, (bool open) => events.Add(open)));

        await cut.Find("[data-part=eyedropper]").ClickAsync(new());

        Assert.Equal([true, false], events);
        Assert.Empty(_changes);
    }

    [Fact]
    public async Task Eyedropper_ShouldTellTheAppItClosed_WhenTakingThePickedColorThrows()
    {
        List<string> events = [];
        Browser.PickedColor = "#123456";
        var cut = Render<TbColorPicker>(parameters => parameters.Add(picker => picker.Label, "Accent")
            .Add(picker => picker.ValueChanged, (string? color) =>
            {
                events.Add($"saving {color}");
                throw new InvalidOperationException("Not saved");
            })
            .Add(picker => picker.EyedropperOpenChanged, (bool open) => events.Add(open ? "opened" : "closed")));

        await cut.Find("[data-part=eyedropper]").ClickAsync(new());

        Assert.Equal(["opened", "saving #123456", "closed"], events);
    }

    [Fact]
    public void Eyedropper_ShouldBeLeftOut_WhenTheBrowserHasNone()
    {
        Browser.CanPickColor = false;

        var cut = RenderPicker("#336699");

        Assert.Empty(cut.FindAll("[data-part=eyedropper]"));
    }

    [Fact]
    public void Eyedropper_ShouldBeLeftOut_WhenTurnedOff()
    {
        var cut = RenderPicker("#336699", parameters => parameters.Add(picker => picker.Eyedropper, false));

        Assert.Empty(cut.FindAll("[data-part=eyedropper]"));
    }

    [Fact]
    public void PaletteOnly_ShouldLeaveOutTheCustomPickerAndTheEyedropper_WhenSet()
    {
        var cut = RenderPicker("#336699", parameters => parameters.Add(picker => picker.Palette, ["#336699"])
            .Add(picker => picker.PaletteOnly, true));

        Assert.Empty(cut.FindAll("[data-part=pad], [data-part=hue], [data-part=red], [data-part=eyedropper]"));
        Assert.Single(cut.FindAll("[data-part=swatch]"));
    }

    [Theory]
    [InlineData(false, null, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    [InlineData(true, null, false)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    public void Eyedropper_ShouldShow_WhenTurnedOnOrLeftOutWithoutPaletteOnly(bool paletteOnly, bool? eyedropper,
        bool shown)
    {
        var cut = RenderPicker("#336699", parameters => parameters.Add(picker => picker.Palette, ["#336699"])
            .Add(picker => picker.PaletteOnly, paletteOnly).Add(picker => picker.Eyedropper, eyedropper));

        Assert.Equal(shown, cut.FindAll("[data-part=eyedropper]").Count == 1);
    }

    [Fact]
    public void Eyedropper_ShouldTakeAColorOutsideThePalette_WhenPaletteOnly()
    {
        Browser.PickedColor = "#123456";
        var cut = RenderPicker("#336699", parameters => parameters.Add(picker => picker.Palette, ["#336699"])
            .Add(picker => picker.PaletteOnly, true).Add(picker => picker.Eyedropper, true));
        cut.Find("[data-part=input]").Change("#abcdef");

        cut.Find("[data-part=eyedropper]").Click();

        Assert.Equal(["#123456"], _changes);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void PaletteOnly_ShouldTurnDownATypedColor_WhenItIsntInThePalette()
    {
        var cut = RenderPicker("#336699", parameters => parameters.Add(picker => picker.Palette, ["#336699", "#c33"])
            .Add(picker => picker.PaletteOnly, true));

        cut.Find("[data-part=input]").Change("#123456");

        Assert.Empty(_changes);
        Assert.Equal("Choose one of the palette's colors.", cut.Find("[data-part=error]").TextContent.Trim());
    }

    [Fact]
    public void PaletteOnly_ShouldTakeATypedColor_WhenItIsInThePalette()
    {
        var cut = RenderPicker("#336699", parameters => parameters.Add(picker => picker.Palette, ["#336699", "#c33"])
            .Add(picker => picker.PaletteOnly, true));

        cut.Find("[data-part=input]").Change("#CC3333");

        Assert.Equal(["#cc3333"], _changes);
        Assert.Empty(cut.FindAll("[data-part=error]"));
    }

    [Fact]
    public void Render_ShouldDescribeTheClearButtonByTheFieldsLabel_WhenClearable()
    {
        var cut = RenderPicker("#336699", parameters => parameters.Add(picker => picker.Clearable, true));

        var clear = cut.Find("[data-part=clear]");
        Assert.Equal("Accent", cut.Find($"[id='{clear.GetAttribute("aria-describedby")}']").TextContent.Trim());
    }

    [Fact]
    public void Clear_ShouldEmptyTheColor_WhenClicked()
    {
        var cut = RenderPicker("#336699", parameters => parameters.Add(picker => picker.Clearable, true));

        cut.Find("[data-part=clear]").Click();

        Assert.Equal([null], _changes);
    }

    [Fact]
    public void Render_ShouldNotRaiseValueChanged_WhenTheParentSetsTheColor()
    {
        var cut = RenderPicker("#336699");

        cut.Render(parameters => parameters.Add(picker => picker.Value, "#00FF00"));

        Assert.Empty(_changes);
        Assert.Equal("#00ff00", cut.Find("[data-part=input]").GetAttribute("value"));
        Assert.Equal("120", cut.Find("[data-part=hue]").GetAttribute("value"));
    }

    [Fact]
    public void Render_ShouldKeepTheHueAndSaturation_WhenTheParentSetsBlack()
    {
        var cut = RenderPicker("#336699");

        cut.Render(parameters => parameters.Add(picker => picker.Value, "#000000"));

        Assert.Equal("210", cut.Find("[data-part=hue]").GetAttribute("value"));
        Assert.Equal("67", cut.Find("[data-part=saturation]").GetAttribute("value"));
        Assert.Equal("0", cut.Find("[data-part=brightness]").GetAttribute("value"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenAPaletteColorCantBeRead()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            RenderPicker("#336699", parameters => parameters.Add(picker => picker.Palette, ["#336699", "red"])));

        Assert.Contains("red", failure.Message);
    }

    [Fact]
    public void Render_ShouldPostTheColorAsTyped_WhenStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderPicker("#ff000080", parameters => parameters.Add(picker => picker.Alpha, true));

        var input = cut.Find("[data-part=input]");
        Assert.Equal(["text", "#ff000080", ""], new[] { "type", "value", "data-static" }.Select(input.GetAttribute));
        Assert.Empty(cut.FindAll("[data-part=panel]"));
    }

    [Fact]
    public void Render_ShouldLetAStaticPostThroughOnlyThePalettesColors_WhenPaletteOnly()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderPicker("#336699", parameters => parameters.Add(picker => picker.Palette, ["#336699", "#c33"])
            .Add(picker => picker.PaletteOnly, true));

        var input = cut.Find("[data-part=input]");
        Assert.Equal("#336699|#[cC][cC]3333", input.GetAttribute("pattern"));
        Assert.Equal("Choose one of the palette's colors.", input.GetAttribute("title"));
    }

    [Theory]
    [InlineData("blue", false, null, "Enter a color as #RRGGBB.")]
    [InlineData("#33669980", false, null, "Enter a color as #RRGGBB.")]
    [InlineData("#c33", false, null, "Enter a color as #RRGGBB.")]
    [InlineData("123456", false, null, "Enter a color as #RRGGBB.")]
    [InlineData("rgb(18, 52, 86)", false, null, "Enter a color as #RRGGBB.")]
    [InlineData("#123456", false, null, null)]
    [InlineData("#123456", true, null, "Choose one of the palette's colors.")]
    [InlineData("#CC3333", true, null, null)]
    [InlineData("", true, null, null)]
    // The eyedropper may have taken it from the screen.
    [InlineData("#123456", true, true, null)]
    [InlineData("blue", true, true, "Enter a color as #RRGGBB.")]
    public void Submit_ShouldRefuseAColorThatCantBeTyped_WhenAStaticFormPostsIt(string posted, bool paletteOnly,
        bool? eyedropper, string? message)
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var submitted = false;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
            .Add(form => form.OnValidSubmit, () => submitted = true)
            .AddChildContent<TbColorPicker>(field => field.Add(picker => picker.Label, "Accent")
                .Add(picker => picker.Value, posted).Add(picker => picker.Palette, ["#336699", "#c33"])
                .Add(picker => picker.PaletteOnly, paletteOnly).Add(picker => picker.Eyedropper, eyedropper)));

        cut.Find("form").Submit();

        Assert.Equal((message is null, message),
            (submitted, cut.FindAll("[data-part=error]").FirstOrDefault()?.TextContent.Trim()));
    }

    [Fact]
    public void Render_ShouldTurnOffItsButtonsAndLeaveOutClear_WhenReadOnlyAndClearable()
    {
        var cut = RenderPicker("#336699", parameters => parameters.Add(picker => picker.ReadOnly, true)
            .Add(picker => picker.Clearable, true));

        Assert.NotEmpty(cut.FindAll("button"));
        Assert.All(cut.FindAll("button"), button => Assert.True(button.HasAttribute("disabled"), button.OuterHtml));
        Assert.Empty(cut.FindAll("[data-part=clear]"));
    }

    [Fact]
    public async Task Editing_ShouldReachThePicker_WhenItRendersBetweenATestReadingItsInputsAndRaisingTheirEvents()
    {
        var cut = RenderPicker("#336699");
        var typed = HandlerIds.Read(cut.Find("[data-part=input]"), "onchange");
        var slid = HandlerIds.Read(cut.Find("[data-part=hue]"), "oninput");
        var red = HandlerIds.Read(cut.Find("[data-part=red]"), "onchange");

        // Stands in for a background continuation rendering the picker after the test has read its handler ids.
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, typed, cut.ComponentId, "rgb(255, 0, 0)",
            new ChangeEventArgs { Value = "rgb(255, 0, 0)" });
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, slid, cut.ComponentId, "120", new ChangeEventArgs { Value = "120" });
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, red, cut.ComponentId, "255", new ChangeEventArgs { Value = "255" });

        Assert.Equal(["#ff0000", "#00ff00", "#ffff00"], _changes);
    }

    private IRenderedComponent<TbColorPicker> RenderPicker(string? value,
        Action<ComponentParameterCollectionBuilder<TbColorPicker>>? configure = null) =>
        Render<TbColorPicker>(parameters =>
        {
            parameters.Add(picker => picker.Value, value).Add(picker => picker.Label, "Accent")
                .Add(picker => picker.ValueChanged, (string? color) => _changes.Add(color));
            configure?.Invoke(parameters);
        });

    [Fact]
    public async Task Open_ShouldFollowOnlyANewValueFromTheParent_WhenTheUserClosesThePanel()
    {
        var opens = new List<bool>();
        var cut = Render<TbColorPicker>(parameters => parameters.Add(picker => picker.Label, "Accent")
            .Add(picker => picker.Open, true).Add(picker => picker.OpenChanged, (bool open) => opens.Add(open)));
        var popover = cut.FindComponent<TbPopover>();
        Assert.True(popover.Instance.Open);

        await cut.InvokeAsync(() => popover.Instance.OpenChanged.InvokeAsync(false));
        cut.Render(parameters => parameters.Add(picker => picker.Open, true));

        Assert.Equal([false], opens);
        Assert.False(cut.FindComponent<TbPopover>().Instance.Open);
    }
}
