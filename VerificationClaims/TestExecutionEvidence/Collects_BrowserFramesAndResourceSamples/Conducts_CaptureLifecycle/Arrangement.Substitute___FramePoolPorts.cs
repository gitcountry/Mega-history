//◆ Scope: Controls four frame-pool roles and records attempts to read final losses before retirement.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ BoundInference:
    //◆   From:       Scripted selections, promises and retirement.
    //◆   Warrants:   Capture's pool requests and their order.
    //◆   LeavesOpen: Physical custody, charging, eviction or real loss tallies.
    //◆ Invariant:    Selection pins nothing. Final loss stays missing until the substitute's Finish answers Retired.
    internal sealed class FramePoolPorts : IFrameSink, IFrameProtection, IWindowFrames, IFramePoolRetirement
    {
        private readonly CaptureLifecycleArrangement.Calls _journal;
        private ProtectionStanding _begin = ProtectionStanding.Protected;
        private ProtectionStanding _protect = ProtectionStanding.Protected;
        private ProtectionStanding _promise = ProtectionStanding.Protected;
        private bool _refuseOptional;
        private bool _refuseEnding;
        private bool _refuseFailureTail;
        private WindowFrames _selection;
        private CaptureStanding _finish = CaptureStanding.Retired;
        private ImmutableArray<FrameLoss> _losses = ImmutableArray<FrameLoss>.Empty;
        private bool _retired;
        private int _interleaveAt;
        private Action _interleave;
        private Action _beforeProtectAnswer;
        private Action _beforeEndAnswer;
        private int _dropped;

        internal FramePoolPorts(CaptureLifecycleArrangement.Calls journal)
        {
            _journal = journal;
            Protections = new List<ProtectionSpec>();
            Promised = new List<ImmutableArray<FrameReference>>();
            Endings = new List<ProtectionStanding>();
            Selections = new List<WindowDecision>();
            Admissions = new List<FrameAdmissionSnapshot>();
        }

        internal List<ProtectionSpec> Protections { get; }
        internal List<ImmutableArray<FrameReference>> Promised { get; }
        internal List<ProtectionStanding> Endings { get; }
        internal List<WindowDecision> Selections { get; }
        internal List<FrameAdmissionSnapshot> Admissions { get; }
        internal FrameReference RetainedImage { get; set; }
        internal FrameReference ReleasedImage { get; private set; }
        internal int BeginCalls { get; private set; }
        internal int FinishCalls { get; private set; }
        internal int OfferCalls { get; private set; }
        internal bool ReadLossesTooEarly { get; private set; }

        internal void RefuseBegin() { _begin = ProtectionStanding.Refused; }

        internal void RefuseProtect() { _protect = ProtectionStanding.Refused; }

        internal void InterleaveBeforeProtectAnswer(Action other) { _beforeProtectAnswer = other; }

        //◆ BoundInference:
        //◆   From:       A scripted membership refusal.
        //◆   Warrants:   The substitute promises nothing.
        //◆   LeavesOpen: Reachability of the refusal in the real pool.
        internal void RefusePromise() { _promise = ProtectionStanding.Refused; }

        internal void AcceptPromise() { _promise = ProtectionStanding.Protected; }

        //◆ Invariant:    A Refused ending establishes no end and stays refused until reset by the case.
        internal void RefuseEnding() { _refuseEnding = true; }

        internal void AcceptEnding() { _refuseEnding = false; }

        internal void InterleaveBeforeEndAnswer(Action other) { _beforeEndAnswer = other; }

        //◆ Invariant:    A null scripted selection answers Unresolved with unestablished membership and extents.
        internal void AnswerSelect(WindowFrames selection) { _selection = selection; }

        //◆ Invariant:    The selected call runs the interleaving before answering. It answers Unresolved if the
        //◆               interleaving drops an extent.
        internal void InterleaveAtSelect(int call, Action other)
        {
            _interleaveAt = call;
            _interleave = other;
        }

        internal void AnswerFinish(CaptureStanding standing) { _finish = standing; }

        internal void AnswerLosses(ImmutableArray<FrameLoss> losses) { _losses = losses; }

        public SinkAnswer Offer(FrameOffer offer)
        {
            OfferCalls++;
            _journal.Note("pool.offer");
            return SinkAnswer.Accepted;
        }

        public ProtectionAnswer Begin(ActivationSnapshot activation, MonotonicCut executionCut)
        {
            BeginCalls++;
            _journal.Note("pool.begin");
            return new ProtectionAnswer(_begin, _begin == ProtectionStanding.Protected ? null : "scripted");
        }

        public ProtectionAnswer Protect(CommandReference command, ProtectionSpec protection)
        {
            Protections.Add(protection);
            _journal.Note("pool.protect");
            Action other = _beforeProtectAnswer;
            _beforeProtectAnswer = null;
            other?.Invoke();
            return new ProtectionAnswer(_protect, _protect == ProtectionStanding.Protected ? null : "scripted");
        }

        internal void RefuseFailureTail() { _refuseFailureTail = true; }

        private ProtectionStanding _reanchor = ProtectionStanding.Protected;
        internal List<WindowDecision> TerminalMoves { get; } = new List<WindowDecision>();

        internal void AnswerReanchor(ProtectionStanding standing) { _reanchor = standing; }

        public ProtectionAnswer ReanchorFailure(CommandReference command, WindowDecision terminal)
        {
            TerminalMoves.Add(terminal);
            _journal.Note("pool.reanchor");
            return new ProtectionAnswer(_reanchor, null);
        }

        public ProtectionAnswer HoldFailureTail(CommandReference command, ObservationTime requestedEnd)
        {
            _journal.Note("pool.hold-tail");
            return _refuseFailureTail ? new ProtectionAnswer(ProtectionStanding.Refused, "scripted")
                : new ProtectionAnswer(ProtectionStanding.Protected, null);
        }

        internal void RefuseOptional() { _refuseOptional = true; }

        internal ImmutableArray<FrameReference> LastOptionalClaim { get; private set; }
        internal ImmutableArray<FrameReference> LastOptionalRelease { get; private set; }

        public FrameReference RetainVerificationImage(CommandReference command, VerificationStillImage image,
            MonotonicCut cut, CancellationToken cancellation)
        {
            return RetainedImage;
        }

        public void ReleaseVerificationImage(FrameReference frame, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ReleasedImage = frame;
        }

        public ProtectionAnswer ClaimOptional(ImmutableArray<FrameReference> frames)
        {
            LastOptionalClaim = frames;
            _journal.Note("pool.claim-optional");
            return _refuseOptional
                ? new ProtectionAnswer(ProtectionStanding.Refused, "the required reserve leaves no room")
                : new ProtectionAnswer(ProtectionStanding.Protected, null);
        }

        public void ReleaseOptional(ImmutableArray<FrameReference> frames)
        {
            LastOptionalRelease = frames;
            _journal.Note("pool.release-optional");
        }

        public ProtectionAnswer MarkPromised(ImmutableArray<FrameReference> acceptedFrames)
        {
            Promised.Add(acceptedFrames);
            _journal.Note("pool.promise");
            return new ProtectionAnswer(_promise,
                _promise == ProtectionStanding.Protected ? null : "scripted all-or-nothing refusal");
        }

        public ProtectionAnswer ProtectBoundary(string windowId, WindowDecision extent)
        {
            _journal.Note("pool.boundary-protect");
            return new ProtectionAnswer(_protect, null);
        }

        public ProtectionAnswer EndBoundaryProtection(string windowId, ProtectionStanding standing)
        {
            _journal.Note("pool.boundary-end:" + standing);
            return new ProtectionAnswer(standing, null);
        }

        public ProtectionAnswer EndProtection(CommandReference command, ProtectionStanding standing)
        {
            Endings.Add(standing);
            _journal.Note("pool.end");
            Action other = _beforeEndAnswer;
            _beforeEndAnswer = null;
            other?.Invoke();
            if (_refuseEnding)
                return new ProtectionAnswer(ProtectionStanding.Refused, "this command holds no active extent");
            if (standing != ProtectionStanding.Unresolved) _dropped++;
            return new ProtectionAnswer(standing, null);
        }

        public WindowFrames Select(WindowDecision window, FrameAdmissionSnapshot admission, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Selections.Add(window);
            Admissions.Add(admission);
            _journal.Note("pool.select");
            if (_interleave != null && Selections.Count == _interleaveAt)
            {
                Action other = _interleave;
                _interleave = null;
                int dropped = _dropped;
                other();
                if (_dropped > dropped) return new WindowFrames(ProtectionStanding.Unresolved,
                    default(ImmutableArray<FrameReference>), default(ImmutableArray<MissingExtent>));
            }
            if (_selection != null) return _selection;
            return new WindowFrames(ProtectionStanding.Unresolved, default(ImmutableArray<FrameReference>),
                default(ImmutableArray<MissingExtent>));
        }

        public CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation)
        {
            FinishCalls++;
            _journal.Note("pool.finish");
            if (_finish == CaptureStanding.Retired) _retired = true;
            return new CaptureAnswer(_finish, null,
                _finish == CaptureStanding.Retired ? RecordFault.None : RecordFault.Busy,
                _finish == CaptureStanding.Retired ? null : "scripted");
        }

        public ImmutableArray<FrameLoss> ReadLosses()
        {
            _journal.Note("pool.losses");
            if (!_retired)
            {
                ReadLossesTooEarly = true;
                return default(ImmutableArray<FrameLoss>);
            }
            return _losses;
        }
    }
}
