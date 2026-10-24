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
        public AdmitResult AdmitCommand(AdmitRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public IssueResult AuthorizeEffect(IssueRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ResultAnswer RecordCommandResult(ResultRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public UncertaintyAnswer RecordCommandUncertainty(UncertaintyRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        // [Constraint] closure context is admitted and preserved with the fact: None has no target or established
        //   closure time; Session names an exact target; Execution has no session target. Time may be unavailable for a
        //   known scope. Equal-identity retries include scope/target/time equality; changed context is a conflict, not
        //   ExistingFact.
        public LifecycleAnswer RecordLifecycle(LifecycleRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public CloseRecordingAnswer CloseCommandRecording(CloseRecordingRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public BoundaryLossAnswer RecordBoundaryLoss(BoundaryLossRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public LifecycleAnswer RecordRecoveredCleanup(LifecycleRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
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
