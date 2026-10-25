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
        WindowDecision OnEnd(CaptureTerms terms, ProtectionSpec protection, BoundaryPhase phase, ObservationTime end);
    }
}
