// ◆ Pure protection and failure-window arithmetic over frozen capture terms.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    public interface IWindowRules
    {
        ProtectionSpec OnStart(CaptureTerms terms, System.TimeSpan lineTimeout, ObservationTime operationStart);
        WindowDecision OnEnd(CaptureTerms terms, ProtectionSpec protection, BoundaryPhase phase, ObservationTime end);
    }
}
