// ◆ Reads the durable release facts, binds the handoff and answers an earlier execution's settlement; owns no durable
//   truth.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    // [Constraint] Owns: the live release conditions, read from durable facts: binding the live handoff, and reading an
    //   earlier execution's settlement for the runner gate. An advanced epoch is one piece of evidence that the binding
    //   tenure ended; every other settlement fact is still required. Does not: hold durable truth or release authority.
    // [Constraint] Protocol: both operations read the execution once, unpinned (one settled current revision), and
    //   judge that revision's facts explicitly, so a different terminal is observed rather than read as missing:
    //   - terminal durable: the revision holds a terminal;
    //   - writers retired: the revision holds the command-recording closure. A recorded closure is not a returned
    //     write tail: Discharged also needs the end of the binding tenure, and the live release waits for its own
    //     tails before Release;
    //   - cleanup observed: the Cleanup fact of the highest revision has effect Observed, whoever recorded it;
    //   - delivery settled: a TerminalDelivery fact is Delivered or Undeliverable.
    //   A read that is Absent where a record is expected, Changing, Unavailable or Refused never yields a binding or
    //   Settled; Expired and Cancelled stay their own answers. Every call passes the request's own cut unchanged; each
    //   callee checks it before acting, so nothing is submitted after it lapsed.
    internal sealed class LiveHandoff : ILiveHandoff
    {
        private readonly IExecutionRead _history;
        private readonly IAuthorityRead _authority;
        private readonly IEvidenceFinalization _finalization;
        private readonly IEvidenceRead _evidence;
        private readonly IHostObservation _observation;

        internal LiveHandoff(IExecutionRead history, IAuthorityRead authority, IEvidenceFinalization finalization, IEvidenceRead evidence, IHostObservation observation)
        {
            _history = history;
            _authority = authority;
            _finalization = finalization;
            _evidence = evidence;
            _observation = observation;
        }

        // [Constraint] Protocol: Absent, or Found without an activation and without any other fact, is an absent
        //   activation (a revision with no activation that holds other facts is inconsistent: Unavailable). With an
        //   expected activation (ActivationAcknowledged, or a reported terminal) that is expected truth missing:
        //   Unavailable, never NeverActivated. Otherwise the exact OriginalHost (same PID and start time) must first be
        //   established unable to write further, by being observed Exited or NotPresent (Alive, Unknown, a standing
        //   naming another identity, an unreadable observation or no host named is Owed(OriginalHostMayStillWrite)),
        //   and only then is history read again: that later read, made after the host can
        //   no longer write, decides. An absent activation there is Settled(NeverActivated); an activation found there
        //   is judged as below, never from the earlier absence; a failed, refused or inconsistent later read is
        //   Unavailable.
        //   For an activated revision the blockers are TerminalNotDurable, TerminalMismatch (a named expected terminal
        //   differs), WritersNotRetired, CleanupNotObserved. Only for a durable terminal that matches is the inventory
        //   read: a handoff absent or bound for another terminal, or an inventory the read positively finds absent, is
        //   HandoffNotBound; only then is ReadTenure asked about the handoff's BoundEpoch, Held being
        //   BindingTenureActive. Settled(Discharged) needs no blocker; an unread fact is Unavailable, never Settled.
        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Execution == null) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
            ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(request.Execution, 0, "", request.Cut), cancellation);
            if (read.Status == ReadExecutionStatus.Expired) return Settlement(SettlementStatus.Expired, SettlementBasis.None);
            if (read.Status == ReadExecutionStatus.Cancelled) return Settlement(SettlementStatus.Cancelled, SettlementBasis.None);
            if (Inconsistent(read)) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
            if (ActivationAbsent(read))
            {
                if (request.ActivationAcknowledged || !string.IsNullOrEmpty(request.ExpectedTerminalIdentity)) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
                return NeverActivated(request, cancellation);
            }
            if (read.Status != ReadExecutionStatus.Found || read.Snapshot == null) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
            return Activated(request, read.Snapshot, cancellation);
        }

        private SettlementAnswer Activated(SettlementRequest request, ExecutionSnapshot snapshot, CancellationToken cancellation)
        {
            TerminalSnapshot terminal = snapshot.Terminal;
            bool terminalMissing = terminal == null;
            bool mismatch = !terminalMissing && !string.IsNullOrEmpty(request.ExpectedTerminalIdentity) && !string.Equals(terminal.Identity, request.ExpectedTerminalIdentity);
            bool writersOpen = snapshot.RecordingClosure == null;
            bool cleanupOpen = !CleanupObserved(snapshot.Events);
            bool handoffMissing = false, tenureHeld = false;
            if (!terminalMissing && !mismatch)
            {
                EvidenceAnswer evidence = _evidence.ReadEvidence(new ReadEvidenceRequest(request.Execution, null, request.Cut), cancellation);
                if (evidence.Status == EvidenceReadStatus.Expired) return Settlement(SettlementStatus.Expired, SettlementBasis.None);
                if (evidence.Status == EvidenceReadStatus.Cancelled) return Settlement(SettlementStatus.Cancelled, SettlementBasis.None);
                if (evidence.Status == EvidenceReadStatus.Absent) handoffMissing = true;
                else if (evidence.Status != EvidenceReadStatus.Found || evidence.Snapshot == null) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
                else
                {
                    Handoff handoff = evidence.Snapshot.Handoff;
                    handoffMissing = handoff == null || !string.Equals(handoff.TerminalIdentity, terminal.Identity);
                    if (!handoffMissing)
                    {
                        TenureAnswer tenure = _authority.ReadTenure(new ReadTenureRequest(request.Execution, handoff.BoundEpoch, request.Cut), cancellation);
                        if (tenure.Standing == TenureStanding.Expired) return Settlement(SettlementStatus.Expired, SettlementBasis.None);
                        if (tenure.Standing == TenureStanding.Cancelled) return Settlement(SettlementStatus.Cancelled, SettlementBasis.None);
                        if (tenure.Standing == TenureStanding.Unavailable) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
                        tenureHeld = tenure.Standing != TenureStanding.Ended;
                    }
                }
            }

            int count = (terminalMissing ? 1 : 0) + (mismatch ? 1 : 0) + (writersOpen ? 1 : 0) + (cleanupOpen ? 1 : 0) + (handoffMissing ? 1 : 0) + (tenureHeld ? 1 : 0);
            if (count == 0) return Settlement(SettlementStatus.Settled, SettlementBasis.Discharged);
            var blockers = new SettlementBlocker[count];
            int next = 0;
            if (terminalMissing) blockers[next++] = SettlementBlocker.TerminalNotDurable;
            if (mismatch) blockers[next++] = SettlementBlocker.TerminalMismatch;
            if (writersOpen) blockers[next++] = SettlementBlocker.WritersNotRetired;
            if (cleanupOpen) blockers[next++] = SettlementBlocker.CleanupNotObserved;
            if (handoffMissing) blockers[next++] = SettlementBlocker.HandoffNotBound;
            if (tenureHeld) blockers[next++] = SettlementBlocker.BindingTenureActive;
            return new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None, ImmutableArray.Create(blockers));
        }

        // [Constraint] Protocol: any blocker answers Owed with every blocker found and binds nothing. Otherwise
        //   BindHandoff(grant, that revision's terminal, TemporaryFramesRemoved, the same cut): Bound or Existing
        //   answers HandoffBound with the bound handoff; Owed carries the inventory's reason (ProducersNotRetired or
        //   TerminalNotDurable); Refused, Uncertain, StaleAuthority, Unavailable, Expired and Cancelled are answered as
        //   given. An absent record here is Unavailable: a live grant's execution is expected to exist.
        public LiveHandoffAnswer OfferLiveHandoff(LiveHandoffRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null) return Handoff(LiveHandoffStatus.Refused, null);
            ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(request.Grant.Binding, 0, "", request.Cut), cancellation);
            if (read.Status == ReadExecutionStatus.Expired) return Handoff(LiveHandoffStatus.Expired, null);
            if (read.Status == ReadExecutionStatus.Cancelled) return Handoff(LiveHandoffStatus.Cancelled, null);
            if (read.Status == ReadExecutionStatus.Refused) return Handoff(LiveHandoffStatus.Refused, null);
            if (read.Status != ReadExecutionStatus.Found || read.Snapshot == null) return Handoff(LiveHandoffStatus.Unavailable, null);

            ExecutionSnapshot snapshot = read.Snapshot;
            bool terminalMissing = snapshot.Terminal == null, writersOpen = snapshot.RecordingClosure == null;
            bool cleanupOpen = !CleanupObserved(snapshot.Events), deliveryOpen = !DeliverySettled(snapshot.Events);
            int count = (terminalMissing ? 1 : 0) + (writersOpen ? 1 : 0) + (cleanupOpen ? 1 : 0) + (deliveryOpen ? 1 : 0);
            if (count > 0)
            {
                var blockers = new HandoffBlocker[count];
                int next = 0;
                if (terminalMissing) blockers[next++] = HandoffBlocker.TerminalNotDurable;
                if (writersOpen) blockers[next++] = HandoffBlocker.WritersNotRetired;
                if (cleanupOpen) blockers[next++] = HandoffBlocker.CleanupNotObserved;
                if (deliveryOpen) blockers[next++] = HandoffBlocker.DeliveryNotSettled;
                return new LiveHandoffAnswer(LiveHandoffStatus.Owed, null, ImmutableArray.Create(blockers));
            }

            HandoffAnswer bound = _finalization.BindHandoff(new HandoffRequest(request.Grant, snapshot.Terminal.Identity, request.TemporaryFramesRemoved, request.Cut), cancellation);
            switch (bound.Status)
            {
                case HandoffStatus.Bound:
                case HandoffStatus.Existing:
                    return Handoff(LiveHandoffStatus.HandoffBound, bound.Handoff);
                case HandoffStatus.Owed:
                    if (bound.Owed == HandoffOwedReason.ProducersNotRetired) return new LiveHandoffAnswer(LiveHandoffStatus.Owed, null, ImmutableArray.Create(HandoffBlocker.ProducersNotRetired));
                    if (bound.Owed == HandoffOwedReason.TerminalNotDurable) return new LiveHandoffAnswer(LiveHandoffStatus.Owed, null, ImmutableArray.Create(HandoffBlocker.TerminalNotDurable));
                    return Handoff(LiveHandoffStatus.Owed, null);
                case HandoffStatus.Refused: return Handoff(LiveHandoffStatus.Refused, null);
                case HandoffStatus.Uncertain: return Handoff(LiveHandoffStatus.Uncertain, null);
                case HandoffStatus.StaleAuthority: return Handoff(LiveHandoffStatus.StaleAuthority, null);
                case HandoffStatus.Expired: return Handoff(LiveHandoffStatus.Expired, null);
                case HandoffStatus.Cancelled: return Handoff(LiveHandoffStatus.Cancelled, null);
                default: return Handoff(LiveHandoffStatus.Unavailable, null);
            }
        }

        // [Constraint] only a standing naming this exact host (same PID and start time) counts, and only Exited or
        //   NotPresent, which establish just one thing: that writer can write nothing further. NotPresent is not read
        //   as an exit and contributes no code, time or cause. A host not named, Alive, Unknown, a standing naming a
        //   different requested identity, and a reading that is not Found all stay Owed(OriginalHostMayStillWrite).
        private SettlementAnswer NeverActivated(SettlementRequest request, CancellationToken cancellation)
        {
            ProcessRef host = request.OriginalHost;
            if (host == null) return Owed(SettlementBlocker.OriginalHostMayStillWrite);
            ObserveProcessesResult observed = _observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(host), request.Cut), cancellation);
            if (observed.Status == ReadingStatus.Expired) return Settlement(SettlementStatus.Expired, SettlementBasis.None);
            if (observed.Status == ReadingStatus.Cancelled) return Settlement(SettlementStatus.Cancelled, SettlementBasis.None);
            if (observed.Status != ReadingStatus.Found) return Owed(SettlementBlocker.OriginalHostMayStillWrite);
            ImmutableArray<ProcessStanding> standings = observed.Standings;
            for (int i = 0; i < standings.Length; i++)
            {
                ProcessStanding standing = standings[i];
                if (standing == null || standing.Process == null) continue;
                if (standing.Process.Pid != host.Pid || standing.Process.StartTime != host.StartTime) continue;
                if (standing.State == ProcessState.Exited || standing.State == ProcessState.NotPresent) return AfterOriginalHostCannotWrite(request, cancellation);
            }
            return Owed(SettlementBlocker.OriginalHostMayStillWrite);
        }

        // [Constraint] the same required second history read as before: the earlier absence decides nothing by itself.
        private SettlementAnswer AfterOriginalHostCannotWrite(SettlementRequest request, CancellationToken cancellation)
        {
            ReadExecutionResult again = _history.ReadExecution(new ReadExecutionRequest(request.Execution, 0, "", request.Cut), cancellation);
            if (again.Status == ReadExecutionStatus.Expired) return Settlement(SettlementStatus.Expired, SettlementBasis.None);
            if (again.Status == ReadExecutionStatus.Cancelled) return Settlement(SettlementStatus.Cancelled, SettlementBasis.None);
            if (Inconsistent(again)) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
            if (ActivationAbsent(again)) return Settlement(SettlementStatus.Settled, SettlementBasis.NeverActivated);
            if (again.Status != ReadExecutionStatus.Found || again.Snapshot == null) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
            return Activated(request, again.Snapshot, cancellation);
        }

        private static bool ActivationAbsent(ReadExecutionResult read)
        {
            return read.Status == ReadExecutionStatus.Absent || read.Status == ReadExecutionStatus.Found && read.Snapshot != null && read.Snapshot.Activation == null && !CarriesFacts(read.Snapshot);
        }

        // [Constraint] a revision with no activation that still holds a terminal, closure, command or event is not a
        //   definitive absence but an inconsistent record: Unavailable.
        private static bool Inconsistent(ReadExecutionResult read)
        {
            return read.Status == ReadExecutionStatus.Found && read.Snapshot != null && read.Snapshot.Activation == null && CarriesFacts(read.Snapshot);
        }

        private static bool CarriesFacts(ExecutionSnapshot snapshot)
        {
            return snapshot.Terminal != null || snapshot.RecordingClosure != null || snapshot.Commands.Length > 0 || snapshot.Events.Length > 0;
        }

        private static bool CleanupObserved(ImmutableArray<LifecycleFact> events)
        {
            LifecycleFact latest = null;
            for (int i = 0; i < events.Length; i++)
            {
                LifecycleFact fact = events[i];
                if (fact == null || fact.Kind != LifecycleFactKind.Cleanup) continue;
                if (latest == null || fact.Revision > latest.Revision) latest = fact;
            }
            return latest != null && latest.Effect == ObservedEffect.Observed;
        }

        private static bool DeliverySettled(ImmutableArray<LifecycleFact> events)
        {
            for (int i = 0; i < events.Length; i++)
            {
                LifecycleFact fact = events[i];
                if (fact == null || fact.Kind != LifecycleFactKind.TerminalDelivery) continue;
                if (fact.Delivery == TerminalDeliveryStanding.Delivered || fact.Delivery == TerminalDeliveryStanding.Undeliverable) return true;
            }
            return false;
        }

        private static SettlementAnswer Settlement(SettlementStatus status, SettlementBasis basis)
        {
            return new SettlementAnswer(status, basis, ImmutableArray<SettlementBlocker>.Empty);
        }

        private static SettlementAnswer Owed(SettlementBlocker blocker)
        {
            return new SettlementAnswer(SettlementStatus.Owed, SettlementBasis.None, ImmutableArray.Create(blocker));
        }

        private static LiveHandoffAnswer Handoff(LiveHandoffStatus status, Handoff handoff)
        {
            return new LiveHandoffAnswer(status, handoff, ImmutableArray<HandoffBlocker>.Empty);
        }
    }
}
