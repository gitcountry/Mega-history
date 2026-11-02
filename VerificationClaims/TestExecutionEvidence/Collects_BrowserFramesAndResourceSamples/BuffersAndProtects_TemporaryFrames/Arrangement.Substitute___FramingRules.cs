//◆ Scripts one JPEG framing answer and records the bounds and bytes the pool handed the rules port.
//◆ Best-known arts: one-collaborator protocol substitute; recorded interaction.
//◇ Minimal sufficiency: one scripted refusal and the received-call record; no decoder, corpus or digest.
using System;
using System.Collections.Generic;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    //◆ Admits until a case scripts a refusal, which every later call then answers. Each call's declared bounds
    //◆  and a copy of the borrowed bytes are retained for the case to read; the borrowed array itself is
    //◆  neither retained nor mutated, as the port requires.
    //◆ This substitute establishes only that the pool reached the rules port with these inputs and honoured
    //◆  its answer. Whether real JPEG bytes pass is the framing rules owner's own claim.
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

        //◆ Runs that action once, inside the next Inspect and before this port answers, so a case can place
        //◆  another public call of the subject exactly at the received-JPEG boundary. The subject holds no lock
        //◆  across this port, so this is an ordinary reentrant call on the offering thread.
        //◆ It is a controlled interleaving at a real port boundary, not an operating-system stall and not a
        //◆  parallel-thread race; what it establishes is stated by its case.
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
