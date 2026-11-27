//◆ Scope: Scripts exact Commands convergence, first-terminal latching and reader custody.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◆ BoundInference:
    //◆   From:       Recorded write inputs.
    //◆   Warrants:   Exact values submitted to this in-memory owner.
    //◆   LeavesOpen: Native I/O or durability.
    internal sealed class ScriptedRecordCourse : IRecordControl, IRecordCommands, IRecordRead
    {
        private readonly List<RecordedCommand> _rows = new List<RecordedCommand>();
        private readonly Dictionary<string, string> _canonical = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, CommandAdmission> _admissions =
            new Dictionary<string, CommandAdmission>(StringComparer.Ordinal);
        private readonly Queue<FactWriteStatus> _scripted = new Queue<FactWriteStatus>();
        private readonly ExecutionBinding _binding;
        private TerminalSnapshot _latched;
        private long _sequence;
        private long _revision;

        internal ScriptedRecordCourse(ExecutionBinding binding)
        { _binding = binding; }

        internal Action<LifecycleFact> BeforeLifecycleWrite { get; set; }
        internal RecordFault LifecycleRefusalFault { get; set; } = RecordFault.Busy;
        internal Action BeforeRecordingClose { get; set; }
        internal Action BeforeHandleClose { get; set; }
        internal List<string> Calls { get; } = new List<string>();
        internal List<CommandAdmission> Admitted { get; } = new List<CommandAdmission>();
        internal List<ResultSubmission> Results { get; } = new List<ResultSubmission>();
        internal List<UncertaintySubmission> Uncertainties { get; } = new List<UncertaintySubmission>();
        internal List<LifecycleSubmission> Lifecycles { get; } = new List<LifecycleSubmission>();
        internal List<RecordingClosure> Closures { get; } = new List<RecordingClosure>();
        internal List<HandoffFact> Handoffs { get; } = new List<HandoffFact>();
        internal List<ActivationSnapshot> Activations { get; } = new List<ActivationSnapshot>();
        internal int CloseCalls { get; private set; }
        internal int OpenCommandsCalls { get; private set; }
        internal int ReaderCloseCalls { get; set; }
        //◆ BoundInference:
        //◆   From:       Scripted close replies.
        //◆   Warrants:   Separate answers in call order, defaulting to Retired after the script.
        //◆   LeavesOpen: OS handles or native retirement.
        internal Queue<ReaderCloseStatus> ReaderCloses { get; } = new Queue<ReaderCloseStatus>();
        //◆ Invariant:    Vary OpenCommands standing and whether it supplies a reader independently.
        internal RecordReadStatus OpenCommandsStatus { get; set; } = RecordReadStatus.Read;
        internal bool OpenCommandsWithoutReader { get; set; }
        //◆ BoundInference:
        //◆   From:       Recorded readers.
        //◆   Warrants:   Which exact reader was opened or closed, including repeats.
        internal List<object> ReadersIssued { get; } = new List<object>();
        internal bool CommandsClosed { get; set; } = true;
        internal bool EvidenceClosed { get; set; } = true;
        //◆ Invariant:    A Commands-only history read fault answers neither extent, as the real combined read does.
        internal RecordFault CommandsReadFault { get; set; }
        internal bool LoseNextHandoffAcknowledgment { get; set; }
        internal RecordOpenAnswer OpenAnswer { get; set; }
        internal TerminalSnapshot Latched { get { return _latched; } }

        //◆ Invariant:    Consume one scripted answer per write before the canonical fallback.
        internal void Script(params FactWriteStatus[] statuses)
        {
            for (int index = 0; index < statuses.Length; index++) _scripted.Enqueue(statuses[index]);
        }

        internal int ScriptRemaining { get { return _scripted.Count; } }

        public RecordOpenAnswer Open(ExecutionBinding binding, RecordOpenPurpose purpose, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Calls.Add("open");
            return OpenAnswer ?? new RecordOpenAnswer(RecordOpenStatus.Opened, RecordFault.None, null,
                CommandsPrefix(), EvidencePrefix());
        }

        public RecordCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
        {
            Calls.Add("close");
            CloseCalls++;
            BeforeHandleClose?.Invoke();
            return new RecordCloseAnswer(CommandsClosed, EvidenceClosed,
                CommandsClosed && EvidenceClosed ? RecordFault.None : RecordFault.Busy);
        }

        public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("The lifecycle never asks for an effect issuance."); }

        internal Action DuringActivationAppend { get; set; }

        public FactWriteAnswer Activate(ActivationSnapshot activation, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Calls.Add("activate");
            Activations.Add(activation);
            DuringActivationAppend?.Invoke();
            FactWriteStatus status = Decide("activation", activation != null ? activation.MeaningDigest : null);
            if (Accepted(status))
                Append(CommandFactKind.Activation, activation, null, null, null, null, null);
            return new FactWriteAnswer(status, FaultOf(status), CommandsPrefix());
        }

        public CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation)
        {
            Calls.Add("admit");
            Admitted.Add(command);
            string key = KeyOf("admit", command.Reference);
            FactWriteStatus status = Decide(key, CanonicalAdmission(command));
            if (!Accepted(status))
                return new CommandWriteAnswer(new FactWriteAnswer(status, FaultOf(status), CommandsPrefix()),
                    null, _latched);
            _admissions[IdentityOf(command.Reference)] = command;
            CommandFact fact = new CommandFact(command, CommandStage.Admitted, null, null, UncertaintyKind.None,
                null, ContinuationKind.Continue, 0, NextRevision());
            Append(CommandFactKind.Admission, null, fact, null, null, null, null);
            return new CommandWriteAnswer(new FactWriteAnswer(status, RecordFault.None, CommandsPrefix()), fact,
                _latched);
        }

        public CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            ContinuationKind continuation, int softFailureCount, TerminalProposal terminal, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Calls.Add("result");
            Results.Add(new ResultSubmission(command, attemptId, result, continuation, softFailureCount, terminal,
                cut));
            CommandAdmission admission = AdmissionOf(command);
            if (admission == null)
                return new CommandWriteAnswer(new FactWriteAnswer(FactWriteStatus.Refused,
                    RecordFault.PrerequisiteMissing, CommandsPrefix()), null, _latched);
            string key = KeyOf("result", command);
            FactWriteStatus status = Decide(key, CanonicalResult(attemptId, result, continuation, softFailureCount,
                terminal));
            if (!Accepted(status))
                return new CommandWriteAnswer(new FactWriteAnswer(status, FaultOf(status), CommandsPrefix()),
                    null, _latched);
            //◆ Invariant:    The reply reports the first accepted terminal rather than the current proposal.
            TerminalSnapshot proposed = ProposedRow(terminal, new TerminalBasis(BasisKind.Command,
                command.AdmissionId));
            CommandFact fact = new CommandFact(admission, CommandStage.Completed,
                string.IsNullOrEmpty(attemptId) ? null : new EffectIssuance(attemptId, EffectReason.First, null, 1),
                result, UncertaintyKind.None, result != null ? result.Observations : null, continuation,
                softFailureCount, NextRevision());
            Append(CommandFactKind.Result, null, fact, null, proposed, null, null);
            return new CommandWriteAnswer(new FactWriteAnswer(status, RecordFault.None, CommandsPrefix()), fact,
                _latched);
        }

        public CommandWriteAnswer RecordUncertainty(CommandReference command, string attemptId,
            UncertaintyKind uncertainty, CommandObservations observations, ContinuationKind continuation,
            int softFailureCount, TerminalProposal terminal, MonotonicCut cut, CancellationToken cancellation)
        {
            Calls.Add("uncertainty");
            Uncertainties.Add(new UncertaintySubmission(command, attemptId, uncertainty, observations, continuation,
                softFailureCount, terminal, cut));
            CommandAdmission admission = AdmissionOf(command);
            if (admission == null)
                return new CommandWriteAnswer(new FactWriteAnswer(FactWriteStatus.Refused,
                    RecordFault.PrerequisiteMissing, CommandsPrefix()), null, _latched);
            string key = KeyOf("uncertainty", command);
            FactWriteStatus status = Decide(key, CanonicalUncertainty(attemptId, uncertainty, observations,
                continuation, softFailureCount, terminal));
            if (!Accepted(status))
                return new CommandWriteAnswer(new FactWriteAnswer(status, FaultOf(status), CommandsPrefix()),
                    null, _latched);
            TerminalSnapshot proposed = ProposedRow(terminal, new TerminalBasis(BasisKind.Command,
                command.AdmissionId));
            CommandFact fact = new CommandFact(admission, CommandStage.Uncertain,
                string.IsNullOrEmpty(attemptId) ? null : new EffectIssuance(attemptId, EffectReason.First, null, 1),
                null, uncertainty, observations, continuation, softFailureCount, NextRevision());
            Append(CommandFactKind.Uncertainty, null, fact, null, proposed, null, null);
            return new CommandWriteAnswer(new FactWriteAnswer(status, RecordFault.None, CommandsPrefix()), fact,
                _latched);
        }

        public FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal, MonotonicCut cut,
            CancellationToken cancellation)
        {
            BeforeLifecycleWrite?.Invoke(fact);
            Calls.Add("lifecycle");
            Lifecycles.Add(new LifecycleSubmission(fact, terminal, cut));
            string key = KeyOf("lifecycle", fact.Identity);
            FactWriteStatus status = Decide(key, CanonicalLifecycle(fact, terminal));
            if (!Accepted(status)) return new FactWriteAnswer(status,
                status == FactWriteStatus.Refused ? LifecycleRefusalFault : FaultOf(status), CommandsPrefix());
            Append(CommandFactKind.Lifecycle, null, null, fact,
                ProposedRow(terminal, new TerminalBasis(BasisKind.Lifecycle, fact.Identity)), null, null);
            return new FactWriteAnswer(status, RecordFault.None, CommandsPrefix(), _latched);
        }

        public FactWriteAnswer CloseRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        {
            BeforeRecordingClose?.Invoke();
            Calls.Add("close-recording");
            Closures.Add(closure);
            FactWriteStatus status = Decide(KeyOf("close-recording", closure.Identity), closure.Identity);
            if (Accepted(status))
                Append(CommandFactKind.RecordingClosed, null, null, null, null, closure, null);
            return new FactWriteAnswer(status, FaultOf(status), CommandsPrefix());
        }

        public FactWriteAnswer BindHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation)
        {
            Calls.Add("handoff");
            Handoffs.Add(handoff);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Treat a changed supplied Evidence fault as a changed request.
            //◇   Because:    Lifecycle resubmits its owed handoff unchanged, so this never meets the real Record's one
            //◇               lenient case, a selection retried over a stored disclosure.
            FactWriteStatus status = Decide(KeyOf("handoff", handoff.Identity),
                handoff.Identity + ":" + handoff.EvidenceFault);
            if (status == FactWriteStatus.Committed)
            {
                Append(CommandFactKind.Handoff, null, null, null, null, null, handoff);
                if (LoseNextHandoffAcknowledgment)
                {
                    LoseNextHandoffAcknowledgment = false;
                    return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.IoFailure, null);
                }
            }
            return new FactWriteAnswer(status, FaultOf(status), CommandsPrefix());
        }

        public string ExecutionFolderKey(string executionId)
        { throw new NotSupportedException("The live lifecycle never names an execution folder by key."); }

        public ActivationRead DiscoverFirstActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotSupportedException("this arrangement does not dispatch recovery"); }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("The live lifecycle never discovers an activation by execution id."); }

        public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Calls.Add("read-activation");
            return new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                Activations.Count > 0 ? Activations[0] : null, CommandsPrefix());
        }

        public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Calls.Add("read-sources");
            return CommandsReadFault == RecordFault.None
                ? new SourceRead(RecordReadStatus.Read, RecordFault.None, CommandsPrefix(), EvidencePrefix(), null, null)
                : new SourceRead(RecordReadStatus.Unavailable, CommandsReadFault, null, null, null, null);
        }

        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("Release observation is the settlement owner's read, not this unit's."); }

        public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix,
            out ICommandFactReader reader, MonotonicCut cut, CancellationToken cancellation)
        {
            Calls.Add("open-commands");
            OpenCommandsCalls++;
            //◆ Invariant:    Arrange Read without a reader or a non-Read reply with owed custody. The signature permits
            //◆               both.
            if (OpenCommandsWithoutReader)
            {
                reader = null;
                return OpenCommandsStatus;
            }
            PageReader opened = new PageReader(this, _rows.ToArray(), CommandsPrefix());
            ReadersIssued.Add(opened);
            reader = opened;
            return OpenCommandsStatus;
        }

        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix,
            out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close, MonotonicCut cut, CancellationToken cancellation)
        {
            fault = RecordFault.None;
            close = null; throw new NotSupportedException("No Evidence read is reached by this increment."); }

        internal RecordPrefix CommandsPrefix()
        {
            return new RecordPrefix(_binding, RecordStream.Commands, "commands", _sequence * 64L, _sequence,
                "digest-commands");
        }

        internal RecordPrefix EvidencePrefix()
        { return new RecordPrefix(_binding, RecordStream.Evidence, "evidence", 0, 0, "digest-evidence"); }

        private static bool Accepted(FactWriteStatus status)
        { return status == FactWriteStatus.Committed || status == FactWriteStatus.Existing; }

        private static RecordFault FaultOf(FactWriteStatus status)
        {
            if (status == FactWriteStatus.Committed || status == FactWriteStatus.Existing) return RecordFault.None;
            if (status == FactWriteStatus.Conflict) return RecordFault.Invalid;
            if (status == FactWriteStatus.Unavailable) return RecordFault.IoFailure;
            return RecordFault.Busy;
        }

        //◆ Invariant:    Scripted non-acceptance stores no row, leaving exact convergence possible later.
        private FactWriteStatus Decide(string key, string payload)
        {
            if (_scripted.Count > 0)
            {
                FactWriteStatus scripted = _scripted.Dequeue();
                if (!Accepted(scripted)) return scripted;
                return Register(key, payload) ? scripted : FactWriteStatus.Conflict;
            }
            string existing;
            if (_canonical.TryGetValue(key, out existing))
                return string.Equals(existing, payload, StringComparison.Ordinal)
                    ? FactWriteStatus.Existing : FactWriteStatus.Conflict;
            _canonical[key] = payload;
            return FactWriteStatus.Committed;
        }

        private bool Register(string key, string payload)
        {
            string existing;
            if (_canonical.TryGetValue(key, out existing))
                return string.Equals(existing, payload, StringComparison.Ordinal);
            _canonical[key] = payload;
            return true;
        }

        //◆ Invariant:    As in the real Record, an accepted row carries its own proposal and only the first one
        //◆               latches.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Name each snapshot by its revision. The real Record names it by its basis fact id.
        //◇   Because:    Identity assertions then tell a proposal from the latch even on a shared basis.
        private TerminalSnapshot ProposedRow(TerminalProposal proposal, TerminalBasis basis)
        {
            if (proposal == null) return null;
            long revision = NextRevision();
            TerminalSnapshot proposed = new TerminalSnapshot(
                "terminal-" + revision.ToString(CultureInfo.InvariantCulture), proposal.Outcome,
                proposal.AdmittedThroughSequence, revision, proposal.Observed, proposal.Basis ?? basis);
            if (_latched == null) _latched = proposed;
            return proposed;
        }

        private void Append(CommandFactKind kind, ActivationSnapshot activation, CommandFact command,
            LifecycleFact lifecycle, TerminalSnapshot terminal, RecordingClosure closure, HandoffFact handoff)
        {
            _sequence++;
            _rows.Add(new RecordedCommand(_sequence, kind, activation, command, lifecycle, terminal, closure,
                handoff, null, null));
        }

        private long NextRevision()
        {
            _revision++;
            return _revision;
        }

        private CommandAdmission AdmissionOf(CommandReference command)
        {
            CommandAdmission admission;
            return _admissions.TryGetValue(IdentityOf(command), out admission) ? admission : null;
        }

        private static string IdentityOf(CommandReference command)
        {
            return string.Concat(command.ExecutionId, "|", command.AdmissionId, "|",
                command.Sequence.ToString(CultureInfo.InvariantCulture));
        }

        private static string KeyOf(string purpose, CommandReference command)
        { return string.Concat(purpose, "|", IdentityOf(command)); }

        private static string KeyOf(string purpose, string identity)
        { return string.Concat(purpose, "|", identity); }

        private static string CanonicalAdmission(CommandAdmission command)
        {
            return string.Concat(command.Meaning.AuthoredId, "|", command.Meaning.Intent.ToString(), "|",
                command.Classification.ToString(), "|", command.Meaning.OriginalTarget);
        }

        private static string CanonicalResult(string attemptId, ObjectiveResult result,
            ContinuationKind continuation, int softFailureCount, TerminalProposal terminal)
        {
            return string.Concat(attemptId ?? "<none>", "|", result.Kind.ToString(), "|",
                continuation.ToString(), "|", softFailureCount.ToString(CultureInfo.InvariantCulture), "|",
                TerminalText(terminal), "|", ObservationText(result.Observations));
        }

        private static string CanonicalUncertainty(string attemptId, UncertaintyKind uncertainty,
            CommandObservations observations, ContinuationKind continuation, int softFailureCount,
            TerminalProposal terminal)
        {
            return string.Concat(attemptId ?? "<none>", "|", uncertainty.ToString(), "|", continuation.ToString(),
                "|", softFailureCount.ToString(CultureInfo.InvariantCulture), "|", TerminalText(terminal), "|",
                ObservationText(observations));
        }

        private static string CanonicalLifecycle(LifecycleFact fact, TerminalProposal terminal)
        { return string.Concat(fact.Kind.ToString(), "|", TerminalText(terminal)); }

        private static string TerminalText(TerminalProposal terminal)
        {
            return terminal == null ? "<none>" : string.Concat(terminal.Outcome.ToString(), "@",
                terminal.AdmittedThroughSequence.ToString(CultureInfo.InvariantCulture), "@",
                terminal.Observed != null
                    ? terminal.Observed.SourceTick.ToString(CultureInfo.InvariantCulture) : "<unknown>");
        }

        private static string ObservationText(CommandObservations observations)
        {
            if (observations == null) return "<none>";
            return string.Concat(observations.ProviderCode ?? "<none>", "@",
                observations.Observed != null
                    ? observations.Observed.SourceTick.ToString(CultureInfo.InvariantCulture) : "<unknown>");
        }

        //◆ Invariant:    Page forward only within the fixed snapshot taken at open.
        private sealed class PageReader : ICommandFactReader
        {
            private readonly ScriptedRecordCourse _course;
            private readonly RecordedCommand[] _snapshot;
            private readonly RecordPrefix _prefix;
            private int _at;

            internal PageReader(ScriptedRecordCourse course, RecordedCommand[] snapshot, RecordPrefix prefix)
            { _course = course; _snapshot = snapshot; _prefix = prefix; }

            public CommandPage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut,
                CancellationToken cancellation)
            {
                if (_at >= _snapshot.Length)
                    return new CommandPage(RecordReadStatus.End, RecordFault.None, _prefix, _at + 1,
                        ImmutableArray<RecordedCommand>.Empty);
                int take = Math.Min(maximumFacts, _snapshot.Length - _at);
                RecordedCommand[] page = new RecordedCommand[take];
                Array.Copy(_snapshot, _at, page, 0, take);
                _at += take;
                return new CommandPage(_at >= _snapshot.Length ? RecordReadStatus.End : RecordReadStatus.Read,
                    RecordFault.None, _prefix, _at + 1, ImmutableArray.Create(page));
            }

            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            {
                _course.ReaderCloseCalls++;
                ReaderCloseStatus status = _course.ReaderCloses.Count > 0
                    ? _course.ReaderCloses.Dequeue() : ReaderCloseStatus.Retired;
                return new ReaderCloseAnswer(status,
                    status == ReaderCloseStatus.Retired ? RecordFault.None : RecordFault.Busy);
            }
        }
    }

    internal sealed class ResultSubmission
    {
        internal ResultSubmission(CommandReference command, string attemptId, ObjectiveResult result,
            ContinuationKind continuation, int softFailureCount, TerminalProposal terminal, MonotonicCut cut)
        {
            Command = command;
            AttemptId = attemptId;
            Result = result;
            Continuation = continuation;
            SoftFailureCount = softFailureCount;
            Terminal = terminal;
            Cut = cut;
        }
        internal CommandReference Command { get; }
        internal string AttemptId { get; }
        internal ObjectiveResult Result { get; }
        internal ContinuationKind Continuation { get; }
        internal int SoftFailureCount { get; }
        internal TerminalProposal Terminal { get; }
        internal MonotonicCut Cut { get; }
    }

    internal sealed class UncertaintySubmission
    {
        internal UncertaintySubmission(CommandReference command, string attemptId, UncertaintyKind uncertainty,
            CommandObservations observations, ContinuationKind continuation, int softFailureCount,
            TerminalProposal terminal, MonotonicCut cut)
        {
            Command = command;
            AttemptId = attemptId;
            Uncertainty = uncertainty;
            Observations = observations;
            Continuation = continuation;
            SoftFailureCount = softFailureCount;
            Terminal = terminal;
            Cut = cut;
        }
        internal CommandReference Command { get; }
        internal string AttemptId { get; }
        internal UncertaintyKind Uncertainty { get; }
        internal CommandObservations Observations { get; }
        internal ContinuationKind Continuation { get; }
        internal int SoftFailureCount { get; }
        internal TerminalProposal Terminal { get; }
        internal MonotonicCut Cut { get; }
    }

    internal sealed class LifecycleSubmission
    {
        internal LifecycleSubmission(LifecycleFact fact, TerminalProposal terminal, MonotonicCut cut)
        { Fact = fact; Terminal = terminal; Cut = cut; }
        internal LifecycleFact Fact { get; }
        internal TerminalProposal Terminal { get; }
        internal MonotonicCut Cut { get; }
    }
}
