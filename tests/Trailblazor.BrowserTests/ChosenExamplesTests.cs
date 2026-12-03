namespace Trailblazor.BrowserTests;

public class ChosenExamplesTests
{
    [Fact]
    public void Choose_ShouldKeepOnlyTheNamedExamples_WhenGivenAList() =>
        Assert.Equal(["calendar", "kanban"], ChosenExamples.Choose(" calendar, kanban ,") ?? []);

    [Theory]
    [InlineData(null), InlineData(""), InlineData(" ")]
    public void Choose_ShouldKeepEveryExample_WhenGivenNoList(string? list) => Assert.Null(ChosenExamples.Choose(list));

    [Fact]
    public void Choose_ShouldThrowNamingTheUnknownExample_WhenGivenANameTheCatalogDoesNotHave()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ChosenExamples.Choose("kanban,kanbn"));

        Assert.Contains("kanbn,", error.Message);
        Assert.DoesNotContain("kanban,", error.Message);
    }

    [Theory]
    [InlineData("http://127.0.0.1:5000/examples/data-grid", "data-grid")]
    [InlineData("http://127.0.0.1:5000/popped/examples/tabs?mode=server", "tabs")]
    [InlineData("http://127.0.0.1:5001/components/scheduler#time-zones", "scheduler")]
    [InlineData("http://127.0.0.1:5000/tab-variants", null)]
    [InlineData("http://127.0.0.1:5001/components", null)]
    public void ExampleOf_ShouldReadTheExampleFromItsPage_WhenGivenAnAddress(string address, string? example) =>
        Assert.Equal(example, ChosenExamples.ExampleOf(new Uri(address)));
}
