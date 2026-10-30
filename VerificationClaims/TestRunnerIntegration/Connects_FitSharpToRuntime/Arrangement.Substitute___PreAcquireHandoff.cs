// ◆ Local handoff availability and exact normal discharge; acknowledgment/host are not vetoes over known records.
using System;
using System.Collections.Immutable;
using System.Collections.Generic;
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
        private readonly PreAcquireOrder _order;
        private Handoff _handoff;
        private long _boundOrder;
        private readonly List<SettlementRequest> _settlements = new List<SettlementRequest>();
        internal volatile bool Available = true;
        internal PreAcquirePeer Earlier;
        internal int Reads;
        internal int UnavailableOffers;
        internal bool Bound { get { lock (_gate) return _handoff != null; } }
        internal long BoundOrder { get { lock (_gate) return _boundOrder; } }
        internal SettlementRequest[] Settlements { get { lock (_gate) return _settlements.ToArray(); } }
        internal PreAcquireHandoff(PreAcquireRecord record, PreAcquireAuthority authority, PreAcquireOrder order) { _record = record; _authority = authority; _order = order; }

        public LiveHandoffAnswer OfferLiveHandoff(LiveHandoffRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new LiveHandoffAnswer(end == CutEnd.Expired ? LiveHandoffStatus.Expired : LiveHandoffStatus.Cancelled, null, ImmutableArray<HandoffBlocker>.Empty);
            PreAcquireCase.Require(ReferenceEquals(request.Grant, _authority.Grant), "foreign local handoff grant");
            lock (_gate)
                if (_handoff != null) return new LiveHandoffAnswer(LiveHandoffStatus.HandoffBound, _handoff, ImmutableArray<HandoffBlocker>.Empty);
            ExecutionSnapshot view = _record.Snapshot();
            PreAcquireCase.Require(view.Terminal != null && view.RecordingClosure != null && Cleanup(view) && Delivery(view), "handoff before recorded prerequisites");
            if (!Available)
            {
                Interlocked.Increment(ref UnavailableOffers);
                return new LiveHandoffAnswer(LiveHandoffStatus.Unavailable, null, ImmutableArray<HandoffBlocker>.Empty);
            }
            PreAcquireCase.Require(_authority.Active(request.Grant), "new handoff after local authority release");
            lock (_gate)
            {
                if (_handoff == null)
                {
                    _handoff = new Handoff(view.Terminal.Identity, 0, ImmutableArray<OwedWork>.Empty, view.Revision + 1, request.Grant.Epoch);
                    _boundOrder = _order.Next();
                }
                return new LiveHandoffAnswer(LiveHandoffStatus.HandoffBound, _handoff, ImmutableArray<HandoffBlocker>.Empty);
            }
        }

        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref Reads);
            lock (_gate) _settlements.Add(request);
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
