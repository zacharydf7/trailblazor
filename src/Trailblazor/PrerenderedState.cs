using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

// What a component keeps while the page prerenders goes to JSON, and comes back from it in the interactive page. The
// app's items go through the JSON metadata it gives, or by reflection without it, which TB019 warns a trimmed app
// about; what wraps them goes through this library's own generated metadata.
internal static class PrerenderedState
{
    // Writes each item, and says whether all of them read the same after the trip. System.Text.Json writes a
    // property it can't set again, such as one with a private setter, and skips it on the way back without an error,
    // so what came back would be missing it. When an item can't make the trip at all, `failure` says why.
    public static bool TryWrite<T>(IEnumerable<T> items, JsonTypeInfo<T>? metadata, out List<JsonElement> written,
        out Exception? failure)
    {
        written = [];
        failure = null;
        try
        {
            foreach (var item in items)
            {
                var json = Write(item, metadata);
                if (!JsonElement.DeepEquals(json, Write(Read(json, metadata), metadata)))
                {
                    return false;
                }

                written.Add(json);
            }

            return true;
        }
        catch (Exception exception) when (IsJsonFailure(exception))
        {
            failure = exception;
            return false;
        }
    }

    // System.Text.Json throws an InvalidOperationException for a type whose constructor it can't match to properties.
    public static bool IsJsonFailure(Exception exception) =>
        exception is JsonException or NotSupportedException or InvalidOperationException;

    public static T Read<T>(JsonElement json, JsonTypeInfo<T>? metadata) =>
        (metadata is null ? ReadByReflection<T>(json) : json.Deserialize(metadata))!;

    public static void Persist<T>(PersistentComponentState state, string key, T kept, JsonTypeInfo<T> metadata) =>
        PersistElement(state, key, JsonSerializer.SerializeToElement(kept, metadata));

    public static bool TryTake<T>(PersistentComponentState state, string key, JsonTypeInfo<T> metadata,
        [NotNullWhen(true)] out T? kept)
    {
        kept = TakeElement(state, key, out var json) ? json.Deserialize(metadata) : default;
        return kept is not null;
    }

    // The end of the warning a component logs for a value that didn't come back, after it has named the type.
    public static string Why(Exception? failure) => failure is null
        ? "don't come back from JSON as they went in. System.Text.Json doesn't set a property with a private "
            + "setter, or one with no setter that no constructor takes; a property computed from the others is "
            + "fine. Use a type with public setters, or with a constructor that takes each property."
        : "can't be written to JSON and read back, for the reason the exception gives.";

    private static JsonElement Write<T>(T item, JsonTypeInfo<T>? metadata) =>
        metadata is null ? WriteByReflection(item) : JsonSerializer.SerializeToElement(item, metadata);

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "TB019 warns a trimmed app that sets "
        + "PrerenderKey without PrerenderJson.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "TB019 warns a trimmed app that sets "
        + "PrerenderKey without PrerenderJson.")]
    private static JsonElement WriteByReflection<T>(T item) =>
        JsonSerializer.SerializeToElement(item, JsonSerializerOptions.Web);

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "TB019 warns a trimmed app that sets "
        + "PrerenderKey without PrerenderJson.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "TB019 warns a trimmed app that sets "
        + "PrerenderKey without PrerenderJson.")]
    private static T? ReadByReflection<T>(JsonElement json) => json.Deserialize<T>(JsonSerializerOptions.Web);

    // The framework's JSON methods take any type, so they are marked as needing reflection, but a JsonElement has a
    // converter of its own and is written as it is.
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "A JsonElement needs no reflection.")]
    private static void PersistElement(PersistentComponentState state, string key, JsonElement json) =>
        state.PersistAsJson(key, json);

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "A JsonElement needs no reflection.")]
    private static bool TakeElement(PersistentComponentState state, string key, out JsonElement json) =>
        state.TryTakeFromJson(key, out json);
}

// The rows a data grid kept, each written as the app's JSON.
internal sealed record PrerenderedRows(string? Asked, List<JsonElement> Items, int TotalCount, bool HasMore,
    bool Uncounted);

// A tree's loaded children, kept with their parent item, since the parent's key may be any object.
internal sealed record PrerenderedChildren(JsonElement Parent, List<JsonElement> Children);

// The events a scheduler kept, with the request they answer.
internal sealed record PrerenderedEvents(string Asked, List<JsonElement> Events);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(PrerenderedRows))]
[JsonSerializable(typeof(List<PrerenderedChildren>))]
[JsonSerializable(typeof(PrerenderedEvents))]
internal sealed partial class PrerenderedJson : JsonSerializerContext;
