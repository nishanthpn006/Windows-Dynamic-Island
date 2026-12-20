namespace Island.Core.Widgets;

public enum WidgetKind { Cpu, Memory, Gpu, Battery, Network, Clock, Date, Weather }

public sealed record WidgetItem(WidgetKind Kind, bool Enabled = true, bool Expanded = false);
