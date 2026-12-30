namespace Trailblazor.Tests;

public class SearchRunnerTests
{
    // A browser's script can still ask once the field that owns the runner is gone.
    [Fact]
    public async Task Stop_ShouldDoNothing_WhenTheRunnerIsDisposed()
    {
        var runner = new SearchRunner<string>(TimeProvider.System, _ => { }, () => "Searching…", _ => "", () => "Failed");
        await runner.RunAsync("a", 0, _ => Task.FromResult<IEnumerable<string>>(["Ana"]), found => [.. found],
            remote: true, () => null, _ => Task.CompletedTask, () => { });
        runner.Dispose();

        runner.Stop();

        Assert.False(runner.Searching);
    }
}
