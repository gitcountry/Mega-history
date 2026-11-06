//◆ Serialize one lifecycle attempt while keeping stop admission independent from record I/O.
//◆ Best-known arts: explicit state machine; short critical sections; original-value retention.
//◇ Minimal sufficiency: one host state replaces an orchestration framework and cross-owner storage locks.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal enum LifecyclePhase { Starting, Admitting, Ending, Released }
    internal sealed class LifecycleStanding
    {
        private const int Free = 0;
        private const int Held = 1;
        //◆ Two independent one-holder slots: a caller operation and the single record commit. Neither is a lock,
        //◆ so no holder ever waits for the other and a losing caller answers owed instead of queueing.
        private int _attemptSlot;
        private int _commitSlot;
        private int _readerSlot;
        private int _phase = (int)LifecyclePhase.Starting;
        //◆ This instance's one original proposal together with its own live origin, published as a single
        //◆ reference so no reader can see the proposal without the cut it was stamped from.
        private OriginalActivation _original;
        private int _activationAcknowledged;
        private CommandOutcomeSummary _commands = new CommandOutcomeSummary(0, false, 0);
        private OutcomeCommand _lastAcceptedCommand;
        private TerminalSnapshot _acceptedTerminal;
        private PendingCommandCommit _pending;
        //◆ The one optional session-diagnostics batch in flight, in its OWN slot. It is never the mandatory
        //◆ commit slot above: an unacknowledged diagnostics append must not stall a command reply or the
        //◆ terminal election, and a command write must not be able to displace retained browser evidence.
        private PendingSessionDiagnostics _pendingDiagnostics;
        //◆ The coverage carried by the last diagnostics row this owner actually made durable: six small values,
        //◆ never the events of that row. It exists so an unchanged reading writes nothing, which at the owned
        //◆ pace would otherwise be an append every quarter second for a whole execution.
        private SessionDiagnosticsCoverage _acknowledgedCoverage;
        private long _diagnosticsCursor;
        private int _diagnosticsSlot;
        //◆ Set only once the one unknown-collection gap is durable. An unestablished reading recurs on every
        //◆ pass, so without this latch the same disclosure would be appended again and again; with it, an
        //◆ accepted gap also stops that unknown blocking this execution's close forever.
        private int _diagnosticsUnknownDisclosed;
        //◆ Admission and the sealing barrier share one gate. No record I/O runs under it.
        private readonly object _runnerLossGate = new object();
        private LifecycleFact _runnerLoss;
        private bool _runnerLossRecorded;
        private LifecycleFact _runnerExit;
        private bool _runnerExitRecorded;
        private bool _runnerLossClosed;
        private LifecycleFact _endingCause;
        private ObservationTime _admissionClosure;
        private ICommandFactReader _outstandingReader;
        private long _boundaryCursor;
        private int _faultGeneration;
        private int _delivery = (int)TerminalDeliveryStanding.None;
        private readonly List<OutcomeCommand> _succeededSessionEnds = new List<OutcomeCommand>();

        internal bool TryBeginAttempt()
        { return Interlocked.CompareExchange(ref _attemptSlot, Held, Free) == Free; }
        //◆ Commit serialization is independent from line/browser waits and never gates stop or deadline admission
        //◆ closure.
        //◆ A losing caller returns owed and retains its original fact at its source; it neither drops nor queues a
        //◆ rewrite.
        internal bool TryBeginCommit()
        { return Interlocked.CompareExchange(ref _commitSlot, Held, Free) == Free; }
        internal void EndCommit()
        { Interlocked.Exchange(ref _commitSlot, Free); }
        internal void EndAttempt()
        { Interlocked.Exchange(ref _attemptSlot, Free); }
        //◆ The first closure's own observation is the admission-closure instant and the source cutoff, and an
        //◆  UNESTABLISHED observation is still that closure: a later closer never restamps it, so a delayed
        //◆  deadline wake cannot move the cut it already closed on, whether or not a clock answered the first one.
        //◆ The phase this same step advances is what separates "closed with no established reading" from "never
        //◆  closed". A null-sentinel exchange cannot express that difference, so it admitted exactly the restamp
        //◆  this law forbids.
        //◆ The check, the assignment and that advance share the admission gate, so two closers can never both
        //◆  observe an unclosed phase and let the second one's reading land over the first one's.
        //◇ Ending has exactly one producer -- this method -- so reaching it preserves the first closure. A
        //◇ phase already at or beyond Ending refuses a later closure either way: this method already froze
        //◇ one, or the execution reached Released without ever closing admission -- never a claim that
        //◇ Released proves a prior close, only that a later reading must not become this execution's cutoff.
        internal void CloseAdmission(ObservationTime observed)
        {
            lock (_runnerLossGate)
            {
                if (ReadPhase() >= LifecyclePhase.Ending) return;
                _admissionClosure = observed;
                AdvancePhase(LifecyclePhase.Ending);
            }
        }
        internal LifecyclePhase ReadPhase()
        { return (LifecyclePhase)_phase; }
        internal TerminalSnapshot ReadAcceptedTerminal()
        { return _acceptedTerminal; }
        //◆ The accepted immutable first terminal always wins: it is installed once, from the record's own durable
        //◆ fact, and a later read or proposal never rewrites it.
        internal void RetainAcceptedTerminal(TerminalSnapshot accepted)
        {
            if (accepted == null) return;
            Interlocked.CompareExchange(ref _acceptedTerminal, accepted, null);
        }
        //◆ One exact payload plus decision occupies this slot; settle it before proposing or admitting any later write.
        internal PendingCommandCommit ReadPendingCommit()
        { return _pending; }
        //◆ Single assignment: an occupied slot is never replaced, so no producer can lose another producer's
        //◆ original payload, observations or frozen decision. False means this caller did not take the slot and
        //◆ owes its own fact at its own source.
        internal bool RetainPendingCommit(PendingCommandCommit pending)
        { return pending != null && Interlocked.CompareExchange(ref _pending, pending, null) == null; }
        //◆ Confirm the same occupied slot on Committed/Existing, install once, then clear; never dedupe by global
        //◆ revision. No other reply disproves the original acceptance, so the payload and frozen decision stay
        //◆ retained for a further retry under a fresh storage wait cut.
        //◆ projected is the caller's own already-computed accepted state (shared projection rule), taken as an
        //◆ immutable argument since electing accepted meaning is policy this owner only latches; a null
        //◆ projection installs nothing, since there was no accepted admission to project from.
        internal bool ConfirmPendingCommit(PendingCommandCommit pending, CommandWriteAnswer acknowledged,
            OutcomeCommand projected)
        {
            if (acknowledged == null || acknowledged.Write == null) return false;
            if (!Installs(pending, acknowledged.Write.Status)) return false;
            InstallAccepted(pending, acknowledged.Terminal);
            if (projected != null) _lastAcceptedCommand = projected;
            _pending = null;
            return true;
        }
        internal bool ConfirmPendingCommit(PendingCommandCommit pending, FactWriteAnswer acknowledged)
        {
            if (acknowledged == null) return false;
            if (!Installs(pending, acknowledged.Status)) return false;
            InstallAccepted(pending, null);
            //◆ Acknowledging a retained boundary observation advances the cursor for THAT original loss, as part
            //◆ of the same acknowledgement, so the next drain does not read it again and propose a second policy
            //◆ decision for a boundary this owner already committed.
            if (pending.BoundarySequence > 0) AdvanceBoundaryCursor(pending.BoundarySequence);
            lock (_runnerLossGate)
            {
                if (_runnerLoss != null && ReferenceEquals(_runnerLoss, pending.Lifecycle))
                    _runnerLossRecorded = true;
                if (_runnerExit != null && ReferenceEquals(_runnerExit, pending.Lifecycle))
                    _runnerExitRecorded = true;
            }
            _pending = null;
            return true;
        }
        //◆ One holder drains diagnostics at a time, so two autonomous passes never read the same span twice or
        //◆ propose over each other. It is a slot, not a lock: a losing caller drains nothing and returns.
        //◇ Deliberately independent of the attempt and commit slots: a held optional Evidence write must not be
        //◇ able to refuse an authored command, which is what sharing _attemptSlot would do.
        internal bool TryBeginDiagnostics()
        { return Interlocked.CompareExchange(ref _diagnosticsSlot, Held, Free) == Free; }
        internal void EndDiagnostics()
        { Interlocked.Exchange(ref _diagnosticsSlot, Free); }
        internal PendingSessionDiagnostics ReadPendingDiagnostics()
        { return _pendingDiagnostics; }
        //◆ Single assignment: an occupied slot is never replaced, so a later pass can never lose the exact
        //◆ retained payload whose acceptance is still unknown. False means this caller took nothing.
        internal bool RetainPendingDiagnostics(PendingSessionDiagnostics pending)
        {
            return pending != null
                && Interlocked.CompareExchange(ref _pendingDiagnostics, pending, null) == null;
        }
        //◆ Only the acknowledgement of that same occupied batch, and only an actual Committed or Existing,
        //◆ advances the cursor and frees the slot. Every other answer, and every throw, keeps the exact batch
        //◆ retained for an identical retry: an unknown append is not a durable one, and a released cursor would
        //◆ turn those events into silence the producer is then free to drop.
        internal bool ConfirmPendingDiagnostics(PendingSessionDiagnostics pending, FactWriteAnswer acknowledged,
            SessionDiagnosticsCoverage carried)
        {
            if (pending == null || acknowledged == null) return false;
            if (!ReferenceEquals(_pendingDiagnostics, pending)) return false;
            if (acknowledged.Status != FactWriteStatus.Committed
                && acknowledged.Status != FactWriteStatus.Existing) return false;
            AdvanceDiagnosticsCursor(pending.LastSequence);
            //◆ Whatever row became durable carried this coverage, whether it also carried events or was a
            //◆ counter-only disclosure, so this is now the last coverage that is actually recorded. A gap row
            //◆ states no coverage and so changes none.
            if (carried != null) _acknowledgedCoverage = carried;
            if (pending.Gap != null) Interlocked.Exchange(ref _diagnosticsUnknownDisclosed, Held);
            _pendingDiagnostics = null;
            return true;
        }
        //◆ True once the unknown-collection gap is actually durable, so it is proposed exactly once.
        internal bool IsDiagnosticsUnknownDisclosed()
        { return Interlocked.CompareExchange(ref _diagnosticsUnknownDisclosed, Free, Free) == Held; }
        //◆ Null until one diagnostics row has actually been made durable. That emptiness is the initial
        //◆ not-yet-known standing, and it is deliberately distinct from a durable row whose counters are all
        //◆ zero: the first reading must be recorded even when nothing has been dropped yet.
        internal SessionDiagnosticsCoverage ReadAcknowledgedCoverage()
        { return _acknowledgedCoverage; }
        internal bool HasAcknowledgedCoverage()
        { return _acknowledgedCoverage != null; }
        //◆ The highest diagnostic sequence this owner has actually made durable, and therefore the only
        //◆ acknowledgement the producer may act on. Forward only.
        internal void AdvanceDiagnosticsCursor(long sequence)
        {
            long seen = Interlocked.CompareExchange(ref _diagnosticsCursor, 0, 0);
            while (seen < sequence)
            {
                long found = Interlocked.CompareExchange(ref _diagnosticsCursor, sequence, seen);
                if (found == seen) return;
                seen = found;
            }
        }
        internal long ReadDiagnosticsCursor()
        { return Interlocked.CompareExchange(ref _diagnosticsCursor, 0, 0); }

        internal bool TryRetainRunnerLoss(LifecycleFact loss, LifecycleFact exit, out ObservationAnswer declined)
        {
            lock (_runnerLossGate)
            {
                declined = ObservationAnswer.Ignored;
                if (_runnerLossClosed) return false;
                if (_runnerLoss != null)
                {
                    if (!string.Equals(_runnerLoss.Identity, loss.Identity, StringComparison.Ordinal))
                        declined = ObservationAnswer.Owed;
                    return false;
                }
                _runnerLoss = loss;
                _runnerExit = exit;
                return true;
            }
        }

        internal LifecycleFact ReadOwedRunnerLoss()
        {
            lock (_runnerLossGate)
                return !_runnerLossRecorded ? _runnerLoss : _runnerExitRecorded ? null : _runnerExit;
        }

        //◆ A pre-append capacity refusal settles only the exact supplemental exit. The exit stays unestablished.
        internal bool TrySettleUnwrittenRunnerExit(PendingCommandCommit pending, FactWriteAnswer answer)
        {
            if (answer.Status != FactWriteStatus.Refused || answer.Fault != RecordFault.Capacity) return false;
            lock (_runnerLossGate)
            {
                if (_runnerExit == null || !ReferenceEquals(_pending, pending)
                    || !ReferenceEquals(_runnerExit, pending.Lifecycle)) return false;
                _runnerExit = null;
                _pending = null;
                return true;
            }
        }

        internal bool TryCloseRunnerLossAdmission()
        {
            lock (_runnerLossGate)
            {
                if ((_runnerLoss != null && !_runnerLossRecorded) || (_runnerExit != null && !_runnerExitRecorded))
                    return false;
                _runnerLossClosed = true;
                return true;
            }
        }

        //◆ End and deadline observations latch before commit contention.
        internal void RetainEndingCause(LifecycleFact cause)
        { Interlocked.CompareExchange(ref _endingCause, cause, null); }
        internal LifecycleFact ReadEndingCause()
        { return _endingCause; }
        //◆ Store only a confirmed Succeeded EndSession with its actual observed pair; keep one entry per real session.
        internal void RememberSucceededSessionEnd(OutcomeCommand acceptedEnd)
        {
            if (acceptedEnd == null || acceptedEnd.Intent != CommandIntent.EndSession) return;
            if (acceptedEnd.Stage != CommandStage.Completed) return;
            if (acceptedEnd.Result != ObjectiveResultKind.Succeeded) return;
            if (acceptedEnd.Session == null) return;
            for (int index = 0; index < _succeededSessionEnds.Count; index++)
                if (SameSession(_succeededSessionEnds[index].Session, acceptedEnd.Session)) return;
            _succeededSessionEnds.Add(acceptedEnd);
        }
        internal OutcomeCommand FindSucceededSessionEnd(ObservedSession session)
        {
            if (session == null) return null;
            for (int index = 0; index < _succeededSessionEnds.Count; index++)
                if (SameSession(_succeededSessionEnds[index].Session, session)) return _succeededSessionEnds[index];
            return null;
        }

        //◆ This instance's one original proposal and the live cut it was stamped from are retained together,
        //◆ before the first append, and first-wins: a retry proposes nothing new, so the deadline keeps running
        //◆ from the original reading however long the acknowledgement takes.
        //◆ True only for the caller that actually installed them, so exactly one caller arms the deadline and
        //◆ starts capture for this execution.
        internal bool RetainProposedActivation(ActivationSnapshot proposed, MonotonicCut liveExecutionCut)
        {
            if (proposed == null) return false;
            OriginalActivation original = new OriginalActivation(proposed, liveExecutionCut);
            if (Interlocked.CompareExchange(ref _original, original, null) != null) return false;
            AdvancePhase(LifecyclePhase.Admitting);
            return true;
        }
        //◆ The one activation of this instance, pending or acknowledged. Its presence is this owner's own standing,
        //◆ never a durable header another owner wrote.
        internal ActivationSnapshot ReadActivation()
        {
            OriginalActivation original = _original;
            return original != null ? original.Proposal : null;
        }
        //◆ Pending until its own append is acknowledged. Only an acknowledged activation admits authored work;
        //◆ a pending one still owns the deadline, the stop course and the ending.
        internal void AcknowledgeActivation()
        { Interlocked.Exchange(ref _activationAcknowledged, Held); }
        internal bool IsActivationAcknowledged()
        { return Interlocked.CompareExchange(ref _activationAcknowledged, Free, Free) == Held; }
        //◆ Null until this instance retained its own proposal: there is no fallback origin to operate on.
        internal MonotonicCut? ReadLiveExecutionCut()
        {
            OriginalActivation original = _original;
            return original != null ? original.LiveCut : (MonotonicCut?)null;
        }
        //◆ A supported-completion failure the ending caller reported, held apart from the accepted summary because
        //◆ an accepted command append replaces that summary wholesale and would otherwise drop it. Set only: a
        //◆ failure already answered is not undone by later healthy work.
        private int _reportedSupportedFailure;
        internal void ObserveReportedSupportedFailure()
        { Interlocked.Exchange(ref _reportedSupportedFailure, Held); }

        //◆ The accepted summary, raised by a reported supported-completion failure. Otherwise it changes only with
        //◆ an accepted append of that same exact fact.
        //◆ The report raises SupportedFailure and nothing else: it is not a newly counted soft failure, so it
        //◆ consumes none of the frozen continuation allowance, and it is not an unresolved command.
        internal CommandOutcomeSummary ReadCommandSummary()
        {
            CommandOutcomeSummary accepted = _commands;
            return !accepted.SupportedFailure
                && Interlocked.CompareExchange(ref _reportedSupportedFailure, Free, Free) == Held
                ? new CommandOutcomeSummary(accepted.SoftFailureCount, true,
                    accepted.UnresolvedWithoutProviderLossCount)
                : accepted;
        }
        //◆ One slot holding the outstanding command's own last accepted state, taken from that append's answer.
        //◆ It is the caller's PriorCommand only when the AdmissionId matches, so a preceding different authored
        //◆ command is never offered as a command's own previous state, and it is no per-line history cache.
        internal OutcomeCommand ReadLastAcceptedCommand()
        { return _lastAcceptedCommand; }
        //◆ The latched closure instant, available before any ending cause fact exists, and unestablished when
        //◆  that first closure itself established none. Read under the same admission gate that assigns it, so a
        //◆  reader never sees a stale closure beside the phase that already froze it.
        internal ObservationTime ReadAdmissionClosure()
        { lock (_runnerLossGate) return _admissionClosure; }
        //◆ Only an actually observed foreground release enters Released; a requested cleanup never does.
        internal void EnterReleased()
        { AdvancePhase(LifecyclePhase.Released); }

        //◆ One record reader at a time. A caller that does not take this slot opens no reader, so a reader whose
        //◆ close is still owed is never read over, and the slot is freed only by an established Retired close.
        internal bool TryClaimReader()
        { return Interlocked.CompareExchange(ref _readerSlot, Held, Free) == Free; }
        //◆ Retain the exact reader whenever its own close did not establish Retired, including after a timeout,
        //◆ a withdrawal or a throw: this owner keeps that native custody and re-drives the close on its next
        //◆ ending pass. A dropped reference would leave custody held with nothing left to close it.
        internal void RetainOutstandingReader(ICommandFactReader reader)
        { _outstandingReader = reader; }
        internal ICommandFactReader ReadOutstandingReader()
        { return _outstandingReader; }
        //◆ Released only by an established Retired close, which also frees the slot for the next read.
        internal void ReleaseRetiredReader()
        {
            _outstandingReader = null;
            Interlocked.Exchange(ref _readerSlot, Free);
        }
        //◆ Release a claim that never acquired a reader. It frees the slot without clearing custody, so a
        //◆ failed acquisition can never discard a reader this owner is still holding.
        internal void ReleaseUnusedReaderClaim()
        {
            if (_outstandingReader != null) return;
            Interlocked.Exchange(ref _readerSlot, Free);
        }

        //◆ The last boundary loss sequence this owner actually accounted for. It only moves forward and only over
        //◆ an accepted observation, so an owed one is read again rather than skipped.
        internal void AdvanceBoundaryCursor(long sequence)
        {
            long seen = Interlocked.CompareExchange(ref _boundaryCursor, 0, 0);
            while (seen < sequence)
            {
                long found = Interlocked.CompareExchange(ref _boundaryCursor, sequence, seen);
                if (found == seen) return;
                seen = found;
            }
        }
        internal long ReadBoundaryCursor()
        { return Interlocked.CompareExchange(ref _boundaryCursor, 0, 0); }

        //◆ One monotonic fault generation. Caller operations, the deadline callback and the ending activity all
        //◆ record faults without sharing a slot, so a pass decides its own fault blocker by comparing this
        //◆ generation across the pass; a lost increment would hide a real fault from that comparison.
        internal int CountFault()
        { return Interlocked.Increment(ref _faultGeneration); }
        //◇ Interlocked.CompareExchange against its own value is an atomic read: Volatile is not an admitted
        //◇ target in any kind here, and a plain read could observe a stale generation written by another thread.
        internal int ReadFaultGeneration()
        { return Interlocked.CompareExchange(ref _faultGeneration, 0, 0); }

        //◆ The runner's terminal delivery standing, written by whichever course answered the stop channel and
        //◆ read later by the handoff the ending pass binds, so it is latched and read atomically.
        internal void RetainDeliveryStanding(TerminalDeliveryStanding delivery)
        { Interlocked.Exchange(ref _delivery, (int)delivery); }
        internal TerminalDeliveryStanding ReadDeliveryStanding()
        { return (TerminalDeliveryStanding)Interlocked.CompareExchange(ref _delivery, 0, 0); }

        private void InstallAccepted(PendingCommandCommit pending, TerminalSnapshot acknowledgedTerminal)
        {
            if (pending.Decision != null && pending.Decision.NextCommands != null)
                _commands = pending.Decision.NextCommands;
            //◆ The record latches the first terminal; an accepted immutable terminal is never overwritten here.
            if (acknowledgedTerminal != null)
                Interlocked.CompareExchange(ref _acceptedTerminal, acknowledgedTerminal, null);
        }

        //◆ Only the acknowledgement of that same occupied slot, and only Committed or Existing, installs: a
        //◆ discarded payload would lose the original observations and miscount the accepted summary.
        private bool Installs(PendingCommandCommit pending, FactWriteStatus status)
        {
            if (pending == null || !ReferenceEquals(_pending, pending)) return false;
            return status == FactWriteStatus.Committed || status == FactWriteStatus.Existing;
        }

        private static bool SameSession(ObservedSession remembered, ObservedSession asked)
        {
            return remembered != null && asked != null && remembered.Occurrence == asked.Occurrence
                && string.Equals(remembered.SessionId, asked.SessionId);
        }

        //◆ One original activation and the live origin it was stamped from, inseparable by construction.
        private sealed class OriginalActivation
        {
            internal OriginalActivation(ActivationSnapshot proposal, MonotonicCut liveCut)
            { Proposal = proposal; LiveCut = liveCut; }
            internal ActivationSnapshot Proposal { get; }
            internal MonotonicCut LiveCut { get; }
        }

        private void AdvancePhase(LifecyclePhase reached)
        {
            int target = (int)reached;
            int seen = _phase;
            while (seen < target)
            {
                int found = Interlocked.CompareExchange(ref _phase, target, seen);
                if (found == seen) return;
                seen = found;
            }
        }
    }
}
