// ◆ Unit cases for HistoryCommitter's freeze and read protocol over a held IHistoryStore (G2) and controlled time; the
//   command and lifecycle cases that need the real decision units remain owed.
using System;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] Owed: neutral None/Session/Execution closure scope and exact session occurrence survive
    //   persistence/recovery/seal; equal retry is Existing, changed target conflicts; unknown source ordering is not
    //   inferred; session end identity comes from its actual request. Their codec half is HistoryFormatUnitTest; the
    //   RecordLifecycle half needs the real IOutcomeRules (Decides_ContinuationAndExecutionOutcome), whose proposals
    //   only that unit can construct, so no substitute stands in for it here.
    // [Constraint] the decision rules are absent (null) in these cases: freeze and read never consult them, so a call
    //   reaching one fails the case.
    public sealed class Commits_ExecutionHistoryUnitTest
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly HeldHistoryStore _store = new HeldHistoryStore();
        private readonly ExecutionBinding _binding = HistorySpecimen.Binding("C:\\history-root", "exec-1");

        private HistoryCommitter NewCommitter() { return new HistoryCommitter(null, null, null, _store, _clock); }
        private MonotonicCut Cut(double seconds) { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(seconds)); }

        private ActivationFreeze Freeze(ExecutionBinding binding, string meaning, double seconds)
        {
            return new ActivationFreeze(HistorySpecimen.Grant(binding, 7), HistorySpecimen.Activation(binding, meaning, 7), Cut(seconds));
        }

        private ReadExecutionResult Read(HistoryCommitter committer, long expectedRevision, string expectedTerminal)
        {
            return committer.ReadExecution(new ReadExecutionRequest(_binding, expectedRevision, expectedTerminal, Cut(30)), CancellationToken.None);
        }

        [Fact]
        public void Freeze_CommitsRevisionOne_ThenAnswersExistingForSameMeaning_AndConflictForOther()
        {
            HistoryCommitter committer = NewCommitter();
            ActivationCommitAnswer first = committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Committed, first.Status);
            Assert.Equal(1, first.Existing.Revision);
            Assert.Equal("meaning-a", first.Existing.MeaningDigest);
            Assert.Equal(7, first.Existing.LiveEpoch);

            ReadExecutionResult read = Read(committer, 0, "");
            Assert.Equal(ReadExecutionStatus.Found, read.Status);
            Assert.Equal(1, read.Snapshot.Revision);
            Assert.Equal(1, read.Snapshot.Activation.Revision);
            HistoryFormatUnitTest.AssertSameFields(HistoryFieldView.Of(first.Existing), HistoryFieldView.Of(read.Snapshot.Activation));
            Assert.False(read.Snapshot.Commands.IsDefault);
            Assert.Empty(read.Snapshot.Commands);
            Assert.Empty(read.Snapshot.Events);
            Assert.Null(read.Snapshot.Terminal);
            Assert.Null(read.Snapshot.RecordingClosure);

            ActivationCommitAnswer retry = committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Existing, retry.Status);
            Assert.Equal(1, retry.Existing.Revision);
            ActivationCommitAnswer other = committer.Freeze(Freeze(_binding, "meaning-b", 30), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Conflict, other.Status);
            Assert.Equal("meaning-a", other.Existing.MeaningDigest);
            Assert.Equal(1, _store.Replacements);
        }

        [Fact]
        public void Freeze_AnswersUncertain_ThenCommittedOnRetry_WhenUnestablishedCommitLanded()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, true);
            ActivationCommitAnswer first = committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Uncertain, first.Status);
            Assert.NotNull(_store.Frame(_binding));
            ActivationCommitAnswer settled = committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Committed, settled.Status);
            Assert.Equal(1, settled.Existing.Revision);
            Assert.Equal(1, _store.Replacements);
            // [Constraint] settlement happens once: a later retry is an ordinary exact retry.
            Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
        }

        [Fact]
        public void Freeze_AnswersConflict_NotCommitted_WhenUnestablishedCommitLandedButRetryMeansOther()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, true);
            Assert.Equal(ActivationCommitStatus.Uncertain, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            ActivationCommitAnswer other = committer.Freeze(Freeze(_binding, "meaning-b", 30), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Conflict, other.Status);
            Assert.Equal("meaning-a", other.Existing.MeaningDigest);
        }

        [Fact]
        public void Freeze_CommitsOnRetry_WhenUnestablishedCommitDidNotLand()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, false);
            Assert.Equal(ActivationCommitStatus.Uncertain, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Null(_store.Frame(_binding));
            ActivationCommitAnswer retry = committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Committed, retry.Status);
            Assert.Equal(2, _store.Replacements);
            Assert.Equal(ReadExecutionStatus.Found, Read(committer, 1, "").Status);
        }

        // [Constraint] PRODUCT invariant 7: a commit that finishes after its cut lapsed is reported Uncertain, never as
        //   success, and the retry that reads it back answers Committed.
        [Fact]
        public void Freeze_AnswersUncertain_WhenCommitReturnsAfterCutLapsed_ThenCommittedOnRetry()
        {
            HistoryCommitter committer = NewCommitter();
            _store.HoldNext();
            ActivationFreeze freeze = Freeze(_binding, "meaning-a", 5);
            Task<ActivationCommitAnswer> late = Task.Run(() => committer.Freeze(freeze, CancellationToken.None));
            Assert.True(_store.Entered(Watchdog), "the replacement was never reached");
            _clock.Advance(TimeSpan.FromSeconds(10));
            _store.Release();
            Assert.True(late.Wait(Watchdog));
            Assert.Equal(ActivationCommitStatus.Uncertain, late.Result.Status);
            Assert.NotNull(_store.Frame(_binding));
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(1, _store.Replacements);
        }

        [Fact]
        public void ReadExecution_AnswersChanging_OnlyWhileThisProcessReplacementActs()
        {
            HistoryCommitter committer = NewCommitter();
            _store.HoldNext();
            Task<ActivationCommitAnswer> freeze = Task.Run(() => committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None));
            try
            {
                Assert.True(_store.Entered(Watchdog), "the replacement was never reached");
                int reads = _store.Reads;
                Assert.Equal(ReadExecutionStatus.Changing, Read(committer, 0, "").Status);
                Assert.Equal(reads, _store.Reads);
            }
            finally
            {
                _store.Release();
            }
            Assert.True(freeze.Wait(Watchdog));
            Assert.Equal(ActivationCommitStatus.Committed, freeze.Result.Status);
            Assert.Equal(ReadExecutionStatus.Found, Read(committer, 1, "").Status);
        }

        // [Constraint] the gate is held across the store call: a second freeze of one execution reads nothing until
        //   the first returns, and answers Expired at its own cut; another execution is never behind that gate.
        [Fact]
        public void Freeze_WaitsBehindSameExecutionGate_AndExpiresAtItsCut_WhileOtherExecutionCommits()
        {
            HistoryCommitter committer = NewCommitter();
            ExecutionBinding otherBinding = HistorySpecimen.Binding("C:\\history-root", "exec-2");
            _store.HoldNext();
            Task<ActivationCommitAnswer> first = Task.Run(() => committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None));
            Task<ActivationCommitAnswer> waiting = null;
            try
            {
                Assert.True(_store.Entered(Watchdog), "the replacement was never reached");
                int reads = _store.Reads;
                ActivationFreeze second = Freeze(_binding, "meaning-a", 5);
                waiting = Task.Run(() => committer.Freeze(second, CancellationToken.None));
                ActivationCommitAnswer other = committer.Freeze(Freeze(otherBinding, "meaning-o", 30), CancellationToken.None);
                Assert.Equal(ActivationCommitStatus.Committed, other.Status);
                Assert.Equal(2, _store.MaximumConcurrentReplacements);
                Assert.False(waiting.IsCompleted);
                _clock.Advance(TimeSpan.FromSeconds(10));
                Assert.True(waiting.Wait(Watchdog), "the waiting freeze did not answer at its cut");
                Assert.Equal(ActivationCommitStatus.Expired, waiting.Result.Status);
                Assert.Equal(reads + 1, _store.Reads);
            }
            finally
            {
                _store.Release();
            }
            Assert.True(first.Wait(Watchdog));
            Assert.Equal(ActivationCommitStatus.Committed, first.Result.Status);
            Assert.Equal(2, _store.Replacements);
        }

        [Fact]
        public void Freeze_AnswersStaleAuthority_AndRecordsNothing_WhenGrantIsRefusedOrForAnotherBinding()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.Stale, false);
            Assert.Equal(ActivationCommitStatus.StaleAuthority, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Null(_store.Frame(_binding));
            ExecutionBinding other = HistorySpecimen.Binding("C:\\history-root", "exec-2");
            var foreign = new ActivationFreeze(HistorySpecimen.Grant(other, 7), HistorySpecimen.Activation(_binding, "meaning-a", 7), Cut(30));
            Assert.Equal(ActivationCommitStatus.StaleAuthority, committer.Freeze(foreign, CancellationToken.None).Status);
            Assert.Equal(1, _store.Replacements);
            Assert.Equal(ReadExecutionStatus.Absent, Read(committer, 0, "").Status);
        }

        [Fact]
        public void Freeze_AnswersUnavailable_AndWritesNothing_WhenRecordIsUnreadable()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ReadAnswer = StoredHistoryStatus.Corrupt;
            Assert.Equal(ActivationCommitStatus.Unavailable, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(0, _store.Replacements);
        }

        [Fact]
        public void Freeze_AnswersUnavailable_AndSubmitsNothing_WhenFrameWouldExceedBound()
        {
            HistoryCommitter committer = NewCommitter();
            ActivationSnapshot plain = HistorySpecimen.Activation(_binding, "meaning-a", 7);
            var huge = new ActivationSnapshot(_binding, new string('i', HistoryFormat.MaxRecordBytes / 2), plain.ExternalReferences, plain.Settings, plain.Policy, plain.Deadline, plain.Activated, 0, plain.MeaningDigest, plain.LiveEpoch);
            ActivationCommitAnswer answer = committer.Freeze(new ActivationFreeze(HistorySpecimen.Grant(_binding, 7), huge, Cut(30)), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Unavailable, answer.Status);
            Assert.Equal(0, _store.Replacements);
            Assert.Equal(ReadExecutionStatus.Absent, Read(committer, 0, "").Status);
        }

        [Fact]
        public void ReadExecution_AnswersPinnedRecordMissing_AndTypedRefusals_NeverAnInventedRecord()
        {
            HistoryCommitter committer = NewCommitter();
            Assert.Equal(ReadExecutionStatus.Absent, Read(committer, 0, "").Status);
            ReadExecutionResult missing = Read(committer, 1, "");
            Assert.Equal(ReadExecutionStatus.Unavailable, missing.Status);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, missing.Unavailable);
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, Read(committer, 2, "").Unavailable);
            ReadExecutionResult terminal = Read(committer, 1, "terminal-1");
            Assert.Equal(ReadExecutionStatus.Unavailable, terminal.Status);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, terminal.Unavailable);
            Assert.Null(terminal.Snapshot);

            _store.ReadAnswer = StoredHistoryStatus.Corrupt;
            ReadExecutionResult corrupt = Read(committer, 0, "");
            Assert.Equal(ReadExecutionStatus.Refused, corrupt.Status);
            Assert.Equal(RefusalExplanation.Corrupt, corrupt.Refusal);
            _store.ReadAnswer = StoredHistoryStatus.Incompatible;
            Assert.Equal(RefusalExplanation.IncompatibleFormat, Read(committer, 0, "").Refusal);
            _store.ReadAnswer = StoredHistoryStatus.Unavailable;
            ReadExecutionResult unavailable = Read(committer, 0, "");
            Assert.Equal(ReadExecutionStatus.Unavailable, unavailable.Status);
            Assert.Equal(ReadUnavailableReason.Storage, unavailable.Unavailable);
        }
    }
}
