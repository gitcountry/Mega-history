// ◆ Media Foundation H.264 sink writer and decoder; the native sink lives in a private class behind IEncodeSession;
//   decides nothing.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal sealed class MediaFoundationEncoder : IEncoder
    {
        // [Constraint] Frame bytes come through the evidence read the Adapter is given; it reads only the references in
        //   the job.
        internal MediaFoundationEncoder(string scratchRoot, IEvidenceRead evidence, TimeProvider time) { throw new NotImplementedException(); }
        public EncodeStatus Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session) { throw new NotImplementedException(); }
        public DecodeBackOutcome DecodeBack(string scratchLocator, int expectedFrames, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public bool RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }

        private sealed class SinkWriterSession : IEncodeSession
        {
            public EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
            public EncodeOutcome Finalize(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
            public EncodeOutcome Abandon(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        }
    }
}
