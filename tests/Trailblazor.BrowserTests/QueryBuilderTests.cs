using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class QueryBuilderTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Condition_ShouldFilterTheItems_WhenItsFieldComparisonAndValueAreFilledIn(string browser)
    {
        var page = await OpenAsync(browser, "/query-builder");
        var search = page.Tb().QueryBuilder("Trail search");

        await search.AddConditionAsync();
        await search.Condition(1).Select("Field").ChooseAsync("Length km");
        await search.Condition(1).Select("Comparison").ChooseAsync("At least");
        await search.Condition(1).NumberField("Value").EnterAsync("8");

        await Expect(Readout(page)).ToHaveTextAsync("Eagle Ridge, Ridge Loop");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Group_ShouldJoinItsConditionsItsOwnWay_WhenNestedInTheQuery(string browser)
    {
        var page = await OpenAsync(browser, "/query-builder");
        var search = page.Tb().QueryBuilder("Trail search");

        await search.AddConditionAsync();
        await search.Condition(1).Select("Field").ChooseAsync("Loop");
        await search.Condition(1).Select("Value").ChooseAsync("Yes");
        await search.AddGroupAsync();
        await search.JoinAsync(QueryJoin.Or, 1);
        var name = page.GetByRole(AriaRole.Group, new() { Name = "Group 1" })
            .GetByRole(AriaRole.Group, new() { Name = "Condition 1" }).GetByLabel("Value");
        await name.FillAsync("pine");
        await name.PressAsync("Enter");
        await search.AddConditionAsync(1);
        await search.Condition(2, 1).Select("Field").ChooseAsync("Difficulty");
        await search.Condition(2, 1).Select("Value").ChooseAsync("Hard");

        await Expect(Readout(page)).ToHaveTextAsync("Pine Hollow, Ridge Loop");
        await search.RemoveGroupAsync(1);
        await search.RemoveConditionAsync(1);
        await Expect(Readout(page)).ToHaveTextAsync("Pine Hollow, Eagle Ridge, Cedar Flats, Ridge Loop");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Between_ShouldFilterTheItemsInTheRange_WhenBothEndsAreFilledIn(string browser)
    {
        var page = await OpenAsync(browser, "/query-builder");
        var search = page.Tb().QueryBuilder("Trail search");

        await search.AddConditionAsync();
        await search.Condition(1).Select("Field").ChooseAsync("Length km");
        await search.Condition(1).Select("Comparison").ChooseAsync("Between");
        await search.Condition(1).NumberField("Value").EnterAsync("5");
        await search.Condition(1).NumberField("To").EnterAsync("10");

        await Expect(Readout(page)).ToHaveTextAsync("Pine Hollow, Ridge Loop");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Not_ShouldMatchTheItemsAGroupLeavesOut_WhenItsButtonIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/query-builder");
        var search = page.Tb().QueryBuilder("Trail search");

        await search.AddConditionAsync();
        await search.Condition(1).Select("Field").ChooseAsync("Loop");
        await search.Condition(1).Select("Value").ChooseAsync("Yes");
        await search.NotAsync(true);

        await Expect(Readout(page)).ToHaveTextAsync("Eagle Ridge, Cedar Flats");
        await search.NotAsync(false);
        await Expect(Readout(page)).ToHaveTextAsync("Pine Hollow, Ridge Loop");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Focus_ShouldFollowAddedAndRemovedConditions_WhenTheButtonsArePressedWithTheKeyboard(string browser)
    {
        var page = await OpenAsync(browser, "/query-builder");
        var builder = page.GetByRole(AriaRole.Group, new() { Name = "Trail search" });
        var add = builder.GetByRole(AriaRole.Button, new() { Name = "Add condition" });
        await Expect(page.Locator("[data-part=query-builder]")).ToBeVisibleAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await add.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        var field = builder.GetByRole(AriaRole.Group, new() { Name = "Condition 1" }).GetByRole(AriaRole.Combobox,
            new() { Name = "Field" });
        await Expect(field).ToBeFocusedAsync();
        await builder.GetByRole(AriaRole.Button, new() { Name = "Remove condition 1" }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(builder.GetByRole(AriaRole.Group, new() { Name = "Condition 1" })).ToHaveCountAsync(0);
        await Expect(add).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Focus_ShouldMoveToTheNewGroupsMatchList_WhenAddGroupIsPressedWithTheKeyboard(string browser)
    {
        var page = await OpenAsync(browser, "/query-builder");
        var builder = page.GetByRole(AriaRole.Group, new() { Name = "Trail search" });
        await Expect(page.Locator("[data-part=query-builder]")).ToBeVisibleAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        await builder.GetByRole(AriaRole.Button, new() { Name = "Add group" }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(builder.GetByRole(AriaRole.Group, new() { Name = "Group 1" })
            .GetByRole(AriaRole.Combobox, new() { Name = "Match" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldReachEachGroupsControlsInOrder_WhenPressed(string browser)
    {
        var page = await OpenAsync(browser, "/query-builder");
        var search = page.Tb().QueryBuilder("Trail search");
        await search.AddGroupAsync();
        var builder = page.GetByRole(AriaRole.Group, new() { Name = "Trail search" });
        var group = builder.GetByRole(AriaRole.Group, new() { Name = "Group 1" });
        var condition = group.GetByRole(AriaRole.Group, new() { Name = "Condition 1" });
        ILocator Button(ILocator scope, string name) =>
            scope.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
        ILocator List(ILocator scope, string name) =>
            scope.GetByRole(AriaRole.Combobox, new() { Name = name, Exact = true });

        ILocator[] order =
        [
            Button(builder, "Not").First, List(builder, "Match").First, Button(group, "Not"), List(group, "Match"),
            Button(group, "Remove group 1"), List(condition, "Field"), List(condition, "Comparison"),
            condition.GetByRole(AriaRole.Textbox, new() { Name = "Value" }), Button(condition, "Remove condition 1"),
            Button(group, "Add condition"), Button(group, "Add group"), Button(builder, "Add condition").Last,
            Button(builder, "Add group").Last,
        ];
        await order[0].FocusAsync();
        foreach (var next in order.Skip(1))
        {
            await page.Keyboard.PressAsync("Tab");
            await Expect(next).ToBeFocusedAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldSayWhyAButtonCantBeClicked_WhenTheBuilderIsReadOnlyOrDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/query-builder?readOnly=true");
        var search = page.Tb().QueryBuilder("Trail search");
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() => search.AddConditionAsync());
        Assert.Contains("There is no add condition button", missing.Message);
        await search.NotAsync(false);
        var none = await Assert.ThrowsAsync<InvalidOperationException>(() => search.NotAsync(true));
        Assert.Contains("There is no Not button", none.Message);

        await page.GotoAsync(new Uri(new Uri(page.Url), "/query-builder?disabled=true").ToString());
        var off = await Assert.ThrowsAsync<InvalidOperationException>(() => search.AddGroupAsync());
        Assert.Contains("The add group button is off", off.Message);
    }

    private static ILocator Readout(IPage page) =>
        page.GetByRole(AriaRole.Status, new() { Name = "Matches", Exact = true });
}
