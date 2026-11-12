//◆ Scope: Supplies framing-only answers and records the snapshot passed to the pure JPEG port.
using System;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal sealed class ScriptedJpegFraming : IJpegFramingRules
    {
        internal JpegFrameCheck Answer { get; set; } = new JpegFrameCheck(QualificationRefusal.None, false, 0, 0);
        internal Action AfterInspect { get; set; }
        internal int Calls { get; private set; }
        internal byte[] LastBytes { get; private set; }
        internal RepresentationBounds LastBounds { get; private set; }

        public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
        {
            Calls++;
            LastBytes = bytes;
            LastBounds = bounds;
            if (AfterInspect != null) AfterInspect();
            return Answer;
        }
    }
}
