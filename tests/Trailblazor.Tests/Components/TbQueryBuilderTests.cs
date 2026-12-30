using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbQueryBuilderTests : BunitContext
{
    public TbQueryBuilderTests()
    {
        this.AddTrailblazor();
    }

    public enum Difficulty
    {
        Easy,
        Hard,
    }

    public sealed record Trail(string Name, double LengthKm, DateOnly Opened, bool Loop, Difficulty Difficulty);

    private List<QueryGroup> Raised { get; } = [];

    private QueryGroup Last => Raised[^1];

    private IRenderedComponent<TbQueryBuilder> RenderSearch(
        Action<ComponentParameterCollectionBuilder<TbQueryBuilder>>? configure = null,
        IReadOnlyList<QueryField>? fields = null) =>
        Render<TbQueryBuilder>(parameters =>
        {
            parameters.Add(builder => builder.Label, "Trail search")
                .Add(builder => builder.Fields, fields ?? QueryField.For<Trail>())
                .Add(builder => builder.ValueChanged, (QueryGroup query) => Raised.Add(query));
            configure?.Invoke(parameters);
        });

    private static TbQueryBuilderDriver Search(IRenderedComponent<TbQueryBuilder> cut) =>
        cut.Tb().QueryBuilder("Trail search");

    [Fact]
    public void Render_ShouldShowANamedGroupWithItsJoinAndAddButtons_WhenTheQueryIsEmpty()
    {
        var cut = RenderSearch();

        var root = cut.Find("[data-part=query-builder]");
        Assert.Equal(("group", "Trail search"), (root.GetAttribute("role"), root.GetAttribute("aria-label")));
        Assert.Equal("All of these", cut.Tb().Select("Match").Text);
        Assert.Equal(["Add condition", "Add group"],
            cut.FindAll("[data-part=group-actions] button").Select(button => button.TextContent.Trim()));
        Assert.Empty(cut.FindAll("[data-part=condition]"));
    }

    [Fact]
    public async Task AddConditionAsync_ShouldAddAConditionOnTheFirstFieldThatTakesFocus_WhenClicked()
    {
        var cut = RenderSearch();

        await Search(cut).AddConditionAsync();

        var condition = cut.Find("[data-part=condition]");
        Assert.Equal("Condition 1", condition.GetAttribute("aria-label"));
        Assert.Equal("list", cut.Find("[data-part=conditions]").GetAttribute("role"));
        Assert.Equal("Name", Search(cut).Condition(1).Select("Field").Text);
        Assert.Equal(["Contains", "Doesn't contain", "Starts with", "Ends with", "Is", "Isn't", "Is empty", "Isn't empty"],
            Search(cut).Condition(1).Select("Comparison").Options);
        Assert.NotNull(condition.QuerySelector("[data-part=condition-field] [autofocus], [data-part=condition-field][autofocus], "
            + "[data-part=condition-field] [data-tb-autofocus], [data-part=condition-field][data-tb-autofocus]"));
        Assert.Equal([new GridFilter("Name", FilterOperator.Contains)], Last.Conditions);
    }

    [Fact]
    public async Task Condition_ShouldTakeAComparisonAndValueForItsField_WhenTheUserFillsItIn()
    {
        var cut = RenderSearch();
        await Search(cut).AddConditionAsync();

        await Search(cut).Condition(1).Select("Field").ChooseAsync("Length km");
        await Search(cut).Condition(1).Select("Comparison").ChooseAsync("At least");
        await Search(cut).Condition(1).NumberField("Value").EnterAsync("8");

        Assert.Equal([new GridFilter("LengthKm", FilterOperator.GreaterThanOrEqualTo, 8m)], Last.Conditions);
    }

    [Fact]
    public async Task Condition_ShouldOfferDayComparisonsAndAChoiceList_WhenItsFieldIsADateOrAChoice()
    {
        var cut = RenderSearch();
        await Search(cut).AddConditionAsync();
        await Search(cut).AddConditionAsync();

        await Search(cut).Condition(1).Select("Field").ChooseAsync("Opened");
        await Search(cut).Condition(2).Select("Field").ChooseAsync("Difficulty");
        await Search(cut).Condition(2).Select("Comparison").ChooseAsync("Is any of");
        await Search(cut).Condition(2).Select("Value").ChooseAsync("Easy", "Hard");

        Assert.Equal(["Is", "Isn't", "Before", "On or before", "After", "On or after", "Between", "Is empty",
            "Isn't empty"],
            Search(cut).Condition(1).Select("Comparison").Options);
        Assert.Equal(new GridFilter("Difficulty", FilterOperator.IsAnyOf, new object[] { Difficulty.Easy, Difficulty.Hard }),
            Last.Conditions[1]);
    }

    [Fact]
    public async Task Condition_ShouldOfferIsEmpty_WhenAChoiceOrYesNoFieldCanBeEmpty()
    {
        QueryField level = new("Level", "Level", QueryFieldKind.Choice)
        {
            Choices = [new(Difficulty.Easy, "Easy")], CanBeEmpty = true,
        };
        var cut = RenderSearch(fields: [level, new("Paid", "Paid", QueryFieldKind.YesNo) { CanBeEmpty = true },
            new("Loop", "Loop", QueryFieldKind.YesNo)]);
        await Search(cut).AddConditionAsync();
        await Search(cut).AddConditionAsync();
        await Search(cut).Condition(2).Select("Field").ChooseAsync("Paid");

        Assert.Equal(["Is", "Isn't", "Is any of", "Is none of", "Is empty", "Isn't empty"],
            Search(cut).Condition(1).Select("Comparison").Options);
        Assert.Equal(["Is", "Is empty", "Isn't empty"], Search(cut).Condition(2).Select("Comparison").Options);
        await Search(cut).Condition(1).Select("Comparison").ChooseAsync("Is empty");
        await Search(cut).Condition(2).Select("Field").ChooseAsync("Loop");

        Assert.Equal(new GridFilter("Level", FilterOperator.IsEmpty), Last.Conditions[0]);
        Assert.Single(cut.FindAll("[data-part=condition-value]"));
        Assert.Equal(["Is"], Search(cut).Condition(2).Select("Comparison").Options);
    }

    [Fact]
    public async Task Condition_ShouldTakeARangeInTwoEditors_WhenItsComparisonIsBetween()
    {
        var cut = RenderSearch(parameters => parameters.Add(builder => builder.Labels, new QueryBuilderLabels { To = "Up to" }));
        await Search(cut).AddConditionAsync();
        await Search(cut).AddConditionAsync();
        await Search(cut).Condition(1).Select("Field").ChooseAsync("Length km");
        await Search(cut).Condition(1).NumberField("Value").EnterAsync("5");

        await Search(cut).Condition(1).Select("Comparison").ChooseAsync("Between");
        await Search(cut).Condition(1).NumberField("Up to").EnterAsync("10");
        await Search(cut).Condition(2).Select("Field").ChooseAsync("Opened");
        await Search(cut).Condition(2).Select("Comparison").ChooseAsync("Between");
        await Search(cut).Condition(2).DatePicker("Value").ChooseAsync(new DateOnly(2026, 6, 1));

        Assert.Equal(2, cut.FindAll("[data-part=condition]")[0].QuerySelectorAll("[data-part=condition-value]").Length);
        Assert.Equal([new GridFilter("LengthKm", FilterOperator.Between, new object?[] { null, 10m }),
            new GridFilter("Opened", FilterOperator.Between, new object?[] { new DateOnly(2026, 6, 1), null })],
            Last.Conditions);
        await Search(cut).Condition(1).NumberField("Value").EnterAsync("5");
        Assert.Equal(new GridFilter("LengthKm", FilterOperator.Between, new object?[] { 5m, 10m }), Last.Conditions[0]);
    }

    [Fact]
    public async Task Condition_ShouldKeepItsChoices_WhenItsComparisonSwitchesFromIsAnyOfToIsNoneOf()
    {
        var cut = RenderSearch();
        await Search(cut).AddConditionAsync();
        await Search(cut).Condition(1).Select("Field").ChooseAsync("Difficulty");
        await Search(cut).Condition(1).Select("Comparison").ChooseAsync("Is any of");
        await Search(cut).Condition(1).Select("Value").ChooseAsync("Hard");

        await Search(cut).Condition(1).Select("Comparison").ChooseAsync("Is none of");

        Assert.Equal(["Is", "Isn't", "Is any of", "Is none of"], Search(cut).Condition(1).Select("Comparison").Options);
        Assert.Equal([new GridFilter("Difficulty", FilterOperator.IsNoneOf, new object[] { Difficulty.Hard })],
            Last.Conditions);
    }

    [Fact]
    public void Value_ShouldShowARangesEnds_WhenTheParentSetsABetweenConditionInCodeOrFromJson()
    {
        var saved = JsonSerializer.Deserialize<QueryGroup>(JsonSerializer.Serialize(new QueryGroup
        {
            Conditions = [new("LengthKm", FilterOperator.Between, new object?[] { 5, 10.5 })],
        }))!;

        var cut = RenderSearch(parameters => parameters.Add(builder => builder.Value, new QueryGroup
        {
            Conditions = [new("LengthKm", FilterOperator.Between, new object?[] { 3, null }), saved.Conditions[0]],
        }));

        Assert.Equal(("3", null), (Search(cut).Condition(1).NumberField("Value").Text,
            Search(cut).Condition(1).NumberField("To").Text));
        Assert.Equal(("5", "10.5"), (Search(cut).Condition(2).NumberField("Value").Text,
            Search(cut).Condition(2).NumberField("To").Text));
    }

    private sealed record Rescue(DateTimeOffset Called);

    [Fact]
    public void Value_ShouldShowTheUtcDay_WhenTheParentSetsADateTimeOffsetInCode()
    {
        var lateInDenver = new DateTimeOffset(2026, 5, 3, 22, 0, 0, TimeSpan.FromHours(-6));

        var cut = RenderSearch(parameters => parameters.Add(builder => builder.Value, new QueryGroup
        {
            Conditions = [new("Called", FilterOperator.EqualTo, lateInDenver)],
        }), QueryField.For<Rescue>());

        Assert.Equal(new(2026, 5, 4), Search(cut).Condition(1).DatePicker("Value").Value);
    }

    private static readonly string[] Rangers = ["Ana Ortiz", "Ben Okafor", "Cleo Park"];

    private RenderFragment<QueryValueContext> Lookup(List<QueryValueContext> drawn) => context => builder =>
    {
        drawn.Add(context);
        builder.OpenComponent<TbAutocomplete<string>>(0);
        builder.AddAttribute(1, nameof(TbAutocomplete<string>.AriaLabel), context.Label);
        builder.AddAttribute(2, nameof(TbAutocomplete<string>.Items), Rangers);
        builder.AddAttribute(3, nameof(TbAutocomplete<string>.Value), context.Value as string);
        builder.AddAttribute(4, nameof(TbAutocomplete<string>.ValueChanged),
            EventCallback.Factory.Create<string?>(this, ranger => context.SetValueAsync(ranger)));
        builder.CloseComponent();
    };

    [Fact]
    public async Task ValueTemplate_ShouldTakeTheConditionsValueInTheFieldsOwnEditor_WhenTheFieldHasOne()
    {
        List<QueryValueContext> drawn = [];
        var cut = Render<TbQueryBuilder>(parameters => parameters.Add(builder => builder.Label, "Trail search")
            .Add(builder => builder.Fields, [new QueryField("Ranger", "Ranger", QueryFieldKind.Text)
            {
                ValueTemplate = Lookup(drawn),
            }]).Add(builder => builder.ValueChanged, (QueryGroup query) => Raised.Add(query)));
        await Search(cut).AddConditionAsync();
        await Search(cut).Condition(1).Select("Comparison").ChooseAsync("Is");

        await Search(cut).Condition(1).Autocomplete("Value").ChooseAsync("ben", "Ben Okafor");

        Assert.Equal([new GridFilter("Ranger", FilterOperator.EqualTo, "Ben Okafor")], Last.Conditions);
        Assert.Equal("Ben Okafor", Search(cut).Condition(1).Autocomplete("Value").Text);
        Assert.Equal((FilterOperator.EqualTo, "Ben Okafor", "Value"), (drawn[^1].Operator, drawn[^1].Value,
            drawn[^1].Label));
        Assert.Single(cut.FindAll("[data-part=condition-value]"));
    }

    [Fact]
    public async Task ValueTemplate_ShouldDrawOncePerEndNamedLikeTheBuiltInEditors_WhenTheComparisonIsBetween()
    {
        var cut = Render<TbQueryBuilder>(parameters => parameters.Add(builder => builder.Label, "Trail search")
            .Add(builder => builder.Fields, [new QueryField("Ranger", "Ranger", QueryFieldKind.Number)
            {
                ValueTemplate = Lookup([]),
            }]).Add(builder => builder.ValueChanged, (QueryGroup query) => Raised.Add(query)));
        await Search(cut).AddConditionAsync();

        await Search(cut).Condition(1).Select("Comparison").ChooseAsync("Between");
        await Search(cut).Condition(1).Autocomplete("To").ChooseAsync("cleo", "Cleo Park");

        Assert.Equal(2, cut.FindAll("[data-part=condition-value]").Count);
        Assert.Equal(new GridFilter("Ranger", FilterOperator.Between, new object?[] { null, "Cleo Park" }),
            Last.Conditions[0]);
    }

    [Fact]
    public async Task Condition_ShouldDropItsValue_WhenItsFieldChangesOrItsComparisonTakesNone()
    {
        var cut = RenderSearch();
        await Search(cut).AddConditionAsync();
        await Search(cut).Condition(1).TextField("Value").EnterAsync("ridge");

        await Search(cut).Condition(1).Select("Comparison").ChooseAsync("Is empty");
        Assert.Empty(cut.FindAll("[data-part=condition-value]"));
        Assert.Equal([new GridFilter("Name", FilterOperator.IsEmpty)], Last.Conditions);
        await Search(cut).Condition(1).Select("Comparison").ChooseAsync("Is");
        await Search(cut).Condition(1).TextField("Value").EnterAsync("Ridge loop");
        await Search(cut).Condition(1).Select("Field").ChooseAsync("Loop");

        Assert.Equal([new GridFilter("Loop", FilterOperator.EqualTo)], Last.Conditions);
        Assert.Equal(["Yes", "No"], Search(cut).Condition(1).Select("Value").Options);
    }

    [Fact]
    public async Task AddGroupAsync_ShouldNestAGroupWithAConditionAndItsOwnJoin_WhenClicked()
    {
        var cut = RenderSearch();

        await Search(cut).AddGroupAsync();
        await Search(cut).JoinAsync(QueryJoin.Or, 1);
        await Search(cut).AddConditionAsync(1);

        var group = cut.Find("[data-part=groups] > [data-part=group]");
        Assert.Equal(("Group 1", "2"), (group.GetAttribute("aria-label"), group.GetAttribute("data-level")));
        Assert.Equal(QueryJoin.Or, Last.Groups.Single().Join);
        Assert.Equal(2, Last.Groups.Single().Conditions.Count);
        Assert.Equal(QueryJoin.And, Last.Join);
    }

    [Fact]
    public async Task NotAsync_ShouldPressTheGroupsNotButtonAndCarryItIntoTheQuery_WhenPressed()
    {
        var cut = RenderSearch();
        await Search(cut).AddGroupAsync();

        await Search(cut).NotAsync(true, 1);
        await Search(cut).NotAsync(true, 1);

        var buttons = cut.FindAll("[data-part=group-header] [data-part=not]");
        Assert.Equal(["Not", "Not"], buttons.Select(button => button.TextContent.Trim()));
        Assert.Equal(["false", "true"], buttons.Select(button => button.GetAttribute("aria-pressed")));
        Assert.Equal((false, true), (Last.Not, Last.Groups.Single().Not));
        await Search(cut).NotAsync(true);
        await Search(cut).NotAsync(false, 1);
        Assert.Equal((true, false), (Last.Not, Last.Groups.Single().Not));
    }

    [Fact]
    public void Value_ShouldPressTheNotButton_WhenTheParentSetsAGroupWithNot()
    {
        var cut = RenderSearch(parameters => parameters.Add(builder => builder.Value, new QueryGroup
        {
            Groups = [new() { Not = true, Conditions = [new("Loop", FilterOperator.EqualTo, true)] }],
        }).Add(builder => builder.Labels, new QueryBuilderLabels { Not = "Exclude" }));

        Assert.Equal(["false", "true"],
            cut.FindAll("[data-part=not]").Select(button => button.GetAttribute("aria-pressed")));
        Assert.Contains("Exclude", cut.Find("[data-part=not]").TextContent);
    }

    [Fact]
    public async Task AddGroupAsync_ShouldThrow_WhenTheGroupIsAtTheDeepestLevel()
    {
        var cut = RenderSearch(parameters => parameters.Add(builder => builder.MaxDepth, 2));

        await Search(cut).AddGroupAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Search(cut).AddGroupAsync(1));
    }

    [Fact]
    public async Task Remove_ShouldTakeOutTheConditionOrGroupAndFocusItsGroupsAddButton_WhenClicked()
    {
        var cut = RenderSearch();
        await Search(cut).AddConditionAsync();
        await Search(cut).AddConditionAsync();
        await Search(cut).AddGroupAsync();

        await Search(cut).RemoveConditionAsync(1);
        await Search(cut).RemoveGroupAsync(1);

        Assert.Single(Last.Conditions);
        Assert.Empty(Last.Groups);
        Assert.Equal("Condition 1", cut.Find("[data-part=condition]").GetAttribute("aria-label"));
        Assert.NotEmpty(JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);
    }

    [Fact]
    public async Task Remove_ShouldFocusNothing_WhenTheAppMakesTheBuilderReadOnlyAsItHears()
    {
        IRenderedComponent<TbQueryBuilder> cut = null!;
        cut = Render<TbQueryBuilder>(parameters => parameters.Add(builder => builder.Label, "Trail search")
            .Add(builder => builder.Fields, QueryField.For<Trail>()).Add(builder => builder.Value, Saved)
            .Add(builder => builder.ValueChanged, (QueryGroup _) =>
                cut.Render(changed => changed.Add(builder => builder.ReadOnly, true))));

        await Search(cut).RemoveConditionAsync(1);

        Assert.Empty(cut.FindAll("[data-part=add-condition]"));
        Assert.Empty(JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);
    }

    [Fact]
    public void Value_ShouldShowAQueryReadBackFromJson_WhenTheParentSetsIt()
    {
        var saved = JsonSerializer.Deserialize<QueryGroup>(JsonSerializer.Serialize(new QueryGroup
        {
            Join = QueryJoin.Or,
            Conditions = [new("Difficulty", FilterOperator.EqualTo, Difficulty.Hard), new("Opened",
                FilterOperator.LessThan, new DateOnly(2026, 6, 1))],
            Groups = [new() { Conditions = [new("Loop", FilterOperator.EqualTo, true)] }],
        }))!;

        var cut = RenderSearch(parameters => parameters.Add(builder => builder.Value, saved));

        Assert.Equal("Any of these", cut.Tb().Within(() => cut.Find("[data-part=group-header]")).Select("Match").Text);
        Assert.Equal("Hard", Search(cut).Condition(1).Select("Value").Text);
        Assert.Equal("Before", Search(cut).Condition(2).Select("Comparison").Text);
        Assert.Equal("Yes", Search(cut).Condition(1, 1).Select("Value").Text);
        Assert.Empty(Raised);
    }

    [Fact]
    public async Task Value_ShouldKeepTheUsersEdits_WhenTheParentPassesBackTheQueryItHeard()
    {
        QueryGroup? query = null;
        var cut = Render<TbQueryBuilder>(parameters => parameters.Add(builder => builder.Label, "Trail search")
            .Add(builder => builder.Fields, QueryField.For<Trail>())
            .Add(builder => builder.ValueChanged, (QueryGroup changed) => query = changed));
        await Search(cut).AddConditionAsync();

        cut.Render(parameters => parameters.Add(builder => builder.Value, query));
        await Search(cut).AddConditionAsync();

        Assert.Equal(2, query!.Conditions.Count);
        Assert.Equal(2, cut.FindAll("[data-part=condition]").Count);
    }

    [Fact]
    public async Task RemoveGroupAsync_ShouldFocusTheOuterGroupsAddButton_WhenClicked()
    {
        var cut = RenderSearch();
        await Search(cut).AddGroupAsync();
        var focused = JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count;

        await Search(cut).RemoveGroupAsync(1);

        Assert.Equal(focused + 1, JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
        Assert.Empty(cut.FindAll("[data-part=groups]"));
    }

    [Fact]
    public void Value_ShouldShowItsValues_WhenTheParentBuildsTheQueryInCodeOrWithNumberChoices()
    {
        var levels = new QueryField("Level", "Level", QueryFieldKind.Choice) { Choices = [new(1, "One"), new(2, "Two")] };
        var saved = JsonSerializer.Deserialize<QueryGroup>(JsonSerializer.Serialize(new QueryGroup
        {
            Conditions = [new("Level", FilterOperator.EqualTo, 2)],
        }))!;
        var cut = Render<TbQueryBuilder>(parameters => parameters.Add(builder => builder.Label, "Trail search")
            .Add(builder => builder.Fields, [.. QueryField.For<Trail>(), levels]).Add(builder => builder.Value, new QueryGroup
            {
                Conditions = [new("LengthKm", FilterOperator.EqualTo, 8), new("Opened", FilterOperator.EqualTo,
                    new DateTime(2026, 6, 1, 9, 30, 0)), saved.Conditions[0]],
            }));

        Assert.Equal("8", cut.Find("[data-part=condition] [data-part=condition-value] input").GetAttribute("value"));
        Assert.Equal("Two", Search(cut).Condition(3).Select("Value").Text);
        Assert.Contains("2026", cut.FindAll("[data-part=condition]")[1].QuerySelector("[data-part=condition-value] input")!
            .GetAttribute("value"));
    }

    [Fact]
    public async Task Labels_ShouldReplaceTheListsAndButtonsWords_WhenGiven()
    {
        var cut = RenderSearch(parameters => parameters.Add(builder => builder.Labels, new QueryBuilderLabels
        {
            Match = "Mode", All = "Every", Any = "Some", Field = "Column", Comparison = "Test", Value = "Target",
            Condition = "Rule {0}", Group = "Set {0}", AddCondition = "New rule", AddGroup = "New set",
            RemoveCondition = "Drop rule {0}", RemoveGroup = "Drop set {0}",
        }));

        await Search(cut).AddConditionAsync();
        await Search(cut).AddGroupAsync();

        Assert.Equal("Every", cut.Tb().Within(() => cut.Find("[data-part=group-header]")).Select("Mode").Text);
        Assert.Equal(["Rule 1", "Set 1", "Rule 1"],
            cut.FindAll("[data-part=condition], [data-part=group]").Select(part => part.GetAttribute("aria-label")));
        Assert.Equal(("Name", "Contains"), (Search(cut).Condition(1).Select("Column").Text,
            Search(cut).Condition(1).Select("Test").Text));
        Assert.Null(Search(cut).Condition(1).TextField("Target").Text);
        Assert.Equal("Drop rule 1", cut.Find("[data-part=remove-condition]").GetAttribute("aria-label"));
        Assert.Equal("Drop set 1", cut.Find("[data-part=remove-group]").GetAttribute("aria-label"));
        Assert.Contains("New rule", cut.Find("[data-part=add-condition]").TextContent);
        Assert.Contains("New set", cut.Find("[data-part=add-group]").TextContent);
    }

    [Fact]
    public void Labels_ShouldReplaceTheComparisonsAndChoicesWords_WhenGiven()
    {
        var cut = RenderSearch(parameters => parameters.Add(builder => builder.Labels, new QueryBuilderLabels
        {
            Comparisons = new()
            {
                EqualTo = "=", NotEqualTo = "!=", Contains = "has", DoesNotContain = "lacks", StartsWith = "begins",
                EndsWith = "finishes", LessThan = "<", LessThanOrEqualTo = "<=", GreaterThan = ">",
                GreaterThanOrEqualTo = ">=", IsEmpty = "blank", IsNotEmpty = "filled", IsAnyOf = "one of",
                IsNoneOf = "none of", Between = "from-to",
            },
            Before = "earlier", OnOrBefore = "by", After = "later", OnOrAfter = "from", Yes = "si", No = "nope",
        }).Add(builder => builder.Value, new QueryGroup
        {
            Conditions =
            [
                new("Name", FilterOperator.Contains), new("LengthKm", FilterOperator.EqualTo, 8m),
                new("Opened", FilterOperator.EqualTo, new DateOnly(2026, 6, 1)),
                new("Loop", FilterOperator.EqualTo, true), new("Difficulty", FilterOperator.EqualTo, Difficulty.Easy),
            ],
        }));

        Assert.Equal(["has", "lacks", "begins", "finishes", "=", "!=", "blank", "filled"],
            Search(cut).Condition(1).Select("Comparison").Options);
        Assert.Equal(["=", "!=", "<", "<=", ">", ">=", "from-to", "blank", "filled"],
            Search(cut).Condition(2).Select("Comparison").Options);
        Assert.Equal(["=", "!=", "earlier", "by", "later", "from", "from-to", "blank", "filled"],
            Search(cut).Condition(3).Select("Comparison").Options);
        Assert.Equal(["si", "nope"], Search(cut).Condition(4).Select("Value").Options);
        Assert.Equal(["=", "!=", "one of", "none of"], Search(cut).Condition(5).Select("Comparison").Options);
    }

    [Theory]
    [InlineData("", 3)]
    [InlineData("Trail search", 0)]
    public void Render_ShouldThrow_WhenTheLabelOrDepthIsMissing(string label, int depth)
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbQueryBuilder>(parameters => parameters
            .Add(builder => builder.Label, label).Add(builder => builder.Fields, QueryField.For<Trail>())
            .Add(builder => builder.MaxDepth, depth)));
    }

    // One condition of each kind of field, with a group inside.
    private static QueryGroup Saved => new()
    {
        Conditions =
        [
            new("Name", FilterOperator.Contains, "Ridge"), new("LengthKm", FilterOperator.Between, new object?[] { 5m, 10m }),
            new("Opened", FilterOperator.EqualTo, new DateOnly(2026, 6, 1)), new("Loop", FilterOperator.EqualTo, true),
            new("Difficulty", FilterOperator.IsAnyOf, new object[] { Difficulty.Easy }),
            new("Difficulty", FilterOperator.EqualTo, Difficulty.Hard),
        ],
        Groups = [new() { Not = true, Conditions = [new("Name", FilterOperator.IsEmpty)] }],
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReadOnly_ShouldShowTheQueryWithNothingToAddOrRemove_WhenSetOnTheBuilderOrItsForm(bool onForm)
    {
        var cut = RenderLocked(onForm, readOnly: true);

        var builder = Search(cut);
        Assert.Equal("Ridge", builder.Condition(1).TextField("Value").Text);
        Assert.Empty(cut.FindAll("[data-part=remove-condition], [data-part=remove-group], [data-part=group-actions]"));
        Assert.All(cut.FindAll("[role=combobox], input"), field => Assert.True(
            field.GetAttribute("aria-readonly") == "true" || field.HasAttribute("readonly"), field.OuterHtml));
        // Only the inner group uses Not.
        var not = Assert.Single(cut.FindAll("[data-part=not]"));
        Assert.Equal(("true", "true", "", false), (not.GetAttribute("aria-pressed"), not.GetAttribute("aria-disabled"),
            not.GetAttribute("data-readonly"), not.HasAttribute("disabled")));
        Assert.Null(cut.Find("[data-part=query-builder]").GetAttribute("aria-disabled"));
        await builder.NotAsync(false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => builder.NotAsync(true));
        await Assert.ThrowsAsync<InvalidOperationException>(() => builder.NotAsync(false, 1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => builder.AddConditionAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => builder.RemoveConditionAsync(1));
        Assert.Empty(Raised);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Disabled_ShouldTurnOffEveryFieldAndButton_WhenSetOnTheBuilderOrItsForm(bool onForm)
    {
        var cut = RenderLocked(onForm, disabled: true);

        var builder = Search(cut);
        Assert.Equal("true", cut.Find("[data-part=query-builder]").GetAttribute("aria-disabled"));
        Assert.All(cut.FindAll("[role=combobox], input"), field => Assert.True(
            field.GetAttribute("aria-disabled") == "true" || field.HasAttribute("disabled"), field.OuterHtml));
        Assert.All(cut.FindAll("[data-part=not], [data-part=remove-condition], [data-part=remove-group], "
            + "[data-part=group-actions] button"), button => Assert.True(button.HasAttribute("disabled"), button.OuterHtml));
        await Assert.ThrowsAsync<InvalidOperationException>(() => builder.AddConditionAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => builder.RemoveGroupAsync(1));
        Assert.Empty(Raised);
    }

    // The saved query, locked on the builder or on the form around it.
    private IRenderedComponent<TbQueryBuilder> RenderLocked(bool onForm, bool readOnly = false, bool disabled = false)
    {
        return onForm
            ? Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
                .Add(form => form.ReadOnly, readOnly).Add(form => form.Disabled, disabled)
                .AddChildContent<TbQueryBuilder>(Fill)).FindComponent<TbQueryBuilder>()
            : Render<TbQueryBuilder>(parameters =>
            {
                Fill(parameters);
                parameters.Add(builder => builder.ReadOnly, readOnly).Add(builder => builder.Disabled, disabled);
            });

        void Fill(ComponentParameterCollectionBuilder<TbQueryBuilder> parameters) => parameters
            .Add(search => search.Label, "Trail search").Add(search => search.Fields, QueryField.For<Trail>())
            .Add(search => search.Value, Saved).Add(search => search.ValueChanged, (QueryGroup query) => Raised.Add(query));
    }

    [Fact]
    public void FormReadOnly_ShouldBringBackTheButtons_WhenTheFormTurnsItOff()
    {
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.Model, new object())
            .Add(form => form.ReadOnly, true).AddChildContent<TbQueryBuilder>(builder => builder
                .Add(search => search.Label, "Trail search").Add(search => search.Fields, QueryField.For<Trail>())));
        Assert.Empty(cut.FindAll("[data-part=add-condition]"));

        cut.Render(parameters => parameters.Add(form => form.ReadOnly, false));

        Assert.Single(cut.FindAll("[data-part=add-condition]"));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ValueTemplate_ShouldHearItsLockedStateAndChangeNothing_WhenTheBuilderIsLocked(bool readOnly,
        bool disabled)
    {
        QueryValueContext? context = null;
        var ranger = new QueryField("Ranger", "Ranger", QueryFieldKind.Text)
        {
            ValueTemplate = given => { context = given; return _ => { }; },
        };
        var cut = RenderSearch(parameters => parameters
            .Add(builder => builder.Value, new QueryGroup { Conditions = [new("Ranger", FilterOperator.EqualTo, "Ana")] })
            .Add(builder => builder.ReadOnly, readOnly).Add(builder => builder.Disabled, disabled), [ranger]);

        await cut.InvokeAsync(() => context!.SetValueAsync("Ben"));

        Assert.Equal((readOnly, disabled, "Ana"), (context!.ReadOnly, context.Disabled, context.Value));
        Assert.Empty(Raised);
    }

    [Fact]
    public async Task Value_ShouldKeepAConditionOnAMissingFieldThatCanOnlyBeRemoved_WhenTheQueryChanges()
    {
        var gone = new GridFilter("Region", FilterOperator.EqualTo, "North");
        var cut = RenderSearch(parameters => parameters.Add(builder => builder.Value, new QueryGroup
        {
            Conditions = [gone, new("Name", FilterOperator.Contains, "Ridge")],
        }));

        Assert.Equal("The field “Region” isn't available.", cut.Find("[data-part=missing-field]").TextContent.Trim());
        Assert.Empty(cut.Find("[data-part=condition]").QuerySelectorAll("[role=combobox], input"));
        await Search(cut).Condition(2).TextField("Value").EnterAsync("Loop");
        Assert.Equal([gone, new GridFilter("Name", FilterOperator.Contains, "Loop")], Last.Conditions);

        await Search(cut).RemoveConditionAsync(1);
        Assert.Equal([new GridFilter("Name", FilterOperator.Contains, "Loop")], Last.Conditions);
    }

    [Fact]
    public async Task Fields_ShouldFillInTheSavedConditions_WhenTheyArriveAfterTheQuery()
    {
        var saved = JsonSerializer.Deserialize<QueryGroup>(JsonSerializer.Serialize(Saved))!;
        var cut = RenderSearch(parameters => parameters.Add(builder => builder.Value, saved), []);
        Assert.Equal(7, cut.FindAll("[data-part=missing-field]").Count);
        Assert.All(cut.FindAll("[data-part=group-actions] button"), button => Assert.Equal(("true", false),
            (button.GetAttribute("aria-disabled"), button.HasAttribute("disabled"))));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Search(cut).AddConditionAsync());

        cut.Render(parameters => parameters.Add(builder => builder.Fields, QueryField.For<Trail>()));

        Assert.Empty(cut.FindAll("[data-part=missing-field]"));
        Assert.Equal(5m, Search(cut).Condition(2).NumberField("Value").Value);
        Assert.Equal("Hard", Search(cut).Condition(6).Select("Value").Text);
        await Search(cut).AddConditionAsync();
        Assert.Equal(new GridFilter("Name", FilterOperator.Contains), Last.Conditions[^1]);
    }

    [Fact]
    public void Choices_ShouldShowTheSavedChoice_WhenTheyArriveAfterTheQuery()
    {
        var saved = JsonSerializer.Deserialize<QueryGroup>("""
            {"Conditions":[{"Column":"Level","Operator":"EqualTo","Value":1}]}
            """)!;
        var level = new QueryField("Level", "Level", QueryFieldKind.Choice);
        var cut = RenderSearch(parameters => parameters.Add(builder => builder.Value, saved), [level]);
        Assert.Null(Search(cut).Condition(1).Select("Value").Text);

        cut.Render(parameters => parameters.Add(builder => builder.Fields,
            [level with { Choices = [new(Difficulty.Easy, "Easy"), new(Difficulty.Hard, "Hard")] }]));

        Assert.Equal("Hard", Search(cut).Condition(1).Select("Value").Text);
    }

    [Fact]
    public void ValueTemplate_ShouldGetASavedValueAsText_WhenItsChoiceFieldHasNoChoices()
    {
        object? value = null;
        var saved = JsonSerializer.Deserialize<QueryGroup>("""
            {"Conditions":[{"Column":"Ranger","Operator":"EqualTo","Value":"Ana"}]}
            """)!;
        var ranger = new QueryField("Ranger", "Ranger", QueryFieldKind.Choice)
        {
            ValueTemplate = given => { value = given.Value; return _ => { }; },
        };

        RenderSearch(parameters => parameters.Add(builder => builder.Value, saved), [ranger]);

        Assert.Equal("Ana", value);
    }
}
