//◆ Scope: Derives clock coordinates for findings and independently observed exits.
//◆ Best-known arts: interval uncertainty; explicit clock domains.
//◇ Minimal sufficiency: brackets observations; no continuous clock monitor.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    internal static class ClockCoordinates
    {
        //◆ BoundInference:
        //◆   From:       Usable UTC bracket.
        //◆   Warrants:   The after read did not precede the before read.
        //◆   LeavesOpen: A clock step within or between brackets.
        internal static bool UtcUsable(RawClock clock) { return clock.UtcAfter >= clock.UtcBefore; }

        internal static long Tick(RawClock clock, long frequency) { return ObservedDuration.ToPersistedUnits(clock.Timestamp, frequency); }

        //◆ Invariant:    Persisted precision is at least one unit and one clock period.
        internal static TimeSpan Precision(long frequency)
        {
            long period = (ObservedDuration.UnitsPerSecond + frequency - 1) / frequency;
            return new TimeSpan(period < 1 ? 1 : period);
        }

        //◆ BoundInference:
        //◆   From:       Finding.
        //◆   Warrants:   Receipt timestamp and UTC bracket when usable. Otherwise UTC is Unavailable.
        //◆   LeavesOpen: Source occurrence time.
        internal static ObservationTime Finding(RawClock clock, long frequency)
        {
            Disposition utc = UtcUsable(clock) ? Disposition.Observed : Disposition.Unavailable;
            return new ObservationTime(clock.ClockDomain, false, 0, Tick(clock, frequency), utc, clock.UtcBefore, clock.UtcAfter, TimeShape.Point, Precision(frequency));
        }

        //◆ BoundInference:
        //◆   From:       Observed exit UTC.
        //◆   Warrants:   With usable finding UTC and positive resolution, accept an exit stamp from creation through
        //◆               receipt's upper bound. The interval ends one resolution later and carries no source tick.
        internal static ObservationTime Exit(RawClock finding, long frequency, DateTimeOffset startUtc, DateTimeOffset exitUtc, TimeSpan resolution)
        {
            bool related = UtcUsable(finding) && exitUtc >= startUtc && exitUtc <= finding.UtcAfter && resolution > TimeSpan.Zero;
            if (!related) return Unestablished(finding, frequency);
            return new ObservationTime(finding.ClockDomain, false, 0, Tick(finding, frequency), Disposition.Observed, exitUtc, exitUtc + resolution, TimeShape.Interval, Precision(frequency));
        }

        //◆ BoundInference:
        //◆   From:       Unestablished exit.
        //◆   Warrants:   Receipt coordinates alone.
        internal static ObservationTime Unestablished(RawClock finding, long frequency)
        {
            return new ObservationTime(finding.ClockDomain, false, 0, Tick(finding, frequency), Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, Precision(frequency));
        }
    }
}
