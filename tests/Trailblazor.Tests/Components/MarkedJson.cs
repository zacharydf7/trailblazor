using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trailblazor.Tests.Components;

// The prerender tests' source-generated JSON. It writes each string with a mark that only it reads back, so an item
// that skipped it on either side of the trip shows the mark or fails to read.
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, Converters = [typeof(MarkedStringConverter)])]
[JsonSerializable(typeof(TbDataGridPrerenderTests.Hike))]
[JsonSerializable(typeof(TbTreeViewPrerenderTests.Place))]
[JsonSerializable(typeof(TbSchedulerPrerenderTests.Talk))]
internal sealed partial class MarkedJson : JsonSerializerContext;

internal sealed class MarkedStringConverter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetString() is ['~', .. var text] ? text : throw new JsonException("The string has no mark.");

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue($"~{value}");
}
