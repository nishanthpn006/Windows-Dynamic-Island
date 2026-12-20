using System.Text.Json;
using System.Text.Json.Serialization;

namespace Island.Core.Widgets;

public enum WidgetKind { Cpu, Memory, Gpu, Battery, Network, Clock, Date, Weather }

public sealed record WidgetItem(
    [property: JsonConverter(typeof(WidgetKindConverter))] WidgetKind Kind, bool Enabled = true, bool Expanded = false);

public static class WidgetList
{
    private static readonly WidgetItem[] All =
    [
        new(WidgetKind.Cpu), new(WidgetKind.Memory), new(WidgetKind.Gpu, Expanded: true), new(WidgetKind.Battery),
        new(WidgetKind.Network), new(WidgetKind.Clock), new(WidgetKind.Date),
        new(WidgetKind.Weather, Enabled: false), // it goes online, so it is asked for
    ];

    public static IReadOnlyList<WidgetItem> Defaults => All;

    /// <summary>Each widget exactly once, in the order given; missing ones follow as by default.</summary>
    public static IReadOnlyList<WidgetItem> Normalize(IReadOnlyList<WidgetItem>? items) =>
        [.. (items ?? []).Where(i => i is not null && Enum.IsDefined(i.Kind)).Concat(All).DistinctBy(i => i.Kind)];

    /// <summary>One place earlier (-1) or later (1); stays put at either end.</summary>
    public static IReadOnlyList<WidgetItem> Move(IReadOnlyList<WidgetItem> items, WidgetKind kind, int step)
    {
        var list = items.ToList();
        int from = list.FindIndex(i => i.Kind == kind);
        if (from < 0)
            return list;
        var item = list[from];
        list.RemoveAt(from);
        list.Insert(Math.Clamp(from + step, 0, list.Count), item);
        return list;
    }
}

/// <summary>A name this version does not know must not cost the rest of the settings file.</summary>
internal sealed class WidgetKindConverter : JsonConverter<WidgetKind>
{
    public override WidgetKind Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
            reader.Skip();
        return reader.TokenType == JsonTokenType.String && Enum.TryParse(reader.GetString(), out WidgetKind kind)
            ? kind
            : (WidgetKind)(-1); // dropped by Normalize
    }

    public override void Write(Utf8JsonWriter writer, WidgetKind value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
