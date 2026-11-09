//◆ Scope: Orders source observations only when their coordinates establish a strict relation.
//◆ Best-known arts: partial ordering; interval uncertainty.
//◇ Minimal sufficiency: unknown remains unordered; no guessed total chronology.

namespace Mega.SharedPrimitives.Derives_ObservationTiming
{
    public enum OccurrenceOrder { Before, After, Unordered }

    public static class ObservedOrder
    {
        //◆ BoundInference:
        //◆   From:       Before or After.
        //◆   Warrants:   Known same-domain source-tick gap exceeds combined precision. Otherwise, use strictly
        //◆               disjoint, valid UTC brackets. Receipt ticks never establish an occurrence.
        //◆   LeavesOpen: Causation or expectedness.
        //◆ Invariant:    Tick comparison requires each precision to be at least one unit. UTC brackets must be Observed
        //◆               and internally ordered.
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
