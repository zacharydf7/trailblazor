using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trailblazor;

/// <summary>Writes a <see cref="Recurrence"/> to JSON as its RRULE text, such as <c>"FREQ=WEEKLY;BYDAY=MO"</c>, and reads
/// it back with <see cref="Recurrence.Parse"/>. System.Text.Json uses it for every <see cref="Recurrence"/>, so an app
/// has nothing to register.</summary>
public sealed class RecurrenceJsonConverter : JsonConverter<Recurrence>
{
    /// <inheritdoc />
    /// <exception cref="JsonException">The JSON isn't an RRULE's text. The message says what's wrong with it.</exception>
    public override Recurrence Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("A recurrence rule in JSON must be a string holding an RRULE, such as \"FREQ=DAILY\".");
        }

        var rule = reader.GetString()!;
        try
        {
            return Recurrence.Parse(rule);
        }
        catch (FormatException exception)
        {
            throw new JsonException($"The recurrence rule \"{rule}\" can't be read. {exception.Message}", exception);
        }
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Recurrence value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
