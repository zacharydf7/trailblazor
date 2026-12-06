using Bunit;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor.Tests.Primitives;

public class JSObjectReferenceExtensionsTests : BunitContext
{
    [Fact]
    public async Task DisposeHandleAsync_ShouldCallJsDispose_WhenCalled()
    {
        var handleInterop = JSInterop.SetupModule("./handle.js");
        handleInterop.SetupVoid("dispose").SetVoidResult();
        var handle = await JSInterop.JSRuntime.InvokeAsync<IJSObjectReference>("import", "./handle.js");

        await handle.DisposeHandleAsync();

        handleInterop.VerifyInvoke("dispose");
    }

    [Fact]
    public async Task DisposeHandleAsync_ShouldNotThrow_WhenCircuitIsDisconnected()
    {
        var handleInterop = JSInterop.SetupModule("./handle.js");
        handleInterop.SetupVoid("dispose").SetException(new JSDisconnectedException("The circuit is gone."));
        var handle = await JSInterop.JSRuntime.InvokeAsync<IJSObjectReference>("import", "./handle.js");

        var exception = await Record.ExceptionAsync(() => handle.DisposeHandleAsync().AsTask());

        Assert.Null(exception);
    }

    [Fact]
    public async Task InvokeBlobAsync_ShouldReadTheBlobAndReleaseIt_WhenCalled()
    {
        var blob = new BlobReference([1, 2, 3]);
        var blobInterop = JSInterop.SetupModule("./blob.js");
        blobInterop.Setup<IJSStreamReference>("makeBlob", _ => true).SetResult(blob);
        var module = await JSInterop.JSRuntime.InvokeAsync<IJSObjectReference>("import", "./blob.js");

        var bytes = await module.InvokeBlobAsync("makeBlob", 3, CancellationToken.None, "png");

        Assert.Equal([1, 2, 3], bytes);
        Assert.Equal(["png"], blobInterop.VerifyInvoke("makeBlob").Arguments);
        Assert.True(blob.Released);
    }

    [Fact]
    public async Task InvokeBlobAsync_ShouldRefuseTheBlobAndReleaseIt_WhenLargerThanAllowed()
    {
        var blob = new BlobReference([1, 2, 3]);
        var module = await BlobModuleAsync(blob);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            module.InvokeBlobAsync("makeBlob", 2, CancellationToken.None));

        Assert.True(blob.Released);
    }

    [Fact]
    public async Task InvokeBlobAsync_ShouldStopAndReleaseTheBlob_WhenCanceled()
    {
        var blob = new BlobReference([1, 2, 3]);
        var blobInterop = JSInterop.SetupModule("./blob.js");
        blobInterop.Setup<IJSStreamReference>("makeBlob", _ => true).SetResult(blob);
        var module = await JSInterop.JSRuntime.InvokeAsync<IJSObjectReference>("import", "./blob.js");
        var token = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => module.InvokeBlobAsync("makeBlob", 3, token));

        Assert.Equal(token, blobInterop.VerifyInvoke("makeBlob").CancellationToken);
        Assert.True(blob.Released);
    }

    [Fact]
    public async Task InvokeBlobAsync_ShouldReturnNoBytes_WhenTheScriptReturnsNoBlob()
    {
        JSInterop.SetupModule("./blob.js").Mode = JSRuntimeMode.Loose;
        var module = await JSInterop.JSRuntime.InvokeAsync<IJSObjectReference>("import", "./blob.js");

        Assert.Empty(await module.InvokeBlobAsync("makeBlob", 3, CancellationToken.None));
    }

    private async Task<IJSObjectReference> BlobModuleAsync(BlobReference blob)
    {
        JSInterop.SetupModule("./blob.js").Setup<IJSStreamReference>("makeBlob", _ => true).SetResult(blob);
        return await JSInterop.JSRuntime.InvokeAsync<IJSObjectReference>("import", "./blob.js");
    }
}
