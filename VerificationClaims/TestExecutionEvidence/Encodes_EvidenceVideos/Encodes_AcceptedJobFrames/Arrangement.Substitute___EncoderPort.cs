//◆ Scripts this unit's IEncoder port and the session it issues, recording the exact arguments it received.
//◆ Best-known arts: scripted collaborator protocol; recorded actual arguments; refusing unscripted members.
//◇ Minimal sufficiency: only the decode-back and retirement protocol its consumers reach; no media claim.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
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
        private RetainedStep _retaining;
        private object _retainedAnswer;
        private bool _reserved;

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

        //◆ Which one operation of this owner holds a completed reply no admitted delivery has taken. Abandon
        //◆  is present because this unit now owes the ending of a session it may no longer resume, and the
        //◆  real owner retains that reply like any other step (MediaFoundationEncoder Run/Retained at
        //◆  NativeStep.Abandon, argument 0). Opening and Retire stay absent because the real owner retains no
        //◆  reply for them (MediaFoundationEncoder OwnerLoop).
        private enum RetainedStep { None, Slice, Finalize, Abandon, Decode }

        //◆ The real native owner's retained-operation rule, modelled for exactly ONE operation of this owner
        //◆  (MediaFoundationEncoder Run/Retained/Deliver/OwnerLoop): that operation's FIRST call answers
        //◆  Unfinished with `completed` already ESTABLISHED and still owned here - the body finished but the
        //◆  caller's own cut no longer admitted the delivery - only that same operation (same step, argument and
        //◆  session) can retrieve it afterwards, and every unrelated operation of this owner is refused Busy
        //◆  until it does. Nothing but that delivery, or an actual retirement, ends the reservation.
        //◆ Before that first Unfinished nothing is reserved, so the ordinary scripted answers apply: the real
        //◆  owner publishes its retained reply only when the body actually completed.
        //◇ This is a controlled protocol model of the owner's documented rule, driven entirely by this case's
        //◇  own calls. It establishes nothing about Media Foundation timing, about which native step a real
        //◇  tail came from, or about how long a real body runs; those need the owner's own native cases.
        //◇ Opening is not modelled: a resumption with a live session issues no second Begin, and Begin does
        //◇  not share this reservation path in the real owner either.
        internal void WillRetainCompletedSlice(EncodeSlice completed) { Reserve(RetainedStep.Slice, completed); }

        internal void WillRetainCompletedFinalize(EncodeOutcome completed) { Reserve(RetainedStep.Finalize, completed); }

        internal void WillRetainCompletedAbandon(EncodeOutcome completed) { Reserve(RetainedStep.Abandon, completed); }

        internal void WillRetainCompletedDecode(DecodeBackOutcome completed) { Reserve(RetainedStep.Decode, completed); }

        private void Reserve(RetainedStep step, object completed)
        {
            if (completed == null)
                throw new InvalidOperationException("a retained reply is an established answer, never nothing");
            if (_retaining != RetainedStep.None)
                throw new InvalidOperationException("this owner reserves one completed reply at a time");
            _retaining = step;
            _retainedAnswer = completed;
            _reserved = false;
        }

        //◆ True while this owner still holds a completed reply that no admitted delivery has taken, so a
        //◆  case can establish positively that the first Unfinished really did reserve this owner.
        internal bool RetainedReplyHeld { get { return _reserved; } }

        //◆ How many times a retained reply was actually retrieved by its own operation, so a case can
        //◆  establish that a resumption tried to retrieve it rather than merely answering something.
        internal int RetainedDeliveries { get; private set; }

        //◆ What this owner's rule forces for `step`, or null when the case's ordinary script applies: this
        //◆  operation's own first Unfinished, its own retained answer afterwards, or Busy for an unrelated
        //◆  operation while a reply is held.
        private object Reserved(RetainedStep step, object unfinished, object busy)
        {
            if (_retaining == step)
            {
                if (!_reserved) { _reserved = true; return unfinished; }
                object answer = _retainedAnswer;
                _retainedAnswer = null;
                _retaining = RetainedStep.None;
                _reserved = false;
                RetainedDeliveries++;
                return answer;
            }
            return _reserved ? busy : null;
        }

        //◆ For this owner's own session: the slice or ending answer this owner's reservation forces, or null
        //◆  when the session's own script applies.
        internal EncodeSlice ReservedSlice(int framesWritten)
        {
            return (EncodeSlice)Reserved(RetainedStep.Slice,
                new EncodeSlice(EncodeStatus.Unfinished, framesWritten, false),
                new EncodeSlice(EncodeStatus.Busy, framesWritten, false));
        }

        internal EncodeOutcome ReservedFinalize()
        {
            string path = BegunJob == null ? null : BegunJob.ScratchLocator;
            return (EncodeOutcome)Reserved(RetainedStep.Finalize,
                new EncodeOutcome(EncodeStatus.Unfinished, path, null, null, null),
                new EncodeOutcome(EncodeStatus.Busy, path, null, null, null));
        }

        internal EncodeOutcome ReservedAbandon()
        {
            string path = BegunJob == null ? null : BegunJob.ScratchLocator;
            return (EncodeOutcome)Reserved(RetainedStep.Abandon,
                new EncodeOutcome(EncodeStatus.Unfinished, path, null, null, null),
                new EncodeOutcome(EncodeStatus.Busy, path, null, null, null));
        }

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
            var reserved = (DecodeBackOutcome)Reserved(RetainedStep.Decode,
                new DecodeBackOutcome(DecodeBackStatus.Unfinished, 0, null,
                    ImmutableArray<DecodedSample>.Empty, 0),
                new DecodeBackOutcome(DecodeBackStatus.Busy, 0, null,
                    ImmutableArray<DecodedSample>.Empty, 0));
            if (reserved != null) return reserved;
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
    //◆ Abandon is scriptable only as this unit's own obligation on a session that already reported it cannot
    //◆  resume, which is by construction not an acting call; an UNSCRIPTED Abandon still refuses outright.
    //◇ The real owner's own closing state is not modelled: a body that left a cleanup uncertainty retires
    //◇  that owner (MediaFoundationEncoder OwnerLoop) and every later submission is refused Busy there, so an
    //◇  escaped ending scripted here is an escape that left no cleanup uncertainty behind it.
    internal sealed class EncoderSessionPort : IEncodeSession
    {
        private readonly List<EncodeSlice> _slices = new List<EncodeSlice>();
        private readonly List<EncodeOutcome> _endings = new List<EncodeOutcome>();
        private readonly List<EncodeOutcome> _abandonings = new List<EncodeOutcome>();
        private Exception _sliceFault;
        private Exception _endingFault;
        private Exception _abandonFault;
        private CancellationTokenSource _withdrawOnSlice;
        private EncoderPort _issuer;
        //◆ This session's own cumulative written count, as the real session reports it: a refused or
        //◆  unfinished answer carries the progress already established, never a fresh zero.
        private int _written;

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

        //◆ One answer per later Abandon call, in the order the case adds them: the ending this unit owes a
        //◆  session that reported it cannot resume. A case that scripts none still refuses every Abandon.
        //◇ The answer set is not bounded here, and the real producer's is narrower: its own body answers
        //◇ Abandoned, Failed or Finalized (MediaFoundationEncoder Close), and its refusal path answers Busy,
        //◇ Expired, Unfinished or, where its owner thread cannot be started, StartupFailed (End). It can never
        //◇ answer Unresumable, so a case scripting one would record a passing claim about a stimulus no real
        //◇ owner produces.
        internal void WillAbandon(EncodeOutcome answer) { _abandonings.Add(answer); }

        //◆ The next Abandon call escapes with exactly this fault, once.
        internal void WillFailAbandon(Exception thrown) { _abandonFault = thrown; }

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
            //◆ This session's own operations share its issuing owner's one reservation, exactly as the real
            //◆  session and decode share MediaFoundationEncoder's single retained reply.
            EncodeSlice held = _issuer == null ? null : _issuer.ReservedSlice(_written);
            if (held != null)
            {
                Report(held.Status);
                _written = held.FramesWritten;
                return held;
            }
            if (_slices.Count == 0)
                throw new InvalidOperationException("the holder of a session must not encode through it here");
            EncodeSlice answer = _slices[0];
            _slices.RemoveAt(0);
            if (answer != null)
            {
                Report(answer.Status);
                _written = answer.FramesWritten;
            }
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
            EncodeOutcome held = _issuer == null ? null : _issuer.ReservedFinalize();
            if (held != null)
            {
                Report(held.Status);
                return held;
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
            if (_abandonFault != null)
            {
                Exception thrown = _abandonFault;
                _abandonFault = null;
                throw thrown;
            }
            EncodeOutcome held = _issuer == null ? null : _issuer.ReservedAbandon();
            if (held != null)
            {
                Report(held.Status);
                return held;
            }
            if (_abandonings.Count == 0)
                throw new InvalidOperationException("an acting native call must never be abandoned by this unit");
            EncodeOutcome answer = _abandonings[0];
            _abandonings.RemoveAt(0);
            if (answer != null) Report(answer.Status);
            return answer;
        }
    }
}
