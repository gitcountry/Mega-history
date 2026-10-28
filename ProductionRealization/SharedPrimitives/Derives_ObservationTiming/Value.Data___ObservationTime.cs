// ◆ Product-neutral observation values: when something was observed, and a measured value with its disposition.
using System;

namespace Mega.SharedPrimitives.Derives_ObservationTiming
{
    public enum Disposition { Observed, Absent, Unavailable }
    public enum TimeShape { Point, Interval }

    public sealed class ObservationTime
    {
        public ObservationTime(string clockDomain, bool sourceKnown, long sourceTick, long receiptTick, Disposition utcDisposition, DateTimeOffset utcBefore, DateTimeOffset utcAfter, TimeShape shape, TimeSpan precision)
        { ClockDomain = clockDomain; SourceKnown = sourceKnown; SourceTick = sourceTick; ReceiptTick = receiptTick; UtcDisposition = utcDisposition; UtcBefore = utcBefore; UtcAfter = utcAfter; Shape = shape; Precision = precision; }
        // [Constraint] the producing clock domain of both ticks (ObservedDuration); ticks of different domains are
        //   never compared.
        public string ClockDomain { get; }
        public bool SourceKnown { get; }
        // [Constraint] persisted monotonic units (ObservedDuration: 100 ns from the domain's origin): when the source
        //   says the thing occurred (meaningful only when SourceKnown), and when this process received it.
        public long SourceTick { get; }
        public long ReceiptTick { get; }
        public Disposition UtcDisposition { get; }
        public DateTimeOffset UtcBefore { get; }
        public DateTimeOffset UtcAfter { get; }
        public TimeShape Shape { get; }
        // [Constraint] the uncertainty of the ticks: the source's resolution and the read bracket, never finer than one
        //   unit.
        public TimeSpan Precision { get; }
    }

    public struct Measured<T>
    {
        public Measured(Disposition disposition, T value) { Disposition = disposition; Value = value; }
        public Disposition Disposition { get; }
        public T Value { get; }
    }
}
