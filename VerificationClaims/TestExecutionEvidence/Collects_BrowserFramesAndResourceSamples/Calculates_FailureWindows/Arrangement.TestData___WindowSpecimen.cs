// ◆ Closed capture terms and observation times for the failure-window cases; every value is a literal arrangement.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    internal static class WindowSpecimen
    {
        internal const long Second = 10000000L;
        internal const string Domain = "boot-a";

        internal static CaptureTerms Terms(TimeSpan leadIn, TimeSpan activeMaximum)
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(100), 1280, 720, 70, 200000, leadIn, activeMaximum, 600, 8, 6000, 1000000000, 0, TimeSpan.FromSeconds(1), 50);
        }

        // [Constraint] the v1 terms: a 10-second lead-in and a 90-second active-protection maximum.
        internal static CaptureTerms FrozenTerms()
        {
            return Terms(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90));
        }

        // [Constraint] a fully known point: the source tick is the given second of the domain, the receipt tick three
        //   seconds later, and UTC is observed as that second after 2026-10-25T12:00:00Z (a one millisecond bracket).
        internal static ObservationTime At(long seconds)
        {
            DateTimeOffset utc = new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero).AddSeconds(seconds);
            return new ObservationTime(Domain, true, seconds * Second, (seconds + 3) * Second, Disposition.Observed, utc, utc.AddMilliseconds(1), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        // [Constraint] the same shape as At with every coordinate chosen by the case; UTC is not observed.
        internal static ObservationTime Ticks(string domain, bool sourceKnown, long sourceTick, long receiptTick)
        {
            return new ObservationTime(domain, sourceKnown, sourceTick, receiptTick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
    }
}
