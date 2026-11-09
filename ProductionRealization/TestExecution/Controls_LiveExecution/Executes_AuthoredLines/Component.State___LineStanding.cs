//◆ Scope: Retains one active authored line, its frozen settings and unsettled original observations.
//◆ Best-known arts: explicit state transitions; immutable retry values; bounded custody.
//◇ Minimal sufficiency: one current line replaces a work registry and unbounded deferred result queue.
using System;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;


namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal enum LineReplayStanding { Absent, Exact, Conflict }

    internal sealed class LineStanding
    {
        //◆ Invariant:    Keep the exact admitted result or uncertainty and observed cause. Resubmit unchanged and clear
        //◆               each only on acceptance.
        private sealed class Owed
        {
            internal CommandReference Command;
            internal bool CommandFactOwed;
            internal string AttemptId;
            //◆ Invariant:    A missing provider reply keeps attempt provenance unresolved until a bounded probe
            //◆               establishes the stored issuance or its absence.
            internal bool AttemptUnresolved;
            internal ObjectiveResult Result;
            internal UncertaintyKind Uncertainty;
            internal CommandObservations Observations;
            internal LifecycleFact Participant;
        }

        //◆ Invariant:    Retain the ambient timeout and winning source from composition until an authored set or reset
        //◆               wins.
        private TimeSpan _timeout;
        private string _timeoutSource;
        //◆ Invariant:    The ambient verification point is independent of the timeout budget and source. An accepted
        //◆               timeout set or reset clears it.
        private bool _point;

        private string _sessionId;
        private int _sessionOccurrence;
        private long _nextSequence = 1;

        private string _activeRequestId;

        //◆ Invariant:    Freeze binding, complete prepared meaning, admission, arrival, cut and ambient snapshot before
        //◆               first submission. Re-ask uses those same values.
        private ExecutionBinding _pendingBinding;
        private string _pendingRequestId;
        private CommandPreparation _pendingPreparation;
        private CommandAdmission _pendingAdmission;
        private MonotonicCut _pendingCut;
        private ClockReading _pendingArrival;
        private string _pendingSessionId;
        private TimeSpan _pendingTimeout;
        private string _pendingTimeoutSource;
        private bool _pendingPoint;
        private bool _pendingAdmitted;
        //◆ Invariant:    An existing-result standing is retained on the frozen request. A later equal request can
        //◆               re-read that exact stored command.
        private bool _pendingStoredConclusion;

        private Owed _owed;
        private ILineFactRecording _facts;
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep native reader custody outside the per-line fact slot.
        //◇   Because:    A later authored line cannot displace an earlier unretired reader.
        private ICommandFactReader _owedReader;

        private ExecutionBinding _lastBinding;
        private string _lastRequestId;
        private ProtectedCommandMeaning _lastMeaning;
        private string _lastSessionId;
        private TimeSpan _lastTimeout;
        private string _lastTimeoutSource;
        private bool _lastPoint;
        private LineAnswer _lastAnswer;

        //◆ Invariant:    Publish loss sequence and exact command as one immutable pair.
        private sealed class Attribution
        {
            internal Attribution(long loss, CommandReference command) { Loss = loss; Command = command; }
            internal long Loss { get; }
            internal CommandReference Command { get; }
        }

        private Attribution _attributed;

        internal LineStanding(TimeSpan initialTimeout, string initialTimeoutSource)
        {
            _timeout = initialTimeout;
            _timeoutSource = initialTimeoutSource;
        }

        internal TimeSpan CurrentTimeout { get { return _timeout; } }
        internal string CurrentTimeoutSource { get { return _timeoutSource; } }
        internal bool CurrentPoint { get { return _point; } }
        internal string CurrentSessionId { get { return _sessionId; } }

        //◆ BoundInference:
        //◆   From:       The active-session slot.
        //◆   Warrants:   The exact observed pair, or absence when none is established.
        internal ObservedSession CurrentSession
        {
            get { return _sessionId == null ? null : new ObservedSession(_sessionId, _sessionOccurrence); }
        }

        //◆ Invariant:    The original sink receives the request's own owed facts. A later caller cannot replace it
        //◆               during settlement.
        internal ILineFactRecording Recording { get { return _facts; } }

        internal void RetainRecording(ILineFactRecording facts)
        {
            if (_facts != null && (_owed != null || _pendingRequestId != null)) return;
            _facts = facts;
        }

        //◆ Precondition: The caller serializes requests for this execution.
        //◆ Invariant:    Begin a distinct line only after its predecessor's facts settle. Re-drive rather than replace
        //◆               a frozen request. Reader close alone does not deny a line.
        internal bool TryBegin(string requestId)
        {
            if (_owed != null || _pendingRequestId != null) return false;
            _activeRequestId = requestId;
            return true;
        }

        internal void RetainUnsettled(CommandReference command)
        {
            _owed = new Owed();
            _owed.Command = command;
        }

        //◆ Invariant:    Close fact custody only when none remains. Keep the frozen answer until another line begins.
        internal void EndAfterSettlement()
        {
            _owed = null;
        }

        //◆ Precondition: Only the begun request may be frozen. Its ambient snapshot comes from preparation before the
        //◆               line changes it.
        internal void FreezePendingRequest(ExecutionBinding binding, string requestId,
            CommandPreparation prepared, CommandAdmission admission, MonotonicCut cut, ClockReading arrival)
        {
            if (!string.Equals(_activeRequestId, requestId)) return;
            _pendingBinding = binding;
            _pendingRequestId = requestId;
            _pendingPreparation = prepared;
            _pendingAdmission = admission;
            _pendingCut = cut;
            _pendingArrival = arrival;
            _pendingSessionId = _sessionId;
            _pendingTimeout = _timeout;
            _pendingTimeoutSource = _timeoutSource;
            _pendingPoint = _point;
            _pendingAdmitted = false;
        }

        internal bool PendingAdmitted { get { return _pendingAdmitted; } }
        internal ExecutionBinding PendingBinding { get { return _pendingBinding; } }
        internal CommandAdmission PendingAdmission { get { return _pendingAdmission; } }
        internal CommandPreparation PendingPreparation { get { return _pendingPreparation; } }
        internal MonotonicCut PendingCut { get { return _pendingCut; } }
        internal ClockReading PendingArrival { get { return _pendingArrival; } }

        //◆ Invariant:    Only acknowledged admission permits the provider step.
        internal void MarkPendingAdmitted() { _pendingAdmitted = true; }

        internal bool PendingPresentsStoredConclusion { get { return _pendingStoredConclusion; } }

        //◆ Invariant:    Mark an existing result from the record's own answer. Clear it only when the stored conclusion
        //◆               becomes the stable answer.
        internal void MarkPendingPresentsStoredConclusion() { _pendingStoredConclusion = true; }

        //◆ Invariant:    Store the exact binding and complete authored value with the answer. An equal re-ask cannot
        //◆               propose or dispatch again.
        internal void RememberPendingAnswer(LineAnswer answer)
        {
            if (_pendingRequestId == null) return;
            _lastBinding = _pendingBinding;
            _lastRequestId = _pendingRequestId;
            _lastSessionId = _pendingSessionId;
            _lastTimeout = _pendingTimeout;
            _lastTimeoutSource = _pendingTimeoutSource;
            _lastPoint = _pendingPoint;
            _lastMeaning = _pendingAdmission.Meaning;
            _lastAnswer = answer;
            _pendingBinding = null;
            _pendingRequestId = null;
            _pendingPreparation = null;
            _pendingAdmission = null;
            _pendingArrival = null;
            _pendingAdmitted = false;
            _pendingStoredConclusion = false;
        }

        internal LineAnswer LastAnswer { get { return _lastAnswer; } }

        //◆ Invariant:    Re-drive pending work only on equal binding, request ID and full authored value. The same ID
        //◆               with changed input conflicts. A different ID cannot displace it.
        internal LineReplayStanding ReadPendingRequest(ExecutionBinding binding, string requestId, AuthoredLine line)
        {
            if (_pendingRequestId == null || line == null || requestId == null) return LineReplayStanding.Absent;
            if (!string.Equals(_pendingRequestId, requestId)) return LineReplayStanding.Absent;
            if (!SameBinding(_pendingBinding, binding)) return LineReplayStanding.Conflict;
            ProtectedCommandMeaning proposed = AuthoredCommandRules.Prepare(line, _pendingSessionId,
                _pendingTimeout, _pendingTimeoutSource, _pendingPoint).Meaning;
            return AuthoredCommandRules.SameRequest(_pendingAdmission.Meaning, proposed)
                ? LineReplayStanding.Exact : LineReplayStanding.Conflict;
        }

        //◆ Invariant:    A conflicting reuse cannot propose or dispatch. Current terminal control remains independent.
        internal LineReplayStanding ReadLastAnswer(ExecutionBinding binding, string requestId, AuthoredLine line,
            out LineAnswer answer)
        {
            answer = null;
            if (_lastMeaning == null || line == null || requestId == null) return LineReplayStanding.Absent;
            if (!string.Equals(_lastRequestId, requestId)) return LineReplayStanding.Absent;
            if (!SameBinding(_lastBinding, binding)) return LineReplayStanding.Conflict;
            ProtectedCommandMeaning proposed = AuthoredCommandRules.Prepare(line, _lastSessionId, _lastTimeout,
                _lastTimeoutSource, _lastPoint).Meaning;
            if (!AuthoredCommandRules.SameRequest(_lastMeaning, proposed)) return LineReplayStanding.Conflict;
            answer = _lastAnswer;
            return LineReplayStanding.Exact;
        }

        internal bool HasOwedFacts
        {
            get { return _owed != null && (_owed.CommandFactOwed || _owed.Participant != null); }
        }

        internal bool CommandFactOwed { get { return _owed != null && _owed.CommandFactOwed; } }
        internal CommandReference OwedCommand { get { return _owed == null ? null : _owed.Command; } }
        internal string OwedAttemptId { get { return _owed == null ? null : _owed.AttemptId; } }
        internal ObjectiveResult OwedResult { get { return _owed == null ? null : _owed.Result; } }
        internal CommandObservations OwedObservations { get { return _owed == null ? null : _owed.Observations; } }
        internal LifecycleFact OwedParticipant { get { return _owed == null ? null : _owed.Participant; } }

        internal UncertaintyKind OwedUncertainty
        {
            get { return _owed == null ? UncertaintyKind.None : _owed.Uncertainty; }
        }

        //◆ Invariant:    Keep the provider's raw conclusion and observed times. Resubmission cannot resample time or
        //◆               repeat the call.
        internal void RetainOwedResult(string attemptId, ObjectiveResult result)
        {
            if (_owed == null) return;
            _owed.CommandFactOwed = true;
            _owed.AttemptId = attemptId;
            _owed.AttemptUnresolved = false;
            _owed.Result = result;
            _owed.Uncertainty = UncertaintyKind.None;
            _owed.Observations = result == null ? null : result.Observations;
        }

        internal void RetainOwedUncertainty(string attemptId, UncertaintyKind uncertainty,
            CommandObservations observations, bool attemptUnresolved)
        {
            if (_owed == null) return;
            _owed.CommandFactOwed = true;
            _owed.AttemptId = attemptId;
            _owed.AttemptUnresolved = attemptUnresolved;
            _owed.Result = null;
            _owed.Uncertainty = uncertainty;
            _owed.Observations = observations;
        }

        internal bool OwedAttemptUnresolved { get { return _owed != null && _owed.AttemptUnresolved; } }

        //◆ Invariant:    Resolve owed attempt provenance only from the exact stored attempt or its established absence.
        internal void ResolveOwedAttempt(string attemptId)
        {
            if (_owed == null) return;
            _owed.AttemptId = attemptId;
            _owed.AttemptUnresolved = false;
        }

        internal void RetainOwedParticipant(LifecycleFact participant)
        {
            if (_owed == null) return;
            _owed.Participant = participant;
        }

        internal void SettleCommandFact()
        {
            if (_owed == null) return;
            _owed.CommandFactOwed = false;
            _owed.AttemptUnresolved = false;
            _owed.Result = null;
            _owed.Uncertainty = UncertaintyKind.None;
            _owed.Observations = null;
        }

        internal void SettleParticipant()
        {
            if (_owed != null) _owed.Participant = null;
        }

        internal ICommandFactReader OwedReader { get { return _owedReader; } }

        //◆ Precondition: Open no reader while this slot holds one. Keep the exact reader whose close was unestablished.
        internal void RetainOwedReader(ICommandFactReader reader)
        {
            _owedReader = reader;
        }

        //◆ Invariant:    Only that reader's own Retired answer clears custody.
        internal void SettleReaderAfterRetirement()
        {
            _owedReader = null;
        }

        //◆ Invariant:    Attribute only the exact sequence the command's own provider answer named. Keep one pair.
        internal void RetainAttribution(CommandReference command, long lossSequence)
        {
            if (command == null || lossSequence <= 0) return;
            _attributed = new Attribution(lossSequence, command);
        }

        //◆ Invariant:    Read the coherent attribution pair once without waiting or side effects, including from a
        //◆               fact-owner call.
        internal CommandReference ReadAttributedCommand(long lossSequence)
        {
            Attribution known = _attributed;
            return known != null && lossSequence > 0 && known.Loss == lossSequence ? known.Command : null;
        }

        //◆ Invariant:    Reserve the same ordinal across exact proposal retries. A proposal proved unaccepted leaves
        //◆               its ordinal free.
        internal long ReserveSequence() { return _nextSequence; }

        //◆ Invariant:    Consume the ordinal once on acknowledged admission.
        internal void AdvanceSequenceOnAcknowledgement()
        {
            if (_pendingAdmission != null && _pendingAdmission.Reference.Sequence == _nextSequence)
                _nextSequence = _nextSequence + 1;
        }

        //◆ Invariant:    Change active session only on confirmed establishment or end of its exact observed pair.
        internal void AcceptSession(string sessionId, int occurrence)
        {
            _sessionId = sessionId;
            _sessionOccurrence = occurrence;
        }

        internal void ClearSession()
        {
            _sessionId = null;
            _sessionOccurrence = 0;
        }

        //◆ Invariant:    An accepted timeout set or reset updates budget and source and clears the verification point.
        internal void AcceptTimeout(TimeSpan timeout, string source)
        {
            _timeout = timeout;
            _timeoutSource = source;
            _point = false;
        }

        //◆ Invariant:    Raising the verification point preserves the budget and source.
        internal void AcceptPoint()
        {
            _point = true;
        }

        private static bool SameBinding(ExecutionBinding accepted, ExecutionBinding proposed)
        {
            if (accepted == null || proposed == null) return accepted == proposed;
            if (accepted.Root == null || proposed.Root == null) return accepted.Root == proposed.Root;
            return string.Equals(accepted.Root.Identity, proposed.Root.Identity)
                && string.Equals(accepted.ExecutionId, proposed.ExecutionId)
                && string.Equals(accepted.ActivationId, proposed.ActivationId);
        }
    }
}
