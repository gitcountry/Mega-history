//◆ Scope:        Carries product-neutral observation coordinates and dispositions.
using System;

namespace Mega.SharedPrimitives.Derives_ObservationTiming
{
    public enum Disposition { Observed, Absent, Unavailable }
    public enum TimeShape { Point, Interval }

    public sealed class ObservationTime
    {
        public ObservationTime(string clockDomain, bool sourceKnown, long sourceTick, long receiptTick, Disposition utcDisposition, DateTimeOffset utcBefore, DateTimeOffset utcAfter, TimeShape shape, TimeSpan precision)
        { ClockDomain = clockDomain; SourceKnown = sourceKnown; SourceTick = sourceTick; ReceiptTick = receiptTick; UtcDisposition = utcDisposition; UtcBefore = utcBefore; UtcAfter = utcAfter; Shape = shape; Precision = precision; }
        //◆ Invariant:    Ticks are comparable only in their shared producing clock domain.
        public string ClockDomain { get; }
        public bool SourceKnown { get; }
        //◆ Meaning:
        //◆   From:       SourceTick and ReceiptTick.
        //◆   Warrants:   Occurrence when SourceKnown, and receipt, in persisted 100 ns units.
        public long SourceTick { get; }
        public long ReceiptTick { get; }
        public Disposition UtcDisposition { get; }
        public DateTimeOffset UtcBefore { get; }
        public DateTimeOffset UtcAfter { get; }
        public TimeShape Shape { get; }
        //◆ Invariant:    Precision retains source resolution and read uncertainty, with a one-unit floor.
        public TimeSpan Precision { get; }
    }

    public struct Measured<T>
    {
        public Measured(Disposition disposition, T value) { Disposition = disposition; Value = value; }
        public Disposition Disposition { get; }
        public T Value { get; }
    }
}
