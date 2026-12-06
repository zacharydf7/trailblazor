using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class RecurrenceEditorScenarioTests : BunitContext
{
    public RecurrenceEditorScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task Basic_ShouldWriteTheRuleAndShowTheNextWalks_WhenTheWeekdaysAndEndChange()
    {
        var cut = Render<RecurrenceEditorExample>();
        var editor = cut.Tb().RecurrenceEditor("Walk schedule");

        // The helpers find the editor's fields by their place, so the test reads the same in any language.
        await editor.SetWeekdaysAsync(DayOfWeek.Monday, DayOfWeek.Friday);
        await editor.EndAfterAsync(10);

        Assert.Equal("FREQ=WEEKLY;COUNT=10;BYDAY=MO,FR", editor.Rule);
        Assert.Equal("Next: Fri Jun 19, Mon Jun 22, Fri Jun 26", cut.FindAll("output")[1].TextContent);
    }
}
