using System.Text.Json;
using System.Text.Json.Serialization;
using Island.Core.Widgets;

namespace Island.Core.Settings;

/// <summary>A damaged widget section falls back to its defaults without costing the other settings.</summary>
internal sealed class WidgetSectionConverter : JsonConverter<WidgetSettings>
{
    public override WidgetSettings Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        using var section = JsonDocument.ParseValue(ref reader); // consumes the value whatever is in it
        try
        {
            return section.RootElement.Deserialize<WidgetSettings>(options) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public override void Write(Utf8JsonWriter writer, WidgetSettings value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, options);
}
