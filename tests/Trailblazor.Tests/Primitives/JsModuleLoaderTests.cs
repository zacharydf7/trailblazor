using Bunit;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor.Tests.Primitives;

public class JsModuleLoaderTests : BunitContext
{
    private readonly FakeTimeProvider _time = new();
    private readonly FakeLogger<JsModuleLoader> _logs = new();

    [Fact]
    public async Task ImportAsync_ShouldImportModuleOnce_WhenSamePathIsRequestedTwice()
    {
        JSInterop.SetupModule("./module.js");
        var loader = new JsModuleLoader(JSInterop.JSRuntime);

        var first = await loader.ImportAsync("./module.js");
        var second = await loader.ImportAsync("./module.js");

        Assert.Same(first, second);
        JSInterop.VerifyInvoke("import", calledTimes: 1);
    }

    // A call the browser never answers is canceled at its time limit.
    [Theory, InlineData(false), InlineData(true)]
    public async Task ImportAsync_ShouldTryAgainUntilTheScriptArrives_WhenItCantBeLoaded(bool timedOut)
    {
        // A failed address stays failed in an older browser, so each further try has its own. One that got no answer may
        // still arrive.
        string[] asked = timedOut ? ["./module.js", "./module.js", "./module.js", "./module.js"]
            : ["./module.js", "./module.js?retry=1", "./module.js?retry=2", "./module.js?retry=3"];
        JSInterop.SetupModule(asked[^1]);
        var script = new FailingJSRuntime(JSInterop.JSRuntime,
            timedOut ? new TaskCanceledException() : new JSException("Failed to fetch the module.")) { Failures = 3 };
        using var loader = new JsModuleLoader(script, _time, _logs);

        var first = loader.ImportAsync("./module.js");
        var second = loader.ImportAsync("./module.js");
        _time.Advance(TimeSpan.FromSeconds(1));
        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.False(first.IsCompleted);
        _time.Advance(TimeSpan.FromSeconds(4));

        Assert.Same(await first, await second);
        Assert.Equal(asked, script.Asked);
        var warning = Assert.Single(_logs.Collector.GetSnapshot());
        Assert.Equal((48000, true), (warning.Id.Id, warning.Message.Contains("./module.js", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ImportAsync_ShouldThrowAndLogNothing_WhenTheCircuitIsGone()
    {
        var script = new FailingJSRuntime(JSInterop.JSRuntime, new JSDisconnectedException("The circuit is gone."));
        using var loader = new JsModuleLoader(script, _time, _logs);

        await Assert.ThrowsAsync<JSDisconnectedException>(() => loader.ImportAsync("./module.js"));

        Assert.Equal((1, 0), (script.Asked.Count, _logs.Collector.Count));
    }

    [Fact]
    public async Task ImportOnceAsync_ShouldThrow_WhenTheScriptCantBeLoaded()
    {
        JSInterop.SetupModule("./module.js?retry=1");
        var script = new FailingJSRuntime(JSInterop.JSRuntime, new JSException("Failed to fetch the module."));
        using var loader = new JsModuleLoader(script, _time, _logs);
        await Assert.ThrowsAsync<JSException>(() => loader.ImportOnceAsync("./module.js"));

        var module = await loader.ImportOnceAsync("./module.js");

        Assert.Same(module, await loader.ImportAsync("./module.js"));
        Assert.Equal(2, script.Asked.Count);
    }

    [Fact]
    public async Task Dispose_ShouldStopTryingAgain_WhenAScriptCantBeLoaded()
    {
        var script = new FailingJSRuntime(JSInterop.JSRuntime, new JSException("Failed to fetch the module."));
        var loader = new JsModuleLoader(script, _time, _logs);
        var module = loader.ImportAsync("./module.js");

        loader.Dispose();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => module);
        _time.Advance(TimeSpan.FromMinutes(5));
        Assert.Single(script.Asked);
    }

    [Fact]
    public async Task Dispose_ShouldLogNothing_WhenAScriptIsStillOnItsWay()
    {
        var answer = new TaskCompletionSource();
        var script = new FailingJSRuntime(JSInterop.JSRuntime, new TaskCanceledException()) { Answer = answer.Task };
        var loader = new JsModuleLoader(script, _time, _logs);
        var module = loader.ImportAsync("./module.js");

        loader.Dispose();
        answer.SetResult();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => module);
        Assert.Equal(0, _logs.Collector.Count);
    }

    [Fact]
    public async Task ImportAsync_ShouldImportEachModule_WhenPathsDiffer()
    {
        JSInterop.SetupModule("./first.js");
        JSInterop.SetupModule("./second.js");
        var loader = new JsModuleLoader(JSInterop.JSRuntime);

        await loader.ImportAsync("./first.js");
        await loader.ImportAsync("./second.js");

        JSInterop.VerifyInvoke("import", calledTimes: 2);
    }

    // bUnit can't make a module import fail, so this fails the first ones.
    private sealed class FailingJSRuntime(IJSRuntime inner, Exception exception) : IJSRuntime
    {
        public int Failures { get; init; } = 1;

        // When the browser answers.
        public Task Answer { get; init; } = Task.CompletedTask;

        public List<object?> Asked { get; } = [];

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args)
        {
            Asked.Add(args?[0]);
            await Answer;
            return Asked.Count <= Failures ? throw exception
                : await inner.InvokeAsync<TValue>(identifier, cancellationToken, args);
        }
    }
}
