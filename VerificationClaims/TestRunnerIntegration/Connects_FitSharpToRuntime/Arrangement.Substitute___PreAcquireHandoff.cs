// ◆ Local handoff availability and exact normal discharge; acknowledgment/host are not vetoes over known records.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    internal sealed class PreAcquireHandoff : ILiveHandoff, IWorkKick
    {
        private readonly PreAcquireRecord _record;
        private readonly PreAcquireAuthority _authority;
        private readonly object _gate = new object();
        private Handoff _handoff;
        internal volatile bool Available = true;
        internal PreAcquirePeer Earlier;
        internal int Reads;
        internal bool Bound { get { lock (_gate) return _handoff != null; } }
        internal PreAcquireHandoff(PreAcquireRecord record, PreAcquireAuthority authority) { _record = record; _authority = authority; }

        public LiveHandoffAnswer OfferLiveHandoff(LiveHandoffRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new LiveHandoffAnswer(end == CutEnd.Expired ? LiveHandoffStatus.Expired : LiveHandoffStatus.Cancelled, null, ImmutableArray<HandoffBlocker>.Empty);
            PreAcquireCase.Require(ReferenceEquals(request.Grant, _authority.Grant), "foreign local handoff grant");
            ExecutionSnapshot view = _record.Snapshot();
            PreAcquireCase.Require(view.Terminal != null && view.RecordingClosure != null && Cleanup(view) && Delivery(view), "handoff before recorded prerequisites");
            if (!Available) return new LiveHandoffAnswer(LiveHandoffStatus.Unavailable, null, ImmutableArray<HandoffBlocker>.Empty);
            lock (_gate)
            {
                if (_handoff == null) _handoff = new Handoff(view.Terminal.Identity, 0, ImmutableArray<OwedWork>.Empty, view.Revision + 1, request.Grant.Epoch);
                return new LiveHandoffAnswer(LiveHandoffStatus.HandoffBound, _handoff, ImmutableArray<HandoffBlocker>.Empty);
            }
        }

        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref Reads);
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new SettlementAnswer(end == CutEnd.Expired ? SettlementStatus.Expired : SettlementStatus.Cancelled, SettlementBasis.None, ImmutableArray<SettlementBlocker>.Empty);
            PreAcquireCase.Require(Earlier != null && PreAcquireCase.Same(request.Execution, Earlier.Record.Binding), "unarranged predecessor record");
            ExecutionSnapshot view = Earlier.Record.Snapshot();
            PreAcquireCase.Require(view.Activation != null, "missing activation branch not arranged");
            if (view.Terminal == null) return Owed(SettlementBlocker.TerminalNotDurable);
            if (!string.IsNullOrEmpty(request.ExpectedTerminalIdentity) && request.ExpectedTerminalIdentity != view.Terminal.Identity) return Owed(SettlementBlocker.TerminalMismatch);
            if (view.RecordingClosure == null) return Owed(SettlementBlocker.WritersNotRetired);
            if (!Cleanup(view)) return Owed(SettlementBlocker.CleanupNotObserved);
            if (!Earlier.Handoff.Bound) return Owed(SettlementBlocker.HandoffNotBound);
            if (!Earlier.Authority.Released) return Owed(SettlementBlocker.BindingTenureActive);
            return new SettlementAnswer(SettlementStatus.Settled, SettlementBasis.Discharged, ImmutableArray<SettlementBlocker>.Empty);
        }

        private static bool Cleanup(ExecutionSnapshot view) { return view.Events.Any(x => x.Kind == LifecycleFactKind.Cleanup && x.Effect == ObservedEffect.Observed); }
        private static bool Delivery(ExecutionSnapshot view) { return view.Events.Any(x => x.Kind == LifecycleFactKind.TerminalDelivery && (x.Delivery == TerminalDeliveryStanding.Delivered || x.Delivery == TerminalDeliveryStanding.Undeliverable)); }
        private static SettlementAnswer Owed(SettlementBlocker blocker) { return new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None, ImmutableArray.Create(blocker)); }
        public KickAnswer Kick(KickRequest request)
        {
            PreAcquireCase.Require(_authority.Released && PreAcquireCase.Same(request.Binding, _record.Binding), "kick before exact local release");
            return KickAnswer.Closed;
        }
    }
}
