//◆ Keep one active authored line, timeout snapshot and its original unsettled observations.
//◆ Best-known arts: explicit state transitions; immutable retry values; bounded custody.
//◇ Minimal sufficiency: one current line replaces a work registry and unbounded deferred result queue.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;


namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal enum LineReplayStanding { Absent, Exact, Conflict }

    internal sealed class LineStanding
    {
        //◆ One line's own owed facts: the exact admitted command with its original raw result or uncertainty, and
        //◆ the one observed boundary cause. Each slot is resubmitted unchanged and cleared only once accepted.
        private sealed class Owed
        {
            internal CommandReference Command;
            internal bool CommandFactOwed;
            internal string AttemptId;
            //◆ True while this fact's attempt provenance is still unresolved: its provider never answered and the
            //◆ bounded probe has not yet established whether a stored issuance names an attempt. It is submitted
            //◆ only once resolved, so no unknown grant is ever written as an issuance or as its absence.
            internal bool AttemptUnresolved;
            internal ObjectiveResult Result;
            internal UncertaintyKind Uncertainty;
            internal CommandObservations Observations;
            internal LifecycleFact Participant;
        }

        //◆ The execution's ambient operation setting and its winning source, received from this unit's own
        //◆ composition; the pure rules stay the one home of the initial values until an authored set or reset wins.
        private TimeSpan _timeout;
        private string _timeoutSource;
        //◆ The execution's ambient verification point, beside the ambient operation setting and owned the same
        //◆ way: one authored setting row raises it, and any accepted timeout set or reset clears it. It is not a
        //◆ second budget and never replaces _timeout or its source.
        private bool _point;

        private string _sessionId;
        private int _sessionOccurrence;
        private long _nextSequence = 1;

        private string _activeRequestId;

        //◆ The ONE current request, frozen before its first admission submit: its binding, its complete prepared
        //◆ meaning and admission, its original arrival and line cut, and the ambient snapshot that meaning was
        //◆ prepared from, so a matching re-ask re-drives exactly these values instead of preparing new ones.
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
        //◆ This request's answer is the record's own already stored result for its exact command. It stands on the
        //◆ frozen request, not on one call's local work, so a later equal request re-reads that same stored command
        //◆ instead of answering unestablished forever.
        private bool _pendingStoredConclusion;

        private Owed _owed;
        private ILineFactRecording _facts;
        //◆ The one native reader custody slot, kept outside the per-line Owed record so a newly admitted line can
        //◆ never displace an earlier unretired reader. This owner never calls it.
        private ICommandFactReader _owedReader;

        private ExecutionBinding _lastBinding;
        private string _lastRequestId;
        private ProtectedCommandMeaning _lastMeaning;
        private string _lastSessionId;
        private TimeSpan _lastTimeout;
        private string _lastTimeoutSource;
        private bool _lastPoint;
        private LineAnswer _lastAnswer;

        //◆ One immutable loss-to-command pair, published and read as a single reference so a concurrent reader can
        //◆ never observe one half of it: a known sequence always arrives with the command it was established for.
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

        //◆ The exact observed pair of the one active session, or absent while none is established.
        internal ObservedSession CurrentSession
        {
            get { return _sessionId == null ? null : new ObservedSession(_sessionId, _sessionOccurrence); }
        }

        //◆ Held only so this line's own owed facts reach the same fact owner that received the request; this owner
        //◆ never calls it. It is kept until that request's proposal and facts are settled, so a later caller's
        //◆ sink never takes over an outstanding request's own facts.
        internal ILineFactRecording Recording { get { return _facts; } }

        internal void RetainRecording(ILineFactRecording facts)
        {
            if (_facts != null && (_owed != null || _pendingRequestId != null)) return;
            _facts = facts;
        }

        //◆ A new line begins only while nothing is owed: one original unsettled line, never a work registry. A
        //◆ frozen current request may only be re-driven, never begun again or displaced, so no line begins while
        //◆ it stands. Unretired reader custody is deliberately NOT a gate here: it is this owner's own native
        //◆ close debt, reported separately, and it never denies an otherwise admissible authored line.
        //◆ Precondition: the caller serializes requests, so beginning never races another line's settlement.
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

        //◆ Custody closes only once nothing is owed; the begun request's frozen snapshot stays until the next line
        //◆ begins, so this line's own answer is still remembered for an exact re-ask.
        internal void EndAfterSettlement()
        {
            _owed = null;
        }

        //◆ Freeze the one current request before its first admission submit. Precondition: only the request this
        //◆ owner actually began may be frozen, so no proposal is ever attributed to another line. The ambient
        //◆ snapshot is the one its meaning was just prepared from, before any of its own work changes it.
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

        //◆ Only an actually acknowledged admission admits the provider step; nothing else marks it.
        internal void MarkPendingAdmitted() { _pendingAdmitted = true; }

        internal bool PendingPresentsStoredConclusion { get { return _pendingStoredConclusion; } }

        //◆ Set only from the record's own ExistingResult answer for this exact command, and cleared only when that
        //◆ stored conclusion actually becomes this request's stable answer.
        internal void MarkPendingPresentsStoredConclusion() { _pendingStoredConclusion = true; }

        //◆ Retain the original binding and complete authored value; compare by value, never request ID alone.
        //◆ The acknowledged pending request becomes this owner's one completed answer and its slot closes, so a
        //◆ later exact re-ask presents that stable answer instead of proposing or dispatching anything again.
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

        //◆ A pending request is re-driven only for an equal binding, request id and complete authored value. The
        //◆ same id with a changed binding or changed authored value conflicts before any completion; another id is
        //◆ simply absent here and is refused separately while this request stands.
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

        //◆ A reused ID with changed authored values is Conflict, with no new proposal or effect; terminal control is
        //◆ separate.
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

        //◆ The raw conclusion and observed times are retained exactly as the provider supplied them; a resubmission
        //◆ never reads a later clock or calls a provider again.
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

        //◆ Only an actually established provenance resolves it: the exact stored attempt, or its complete absence.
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

        //◆ The exact reader whose own Close has not answered Retired, or absent when this owner owns none.
        internal ICommandFactReader OwedReader { get { return _owedReader; } }

        //◆ Take custody of the exact reader whose close is unestablished; a requested close or an absent exception
        //◆ never ends it. Precondition: the caller opens no reader while this slot is occupied, so no retained
        //◆ reader is ever replaced or dropped unobserved.
        internal void RetainOwedReader(ICommandFactReader reader)
        {
            _owedReader = reader;
        }

        //◆ Only that reader's own Retired answer releases this custody; nothing else clears the slot.
        internal void SettleReaderAfterRetirement()
        {
            _owedReader = null;
        }

        //◆ Only a loss positively named by this command's own provider answer is attributed; one established pair is
        //◆ retained, so any other sequence stays unknown instead of borrowing the latest line.
        internal void RetainAttribution(CommandReference command, long lossSequence)
        {
            if (command == null || lossSequence <= 0) return;
            _attributed = new Attribution(lossSequence, command);
        }

        //◆ Reads the published pair once, so the answer is always that pair's own command. Side-effect-free and
        //◆ nonblocking: it is safe to ask while this owner is inside a fact-owner call.
        internal CommandReference ReadAttributedCommand(long lossSequence)
        {
            Attribution known = _attributed;
            return known != null && lossSequence > 0 && known.Loss == lossSequence ? known.Command : null;
        }

        //◆ Reserve this request's admission ordinal without consuming it: a retry of the same frozen proposal keeps
        //◆ that reserved ordinal, and a proposal that provably never landed leaves it free for the next request.
        internal long ReserveSequence() { return _nextSequence; }

        //◆ Advance once, and only on an actually acknowledged admission, so no two admitted commands share an
        //◆ ordinal and no uncertain acceptance consumes one.
        internal void AdvanceSequenceOnAcknowledgement()
        {
            if (_pendingAdmission != null && _pendingAdmission.Reference.Sequence == _nextSequence)
                _nextSequence = _nextSequence + 1;
        }

        //◆ Only a confirmed establishment or end changes the one active session, by its exact observed pair.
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

        //◆ An accepted timeout set or reset wins the ambient budget and its source, and clears the verification
        //◆ point with them: one authored setting owns both, so no point survives a line that just restated the
        //◆ execution's own budget.
        internal void AcceptTimeout(TimeSpan timeout, string source)
        {
            _timeout = timeout;
            _timeoutSource = source;
            _point = false;
        }

        //◆ Raise the ambient verification point and leave the budget and its source exactly as they stand.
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
