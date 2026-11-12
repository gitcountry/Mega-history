//◆ Scope: Script encoder and session replies or advance the clock at a real decode call.
//◆ Best-known arts: scripted collaborator protocol; recorded actual arguments; refusing unscripted members.
//◇ Minimal sufficiency: the expiry control forwards every native outcome unchanged.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Invariant:    Unscripted calls refuse, so unexpected native submission, scratch access or extra decoding fails
    //◆               the case.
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

        internal void WillDecode(DecodeBackOutcome answer) { _decodes.Add(answer); }

        private enum RetainedStep { None, Slice, Finalize, Abandon, Decode }

        //◆ Invariant:    The first scripted retained step returns Unfinished with its exact completed reply already
        //◆               reserved. Only the same step, argument and session may take it. Other operations are Busy
        //◆               until delivery or actual retirement. Before that first call, ordinary scripts apply.
        //◆ Scope:
        //◆   Covers:     Model one retained Slice, Finalize, Abandon or Decode operation from the real owner's
        //◆               documented delivery rule.
        //◆   Excludes:   Opening, retirement delivery, actual Media Foundation timing, and the origin or duration of
        //◆               any real tail.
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

        internal bool RetainedReplyHeld { get { return _reserved; } }

        internal int RetainedDeliveries { get; private set; }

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

        //◆ Invariant:    Each scripted Started answer issues its paired session. It remains this port's one live
        //◆               session until a conforming terminal answer.
        internal void WillBegin(EncodeOutcome answer, EncoderSessionPort session)
        {
            _openings.Add(new Opening(answer, session));
        }

        internal bool LiveSessionHeld { get { return _live != null; } }

        //◆ BoundInference:
        //◆   From:       Finalized, Abandoned, Failed or StartupFailed from the exact issued session.
        //◆   Warrants:   The scripted port frees that session. Unfinished, Owed, an unestablished answer or an escape
        //◆               retain it.
        //◆   LeavesOpen: Physical resource release by the real owner.
        internal void SessionEnded(EncoderSessionPort session)
        {
            if (!ReferenceEquals(_live, session)) return;
            _live = null;
            _liveJob = null;
        }

        internal void WillFailBegin(Exception thrown) { _beginFault = thrown; }

        internal void WillRemoveScratch(CleanupOutcome answer) { _cleanups.Add(answer); }

        internal void WillFailRemoveScratch(Exception thrown) { _cleanupFault = thrown; }

        internal void WillFailDecode(Exception thrown) { _decodeFault = thrown; }

        internal void WillRetire(EncoderRetirement answer) { _retirements.Add(answer); }

        //◆ Invariant:    The held DecodeBack records arguments and signals entry before waiting for release. A wait
        //◆               beyond the supplied bound fails the call.
        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Own both rendezvous handles and release them on every exit.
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
            //◆ Invariant:    A matching live opening returns its exact session without consuming a scripted Begin.
            //◆               Another attempt is Busy until an established terminal.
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

        //◆ Invariant:    Attempt identity comprises root, execution digest spelling, activation, merged job and
        //◆               attempt.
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

        private sealed class Opening
        {
            internal Opening(EncodeOutcome answer, EncoderSessionPort session) { Answer = answer; Session = session; }
            internal readonly EncodeOutcome Answer;
            internal readonly EncoderSessionPort Session;
        }
    }

    //◆ Scope:
    //◆   Covers:     Advance a live cut at the next actual DecodeBack call when the case asks.
    //◆   Excludes:   Changing the request or supplying the native outcome.
    internal sealed class ExpiringDecodePort : IEncoder
    {
        private readonly IEncoder _actual;
        private readonly ManualClock _clock;
        private bool _expireAtEntry;

        internal ExpiringDecodePort(IEncoder actual, ManualClock clock)
        {
            _actual = actual;
            _clock = clock;
        }

        internal int DecodeCalls { get; private set; }
        internal DecodeBackStatus LastStatus { get; private set; }
        internal void ExpireNextDecode() { _expireAtEntry = true; }

        public DecodeBackOutcome DecodeBack(VideoDecodeTarget target, int expectedFrames, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (_expireAtEntry)
            {
                _expireAtEntry = false;
                TimeSpan remaining = cut.Remaining(_clock.GetElapsedTime(cut.EntryTimestamp));
                if (remaining <= TimeSpan.Zero) throw new InvalidOperationException("the cut had already lapsed");
                _clock.Advance(remaining);
            }
            DecodeCalls++;
            DecodeBackOutcome answer = _actual.DecodeBack(target, expectedFrames, cut, cancellation);
            LastStatus = answer.Status;
            return answer;
        }

        public EncodeOutcome Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation,
            out IEncodeSession session) => _actual.Begin(job, cut, cancellation, out session);

        public CleanupOutcome RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation) =>
            _actual.RemoveScratch(scratchLocator, cut, cancellation);

        public void PrepareScratchRoot(MonotonicCut cut, CancellationToken cancellation) =>
            _actual.PrepareScratchRoot(cut, cancellation);

        public EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation) =>
            _actual.Retire(cut, cancellation);
    }

    //◆ Scope:
    //◆   Covers:     Model the exact issued session. Unscripted operations refuse; cases script Abandon only for the
    //◆               owed ending of a session already known unresumable.
    //◆   Excludes:   Native owner closing after unresolved cleanup. A scripted escape represents an ending with no
    //◆               retained cleanup uncertainty.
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
        //◆ Invariant:    The script carries the same cumulative written count across refused and unfinished session
        //◆               answers.
        private int _written;

        internal int EncodeCalls { get; private set; }
        internal int FinalizeCalls { get; private set; }
        internal int AbandonCalls { get; private set; }
        internal TimeSpan SlicedFor { get; private set; }
        internal MonotonicCut SlicedCut { get; private set; }

        internal void WillSlice(EncodeSlice answer) { _slices.Add(answer); }

        internal void WillFailSlice(Exception thrown) { _sliceFault = thrown; }

        internal void WillFinalize(EncodeOutcome answer) { _endings.Add(answer); }

        internal void WillFailFinalize(Exception thrown) { _endingFault = thrown; }

        //◆ Precondition:
        //◆   Requires:   Use Abandoned, Failed or Finalized from Close, or Busy, Expired, Unfinished or
        //◆               StartupFailed from End. StartupFailed can occur if the owner thread cannot start before
        //◆               queue admission. The script permits Unresumable, which the real End cannot return.
        //◆   By:         The case scripting the ending.
        internal void WillAbandon(EncodeOutcome answer) { _abandonings.Add(answer); }

        internal void WillFailAbandon(Exception thrown) { _abandonFault = thrown; }

        //◆ Invariant:    The next scripted EncodeFor withdraws this token before replying. Later calls are unaffected.
        internal void WillWithdrawDuringSlice(CancellationTokenSource source) { _withdrawOnSlice = source; }

        internal void IssuedBy(EncoderPort issuer) { _issuer = issuer; }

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
