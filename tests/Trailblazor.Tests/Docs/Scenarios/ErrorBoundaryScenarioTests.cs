using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class ErrorBoundaryScenarioTests : BunitContext
{
    public ErrorBoundaryScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task TrailReport_ShouldShow_WhenRetriedAfterTheFirstReadFails()
    {
        var cut = Render<ErrorBoundaryExample>();
        var boundary = cut.Tb().ErrorBoundary();
        Assert.Equal("Something went wrong.", boundary.Message);

        // Retry renders the report again, which reads it a second time.
        await boundary.RetryAsync();

        Assert.Contains("Pine Hollow loop is dry", cut.Markup);
    }
}
