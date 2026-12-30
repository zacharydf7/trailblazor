using Bunit;

namespace Trailblazor.Tests.Components;

public class TbMenuRadioGroupTests : BunitContext
{
    private string? _units = "Miles";

    public TbMenuRadioGroupTests() => this.AddTrailblazor();

    [Fact]
    public void Render_ShouldCheckTheItemWithTheGroupsValue_WhenCalled()
    {
        var cut = RenderUnits();

        var group = cut.Find("[role=group]");
        Assert.Equal(cut.Find("[data-part=group-label]").Id, group.GetAttribute("aria-labelledby"));
        Assert.Equal(["true", "false"], cut.FindAll("[role=menuitemradio]").Select(item =>
            item.GetAttribute("aria-checked")));
    }

    [Fact]
    public void Click_ShouldMoveTheChoiceAndReportIt_WhenAnotherItemIsChosen()
    {
        var cut = RenderUnits();

        cut.FindAll("[role=menuitemradio]")[1].Click();

        Assert.Equal("Kilometers", _units);
        Assert.Equal(["false", "true"], cut.FindAll("[role=menuitemradio]").Select(item =>
            item.GetAttribute("aria-checked")));
    }

    [Fact]
    public void Click_ShouldDoNothing_WhenTheItemIsDisabled()
    {
        var cut = RenderUnits(kilometersDisabled: true);

        cut.FindAll("[role=menuitemradio]")[1].Click();

        Assert.Equal("Miles", _units);
    }

    [Fact]
    public void Render_ShouldShowTheItemsIconDescriptionAndKeys_WhenGivenThem()
    {
        var cut = RenderKilometers(item => item.Add(radio => radio.Icon, new Icon("<path />"))
            .Add(radio => radio.Description, "Used on most maps").Add(radio => radio.Shortcut, "Mod+K"));

        var item = cut.Find("[role=menuitemradio]");
        Assert.NotNull(item.QuerySelector("[data-part=icon]"));
        Assert.Equal("Kilometers", item.QuerySelector("[data-part=label]")!.TextContent);
        Assert.Equal("Used on most maps",
            cut.Find($"[id='{item.GetAttribute("aria-describedby")}']").TextContent);
        Assert.Equal("Control+K Meta+K", item.GetAttribute("aria-keyshortcuts"));
        Assert.NotNull(item.QuerySelector(".tb-kbd"));
    }

    [Theory]
    [InlineData(true, "Download the metric map first.")]
    [InlineData(false, "Used on most maps")]
    public void Render_ShouldShowTheReasonInPlaceOfTheDescription_WhenTheItemIsDisabled(bool disabled, string expected)
    {
        var cut = RenderKilometers(item => item.Add(radio => radio.Description, "Used on most maps")
            .Add(radio => radio.Disabled, disabled)
            .Add(radio => radio.DisabledReason, "Download the metric map first."));

        Assert.Equal(expected, cut.Find(
            $"[id='{cut.Find("[role=menuitemradio]").GetAttribute("aria-describedby")}']").TextContent);
    }

    [Fact]
    public void Render_ShouldThrow_WhenAnItemIsOutsideAGroup()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Render<TbMenuRadioItem<string>>(parameters =>
            parameters.Add(item => item.Value, "Miles")));

        Assert.Equal("TbMenuRadioItem must be inside a TbMenuRadioGroup its value fits.", failure.Message);
    }

    // Razor types an item by its literal, so Value="3" in a group of int? is a TbMenuRadioItem<int>.
    [Fact]
    public async Task Click_ShouldChooseTheItemsValue_WhenAnItemOfTheUnderlyingTypeIsInANullableGroup()
    {
        int? stops = 1;
        var cut = Render<TbMenuRadioGroup<int?>>(parameters => parameters.Add(group => group.Label, "Stops")
            .Add(group => group.Value, stops).Add(group => group.ValueChanged, (int? value) => stops = value)
            .AddChildContent<TbMenuRadioItem<int>>(item => item.Add(radio => radio.Value, 1).AddChildContent("One"))
            .AddChildContent<TbMenuRadioItem<int>>(item => item.Add(radio => radio.Value, 3).AddChildContent("Three")));

        Assert.Equal("true", cut.FindAll("[role=menuitemradio]")[0].GetAttribute("aria-checked"));
        await cut.FindAll("[role=menuitemradio]")[1].ClickAsync(new());

        Assert.Equal(3, stops);
    }

    [Fact]
    public void Render_ShouldMarkOnlyTheKeepOpenItemToKeepTheMenuOpen_WhenOneItemHasKeepOpen()
    {
        var cut = Render<TbMenuRadioGroup<string>>(parameters => parameters.Add(group => group.Label, "Units")
            .AddChildContent<TbMenuRadioItem<string>>(item => item.Add(radio => radio.Value, "Miles")
                .Add(radio => radio.KeepOpen, true).AddChildContent("Miles"))
            .AddChildContent<TbMenuRadioItem<string>>(item => item.Add(radio => radio.Value, "Kilometers")
                .AddChildContent("Kilometers")));

        Assert.Equal([true, false],
            cut.FindAll("[role=menuitemradio]").Select(item => item.HasAttribute("data-keep-open")));
    }

    private IRenderedComponent<TbMenuRadioGroup<string>> RenderKilometers(
        Action<ComponentParameterCollectionBuilder<TbMenuRadioItem<string>>> configure) =>
        Render<TbMenuRadioGroup<string>>(parameters => parameters.Add(group => group.Label, "Units")
            .AddChildContent<TbMenuRadioItem<string>>(item => configure(item.Add(radio => radio.Value, "Kilometers")
                .AddChildContent("Kilometers"))));

    private IRenderedComponent<TbMenuRadioGroup<string>> RenderUnits(bool kilometersDisabled = false) =>
        Render<TbMenuRadioGroup<string>>(parameters => parameters.Add(group => group.Label, "Units")
            .Add(group => group.Value, _units).Add(group => group.ValueChanged, (string? value) => _units = value)
            .AddChildContent<TbMenuRadioItem<string>>(item => item.Add(radio => radio.Value, "Miles")
                .AddChildContent("Miles"))
            .AddChildContent<TbMenuRadioItem<string>>(item => item.Add(radio => radio.Value, "Kilometers")
                .Add(radio => radio.Disabled, kilometersDisabled).AddChildContent("Kilometers")));
}
