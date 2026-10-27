// ◆ Observes this case's actual Begin result while forwarding the encoder port unchanged; owns no native resources.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] One affected case constructs this nonowning observer around its real encoder. All five methods
    //   forward exact arguments, cuts and tokens; Begin returns the same outcome and session. No exception is caught,
    //   no work is replayed, and EncoderScratchSetup remains the sole resource owner.
    internal sealed class ObservedEncoder : IEncoder
    {
        private readonly IEncoder _actual;

        internal ObservedEncoder(IEncoder actual) { _actual = actual ?? throw new ArgumentNullException(nameof(actual)); }

        internal int BeginCalls { get; private set; }
        internal EncodeJob BeginJob { get; private set; }
        internal MonotonicCut BeginCut { get; private set; }
        internal CancellationToken BeginCancellation { get; private set; }
        internal EncodeOutcome BeginOutcome { get; private set; }
        internal IEncodeSession BeginSession { get; private set; }

        public EncodeOutcome Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session)
        {
            EncodeOutcome outcome = _actual.Begin(job, cut, cancellation, out session);
            BeginCalls++;
            BeginJob = job;
            BeginCut = cut;
            BeginCancellation = cancellation;
            BeginOutcome = outcome;
            BeginSession = session;
            return outcome;
        }

        public DecodeBackOutcome DecodeBack(string scratchLocator, int expectedFrames, MonotonicCut cut, CancellationToken cancellation)
        {
            return _actual.DecodeBack(scratchLocator, expectedFrames, cut, cancellation);
        }

        public CleanupOutcome RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation)
        {
            return _actual.RemoveScratch(scratchLocator, cut, cancellation);
        }

        public void PrepareScratchRoot(MonotonicCut cut, CancellationToken cancellation)
        {
            _actual.PrepareScratchRoot(cut, cancellation);
        }

        public EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            return _actual.Retire(cut, cancellation);
        }
    }
}
