// ◆ Reads the durable release facts, binds the handoff and answers an earlier execution's settlement; owns no durable
//   truth.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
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
    // [Constraint] Protocol: both operations read one unpinned Summary (a fully validated settled prefix), and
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
        private readonly TimeProvider _time;
        private readonly ExecutionReadPageBudget _pageBudget;
        private readonly ExecutionReadWorkBudget _workBudget;
        private readonly SourceReadPageBudget _inventoryPageBudget;
        private readonly SourceReadWorkBudget _inventoryWorkBudget;

        internal LiveHandoff(IExecutionRead history, IAuthorityRead authority, IEvidenceFinalization finalization, IEvidenceRead evidence, IHostObservation observation, TimeProvider time, ExecutionReadPageBudget pageBudget, ExecutionReadWorkBudget workBudget, SourceReadPageBudget inventoryPageBudget, SourceReadWorkBudget inventoryWorkBudget)
        {
            _history = history;
            _authority = authority;
            _finalization = finalization;
            _evidence = evidence;
            _observation = observation;
            _time = time;
            _pageBudget = pageBudget;
            _workBudget = workBudget;
            _inventoryPageBudget = inventoryPageBudget;
            _inventoryWorkBudget = inventoryWorkBudget;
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
            ReadExecutionResult read = ReadSummary(request.Execution, request.Cut, cancellation);
            if (read.Status == ReadExecutionStatus.Expired) return Settlement(SettlementStatus.Expired, SettlementBasis.None);
            if (read.Status == ReadExecutionStatus.Cancelled) return Settlement(SettlementStatus.Cancelled, SettlementBasis.None);
            if (Inconsistent(read)) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
            if (ActivationAbsent(read))
            {
                if (request.ActivationAcknowledged || !string.IsNullOrEmpty(request.ExpectedTerminalIdentity)) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
                return NeverActivated(request, cancellation);
            }
            if (read.Status != ReadExecutionStatus.Ready || read.Page == null || read.Page.Summary == null) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
            return Activated(request, read.Page.Summary, cancellation);
        }

        private SettlementAnswer Activated(SettlementRequest request, ExecutionSummary snapshot, CancellationToken cancellation)
        {
            TerminalSnapshot terminal = snapshot.Terminal;
            bool terminalMissing = terminal == null;
            bool mismatch = !terminalMissing && !string.IsNullOrEmpty(request.ExpectedTerminalIdentity) && !string.Equals(terminal.Identity, request.ExpectedTerminalIdentity);
            bool writersOpen = snapshot.RecordingClosure == null;
            bool cleanupOpen = snapshot.LatestCleanupEffect != ObservedEffect.Observed;
            bool handoffMissing = false, tenureHeld = false;
            if (!terminalMissing && !mismatch)
            {
                EvidenceAnswer evidence = ReadInventorySummary(request.Execution, request.Cut, cancellation);
                if (evidence.Status == EvidenceReadStatus.Expired) return Settlement(SettlementStatus.Expired, SettlementBasis.None);
                if (evidence.Status == EvidenceReadStatus.Cancelled) return Settlement(SettlementStatus.Cancelled, SettlementBasis.None);
                if (evidence.Status == EvidenceReadStatus.Absent) handoffMissing = true;
                else if (evidence.Status != EvidenceReadStatus.Ready || evidence.Page == null || evidence.Page.Summary == null) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
                else
                {
                    Handoff handoff = evidence.Page.Summary.Handoff;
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
            ReadExecutionResult read = ReadSummary(request.Grant.Binding, request.Cut, cancellation);
            if (read.Status == ReadExecutionStatus.Expired) return Handoff(LiveHandoffStatus.Expired, null);
            if (read.Status == ReadExecutionStatus.Cancelled) return Handoff(LiveHandoffStatus.Cancelled, null);
            if (read.Status == ReadExecutionStatus.Refused) return Handoff(LiveHandoffStatus.Refused, null);
            if (read.Status != ReadExecutionStatus.Ready || read.Page == null || read.Page.Summary == null) return Handoff(LiveHandoffStatus.Unavailable, null);

            ExecutionSummary snapshot = read.Page.Summary;
            bool terminalMissing = snapshot.Terminal == null, writersOpen = snapshot.RecordingClosure == null;
            bool cleanupOpen = snapshot.LatestCleanupEffect != ObservedEffect.Observed, deliveryOpen = !snapshot.TerminalDeliverySettled;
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
            ReadExecutionResult again = ReadSummary(request.Execution, request.Cut, cancellation);
            if (again.Status == ReadExecutionStatus.Expired) return Settlement(SettlementStatus.Expired, SettlementBasis.None);
            if (again.Status == ReadExecutionStatus.Cancelled) return Settlement(SettlementStatus.Cancelled, SettlementBasis.None);
            if (Inconsistent(again)) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
            if (ActivationAbsent(again)) return Settlement(SettlementStatus.Settled, SettlementBasis.NeverActivated);
            if (again.Status != ReadExecutionStatus.Ready || again.Page == null || again.Page.Summary == null) return Settlement(SettlementStatus.Unavailable, SettlementBasis.None);
            return Activated(request, again.Page.Summary, cancellation);
        }

        // [Constraint] scanning one unpinned Summary stays within this operation's original cut. The separate read
        //   after observing the original host unable to write starts fresh and cannot reuse an earlier captured pin.
        private ReadExecutionResult ReadSummary(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ExecutionReadCursor cursor = null;
            ExecutionHistoryPin captured = null;
            long passes = -1, offset = -1;
            try
            {
                while (true)
                {
                    CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    if (end != CutEnd.None) return ReadEnded(end);
                    ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(binding, null,
                        ExecutionReadSelection.ForSummary(), _pageBudget, _workBudget, cursor, cut), cancellation);
                    ExecutionReadProgress progress = read == null ? null : read.Progress;
                    if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                    end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    if (end != CutEnd.None) return ReadEnded(end);
                    if (read == null) return Unread();
                    if (read.Status == ReadExecutionStatus.Scanning)
                    {
                        if (progress == null || cursor == null || string.IsNullOrEmpty(cursor.Token) || !PinFor(progress.CapturedPin, binding)
                            || captured != null && !SamePin(captured, progress.CapturedPin) || progress.CompletedPasses < 0
                            || progress.NextOffset < 0 || progress.NextOffset > progress.CapturedPin.CommittedEndOffset
                            || progress.CompletedPasses < passes || progress.CompletedPasses == passes && progress.NextOffset <= offset) return Unread();
                        captured = progress.CapturedPin;
                        passes = progress.CompletedPasses;
                        offset = progress.NextOffset;
                        continue;
                    }
                    if (read.Status == ReadExecutionStatus.Ready && (read.Page == null || read.Page.Summary == null
                        || read.Page.Selection == null || read.Page.Selection.Kind != ExecutionReadKind.Summary || !PinFor(read.Page.Pin, binding)
                        || captured != null && !SamePin(captured, read.Page.Pin))) return Unread();
                    if (read.Status == ReadExecutionStatus.ExecutionAbsent && captured != null && captured.Revision != 0) return Unread();
                    return read;
                }
            }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
        }

        private static ReadExecutionResult ReadEnded(CutEnd end)
        { return new ReadExecutionResult(end == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled, ReadUnavailableReason.None, RefusalExplanation.None); }

        private static ReadExecutionResult Unread()
        { return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage, RefusalExplanation.None); }

        private static bool PinFor(ExecutionHistoryPin pin, ExecutionBinding binding)
        {
            return pin != null && pin.Revision >= 0 && pin.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(pin.TailDigest)
                && pin.Binding != null && binding != null && pin.Binding.Root != null && binding.Root != null
                && string.Equals(pin.Binding.Root.Identity, binding.Root.Identity) && string.Equals(pin.Binding.ActivationId, binding.ActivationId)
                && SameExecutionId(pin.Binding.ExecutionId, binding.ExecutionId);
        }

        private static bool SamePin(ExecutionHistoryPin a, ExecutionHistoryPin b)
        { return PinFor(a, b == null ? null : b.Binding) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && string.Equals(a.TailDigest, b.TailDigest); }

        // [Constraint] only the qualified inventory header is needed for the terminal-bound handoff/tenure. An
        //   incomplete/pressured inventory read cannot discharge anything, and holds no cursor across this call.
        private EvidenceAnswer ReadInventorySummary(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            EvidenceReadCursor cursor = null;
            long passes = -1, offset = -1;
            try
            {
                while (true)
                {
                    CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    if (end != CutEnd.None) return EndedInventory(end);
                    EvidenceAnswer read = _evidence.ReadEvidence(new ReadEvidenceRequest(binding, null, EvidenceReadSelection.ForSummary(),
                        0, _inventoryPageBudget, _inventoryWorkBudget, cursor, cut), cancellation);
                    EvidenceReadProgress progress = read == null ? null : read.Progress;
                    if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                    end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    if (end != CutEnd.None) return EndedInventory(end);
                    if (read == null) return UnreadInventory();
                    if (read.Status == EvidenceReadStatus.Scanning)
                    {
                        if (progress == null || cursor == null || string.IsNullOrEmpty(cursor.Token) || progress.CompletedPasses < 0
                            || progress.NextInputOffset < 0 || progress.CompletedPasses < passes
                            || progress.CompletedPasses == passes && progress.NextInputOffset <= offset) return UnreadInventory();
                        passes = progress.CompletedPasses;
                        offset = progress.NextInputOffset;
                        continue;
                    }
                    if (read.Status == EvidenceReadStatus.Ready && (read.Page == null || read.Page.Summary == null || read.Page.Selection == null
                        || read.Page.Selection.Kind != EvidenceReadKind.Summary || !InventoryPinFor(read.Page.Pin, binding))) return UnreadInventory();
                    return read;
                }
            }
            finally { if (cursor != null) _evidence.ReleaseEvidenceRead(cursor); }
        }

        private static bool InventoryPinFor(InventoryReadPin pin, ExecutionBinding binding)
        {
            return pin != null && pin.Revision >= 0 && pin.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(pin.TailDigest)
                && pin.Binding != null && binding != null && pin.Binding.Root != null && binding.Root != null
                && string.Equals(pin.Binding.Root.Identity, binding.Root.Identity) && string.Equals(pin.Binding.ActivationId, binding.ActivationId)
                && SameExecutionId(pin.Binding.ExecutionId, binding.ExecutionId);
        }

        private static bool SameExecutionId(string a, string b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                char x = a[i], y = b[i];
                if (x >= 'A' && x <= 'Z') x = (char)(x + ('a' - 'A'));
                if (y >= 'A' && y <= 'Z') y = (char)(y + ('a' - 'A'));
                if (x != y) return false;
            }
            return true;
        }

        private static EvidenceAnswer EndedInventory(CutEnd end)
        { return new EvidenceAnswer(end == CutEnd.Expired ? EvidenceReadStatus.Expired : EvidenceReadStatus.Cancelled, null, null, null, SourceReadIssue.None); }

        private static EvidenceAnswer UnreadInventory()
        { return new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.Storage); }

        private static bool ActivationAbsent(ReadExecutionResult read)
        {
            return read.Status == ReadExecutionStatus.ExecutionAbsent || read.Status == ReadExecutionStatus.Ready
                && read.Page != null && read.Page.Summary != null && read.Page.Summary.Activation == null && Empty(read.Page.Summary);
        }

        // [Constraint] unknown command cardinality cannot establish an empty activation. Other known facts without
        //   activation are inconsistent; either case remains unavailable, never NeverActivated.
        private static bool Inconsistent(ReadExecutionResult read)
        {
            return read.Status == ReadExecutionStatus.Ready && read.Page != null && read.Page.Summary != null
                && read.Page.Summary.Activation == null && !Empty(read.Page.Summary);
        }

        private static bool Empty(ExecutionSummary summary)
        { return summary.Terminal == null && summary.RecordingClosure == null && summary.DistinctCommandCount == 0 && summary.LifecycleCount == 0; }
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
