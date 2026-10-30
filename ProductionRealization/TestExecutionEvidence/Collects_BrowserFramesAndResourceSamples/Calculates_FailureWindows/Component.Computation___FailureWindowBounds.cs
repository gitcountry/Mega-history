// ◆ Start minus lead-in, through observed failure, no trailing, clamped to the frozen maximum; overlapping windows
//   allowed.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    internal sealed class FailureWindowBounds : IWindowRules
    {
        public ProtectionSpec OnStart(CaptureTerms terms, TimeSpan lineTimeout, ObservationTime operationStart)
        {
            TimeSpan active = lineTimeout < terms.ActiveProtectionMaximum ? lineTimeout : terms.ActiveProtectionMaximum;
            if (active < TimeSpan.Zero) active = TimeSpan.Zero;
            TimeSpan cap = active > TimeSpan.MaxValue - terms.LeadIn ? TimeSpan.MaxValue : terms.LeadIn + active;
            return new ProtectionSpec(Shifted(operationStart, terms.LeadIn.Ticks, false), cap);
        }

        public WindowDecision OnEnd(CaptureTerms terms, ProtectionSpec protection, BoundaryPhase phase, ObservationTime end)
        {
            if (phase == BoundaryPhase.EndSucceeded || phase == BoundaryPhase.NotPerformed)
                return new WindowDecision(WindowDecisionKind.Release, null, null, false);
            if (phase != BoundaryPhase.EndFailed)
                throw new ArgumentException("Only an ending phase closes a protection.", nameof(phase));
            if (protection.From == null || end == null || protection.Cap < TimeSpan.Zero)
                return new WindowDecision(WindowDecisionKind.Unestablished, protection.From, end, false);
            Measured<TimeSpan> requested = ObservedDuration.Between(protection.From, end);
            if (requested.Disposition != Disposition.Observed || requested.Value < TimeSpan.Zero)
                return new WindowDecision(WindowDecisionKind.Unestablished, protection.From, end, false);
            if (requested.Value > protection.Cap)
            {
                ObservationTime bound = Shifted(protection.From, protection.Cap.Ticks, true);
                if (string.IsNullOrEmpty(bound.ClockDomain))
                    return new WindowDecision(WindowDecisionKind.Unestablished, protection.From, end, false);
                return new WindowDecision(WindowDecisionKind.Window, protection.From, bound, true);
            }
            return new WindowDecision(WindowDecisionKind.Window, protection.From, end, false);
        }

        // [Constraint] moves both monotonic coordinates (the source one only when known) and an observed UTC bracket by
        //   the same amount, keeping domain, shape and precision. A coordinate that cannot be represented becomes an
        //   empty domain, and a bracket that cannot be represented becomes Unavailable UTC; neither is guessed.
        private static ObservationTime Shifted(ObservationTime time, long ticks, bool forward)
        {
            long source = time.SourceTick;
            long receipt = time.ReceiptTick;
            string domain = time.ClockDomain;
            bool sourceKnown = time.SourceKnown;
            try
            {
                checked
                {
                    receipt = forward ? receipt + ticks : receipt - ticks;
                    if (sourceKnown) source = forward ? source + ticks : source - ticks;
                }
            }
            catch (OverflowException)
            {
                domain = "";
                sourceKnown = false;
                source = 0;
                receipt = 0;
            }
            Disposition utcDisposition = time.UtcDisposition;
            DateTimeOffset utcBefore = time.UtcBefore;
            DateTimeOffset utcAfter = time.UtcAfter;
            if (utcDisposition == Disposition.Observed)
            {
                try
                {
                    TimeSpan by = TimeSpan.FromTicks(ticks);
                    utcBefore = forward ? utcBefore.Add(by) : utcBefore.Subtract(by);
                    utcAfter = forward ? utcAfter.Add(by) : utcAfter.Subtract(by);
                }
                catch (ArgumentOutOfRangeException)
                {
                    utcDisposition = Disposition.Unavailable;
                    utcBefore = default(DateTimeOffset);
                    utcAfter = default(DateTimeOffset);
                }
            }
            return new ObservationTime(domain, sourceKnown, source, receipt, utcDisposition, utcBefore, utcAfter, time.Shape, time.Precision);
        }
    }
}
