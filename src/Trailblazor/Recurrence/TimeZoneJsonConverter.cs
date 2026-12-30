using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trailblazor;

/// <summary>Writes a <see cref="TimeZoneInfo"/> to JSON as its IANA ID, such as <c>"America/New_York"</c>, even when the
/// zone has a Windows ID, and reads it back. A zone with no IANA ID, such as a custom one, is written as its own ID,
/// which reads back only where the system knows it. A <see cref="RecurrenceSeries"/> uses it for its zone. To use it for
/// a zone in a type of the app's own, put <c>[JsonConverter(typeof(TimeZoneJsonConverter))]</c> on the property.
/// </summary>
public sealed class TimeZoneJsonConverter : JsonConverter<TimeZoneInfo>
{
    /// <inheritdoc />
    /// <exception cref="JsonException">The JSON isn't the ID of a time zone this system knows.</exception>
    public override TimeZoneInfo Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("A time zone in JSON must be a string holding its ID, such as \"America/New_York\".");
        }

        var id = reader.GetString()!;
        return TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone
            : throw new JsonException($"The time zone \"{id}\" isn't known on this system.");
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, TimeZoneInfo value, JsonSerializerOptions options) =>
        writer.WriteStringValue(!value.HasIanaId && TimeZoneInfo.TryConvertWindowsIdToIanaId(value.Id, out var iana)
            ? iana : value.Id);
}
