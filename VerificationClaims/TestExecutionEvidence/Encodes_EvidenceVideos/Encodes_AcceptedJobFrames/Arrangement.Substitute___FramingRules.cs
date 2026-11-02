//◆ Stands in for the received framing rule and records exactly what the encoder submitted to it.
//◆ Best-known arts: received-Contract substitute; recorded calls; scripted answer.
//◇ Minimal sufficiency: one scripted answer and a call log; the rule's own correctness is proved in its own home.
using System.Collections.Generic;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ The encoder's promise is that it consults this received rule before anything decodes the bytes, and
    //◆  that a refusal is a definite failure of the session. That is what a case observes here: the recorded
    //◆  submitted length and the exact bounds the encoder derived from the frozen capture terms. Whether the real
    //◆  rule classifies a given JPEG correctly belongs to Checks_JpegFraming's own cases, not here.
    //◆ Nothing is asserted in this arrangement and no borrowed buffer is retained: only the length, the
    //◆  bounds and the first two bytes are copied out, so a case cannot accidentally observe a mutated buffer.
    internal sealed class FramingRulesSubstitute : IJpegFramingRules
    {
        private readonly object _gate = new object();
        private readonly List<Submitted> _calls = new List<Submitted>(8);
        private JpegFrameCheck _answer = new JpegFrameCheck(QualificationRefusal.None, false, 0, 0);

        //◆ One recorded submission: what the encoder actually handed the rule.
        internal sealed class Submitted
        {
            internal Submitted(int length, byte first, byte second, long maxBytes, int maxWidth, int maxHeight)
            { Length = length; First = first; Second = second; MaxBytes = maxBytes; MaxWidth = maxWidth; MaxHeight = maxHeight; }
            internal int Length { get; }
            internal byte First { get; }
            internal byte Second { get; }
            internal long MaxBytes { get; }
            internal int MaxWidth { get; }
            internal int MaxHeight { get; }
        }

        //◆ Scripts the one answer every later submission receives; a case names it before the call it drives.
        internal void Answer(QualificationRefusal refusal, bool dimensionsKnown = false, int width = 0, int height = 0)
        {
            lock (_gate) { _answer = new JpegFrameCheck(refusal, dimensionsKnown, width, height); }
        }

        //◆ The submissions in the order the encoder made them; a fresh list, so a case reads a stable
        //◆  sequence while the owner thread may still be acting.
        internal Submitted[] Calls()
        {
            lock (_gate) { return _calls.ToArray(); }
        }

        public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
        {
            lock (_gate)
            {
                _calls.Add(new Submitted(
                    bytes == null ? -1 : bytes.Length,
                    bytes == null || bytes.Length < 1 ? (byte)0 : bytes[0],
                    bytes == null || bytes.Length < 2 ? (byte)0 : bytes[1],
                    bounds == null ? -1 : bounds.MaxBytes,
                    bounds == null ? -1 : bounds.MaxWidth,
                    bounds == null ? -1 : bounds.MaxHeight));
                return _answer;
            }
        }
    }
}
