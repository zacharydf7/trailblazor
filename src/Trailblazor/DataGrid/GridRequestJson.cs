using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trailblazor;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, Converters = [typeof(GridValueJsonConverter)])]
[JsonSerializable(typeof(GridRequest))]
internal sealed partial class GridRequestJson : JsonSerializerContext;

// A filter's or a group's value goes to JSON as text, a number, true or false, an ISO 8601 date or time, an enum's
// name, or a list of those, without reflection. It comes back as a JsonElement, which takes its column's type once
// that is known, as FilterJson does for a grid's saved state.
internal sealed class GridValueJsonConverter : JsonConverter<object>
{
    public override object Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        JsonElement.ParseValue(ref reader);

    public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case JsonElement json:
                json.WriteTo(writer);
                break;
            case bool flag:
                writer.WriteBooleanValue(flag);
                break;
            case double number:
                writer.WriteNumberValue(number);
                break;
            case float number:
                writer.WriteNumberValue(number);
                break;
            case IConvertible when NumberTypes.IsNumber(value.GetType()):
                writer.WriteNumberValue(Convert.ToDecimal(value, CultureInfo.InvariantCulture));
                break;
            case IEnumerable values and not string:
                writer.WriteStartArray();
                foreach (var item in values)
                {
                    if (item is null)
                    {
                        writer.WriteNullValue();
                    }
                    else
                    {
                        Write(writer, item, options);
                    }
                }

                writer.WriteEndArray();
                break;
            default:
                writer.WriteStringValue(TextOf(value));
                break;
        }
    }

    private static string TextOf(object value) => value switch
    {
        string text => text,
        Enum choice => choice.ToString(),
        DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime time => time.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset moment => moment.ToString("O", CultureInfo.InvariantCulture),
        TimeOnly clock => clock.ToString("O", CultureInfo.InvariantCulture),
        Guid id => id.ToString(),
        _ => throw new NotSupportedException($"A grid request can't write a {value.GetType().Name} value to JSON."),
    };
}
