// ◆ Pure protection and failure-window arithmetic over frozen capture terms.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    public interface IWindowRules
    {
        // [Constraint] the protected span starts at operationStart minus terms.LeadIn and includes that lead-in plus
        //   an active part after operationStart bounded by lineTimeout and terms.ActiveProtectionMaximum (which
        //   excludes the lead-in), so a 10-second lead-in and a 90-second active part protect 100 seconds, never a
        //   total capped at 90.
        ProtectionSpec OnStart(CaptureTerms terms, System.TimeSpan lineTimeout, ObservationTime operationStart);
        // [Constraint] Precondition: phase is an ending phase (EndSucceeded, EndFailed or NotPerformed); Start is
        //   refused with ArgumentException. EndSucceeded and NotPerformed answer Release. EndFailed measures the span
        //   from protection.From to end and answers:
        //   - Window from protection.From through end, when the span is established and not negative; shortened to
        //     protection.From plus protection.Cap (Clamped true) only when it is longer than the cap, so a span of
        //     exactly the cap or of zero is not clamped;
        //   - Unestablished, with protection.From and end unchanged and Clamped false, when the span cannot be
        //     established (unavailable or foreign clock domain, arithmetic failure), is negative, the protection is
        //     malformed (ProtectionSpec states its validity), or end is null (To stays null). No end is synthesized,
        //     and a caller records the gap rather than submitting or widening anything.
        WindowDecision OnEnd(CaptureTerms terms, ProtectionSpec protection, BoundaryPhase phase, ObservationTime end);
    }
}
