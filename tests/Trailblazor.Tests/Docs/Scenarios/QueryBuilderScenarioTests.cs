using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class QueryBuilderScenarioTests : BunitContext
{
    public QueryBuilderScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task TrailSearch_ShouldFilterTheGrid_WhenConditionsAreAddedJoinedAndRemoved()
    {
        var cut = Render<QueryBuilderExample>();
        var search = cut.Tb().QueryBuilder("Trail search");
        var matches = cut.Tb().Grid("Matching trails");

        // Each part of a condition is a field of its own, found by its label.
        await search.AddConditionAsync();
        await search.Condition(1).Select("Field").ChooseAsync("Region");
        await search.Condition(1).TextField("Value").EnterAsync("north");
        Assert.Equal(["Pine Hollow", "Eagle Ridge"], matches.Rows.Select(row => row[0]));

        await search.AddConditionAsync();
        await search.Condition(2).Select("Field").ChooseAsync("Length km");
        await search.Condition(2).Select("Comparison").ChooseAsync("At least");
        await search.Condition(2).NumberField("Value").EnterAsync("10");
        Assert.Equal(["Eagle Ridge"], matches.Rows.Select(row => row[0]));

        // With Or, a trail that meets either condition matches.
        await search.JoinAsync(QueryJoin.Or);
        Assert.Equal(["Pine Hollow", "Eagle Ridge", "Summit Trail"], matches.Rows.Select(row => row[0]));

        await search.RemoveConditionAsync(1);
        Assert.Equal(["Eagle Ridge", "Summit Trail"], matches.Rows.Select(row => row[0]));
    }
}
