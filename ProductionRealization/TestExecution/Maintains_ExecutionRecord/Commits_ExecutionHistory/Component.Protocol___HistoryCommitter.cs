// ◆ The single serialized writer of the history record; calls pure rules, commits their proposals, commits fresh effect
//   issuance for the asking consumer, settles its own uncertain commits.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] Owns: the history record (Activation, Commands, Ending sections and the command-recording closure)
    //   and its commits; settles its own uncertain commits; holds the history gate across each store call
    //   (IHistoryStore Guarantee).
    // [Constraint] Excludes: decide command stages, classification, continuation or terminal election
    //   (Decides_CommandTransitions, Decides_ContinuationAndExecutionOutcome); it applies their typed proposals and
    //   makes no business-rule decision of its own. Branching on a rule's closed result kind is the only decision it
    //   takes.
    // [Constraint] Protocol: RecordBoundaryLoss: under the gate settle own uncertain commits and read the committed
    //   record (a read asserts no authority); no frozen activation, or an unreadable record: Refused(UnsupportedLoss)
    //   or Unavailable, nothing written. Build LiveTenureView from the activation's LiveEpoch and the presented grant's
    //   epoch and purpose (speculative: not yet admitted) and request.Observed; IOutcomeRules.OnLiveAuthorityEnded.
    //   NoChange: ExistingTerminal, the already stored terminal, no new authority claim. Refused: Refused, nothing
    //   written. Proposed: commit with that same grant; only the store Adapter validates it, through BeginTail inside
    //   Commit. Committed: Elected. Stale or Closed: StaleAuthority, nothing committed, nothing elected.
    //   EndedUnestablished: Uncertain until a later read-back settles it; a settled read-back that shows the proposal
    //   answers Elected on the retry. A presented grant that is forged, copied or relabelled therefore never commits
    //   and is never answered Elected.
    // [Constraint] one commit is one logical revision: the delta of one decision, published by the store at one head.
    //   The writer's own head and folded record (HistoryHeads) are used only while the durable head still equals it,
    //   under the same grant; every reader traverses the durable committed region and never the writer's memory.
    internal sealed class HistoryCommitter : IExecutionHistoryRecord, IEffectAuthorization, IExecutionRecoveryRecord, IExecutionRead, IActivationCommit
    {
        // [Constraint] the byte budget of one committed-region page while folding; a revision larger than it is read
        //   whole on its own.
        private const long TraversalPageBytes = 1024 * 1024;

        private readonly ICommandRules _commands;
        private readonly IClassification _classification;
        private readonly IOutcomeRules _outcome;
        private readonly IHistoryStore _store;
        private readonly TimeProvider _time;
        private readonly long _maxCommitBytes;
        private readonly HistoryGate _gate;
        private readonly UnsettledCommits _unsettled = new UnsettledCommits();
        private readonly HistoryHeads _heads = new HistoryHeads();

        // [Constraint] maxCommitBytes is the admitted body size of one revision (see HistoryStore); a larger delta is
        //   refused before anything is encoded or submitted.
        internal HistoryCommitter(ICommandRules commands, IClassification classification, IOutcomeRules outcome, IHistoryStore store, TimeProvider time, long maxCommitBytes)
        {
            _commands = commands;
            _classification = classification;
            _outcome = outcome;
            _store = store;
            _time = time;
            _maxCommitBytes = maxCommitBytes;
            _gate = new HistoryGate(time);
        }

        // [Constraint] Protocol, each mutating operation: enter the execution's gate within the cut; read the published
        //   head and the committed record (that read settles an own unestablished commit); build the rule views from
        //   it; call the rule; on Proposed stamp the committing revision and commit the decision's delta with the
        //   presented grant (only the store's BeginTail validates it); exit the gate. NoChange answers the existing
        //   fact; if the read settled this process's own commit of exactly that fact, it answers as the first commit
        //   would have. A commit that is unestablished or published after the cut answers Uncertain. No record (no
        //   frozen activation) is Refused(Invalid).
        public AdmitResult AdmitCommand(AdmitRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null || request.Meaning == null) return new AdmitResult(AdmitStatus.Refused, null, RefusalExplanation.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Common failure;
            if (!Hold(binding, request.Cut, cancellation, out failure)) return new AdmitResult(Admit(failure), null, RefusalExplanation.None);
            try
            {
                Loaded loaded = Load(binding, request.Grant, request.Cut, cancellation);
                if (loaded.Record == null) return new AdmitResult(Admit(loaded.Failure), null, loaded.Refusal);
                HistoryRecord record = loaded.Record;
                ClassificationDecision classification = _classification.Classify(request.Meaning);
                if (!classification.Accepted) return new AdmitResult(AdmitStatus.Refused, null, RefusalExplanation.Invalid);
                CommandDecision decision = _commands.Admit(HistoryRevision.Commands(record), HistoryRevision.Cut(record), request.Meaning, classification.Classification, request.Started);
                if (decision.Kind == DecisionKind.NoChange) return new AdmitResult(Own(loaded, decision.Existing.Revision) ? AdmitStatus.Accepted : AdmitStatus.Existing, decision.Existing.Admission, RefusalExplanation.None);
                if (decision.Kind != DecisionKind.Proposed) return new AdmitResult(AdmitStatus.Refused, null, decision.Refusal);
                long revision = record.Revision + 1;
                CommandFact proposed = decision.Proposal.Replacement;
                CommandFact fact = HistoryRevision.Stamp(proposed, HistoryRevision.Find(record, proposed.Admission.Reference), revision, false, proposed.Continuation, proposed.SoftFailureCount);
                HistoryRecord next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, new HistoryDelta(null, fact, decision.Proposal.NewHighWater, null, null, null), request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new AdmitResult(AdmitStatus.Accepted, fact.Admission, RefusalExplanation.None) : new AdmitResult(Admit(step), null, refusal);
            }
            finally { _gate.Exit(binding); }
        }

        // [Constraint] FreshIssued only for a committed issuance of this attempt; an existing result is ExistingResult,
        //   an issuance committed earlier (or an uncertainty) is UncertainIssued, never a second permission. The
        //   read-back of this process's own unestablished issuance of exactly this attempt, still without result or
        //   uncertainty, answers FreshIssued: no FreshIssued was answered for it before.
        public IssueResult AuthorizeEffect(IssueRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null || request.Command == null) return new IssueResult(IssueStatus.Refused, null, null, RefusalExplanation.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Common failure;
            if (!Hold(binding, request.Cut, cancellation, out failure)) return new IssueResult(Issue(failure), null, null, RefusalExplanation.None);
            try
            {
                Loaded loaded = Load(binding, request.Grant, request.Cut, cancellation);
                if (loaded.Record == null) return new IssueResult(Issue(loaded.Failure), null, null, loaded.Refusal);
                HistoryRecord record = loaded.Record;
                CommandDecision decision = _commands.Issue(HistoryRevision.Commands(record), HistoryRevision.Cut(record), request.Command, request.AttemptId, request.Reason, request.Justification, request.Actual);
                if (decision.Kind == DecisionKind.NoChange)
                {
                    CommandFact existing = decision.Existing;
                    if (existing.Result != null) return new IssueResult(IssueStatus.ExistingResult, existing.Issuance, existing, RefusalExplanation.None);
                    bool ownIssuance = Settles(loaded, existing.Revision) && existing.Issuance != null && string.Equals(existing.Issuance.AttemptId, request.AttemptId) && existing.Uncertainty == UncertaintyKind.None;
                    if (!ownIssuance) return new IssueResult(IssueStatus.UncertainIssued, existing.Issuance, existing, RefusalExplanation.None);
                    // [Constraint] a new effect permission from a settlement: the presented grant is admitted by the
                    //   real write tail, then the original cut and withdrawal decide, and only then is the entry
                    //   consumed. A refused grant or an ended cut leaves the entry for the legitimate holder.
                    // [Constraint] disclosed limits: the tail is given back right after admission, so a Release that
                    //   completes before this answer still sees FreshIssued returned (the Commit route has the same
                    //   window: its tail ends before its answer). A landed settlement is lost, safely, if the same
                    //   holder commits something else before retrying. The other own answers (Accepted, Committed,
                    //   Elected, AppendedAfterTerminal) acknowledge a durable fact without asking the authority: a
                    //   read without authority, never a permission.
                    if (_store.AdmitGrant(request.Grant) != BeginTailStatus.Admitted) return new IssueResult(IssueStatus.StaleAuthority, null, null, RefusalExplanation.None);
                    CutEnd end = End(request.Cut, cancellation);
                    if (end != CutEnd.None) return new IssueResult(end == CutEnd.Withdrawn ? IssueStatus.Cancelled : IssueStatus.Expired, null, null, RefusalExplanation.None);
                    Own(loaded, existing.Revision);
                    return new IssueResult(IssueStatus.FreshIssued, existing.Issuance, null, RefusalExplanation.None);
                }
                if (decision.Kind != DecisionKind.Proposed) return new IssueResult(IssueStatus.Refused, null, null, decision.Refusal);
                long revision = record.Revision + 1;
                CommandFact proposed = decision.Proposal.Replacement;
                CommandFact fact = HistoryRevision.Stamp(proposed, HistoryRevision.Find(record, proposed.Admission.Reference), revision, false, proposed.Continuation, proposed.SoftFailureCount);
                HistoryRecord next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, new HistoryDelta(null, fact, decision.Proposal.NewHighWater, null, null, null), request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new IssueResult(IssueStatus.FreshIssued, fact.Issuance, null, RefusalExplanation.None) : new IssueResult(Issue(step), null, null, refusal);
            }
            finally { _gate.Exit(binding); }
        }

        // [Constraint] the command change and its ending are one revision: Complete keeps the existing continuation and
        //   soft-failure count, and the committed fact takes both from IOutcomeRules.OnResult (applied, not decided
        //   here); an appended fact or elected terminal from that decision commits with it. A Refused ending writes
        //   nothing.
        public ResultAnswer RecordCommandResult(ResultRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null || request.Command == null || request.Result == null) return new ResultAnswer(ResultStatus.Refused, null, RefusalExplanation.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Common failure;
            if (!Hold(binding, request.Cut, cancellation, out failure)) return new ResultAnswer(Result(failure), null, RefusalExplanation.None);
            try
            {
                Loaded loaded = Load(binding, request.Grant, request.Cut, cancellation);
                if (loaded.Record == null) return new ResultAnswer(Result(loaded.Failure), null, loaded.Refusal);
                HistoryRecord record = loaded.Record;
                CommandDecision decision = _commands.Complete(HistoryRevision.Commands(record), request.Command, request.AttemptId, request.Result);
                if (decision.Kind == DecisionKind.NoChange)
                {
                    CommandFact existing = decision.Existing;
                    return new ResultAnswer(Own(loaded, existing.Revision) ? ResultStatus.Accepted : ResultStatus.Existing, Receipt(existing, record.Terminal, existing.Revision), RefusalExplanation.None);
                }
                if (decision.Kind != DecisionKind.Proposed) return new ResultAnswer(ResultStatus.Refused, null, decision.Refusal);
                CommandFact proposed = decision.Proposal.Replacement;
                CommandFact previous = HistoryRevision.Find(record, proposed.Admission.Reference);
                EndingDecision ending = _outcome.OnResult(HistoryRevision.Ending(record), HistoryRevision.Outcomes(record), previous == null ? proposed.Admission : previous.Admission, request.Result, record.Activation.Settings);
                if (ending.Kind == EndingDecisionKind.Refused) return new ResultAnswer(ResultStatus.Refused, null, ending.Refusal);
                long revision = record.Revision + 1;
                CommandFact fact = HistoryRevision.Stamp(proposed, previous, revision, true, ending.Continuation, ending.SoftFailureCount);
                HistoryDelta delta = HistoryRevision.EndingDelta(record, ending.Kind == EndingDecisionKind.Proposed ? ending.Proposal : null, fact, decision.Proposal.NewHighWater, revision);
                HistoryRecord next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new ResultAnswer(ResultStatus.Accepted, Receipt(fact, next.Terminal, revision), RefusalExplanation.None) : new ResultAnswer(Result(step), null, refusal);
            }
            finally { _gate.Exit(binding); }
        }

        // [Constraint] a storage fault is never acknowledged as uncertainty: only a committed MarkUncertain proposal
        //   answers Accepted.
        public UncertaintyAnswer RecordCommandUncertainty(UncertaintyRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null || request.Command == null) return new UncertaintyAnswer(ResultStatus.Refused, null, RefusalExplanation.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Common failure;
            if (!Hold(binding, request.Cut, cancellation, out failure)) return new UncertaintyAnswer(Result(failure), null, RefusalExplanation.None);
            try
            {
                Loaded loaded = Load(binding, request.Grant, request.Cut, cancellation);
                if (loaded.Record == null) return new UncertaintyAnswer(Result(loaded.Failure), null, loaded.Refusal);
                HistoryRecord record = loaded.Record;
                CommandDecision decision = _commands.MarkUncertain(HistoryRevision.Commands(record), request.Command, request.AttemptId, request.Kind, request.Observations);
                if (decision.Kind == DecisionKind.NoChange) return new UncertaintyAnswer(Own(loaded, decision.Existing.Revision) ? ResultStatus.Accepted : ResultStatus.Existing, decision.Existing, RefusalExplanation.None);
                if (decision.Kind != DecisionKind.Proposed) return new UncertaintyAnswer(ResultStatus.Refused, null, decision.Refusal);
                long revision = record.Revision + 1;
                CommandFact proposed = decision.Proposal.Replacement;
                CommandFact fact = HistoryRevision.Stamp(proposed, HistoryRevision.Find(record, proposed.Admission.Reference), revision, false, proposed.Continuation, proposed.SoftFailureCount);
                HistoryRecord next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, new HistoryDelta(null, fact, decision.Proposal.NewHighWater, null, null, null), request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new UncertaintyAnswer(ResultStatus.Accepted, fact, RefusalExplanation.None) : new UncertaintyAnswer(Result(step), null, refusal);
            }
            finally { _gate.Exit(binding); }
        }

        // [Constraint] closure context is admitted and preserved with the fact: None has no target or established
        //   closure time; Session names an exact target; Execution has no session target. Time may be unavailable for a
        //   known scope. Equal-identity retries include scope/target/time equality; changed context is a conflict, not
        //   ExistingFact.
        // [Constraint] that equality is IOutcomeRules.OnLifecycle's: its NoChange answers ExistingFact and its
        //   Refused(Conflict) answers Refused(Conflict); the committer only maps the result kind.
        public LifecycleAnswer RecordLifecycle(LifecycleRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null || request.Fact == null) return Lifecycle(LifecycleStatus.Refused, RefusalExplanation.Invalid);
            return RecordFact(request, false, cancellation);
        }

        // [Constraint] Live and Recovery grants alike (IExecutionRecoveryRecord.CloseCommandRecording): the closure is
        //   IOutcomeRules.OnRecordingClosed's proposal; NoChange answers Closed with the recorded closure; the read
        //   that precedes it settles this process's own unestablished commits first.
        // [Constraint] vocabulary limit: CloseRecordingAnswer has no refusal field, so a closure delta over the
        //   admitted bound and committed-region damage found while loading or committing both answer a bare Refused
        //   here, where the operations whose answers carry a refusal give Refused(Invalid) and Refused(Corrupt).
        public CloseRecordingAnswer CloseCommandRecording(CloseRecordingRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null) return new CloseRecordingAnswer(CloseRecordingStatus.Refused, null);
            ExecutionBinding binding = request.Grant.Binding;
            Common failure;
            if (!Hold(binding, request.Cut, cancellation, out failure)) return new CloseRecordingAnswer(Close(failure), null);
            try
            {
                Loaded loaded = Load(binding, request.Grant, request.Cut, cancellation);
                if (loaded.Record == null) return new CloseRecordingAnswer(Close(loaded.Failure), null);
                HistoryRecord record = loaded.Record;
                EndingDecision ending = _outcome.OnRecordingClosed(HistoryRevision.Ending(record), request.Observed);
                if (ending.Kind == EndingDecisionKind.NoChange) return new CloseRecordingAnswer(record.RecordingClosure == null ? CloseRecordingStatus.Refused : CloseRecordingStatus.Closed, record.RecordingClosure);
                if (ending.Kind != EndingDecisionKind.Proposed) return new CloseRecordingAnswer(CloseRecordingStatus.Refused, null);
                long revision = record.Revision + 1;
                HistoryRecord next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, HistoryRevision.EndingDelta(record, ending.Proposal, null, 0, revision), request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new CloseRecordingAnswer(CloseRecordingStatus.Closed, next.RecordingClosure) : new CloseRecordingAnswer(Close(step), null);
            }
            finally { _gate.Exit(binding); }
        }

        public BoundaryLossAnswer RecordBoundaryLoss(BoundaryLossRequest request, CancellationToken cancellation)
        {
            if (request == null || request.RecoveryGrant == null || request.RecoveryGrant.Binding == null) return new BoundaryLossAnswer(BoundaryLossStatus.Refused, null, RefusalExplanation.Invalid);
            WriterGrant grant = request.RecoveryGrant;
            ExecutionBinding binding = grant.Binding;
            Common failure;
            if (!Hold(binding, request.Cut, cancellation, out failure)) return new BoundaryLossAnswer(Loss(failure), null, RefusalExplanation.None);
            try
            {
                Loaded loaded = Load(binding, grant, request.Cut, cancellation);
                if (loaded.Record == null && loaded.Failure == Common.Refused && loaded.Refusal == RefusalExplanation.Invalid) return new BoundaryLossAnswer(BoundaryLossStatus.Refused, null, RefusalExplanation.UnsupportedLoss);
                if (loaded.Record == null) return new BoundaryLossAnswer(Loss(loaded.Failure), null, loaded.Refusal);
                HistoryRecord record = loaded.Record;
                var tenure = new LiveTenureView(record.Activation.LiveEpoch, grant.Epoch, grant.Purpose, request.Observed);
                EndingDecision ending = _outcome.OnLiveAuthorityEnded(HistoryRevision.Ending(record), HistoryRevision.Outcomes(record), tenure);
                if (ending.Kind == EndingDecisionKind.NoChange)
                    return new BoundaryLossAnswer(record.Terminal != null && Own(loaded, record.Terminal.Revision) ? BoundaryLossStatus.Elected : BoundaryLossStatus.ExistingTerminal, record.Terminal, RefusalExplanation.None);
                if (ending.Kind != EndingDecisionKind.Proposed) return new BoundaryLossAnswer(BoundaryLossStatus.Refused, null, ending.Refusal);
                long revision = record.Revision + 1;
                HistoryRecord next;
                RefusalExplanation refusal;
                Common step = Commit(grant, binding, loaded, HistoryRevision.EndingDelta(record, ending.Proposal, null, 0, revision), request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new BoundaryLossAnswer(BoundaryLossStatus.Elected, next.Terminal, RefusalExplanation.None) : new BoundaryLossAnswer(Loss(step), null, refusal);
            }
            finally { _gate.Exit(binding); }
        }

        // [Constraint] the offered precondition is checked from the committed record before the rule is asked: only a
        //   Cleanup fact, under a Recovery grant with epoch above the frozen LiveEpoch, after the terminal; anything
        //   else is Refused(Invalid). Equal effect to the last Cleanup is OnLifecycle's NoChange (ExistingFact).
        public LifecycleAnswer RecordRecoveredCleanup(LifecycleRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null || request.Fact == null || request.Fact.Kind != LifecycleFactKind.Cleanup || request.Grant.Purpose != GrantPurpose.Recovery)
                return Lifecycle(LifecycleStatus.Refused, RefusalExplanation.Invalid);
            return RecordFact(request, true, cancellation);
        }

        // [Constraint] this port admits only neutral process observation shape. The producing owner establishes its
        //   association/OS reading; the shared record path verifies the current grant, terminal and LiveEpoch.
        public LifecycleAnswer RecordRecoveredProcessObservation(LifecycleRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null || request.Grant.Purpose != GrantPurpose.Recovery || !ProcessObservation(request.Fact))
                return Lifecycle(LifecycleStatus.Refused, RefusalExplanation.Invalid);
            if (string.IsNullOrEmpty(request.Grant.Binding.ExecutionId) || !string.Equals(request.Fact.Identity,
                ProcessObservationIdentity.Of(request.Grant.Binding.ExecutionId, request.Fact.Participant, request.Fact.Observation), StringComparison.Ordinal))
                return Lifecycle(LifecycleStatus.Refused, RefusalExplanation.Invalid);
            return RecordFact(request, true, cancellation);
        }

        private static bool ProcessObservation(LifecycleFact fact)
        {
            if (fact == null || string.IsNullOrEmpty(fact.Identity) || fact.Kind != LifecycleFactKind.BoundaryObservation || fact.Participant == null || fact.Participant.Pid <= 0 || fact.Participant.StartTime == default(DateTimeOffset)) return false;
            if (fact.Observation != BoundaryObservationKind.ProcessIdentityObserved && fact.Observation != BoundaryObservationKind.ProcessExitObserved && fact.Observation != BoundaryObservationKind.ProcessNotPresent) return false;
            ParticipantIdentity process = fact.Participant;
            bool subject = (fact.Boundary == BoundaryKind.Runner && process.Role == "Runner") || (fact.Boundary == BoundaryKind.RuntimeHost && process.Role == "RuntimeHost") || (fact.Boundary == BoundaryKind.Encoder && process.Role == "SharedVideoWorker");
            if (!subject || fact.Observed == null || fact.Source == null || fact.Effect != ObservedEffect.None || fact.Delivery != TerminalDeliveryStanding.None) return false;
            if (fact.ParticipantId != null || fact.Command != null || fact.Session != null || fact.AuthorityEnd != null || fact.ClosureScope != OwnClosureScope.None || fact.ClosureTarget != null) return false;
            if (fact.OwnClosureBegan != null && (fact.OwnClosureBegan.SourceKnown || fact.OwnClosureBegan.UtcDisposition != Disposition.Unavailable)) return false;
            return fact.Observation != BoundaryObservationKind.ProcessNotPresent || (!fact.Source.SourceKnown && fact.Source.UtcDisposition == Disposition.Unavailable);
        }

        // [Constraint] no gate: a read never waits behind a write. While this process's commit of the record still
        //   acts the answer is Changing; otherwise one published head is captured and its whole committed region is
        //   validated and folded, so a concurrent publication yields that head's settled revision. ExpectedRevision
        //   (0: none) and ExpectedTerminalIdentity (empty: none) are pins: a record older than the pinned revision,
        //   missing, or without the pinned terminal is Unavailable(ExpectedRecordMissing), never an invented or older
        //   answer. The writer's memory is never used.
        // [Constraint] P4 gate: the full snapshot materializes the whole fold, so its memory is the size of the record;
        //   only its I/O is paged (TraversalPageBytes). A healthy bounded full-snapshot read stays owed until producer
        //   cardinality or read-shape admission exists; no persistence cap stands in for it.
        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.ExpectedRevision < 0) return ReadAnswer(ReadExecutionStatus.Refused, null, ReadUnavailableReason.None, RefusalExplanation.Invalid);
            CutEnd before = End(request.Cut, cancellation);
            if (before != CutEnd.None) return ReadAnswer(before == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled, null, ReadUnavailableReason.None, RefusalExplanation.None);
            if (_gate.Acting(request.Binding)) return ReadAnswer(ReadExecutionStatus.Changing, null, ReadUnavailableReason.None, RefusalExplanation.None);
            Loaded loaded = Durable(request.Binding, request.Cut, cancellation);
            bool pinned = request.ExpectedRevision > 0 || !string.IsNullOrEmpty(request.ExpectedTerminalIdentity);
            if (loaded.Record == null)
            {
                if (loaded.Failure == Common.Refused && loaded.Refusal == RefusalExplanation.Invalid)
                    return pinned ? ReadAnswer(ReadExecutionStatus.Unavailable, null, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None) : ReadAnswer(ReadExecutionStatus.Absent, null, ReadUnavailableReason.None, RefusalExplanation.None);
                if (loaded.Failure == Common.Refused) return ReadAnswer(ReadExecutionStatus.Refused, null, ReadUnavailableReason.None, loaded.Refusal);
                if (loaded.Failure == Common.Expired) return ReadAnswer(ReadExecutionStatus.Expired, null, ReadUnavailableReason.None, RefusalExplanation.None);
                if (loaded.Failure == Common.Cancelled) return ReadAnswer(ReadExecutionStatus.Cancelled, null, ReadUnavailableReason.None, RefusalExplanation.None);
                return ReadAnswer(ReadExecutionStatus.Unavailable, null, ReadUnavailableReason.Storage, RefusalExplanation.None);
            }
            HistoryRecord record = loaded.Record;
            bool terminalPinned = !string.IsNullOrEmpty(request.ExpectedTerminalIdentity);
            if (record.Revision < request.ExpectedRevision || terminalPinned && (record.Terminal == null || !string.Equals(record.Terminal.Identity, request.ExpectedTerminalIdentity)))
                return ReadAnswer(ReadExecutionStatus.Unavailable, null, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
            return ReadAnswer(ReadExecutionStatus.Found, new ExecutionSnapshot(record.Activation, record.Revision, record.Commands, record.Events, record.Terminal, record.RecordingClosure), ReadUnavailableReason.None, RefusalExplanation.None);
        }

        // [Constraint] Protocol: under the gate, read the published head and the committed record (that read settles an
        //   own uncertain commit). A frozen activation is answered Existing when its MeaningDigest equals the presented
        //   one, else Conflict, both with the stored activation; the catalog decides what an existing activation means.
        //   No head, or head(0): commit revision 1 holding only the presented activation, stamped with that revision
        //   (the store publishes head(0) first where none exists). A commit whose publication is unestablished, or
        //   which was published after the cut lapsed, answers Uncertain (PRODUCT invariant 7: a late commit is never
        //   reported as success); the retry that reads back exactly that head answers Committed. A grant for another
        //   binding answers StaleAuthority; an unreadable record answers Unavailable and nothing is written.
        // [Constraint] vocabulary limit: ActivationCommitStatus has no Refused, so an activation over the admitted body
        //   bound and committed-region damage found while committing both answer Unavailable here, where the other
        //   operations answer Refused(Invalid) and Refused(Corrupt); the catalog's own prior history read normally
        //   surfaces Refused(Corrupt) first.
        public ActivationCommitAnswer Freeze(ActivationFreeze freeze, CancellationToken cancellation)
        {
            if (freeze == null || freeze.Activation == null || freeze.Activation.Binding == null || freeze.Grant == null) throw new ArgumentNullException(nameof(freeze));
            ActivationSnapshot presented = freeze.Activation;
            ExecutionBinding binding = presented.Binding;
            if (!SameBinding(freeze.Grant.Binding, binding)) return new ActivationCommitAnswer(ActivationCommitStatus.StaleAuthority, null);
            Common failure;
            if (!Hold(binding, freeze.Cut, cancellation, out failure)) return new ActivationCommitAnswer(failure == Common.Cancelled ? ActivationCommitStatus.Cancelled : ActivationCommitStatus.Expired, null);
            try
            {
                Loaded loaded = Load(binding, freeze.Grant, freeze.Cut, cancellation);
                if (loaded.Record != null)
                {
                    ActivationSnapshot existing = loaded.Record.Activation;
                    bool same = string.Equals(existing.MeaningDigest, presented.MeaningDigest);
                    // [Constraint] the read-back of this process's own unestablished freeze settles it as committed.
                    if (same && Own(loaded, existing.Revision)) return new ActivationCommitAnswer(ActivationCommitStatus.Committed, existing);
                    return new ActivationCommitAnswer(same ? ActivationCommitStatus.Existing : ActivationCommitStatus.Conflict, existing);
                }
                if (!(loaded.Failure == Common.Refused && loaded.Refusal == RefusalExplanation.Invalid))
                    return new ActivationCommitAnswer(loaded.Failure == Common.Expired ? ActivationCommitStatus.Expired : loaded.Failure == Common.Cancelled ? ActivationCommitStatus.Cancelled : ActivationCommitStatus.Unavailable, null);
                var stamped = new ActivationSnapshot(binding, presented.InvocationId, presented.ExternalReferences, presented.Settings, presented.Policy, presented.Deadline, presented.Activated, 1, presented.MeaningDigest, presented.LiveEpoch);
                HistoryRecord next;
                RefusalExplanation refusal;
                Common step = Commit(freeze.Grant, binding, loaded, new HistoryDelta(stamped, null, 0, null, null, null), freeze.Cut, cancellation, out next, out refusal);
                switch (step)
                {
                    case Common.Committed: return new ActivationCommitAnswer(ActivationCommitStatus.Committed, stamped);
                    case Common.Uncertain: return new ActivationCommitAnswer(ActivationCommitStatus.Uncertain, null);
                    case Common.StaleAuthority: return new ActivationCommitAnswer(ActivationCommitStatus.StaleAuthority, null);
                    case Common.Expired: return new ActivationCommitAnswer(ActivationCommitStatus.Expired, null);
                    case Common.Cancelled: return new ActivationCommitAnswer(ActivationCommitStatus.Cancelled, null);
                    default: return new ActivationCommitAnswer(ActivationCommitStatus.Unavailable, null);
                }
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

        private LifecycleAnswer RecordFact(LifecycleRequest request, bool recovered, CancellationToken cancellation)
        {
            ExecutionBinding binding = request.Grant.Binding;
            Common failure;
            if (!Hold(binding, request.Cut, cancellation, out failure)) return Lifecycle(Life(failure), RefusalExplanation.None);
            try
            {
                Loaded loaded = Load(binding, request.Grant, request.Cut, cancellation);
                if (loaded.Record == null) return Lifecycle(Life(loaded.Failure), loaded.Refusal);
                HistoryRecord record = loaded.Record;
                if (recovered && (request.Grant.Epoch <= record.Activation.LiveEpoch || record.Terminal == null)) return Lifecycle(LifecycleStatus.Refused, RefusalExplanation.Invalid);
                EndingDecision ending = _outcome.OnLifecycle(HistoryRevision.Ending(record), HistoryRevision.Outcomes(record), request.Fact, request.Grant.Purpose);
                if (ending.Kind == EndingDecisionKind.NoChange)
                {
                    LifecycleFact existing = HistoryRevision.FindEvent(record, request.Fact.Identity);
                    bool own = existing != null && Own(loaded, existing.Revision);
                    LifecycleStatus first = record.Terminal != null && record.Terminal.Revision < record.Revision ? LifecycleStatus.AppendedAfterTerminal : LifecycleStatus.Accepted;
                    return new LifecycleAnswer(own ? first : LifecycleStatus.ExistingFact, existing, record.Terminal, existing == null ? record.Revision : existing.Revision, RefusalExplanation.None);
                }
                if (ending.Kind != EndingDecisionKind.Proposed) return Lifecycle(LifecycleStatus.Refused, ending.Refusal);
                long revision = record.Revision + 1;
                HistoryDelta delta = HistoryRevision.EndingDelta(record, ending.Proposal, null, 0, revision);
                HistoryRecord next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation, out next, out refusal);
                if (step != Common.Committed) return Lifecycle(Life(step), refusal);
                return new LifecycleAnswer(record.Terminal != null ? LifecycleStatus.AppendedAfterTerminal : LifecycleStatus.Accepted, delta.Appended, next.Terminal, revision, RefusalExplanation.None);
            }
            finally { _gate.Exit(binding); }
        }

        private static CommandReceipt Receipt(CommandFact fact, TerminalSnapshot terminal, long revision)
        {
            bool elected = terminal != null && terminal.Basis != null && terminal.Basis.Kind == BasisKind.Command && fact.Admission != null && fact.Admission.Reference != null && string.Equals(terminal.Basis.FactId, fact.Admission.Reference.AdmissionId);
            return new CommandReceipt(fact, fact.Continuation, elected, terminal, revision);
        }

        private static LifecycleAnswer Lifecycle(LifecycleStatus status, RefusalExplanation refusal) { return new LifecycleAnswer(status, null, null, 0, refusal); }

        private enum Common { Committed, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

        // [Constraint] Record is the committed record at Head, or null with Failure/Refusal saying why: no head or
        //   head(0) is Refused(Invalid) with Head the published head(0) or null; an unreadable record a typed refusal;
        //   storage faults Unavailable.
        private sealed class Loaded
        {
            internal ExecutionBinding Binding;
            internal HistoryHead Head;
            internal HistoryRecord Record;
            internal bool SettledOwn;
            internal Common Failure;
            internal RefusalExplanation Refusal;
        }

        private bool Hold(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation, out Common failure)
        {
            failure = Common.Committed;
            CutEnd before = End(cut, cancellation);
            if (before == CutEnd.None && _gate.Enter(binding, cut, cancellation)) return true;
            failure = (before == CutEnd.None ? End(cut, cancellation) : before) == CutEnd.Withdrawn ? Common.Cancelled : Common.Expired;
            return false;
        }

        // [Constraint] the writer's load: read the published head and use the writer's own folded record only when it
        //   was made under this exact grant at exactly this head; otherwise traverse and fold the committed region and
        //   remember it for this grant. An own unestablished commit is selected only by the grant it was submitted
        //   under (selection, not authority) and is settled only by a successful head read: a failed read leaves it
        //   unresolved, a read showing it did not land (or was superseded) removes it, and a read showing it landed
        //   marks SettledOwn, decided at the original cut after the load and consumed only by the answer it settles.
        private Loaded Load(ExecutionBinding binding, WriterGrant grant, MonotonicCut cut, CancellationToken cancellation)
        {
            UnsettledCommit unsettled = _unsettled.Find(binding);
            Loaded loaded = ReadHead(binding, cut, cancellation);
            loaded.Binding = binding;
            if (loaded.Head == null) { _heads.Forget(binding); return loaded; }
            bool selected = unsettled != null && SameGrant(unsettled.Grant, grant);
            loaded.SettledOwn = selected && unsettled.Revision == loaded.Head.Revision && string.Equals(unsettled.Digest, loaded.Head.TailDigest);
            if (selected && !loaded.SettledOwn) _unsettled.Take(binding);
            if (loaded.Head.Revision == 0) { loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Invalid; return loaded; }
            HistoryRecord known = _heads.Find(binding, grant, loaded.Head);
            if (known != null) loaded.Record = known;
            else
            {
                Traverse(binding, cut, cancellation, loaded);
                if (loaded.Record != null) _heads.Remember(binding, grant, loaded.Head, loaded.Record);
                else _heads.Forget(binding);
            }
            if (loaded.SettledOwn && loaded.Record != null)
            {
                CutEnd end = End(cut, cancellation);
                if (end != CutEnd.None)
                {
                    loaded.Record = null;
                    loaded.SettledOwn = false;
                    loaded.Failure = end == CutEnd.Withdrawn ? Common.Cancelled : Common.Expired;
                }
            }
            return loaded;
        }

        // [Constraint] the reader's load: one captured head and the fold of its whole committed region, never memory.
        private Loaded Durable(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Loaded loaded = ReadHead(binding, cut, cancellation);
            if (loaded.Head == null) return loaded;
            if (loaded.Head.Revision == 0) { loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Invalid; return loaded; }
            Traverse(binding, cut, cancellation, loaded);
            return loaded;
        }

        private Loaded ReadHead(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            HistoryHeadRead read = _store.ReadHead(binding, cut, cancellation);
            var loaded = new Loaded { Failure = Common.Unavailable, Refusal = RefusalExplanation.None };
            switch (read.Status)
            {
                case HistoryHeadStatus.Found: loaded.Head = read.Head; return loaded;
                case HistoryHeadStatus.Absent: loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Invalid; return loaded;
                case HistoryHeadStatus.Corrupt: loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Corrupt; return loaded;
                case HistoryHeadStatus.Incompatible: loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.IncompatibleFormat; return loaded;
                case HistoryHeadStatus.Foreign: loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Foreign; return loaded;
                case HistoryHeadStatus.Expired: loaded.Failure = Common.Expired; return loaded;
                default: loaded.Failure = Withdrawn(cut, cancellation) ? Common.Cancelled : Common.Unavailable; return loaded;
            }
        }

        // [Constraint] folds the committed region of loaded.Head page by page; the fold must end exactly at the head's
        //   revision and tail digest, else Corrupt. On failure Record stays null and Failure says why.
        private void Traverse(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation, Loaded loaded)
        {
            HistoryHead head = loaded.Head;
            HistoryRecord record = null;
            long revision = 0;
            string digest = HistoryFormat.GenesisDigest;
            long offset = 0;
            while (offset < head.EndOffset)
            {
                HistoryChunks page = _store.ReadChunks(binding, head, offset, TraversalPageBytes, cut, cancellation);
                if (page.Status != HistoryChunksStatus.Found)
                {
                    if (page.Status == HistoryChunksStatus.Corrupt) { loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Corrupt; }
                    else loaded.Failure = page.Status == HistoryChunksStatus.Expired ? Common.Expired : Withdrawn(cut, cancellation) ? Common.Cancelled : Common.Unavailable;
                    return;
                }
                if (page.NextOffset <= offset) { loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Corrupt; return; }
                HistoryFold fold = HistoryFormat.Fold(record, revision, digest, page.Content, binding);
                if (fold.Status != HistoryFrameStatus.Valid)
                {
                    loaded.Failure = Common.Refused;
                    loaded.Refusal = fold.Status == HistoryFrameStatus.Foreign ? RefusalExplanation.Foreign : fold.Status == HistoryFrameStatus.Incompatible ? RefusalExplanation.IncompatibleFormat : RefusalExplanation.Corrupt;
                    return;
                }
                record = fold.Record;
                revision = fold.Revision;
                digest = fold.TailDigest;
                offset = page.NextOffset;
            }
            if (record == null || revision != head.Revision || !string.Equals(digest, head.TailDigest)) { loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Corrupt; return; }
            loaded.Record = record;
        }

        // [Constraint] one logical revision: the delta's size is admitted before anything is encoded (over the admitted
        //   body bound: Refused(Invalid), a producer exceeding its bounds), then its chunks are committed at the loaded
        //   head (none: genesis) with the presented grant. A publication after the cut, or one left unestablished, is
        //   remembered (revision, tail digest) and answered Uncertain, as is a Conflict. Every other outcome is
        //   classified elapsed-first at the actual end (Expired, then Cancelled, before Unavailable, StaleAuthority or
        //   Refused(Corrupt)), so a call that stalled past the cut and then failed answers Expired. The writer's memory
        //   follows only a known publication and is dropped on conflict, damage or unknown publication. A
        //   revision written after the first, and the head that publishes it, keep the committed record's ExecutionId
        //   spelling, whatever case the request used.
        private Common Commit(WriterGrant grant, ExecutionBinding binding, Loaded loaded, HistoryDelta delta, MonotonicCut cut, CancellationToken cancellation, out HistoryRecord next, out RefusalExplanation refusal)
        {
            long revision = loaded.Record == null ? 1 : loaded.Record.Revision + 1;
            ExecutionBinding recorded = loaded.Record == null || loaded.Record.Binding == null ? binding : loaded.Record.Binding;
            next = null;
            refusal = RefusalExplanation.None;
            if (HistoryFormat.MeasureRevision(recorded, delta) > _maxCommitBytes) { refusal = RefusalExplanation.Invalid; return Common.Refused; }
            HistoryHead expected = loaded.Head;
            string previous = expected == null ? HistoryFormat.GenesisDigest : expected.TailDigest;
            byte[] chunks = HistoryFormat.EncodeRevision(recorded, revision, delta, previous);
            next = HistoryRevision.Apply(loaded.Record, recorded, revision, delta);
            HistoryCommit commit;
            _gate.MarkActing(binding, true);
            try { commit = _store.Commit(grant, recorded, expected, chunks, cut, cancellation); }
            finally { _gate.MarkActing(binding, false); }
            switch (commit.Status)
            {
                case HistoryCommitStatus.Committed:
                    _heads.Remember(binding, grant, commit.Head, next);
                    if (End(cut, cancellation) == CutEnd.None) return Common.Committed;
                    _unsettled.Remember(binding, new UnsettledCommit(commit.Head.Revision, commit.Head.TailDigest, grant));
                    return Common.Uncertain;
                case HistoryCommitStatus.EndedUnestablished:
                    _heads.Forget(binding);
                    _unsettled.Remember(binding, new UnsettledCommit(revision, HistoryFormat.InspectChunks(chunks, revision, previous).TailDigest, grant));
                    return Common.Uncertain;
                case HistoryCommitStatus.Conflict:
                    _heads.Forget(binding);
                    return Common.Uncertain;
            }
            if (commit.Status == HistoryCommitStatus.Corrupt) _heads.Forget(binding);
            CutEnd end = End(cut, cancellation);
            if (end == CutEnd.Expired) return Common.Expired;
            if (end == CutEnd.Withdrawn) return Common.Cancelled;
            switch (commit.Status)
            {
                case HistoryCommitStatus.Stale:
                case HistoryCommitStatus.Closed:
                    return Common.StaleAuthority;
                case HistoryCommitStatus.Corrupt:
                    refusal = RefusalExplanation.Corrupt;
                    return Common.Refused;
                default:
                    return Common.Unavailable;
            }
        }

        // [Constraint] true when the read settled this process's own unestablished commit and the fact was committed
        //   by exactly that revision; nothing is consumed.
        private static bool Settles(Loaded loaded, long factRevision)
        {
            return loaded.SettledOwn && loaded.Record != null && factRevision == loaded.Record.Revision;
        }

        // [Constraint] Settles, and then this answer consumes the unsettled entry: it is the settled decision.
        private bool Own(Loaded loaded, long factRevision)
        {
            if (!Settles(loaded, factRevision)) return false;
            _unsettled.Take(loaded.Binding);
            return true;
        }

        private static bool SameGrant(WriterGrant first, WriterGrant second)
        {
            return first != null && second != null && SameBinding(first.Binding, second.Binding) && string.Equals(first.Holder, second.Holder) && first.Epoch == second.Epoch && string.Equals(first.Fence, second.Fence) && first.Purpose == second.Purpose;
        }

        private bool Withdrawn(MonotonicCut cut, CancellationToken cancellation)
        {
            return cancellation.IsCancellationRequested && End(cut, cancellation) == CutEnd.Withdrawn;
        }

        private static AdmitStatus Admit(Common c)
        {
            switch (c) { case Common.Refused: return AdmitStatus.Refused; case Common.Uncertain: return AdmitStatus.Uncertain; case Common.StaleAuthority: return AdmitStatus.StaleAuthority; case Common.Expired: return AdmitStatus.Expired; case Common.Cancelled: return AdmitStatus.Cancelled; default: return AdmitStatus.Unavailable; }
        }

        private static IssueStatus Issue(Common c)
        {
            switch (c) { case Common.Refused: return IssueStatus.Refused; case Common.Uncertain: return IssueStatus.Uncertain; case Common.StaleAuthority: return IssueStatus.StaleAuthority; case Common.Expired: return IssueStatus.Expired; case Common.Cancelled: return IssueStatus.Cancelled; default: return IssueStatus.Unavailable; }
        }

        private static ResultStatus Result(Common c)
        {
            switch (c) { case Common.Refused: return ResultStatus.Refused; case Common.Uncertain: return ResultStatus.Uncertain; case Common.StaleAuthority: return ResultStatus.StaleAuthority; case Common.Expired: return ResultStatus.Expired; case Common.Cancelled: return ResultStatus.Cancelled; default: return ResultStatus.Unavailable; }
        }

        private static LifecycleStatus Life(Common c)
        {
            switch (c) { case Common.Refused: return LifecycleStatus.Refused; case Common.Uncertain: return LifecycleStatus.Uncertain; case Common.StaleAuthority: return LifecycleStatus.StaleAuthority; case Common.Expired: return LifecycleStatus.Expired; case Common.Cancelled: return LifecycleStatus.Cancelled; default: return LifecycleStatus.Unavailable; }
        }

        private static CloseRecordingStatus Close(Common c)
        {
            switch (c) { case Common.Refused: return CloseRecordingStatus.Refused; case Common.Uncertain: return CloseRecordingStatus.Uncertain; case Common.StaleAuthority: return CloseRecordingStatus.StaleAuthority; case Common.Expired: return CloseRecordingStatus.Expired; case Common.Cancelled: return CloseRecordingStatus.Cancelled; default: return CloseRecordingStatus.Unavailable; }
        }

        private static BoundaryLossStatus Loss(Common c)
        {
            switch (c) { case Common.Refused: return BoundaryLossStatus.Refused; case Common.Uncertain: return BoundaryLossStatus.Uncertain; case Common.StaleAuthority: return BoundaryLossStatus.StaleAuthority; case Common.Expired: return BoundaryLossStatus.Expired; case Common.Cancelled: return BoundaryLossStatus.Cancelled; default: return BoundaryLossStatus.Unavailable; }
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private static ReadExecutionResult ReadAnswer(ReadExecutionStatus status, ExecutionSnapshot snapshot, ReadUnavailableReason unavailable, RefusalExplanation refusal)
        {
            return new ReadExecutionResult(status, snapshot, unavailable, refusal);
        }

        private static bool SameBinding(ExecutionBinding first, ExecutionBinding second)
        {
            if (first == null || second == null || first.Root == null || second.Root == null) return false;
            return string.Equals(first.Root.Identity, second.Root.Identity) && string.Equals(first.ExecutionId, second.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(first.ActivationId, second.ActivationId);
        }
    }
}
