// ◆ Technical root Support: the one persisted monotonic unit, its conversion from a TimeProvider timestamp, and the
//   only duration and order derived from persisted coordinates.
using System;

namespace Mega.Support.Observation
{
    public static class ObservedDuration
    {
        // [Constraint] a persisted monotonic coordinate counts 100-nanosecond units (TimeSpan ticks, 10^7 per second)
        //   from its clock domain's own origin. The origin is arbitrary (Windows: the performance counter's zero, near
        //   boot), so a coordinate alone means nothing; only a difference between two coordinates of one domain is a
        //   duration. A domain is one boot of one machine, named by the host from the boot time; every process on that
        //   boot shares it (the performance counter is system-wide). A source clock that cannot be converted into the
        //   domain (a browser's own timestamps, for example) gives SourceKnown false, never a guessed tick. Raw
        //   TimeProvider timestamps are never persisted; MonotonicCut keeps them process-local.
        public const long UnitsPerSecond = TimeSpan.TicksPerSecond;

        // [Constraint] floor(timestamp * 10^7 / timestampFrequency), computed without overflow; the conversion adds at
        //   most one unit of error, and an observation's Precision is never finer than max(1 unit, 1 /
        //   timestampFrequency).
        public static long ToPersistedUnits(long timestamp, long timestampFrequency) { throw new NotImplementedException(); }

        // [Constraint] later minus earlier, from SourceTick when both sources are known and ReceiptTick otherwise, as
        //   Observed; Unavailable when the clock domains differ or either domain is empty. Never derived from UTC.
        // [Constraint] the result is the delta only; Measured carries no uncertainty. Its uncertainty is
        //   earlier.Precision plus later.Precision, read from the two inputs, which every consumer keeps (they are the
        //   persisted observations it shows and orders). Order by time holds only when the delta's magnitude exceeds
        //   that sum; otherwise the two are unordered by time, and a per-execution sequence (the record's revision or
        //   command order) decides.
        public static Measured<TimeSpan> Between(ObservationTime earlier, ObservationTime later) { throw new NotImplementedException(); }
    }
}
