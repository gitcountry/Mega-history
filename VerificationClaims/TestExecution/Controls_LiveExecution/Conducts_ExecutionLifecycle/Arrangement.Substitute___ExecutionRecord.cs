// ◆ A scripted execution record (IExecutionActivation, IExecutionHistoryRecord, IExecutionRead): a small in-memory
//   history that answers the lifecycle's activation, lifecycle facts, closure and read-back contract-validly.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Not the record's rules, only a consistent stand-in for its offered answers: a fact identity
    //   recorded again with the same content is ExistingFact and with other content Refused(Conflict); NormalEnd
    //   elects NormalEndOutcome and Deadline Failed when no terminal exists (basis: that fact); a loss elects
    //   Interrupted only when ElectAttributedLoss and its Command is set; anything after the terminal appends.
    //   Queued failures for one identity answer first, and a hold on one identity parks that record call. It proves
    //   nothing about the real record's election or durability.
    internal sealed class ScriptedRecord : IExecutionActivation, IExecutionHistoryRecord, IExecutionRead
    {
        internal static readonly StorageRoot Root = new StorageRoot("root-1");
        private readonly object _gate = new object();
        private readonly CallJournal _journal;
        private readonly Queue<ActivateStatus> _activations = new Queue<ActivateStatus>();
        private readonly List<ActivateRequest> _activateRequests = new List<ActivateRequest>();
        private readonly List<LifecycleRequest> _lifecycleRequests = new List<LifecycleRequest>();
        private readonly List<LifecycleFact> _facts = new List<LifecycleFact>();
        private readonly Dictionary<string, Queue<LifecycleStatus>> _failures = new Dictionary<string, Queue<LifecycleStatus>>();
        private readonly Dictionary<string, Hold> _holds = new Dictionary<string, Hold>();
        private readonly Dictionary<string, bool> _throws = new Dictionary<string, bool>();
        private readonly Queue<CloseRecordingStatus> _closures = new Queue<CloseRecordingStatus>();
        private readonly List<CloseRecordingRequest> _closeRequests = new List<CloseRecordingRequest>();
        private readonly Queue<ReadExecutionStatus> _reads = new Queue<ReadExecutionStatus>();
        private readonly List<ReadExecutionRequest> _readRequests = new List<ReadExecutionRequest>();
        private ActivationSnapshot _activation;
        private TerminalSnapshot _terminal;
        private CommandRecordingClosure _closure;
        private long _revision;
        private ImmutableArray<CommandFact> _commands;
        private long _commandHighWater;

        internal ScriptedRecord(CallJournal journal)
        {
            _journal = journal;
            NormalEndOutcome = TerminalOutcome.Succeeded;
            ActivateRefusal = RefusalExplanation.None;
            Commands = ImmutableArray<CommandFact>.Empty;
        }

        internal TerminalOutcome NormalEndOutcome { get; set; }
        internal bool ElectAttributedLoss { get; set; }
        internal RefusalExplanation ActivateRefusal { get; set; }
        internal long? ActivationEpoch { get; set; }
        internal ImmutableArray<CommandFact> Commands
        {
            get { return _commands; }
            set
            {
                _commands = value;
                if (!value.IsDefault) foreach (CommandFact fact in value)
                    if (fact != null && fact.Admission != null && fact.Admission.Reference != null)
                        _commandHighWater = Math.Max(_commandHighWater, fact.Admission.Reference.Sequence);
            }
        }
        internal Hold ActivateHold { get; set; }
        internal Action<LifecycleRequest> BeforeLifecycle { get; set; }
        internal Func<ReadExecutionRequest, ReadExecutionResult> OnRead { get; set; }
        internal readonly List<ExecutionReadCursor> ReleasedReads = new List<ExecutionReadCursor>();

        internal ActivateRequest[] ActivateRequests { get { lock (_gate) return _activateRequests.ToArray(); } }
        internal LifecycleRequest[] LifecycleRequests { get { lock (_gate) return _lifecycleRequests.ToArray(); } }
        internal LifecycleFact[] Facts { get { lock (_gate) return _facts.ToArray(); } }
        internal CloseRecordingRequest[] CloseRequests { get { lock (_gate) return _closeRequests.ToArray(); } }
        internal ReadExecutionRequest[] ReadRequests { get { lock (_gate) return _readRequests.ToArray(); } }
        internal TerminalSnapshot Terminal { get { lock (_gate) return _terminal; } }

        internal LifecycleFact Fact(string identity)
        {
            foreach (LifecycleFact fact in Facts)
            {
                if (fact.Identity == identity) return fact;
            }
            return null;
        }

        internal int FactIndex(string identity)
        {
            LifecycleFact[] facts = Facts;
            for (int i = 0; i < facts.Length; i++)
            {
                if (facts[i].Identity == identity) return i;
            }
            return -1;
        }

        internal void QueueActivate(params ActivateStatus[] answers)
        {
            lock (_gate) foreach (ActivateStatus answer in answers) _activations.Enqueue(answer);
        }

        internal void Fail(string identity, params LifecycleStatus[] answers)
        {
            lock (_gate)
            {
                Queue<LifecycleStatus> queue;
                if (!_failures.TryGetValue(identity, out queue))
                {
                    queue = new Queue<LifecycleStatus>();
                    _failures.Add(identity, queue);
                }
                foreach (LifecycleStatus answer in answers) queue.Enqueue(answer);
            }
        }

        // [Constraint] the next RecordLifecycle of `identity` throws instead of answering (nothing is stored).
        internal void ThrowOnce(string identity)
        {
            lock (_gate) _throws[identity] = true;
        }

        internal Hold HoldFact(string identity, Hold hold)
        {
            lock (_gate) _holds[identity] = hold;
            return hold;
        }

        internal void QueueClose(params CloseRecordingStatus[] answers)
        {
            lock (_gate) foreach (CloseRecordingStatus answer in answers) _closures.Enqueue(answer);
        }

        internal void QueueRead(params ReadExecutionStatus[] answers)
        {
            lock (_gate) foreach (ReadExecutionStatus answer in answers) _reads.Enqueue(answer);
        }

        // [Constraint] a terminal the record already elected from a command (as a line's result would have).
        internal void ElectFromCommand(string admissionId, TerminalOutcome outcome, ObservationTime observed)
        {
            lock (_gate)
            {
                _revision++;
                _terminal = new TerminalSnapshot("terminal-1", outcome, 1, _revision, observed, new TerminalBasis(BasisKind.Command, admissionId));
            }
        }

        public ExecutionBinding BindInvocation(string invocationId)
        {
            _journal.Add("BindInvocation");
            return new ExecutionBinding(Root, "exec-" + invocationId, "act-" + invocationId);
        }

        public ActivateResult Activate(ActivateRequest request, CancellationToken cancellation)
        {
            _journal.Add("Activate");
            lock (_gate) _activateRequests.Add(request);
            Hold hold = ActivateHold;
            if (hold != null) hold.Pass();
            lock (_gate)
            {
                ActivateStatus status = _activations.Count > 0 ? _activations.Dequeue() : ActivateStatus.Accepted;
                if (status != ActivateStatus.Accepted && status != ActivateStatus.Existing) return new ActivateResult(status, null, status == ActivateStatus.Refused ? ActivateRefusal : RefusalExplanation.None);
                _revision++;
                long epoch = ActivationEpoch ?? request.Grant.Epoch;
                _activation = new ActivationSnapshot(request.Grant.Binding, request.InvocationId, request.ExternalReferences, request.Settings, request.Policy, request.Deadline, request.Observed, _revision, "meaning-1", epoch);
                return new ActivateResult(status, _activation, RefusalExplanation.None);
            }
        }

        // [Constraint] an activation frozen by an earlier S3 whose reply was lost, as a read-back would find it.
        internal void FreezeActivation(ActivateRequest request, long epoch)
        {
            lock (_gate)
            {
                _revision++;
                _activation = new ActivationSnapshot(request.Grant.Binding, request.InvocationId, request.ExternalReferences, request.Settings, request.Policy, request.Deadline, request.Observed, _revision, "meaning-1", epoch);
            }
        }

        public LifecycleAnswer RecordLifecycle(LifecycleRequest request, CancellationToken cancellation)
        {
            LifecycleFact fact = request.Fact;
            _journal.Add("RecordLifecycle:" + fact.Identity);
            Action<LifecycleRequest> before = BeforeLifecycle;
            if (before != null) before(request);
            Hold hold;
            lock (_gate)
            {
                _lifecycleRequests.Add(request);
                if (!_holds.TryGetValue(fact.Identity, out hold)) hold = null;
            }
            if (hold != null) hold.Pass();
            lock (_gate)
            {
                bool throwing;
                if (_throws.TryGetValue(fact.Identity, out throwing) && throwing)
                {
                    _throws[fact.Identity] = false;
                    throw new InvalidOperationException("scripted record failure for " + fact.Identity);
                }
                Queue<LifecycleStatus> failures;
                if (_failures.TryGetValue(fact.Identity, out failures) && failures.Count > 0) return new LifecycleAnswer(failures.Dequeue(), null, null, 0, RefusalExplanation.None);
                foreach (LifecycleFact recorded in _facts)
                {
                    if (recorded.Identity != fact.Identity) continue;
                    if (!SameContent(recorded, fact)) return new LifecycleAnswer(LifecycleStatus.Refused, null, _terminal, _revision, RefusalExplanation.Conflict);
                    return new LifecycleAnswer(LifecycleStatus.ExistingFact, recorded, _terminal, recorded.Revision, RefusalExplanation.None);
                }
                _revision++;
                var stored = new LifecycleFact(fact.Identity, fact.Kind, fact.Boundary, fact.Observation, fact.Effect, fact.Delivery, fact.ParticipantId, fact.Participant, fact.Command, fact.Observed, fact.Source, fact.OwnClosureBegan, fact.ClosureScope, fact.ClosureTarget, fact.Session, fact.AuthorityEnd, _revision);
                _facts.Add(stored);
                if (_terminal != null) return new LifecycleAnswer(LifecycleStatus.AppendedAfterTerminal, stored, _terminal, _revision, RefusalExplanation.None);
                TerminalOutcome? outcome = null;
                if (fact.Kind == LifecycleFactKind.NormalEnd) outcome = NormalEndOutcome;
                if (fact.Kind == LifecycleFactKind.Deadline) outcome = TerminalOutcome.Failed;
                if (fact.Kind == LifecycleFactKind.BoundaryObservation && ElectAttributedLoss && fact.Command != null) outcome = TerminalOutcome.Interrupted;
                if (outcome.HasValue) _terminal = new TerminalSnapshot("terminal-1", outcome.Value, 1, _revision, fact.Observed, new TerminalBasis(BasisKind.Lifecycle, fact.Identity));
                return new LifecycleAnswer(LifecycleStatus.Accepted, stored, _terminal, _revision, RefusalExplanation.None);
            }
        }

        public CloseRecordingAnswer CloseCommandRecording(CloseRecordingRequest request, CancellationToken cancellation)
        {
            _journal.Add("CloseCommandRecording");
            lock (_gate)
            {
                _closeRequests.Add(request);
                CloseRecordingStatus status = _closures.Count > 0 ? _closures.Dequeue() : CloseRecordingStatus.Closed;
                if (status == CloseRecordingStatus.Closed && _closure == null)
                {
                    _revision++;
                    _closure = new CommandRecordingClosure(_revision, request.Observed);
                }
                return new CloseRecordingAnswer(status, status == CloseRecordingStatus.Closed ? _closure : null);
            }
        }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            _journal.Add("ReadExecution");
            lock (_gate)
            {
                _readRequests.Add(request);
                if (OnRead != null) return OnRead(request);
                if (_reads.Count > 0)
                {
                    ReadExecutionStatus status = _reads.Dequeue();
                    if (status != ReadExecutionStatus.Ready) return new ReadExecutionResult(status,
                        status == ReadExecutionStatus.Unavailable ? ReadUnavailableReason.Storage : ReadUnavailableReason.None, RefusalExplanation.None);
                }
                return ReadModel(request);
            }
        }

        // [Constraint] this small scripted source exposes only the actual closed selections used by the lifecycle.
        //   Cases override individual replies for scan/page/failure boundaries; not the real ExecutionRecord engine.
        internal ReadExecutionResult ReadModel(ReadExecutionRequest request)
        {
            lock (_gate)
            {
                if (_activation == null) return new ReadExecutionResult(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None, RefusalExplanation.None);
                var pin = new ExecutionHistoryPin(request.Binding, _revision, 256, new string('a', 64));
                if (request.Selection.Kind == ExecutionReadKind.Summary)
                {
                    LifecycleFact latest = null;
                    bool delivered = false;
                    foreach (LifecycleFact fact in _facts)
                    {
                        if (fact.Kind == LifecycleFactKind.Cleanup && (latest == null || fact.Revision > latest.Revision)) latest = fact;
                        if (fact.Kind == LifecycleFactKind.TerminalDelivery && (fact.Delivery == TerminalDeliveryStanding.Delivered || fact.Delivery == TerminalDeliveryStanding.Undeliverable)) delivered = true;
                    }
                    bool keys = !Commands.IsDefault;
                    if (keys) foreach (CommandFact command in Commands)
                        if (command == null || command.Admission == null || command.Admission.Reference == null) keys = false;
                    return new ReadExecutionResult(new ExecutionReadPage(pin, request.Selection,
                        new ExecutionSummary(_activation, _terminal, _closure, keys ? (long?)Commands.Length : null,
                            _commandHighWater, _facts.Count, latest == null ? (ObservedEffect?)null : latest.Effect, delivered)));
                }
                if (request.Selection.Kind == ExecutionReadKind.CommandsPage)
                {
                    if (Commands.IsDefault) return new ReadExecutionResult(new ExecutionSelectionConclusion(pin, request.Selection, ReadSelectionIssue.KeyUnavailable));
                    foreach (CommandFact command in Commands)
                        if (command == null || command.Admission == null || command.Admission.Reference == null)
                            return new ReadExecutionResult(new ExecutionSelectionConclusion(pin, request.Selection, ReadSelectionIssue.KeyUnavailable));
                    return new ReadExecutionResult(new ExecutionReadPage(pin, request.Selection, new CommandReadPage(Commands, ExecutionPageEnd.Complete, null)));
                }
                if (request.Selection.Kind == ExecutionReadKind.LifecyclePage)
                {
                    if (request.Selection.LifecycleFilter != null) throw new InvalidOperationException("fixture has no filtered lifecycle scenario");
                    return new ReadExecutionResult(new ExecutionReadPage(pin, request.Selection,
                        new LifecycleReadPage(ImmutableArray.CreateRange(_facts), ExecutionPageEnd.Complete, null)));
                }
                throw new InvalidOperationException("unsupported lifecycle history selection");
            }
        }

        public void ReleaseRead(ExecutionReadCursor cursor) { lock (_gate) ReleasedReads.Add(cursor); }

        public AdmitResult AdmitCommand(AdmitRequest request, CancellationToken cancellation) { throw new NotSupportedException("the line owner admits commands, never the lifecycle"); }
        public ResultAnswer RecordCommandResult(ResultRequest request, CancellationToken cancellation) { throw new NotSupportedException("the line owner records results, never the lifecycle"); }
        public UncertaintyAnswer RecordCommandUncertainty(UncertaintyRequest request, CancellationToken cancellation) { throw new NotSupportedException("the line owner records uncertainty, never the lifecycle"); }

        private static bool SameContent(LifecycleFact a, LifecycleFact b)
        {
            if (a.Kind != b.Kind || a.Boundary != b.Boundary || a.Observation != b.Observation || a.Effect != b.Effect || a.Delivery != b.Delivery || a.ClosureScope != b.ClosureScope) return false;
            if (a.ParticipantId != b.ParticipantId || (a.Participant == null) != (b.Participant == null)) return false;
            if (a.Participant != null && (a.Participant.Pid != b.Participant.Pid ||
                a.Participant.StartTime.UtcTicks != b.Participant.StartTime.UtcTicks || a.Participant.Role != b.Participant.Role)) return false;
            if (!SameTime(a.Observed, b.Observed) || !SameTime(a.Source, b.Source) || !SameTime(a.OwnClosureBegan, b.OwnClosureBegan)) return false;
            if ((a.Command == null) != (b.Command == null)) return false;
            if (a.Command != null && (a.Command.AdmissionId != b.Command.AdmissionId || a.Command.Sequence != b.Command.Sequence || a.Command.ExecutionId != b.Command.ExecutionId)) return false;
            if ((a.Session == null) != (b.Session == null)) return false;
            return a.Session == null || a.Session.SessionId == b.Session.SessionId && a.Session.Occurrence == b.Session.Occurrence;
        }

        private static bool SameTime(ObservationTime a, ObservationTime b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.ClockDomain == b.ClockDomain && a.ReceiptTick == b.ReceiptTick && a.SourceKnown == b.SourceKnown && a.SourceTick == b.SourceTick && a.UtcDisposition == b.UtcDisposition && a.Precision == b.Precision;
        }
    }
}
