//◆ Scope:        Rejects JPEG inspection in the loss-only Capture arrangement.
//◆ Best-known arts: fail-fast test double.
//◇ Minimal sufficiency: Any JPEG inspection invalidates the loss-only setup.
using System;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    internal sealed class NoFrameBytes : IJpegFramingRules
    {
        public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
        {
            throw new InvalidOperationException("The loss-only source does not deliver JPEG bytes.");
        }
    }
}
