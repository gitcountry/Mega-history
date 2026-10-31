//◆ Orders source observations only when their coordinates establish a strict relation.
//◆ Best-known arts: partial ordering; interval uncertainty.
//◇ Minimal sufficiency: unknown remains unordered; no guessed total chronology.
using System;

namespace Mega.SharedPrimitives.Derives_ObservationTiming
{
    public enum OccurrenceOrder { Before, After, Unordered }

    public static class ObservedOrder
    {
        //◆ Before or After only when first and second both have known source coordinates in one clock
        //◆  domain whose difference exceeds their combined precision, or else valid disjoint source UTC intervals;
        //◆  otherwise Unordered. Receipt ticks are never used as occurrence time. Order states sequence only, never
        //◆  cause or expectedness.
        //◆ Precondition: each Precision is at least one unit, as ObservationTime states; a smaller one is
        //◆  not repaired, so the tick comparison then does not apply. A valid UTC interval has Observed disposition and
        //◆  UtcBefore not after UtcAfter; intervals that touch or overlap are Unordered. Shape plays no part.
        public static OccurrenceOrder Compare(ObservationTime first, ObservationTime second)
        {
            if (first.SourceKnown && second.SourceKnown && !string.IsNullOrEmpty(first.ClockDomain)
                && string.Equals(first.ClockDomain, second.ClockDomain)
                && first.Precision.Ticks >= 1 && second.Precision.Ticks >= 1)
            {
                bool secondLater = second.SourceTick >= first.SourceTick;
                ulong gap = secondLater
                    ? unchecked((ulong)second.SourceTick - (ulong)first.SourceTick)
                    : unchecked((ulong)first.SourceTick - (ulong)second.SourceTick);
                ulong combined = (ulong)first.Precision.Ticks + (ulong)second.Precision.Ticks;
                if (gap > combined) return secondLater ? OccurrenceOrder.Before : OccurrenceOrder.After;
            }
            bool firstValid = first.UtcDisposition == Disposition.Observed && first.UtcBefore <= first.UtcAfter;
            bool secondValid = second.UtcDisposition == Disposition.Observed && second.UtcBefore <= second.UtcAfter;
            if (firstValid && secondValid)
            {
                if (first.UtcAfter < second.UtcBefore) return OccurrenceOrder.Before;
                if (second.UtcAfter < first.UtcBefore) return OccurrenceOrder.After;
            }
            return OccurrenceOrder.Unordered;
        }
    }
}
