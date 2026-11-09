//◆ Scope: Stands in for the received framing rule and records exactly what the encoder submitted to it.
//◆ Best-known arts: received-Contract substitute; recorded calls; scripted answer.
//◇ Minimal sufficiency: one scripted answer and a call log; the rule's own correctness is proved in its own home.
using System.Collections.Generic;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Scope:
    //◆   Covers:     Record submitted length, exact bounds and the first two bytes, and return a controlled answer.
    //◆   Excludes:   Real JPEG framing classification and retention of a borrowed buffer.
    internal sealed class FramingRulesSubstitute : IJpegFramingRules
    {
        private readonly object _gate = new object();
        private readonly List<Submitted> _calls = new List<Submitted>(8);
        private JpegFrameCheck _answer = new JpegFrameCheck(QualificationRefusal.None, false, 0, 0);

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

        internal void Answer(QualificationRefusal refusal, bool dimensionsKnown = false, int width = 0, int height = 0)
        {
            lock (_gate) { _answer = new JpegFrameCheck(refusal, dimensionsKnown, width, height); }
        }

        //◆ BoundInference:
        //◆   From:       A Calls snapshot.
        //◆   Warrants:   A fresh sequence in submission order that remains stable while the encoder can still act.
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
