using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;

namespace Trailblazor.Tests.Components;

// The comparer, option groups and chips that the selects and list boxes share.
public class SelectExtrasTests : BunitContext
{
    private static readonly Trail[] Trails = [new(1, "Pine Hollow"), new(2, "Eagle Ridge"), new(3, "Cedar Flats")];

    public SelectExtrasTests() => this.AddTrailblazor();

    // Reference equality, so a trail loaded again matches its option only through a comparer.
    private sealed class Trail(int id, string name)
    {
        public int Id { get; } = id;

        public string Name { get; } = name;

        public Trail Reloaded() => new(Id, Name);
    }

    private sealed class SameId : IEqualityComparer<Trail>
    {
        public bool Equals(Trail? first, Trail? second) => first?.Id == second?.Id;

        public int GetHashCode(Trail trail) => trail.Id;
    }

    [Fact]
    public void Comparer_ShouldMatchAValueLoadedAgain_WhenTheSelectHasOne()
    {
        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Value, Trails[1].Reloaded())
            .Add(select => select.Comparer, new SameId())
            .Add(select => select.ChildContent, (RenderFragment)AddTrails));

        Assert.Equal("true", cut.FindAll("[role=option]")[1].GetAttribute("aria-selected"));
        Assert.Equal("Eagle Ridge", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public void Comparer_ShouldTakeOutAValueLoadedAgain_WhenItsOptionIsClickedInAMultiSelect()
    {
        IReadOnlyList<Trail> chosen = [Trails[0].Reloaded()];
        var cut = Render<TbMultiSelect<Trail>>(parameters => parameters.Add(select => select.Value, chosen)
            .Add(select => select.Comparer, new SameId())
            .Add(select => select.ValueChanged, (IReadOnlyList<Trail> value) => chosen = value)
            .Add(select => select.ChildContent, (RenderFragment)AddTrails));

        cut.FindAll("[role=option]")[0].Click();

        Assert.Empty(chosen);
    }

    [Fact]
    public void Comparer_ShouldMatchAValueLoadedAgain_WhenTheListBoxHasOne()
    {
        var cut = Render<TbMultiListBox<Trail>>(parameters => parameters.Add(list => list.Value, [Trails[2].Reloaded()])
            .Add(list => list.Comparer, new SameId()).Add(list => list.ChildContent, (RenderFragment)AddTrails));

        Assert.Equal("true", cut.FindAll("[role=option]")[2].GetAttribute("aria-selected"));
    }

    [Fact]
    public void Group_ShouldLabelItsOptions_WhenInteractive()
    {
        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.ChildContent,
            (RenderFragment)AddGroups));

        var group = cut.Find("[role=listbox] [role=group]");
        Assert.Equal("North", cut.Find($"#{group.GetAttribute("aria-labelledby")}").TextContent);
        Assert.Equal(2, group.QuerySelectorAll("[role=option]").Length);
    }

    [Fact]
    public void Group_ShouldBeANativeOptionGroup_WhenStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.ChildContent,
            (RenderFragment)AddGroups));

        Assert.Equal(["North", "Valley"], cut.FindAll("select optgroup").Select(group => group.GetAttribute("label")));
    }

    [Fact]
    public async Task Chips_ShouldAnnounceTheOptionsText_WhenAChipThatShowsContentOfItsOwnIsRemoved()
    {
        var host = Render<AnnouncerHost>();
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Chips, true)
            .Add(select => select.Label, "Medals").Add(select => select.Value, ["gold"])
            .Add(select => select.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbOption<string>>(0);
                builder.AddAttribute(1, nameof(TbOption<string>.Value), "gold");
                builder.AddAttribute(2, nameof(TbOption<string>.Text), "Gold");
                builder.AddAttribute(3, nameof(TbOption<string>.ChildContent),
                    (RenderFragment)(content => content.AddMarkupContent(0, "<img src=\"gold.png\" /> gold.png")));
                builder.CloseComponent();
            })));

        await cut.InvokeAsync(() => Toggle().OnRemoveChip(
            cut.Find("[data-part=chip]").GetAttribute("data-option")!, "gold.png Gold"));

        host.WaitForAssertion(() => Assert.Contains("Gold removed", host.Markup));
        Assert.DoesNotContain("gold.png", host.Find("[role=status]").TextContent);
    }

    [Fact]
    public async Task Chips_ShouldRemoveAValueNoOptionHas_WhenTheScriptReportsItsChip()
    {
        var host = Render<AnnouncerHost>();
        var retired = new Trail(9, "Old Mill");
        IReadOnlyList<Trail> chosen = [retired, Trails[0], retired];
        var cut = RenderChips(() => chosen, value => chosen = value);
        cut.Render(parameters => parameters.Add(select => select.UnmatchedText, trail => $"{trail.Name} (retired)"));
        Assert.Equal(["Pine Hollow", "Old Mill (retired)"],
            cut.FindAll("[data-part=chip]").Select(chip => chip.TextContent));

        await cut.InvokeAsync(() => Toggle().OnRemoveChip(
            cut.FindAll("[data-part=chip]")[1].GetAttribute("data-option")!, "Old Mill (retired)"));

        Assert.Equal([Trails[0]], chosen);
        host.WaitForAssertion(() => Assert.Contains("Old Mill (retired) removed", host.Markup));
    }

    [Fact]
    public async Task Chips_ShouldShowEachChoiceAndRemoveTheOneTheScriptReports_WhenOn()
    {
        var host = Render<AnnouncerHost>();
        IReadOnlyList<Trail> chosen = [Trails[0], Trails[2]];
        var cut = RenderChips(() => chosen, value => chosen = value);

        Assert.Equal(["Pine Hollow", "Cedar Flats"], cut.FindAll("[data-part=chip]").Select(chip => chip.TextContent));
        Assert.Equal(2, cut.FindAll("[data-part=chip-remove]").Count);
        Assert.All(cut.FindAll(".tb-chip__label"), text => Assert.Equal("auto", text.GetAttribute("dir")));
        await cut.InvokeAsync(() => Toggle().OnRemoveChip(OptionId(cut, 0), "Pine Hollow"));

        Assert.Equal([Trails[2]], chosen);
        host.WaitForAssertion(() => Assert.Contains("Pine Hollow removed", host.Markup));
    }

    [Fact]
    public async Task Chips_ShouldStayAndOfferNoRemoveButtons_WhenTheSelectIsDisabled()
    {
        IReadOnlyList<Trail> chosen = [Trails[0]];
        var cut = RenderChips(() => chosen, value => chosen = value, disabled: true);

        await cut.InvokeAsync(() => Toggle().OnRemoveChip(cut.FindAll("[role=option]")[0].Id!, "Pine Hollow"));

        Assert.Empty(cut.FindAll("[data-part=chip-remove]"));
        Assert.Equal([Trails[0]], chosen);
    }

    [Fact]
    public async Task Chips_ShouldStayAndOfferNoRemoveButtons_WhenTheSelectIsReadOnly()
    {
        IReadOnlyList<Trail> chosen = [Trails[0]];
        var cut = RenderChips(() => chosen, value => chosen = value);
        cut.Render(parameters => parameters.Add(select => select.ReadOnly, true));

        await cut.InvokeAsync(() => Toggle().OnRemoveChip(cut.FindAll("[role=option]")[0].Id!, "Pine Hollow"));

        Assert.Empty(cut.FindAll("[data-part=chip-remove]"));
        Assert.Equal([Trails[0]], chosen);
    }

    [Fact]
    public void Chips_ShouldOfferNoRemoveButton_WhenTheOptionIsDisabled()
    {
        IReadOnlyList<Trail> chosen = [Trails[0]];
        var cut = Render<TbMultiSelect<Trail>>(parameters => parameters.Add(select => select.Value, chosen)
            .Add(select => select.Chips, true).Add(select => select.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbOption<Trail>>(0);
                builder.AddAttribute(1, nameof(TbOption<Trail>.Value), Trails[0]);
                builder.AddAttribute(2, nameof(TbOption<Trail>.Text), Trails[0].Name);
                builder.AddAttribute(3, nameof(TbOption<Trail>.Disabled), true);
                builder.CloseComponent();
            })));

        Assert.Single(cut.FindAll("[data-part=chip]"));
        Assert.Empty(cut.FindAll("[data-part=chip-remove]"));
    }

    [Fact]
    public async Task Chips_ShouldRemoveOnlyTheNamedOption_WhenTwoRemovalsArriveBeforeTheyRender()
    {
        IReadOnlyList<Trail> chosen = [Trails[0], Trails[1], Trails[2]];
        var cut = RenderChips(() => chosen, value => chosen = value);
        var first = OptionId(cut, 0);
        var second = OptionId(cut, 1);

        await cut.InvokeAsync(async () =>
        {
            await Toggle().OnRemoveChip(first, "Pine Hollow");
            await Toggle().OnRemoveChip(first, "Pine Hollow");
            await Toggle().OnRemoveChip(second, "Eagle Ridge");
        });

        Assert.Equal([Trails[2]], chosen);
    }

    [Fact]
    public void Filter_ShouldPutAFilterBoxAboveTheListInOnePopup_WhenFilterable()
    {
        var cut = Render<TbSelect<Trail>>(parameters => parameters.Add(select => select.Filterable, true)
            .Add(select => select.Labels, new SelectLabels { Filter = "Find a trail", NoResults = "No trails" })
            .Add(select => select.ChildContent, (RenderFragment)AddTrails));

        var popup = cut.Find("[popover]");
        var listbox = popup.QuerySelector("[role=listbox]")!;
        var filter = popup.QuerySelector("[data-part=filter]")!;
        Assert.Equal("combobox", filter.GetAttribute("role"));
        Assert.Equal(listbox.Id, filter.GetAttribute("aria-controls"));
        Assert.Equal("Find a trail", filter.GetAttribute("aria-label"));
        Assert.Equal("No trails", popup.QuerySelector("[role=status]")!.GetAttribute("data-text"));
        Assert.False(listbox.HasAttribute("popover"));
    }

    [Fact]
    public void Filter_ShouldLeaveTheListAsThePopup_WhenNotFilterable()
    {
        var cut = Render<TbMultiSelect<Trail>>(parameters => parameters.Add(select => select.ChildContent,
            (RenderFragment)AddTrails));

        Assert.Equal("auto", cut.Find("[role=listbox]").GetAttribute("popover"));
        Assert.Empty(cut.FindAll("[data-part=filter]"));
    }

    [Fact]
    public void ChosenText_ShouldShowInPlaceOfTheChosenOptionsContent_WhenASelectHasIt()
    {
        var cut = Render<TbSelect<string>>(parameters => parameters.Add(select => select.Label, "Format")
            .Add(select => select.Items, ["Standard (.docx)", "Structured (.json)"])
            .Add(select => select.ChosenText, format => format[..format.IndexOf(" (", StringComparison.Ordinal)])
            .Add(select => select.Value, "Structured (.json)"));

        Assert.Equal("Structured", cut.Find("[data-part=value]").TextContent.Trim());
        Assert.Equal(["Standard (.docx)", "Structured (.json)"],
            cut.FindAll("[role=option]").Select(option => option.TextContent.Trim()));
    }

    [Fact]
    public void ChosenText_ShouldShowForEachChoice_WhenAMultiSelectHasIt()
    {
        var cut = Render<TbMultiSelect<Trail>>(parameters => parameters.Add(select => select.Label, "Trails")
            .Add(select => select.Value, [Trails[0], Trails[2]])
            .Add(select => select.ChosenText, trail => $"#{trail.Id}")
            .Add(select => select.ChildContent, (RenderFragment)AddTrails));

        Assert.Equal("#1, #3", cut.Find("[data-part=value]").TextContent.Trim());
    }

    [Fact]
    public async Task ChosenText_ShouldShowOnTheChipAndBeSaidAsItGoes_WhenAMultiSelectHasChips()
    {
        var host = Render<AnnouncerHost>();
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Chips, true)
            .Add(select => select.Value, ["gold"]).Add(select => select.ChosenText, _ => "Gold")
            .Add(select => select.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbOption<string>>(0);
                builder.AddAttribute(1, nameof(TbOption<string>.Value), "gold");
                builder.AddAttribute(2, nameof(TbOption<string>.Text), "Gold medal");
                builder.AddAttribute(3, nameof(TbOption<string>.ChildContent),
                    (RenderFragment)(content => content.AddMarkupContent(0, "<img src=\"gold.png\" /> Gold medal")));
                builder.CloseComponent();
            })));

        Assert.Equal("Gold", cut.Find("[data-part=chip]").TextContent);
        await cut.InvokeAsync(() => Toggle().OnRemoveChip(cut.Find("[data-part=chip]").GetAttribute("data-option")!,
            "Gold"));

        host.WaitForAssertion(() => Assert.Contains("Gold removed", host.Markup));
    }

    private static string OptionId(IRenderedComponent<TbMultiSelect<Trail>> cut, int chip) =>
        cut.FindAll("[data-part=chip]")[chip].GetAttribute("data-option")!;

    [Fact]
    public async Task Option_ShouldTakeAGivenIdAndKeepItsChipLinkedToIt_WhenTheOptionHasOne()
    {
        IReadOnlyList<string>? chosen = null;
        var cut = Render<TbMultiSelect<string>>(parameters => parameters.Add(select => select.Chips, true)
            .Add(select => select.Value, ["gold"])
            .Add(select => select.ValueChanged, (IReadOnlyList<string> values) => chosen = values)
            .Add(select => select.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbOption<string>>(0);
                builder.AddAttribute(1, nameof(TbOption<string>.Value), "gold");
                builder.AddAttribute(2, "id", "gold-medal");
                builder.AddAttribute(3, nameof(TbOption<string>.ChildContent),
                    (RenderFragment)(content => content.AddContent(0, "Gold")));
                builder.CloseComponent();
            })));

        Assert.Equal("option", Assert.Single(cut.FindAll("#gold-medal")).GetAttribute("role"));
        Assert.Equal("gold-medal", cut.Find("[data-part=chip]").GetAttribute("data-option"));
        await cut.InvokeAsync(() => Toggle().OnRemoveChip("gold-medal", "Gold"));
        Assert.Empty(chosen!);
    }

    private SelectToggle Toggle() =>
        ((DotNetObjectReference<SelectToggle>)JSInterop.Invocations["createSelect"].Single().Arguments[2]!).Value;

    private IRenderedComponent<TbMultiSelect<Trail>> RenderChips(Func<IReadOnlyList<Trail>> value,
        Action<IReadOnlyList<Trail>> changed, bool disabled = false) =>
        Render<TbMultiSelect<Trail>>(parameters => parameters.Add(select => select.Value, value())
            .Add(select => select.Chips, true).Add(select => select.Label, "Trails")
            .Add(select => select.Disabled, disabled)
            .Add(select => select.ValueChanged, changed)
            .Add(select => select.ChildContent, (RenderFragment)AddTrails));

    private static void AddTrails(RenderTreeBuilder builder)
    {
        foreach (var trail in Trails)
        {
            builder.OpenComponent<TbOption<Trail>>(0);
            builder.AddAttribute(1, nameof(TbOption<Trail>.Value), trail);
            builder.AddAttribute(2, nameof(TbOption<Trail>.Text), trail.Name);
            builder.CloseComponent();
        }
    }

    private static void AddGroups(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbOptionGroup>(0);
        builder.AddAttribute(1, nameof(TbOptionGroup.Label), "North");
        builder.AddAttribute(2, nameof(TbOptionGroup.ChildContent), (RenderFragment)(inner =>
        {
            AddOption(inner, Trails[0]);
            AddOption(inner, Trails[1]);
        }));
        builder.CloseComponent();
        builder.OpenComponent<TbOptionGroup>(3);
        builder.AddAttribute(4, nameof(TbOptionGroup.Label), "Valley");
        builder.AddAttribute(5, nameof(TbOptionGroup.ChildContent),
            (RenderFragment)(inner => AddOption(inner, Trails[2])));
        builder.CloseComponent();
    }

    private static void AddOption(RenderTreeBuilder builder, Trail trail)
    {
        builder.OpenComponent<TbOption<Trail>>(0);
        builder.AddAttribute(1, nameof(TbOption<Trail>.Value), trail);
        builder.AddAttribute(2, nameof(TbOption<Trail>.Text), trail.Name);
        builder.CloseComponent();
    }
}
