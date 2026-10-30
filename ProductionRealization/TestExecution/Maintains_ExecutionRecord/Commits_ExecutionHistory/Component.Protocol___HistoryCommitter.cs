// ◆ The single serialized writer of the history record; calls pure rules, commits their proposals, commits fresh effect
//   issuance for the asking consumer, settles its own uncertain commits.
using System;
using System.Collections.Immutable;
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
        private readonly UnsettledCommits _unsettled;
        private readonly HistoryHeads _heads;
        private readonly HistoryMemoryLimits _limits;
        private readonly HistoryScratch _writerScratch;
        private readonly HistoryScratch _readScratch;
        private readonly HistoryReadHolds _readers;
        private readonly HistoryFrameProgress[] _readFrames, _writerFrames;
        private readonly HistoryDecisionState[] _readDecisions, _writerDecisions;
        private readonly HistoryReadSession[] _readSessions;

        // [Constraint] maxCommitBytes is the admitted body size of one revision (see HistoryStore); a larger delta is
        //   refused before anything is encoded or submitted.
        internal HistoryCommitter(ICommandRules commands, IClassification classification, IOutcomeRules outcome, IHistoryStore store, TimeProvider time, long maxCommitBytes, HistoryMemoryLimits limits)
        {
            _commands = commands;
            _classification = classification;
            _outcome = outcome;
            _store = store;
            _time = time;
            _maxCommitBytes = maxCommitBytes;
            if (limits == null || !limits.Valid) throw new ArgumentException("history memory limits");
            _limits = limits;
            _unsettled = new UnsettledCommits(limits.UnsettledBindings, limits.UnsettledBytes);
            _heads = new HistoryHeads(time, limits.Read.ScanLifetime, limits.UnsettledBindings, limits.WriterDerivedBytes);
            _writerScratch = new HistoryScratch(limits.WriterScratchBytes - limits.WriterPoolMetadataBytes);
            _readScratch = new HistoryScratch(limits.ReadScratchBytes);
            _readers = new HistoryReadHolds(time, limits.Read);
            _gate = new HistoryGate(time);
            _readFrames = new HistoryFrameProgress[limits.Read.MaxScans];
            _readDecisions = new HistoryDecisionState[limits.Read.MaxScans];
            _readSessions = new HistoryReadSession[limits.Read.MaxScans];
            for (int i = 0; i < limits.Read.MaxScans; i++)
            {
                _readFrames[i] = new HistoryFrameProgress(limits.Read.MaxEncodedRevisionBytes, limits.Read.MaxDecodedRevisionBytes);
                _readDecisions[i] = new HistoryDecisionState(limits);
                _readSessions[i] = new HistoryReadSession(limits);
            }
            _writerFrames = new HistoryFrameProgress[limits.UnsettledBindings];
            _writerDecisions = new HistoryDecisionState[limits.UnsettledBindings];
            for (int i = 0; i < limits.UnsettledBindings; i++)
            {
                _writerFrames[i] = new HistoryFrameProgress(limits.Read.MaxEncodedRevisionBytes, limits.Read.MaxDecodedRevisionBytes);
                _writerDecisions[i] = new HistoryDecisionState(limits);
            }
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
                var probe = new HistoryDecisionProbe(ExecutionReadSelection.ForAuthoredCommand(request.Meaning.AuthoredId), null, false, null, null, null, null);
                Loaded loaded = Load(binding, request.Grant, probe, request.Cut, cancellation);
                if (loaded.Record == null) return new AdmitResult(Admit(loaded.Failure), null, loaded.Refusal);
                HistoryHeader record = loaded.Record;
                ClassificationDecision classification = _classification.Classify(request.Meaning);
                if (!classification.Accepted) return new AdmitResult(AdmitStatus.Refused, null, RefusalExplanation.Invalid);
                CommandDecision decision = _commands.Admit(loaded.Decision.Commands(), new CutView(record.Terminal != null), request.Meaning, classification.Classification, request.Started);
                if (decision.Kind == DecisionKind.NoChange) return new AdmitResult(Own(loaded, decision.Existing.Revision) ? AdmitStatus.Accepted : AdmitStatus.Existing, decision.Existing.Admission, RefusalExplanation.None);
                if (decision.Kind != DecisionKind.Proposed) return new AdmitResult(AdmitStatus.Refused, null, decision.Refusal);
                long revision = record.Revision + 1;
                CommandFact proposed = decision.Proposal.Replacement;
                CommandFact fact = HistoryRevision.Stamp(proposed, loaded.Decision.Candidate, revision, false, proposed.Continuation, proposed.SoftFailureCount);
                HistoryHeader next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, new HistoryDelta(null, fact, decision.Proposal.NewHighWater, null, null, null), request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new AdmitResult(AdmitStatus.Accepted, fact.Admission, RefusalExplanation.None) : new AdmitResult(Admit(step), null, refusal);
            }
            finally { Leave(binding); }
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
                Loaded loaded = Load(binding, request.Grant, Probe(request.Command, null, null, null), request.Cut, cancellation);
                if (loaded.Record == null) return new IssueResult(Issue(loaded.Failure), null, null, loaded.Refusal);
                HistoryHeader record = loaded.Record;
                CommandDecision decision = _commands.Issue(loaded.Decision.Commands(), new CutView(record.Terminal != null), request.Command, request.AttemptId, request.Reason, request.Justification, request.Actual);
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
                CommandFact fact = HistoryRevision.Stamp(proposed, loaded.Decision.Candidate, revision, false, proposed.Continuation, proposed.SoftFailureCount);
                HistoryHeader next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, new HistoryDelta(null, fact, decision.Proposal.NewHighWater, null, null, null), request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new IssueResult(IssueStatus.FreshIssued, fact.Issuance, null, RefusalExplanation.None) : new IssueResult(Issue(step), null, null, refusal);
            }
            finally { Leave(binding); }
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
                Loaded loaded = Load(binding, request.Grant, Probe(request.Command, null, null, request.Command.Sequence), request.Cut, cancellation);
                if (loaded.Record == null) return new ResultAnswer(Result(loaded.Failure), null, loaded.Refusal);
                HistoryHeader record = loaded.Record;
                CommandDecision decision = _commands.Complete(loaded.Decision.Commands(), request.Command, request.AttemptId, request.Result);
                if (decision.Kind == DecisionKind.NoChange)
                {
                    CommandFact existing = decision.Existing;
                    return new ResultAnswer(Own(loaded, existing.Revision) ? ResultStatus.Accepted : ResultStatus.Existing, Receipt(existing, record.Terminal, existing.Revision), RefusalExplanation.None);
                }
                if (decision.Kind != DecisionKind.Proposed) return new ResultAnswer(ResultStatus.Refused, null, decision.Refusal);
                CommandFact proposed = decision.Proposal.Replacement;
                CommandFact previous = loaded.Decision.Candidate;
                EndingDecision ending = _outcome.OnResult(loaded.Decision.Ending(), Outcomes(loaded), previous == null ? proposed.Admission : previous.Admission, request.Result, record.Activation.Settings);
                if (ending.Kind == EndingDecisionKind.Refused) return new ResultAnswer(ResultStatus.Refused, null, ending.Refusal);
                long revision = record.Revision + 1;
                CommandFact fact = HistoryRevision.Stamp(proposed, previous, revision, true, ending.Continuation, ending.SoftFailureCount);
                HistoryDelta delta = HistoryRevision.EndingDelta(record, ending.Kind == EndingDecisionKind.Proposed ? ending.Proposal : null, fact, decision.Proposal.NewHighWater, revision);
                HistoryHeader next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new ResultAnswer(ResultStatus.Accepted, Receipt(fact, next.Terminal, revision), RefusalExplanation.None) : new ResultAnswer(Result(step), null, refusal);
            }
            finally { Leave(binding); }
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
                Loaded loaded = Load(binding, request.Grant, Probe(request.Command, null, null, null), request.Cut, cancellation);
                if (loaded.Record == null) return new UncertaintyAnswer(Result(loaded.Failure), null, loaded.Refusal);
                HistoryHeader record = loaded.Record;
                CommandDecision decision = _commands.MarkUncertain(loaded.Decision.Commands(), request.Command, request.AttemptId, request.Kind, request.Observations);
                if (decision.Kind == DecisionKind.NoChange) return new UncertaintyAnswer(Own(loaded, decision.Existing.Revision) ? ResultStatus.Accepted : ResultStatus.Existing, decision.Existing, RefusalExplanation.None);
                if (decision.Kind != DecisionKind.Proposed) return new UncertaintyAnswer(ResultStatus.Refused, null, decision.Refusal);
                long revision = record.Revision + 1;
                CommandFact proposed = decision.Proposal.Replacement;
                CommandFact fact = HistoryRevision.Stamp(proposed, loaded.Decision.Candidate, revision, false, proposed.Continuation, proposed.SoftFailureCount);
                HistoryHeader next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, new HistoryDelta(null, fact, decision.Proposal.NewHighWater, null, null, null), request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new UncertaintyAnswer(ResultStatus.Accepted, fact, RefusalExplanation.None) : new UncertaintyAnswer(Result(step), null, refusal);
            }
            finally { Leave(binding); }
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
                Loaded loaded = Load(binding, request.Grant, null, request.Cut, cancellation);
                if (loaded.Record == null) return new CloseRecordingAnswer(Close(loaded.Failure), null);
                HistoryHeader record = loaded.Record;
                EndingDecision ending = _outcome.OnRecordingClosed(loaded.Decision.Ending(), request.Observed);
                if (ending.Kind == EndingDecisionKind.NoChange) return new CloseRecordingAnswer(record.RecordingClosure == null ? CloseRecordingStatus.Refused : CloseRecordingStatus.Closed, record.RecordingClosure);
                if (ending.Kind != EndingDecisionKind.Proposed) return new CloseRecordingAnswer(CloseRecordingStatus.Refused, null);
                long revision = record.Revision + 1;
                HistoryHeader next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, HistoryRevision.EndingDelta(record, ending.Proposal, null, 0, revision), request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new CloseRecordingAnswer(CloseRecordingStatus.Closed, next.RecordingClosure) : new CloseRecordingAnswer(Close(step), null);
            }
            finally { Leave(binding); }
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
                Loaded loaded = Load(binding, grant, Probe(null, null, null, null), request.Cut, cancellation);
                if (loaded.Record == null && loaded.Failure == Common.Refused && loaded.Refusal == RefusalExplanation.Invalid) return new BoundaryLossAnswer(BoundaryLossStatus.Refused, null, RefusalExplanation.UnsupportedLoss);
                if (loaded.Record == null) return new BoundaryLossAnswer(Loss(loaded.Failure), null, loaded.Refusal);
                HistoryHeader record = loaded.Record;
                var tenure = new LiveTenureView(record.Activation.LiveEpoch, grant.Epoch, grant.Purpose, request.Observed);
                EndingDecision ending = _outcome.OnLiveAuthorityEnded(loaded.Decision.Ending(), Outcomes(loaded), tenure);
                if (ending.Kind == EndingDecisionKind.NoChange)
                    return new BoundaryLossAnswer(record.Terminal != null && Own(loaded, record.Terminal.Revision) ? BoundaryLossStatus.Elected : BoundaryLossStatus.ExistingTerminal, record.Terminal, RefusalExplanation.None);
                if (ending.Kind != EndingDecisionKind.Proposed) return new BoundaryLossAnswer(BoundaryLossStatus.Refused, null, ending.Refusal);
                long revision = record.Revision + 1;
                HistoryHeader next;
                RefusalExplanation refusal;
                Common step = Commit(grant, binding, loaded, HistoryRevision.EndingDelta(record, ending.Proposal, null, 0, revision), request.Cut, cancellation, out next, out refusal);
                return step == Common.Committed ? new BoundaryLossAnswer(BoundaryLossStatus.Elected, next.Terminal, RefusalExplanation.None) : new BoundaryLossAnswer(Loss(step), null, refusal);
            }
            finally { Leave(binding); }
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

        // [Constraint] independent finite read admission; no writer-gate wait, snapshot cache or complete record.
        //   A cursor retains a qualified immutable-prefix scan, its compact metadata and one bounded current page.
        //   Each call spends its own work quantum and original cut. Only complete-prefix validation permits facts.
        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            if (!HistoryReadShape.Valid(request)) return ReadFailure(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.Invalid);
            CutEnd before = End(request.Cut, cancellation);
            if (before != CutEnd.None) return ReadFailure(before == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled, ReadUnavailableReason.None, RefusalExplanation.None);
            if (_gate.Acting(request.Binding)) return ReadFailure(ReadExecutionStatus.Changing, ReadUnavailableReason.None, RefusalExplanation.None);
            if (HistoryProbe.ReadRetainedBytes(request) + 4096L + 512L * _limits.CommandCapacity + _limits.Read.MaxEncodedRevisionBytes > _limits.Read.MaxRetainedBytesPerScan)
                return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
            string token = request.Continuation == null ? _store.NewReadToken() : request.Continuation.Token;
                        ReadExecutionStatus admission = _readers.Begin(request, token);
            for (int retry = 0; retry <= _limits.Read.MaxScans; retry++)
            {
                bool reclaimed = ReclaimReaders();
                if (admission != ReadExecutionStatus.Unavailable || !reclaimed) break;
                admission = _readers.Begin(request, token);
            }
            if (admission != ReadExecutionStatus.Ready) return ReadFailure(admission, admission == ReadExecutionStatus.Unavailable ? ReadUnavailableReason.ReaderCapacity : ReadUnavailableReason.None,
                admission == ReadExecutionStatus.Refused ? RefusalExplanation.Invalid : RefusalExplanation.None);
            bool keep = false, scratch = false;
            try
            {
                if (!_readScratch.TryTake(_limits.DecodeScratchBytes))
                {
                    keep = request.Continuation != null;
                    return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
                }
                scratch = true;
                int readSlot = _readers.Slot(token);
                HistoryReadSession session = _readSessions[readSlot];
                HistoryFrameProgress readFrame = _readFrames[readSlot];
                HistoryDecisionState decision = _readDecisions[readSlot];
                if (!_readers.Initialized(token))
                {
                    HistoryHeadRead captured = _store.ReadHead(request.Binding, request.Cut, cancellation);
                    CutEnd afterHead = End(request.Cut, cancellation);
                    if (afterHead != CutEnd.None) return ReadFailure(afterHead == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled, ReadUnavailableReason.None, RefusalExplanation.None);
                    if (captured.Status == HistoryHeadStatus.Absent)
                        return ReadFailure(HistoryReadShape.HasExpectation(request.Expectation) ? ReadExecutionStatus.Unavailable : ReadExecutionStatus.ExecutionAbsent,
                            HistoryReadShape.HasExpectation(request.Expectation) ? ReadUnavailableReason.ExpectedRecordMissing : ReadUnavailableReason.None, RefusalExplanation.None);
                    if (captured.Status != HistoryHeadStatus.Found) return ReadHeadFailure(captured.Status);
                    HistoryHead target = captured.Head;
                    ExecutionReadExpectation expectation = request.Expectation;
                    if (expectation != null && expectation.ExactPin != null && expectation.ExactPin.Revision == 0)
                    {
                        if (expectation.MinimumRevision > 0 || !string.IsNullOrEmpty(expectation.TerminalIdentity))
                            return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
                        return string.Equals(expectation.ExactPin.TailDigest, HistoryFormat.GenesisDigest)
                            ? ReadFailure(ReadExecutionStatus.ExecutionAbsent, ReadUnavailableReason.None, RefusalExplanation.None)
                            : ReadFailure(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.DigestMismatch);
                    }
                    if (captured.Head.Revision == 0)
                        return ReadFailure(HistoryReadShape.HasExpectation(expectation) ? ReadExecutionStatus.Unavailable : ReadExecutionStatus.ExecutionAbsent,
                            HistoryReadShape.HasExpectation(expectation) ? ReadUnavailableReason.ExpectedRecordMissing : ReadUnavailableReason.None, RefusalExplanation.None);
                    if (expectation != null)
                    {
                        if (captured.Head.Revision < expectation.MinimumRevision) return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
                        if (expectation.ExactPin != null)
                        {
                            ExecutionHistoryPin exact = expectation.ExactPin;
                            if (captured.Head.Revision < exact.Revision || captured.Head.EndOffset < exact.CommittedEndOffset || exact.Revision < expectation.MinimumRevision)
                                return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
                            target = new HistoryHead(exact.Revision, exact.CommittedEndOffset, exact.TailDigest);
                        }
                    }
                    var pin = new ExecutionHistoryPin(request.Binding, target.Revision, target.EndOffset, target.TailDigest);
                    var probe = new HistoryDecisionProbe(request.Selection, null, request.Selection.Kind == ExecutionReadKind.LifecycleIdentity,
                        request.Selection.Identity, null, null, null);
                    if (HistoryProbe.ReadRetainedBytes(request) + HistoryProbe.RetainedBytes(probe) + 4096L + 512L * _limits.CommandCapacity
                        + _limits.Read.MaxEncodedRevisionBytes > _limits.Read.MaxRetainedBytesPerScan)
                        return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
                    decision.Reset(probe, HistoryProbe.ReadRetainedBytes(request));
                    if (request.Selection.Kind == ExecutionReadKind.CommandsPage && !decision.PrepareCommandPage(request.PageBudget.MaxItems, -1))
                        return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
                    readFrame.Reset(request.Binding, target, expectation != null && expectation.ExactPin != null, 0, 0, HistoryFormat.GenesisDigest, false, false);
                    session.Reset(request, pin, target);
                    _readers.MarkInitialized(token);
                }
                if (session.AwaitingNextPage)
                {
                    bool lifecycle = request.Selection.Kind == ExecutionReadKind.LifecyclePage || request.Selection.Kind == ExecutionReadKind.ParticipantsPage;
                    if (lifecycle) readFrame.Reset(request.Binding, session.Head, false, 0, 0, HistoryFormat.GenesisDigest, false, false);
                    session.BeginNextPage(lifecycle);
                    if (!lifecycle && session.NextCommand >= decision.PageLocationsCount)
                    {
                        if (!decision.PrepareCommandPage(request.PageBudget.MaxItems, session.LastCommandOffset))
                            return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
                        session.ResetCommandIndex();
                        if (decision.Overflowed)
                        {
                            decision.RestartWindowsForPage();
                            readFrame.Reset(request.Binding, session.Head, false, 0, 0, HistoryFormat.GenesisDigest, false, false);
                            session.BeginMetadataPass();
                        }
                        else decision.CollectCompletePage();
                    }
                }
                ReadExecutionResult answer = ReadSelected(request, session, readFrame, decision, token, cancellation);
                keep = answer.Progress != null || answer.Page != null && (answer.Page.Commands != null && answer.Page.Commands.Continuation != null
                    || answer.Page.Lifecycle != null && answer.Page.Lifecycle.Continuation != null);
                return answer;
            }
            finally
            {
                _readers.Finish(token, keep);
                ReclaimReaders();
                if (scratch) _readScratch.GiveBack(_limits.DecodeScratchBytes);
            }
        }

        public void ReleaseRead(ExecutionReadCursor cursor) { _readers.Release(cursor); ReclaimReaders(); }

        private ReadExecutionResult ReadSelected(ReadExecutionRequest request, HistoryReadSession session, HistoryFrameProgress readFrame, HistoryDecisionState decision, string token, CancellationToken cancellation)
        {
            long inputBytes = 0;
            int revisions = 0;
            var cursor = new ExecutionReadCursor(token);
            while (true)
            {
                CutEnd end = End(request.Cut, cancellation);
                if (end != CutEnd.None) return ReadProgress(end == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled, session, readFrame, cursor);
                if (!readFrame.Complete)
                {
                    if (inputBytes >= request.WorkBudget.MaxInputBytes || revisions >= request.WorkBudget.MaxRevisions)
                        return ReadProgress(ReadExecutionStatus.Scanning, session, readFrame, cursor);
                    HistoryChunks frame = _store.ReadFrames(request.Binding, session.FrameHead, readFrame.NextOffset,
                        request.WorkBudget.MaxInputBytes - inputBytes, request.Cut, cancellation);
                    CutEnd afterRead = End(request.Cut, cancellation);
                    if (afterRead != CutEnd.None) return ReadProgress(afterRead == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled, session, readFrame, cursor);
                    if (frame.Status == HistoryChunksStatus.Budget)
                        return inputBytes == 0 ? ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.WorkBudget, RefusalExplanation.None)
                            : ReadProgress(ReadExecutionStatus.Scanning, session, readFrame, cursor);
                    if (frame.Status != HistoryChunksStatus.Found)
                    {
                        if (frame.Status == HistoryChunksStatus.Expired) return ReadProgress(ReadExecutionStatus.Expired, session, readFrame, cursor);
                        return frame.Status == HistoryChunksStatus.Corrupt ? ReadFailure(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.Corrupt)
                            : ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage, RefusalExplanation.None);
                    }
                    inputBytes += frame.Content == null ? 0 : frame.Content.Length;
                    HistoryDecodedRevision decoded = readFrame.Accept(frame);
                    if (decoded == null) continue;
                    revisions++;
                    if (decoded.Status != HistoryFrameStatus.Valid) return ReadDecodeFailure(decoded.Status);
                    if (session.Validating)
                    {
                        // [Constraint] a page this pass already holds shares the per-read bound with the decision
                        //   state that grows after it.
                        if (!decision.Observe(decoded, readFrame.LastStartOffset, readFrame.NextOffset, readFrame.LastPreviousDigest, readFrame.LastHadTerminal, readFrame.LastHadClosure)
                            || decision.RetainedBytes > _limits.Read.MaxRetainedBytesPerScan - session.HeldBytes)
                            return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
                        session.ObserveLifecycle(decoded.Delta.Appended, decoded.Parts.Fact, decision.RetainedBytes);
                    }
                    else if (session.MetadataPass)
                    {
                        if (!decision.ObserveMetadata(decoded, readFrame.LastStartOffset, readFrame.NextOffset, readFrame.LastPreviousDigest, readFrame.LastHadTerminal, readFrame.LastHadClosure))
                            return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
                    }
                    else if (session.ReplayingLifecycle) session.ObserveLifecycle(decoded.Delta.Appended, decoded.Parts.Fact, decision.RetainedBytes);
                    else
                    {
                        HistoryCommandLocation location = session.Loading;
                        CommandFact command = decoded.Delta.Command;
                        if (location == null || command == null || command.Admission == null || command.Admission.Reference == null || command.Admission.Reference.Sequence != location.Sequence)
                            return ReadFailure(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.Corrupt);
                        if (request.Selection.Kind == ExecutionReadKind.CommandsPage)
                        {
                            bool accepted = session.AddCommand(command, location.FirstOffset, decoded.Parts.Command, decision.RetainedBytes);
                            session.EndCommand();
                            if (!accepted) return CompleteCommandPage(request, session, cursor);
                        }
                        else
                        {
                            if (!decision.ObserveCandidate(decoded)) return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
                            session.EndCommand();
                        }
                    }
                    continue;
                }
                bool closedPrefix = session.Validating || session.MetadataPass;
                if (session.Validating) { decision.Establish(); session.Validated(); }
                else if (session.MetadataPass) session.EndMetadataPass();
                ExecutionReadKind kind = request.Selection.Kind;
                bool commandWindows = kind == ExecutionReadKind.Summary || kind == ExecutionReadKind.CommandsPage || kind == ExecutionReadKind.CommandAuthoredId;
                if (closedPrefix && commandWindows && decision.CommandKeysEstablished)
                {
                    decision.CloseWindow();
                    if (decision.MoreWindows)
                    {
                        decision.NextWindow();
                        readFrame.Reset(request.Binding, session.Head, false, 0, 0, HistoryFormat.GenesisDigest, false, false);
                        session.BeginMetadataPass();
                        continue;
                    }
                }
                HistoryHeader header = decision.Header;
                ExecutionReadExpectation expected = request.Expectation;
                if (header.Activation == null) return ReadFailure(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.Corrupt);
                if (expected != null && (!string.IsNullOrEmpty(expected.TerminalIdentity) && (header.Terminal == null || !string.Equals(header.Terminal.Identity, expected.TerminalIdentity))))
                    return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
                if (kind == ExecutionReadKind.Summary)
                {
                    long payload = HistoryFormat.MeasureRevision(header.Binding, new HistoryDelta(header.Activation, null, header.CommandHighWater, null, header.Terminal, header.RecordingClosure));
                    if (payload > request.PageBudget.MaxPayloadBytes) return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.PageBudget, RefusalExplanation.None);
                    var summary = new ExecutionSummary(header.Activation, header.Terminal, header.RecordingClosure, decision.DistinctCount,
                        header.CommandHighWater, decision.LifecycleCount, decision.LatestCleanup, decision.TerminalDeliverySettled);
                    return new ReadExecutionResult(new ExecutionReadPage(session.Pin, request.Selection, summary));
                }
                if (kind == ExecutionReadKind.LifecyclePage || kind == ExecutionReadKind.ParticipantsPage)
                {
                    if (session.Unknown) return SelectionConclusion(request, session, ReadSelectionIssue.KeyUnavailable);
                    if (session.PageBudget) return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.PageBudget, RefusalExplanation.None);
                    if (session.Capacity) return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
                    return new ReadExecutionResult(new ExecutionReadPage(session.Pin, request.Selection, session.TakeLifecycle(cursor)));
                }
                if (kind == ExecutionReadKind.LifecycleIdentity)
                {
                    if (!decision.FactKeysEstablished) return SelectionConclusion(request, session, ReadSelectionIssue.KeyUnavailable);
                    LifecycleFact fact = decision.LastIdentity;
                    if (fact == null) return SelectionConclusion(request, session, ReadSelectionIssue.None);
                    if (HistoryFormat.MeasureLifecycle(fact) > request.PageBudget.MaxPayloadBytes) return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.PageBudget, RefusalExplanation.None);
                    return new ReadExecutionResult(new ExecutionReadPage(session.Pin, request.Selection, new LifecycleReadPage(ImmutableArray.Create(fact), ExecutionPageEnd.Complete, null)));
                }
                if (!decision.CommandKeysEstablished) return SelectionConclusion(request, session, ReadSelectionIssue.KeyUnavailable);
                if (kind == ExecutionReadKind.CommandsPage)
                {
                    if (session.NextCommand >= decision.PageLocationsCount || session.CommandItems == request.PageBudget.MaxItems)
                    {
                        if (session.NextCommand < decision.PageLocationsCount || decision.MorePageLocations) session.HasMoreCommands();
                        return CompleteCommandPage(request, session, cursor);
                    }
                    HistoryCommandLocation next = decision.PageLocation(session.NextCommand);
                    ResetAtLocation(readFrame, request.Binding, next);
                    session.BeginCommand(next);
                    continue;
                }
                if (kind == ExecutionReadKind.CommandAuthoredId)
                {
                    if (!decision.AuthoredKeysEstablished) return SelectionConclusion(request, session, ReadSelectionIssue.KeyUnavailable);
                    if (decision.AuthoredMatches > 1) return SelectionConclusion(request, session, ReadSelectionIssue.AmbiguousKey);
                    long? sequence = decision.FirstAuthoredSequence(request.Selection.Identity);
                    if (!sequence.HasValue) return SelectionConclusion(request, session, ReadSelectionIssue.None);
                    if (decision.Candidate == null)
                    {
                        decision.SelectCandidate(sequence);
                        HistoryCommandLocation location = decision.FirstAuthoredLocation;
                        ResetAtLocation(readFrame, request.Binding, location);
                        session.BeginCommand(location);
                        continue;
                    }
                }
                CommandFact selected = decision.Candidate;
                if (selected == null) return SelectionConclusion(request, session, ReadSelectionIssue.None);
                if (kind == ExecutionReadKind.CommandReference)
                {
                    CommandReference actual = selected.Admission.Reference;
                    if (actual.ExecutionId == null || actual.AdmissionId == null) return SelectionConclusion(request, session, ReadSelectionIssue.KeyUnavailable);
                    if (!HistoryReadShape.SameReference(actual, request.Selection.Reference)) return SelectionConclusion(request, session, ReadSelectionIssue.None);
                }
                if (HistoryFormat.MeasureCommand(selected) > request.PageBudget.MaxPayloadBytes) return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.PageBudget, RefusalExplanation.None);
                return new ReadExecutionResult(new ExecutionReadPage(session.Pin, request.Selection, new CommandReadPage(ImmutableArray.Create(selected), ExecutionPageEnd.Complete, null)));
            }
        }

        private static ReadExecutionResult CompleteCommandPage(ReadExecutionRequest request, HistoryReadSession session, ExecutionReadCursor cursor)
        {
            if (session.PageBudget) return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.PageBudget, RefusalExplanation.None);
            if (session.Capacity) return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
            return new ReadExecutionResult(new ExecutionReadPage(session.Pin, request.Selection, session.TakeCommands(session.More, cursor)));
        }
        private static ReadExecutionResult SelectionConclusion(ReadExecutionRequest request, HistoryReadSession session, ReadSelectionIssue issue)
        { return new ReadExecutionResult(new ExecutionSelectionConclusion(session.Pin, request.Selection, issue)); }
        private static ReadExecutionResult ReadProgress(ReadExecutionStatus status, HistoryReadSession session, HistoryFrameProgress readFrame, ExecutionReadCursor cursor)
        { return new ReadExecutionResult(status, new ExecutionReadProgress(session.Pin, session.Passes, readFrame.NextOffset, cursor)); }
        private static ReadExecutionResult ReadFailure(ReadExecutionStatus status, ReadUnavailableReason unavailable, RefusalExplanation refusal)
        { return new ReadExecutionResult(status, unavailable, refusal); }
        private static ReadExecutionResult ReadDecodeFailure(HistoryFrameStatus status)
        {
            if (status == HistoryFrameStatus.Oversize) return ReadFailure(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ReaderCapacity, RefusalExplanation.None);
            return ReadFailure(ReadExecutionStatus.Refused, ReadUnavailableReason.None, status == HistoryFrameStatus.Foreign ? RefusalExplanation.Foreign
                : status == HistoryFrameStatus.Incompatible ? RefusalExplanation.IncompatibleFormat : status == HistoryFrameStatus.DigestMismatch ? RefusalExplanation.DigestMismatch : RefusalExplanation.Corrupt);
        }
        private static ReadExecutionResult ReadHeadFailure(HistoryHeadStatus status)
        {
            if (status == HistoryHeadStatus.Corrupt || status == HistoryHeadStatus.Incompatible || status == HistoryHeadStatus.Foreign)
                return ReadFailure(ReadExecutionStatus.Refused, ReadUnavailableReason.None, status == HistoryHeadStatus.Corrupt ? RefusalExplanation.Corrupt
                    : status == HistoryHeadStatus.Foreign ? RefusalExplanation.Foreign : RefusalExplanation.IncompatibleFormat);
            return ReadFailure(status == HistoryHeadStatus.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Unavailable,
                status == HistoryHeadStatus.Expired ? ReadUnavailableReason.None : ReadUnavailableReason.Storage, RefusalExplanation.None);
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
            if (!Hold(binding, freeze.Cut, cancellation, out failure)) return new ActivationCommitAnswer(failure == Common.Cancelled ? ActivationCommitStatus.Cancelled : failure == Common.Expired ? ActivationCommitStatus.Expired : ActivationCommitStatus.Unavailable, null);
            try
            {
                Loaded loaded = Load(binding, freeze.Grant, null, freeze.Cut, cancellation);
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
                HistoryHeader next;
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
                Leave(binding);
            }
        }

        private LifecycleAnswer RecordFact(LifecycleRequest request, bool recovered, CancellationToken cancellation)
        {
            ExecutionBinding binding = request.Grant.Binding;
            Common failure;
            if (!Hold(binding, request.Cut, cancellation, out failure)) return Lifecycle(Life(failure), RefusalExplanation.None);
            try
            {
                Loaded loaded = Load(binding, request.Grant, Probe(request.Fact.Command, null, request.Fact, null), request.Cut, cancellation);
                if (loaded.Record == null) return Lifecycle(Life(loaded.Failure), loaded.Refusal);
                HistoryHeader record = loaded.Record;
                if (recovered && (request.Grant.Epoch <= record.Activation.LiveEpoch || record.Terminal == null)) return Lifecycle(LifecycleStatus.Refused, RefusalExplanation.Invalid);
                EndingDecision ending = _outcome.OnLifecycle(loaded.Decision.Ending(), Outcomes(loaded), request.Fact, request.Grant.Purpose);
                if (ending.Kind == EndingDecisionKind.NoChange)
                {
                    LifecycleFact existing = loaded.Decision.LastIdentity;
                    bool own = existing != null && Own(loaded, existing.Revision);
                    LifecycleStatus first = record.Terminal != null && record.Terminal.Revision < record.Revision ? LifecycleStatus.AppendedAfterTerminal : LifecycleStatus.Accepted;
                    return new LifecycleAnswer(own ? first : LifecycleStatus.ExistingFact, existing, record.Terminal, existing == null ? record.Revision : existing.Revision, RefusalExplanation.None);
                }
                if (ending.Kind != EndingDecisionKind.Proposed) return Lifecycle(LifecycleStatus.Refused, ending.Refusal);
                long revision = record.Revision + 1;
                HistoryDelta delta = HistoryRevision.EndingDelta(record, ending.Proposal, null, 0, revision);
                HistoryHeader next;
                RefusalExplanation refusal;
                Common step = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation, out next, out refusal);
                if (step != Common.Committed) return Lifecycle(Life(step), refusal);
                return new LifecycleAnswer(record.Terminal != null ? LifecycleStatus.AppendedAfterTerminal : LifecycleStatus.Accepted, delta.Appended, next.Terminal, revision, RefusalExplanation.None);
            }
            finally { Leave(binding); }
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
            internal HistoryHeader Record;
            internal HistoryDecisionState Decision;
            internal HistoryDecisionProbe Probe;
            internal bool SettledOwn;
            internal Common Failure;
            internal RefusalExplanation Refusal;
        }

        private bool Hold(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation, out Common failure)
        {
            failure = Common.Committed;
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None) { failure = before == CutEnd.Withdrawn ? Common.Cancelled : Common.Expired; return false; }
            _heads.SweepExpired();
            ReclaimWriter();
            long reclaimed;
            while (!_writerScratch.TryTake(_limits.DecodeScratchBytes))
            {
                reclaimed = _heads.EvictOne(null);
                if (reclaimed == 0) { failure = Common.Unavailable; return false; }
                ReclaimWriter();
            }
            if (_gate.Enter(binding, cut, cancellation)) return true;
            _writerScratch.GiveBack(_limits.DecodeScratchBytes);
            failure = End(cut, cancellation) == CutEnd.Withdrawn ? Common.Cancelled : Common.Expired;
            return false;
        }

        private void Leave(ExecutionBinding binding)
        {
            _heads.EndUse(binding);
            ReclaimWriter();
            _gate.Exit(binding);
            _writerScratch.GiveBack(_limits.DecodeScratchBytes);
        }

        private void ForgetHead(ExecutionBinding binding)
        {
            _heads.Forget(binding);
            ReclaimWriter();
        }

        private static HistoryDecisionProbe Probe(CommandReference command, string authoredId, LifecycleFact fact, long? excluded)
        {
            ExecutionReadSelection selection = command != null ? ExecutionReadSelection.ForCommandReference(command)
                : authoredId != null ? ExecutionReadSelection.ForAuthoredCommand(authoredId) : ExecutionReadSelection.ForSummary();
            return new HistoryDecisionProbe(selection, command == null ? null : command.AdmissionId, fact != null,
                fact == null ? null : fact.Identity, fact == null ? null : fact.Participant, fact == null ? null : fact.Session, excluded);
        }

        private CommandOutcomeView Outcomes(Loaded loaded)
        {
            HistoryDecisionState state = loaded.Decision;
            if (state.Overflowed)
            {
                CommandOutcomeView folded = state.OutcomeFold;
                return new CommandOutcomeView(state.CommandTableComplete, folded.ExcludedSequence, folded.PriorSoftFailureCount,
                    folded.SelectedCompleted, folded.SupportedFailure, folded.UnresolvedWithoutProviderLoss, folded.Prevented, state.ResolvedCommand(), state.EndedSession());
            }
            CommandOutcomeView view = new CommandOutcomeView(false, loaded.Probe == null ? null : loaded.Probe.ExcludedSequence,
                0, false, false, false, false, state.ResolvedCommand(), state.EndedSession());
            for (int i = 0; i < state.IndexedCommands; i++) view = _outcome.ObserveCommand(view, state.DispositionAt(i));
            return new CommandOutcomeView(state.CommandTableComplete, view.ExcludedSequence, view.PriorSoftFailureCount,
                view.SelectedCompleted, view.SupportedFailure, view.UnresolvedWithoutProviderLoss, view.Prevented, view.ResolvedCommand, view.MatchingEndedSession);
        }

        // [Constraint] read a durable head first. Derived progress is reusable only for the same head/grant/probe
        //   within its original lease. Expiry/eviction discards only derivation, never an uncertain-publication proof.
        //   A short attempt retains its next raw frame position; later legitimate retries do not restart that work.
        private Loaded Load(ExecutionBinding binding, WriterGrant grant, HistoryDecisionProbe probe, MonotonicCut cut, CancellationToken cancellation)
        {
            UnsettledCommit unsettled = _unsettled.Find(binding);
            Loaded loaded = ReadHead(binding, cut, cancellation);
            loaded.Binding = binding; loaded.Probe = probe;
            if (loaded.Head == null)
            {
                if (loaded.Failure == Common.Refused && loaded.Refusal == RefusalExplanation.Invalid) { _unsettled.Take(binding); ForgetHead(binding); }
                return loaded;
            }
            if (loaded.Head.Revision == 0) { _unsettled.Take(binding); ForgetHead(binding); loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Invalid; return loaded; }
            if (!_heads.TryUse(binding, grant, loaded.Head, probe))
            {
                ForgetHead(binding);
                long requestBytes = HistoryProbe.RetainedBytes(probe) + HistoryProbe.ProofBytes(grant);
                if (requestBytes + 4096L + 512L * _limits.CommandCapacity + _limits.Read.MaxEncodedRevisionBytes > _limits.Read.MaxRetainedBytesPerScan)
                    return loaded;
                while (!_writerScratch.TryTake(_limits.WriterDerivedBytes))
                {
                    long reclaimed = _heads.EvictOne(binding);
                    if (reclaimed == 0) return loaded;
                    ReclaimWriter();
                }
                bool started = false;
                try
                {
                    started = StartWriterHead(binding, grant, loaded.Head, probe, cut, cancellation);
                    if (!started)
                    {
                        CutEnd end = End(cut, cancellation);
                        loaded.Failure = end == CutEnd.Expired ? Common.Expired : end == CutEnd.Withdrawn ? Common.Cancelled : Common.Unavailable;
                        return loaded;
                    }
                    int slot = _heads.Slot(binding);
                    _writerDecisions[slot].Reset(probe, HistoryProbe.ProofBytes(grant));
                    _writerFrames[slot].Reset(binding, loaded.Head, false, 0, 0, HistoryFormat.GenesisDigest, false, false);
                }
                catch { if (started) ForgetHead(binding); throw; }
                finally { if (!started) _writerScratch.GiveBack(_limits.WriterDerivedBytes); }
            }
            loaded.Decision = _writerDecisions[_heads.Slot(binding)];
            while (true)
            {
                HistoryFrameProgress progress = _writerFrames[_heads.Slot(binding)];
                bool candidatePass = _heads.CandidatePass(binding);
                bool metadataPass = _heads.MetadataPass(binding);
                while (!progress.Complete)
                {
                    CutEnd end = End(cut, cancellation);
                    if (end != CutEnd.None) { loaded.Failure = end == CutEnd.Withdrawn ? Common.Cancelled : Common.Expired; return loaded; }
                    HistoryChunks frame = _store.ReadFrames(binding, candidatePass ? CandidateHead(loaded.Decision, probe) : loaded.Head,
                        progress.NextOffset, HistoryFormat.ChunkHeaderBytes + HistoryFormat.ChunkPayloadMax, cut, cancellation);
                    if (frame.Status != HistoryChunksStatus.Found)
                    {
                        loaded.Failure = frame.Status == HistoryChunksStatus.Expired ? Common.Expired : Withdrawn(cut, cancellation) ? Common.Cancelled : Common.Unavailable;
                        if (frame.Status == HistoryChunksStatus.Corrupt) { loaded.Failure = Common.Refused; loaded.Refusal = RefusalExplanation.Corrupt; ForgetHead(binding); }
                        return loaded;
                    }
                    HistoryDecodedRevision decoded = progress.Accept(frame);
                    if (decoded == null) continue;
                    if (decoded.Status != HistoryFrameStatus.Valid)
                    {
                        loaded.Failure = decoded.Status == HistoryFrameStatus.Oversize ? Common.Unavailable : Common.Refused;
                        loaded.Refusal = decoded.Status == HistoryFrameStatus.Oversize ? RefusalExplanation.None
                            : decoded.Status == HistoryFrameStatus.Foreign ? RefusalExplanation.Foreign
                            : decoded.Status == HistoryFrameStatus.Incompatible ? RefusalExplanation.IncompatibleFormat : RefusalExplanation.Corrupt;
                        ForgetHead(binding); return loaded;
                    }
                    bool retained = candidatePass ? loaded.Decision.ObserveCandidate(decoded)
                        : metadataPass ? loaded.Decision.ObserveMetadata(decoded, progress.LastStartOffset, progress.NextOffset, progress.LastPreviousDigest, progress.LastHadTerminal, progress.LastHadClosure)
                        : loaded.Decision.Observe(decoded, progress.LastStartOffset, progress.NextOffset, progress.LastPreviousDigest, progress.LastHadTerminal, progress.LastHadClosure);
                    if (!retained) { ForgetHead(binding); return loaded; }
                }
                loaded.Decision.Establish();
                if (!candidatePass && probe != null && loaded.Decision.CommandKeysEstablished && loaded.Decision.Overflowed && !loaded.Decision.WindowsComplete)
                {
                    CommandOutcomeView folded = loaded.Decision.OutcomeFold;
                    for (int i = 0; i < loaded.Decision.IndexedCommands; i++) folded = _outcome.ObserveCommand(folded, loaded.Decision.DispositionAt(i));
                    loaded.Decision.SaveOutcomeFold(folded);
                    loaded.Decision.CloseWindow();
                    if (loaded.Decision.MoreWindows)
                    {
                        loaded.Decision.NextWindow();
                        progress.Reset(binding, loaded.Head, false, 0, 0, HistoryFormat.GenesisDigest, false, false);
                        _heads.SetMetadataPass(binding);
                        continue;
                    }
                }
                if (!candidatePass && probe != null && probe.Command.Kind == ExecutionReadKind.CommandAuthoredId)
                {
                    long? sequence = loaded.Decision.FirstAuthoredSequence(probe.Command.Identity);
                    if (sequence.HasValue)
                    {
                        HistoryCommandLocation location = loaded.Decision.FirstAuthoredLocation;
                        loaded.Decision.SelectCandidate(sequence);
                        ResetAtLocation(progress, binding, location);
                        _heads.SetCandidatePass(binding);
                        continue;
                    }
                }
                break;
            }
            if (probe != null && !loaded.Decision.CommandTableComplete) { ForgetHead(binding); return loaded; }
            CutEnd final = End(cut, cancellation);
            if (final != CutEnd.None) { loaded.Failure = final == CutEnd.Withdrawn ? Common.Cancelled : Common.Expired; return loaded; }
            loaded.Record = loaded.Decision.Header;
            bool matchingProof = unsettled != null && unsettled.Revision == loaded.Head.Revision && string.Equals(unsettled.Digest, loaded.Head.TailDigest);
            loaded.SettledOwn = matchingProof && SameGrant(unsettled.Grant, grant);
            if (unsettled != null && !matchingProof) _unsettled.Take(binding);
            return loaded;
        }

        private void ResetAtLocation(HistoryFrameProgress progress, ExecutionBinding binding, HistoryCommandLocation location)
        {
            progress.Reset(binding, new HistoryHead(location.Revision, location.EndOffset, location.TailDigest), false,
                location.StartOffset, location.Revision - 1, location.PreviousDigest, location.HadTerminal, location.HadClosure);
        }

        private bool ReclaimReaders()
        {
            bool reclaimed = false;
            while (true)
            {
                int slot = _readers.TakeReclaimed();
                if (slot < 0) return reclaimed;
                _readFrames[slot].Clear(); _readDecisions[slot].Clear(); _readSessions[slot].Clear();
                _readers.AcknowledgeCleared(slot); reclaimed = true;
            }
        }

        private void ReclaimWriter()
        {
            while (true)
            {
                int slot = _heads.TakeReclaimed();
                if (slot < 0) return;
                _writerFrames[slot].Clear(); _writerDecisions[slot].Clear();
                _heads.AcknowledgeCleared(slot);
                _writerScratch.GiveBack(_limits.WriterDerivedBytes);
            }
        }

        // [Constraint] A byte reservation does not reserve a head slot. Only idle derived graphs may be reclaimed;
        //   the caller keeps its own byte loan until Start succeeds or its finally returns it, under the original cut.
        private bool StartWriterHead(ExecutionBinding binding, WriterGrant grant, HistoryHead head, HistoryDecisionProbe probe,
            MonotonicCut cut, CancellationToken cancellation)
        {
            while (End(cut, cancellation) == CutEnd.None)
            {
                if (_heads.Start(binding, grant, head, probe)) return true;
                if (_heads.EvictOne(binding) == 0) return false;
                ReclaimWriter();
            }
            return false;
        }

        private static HistoryHead CandidateHead(HistoryDecisionState decision, HistoryDecisionProbe probe)
        {
            HistoryCommandLocation location = decision.FirstAuthoredLocation;
            return new HistoryHead(location.Revision, location.EndOffset, location.TailDigest);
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

        // [Constraint] one logical revision: the delta's size is admitted before anything is encoded (over the admitted
        //   body bound: Refused(Invalid), a producer exceeding its bounds), then its chunks are committed at the loaded
        //   head (none: genesis) with the presented grant. A publication after the cut, or one left unestablished, is
        //   remembered (revision, tail digest) and answered Uncertain, as is a Conflict. Every other outcome is
        //   classified elapsed-first at the actual end (Expired, then Cancelled, before Unavailable, StaleAuthority or
        //   Refused(Corrupt)), so a call that stalled past the cut and then failed answers Expired. The writer's memory
        //   follows only a known publication and is dropped on conflict, damage or unknown publication. A
        //   revision written after the first, and the head that publishes it, keep the committed record's ExecutionId
        //   spelling, whatever case the request used.
        private Common Commit(WriterGrant grant, ExecutionBinding binding, Loaded loaded, HistoryDelta delta, MonotonicCut cut, CancellationToken cancellation, out HistoryHeader next, out RefusalExplanation refusal)
        {
            long revision = loaded.Record == null ? 1 : loaded.Record.Revision + 1;
            ExecutionBinding recorded = loaded.Record == null || loaded.Record.Binding == null ? binding : loaded.Record.Binding;
            next = null;
            refusal = RefusalExplanation.None;
            if (HistoryFormat.MeasureRevision(recorded, delta) > _maxCommitBytes) { refusal = RefusalExplanation.Invalid; return Common.Refused; }
            HistoryHead expected = loaded.Head;
            string previous = expected == null ? HistoryFormat.GenesisDigest : expected.TailDigest;
            byte[] chunks = HistoryFormat.EncodeRevision(recorded, revision, delta, previous);
            next = new HistoryHeader(recorded, revision, loaded.Record == null ? delta.Activation : loaded.Record.Activation,
                Math.Max(loaded.Record == null ? 0 : loaded.Record.CommandHighWater, delta.HighWater),
                loaded.Record == null || loaded.Record.Terminal == null ? delta.Terminal : loaded.Record.Terminal,
                loaded.Record == null || loaded.Record.RecordingClosure == null ? delta.Closure : loaded.Record.RecordingClosure);
            // [Constraint] Load validated the prior prefix, so its old proof is now established; a new proposal
            //   reserves its own exact receipt before the store can submit anything. Unknown proof is never evicted.
            if (loaded.Record != null) _unsettled.Take(binding);
            string proposedDigest = HistoryFormat.InspectChunks(chunks, revision, previous).TailDigest;
            if (!_unsettled.Reserve(binding, new UnsettledCommit(revision, proposedDigest, grant), HistoryProbe.ProofBytes(grant)))
                return Common.Unavailable;
            try { PrepareEmptyWriterCache(binding, grant, loaded, cut, cancellation); }
            catch { _unsettled.Take(binding); throw; }
            HistoryCommit commit;
            _gate.MarkActing(binding, true);
            try { commit = _store.Commit(grant, recorded, expected, chunks, cut, cancellation); }
            catch { ForgetHead(binding); throw; }
            finally { _gate.MarkActing(binding, false); }
            switch (commit.Status)
            {
                case HistoryCommitStatus.Committed:
                    AdvanceWriterCache(binding, loaded, delta, recorded, commit.Head, previous);
                    if (End(cut, cancellation) == CutEnd.None) { _unsettled.Take(binding); return Common.Committed; }
                    return Common.Uncertain;
                case HistoryCommitStatus.EndedUnestablished:
                    ForgetHead(binding);
                    return Common.Uncertain;
                case HistoryCommitStatus.Conflict:
                    ForgetHead(binding);
                    _unsettled.Take(binding);
                    return Common.Uncertain;
            }
            ForgetHead(binding);
            _unsettled.Take(binding);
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

        // [Constraint] publication-derived memory is optional and separately admitted before the store acts. It
        //   contains compact metadata and this probe's candidates, never a full record. Capacity pressure drops only
        //   the cache. An uncertain-publication proof is reserved independently and cannot be evicted here.
        private void PrepareEmptyWriterCache(ExecutionBinding binding, WriterGrant grant, Loaded loaded, MonotonicCut cut, CancellationToken cancellation)
        {
            if (loaded.Decision != null) return;
            long bytes = HistoryProbe.ProofBytes(grant) + HistoryProbe.RetainedBytes(loaded.Probe);
            if (bytes + 4096L + 512L * _limits.CommandCapacity + _limits.Read.MaxEncodedRevisionBytes > _limits.Read.MaxRetainedBytesPerScan) return;
            while (!_writerScratch.TryTake(_limits.WriterDerivedBytes))
            {
                if (_heads.EvictOne(binding) == 0) return;
                ReclaimWriter();
            }
            bool started = false;
            try
            {
                started = StartWriterHead(binding, grant, loaded.Head, loaded.Probe, cut, cancellation);
                if (!started) return;
                int slot = _heads.Slot(binding);
                loaded.Decision = _writerDecisions[slot];
                loaded.Decision.Reset(loaded.Probe, HistoryProbe.ProofBytes(grant));
            }
            catch { if (started) ForgetHead(binding); throw; }
            finally { if (!started) _writerScratch.GiveBack(_limits.WriterDerivedBytes); }
        }

        private void AdvanceWriterCache(ExecutionBinding binding, Loaded loaded, HistoryDelta delta, ExecutionBinding recorded, HistoryHead head, string previous)
        {
            if (loaded.Decision == null) return;
            // [Constraint] a conservative optional-cache charge over the already admitted typed delta. This is not
            //   decoder admission or a peak-memory certificate; oversized derived candidates are simply not cached.
            long charge = 16 * HistoryFormat.MeasureRevision(recorded, delta) + 4096;
            if (loaded.Decision.Overflowed) { ForgetHead(binding); return; }
            var decoded = new HistoryDecodedRevision(HistoryFrameStatus.Valid, recorded, head.Revision, head.TailDigest, delta, 0, charge, charge,
                HistoryFormat.CacheRetainedParts(recorded, delta));
            if (!loaded.Decision.Observe(decoded, loaded.Head == null ? 0 : loaded.Head.EndOffset, head.EndOffset, previous,
                loaded.Record != null && loaded.Record.Terminal != null, loaded.Record != null && loaded.Record.RecordingClosure != null))
            { ForgetHead(binding); return; }
            loaded.Decision.Establish();
            int slot = _heads.Slot(binding);
            _writerFrames[slot].Reset(binding, head, false, head.EndOffset, head.Revision, head.TailDigest,
                loaded.Decision.Header.Terminal != null, loaded.Decision.Header.RecordingClosure != null);
            _heads.Advance(binding, head);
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

        private static bool SameBinding(ExecutionBinding first, ExecutionBinding second)
        {
            if (first == null || second == null || first.Root == null || second.Root == null) return false;
            return string.Equals(first.Root.Identity, second.Root.Identity) && string.Equals(first.ExecutionId, second.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(first.ActivationId, second.ActivationId);
        }
    }
}
