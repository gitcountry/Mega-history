// ◆ The single serialized writer of the history record; calls pure rules, commits their proposals, commits fresh effect
//   issuance for the asking consumer, settles its own uncertain commits.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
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
    //   written. Proposed: encode and IHistoryStore.Replace with that same grant; only the store Adapter validates it,
    //   through BeginTail inside Replace. Committed: Elected. Stale or Closed: StaleAuthority, nothing committed,
    //   nothing elected. EndedUnestablished: Uncertain until a later read-back settles it; a settled read-back that
    //   shows the proposal answers Elected on the retry. A presented grant that is forged, copied or relabelled
    //   therefore never commits and is never answered Elected.
    internal sealed class HistoryCommitter : IExecutionHistoryRecord, IEffectAuthorization, IExecutionRecoveryRecord, IExecutionRead, IActivationCommit
    {
        private readonly ICommandRules _commands;
        private readonly IClassification _classification;
        private readonly IOutcomeRules _outcome;
        private readonly IHistoryStore _store;
        private readonly TimeProvider _time;
        private readonly HistoryGate _gate;
        private readonly UnsettledCommits _unsettled = new UnsettledCommits();

        internal HistoryCommitter(ICommandRules commands, IClassification classification, IOutcomeRules outcome, IHistoryStore store, TimeProvider time)
        {
            _commands = commands;
            _classification = classification;
            _outcome = outcome;
            _store = store;
            _time = time;
            _gate = new HistoryGate(time);
        }
        // [Constraint] Protocol, each mutating operation: enter the execution's gate within the cut; read the committed
        //   record (the read settles an own unestablished commit); build the rule views from it; call the rule; on
        //   Proposed stamp the committing revision, encode the next record and replace with the presented grant (only
        //   the store's BeginTail validates it); exit the gate. NoChange answers the existing fact; if the read settled
        //   this process's own commit of exactly that fact, it answers as the first commit would have. A commit that is
        //   unestablished or returned after the cut answers Uncertain. No record (no frozen activation) is
        //   Refused(Invalid).
        public AdmitResult AdmitCommand(AdmitRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null || request.Meaning == null) return new AdmitResult(AdmitStatus.Refused, null, RefusalExplanation.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Common failure;
            if (!Hold(binding, request.Cut, cancellation, out failure)) return new AdmitResult(Admit(failure), null, RefusalExplanation.None);
            try
            {
                Loaded loaded = Load(binding, request.Cut, cancellation);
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
                Common step = Commit(request.Grant, binding, HistoryRevision.WithCommand(record, fact, decision.Proposal.NewHighWater, revision), request.Cut, cancellation);
                return step == Common.Committed ? new AdmitResult(AdmitStatus.Accepted, fact.Admission, RefusalExplanation.None) : new AdmitResult(Admit(step), null, RefusalExplanation.None);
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
                Loaded loaded = Load(binding, request.Cut, cancellation);
                if (loaded.Record == null) return new IssueResult(Issue(loaded.Failure), null, null, loaded.Refusal);
                HistoryRecord record = loaded.Record;
                CommandDecision decision = _commands.Issue(HistoryRevision.Commands(record), HistoryRevision.Cut(record), request.Command, request.AttemptId, request.Reason, request.Justification, request.Actual);
                if (decision.Kind == DecisionKind.NoChange)
                {
                    CommandFact existing = decision.Existing;
                    if (existing.Result != null) return new IssueResult(IssueStatus.ExistingResult, existing.Issuance, existing, RefusalExplanation.None);
                    bool ownIssuance = Own(loaded, existing.Revision) && existing.Issuance != null && string.Equals(existing.Issuance.AttemptId, request.AttemptId) && existing.Uncertainty == UncertaintyKind.None;
                    return new IssueResult(ownIssuance ? IssueStatus.FreshIssued : IssueStatus.UncertainIssued, existing.Issuance, ownIssuance ? null : existing, RefusalExplanation.None);
                }
                if (decision.Kind != DecisionKind.Proposed) return new IssueResult(IssueStatus.Refused, null, null, decision.Refusal);
                long revision = record.Revision + 1;
                CommandFact proposed = decision.Proposal.Replacement;
                CommandFact fact = HistoryRevision.Stamp(proposed, HistoryRevision.Find(record, proposed.Admission.Reference), revision, false, proposed.Continuation, proposed.SoftFailureCount);
                Common step = Commit(request.Grant, binding, HistoryRevision.WithCommand(record, fact, decision.Proposal.NewHighWater, revision), request.Cut, cancellation);
                return step == Common.Committed ? new IssueResult(IssueStatus.FreshIssued, fact.Issuance, null, RefusalExplanation.None) : new IssueResult(Issue(step), null, null, RefusalExplanation.None);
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
                Loaded loaded = Load(binding, request.Cut, cancellation);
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
                HistoryRecord next = Ended(HistoryRevision.WithCommand(record, fact, decision.Proposal.NewHighWater, revision), ending, revision);
                Common step = Commit(request.Grant, binding, next, request.Cut, cancellation);
                return step == Common.Committed ? new ResultAnswer(ResultStatus.Accepted, Receipt(fact, next.Terminal, revision), RefusalExplanation.None) : new ResultAnswer(Result(step), null, RefusalExplanation.None);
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
                Loaded loaded = Load(binding, request.Cut, cancellation);
                if (loaded.Record == null) return new UncertaintyAnswer(Result(loaded.Failure), null, loaded.Refusal);
                HistoryRecord record = loaded.Record;
                CommandDecision decision = _commands.MarkUncertain(HistoryRevision.Commands(record), request.Command, request.AttemptId, request.Kind);
                if (decision.Kind == DecisionKind.NoChange) return new UncertaintyAnswer(Own(loaded, decision.Existing.Revision) ? ResultStatus.Accepted : ResultStatus.Existing, decision.Existing, RefusalExplanation.None);
                if (decision.Kind != DecisionKind.Proposed) return new UncertaintyAnswer(ResultStatus.Refused, null, decision.Refusal);
                long revision = record.Revision + 1;
                CommandFact proposed = decision.Proposal.Replacement;
                CommandFact fact = HistoryRevision.Stamp(proposed, HistoryRevision.Find(record, proposed.Admission.Reference), revision, false, proposed.Continuation, proposed.SoftFailureCount);
                Common step = Commit(request.Grant, binding, HistoryRevision.WithCommand(record, fact, decision.Proposal.NewHighWater, revision), request.Cut, cancellation);
                return step == Common.Committed ? new UncertaintyAnswer(ResultStatus.Accepted, fact, RefusalExplanation.None) : new UncertaintyAnswer(Result(step), null, RefusalExplanation.None);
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
        public CloseRecordingAnswer CloseCommandRecording(CloseRecordingRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null) return new CloseRecordingAnswer(CloseRecordingStatus.Refused, null);
            ExecutionBinding binding = request.Grant.Binding;
            Common failure;
            if (!Hold(binding, request.Cut, cancellation, out failure)) return new CloseRecordingAnswer(Close(failure), null);
            try
            {
                Loaded loaded = Load(binding, request.Cut, cancellation);
                if (loaded.Record == null) return new CloseRecordingAnswer(Close(loaded.Failure), null);
                HistoryRecord record = loaded.Record;
                EndingDecision ending = _outcome.OnRecordingClosed(HistoryRevision.Ending(record), request.Observed);
                if (ending.Kind == EndingDecisionKind.NoChange) return new CloseRecordingAnswer(record.RecordingClosure == null ? CloseRecordingStatus.Refused : CloseRecordingStatus.Closed, record.RecordingClosure);
                if (ending.Kind != EndingDecisionKind.Proposed) return new CloseRecordingAnswer(CloseRecordingStatus.Refused, null);
                long revision = record.Revision + 1;
                HistoryRecord next = Ended(record, ending, revision);
                Common step = Commit(request.Grant, binding, next, request.Cut, cancellation);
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
                Loaded loaded = Load(binding, request.Cut, cancellation);
                if (loaded.Record == null && loaded.Failure == Common.Refused && loaded.Refusal == RefusalExplanation.Invalid) return new BoundaryLossAnswer(BoundaryLossStatus.Refused, null, RefusalExplanation.UnsupportedLoss);
                if (loaded.Record == null) return new BoundaryLossAnswer(Loss(loaded.Failure), null, loaded.Refusal);
                HistoryRecord record = loaded.Record;
                if (record.Activation == null) return new BoundaryLossAnswer(BoundaryLossStatus.Refused, null, RefusalExplanation.UnsupportedLoss);
                var tenure = new LiveTenureView(record.Activation.LiveEpoch, grant.Epoch, grant.Purpose, request.Observed);
                EndingDecision ending = _outcome.OnLiveAuthorityEnded(HistoryRevision.Ending(record), HistoryRevision.Outcomes(record), tenure);
                if (ending.Kind == EndingDecisionKind.NoChange)
                    return new BoundaryLossAnswer(record.Terminal != null && Own(loaded, record.Terminal.Revision) ? BoundaryLossStatus.Elected : BoundaryLossStatus.ExistingTerminal, record.Terminal, RefusalExplanation.None);
                if (ending.Kind != EndingDecisionKind.Proposed) return new BoundaryLossAnswer(BoundaryLossStatus.Refused, null, ending.Refusal);
                long revision = record.Revision + 1;
                HistoryRecord next = Ended(record, ending, revision);
                Common step = Commit(grant, binding, next, request.Cut, cancellation);
                return step == Common.Committed ? new BoundaryLossAnswer(BoundaryLossStatus.Elected, next.Terminal, RefusalExplanation.None) : new BoundaryLossAnswer(Loss(step), null, RefusalExplanation.None);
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

        private LifecycleAnswer RecordFact(LifecycleRequest request, bool recovered, CancellationToken cancellation)
        {
            ExecutionBinding binding = request.Grant.Binding;
            Common failure;
            if (!Hold(binding, request.Cut, cancellation, out failure)) return Lifecycle(Life(failure), RefusalExplanation.None);
            try
            {
                Loaded loaded = Load(binding, request.Cut, cancellation);
                if (loaded.Record == null) return Lifecycle(Life(loaded.Failure), loaded.Refusal);
                HistoryRecord record = loaded.Record;
                if (recovered && (record.Activation == null || request.Grant.Epoch <= record.Activation.LiveEpoch || record.Terminal == null)) return Lifecycle(LifecycleStatus.Refused, RefusalExplanation.Invalid);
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
                HistoryRecord next = Ended(record, ending, revision);
                Common step = Commit(request.Grant, binding, next, request.Cut, cancellation);
                if (step != Common.Committed) return Lifecycle(Life(step), RefusalExplanation.None);
                LifecycleFact appended = ending.Proposal.Appended == null ? null : next.Events[next.Events.Length - 1];
                return new LifecycleAnswer(record.Terminal != null ? LifecycleStatus.AppendedAfterTerminal : LifecycleStatus.Accepted, appended, next.Terminal, revision, RefusalExplanation.None);
            }
            finally { _gate.Exit(binding); }
        }

        private static HistoryRecord Ended(HistoryRecord record, EndingDecision ending, long revision)
        {
            if (ending.Kind != EndingDecisionKind.Proposed || ending.Proposal == null) return record.Revision == revision ? record : new HistoryRecord(record.Binding, revision, record.Activation, record.Commands, record.CommandHighWater, record.Events, record.Terminal, record.RecordingClosure);
            EndingProposal proposal = ending.Proposal;
            return HistoryRevision.WithEnding(record,
                proposal.Appended == null ? null : HistoryRevision.Stamp(proposal.Appended, revision),
                proposal.Elected == null ? null : HistoryRevision.Stamp(proposal.Elected, revision),
                proposal.Closure == null ? null : HistoryRevision.Stamp(proposal.Closure, revision),
                revision);
        }

        private static CommandReceipt Receipt(CommandFact fact, TerminalSnapshot terminal, long revision)
        {
            bool elected = terminal != null && terminal.Basis != null && terminal.Basis.Kind == BasisKind.Command && fact.Admission != null && fact.Admission.Reference != null && string.Equals(terminal.Basis.FactId, fact.Admission.Reference.AdmissionId);
            return new CommandReceipt(fact, fact.Continuation, elected, terminal, revision);
        }

        private static LifecycleAnswer Lifecycle(LifecycleStatus status, RefusalExplanation refusal) { return new LifecycleAnswer(status, null, null, 0, refusal); }
        // [Constraint] no gate: a read never waits behind a write. While this process's replacement of the record still
        //   acts the answer is Changing; otherwise the store's one whole frame is decoded, so a concurrent replacement
        //   yields the old or the new revision. ExpectedRevision (0: none) and ExpectedTerminalIdentity (empty: none)
        //   are pins: a record older than the pinned revision, missing, or without the pinned terminal is
        //   Unavailable(ExpectedRecordMissing), never an invented or older answer.
        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.ExpectedRevision < 0) return ReadAnswer(ReadExecutionStatus.Refused, null, ReadUnavailableReason.None, RefusalExplanation.Invalid);
            CutEnd before = End(request.Cut, cancellation);
            if (before != CutEnd.None) return ReadAnswer(before == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled, null, ReadUnavailableReason.None, RefusalExplanation.None);
            if (_gate.Acting(request.Binding)) return ReadAnswer(ReadExecutionStatus.Changing, null, ReadUnavailableReason.None, RefusalExplanation.None);
            StoredHistory stored = _store.Read(request.Binding, request.Cut, cancellation);
            bool pinned = request.ExpectedRevision > 0 || !string.IsNullOrEmpty(request.ExpectedTerminalIdentity);
            switch (stored.Status)
            {
                case StoredHistoryStatus.Found: break;
                case StoredHistoryStatus.Absent:
                    return pinned ? ReadAnswer(ReadExecutionStatus.Unavailable, null, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None) : ReadAnswer(ReadExecutionStatus.Absent, null, ReadUnavailableReason.None, RefusalExplanation.None);
                case StoredHistoryStatus.Corrupt: return ReadAnswer(ReadExecutionStatus.Refused, null, ReadUnavailableReason.None, RefusalExplanation.Corrupt);
                case StoredHistoryStatus.Incompatible: return ReadAnswer(ReadExecutionStatus.Refused, null, ReadUnavailableReason.None, RefusalExplanation.IncompatibleFormat);
                case StoredHistoryStatus.Foreign: return ReadAnswer(ReadExecutionStatus.Refused, null, ReadUnavailableReason.None, RefusalExplanation.Foreign);
                case StoredHistoryStatus.Expired:
                    return ReadAnswer(ReadExecutionStatus.Expired, null, ReadUnavailableReason.None, RefusalExplanation.None);
                default:
                    if (cancellation.IsCancellationRequested) return ReadAnswer(ReadExecutionStatus.Cancelled, null, ReadUnavailableReason.None, RefusalExplanation.None);
                    return ReadAnswer(ReadExecutionStatus.Unavailable, null, ReadUnavailableReason.Storage, RefusalExplanation.None);
            }
            HistoryDecoding decoded = HistoryFormat.Decode(stored.Content, request.Binding);
            if (decoded.Status != HistoryFrameStatus.Valid) return ReadAnswer(ReadExecutionStatus.Refused, null, ReadUnavailableReason.None, decoded.Status == HistoryFrameStatus.Foreign ? RefusalExplanation.Foreign : decoded.Status == HistoryFrameStatus.Incompatible ? RefusalExplanation.IncompatibleFormat : RefusalExplanation.Corrupt);
            HistoryRecord record = decoded.Record;
            bool terminalPinned = !string.IsNullOrEmpty(request.ExpectedTerminalIdentity);
            if (record.Revision < request.ExpectedRevision || terminalPinned && (record.Terminal == null || !string.Equals(record.Terminal.Identity, request.ExpectedTerminalIdentity)))
                return ReadAnswer(ReadExecutionStatus.Unavailable, null, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
            return ReadAnswer(ReadExecutionStatus.Found, new ExecutionSnapshot(record.Activation, record.Revision, record.Commands, record.Events, record.Terminal, record.RecordingClosure), ReadUnavailableReason.None, RefusalExplanation.None);
        }

        // [Constraint] Protocol: under the gate, read the committed record (that read settles an own uncertain
        //   commit). A frozen activation is answered Existing when its MeaningDigest equals the presented one, else
        //   Conflict, both with the stored activation; the catalog decides what an existing activation means.
        //   Absent: commit revision 1 holding only the presented activation, stamped with that revision, expecting no
        //   record. A commit whose outcome is unestablished, or which returned after the cut lapsed, answers
        //   Uncertain (PRODUCT invariant 7: a late commit is never reported as success); the retry that reads back
        //   exactly that frame answers Committed. A grant for another binding answers StaleAuthority; an unreadable
        //   record answers Unavailable and nothing is written.
        public ActivationCommitAnswer Freeze(ActivationFreeze freeze, CancellationToken cancellation)
        {
            if (freeze == null || freeze.Activation == null || freeze.Activation.Binding == null || freeze.Grant == null) throw new ArgumentNullException(nameof(freeze));
            ActivationSnapshot presented = freeze.Activation;
            ExecutionBinding binding = presented.Binding;
            if (!SameBinding(freeze.Grant.Binding, binding)) return new ActivationCommitAnswer(ActivationCommitStatus.StaleAuthority, null);
            CutEnd before = End(freeze.Cut, cancellation);
            if (before != CutEnd.None) return new ActivationCommitAnswer(before == CutEnd.Expired ? ActivationCommitStatus.Expired : ActivationCommitStatus.Cancelled, null);
            if (!_gate.Enter(binding, freeze.Cut, cancellation))
                return new ActivationCommitAnswer(End(freeze.Cut, cancellation) == CutEnd.Withdrawn ? ActivationCommitStatus.Cancelled : ActivationCommitStatus.Expired, null);
            try
            {
                UnsettledCommit unsettled = _unsettled.Take(binding);
                StoredHistory stored = _store.Read(binding, freeze.Cut, cancellation);
                if (stored.Status == StoredHistoryStatus.Found) return FrozenAnswer(stored.Content, binding, presented, unsettled, freeze.Cut, cancellation);
                if (stored.Status != StoredHistoryStatus.Absent) return new ActivationCommitAnswer(StorageStatus(stored.Status, freeze.Cut, cancellation), null);
                ActivationSnapshot stamped = new ActivationSnapshot(binding, presented.InvocationId, presented.ExternalReferences, presented.Settings, presented.Policy, presented.Deadline, presented.Activated, 1, presented.MeaningDigest, presented.LiveEpoch);
                HistoryRecord record = new HistoryRecord(binding, 1, stamped, ImmutableArray.Create<CommandFact>(), 0, ImmutableArray.Create<LifecycleFact>(), null, null);
                byte[] content = HistoryFormat.Encode(record);
                if (content.Length > HistoryFormat.MaxRecordBytes) return new ActivationCommitAnswer(ActivationCommitStatus.Unavailable, null);
                HistoryCommit commit = Replace(freeze.Grant, binding, 0, content, freeze.Cut, cancellation);
                switch (commit.Status)
                {
                    case HistoryCommitStatus.Committed:
                        if (End(freeze.Cut, cancellation) == CutEnd.Expired)
                        {
                            _unsettled.Remember(binding, new UnsettledCommit(1, HistoryFormat.Digest(content)));
                            return new ActivationCommitAnswer(ActivationCommitStatus.Uncertain, null);
                        }
                        return new ActivationCommitAnswer(ActivationCommitStatus.Committed, stamped);
                    case HistoryCommitStatus.EndedUnestablished:
                        _unsettled.Remember(binding, new UnsettledCommit(1, HistoryFormat.Digest(content)));
                        return new ActivationCommitAnswer(ActivationCommitStatus.Uncertain, null);
                    case HistoryCommitStatus.Conflict:
                        StoredHistory reread = _store.Read(binding, freeze.Cut, cancellation);
                        if (reread.Status == StoredHistoryStatus.Found) return FrozenAnswer(reread.Content, binding, presented, null, freeze.Cut, cancellation);
                        return new ActivationCommitAnswer(StorageStatus(reread.Status, freeze.Cut, cancellation), null);
                    case HistoryCommitStatus.Stale:
                    case HistoryCommitStatus.Closed:
                        return new ActivationCommitAnswer(ActivationCommitStatus.StaleAuthority, null);
                    case HistoryCommitStatus.Expired:
                        return new ActivationCommitAnswer(ActivationCommitStatus.Expired, null);
                    case HistoryCommitStatus.NotSubmitted:
                        return new ActivationCommitAnswer(cancellation.IsCancellationRequested ? ActivationCommitStatus.Cancelled : ActivationCommitStatus.Unavailable, null);
                    default:
                        return new ActivationCommitAnswer(ActivationCommitStatus.Unavailable, null);
                }
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

        private ActivationCommitAnswer FrozenAnswer(byte[] content, ExecutionBinding binding, ActivationSnapshot presented, UnsettledCommit unsettled, MonotonicCut cut, CancellationToken cancellation)
        {
            HistoryDecoding decoded = HistoryFormat.Decode(content, binding);
            if (decoded.Status != HistoryFrameStatus.Valid || decoded.Record.Activation == null) return new ActivationCommitAnswer(ActivationCommitStatus.Unavailable, null);
            ActivationSnapshot existing = decoded.Record.Activation;
            bool same = string.Equals(existing.MeaningDigest, presented.MeaningDigest);
            // [Constraint] the read-back of exactly this process's unestablished freeze settles it as committed.
            if (same && unsettled != null && unsettled.Revision == decoded.Revision && string.Equals(unsettled.Digest, HistoryFormat.Digest(content)))
                return new ActivationCommitAnswer(ActivationCommitStatus.Committed, existing);
            return new ActivationCommitAnswer(same ? ActivationCommitStatus.Existing : ActivationCommitStatus.Conflict, existing);
        }

        // [Constraint] the gate's Acting mark spans exactly the store replacement, so a reader answers Changing only
        //   while that native work can still act.
        private HistoryCommit Replace(WriterGrant grant, ExecutionBinding binding, long expectedRevision, byte[] content, MonotonicCut cut, CancellationToken cancellation)
        {
            _gate.MarkActing(binding, true);
            try { return _store.Replace(grant, binding, expectedRevision, content, cut, cancellation); }
            finally { _gate.MarkActing(binding, false); }
        }

        private ActivationCommitStatus StorageStatus(StoredHistoryStatus status, MonotonicCut cut, CancellationToken cancellation)
        {
            if (status == StoredHistoryStatus.Expired) return ActivationCommitStatus.Expired;
            if (cancellation.IsCancellationRequested && End(cut, cancellation) == CutEnd.Withdrawn) return ActivationCommitStatus.Cancelled;
            return ActivationCommitStatus.Unavailable;
        }

        private enum Common { Committed, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

        // [Constraint] Record is the committed record, or null with Failure/Refusal saying why: Absent is
        //   Refused(Invalid), an unreadable record its typed refusal, storage faults Unavailable.
        private sealed class Loaded
        {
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

        private Loaded Load(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            UnsettledCommit unsettled = _unsettled.Take(binding);
            StoredHistory stored = _store.Read(binding, cut, cancellation);
            var loaded = new Loaded { Failure = Common.Unavailable, Refusal = RefusalExplanation.None };
            switch (stored.Status)
            {
                case StoredHistoryStatus.Found:
                    HistoryDecoding decoded = HistoryFormat.Decode(stored.Content, binding);
                    if (decoded.Status == HistoryFrameStatus.Valid)
                    {
                        loaded.Record = decoded.Record;
                        loaded.SettledOwn = unsettled != null && unsettled.Revision == decoded.Revision && string.Equals(unsettled.Digest, HistoryFormat.Digest(stored.Content));
                        return loaded;
                    }
                    loaded.Failure = Common.Refused;
                    loaded.Refusal = decoded.Status == HistoryFrameStatus.Foreign ? RefusalExplanation.Foreign : decoded.Status == HistoryFrameStatus.Incompatible ? RefusalExplanation.IncompatibleFormat : RefusalExplanation.Corrupt;
                    return loaded;
                case StoredHistoryStatus.Absent: loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Invalid; return loaded;
                case StoredHistoryStatus.Corrupt: loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Corrupt; return loaded;
                case StoredHistoryStatus.Incompatible: loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.IncompatibleFormat; return loaded;
                case StoredHistoryStatus.Foreign: loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Foreign; return loaded;
                case StoredHistoryStatus.Expired: loaded.Failure = Common.Expired; return loaded;
                default:
                    loaded.Failure = cancellation.IsCancellationRequested && End(cut, cancellation) == CutEnd.Withdrawn ? Common.Cancelled : Common.Unavailable;
                    return loaded;
            }
        }

        // [Constraint] one replacement of the whole next record at expected revision next.Revision - 1 with the
        //   presented grant. A late or unestablished commit is remembered (revision, frame digest) and answered
        //   Uncertain; a Conflict is Uncertain too and the next gated read decides.
        private Common Commit(WriterGrant grant, ExecutionBinding binding, HistoryRecord next, MonotonicCut cut, CancellationToken cancellation)
        {
            byte[] content = HistoryFormat.Encode(next);
            if (content.Length > HistoryFormat.MaxRecordBytes) return Common.Unavailable;
            HistoryCommit commit = Replace(grant, binding, next.Revision - 1, content, cut, cancellation);
            switch (commit.Status)
            {
                case HistoryCommitStatus.Committed:
                    if (End(cut, cancellation) != CutEnd.Expired) return Common.Committed;
                    _unsettled.Remember(binding, new UnsettledCommit(next.Revision, HistoryFormat.Digest(content)));
                    return Common.Uncertain;
                case HistoryCommitStatus.EndedUnestablished:
                    _unsettled.Remember(binding, new UnsettledCommit(next.Revision, HistoryFormat.Digest(content)));
                    return Common.Uncertain;
                case HistoryCommitStatus.Conflict: return Common.Uncertain;
                case HistoryCommitStatus.Stale:
                case HistoryCommitStatus.Closed: return Common.StaleAuthority;
                case HistoryCommitStatus.Expired: return Common.Expired;
                case HistoryCommitStatus.NotSubmitted: return cancellation.IsCancellationRequested ? Common.Cancelled : Common.Unavailable;
                default: return Common.Unavailable;
            }
        }

        // [Constraint] true when the read settled this process's own unestablished commit and the fact was committed
        //   by exactly that revision.
        private static bool Own(Loaded loaded, long factRevision)
        {
            return loaded.SettledOwn && loaded.Record != null && factRevision == loaded.Record.Revision;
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
            return string.Equals(first.Root.Identity, second.Root.Identity) && string.Equals(first.ExecutionId, second.ExecutionId) && string.Equals(first.ActivationId, second.ActivationId);
        }
    }
}
