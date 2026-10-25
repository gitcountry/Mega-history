// ◆ The clock-coordinate rules of this unit: when a read's UTC is usable, and the observation times of a finding and of
//   an independently established exit.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal static class ClockCoordinates
    {
        // [Constraint] UTC is usable only when the read after the timestamp is not earlier than the read before it (no
        //   backward step inside the read) and, when this boot is resolved, the first read is not before the boot.
        internal static bool UtcUsable(RawClock clock)
        {
            if (clock.UtcAfter < clock.UtcBefore) return false;
            return string.IsNullOrEmpty(clock.BootDomain) || clock.UtcBefore >= clock.BootUtc;
        }

        // [Constraint] the timestamp in persisted units (ObservedDuration), and its uncertainty: never finer than one
        //   unit or one timestamp period.
        internal static long Tick(RawClock clock, long frequency) { return ObservedDuration.ToPersistedUnits(clock.Timestamp, frequency); }

        internal static TimeSpan Precision(long frequency)
        {
            long period = (ObservedDuration.UnitsPerSecond + frequency - 1) / frequency;
            return new TimeSpan(period < 1 ? 1 : period);
        }

        // [Constraint] a finding: this process received it at the timestamp; no source time; UTC bracketed by the two
        //   reads, Unavailable when not usable.
        internal static ObservationTime Finding(RawClock clock, long frequency)
        {
            Disposition utc = UtcUsable(clock) ? Disposition.Observed : Disposition.Unavailable;
            return new ObservationTime(clock.BootDomain, false, 0, Tick(clock, frequency), utc, clock.UtcBefore, clock.UtcAfter, TimeShape.Point, Precision(frequency));
        }

        // [Constraint] an exit occurrence the OS recorded as system UTC at its own resolution: UTC Observed as the
        //   interval [exit, exit + resolution] only when the finding's UTC is usable and the exit lies between the
        //   process start and the finding (otherwise the clock moved and the relation is unknown: Unavailable). No
        //   source tick is ever derived from UTC; ReceiptTick is the finding's.
        internal static ObservationTime Exit(RawClock finding, long frequency, DateTimeOffset startUtc, DateTimeOffset exitUtc, TimeSpan resolution)
        {
            bool related = UtcUsable(finding) && exitUtc >= startUtc && exitUtc <= finding.UtcAfter && resolution > TimeSpan.Zero;
            if (!related) return Unestablished(finding, frequency);
            return new ObservationTime(finding.BootDomain, false, 0, Tick(finding, frequency), Disposition.Observed, exitUtc, exitUtc + resolution, TimeShape.Interval, Precision(frequency));
        }

        // [Constraint] no established occurrence: source coordinates and UTC Unavailable; ReceiptTick is the finding's.
        internal static ObservationTime Unestablished(RawClock finding, long frequency)
        {
            return new ObservationTime(finding.BootDomain, false, 0, Tick(finding, frequency), Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, Precision(frequency));
        }
    }
}
