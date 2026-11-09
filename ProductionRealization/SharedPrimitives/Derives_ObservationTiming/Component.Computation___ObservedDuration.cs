//◆ Scope: Derives persisted monotonic coordinates and same-domain durations without guessing source time.
//◆ Best-known arts: integer unit conversion; explicit clock domains.
//◇ Minimal sufficiency: no floating-point conversion or UTC-derived duration.
using System;

namespace Mega.SharedPrimitives.Derives_ObservationTiming
{
    public static class ObservedDuration
    {
        //◆ BoundInference:
        //◆   From:       Persisted monotonic coordinate.
        //◆   Warrants:   100 ns units from the origin of its named producing clock, and never elapsed time
        //◆               without a second coordinate from the same domain.
        public const long UnitsPerSecond = TimeSpan.TicksPerSecond;

        //◆ Invariant:    Floor the exact timestamp × 10^7 / frequency, including negative timestamps.
        //◆ Precondition: Frequency is positive and the floored result fits in Int64.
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

        //◆ BoundInference:
        //◆   From:       Observed duration.
        //◆   Warrants:   Signed same-domain delta, from source ticks if both are known and receipt ticks
        //◆               otherwise, never UTC-derived.
        //◆   LeavesOpen: Order within the inputs’ combined precision.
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
