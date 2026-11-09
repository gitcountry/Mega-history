//◆ Scope:        Scripts one JPEG framing answer and records the bounds and bytes the pool handed the rules port.
//◆ Best-known arts: one-collaborator protocol substitute; recorded interaction.
//◇ Minimal sufficiency: one scripted refusal and the received-call record; no decoder, corpus or digest.
using System;
using System.Collections.Generic;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    //◆ Scope:
    //◆   Owns:       Script framing and record declared bounds and a copy of the borrowed bytes.
    //◆   Excludes:   Retaining or mutating the original buffer, or proving the real JPEG grammar.
    internal sealed class FramingRules : IJpegFramingRules
    {
        private readonly List<byte[]> _inspected = new List<byte[]>();
        private QualificationRefusal _refusal = QualificationRefusal.None;
        private Action _insideInspect;

        internal int Calls { get { return _inspected.Count; } }
        internal long LastMaxBytes { get; private set; }
        internal int LastMaxWidth { get; private set; }
        internal int LastMaxHeight { get; private set; }

        internal void RefuseWith(QualificationRefusal refusal) { _refusal = refusal; }

        //◆ Meaning:
        //◆   From:       The once-only action inside Inspect.
        //◆   Warrants:   It places a reentrant call before the port returns, on the offering thread.
        //◆   Excludes:   An operating-system hold or parallel-thread race.
        internal void DuringInspect(Action once) { _insideInspect = once; }

        internal byte[] Inspected(int call) { return _inspected[call]; }

        public JpegFrameCheck Inspect(byte[] bytes, RepresentationBounds bounds)
        {
            var copy = new byte[bytes.Length];
            for (int i = 0; i < bytes.Length; i++) copy[i] = bytes[i];
            _inspected.Add(copy);
            if (_insideInspect != null)
            {
                Action once = _insideInspect;
                _insideInspect = null;
                once();
            }
            LastMaxBytes = bounds.MaxBytes;
            LastMaxWidth = bounds.MaxWidth;
            LastMaxHeight = bounds.MaxHeight;
            return new JpegFrameCheck(_refusal, true, bounds.MaxWidth, bounds.MaxHeight);
        }
    }
}
