using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbCascaderTests : BunitContext
{
    private static readonly CascaderItem<string>[] Places = Tree();

    // Builds a new tree on each call, as a reload would, so a test can rename Ontario.
    private static CascaderItem<string>[] Tree(string ontario = "Ontario") =>
    [
        new("Canada", "ca")
        {
            Children =
            [
                new(ontario, "on") { Children = [new("Toronto", "tor"), new("Ottawa", "ott")] },
                new("Quebec", "qc") { Children = [new("Montréal", "mtl")] },
            ],
        },
        new("Iceland", "is") { Disabled = true, Children = [new("Reykjavik", "rey")] },
        new("Japan", "jp") { Children = [new("Kyoto", "kyo"), new("Osaka", "osa")] },
    ];

    private string? _value;

    public TbCascaderTests() => this.AddTrailblazor();

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    [Fact]
    public void Render_ShouldBeAComboboxOverTheFirstLevel_WhenInteractive()
    {
        var cut = RenderPlaces();

        var input = cut.Find("input");
        var column = cut.Find("[data-part=column]");
        Assert.Equal(("combobox", "listbox", column.Id), (input.GetAttribute("role"),
            input.GetAttribute("aria-haspopup"), input.GetAttribute("aria-controls")));
        Assert.Equal("Place", cut.Find($"#{column.GetAttribute("aria-labelledby")}").TextContent.Trim());
        Assert.Equal(["Canada, more choices", "Iceland, more choices", "Japan, more choices"],
            column.QuerySelectorAll("[role=option]").Select(option => option.GetAttribute("aria-label")));
        Assert.Equal("true", column.QuerySelectorAll("[role=option]")[1].GetAttribute("aria-disabled"));
    }

    [Fact]
    public void Render_ShouldShowAChevronBesideTheInput_WhenInteractive()
    {
        var cut = RenderPlaces();

        Assert.Same(cut.Find("input").Closest(".tb-field__control"),
            cut.Find("[data-part=chevron]").Closest(".tb-field__control"));
    }

    [Fact]
    public void Render_ShouldMirrorTheChevronOfAChoiceThatOpensAList_WhenCalled()
    {
        var cut = RenderPlaces();

        var icons = cut.FindAll("[role=option] .tb-cascader__more");
        Assert.Equal(3, icons.Count);
        Assert.All(icons, icon => Assert.Contains("tb-icon--mirrored", icon.ClassList));
    }

    [Fact]
    public void Render_ShouldShowNoChevron_WhenRenderedStatically()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderPlaces();

        Assert.Empty(cut.FindAll("[data-part=chevron]"));
    }

    [Fact]
    public async Task Pick_ShouldOpenTheNextLevel_WhenAChoiceHasMoreUnderIt()
    {
        var cut = RenderPlaces();

        await Option(cut, 0, "Canada").ClickAsync(new());
        await Option(cut, 1, "Ontario").ClickAsync(new());

        var columns = cut.FindAll("[data-part=column]");
        Assert.Equal(["", "Canada", "Ontario"], columns.Select(column => column.GetAttribute("aria-label") ?? ""));
        Assert.Equal(["Toronto", "Ottawa"], columns[2].QuerySelectorAll("[role=option]").Select(option =>
            option.GetAttribute("aria-label")));
        Assert.Null(_value);
    }

    [Fact]
    public async Task Pick_ShouldChooseThePathAndShowIt_WhenAChoiceEndsIt()
    {
        var cut = RenderPlaces();

        await Option(cut, 0, "Japan").ClickAsync(new());
        await Option(cut, 1, "Osaka").ClickAsync(new());

        Assert.Equal(("osa", "Japan / Osaka"), (_value, cut.Find("input").GetAttribute("value")));
        Assert.Equal("true", Option(cut, 1, "Osaka").GetAttribute("aria-selected"));
    }

    [Fact]
    public void Render_ShouldShowTheValuesPathAndOpenItsLevels_WhenGivenAValue()
    {
        _value = "mtl";

        var cut = RenderPlaces();

        Assert.Equal("Canada / Quebec / Montréal", cut.Find("input").GetAttribute("value"));
        Assert.Equal(3, cut.FindAll("[data-part=column]").Count);
        Assert.Equal("true", Option(cut, 2, "Montréal").GetAttribute("aria-selected"));
    }

    [Fact]
    public async Task Typing_ShouldSearchEveryLevelIgnoringAccents_WhenTheUserTypes()
    {
        var cut = RenderPlaces();

        cut.Find("input").Input("montreal");

        Assert.Equal(["Canada / Quebec / Montréal"], cut.FindAll("[data-part=results] [role=option]")
            .Select(option => option.TextContent.Trim()));
        Assert.Equal("Results: 1", Announcer.Polite[^1]);
        Assert.Equal(cut.Find("[data-part=results]").Id, cut.Find("input").GetAttribute("aria-controls"));
        await cut.Find("[data-part=results] [role=option]").ClickAsync(new());
        Assert.Equal(("mtl", "Canada / Quebec / Montréal"), (_value, cut.Find("input").GetAttribute("value")));
        Assert.Empty(cut.FindAll("[data-part=results]"));
    }

    [Theory]
    [InlineData("EDO", "Japan / Kyoto|Japan / Osaka")]
    [InlineData("naniwa", "Japan / Osaka")]
    public void Typing_ShouldFindAChoiceAndThoseUnderItByTheirKeywords_WhenTheUserTypes(string typed, string found)
    {
        var cut = RenderPlaces(items:
        [
            new("Japan", "jp")
            {
                Keywords = ["Édo"],
                Children = [new("Kyoto", "kyo"), new("Osaka", "osa") { Keywords = ["Settsu", "Naniwa"] }],
            },
            new("Iceland", "is"),
        ]);

        cut.Find("input").Input(typed);

        Assert.Equal(found, string.Join("|", cut.FindAll("[data-part=results] [role=option]")
            .Select(option => option.TextContent.Trim())));
    }

    [Fact]
    public void Typing_ShouldSayNothingMatches_WhenNoPathHasTheText()
    {
        var cut = RenderPlaces();

        cut.Find("input").Input("Lisbon");

        var status = cut.Find("[data-part=status]");
        Assert.Equal(("No matches", "true"), (status.TextContent.Trim(), status.GetAttribute("aria-hidden")));
        Assert.Equal(status.Id, cut.Find("[data-part=results]").GetAttribute("aria-describedby"));
        Assert.Empty(cut.FindAll("[data-part=results] [role=option]"));
    }

    [Fact]
    public async Task Pick_ShouldChooseAParentAndOpenIt_WhenParentsAreAllowed()
    {
        var cut = RenderPlaces(parameters => parameters.Add(field => field.AllowParents, true));

        await Option(cut, 0, "Japan").ClickAsync(new());

        Assert.Equal(("jp", "Japan"), (_value, cut.Find("input").GetAttribute("value")));
        Assert.Equal(2, cut.FindAll("[data-part=column]").Count);
    }

    [Fact]
    public async Task Pick_ShouldDoNothing_WhenTheChoiceIsDisabled()
    {
        var cut = RenderPlaces();

        await Option(cut, 0, "Iceland").ClickAsync(new());

        Assert.Null(_value);
        Assert.Single(cut.FindAll("[data-part=column]"));
    }

    [Fact]
    public async Task Change_ShouldTakeAPathTypedInFull_WhenTheFieldIsLeft()
    {
        var cut = RenderPlaces();

        cut.Find("input").Input("japan / kyoto");
        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "japan / kyoto" });

        Assert.Equal(("kyo", "Japan / Kyoto"), (_value, cut.Find("input").GetAttribute("value")));
    }

    [Fact]
    public async Task Change_ShouldPutTheValuesPathBack_WhenTheTextIsNoPath()
    {
        _value = "kyo";
        var cut = RenderPlaces();

        cut.Find("input").Input("Kyo");
        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "Kyo" });

        Assert.Equal(("kyo", "Japan / Kyoto"), (_value, cut.Find("input").GetAttribute("value")));
    }

    [Fact]
    public async Task Change_ShouldNotTakeAPath_WhenAStepOnItIsDisabled()
    {
        var cut = RenderPlaces();

        cut.Find("input").Input("Iceland / Reykjavik");
        var results = cut.FindAll("[data-part=results] [data-part=option]").Count;
        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "Iceland / Reykjavik" });

        Assert.Equal((0, null, ""), (results, _value, cut.Find("input").GetAttribute("value")));
    }

    [Fact]
    public void Items_ShouldReopenTheValuesLevels_WhenTheTreeIsLoadedAgain()
    {
        _value = "tor";
        var cut = RenderPlaces();

        cut.Render(parameters => parameters.Add(field => field.Items, Tree("Ontario province")));

        Assert.True(Option(cut, 0, "Canada").HasAttribute("data-open"));
        Assert.True(Option(cut, 1, "Ontario province").HasAttribute("data-open"));
        Assert.Equal("true", Option(cut, 2, "Toronto").GetAttribute("aria-selected"));
        Assert.Equal("Canada / Ontario province / Toronto", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Typing_ShouldSearchTheTree_WhenItArrivesAfterTheTextWasTyped()
    {
        var cut = Render<TbCascader<string>>(parameters => parameters.Add(field => field.Label, "Place")
            .Add(field => field.Items, []));

        cut.Find("input").Input("tor");
        var before = cut.FindAll("[data-part=status]").Count;
        cut.Render(parameters => parameters.Add(field => field.Items, Places));

        Assert.Equal(1, before);
        Assert.Equal(["Canada / Ontario / Toronto"], cut.FindAll("[data-part=results] [data-part=option]")
            .Select(option => option.TextContent.Trim()));
    }

    [Fact]
    public async Task Helper_ShouldChooseAChoiceByItsTextAsOneLine_WhenTheTextHoldsLineBreaks()
    {
        CascaderItem<string>[] places = [new("New\n    Zealand", "nz") { Children = [new("Otago", "ot")] }];
        var cut = Render<TbCascader<string>>(parameters => parameters.Add(field => field.Label, "Place")
            .Add(field => field.Items, places).Add(field => field.ValueChanged, (string value) => _value = value));

        await cut.Tb().Cascader("Place").ChooseAsync("New Zealand", "Otago");

        Assert.Equal("ot", _value);
    }

    [Fact]
    public async Task Helper_ShouldChooseAPathOrAResult_WhenUsed()
    {
        var cut = RenderPlaces();
        var cascader = cut.Tb().Cascader("Place");

        await cascader.ChooseAsync("Japan", "Kyoto");
        var chosen = (_value, cascader.Text);
        await cascader.ChooseResultAsync("otta", "Canada / Ontario / Ottawa");

        Assert.Equal(("kyo", "Japan / Kyoto"), chosen);
        Assert.Equal(("ott", "Canada / Ontario / Ottawa"), (_value, cascader.Text));
    }

    [Fact]
    public async Task Helper_ShouldRefuse_WhenAChoiceIsMissingOrTheFieldIsDisabled()
    {
        var cut = RenderPlaces();
        var disabled = Render<TbCascader<string>>(parameters => parameters.Add(field => field.Label, "Home")
            .Add(field => field.Items, Places).Add(field => field.Disabled, true));

        var missing = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Cascader("Place").ChooseAsync("Japan", "Nara"));
        await Assert.ThrowsAnyAsync<InvalidOperationException>(
            () => disabled.Tb().Cascader("Home").ChooseAsync("Japan"));

        Assert.Equal("Level 2 has no choice \"Nara\".", missing.Message);
    }

    [Fact]
    public async Task Clear_ShouldEmptyTheFieldAndCloseItsLevels_WhenTheClearButtonIsClicked()
    {
        _value = "tor";
        var cut = RenderPlaces(parameters => parameters.Add(field => field.Clearable, true));

        await cut.Tb().Cascader("Place").ClearAsync();

        Assert.Equal((null, ""), (_value, cut.Find("input").GetAttribute("value")));
        Assert.Single(cut.FindAll("[data-part=column]"));
    }

    [Fact]
    public async Task Render_ShouldShowAValueNoChoiceHasAndOfferToClearIt_WhenItLeftTheTree()
    {
        _value = "par";
        var cut = RenderPlaces(parameters => parameters.Add(field => field.Clearable, true));
        Assert.Equal("par", cut.Find("input").GetAttribute("value"));

        cut.Render(parameters => parameters.Add(field => field.UnmatchedText, code => $"Closed ({code})"));
        Assert.Equal("Closed (par)", cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-searching]"));

        await cut.Find("[data-part=clear]").ClickAsync(new());
        Assert.Null(_value);
    }

    [Fact]
    public void Render_ShouldShowTheNewTextOfAValueNoChoiceHas_WhenItsNameArrivesLater()
    {
        _value = "par";
        var names = new Dictionary<string, string>();
        var cut = RenderPlaces(parameters => parameters.Add(field => field.Clearable, true)
            .Add(field => field.UnmatchedText, code => names.GetValueOrDefault(code, "")));
        Assert.Equal("", cut.Find("input").GetAttribute("value"));

        names["par"] = "Paris (closed)";
        cut.Render();

        Assert.Equal("Paris (closed)", cut.Find("input").GetAttribute("value"));
        Assert.Single(cut.FindAll("[data-part=clear]"));
    }

    [Fact]
    public void Render_ShouldShowTheValuesOwnText_WhenNoChoiceHasItOnAStaticPage()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        _value = "par";

        var cut = RenderPlaces(parameters => parameters.Add(field => field.UnmatchedText, code => $"Closed ({code})"));

        Assert.Equal("par", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Render_ShouldShowTheValuesPath_WhenItsChoicesArriveLater()
    {
        _value = "kyo";
        var cut = RenderPlaces();
        cut.Render(parameters => parameters.Add(field => field.Items, []));
        Assert.Equal("kyo", cut.Find("input").GetAttribute("value"));

        cut.Render(parameters => parameters.Add(field => field.Items, Places));

        Assert.Equal("Japan / Kyoto", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public async Task Change_ShouldKeepAValueNoChoiceHas_WhenTheFieldIsLeftUnchanged()
    {
        _value = "par";
        var cut = RenderPlaces();

        await cut.Find("input").ChangeAsync(new ChangeEventArgs { Value = "par" });

        Assert.Equal(("par", "par"), (_value, cut.Find("input").GetAttribute("value")));
    }

    [Fact]
    public void Render_ShouldLookEmpty_WhenNoChoiceHasAValueTypesDefault()
    {
        var cut = Render<TbCascader<int>>(parameters => parameters.Add(field => field.Label, "Place")
            .Add(field => field.Items, [new("Canada", 1)]).Add(field => field.UnmatchedText, id => $"Closed ({id})"));

        Assert.Equal("", cut.Find("input").GetAttribute("value"));
    }

    [Theory]
    [InlineData(null, "Nothing to choose from")]
    [InlineData("Loading places…", "Loading places…")]
    public void Render_ShouldSayThereIsNothingToChooseFrom_WhenItHasNoItems(string? empty, string expected)
    {
        var cut = RenderPlaces(parameters => parameters.Add(field => field.Labels, new CascaderLabels { Empty = empty }),
            []);

        var status = cut.Find("[data-part=status]");
        Assert.Equal(expected, status.TextContent.Trim());
        Assert.Equal(status.Id, cut.Find("[data-part=column]").GetAttribute("aria-describedby"));
    }

    [Fact]
    public async Task Helper_ShouldChooseAmongTheChoicesTheAppLoads_WhenTheyLoadAsTheListsOpen()
    {
        var opened = new List<bool>();
        IRenderedComponent<TbCascader<string>> cut = null!;
        cut = RenderPlaces(parameters => parameters.Add(field => field.OpenChanged, (bool open) =>
        {
            opened.Add(open);
            cut.Render(loaded => loaded.Add(field => field.Items, Places));
        }), []);

        await cut.Tb().Cascader("Place").ChooseAsync("Japan", "Kyoto");

        Assert.Equal("kyo", _value);
        Assert.Equal([true, false], opened);
        Assert.False(cut.Tb().Cascader("Place").IsOpen);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Open_ShouldOpenTheListsAndReportTheOnesThatStayClosed_WhenTheParentSetsIt(bool opens)
    {
        var handle = JSInterop.SetupModule("./_content/Trailblazor/cascader.js")
            .SetupModule("createCascader", _ => true);
        handle.Setup<bool>("setOpen", _ => true).SetResult(opens);
        var opened = new List<bool>();
        var cut = RenderPlaces(parameters => parameters.Add(field => field.OpenChanged, (bool open) => opened.Add(open)));
        Assert.Empty(handle.Invocations["setOpen"]);

        cut.Render(parameters => parameters.Add(field => field.Open, true));
        cut.Render(parameters => parameters.Add(field => field.Open, true));

        Assert.Equal([true], handle.Invocations["setOpen"].Select(call => call.Arguments[0]));
        Assert.Equal(opens ? [] : [false], opened);
        Assert.Equal(opens, cut.Tb().Cascader("Place").IsOpen);
    }

    private static AngleSharp.Dom.IElement Option(IRenderedComponent<TbCascader<string>> cut, int level, string text) =>
        cut.FindAll($"[data-part=column][data-level='{level}'] [role=option]")
            .Single(option => option.QuerySelector(".tb-cascader__text")!.TextContent == text);

    private IRenderedComponent<TbCascader<string>> RenderPlaces(
        Action<ComponentParameterCollectionBuilder<TbCascader<string>>>? configure = null,
        CascaderItem<string>[]? items = null) => Render<TbCascader<string>>(parameters =>
        {
            parameters.Add(field => field.Label, "Place").Add(field => field.Items, items ?? Places)
                .Add(field => field.Value, _value).Add(field => field.ValueChanged, (string value) => _value = value);
            configure?.Invoke(parameters);
        });
}
