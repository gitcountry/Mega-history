//◆ Scope: Supplies ordered decoder and retirement facts, records inputs and stimulates after decode returns.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal sealed class ScriptedDecodedImage : IDecodedImage
    {
        private readonly ImageDecodeFacts _facts;
        private readonly Queue<DecodeRetirement> _retirements = new Queue<DecodeRetirement>();

        internal ScriptedDecodedImage(ImageDecodeFacts facts, params DecodeRetirement[] retirements)
        {
            _facts = facts;
            foreach (DecodeRetirement retirement in retirements) _retirements.Enqueue(retirement);
        }

        internal Action AfterDecode { get; set; }
        internal int Decodes { get; private set; }
        internal byte[] LastBytes { get; private set; }
        internal MonotonicCut LastCut { get; private set; }
        internal ContentBinding LastBinding { get; private set; }
        internal QualificationReceipt LastReceipt { get; private set; }
        internal int Retirements { get; private set; }
        internal MonotonicCut LastRetireCut { get; private set; }

        public ImageDecodeFacts Decode(byte[] bytes, ContentBinding verified, QualificationReceipt presented, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Decodes++;
            LastBinding = verified;
            LastReceipt = presented;
            LastBytes = bytes;
            LastCut = cut;
            if (AfterDecode != null) AfterDecode();
            return _facts;
        }

        //◆ Invariant:    After the scripted retirement answers are exhausted, later calls repeat the last answer.
        public DecodeRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Retirements++;
            LastRetireCut = cut;
            return _retirements.Count > 1 ? _retirements.Dequeue() : _retirements.Peek();
        }
    }
}
