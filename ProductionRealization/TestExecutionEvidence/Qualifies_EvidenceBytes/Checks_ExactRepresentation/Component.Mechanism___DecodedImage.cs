// ◆ Platform JPEG decoder on its own native owner thread; one outstanding decode; reports measured facts only.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal sealed class DecodedImage : IDecodedImage
    {
        internal DecodedImage(TimeProvider time) { throw new NotImplementedException(); }
        public ImageDecodeFacts Decode(byte[] bytes, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public DecodeRetirement Retire(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
