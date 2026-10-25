// ◆ The persisted monotonic unit, conversion from a TimeProvider timestamp, and the only duration and order derived
//   from persisted coordinates.
using System;

namespace Mega.SharedPrimitives.Derives_ObservationTiming
{
    public static class ObservedDuration
    {
        // [Constraint] a persisted monotonic coordinate counts 100-nanosecond units (TimeSpan ticks, 10^7 per second)
        //   from its clock domain's own origin. The origin is arbitrary, so a coordinate alone means nothing; only a
        //   difference between two coordinates of one domain is a duration. A domain is one producing clock: the one
        //   TimeProvider of one process run, named by an opaque namespace its process acquired once. Repeated readings
        //   of that clock share the domain; independently started processes never do; a stored coordinate keeps its
        //   domain whoever reads it. A cloned live process or VM duplicates the namespace with all other state and is
        //   outside this. A source clock that cannot be converted into the domain (a browser's own timestamps, for
        //   example) gives SourceKnown false, never a guessed tick. Raw TimeProvider timestamps are never persisted;
        //   MonotonicCut keeps them process-local.
        public const long UnitsPerSecond = TimeSpan.TicksPerSecond;

        // [Constraint] floor(timestamp * 10^7 / timestampFrequency), computed without overflow; the conversion adds at
        //   most one unit of error, and an observation's Precision is never finer than max(1 unit, 1 /
        //   timestampFrequency).
        // [Constraint] Precondition: timestampFrequency is positive (ArgumentException otherwise) and the
        //   floor fits a long (OverflowException otherwise). The result is the exact floor for every input, a negative
        //   timestamp included, with no intermediate overflow and no floating point.
        public static long ToPersistedUnits(long timestamp, long timestampFrequency)
        {
            if (timestampFrequency <= 0) throw new ArgumentException("The timestamp frequency must be positive.", nameof(timestampFrequency));
            long whole = timestamp / timestampFrequency;
            long remainder = timestamp % timestampFrequency;
            if (remainder < 0)
            {
                whole--;
                remainder += timestampFrequency;
            }
            long fraction = 0;
            for (int digit = 0; digit < 7; digit++)
            {
                long next = 0;
                long carry = 0;
                for (int times = 0; times < 10; times++)
                {
                    if (carry >= timestampFrequency - remainder)
                    {
                        carry -= timestampFrequency - remainder;
                        next++;
                    }
                    else
                    {
                        carry += remainder;
                    }
                }
                fraction = fraction * 10 + next;
                remainder = carry;
            }
            if (whole < 0) return checked((whole + 1) * UnitsPerSecond + (fraction - UnitsPerSecond));
            return checked(whole * UnitsPerSecond + fraction);
        }

        // [Constraint] later minus earlier, from SourceTick when both sources are known and ReceiptTick otherwise, as
        //   Observed; Unavailable when the clock domains differ or either domain is empty. Never derived from UTC.
        // [Constraint] the result is the delta only; Measured carries no uncertainty. Its uncertainty is
        //   earlier.Precision plus later.Precision, read from the two inputs, which every consumer keeps (they are the
        //   persisted observations it shows and orders). Order by time holds only when the delta's magnitude exceeds
        //   that sum; otherwise the two are unordered by time, and a per-execution sequence (the record's revision or
        //   command order) decides.
        // [Constraint] A null or empty domain, a domain mismatch and a delta that does not fit a TimeSpan are all
        //   Unavailable; a negative delta stays negative.
        public static Measured<TimeSpan> Between(ObservationTime earlier, ObservationTime later)
        {
            var unavailable = new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero);
            if (string.IsNullOrEmpty(earlier.ClockDomain) || !string.Equals(earlier.ClockDomain, later.ClockDomain)) return unavailable;
            bool bothKnown = earlier.SourceKnown && later.SourceKnown;
            long from = bothKnown ? earlier.SourceTick : earlier.ReceiptTick;
            long to = bothKnown ? later.SourceTick : later.ReceiptTick;
            if (to >= 0 && from < 0 && to > long.MaxValue + from) return unavailable;
            if (to < 0 && from >= 0 && to < long.MinValue + from) return unavailable;
            return new Measured<TimeSpan>(Disposition.Observed, new TimeSpan(to - from));
        }
    }
}
