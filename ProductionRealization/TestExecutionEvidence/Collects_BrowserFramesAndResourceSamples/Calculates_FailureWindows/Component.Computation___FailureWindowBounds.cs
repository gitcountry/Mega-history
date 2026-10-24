// ◆ Start minus lead-in, through observed failure, no trailing, clamped to the frozen maximum; overlapping windows
//   allowed.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    internal sealed class FailureWindowBounds : IWindowRules
    {
        public ProtectionSpec OnStart(CaptureTerms terms, TimeSpan lineTimeout, ObservationTime operationStart) { throw new NotImplementedException(); }
        public WindowDecision OnEnd(CaptureTerms terms, ProtectionSpec protection, BoundaryPhase phase, ObservationTime end) { throw new NotImplementedException(); }
    }
}
