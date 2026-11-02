//◆ Scripts this unit's IEncoder port and the session it issues, recording the exact arguments it received.
//◆ Best-known arts: scripted collaborator protocol; recorded actual arguments; refusing unscripted members.
//◇ Minimal sufficiency: only the decode-back and retirement protocol its consumers reach; no media claim.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Every member a case did not script refuses, so a route that submits an encode, touches scratch or
    //◆  decodes more often than the case scripted fails that case instead of passing on a default.
    internal sealed class EncoderPort : IEncoder
    {
        private readonly List<DecodeBackOutcome> _decodes = new List<DecodeBackOutcome>();
        private readonly List<EncoderRetirement> _retirements = new List<EncoderRetirement>();
        private readonly List<Opening> _openings = new List<Opening>();
        private readonly List<CleanupOutcome> _cleanups = new List<CleanupOutcome>();
        private Exception _decodeFault;
        private Exception _beginFault;
        private Exception _cleanupFault;
        private EncoderSessionPort _live;
        private EncodeJob _liveJob;
        private ManualResetEventSlim _decodeEntered;
        private ManualResetEventSlim _decodeRelease;
        private TimeSpan _decodeHoldBound;

        internal int BeginCalls { get; private set; }
        internal int DecodeCalls { get; private set; }
        internal int RetireCalls { get; private set; }
        internal int PrepareCalls { get; private set; }
        internal int CleanupCalls { get; private set; }
        internal VideoDecodeTarget DecodedTarget { get; private set; }
        internal int DecodedExpectedFrames { get; private set; }
        internal MonotonicCut DecodedCut { get; private set; }
        internal MonotonicCut RetiredCut { get; private set; }
        internal EncodeJob BegunJob { get; private set; }
        internal MonotonicCut BegunCut { get; private set; }
        internal string CleanedLocator { get; private set; }

        //◆ One answer per later DecodeBack call, in the order the case adds them.
        internal void WillDecode(DecodeBackOutcome answer) { _decodes.Add(answer); }

        //◆ One outcome and issued session per later Begin call, in the order the case adds them. An answer
        //◆  of Started that issues a session makes it this port's one live session until a conforming terminal.
        internal void WillBegin(EncodeOutcome answer, EncoderSessionPort session)
        {
            _openings.Add(new Opening(answer, session));
        }

        //◆ Whether this port currently holds one live session, so a case can establish positively that the
        //◆  one-live-session model is actually tracking and freeing one rather than being inert.
        internal bool LiveSessionHeld { get { return _live != null; } }

        //◆ Frees this port's one live session when exactly that session reports a conforming terminal,
        //◆  modelling the native owner's own terminal release (ROOT-NATIVE-SESSION-AND-RENDERER05): Finalized,
        //◆  Abandoned, Failed and StartupFailed end a job session; a throw, an unestablished reply, Unfinished
        //◆  and Owed retain it. It is not evidence that the real owner releases anything.
        internal void SessionEnded(EncoderSessionPort session)
        {
            if (!ReferenceEquals(_live, session)) return;
            _live = null;
            _liveJob = null;
        }

        //◆ The next Begin call escapes with exactly this fault, once.
        internal void WillFailBegin(Exception thrown) { _beginFault = thrown; }

        //◆ One answer per later RemoveScratch call, in the order the case adds them.
        internal void WillRemoveScratch(CleanupOutcome answer) { _cleanups.Add(answer); }

        //◆ The next RemoveScratch call escapes with exactly this fault, once.
        internal void WillFailRemoveScratch(Exception thrown) { _cleanupFault = thrown; }

        //◆ The next DecodeBack call escapes with exactly this fault, once.
        internal void WillFailDecode(Exception thrown) { _decodeFault = thrown; }

        //◆ One answer per later Retire call, in the order the case adds them.
        internal void WillRetire(EncoderRetirement answer) { _retirements.Add(answer); }

        //◆ The next DecodeBack call records its arguments, signals `entered`, then waits for `release` for
        //◆  at most `bound` before answering; exceeding the bound fails that call rather than hanging the run.
        //◆ Precondition: the case owns both handles and releases them on every exit, its own failure included.
        internal void WillHoldDecode(ManualResetEventSlim entered, ManualResetEventSlim release, TimeSpan bound)
        {
            _decodeEntered = entered;
            _decodeRelease = release;
            _decodeHoldBound = bound;
        }

        public EncodeOutcome Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation,
            out IEncodeSession session)
        {
            BeginCalls++;
            BegunJob = job;
            BegunCut = cut;
            session = null;
            if (_beginFault != null)
            {
                Exception thrown = _beginFault;
                _beginFault = null;
                throw thrown;
            }
            //◆ One live session at a time: this job's own opening answers Started with that very session and
            //◆  opens no second one, and any other job is Busy until a conforming terminal frees it. A scripted
            //◆  opening is consumed only when no session is live, so a case cannot script around the model.
            if (_live != null)
            {
                if (SameJob(_liveJob, job))
                {
                    session = _live;
                    return new EncodeOutcome(EncodeStatus.Started, _liveJob.ScratchLocator, null, null, null);
                }
                return new EncodeOutcome(EncodeStatus.Busy, _liveJob.ScratchLocator, null, null, null);
            }
            if (_openings.Count == 0)
                throw new InvalidOperationException("this case scripted no encode: the route must submit none");
            Opening opening = _openings[0];
            _openings.RemoveAt(0);
            session = opening.Session;
            if (opening.Answer != null && opening.Answer.Status == EncodeStatus.Started && opening.Session != null)
            {
                _live = opening.Session;
                _liveJob = job;
                opening.Session.IssuedBy(this);
            }
            return opening.Answer;
        }

        //◆ One native attempt: the same storage root, execution (the accepted digest spelling), activation,
        //◆  merged job and attempt, which is the custody key the encoder port's own contract folds.
        private static bool SameJob(EncodeJob live, EncodeJob asked)
        {
            if (live == null || asked == null || live.Binding == null || asked.Binding == null) return false;
            if (live.Job == null || asked.Job == null) return false;
            string liveRoot = live.Binding.Root == null ? null : live.Binding.Root.Identity;
            string askedRoot = asked.Binding.Root == null ? null : asked.Binding.Root.Identity;
            return string.Equals(liveRoot, askedRoot)
                && string.Equals(live.Binding.ExecutionId, asked.Binding.ExecutionId,
                    StringComparison.OrdinalIgnoreCase)
                && string.Equals(live.Binding.ActivationId, asked.Binding.ActivationId)
                && string.Equals(live.Job.JobId, asked.Job.JobId)
                && string.Equals(live.AttemptId, asked.AttemptId);
        }

        public DecodeBackOutcome DecodeBack(VideoDecodeTarget target, int expectedFrames, MonotonicCut cut,
            CancellationToken cancellation)
        {
            DecodeCalls++;
            DecodedTarget = target;
            DecodedExpectedFrames = expectedFrames;
            DecodedCut = cut;
            ManualResetEventSlim entered = _decodeEntered;
            ManualResetEventSlim release = _decodeRelease;
            _decodeEntered = null;
            _decodeRelease = null;
            if (entered != null)
            {
                entered.Set();
                if (!release.Wait(_decodeHoldBound))
                    throw new TimeoutException("the case did not release the held decode within its bound");
            }
            if (_decodeFault != null)
            {
                Exception thrown = _decodeFault;
                _decodeFault = null;
                throw thrown;
            }
            if (_decodes.Count == 0) throw new InvalidOperationException("this case scripted no decode-back answer");
            DecodeBackOutcome answer = _decodes[0];
            _decodes.RemoveAt(0);
            return answer;
        }

        public CleanupOutcome RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation)
        {
            CleanupCalls++;
            CleanedLocator = scratchLocator;
            if (_cleanupFault != null)
            {
                Exception thrown = _cleanupFault;
                _cleanupFault = null;
                throw thrown;
            }
            if (_cleanups.Count == 0)
                throw new InvalidOperationException("this case scripted no scratch removal: the route must remove none");
            CleanupOutcome answer = _cleanups[0];
            _cleanups.RemoveAt(0);
            return answer;
        }

        public void PrepareScratchRoot(MonotonicCut cut, CancellationToken cancellation)
        {
            PrepareCalls++;
        }

        public EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            RetireCalls++;
            RetiredCut = cut;
            if (_retirements.Count == 0) throw new InvalidOperationException("this case scripted no retirement answer");
            EncoderRetirement answer = _retirements[0];
            _retirements.RemoveAt(0);
            return answer;
        }

        //◆ One Begin answer and the session it issues, kept as its own pair so a late or repeated opening
        //◆  can never borrow another opening's session.
        private sealed class Opening
        {
            internal Opening(EncodeOutcome answer, EncoderSessionPort session) { Answer = answer; Session = session; }
            internal readonly EncodeOutcome Answer;
            internal readonly EncoderSessionPort Session;
        }
    }

    //◆ The session an EncoderPort issues. Unscripted it is an identity only and every operation refuses, so
    //◆  a holder that encodes through a session it was merely handed, or abandons an acting call, fails its case.
    //◆ Abandon is never scriptable here: no case under this unit's contract may end an acting native call.
    internal sealed class EncoderSessionPort : IEncodeSession
    {
        private readonly List<EncodeSlice> _slices = new List<EncodeSlice>();
        private readonly List<EncodeOutcome> _endings = new List<EncodeOutcome>();
        private Exception _sliceFault;
        private Exception _endingFault;
        private CancellationTokenSource _withdrawOnSlice;
        private EncoderPort _issuer;

        internal int EncodeCalls { get; private set; }
        internal int FinalizeCalls { get; private set; }
        internal int AbandonCalls { get; private set; }
        internal TimeSpan SlicedFor { get; private set; }
        internal MonotonicCut SlicedCut { get; private set; }

        //◆ One answer per later EncodeFor call, in the order the case adds them.
        internal void WillSlice(EncodeSlice answer) { _slices.Add(answer); }

        //◆ The next EncodeFor call escapes with exactly this fault, once.
        internal void WillFailSlice(Exception thrown) { _sliceFault = thrown; }

        //◆ One answer per later Finalize call, in the order the case adds them.
        internal void WillFinalize(EncodeOutcome answer) { _endings.Add(answer); }

        //◆ The next Finalize call escapes with exactly this fault, once.
        internal void WillFailFinalize(Exception thrown) { _endingFault = thrown; }

        //◆ The next EncodeFor call withdraws this source before it answers: the caller is withdrawn while
        //◆  a native call acts, scoped to that one call and not to any later one.
        internal void WillWithdrawDuringSlice(CancellationTokenSource source) { _withdrawOnSlice = source; }

        //◆ Recorded by the port that issued this session, so a conforming terminal frees that port's one
        //◆  live session. A session no port issued reports to nobody.
        internal void IssuedBy(EncoderPort issuer) { _issuer = issuer; }

        //◆ Reports a conforming terminal to the issuing port: Finalized, Abandoned, Failed and StartupFailed
        //◆  end a job session, while an unestablished answer, Unfinished, Owed and an escaped fault retain it.
        private void Report(EncodeStatus status)
        {
            if (_issuer == null) return;
            if (status != EncodeStatus.Finalized && status != EncodeStatus.Abandoned
                && status != EncodeStatus.Failed && status != EncodeStatus.StartupFailed) return;
            _issuer.SessionEnded(this);
        }

        public EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation)
        {
            EncodeCalls++;
            SlicedFor = slice;
            SlicedCut = cut;
            CancellationTokenSource withdraw = _withdrawOnSlice;
            _withdrawOnSlice = null;
            if (withdraw != null) withdraw.Cancel();
            if (_sliceFault != null)
            {
                Exception thrown = _sliceFault;
                _sliceFault = null;
                throw thrown;
            }
            if (_slices.Count == 0)
                throw new InvalidOperationException("the holder of a session must not encode through it here");
            EncodeSlice answer = _slices[0];
            _slices.RemoveAt(0);
            if (answer != null) Report(answer.Status);
            return answer;
        }

        public EncodeOutcome Finalize(MonotonicCut cut, CancellationToken cancellation)
        {
            FinalizeCalls++;
            if (_endingFault != null)
            {
                Exception thrown = _endingFault;
                _endingFault = null;
                throw thrown;
            }
            if (_endings.Count == 0)
                throw new InvalidOperationException("the holder of a session must not finalize through it here");
            EncodeOutcome answer = _endings[0];
            _endings.RemoveAt(0);
            if (answer != null) Report(answer.Status);
            return answer;
        }

        public EncodeOutcome Abandon(MonotonicCut cut, CancellationToken cancellation)
        {
            AbandonCalls++;
            throw new InvalidOperationException("an acting native call must never be abandoned by this unit");
        }
    }
}
