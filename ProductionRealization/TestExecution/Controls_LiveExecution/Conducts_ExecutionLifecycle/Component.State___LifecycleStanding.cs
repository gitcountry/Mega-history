//◆ Scope: Retains one lifecycle attempt and its facts while admission stays independent of record I/O.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal enum LifecyclePhase { Starting, Admitting, Ending, Released }
    internal sealed class LifecycleStanding
    {
        private const int Free = 0;
        private const int Held = 1;
        //◆ Invariant:    A caller attempt and a commit each have an independent one-holder slot. A loser returns owed
        //◆               without waiting for the other holder.
        private int _attemptSlot;
        private int _commitSlot;
        private int _readerSlot;
        private int _phase = (int)LifecyclePhase.Starting;
        //◆ Invariant:    Publish the original activation proposal and live origin together.
        private OriginalActivation _original;
        private int _activationAcknowledged;
        private CommandOutcomeSummary _commands = new CommandOutcomeSummary(0, false, 0);
        private OutcomeCommand _lastAcceptedCommand;
        private TerminalSnapshot _acceptedTerminal;
        private int _handoffAcknowledged;
        private PendingCommandCommit _pending;
        //◆ Invariant:    An optional diagnostics write has its own slot. It cannot gate a command reply or terminal
        //◆               election, and a command write cannot displace it.
        private PendingSessionDiagnostics _pendingDiagnostics;
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep only the six acknowledged coverage values.
        //◇   Because:    An unchanged poll needs no new row and comparing it needs no retained event text.
        private SessionDiagnosticsCoverage _acknowledgedCoverage;
        private long _diagnosticsCursor;
        private int _diagnosticsSlot;
        //◆ Invariant:    Latch the unknown-collection gap only on durable acknowledgement. Its accepted disclosure no
        //◆               longer blocks closing.
        private int _diagnosticsUnknownDisclosed;
        //◆ Invariant:    Admission and the seal barrier share a gate with no record I/O inside.
        private readonly object _runnerLossGate = new object();
        private LifecycleFact _runnerLoss;
        private bool _runnerLossRecorded;
        private LifecycleFact _runnerExit;
        private bool _runnerExitRecorded;
        private bool _runnerLossClosed;
        private LifecycleFact _endingCause;
        private ResponsePolicyClosure _endingResponsePolicy;
        private LifecycleFact _offeredEndingCause;
        private ObservationTime _admissionClosure;
        private ICommandFactReader _outstandingReader;
        private long _boundaryCursor;
        private int _faultGeneration;
        private int _delivery = (int)TerminalDeliveryStanding.None;
        private readonly List<OutcomeCommand> _succeededSessionEnds = new List<OutcomeCommand>();

        internal bool TryBeginAttempt()
        { return Interlocked.CompareExchange(ref _attemptSlot, Held, Free) == Free; }
        //◆ Invariant:    Commit serialization never gates stop or deadline admission closure. The losing producer keeps
        //◆               its original fact for a retry.
        internal bool TryBeginCommit()
        { return Interlocked.CompareExchange(ref _commitSlot, Held, Free) == Free; }
        internal void EndCommit()
        { Interlocked.Exchange(ref _commitSlot, Free); }
        internal void EndAttempt()
        { Interlocked.Exchange(ref _attemptSlot, Free); }
        //◆ Invariant:    The first admission closure fixes the cutoff even when its reading is unestablished. Read and
        //◆               update it with its phase under the admission gate. Reaching Released never licenses a later
        //◆               replacement.
        //◆ BoundInference:
        //◆   From:       True.
        //◆   Warrants:   This call alone performed the closure and may act on that first transition.
        internal bool CloseAdmission(ObservationTime observed, LifecycleFact cause = null)
        {
            lock (_runnerLossGate)
            {
                if (ReadPhase() >= LifecyclePhase.Ending) return false;
                _admissionClosure = observed;
                if (cause != null) RetainEndingCause(cause);
                AdvancePhase(LifecyclePhase.Ending);
                return true;
            }
        }
        internal LifecyclePhase ReadPhase()
        { return (LifecyclePhase)_phase; }
        internal TerminalSnapshot ReadAcceptedTerminal()
        { return _acceptedTerminal; }
        //◆ Invariant:    An occupied slot retains one exact payload and its frozen decision until settled.
        internal PendingCommandCommit ReadPendingCommit()
        { return _pending; }
        internal bool RetainPendingCommit(PendingCommandCommit pending)
        { return pending != null && Interlocked.CompareExchange(ref _pending, pending, null) == null; }
        //◆ Duty:
        //◆   Actor:      Lifecycle standing.
        //◆   Do:         Confirm only the same occupied write on Committed or Existing. Install its already computed
        //◆               projection when present, then clear the slot. Every other answer retains the original for
        //◆               retry.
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
            InstallAccepted(pending, acknowledged.Terminal);
            if (pending.Kind == PendingCommandKind.Handoff)
                Interlocked.Exchange(ref _handoffAcknowledged, Held);
            //◆ Invariant:    An accepted boundary write advances only its own original loss sequence.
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
        //◆ Invariant:    Only one holder may drain diagnostics. A losing caller returns without reading, and this slot
        //◆               is independent of the attempt and commit slots.
        internal bool TryBeginDiagnostics()
        { return Interlocked.CompareExchange(ref _diagnosticsSlot, Held, Free) == Free; }
        internal void EndDiagnostics()
        { Interlocked.Exchange(ref _diagnosticsSlot, Free); }
        internal PendingSessionDiagnostics ReadPendingDiagnostics()
        { return _pendingDiagnostics; }
        //◆ Invariant:    A later diagnostics row cannot displace an occupied slot.
        internal bool RetainPendingDiagnostics(PendingSessionDiagnostics pending)
        {
            return pending != null
                && Interlocked.CompareExchange(ref _pendingDiagnostics, pending, null) == null;
        }
        //◆ Invariant:    Only Committed or Existing for this same diagnostics row frees its slot and permits cursor
        //◆               advancement. Other replies and throws retain it for exact retry.
        internal bool ConfirmPendingDiagnostics(PendingSessionDiagnostics pending, FactWriteAnswer acknowledged,
            SessionDiagnosticsCoverage carried)
        {
            if (pending == null || acknowledged == null) return false;
            if (!ReferenceEquals(_pendingDiagnostics, pending)) return false;
            if (acknowledged.Status != FactWriteStatus.Committed
                && acknowledged.Status != FactWriteStatus.Existing) return false;
            AdvanceDiagnosticsCursor(pending.LastSequence);
            //◆ Invariant:    A durable diagnostics row updates the last coverage it carries. A gap states none.
            if (carried != null) _acknowledgedCoverage = carried;
            if (pending.Gap != null) Interlocked.Exchange(ref _diagnosticsUnknownDisclosed, Held);
            _pendingDiagnostics = null;
            return true;
        }
        internal bool IsDiagnosticsUnknownDisclosed()
        { return Interlocked.CompareExchange(ref _diagnosticsUnknownDisclosed, Free, Free) == Held; }
        //◆ BoundInference:
        //◆   From:       No acknowledged diagnostic coverage.
        //◆   Warrants:   This owner has accepted no coverage reply. An acknowledged all-zero row is established
        //◆               coverage.
        //◆   LeavesOpen: A durable write whose acknowledgement was lost.
        internal SessionDiagnosticsCoverage ReadAcknowledgedCoverage()
        { return _acknowledgedCoverage; }
        internal bool HasAcknowledgedCoverage()
        { return _acknowledgedCoverage != null; }
        //◆ Invariant:    Producer acknowledgement advances only to the highest sequence this owner made durable.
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
                if (_runnerExit == null) _runnerExit = exit;
                return true;
            }
        }

        internal bool TryRetainRunnerExit(LifecycleFact exit)
        {
            lock (_runnerLossGate)
            {
                if (_runnerLossClosed || _runnerExit != null || _runnerExitRecorded) return false;
                _runnerExit = exit;
                return true;
            }
        }

        internal LifecycleFact ReadOwedRunnerLoss()
        {
            lock (_runnerLossGate)
            {
                if (_runnerLoss != null && !_runnerLossRecorded) return _runnerLoss;
                return _runnerExitRecorded ? null : _runnerExit;
            }
        }

        //◆ BoundInference:
        //◆   From:       Pre-append capacity refusal of a supplemental exit.
        //◆   Warrants:   Only that exact exit proposal settles. The exit remains unestablished.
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

        //◆ Invariant:    End and deadline observations latch before commit contention.
        internal void RetainEndingCause(LifecycleFact cause)
        { Interlocked.CompareExchange(ref _endingCause, cause, null); }
        internal LifecycleFact ReadEndingCause()
        { return _endingCause; }
        internal void RetainEndingResponsePolicy(ResponsePolicyClosure reading)
        { if (reading != null) Interlocked.CompareExchange(ref _endingResponsePolicy, reading, null); }
        internal ResponsePolicyClosure ReadEndingResponsePolicy()
        { return Interlocked.CompareExchange(ref _endingResponsePolicy, null, null); }
        //◆ Invariant:    Retain the enriched fact before its first offer, independently of the earlier raw cutoff.
        //◆               A retry returns that same object; no later observation can change an offered payload.
        internal void RetainOfferedEndingCause(LifecycleFact cause)
        { if (cause != null) Interlocked.CompareExchange(ref _offeredEndingCause, cause, null); }
        internal LifecycleFact ReadOfferedEndingCause()
        { return Interlocked.CompareExchange(ref _offeredEndingCause, null, null); }
        //◆ Invariant:    Store one confirmed successful EndSession per exact observed session pair.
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

        //◆ Invariant:    The first proposal installs its original live cut before append. Retries keep that origin even
        //◆               when acknowledgement is delayed. Only the installer may arm the deadline.
        internal bool RetainProposedActivation(ActivationSnapshot proposed, MonotonicCut liveExecutionCut)
        {
            if (proposed == null) return false;
            OriginalActivation original = new OriginalActivation(proposed, liveExecutionCut);
            if (Interlocked.CompareExchange(ref _original, original, null) != null) return false;
            AdvancePhase(LifecyclePhase.Admitting);
            return true;
        }
        //◆ BoundInference:
        //◆   From:       The retained activation, pending or acknowledged.
        //◆   Warrants:   This is the instance’s own proposal. Another writer’s durable header grants it no live
        //◆               authority.
        internal ActivationSnapshot ReadActivation()
        {
            OriginalActivation original = _original;
            return original != null ? original.Proposal : null;
        }
        //◆ Invariant:    Only an acknowledged activation admits authored work. A pending original proposal can still
        //◆               own its deadline, stop course and ending.
        internal void AcknowledgeActivation()
        { Interlocked.Exchange(ref _activationAcknowledged, Held); }
        internal bool IsActivationAcknowledged()
        { return Interlocked.CompareExchange(ref _activationAcknowledged, Free, Free) == Held; }
        internal bool IsHandoffAcknowledged()
        { return Interlocked.CompareExchange(ref _handoffAcknowledged, Free, Free) == Held; }
        //◆ BoundInference:
        //◆   From:       Absent live origin.
        //◆   Warrants:   This instance has no original cut and supplies no fallback.
        internal MonotonicCut? ReadLiveExecutionCut()
        {
            OriginalActivation original = _original;
            return original != null ? original.LiveCut : (MonotonicCut?)null;
        }
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Retain the caller's supported failure separately and monotonically.
        //◇   Because:    Replacing the accepted summary cannot erase a failure the caller already witnessed.
        private int _reportedSupportedFailure;
        internal void ObserveReportedSupportedFailure()
        { Interlocked.Exchange(ref _reportedSupportedFailure, Held); }

        //◆ Invariant:    A caller's report raises only SupportedFailure. Accepted appends otherwise update their own
        //◆               summary. The report spends no soft allowance and introduces no unresolved command.
        internal CommandOutcomeSummary ReadCommandSummary()
        {
            CommandOutcomeSummary accepted = _commands;
            return !accepted.SupportedFailure
                && Interlocked.CompareExchange(ref _reportedSupportedFailure, Free, Free) == Held
                ? new CommandOutcomeSummary(accepted.SoftFailureCount, true,
                    accepted.UnresolvedWithoutProviderLossCount)
                : accepted;
        }
        //◆ Invariant:    Offer the last accepted command state as PriorCommand only when its AdmissionId matches.
        internal OutcomeCommand ReadLastAcceptedCommand()
        { return _lastAcceptedCommand; }
        //◆ Invariant:    Read the first latched closure under the gate that set it, including an unestablished reading.
        internal ObservationTime ReadAdmissionClosure()
        { lock (_runnerLossGate) return _admissionClosure; }
        //◆ Invariant:    Only observed foreground release enters Released.
        internal void EnterReleased()
        { AdvancePhase(LifecyclePhase.Released); }

        //◆ Invariant:    One reader slot prevents opening over an owed close.
        internal bool TryClaimReader()
        { return Interlocked.CompareExchange(ref _readerSlot, Held, Free) == Free; }
        //◆ Duty:
        //◆   Actor:      Lifecycle standing.
        //◆   Do:         Retain the exact reader on any answer short of observed Retired, including lapse, withdrawal
        //◆               or throw, for close on the next ending pass.
        internal void RetainOutstandingReader(ICommandFactReader reader)
        { _outstandingReader = reader; }
        internal ICommandFactReader ReadOutstandingReader()
        { return _outstandingReader; }
        //◆ Invariant:    Only observed Retired clears the held reader and frees the slot.
        internal void ReleaseRetiredReader()
        {
            _outstandingReader = null;
            Interlocked.Exchange(ref _readerSlot, Free);
        }
        //◆ Invariant:    Release an acquisition claim that yielded no reader without clearing retained custody.
        internal void ReleaseUnusedReaderClaim()
        {
            if (_outstandingReader != null) return;
            Interlocked.Exchange(ref _readerSlot, Free);
        }

        //◆ Invariant:    The boundary cursor advances only over accepted observations and never moves backward.
        private void AdvanceBoundaryCursor(long sequence)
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

        //◆ Invariant:    Count faults atomically across caller, timer and ending paths. An ending pass detects its
        //◆               faults by comparing generations.
        internal int CountFault()
        { return Interlocked.Increment(ref _faultGeneration); }
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use Interlocked for the atomic read.
        //◇   Because:    Volatile is not an admitted target in this kind and a plain read can be stale.
        internal int ReadFaultGeneration()
        { return Interlocked.CompareExchange(ref _faultGeneration, 0, 0); }

        //◆ Invariant:    Publish the stop channel standing atomically for the ending handoff.
        internal void RetainDeliveryStanding(TerminalDeliveryStanding delivery)
        { Interlocked.Exchange(ref _delivery, (int)delivery); }
        internal TerminalDeliveryStanding ReadDeliveryStanding()
        { return (TerminalDeliveryStanding)Interlocked.CompareExchange(ref _delivery, 0, 0); }

        //◆ Invariant:    Install the record's first accepted terminal once. A later read or proposal cannot replace it.
        private void InstallAccepted(PendingCommandCommit pending, TerminalSnapshot acknowledgedTerminal)
        {
            if (pending.Decision != null && pending.Decision.NextCommands != null)
                _commands = pending.Decision.NextCommands;
            if (acknowledgedTerminal != null)
                Interlocked.CompareExchange(ref _acceptedTerminal, acknowledgedTerminal, null);
        }

        //◆ Invariant:    Install only Committed or Existing for the exact occupied payload and decision.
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
