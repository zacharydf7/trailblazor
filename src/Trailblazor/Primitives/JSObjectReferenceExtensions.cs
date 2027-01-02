using System.Text;
using Microsoft.JSInterop;

namespace Trailblazor.Primitives;

internal static class JSObjectReferenceExtensions
{
    // Calls the JS object's own dispose(), then releases the .NET reference to it.
    public static async ValueTask DisposeHandleAsync(this IJSObjectReference handle, params object?[] args)
    {
        try
        {
            await handle.InvokeVoidAsync("dispose", args);
            await handle.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the browser state went with it.
        }
    }

    // Blazor Server takes 32 KB in one message by default, so the Blob the function returns is streamed in pieces.
    public static async Task<byte[]> InvokeBlobAsync(this IJSObjectReference module, string identifier,
        long maxAllowedSize, CancellationToken token, params object?[] args)
    {
        // Blazor's default call timeout applies only to a call made without a token.
        await using var blob = await (token.CanBeCanceled
            ? module.InvokeAsync<IJSStreamReference?>(identifier, token, args)
            : module.InvokeAsync<IJSStreamReference?>(identifier, args));
        // bUnit's loose interop answers null, which components take to mean the browser part isn't there.
        if (blob is null)
        {
            return [];
        }

        await using var stream = await blob.OpenReadStreamAsync(maxAllowedSize, token);
        var bytes = new byte[blob.Length];
        await stream.ReadExactlyAsync(bytes, token);
        return bytes;
    }

    // The text of a Blob made by textBlob in dotnet-call.js, which starts with a byte order mark.
    public static async Task<string> InvokeTextAsync(this IJSObjectReference module, string identifier,
        long maxAllowedSize, CancellationToken token) =>
        Encoding.UTF8.GetString(await module.InvokeBlobAsync(identifier, maxAllowedSize, token)).TrimStart('\uFEFF');
}
