using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class DurationFieldScenarioTests : BunitContext
{
    public DurationFieldScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task Timesheet_ShouldAddUpTheWeekAndSubmitIt_WhenADayIsTypedAndAnotherStepped()
    {
        var cut = Render<DurationFieldTimesheetExample>();
        var total = cut.Find("output");

        // Each day is found by its label. "8:00" would read as eight hours in any language too.
        await cut.Tb().DurationField("Thursday").EnterAsync("8 h");
        Assert.Equal("8 h", cut.Tb().DurationField("Thursday").Text);

        // StepAsync presses Up, here four quarters of an hour.
        await cut.Tb().DurationField("Friday").StepAsync(4);
        Assert.Equal(TimeSpan.FromHours(1), cut.Tb().DurationField("Friday").Value);
        Assert.Equal("Week total: 32 h 45 min", total.TextContent);

        await cut.Tb().Button("Submit timesheet").ClickAsync();
        Assert.Equal("Submitted 32 h 45 min.", cut.FindAll("output")[1].TextContent);
    }
}
