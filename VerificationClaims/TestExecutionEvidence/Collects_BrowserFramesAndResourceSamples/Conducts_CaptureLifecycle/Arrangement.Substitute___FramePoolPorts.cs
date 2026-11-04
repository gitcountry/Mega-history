//◆ Controls the frame pool's four roles and refuses a final loss read before its own retirement answered.
//◆ Best-known arts: one-collaborator protocol substitute; recorded interaction; contract-faithful refusal.
//◇ Minimal sufficiency: scripted selections and standings; no file, charge, eviction or real custody here.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ Keeps the pool contract a capture depends on: a selection borrows and pins nothing, a promise names
    //◆  exactly the accepted membership, and ReadLosses stays missing until this pool's own Finish actually
    //◆  answered Retired. A read before that is retained as a violation for the case to assert, not hidden.
    //◆ This substitute establishes only what capture asked of the pool and in which order. Real charge,
    //◆  eviction, native custody and loss tallies are the pool owner's own claims.
    internal sealed class FramePoolPorts : IFrameSink, IFrameProtection, IWindowFrames, IFramePoolRetirement
    {
        private readonly CaptureLifecycleArrangement.Calls _journal;
        private ProtectionStanding _begin = ProtectionStanding.Protected;
        private ProtectionStanding _protect = ProtectionStanding.Protected;
        private ProtectionStanding _promise = ProtectionStanding.Protected;
        private bool _refuseOptional;
        private bool _refuseEnding;
        private WindowFrames _selection;
        private CaptureStanding _finish = CaptureStanding.Retired;
        private ImmutableArray<FrameLoss> _losses = ImmutableArray<FrameLoss>.Empty;
        private bool _retired;
        private int _interleaveAt;
        private Action _interleave;
        private int _dropped;

        internal FramePoolPorts(CaptureLifecycleArrangement.Calls journal)
        {
            _journal = journal;
            Protections = new List<ProtectionSpec>();
            ProtectedCommands = new List<CommandReference>();
            Promised = new List<ImmutableArray<FrameReference>>();
            Endings = new List<ProtectionStanding>();
            EndedCommands = new List<CommandReference>();
            Selections = new List<WindowDecision>();
            Marks = new List<long>();
        }

        internal List<ProtectionSpec> Protections { get; }
        internal List<CommandReference> ProtectedCommands { get; }
        internal List<ImmutableArray<FrameReference>> Promised { get; }
        internal List<ProtectionStanding> Endings { get; }
        internal List<CommandReference> EndedCommands { get; }
        internal List<WindowDecision> Selections { get; }
        internal List<long> Marks { get; }
        internal int BeginCalls { get; private set; }
        internal int FinishCalls { get; private set; }
        internal int OfferCalls { get; private set; }
        //◆ True once a caller read the final losses before this pool answered Retired, which the retirement
        //◆  contract forbids: the case asserts it stayed false.
        internal bool ReadLossesTooEarly { get; private set; }

        internal void RefuseBegin() { _begin = ProtectionStanding.Refused; }

        internal void RefuseProtect() { _protect = ProtectionStanding.Refused; }

        //◆ The pool's own all-or-nothing refusal of a membership: it promises nothing and says so. This is the
        //◆  declared answer of the real port, which refuses a membership naming a frame it does not retain or
        //◆  whose own removal is owed; the case states what the caller must then do, not that it is reachable.
        internal void RefusePromise() { _promise = ProtectionStanding.Refused; }

        internal void AcceptPromise() { _promise = ProtectionStanding.Protected; }

        //◆ The pool's own answer for a command holding no active extent: Refused, which the contract states is
        //◆  not an ending. Every later ending of this substitute answers that until a case accepts again.
        internal void RefuseEnding() { _refuseEnding = true; }

        internal void AcceptEnding() { _refuseEnding = false; }

        //◆ The answer every later Select gives, as this pool's own four-field answer; null means Unresolved
        //◆  with a missing membership and missing extents, exactly as the contract states it.
        internal void AnswerSelect(WindowFrames selection) { _selection = selection; }

        //◆ Runs `other` once inside the `call`-th Select, before it answers: another capture operation arriving at
        //◆  exactly that step. If `other` dropped an extent, this Select answers Unresolved, as the real pool does
        //◆  when that was the only standing extent covering the window.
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
            ProtectedCommands.Add(command);
            Protections.Add(protection);
            _journal.Note("pool.protect");
            return new ProtectionAnswer(_protect, _protect == ProtectionStanding.Protected ? null : "scripted");
        }

        internal void RefuseOptional() { _refuseOptional = true; }

        internal ImmutableArray<FrameReference> LastOptionalClaim { get; private set; }
        internal ImmutableArray<FrameReference> LastOptionalRelease { get; private set; }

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
            EndedCommands.Add(command);
            Endings.Add(standing);
            _journal.Note("pool.end");
            if (_refuseEnding)
                return new ProtectionAnswer(ProtectionStanding.Refused, "this command holds no active extent");
            if (standing != ProtectionStanding.Unresolved) _dropped++;
            return new ProtectionAnswer(standing, null);
        }

        public WindowFrames Select(WindowDecision window, long admissionMark, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Selections.Add(window);
            Marks.Add(admissionMark);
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
