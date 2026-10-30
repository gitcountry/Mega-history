// ◆ A scripted obligations box (ILiveHandoff, IWorkKick): predecessor settlement, the live handoff and the kick.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Settles_ExecutionObligations;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] queued answers first, then Settled (Discharged), HandoffBound and Enqueued. SettlementHold parks
    //   ReadSettlement after its request is recorded.
    internal sealed class ScriptedObligations : ILiveHandoff, IWorkKick
    {
        private readonly object _gate = new object();
        private readonly CallJournal _journal;
        private readonly Queue<SettlementStatus> _settlements = new Queue<SettlementStatus>();
        private readonly Queue<LiveHandoffAnswer> _handoffs = new Queue<LiveHandoffAnswer>();
        private readonly List<SettlementRequest> _settlementRequests = new List<SettlementRequest>();
        private readonly List<LiveHandoffRequest> _handoffRequests = new List<LiveHandoffRequest>();
        private readonly List<KickRequest> _kicks = new List<KickRequest>();

        internal ScriptedObligations(CallJournal journal) { _journal = journal; }

        internal SettlementRequest[] SettlementRequests { get { lock (_gate) return _settlementRequests.ToArray(); } }
        internal LiveHandoffRequest[] HandoffRequests { get { lock (_gate) return _handoffRequests.ToArray(); } }
        internal KickRequest[] Kicks { get { lock (_gate) return _kicks.ToArray(); } }

        internal Hold SettlementHold { get; set; }

        internal void QueueSettlement(params SettlementStatus[] answers)
        {
            lock (_gate) foreach (SettlementStatus answer in answers) _settlements.Enqueue(answer);
        }

        internal void QueueHandoff(params LiveHandoffAnswer[] answers)
        {
            lock (_gate) foreach (LiveHandoffAnswer answer in answers) _handoffs.Enqueue(answer);
        }

        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation)
        {
            _journal.Add("ReadSettlement");
            lock (_gate) _settlementRequests.Add(request);
            Hold hold = SettlementHold;
            if (hold != null) hold.Pass();
            lock (_gate)
            {
                SettlementStatus status = _settlements.Count > 0 ? _settlements.Dequeue() : SettlementStatus.Settled;
                return new SettlementAnswer(status, status == SettlementStatus.Settled ? SettlementBasis.Discharged : SettlementBasis.None, ImmutableArray<SettlementBlocker>.Empty);
            }
        }

        public LiveHandoffAnswer OfferLiveHandoff(LiveHandoffRequest request, CancellationToken cancellation)
        {
            _journal.Add("OfferLiveHandoff");
            lock (_gate)
            {
                _handoffRequests.Add(request);
                if (_handoffs.Count > 0) return _handoffs.Dequeue();
                return new LiveHandoffAnswer(LiveHandoffStatus.HandoffBound, null, ImmutableArray<HandoffBlocker>.Empty);
            }
        }

        internal Hold KickHold { get; set; }
        internal System.Action BeforeKick { get; set; }

        public KickAnswer Kick(KickRequest request)
        {
            _journal.Add("Kick");
            System.Action before = BeforeKick;
            if (before != null) before();
            Hold hold = KickHold;
            if (hold != null) hold.Pass();
            lock (_gate) _kicks.Add(request);
            return KickAnswer.Enqueued;
        }
    }
}
