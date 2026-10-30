// ◆ Unit cases for HistoryCommitter's freeze, read and writer-memory protocol over a held IHistoryStore (G2) and
//   controlled time; the command and lifecycle cases that need the real decision units are box cases.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] Owed: neutral None/Session/Execution closure scope and exact session occurrence survive
    //   persistence/recovery/seal; equal retry is Existing, changed target conflicts; unknown source ordering is not
    //   inferred; session end identity comes from its actual request. Their codec half is HistoryFormatUnitTest; the
    //   RecordLifecycle half maps OnLifecycle's result kind and needs the real IOutcomeRules, whose proposals only
    //   that unit can construct, so it is a box case.
    // [Constraint] the decision rules are absent (null) in these cases: freeze and read never consult them, so a call
    //   reaching one fails the case. Commits are bounded by an explicit test value, not a shipping bound.
    public sealed class Commits_ExecutionHistoryUnitTest
    {
        private const long TestCommitBytes = 64 * 1024;
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);

        // [Constraint] an independent literal ValueDigest vector of the six protocol strings pins ASCII execution
        //   folding, exact kind/role, invariant PID and UTC birth. Neither finding time nor a job is an input.
        [Fact]
        public void ProcessObservationIdentity_MatchesTheLiteralProtocolVector()
        {
            var process = new ParticipantIdentity(7301, new DateTimeOffset(639285076800000000L, TimeSpan.Zero).ToOffset(TimeSpan.FromHours(5.5)), "RuntimeHost");
            const string expected = "e1e975fc1f2eee5dc096ae59dbd8ee5dd2217c2a331f5740e69a0ff9c849bd3e";
            Assert.Equal(expected, ProcessObservationIdentity.Of("EXECUTION-1", process, BoundaryObservationKind.ProcessExitObserved));
            Assert.Equal(expected, ProcessObservationIdentity.Of("execution-1", process, BoundaryObservationKind.ProcessExitObserved));
            Assert.NotEqual(expected, ProcessObservationIdentity.Of("execution-1", process, BoundaryObservationKind.ProcessNotPresent));
        }
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly HeldHistoryStore _store = new HeldHistoryStore();
        private readonly ExecutionBinding _binding = HistorySpecimen.Binding("C:\\history-root", "exec-1");

        private HistoryCommitter NewCommitter() { return new HistoryCommitter(null, null, null, _store, _clock, TestCommitBytes, HistoryReadBudgets.Small()); }
        private MonotonicCut Cut(double seconds) { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(seconds)); }

        private ActivationFreeze Freeze(ExecutionBinding binding, string meaning, double seconds, long epoch = 7)
        {
            return new ActivationFreeze(HistorySpecimen.Grant(binding, epoch), HistorySpecimen.Activation(binding, meaning, 7), Cut(seconds));
        }

        private ReadExecutionResult Read(HistoryCommitter committer, long expectedRevision, string expectedTerminal)
        {
            return committer.ReadExecution(new ReadExecutionRequest(_binding, new ExecutionReadExpectation(null, expectedRevision, expectedTerminal), ExecutionReadSelection.ForSummary(), HistoryReadBudgets.Page(), HistoryReadBudgets.Work(), null, Cut(30)), CancellationToken.None);
        }

        // [Constraint] every held arrangement owns its started tasks on every exit: Held releases the held commit, then
        //   drains each task within a bound and checks that it actually completed and did not fault, because a
        //   release only signals. The body's own failure is kept (an incomplete or faulted cleanup is reported beside
        //   it, never in place of it), and a clean body with an unfinished or faulted task fails.
        private readonly List<Task> _started = new List<Task>();

        private Task<T> Start<T>(Func<T> work)
        {
            Task<T> task = Task.Run(work);
            _started.Add(task);
            return task;
        }

        private void Held(Action body, TimeSpan? drainBound = null)
        {
            Exception primary = null;
            try
            {
                body();
            }
            catch (Exception failure)
            {
                primary = failure;
                throw;
            }
            finally
            {
                _store.Release();
                string cleanup = Drain(drainBound ?? Watchdog);
                if (cleanup != null)
                {
                    if (primary == null) throw new InvalidOperationException(cleanup);
                    throw new AggregateException(cleanup, primary);
                }
            }
        }

        private string Drain(TimeSpan bound)
        {
            Task[] tasks = _started.ToArray();
            _started.Clear();
            try { Task.WaitAll(tasks, bound); }
            catch (AggregateException) { }
            string problem = null;
            for (int i = 0; i < tasks.Length; i++)
            {
                if (!tasks[i].IsCompleted) problem += "started task " + i + " did not complete; ";
                else if (tasks[i].IsFaulted) problem += "started task " + i + " faulted: " + tasks[i].Exception.GetBaseException().Message + "; ";
            }
            return problem;
        }

        [Fact]
        public void Freeze_CommitsRevisionOne_ThenAnswersExistingForSameMeaning_AndConflictForOther()
        {
            HistoryCommitter committer = NewCommitter();
            ActivationCommitAnswer first = committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Committed, first.Status);
            Assert.Equal(1, first.Existing.Revision);
            Assert.Equal(7, first.Existing.LiveEpoch);
            Assert.Equal(1, _store.Head(_binding).Revision);

            ReadExecutionResult read = Read(committer, 0, "");
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(1, read.Page.Pin.Revision);
            Assert.Equal(HistoryFieldView.Of(first.Existing), HistoryFieldView.Of(read.Page.Summary.Activation));
            Assert.Equal(0, read.Page.Summary.DistinctCommandCount);
            Assert.Equal(0, read.Page.Summary.LifecycleCount);
            Assert.Null(read.Page.Summary.Terminal);
            Assert.Null(read.Page.Summary.RecordingClosure);

            Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            ActivationCommitAnswer other = committer.Freeze(Freeze(_binding, "meaning-b", 30), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Conflict, other.Status);
            Assert.Equal("meaning-a", other.Existing.MeaningDigest);
            Assert.Equal(1, _store.Commits);
        }

        [Fact]
        public void Freeze_KeepsTheMatchingOriginalProof_AcrossChangedGrantsAndDerivedLeaseExpiry()
        {
            HistoryCommitter committer = NewCommitter();
            ActivationFreeze original = Freeze(_binding, "meaning-a", 30);
            WriterGrant grant = original.Grant;
            _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, true);
            Assert.Equal(ActivationCommitStatus.Uncertain, committer.Freeze(original, CancellationToken.None).Status);
            HistoryHead landed = _store.Head(_binding);
            foreach (WriterGrant changed in new[]
            {
                new WriterGrant(_binding, grant.Holder + "-other", grant.Epoch, grant.Fence, grant.Purpose),
                new WriterGrant(_binding, grant.Holder, grant.Epoch + 1, grant.Fence, grant.Purpose),
                new WriterGrant(_binding, grant.Holder, grant.Epoch, grant.Fence + "-other", grant.Purpose),
                new WriterGrant(_binding, grant.Holder, grant.Epoch, grant.Fence, GrantPurpose.Recovery)
            })
            {
                Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(new ActivationFreeze(changed,
                    original.Activation, Cut(30)), CancellationToken.None).Status);
                Assert.True(HistoryFormat.SameHead(landed, _store.Head(_binding)));
                Assert.Equal(1, _store.Commits);
            }
            _clock.Advance(TimeSpan.FromMinutes(3));
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(1, _store.Commits);
        }

        [Fact]
        public void Freeze_AnswersUncertain_ThenCommittedOnRetry_WhenUnestablishedPublicationLanded()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, true);
            Assert.Equal(ActivationCommitStatus.Uncertain, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.NotNull(_store.Head(_binding));
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(1, _store.Commits);
            Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
        }

        [Fact]
        public void Freeze_AnswersConflict_NotCommitted_WhenUnestablishedPublicationLandedButRetryMeansOther()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, true);
            Assert.Equal(ActivationCommitStatus.Uncertain, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(ActivationCommitStatus.Conflict, committer.Freeze(Freeze(_binding, "meaning-b", 30), CancellationToken.None).Status);
        }

        [Fact]
        public void Freeze_CommitsOnRetry_WhenUnestablishedPublicationDidNotLand()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, false);
            Assert.Equal(ActivationCommitStatus.Uncertain, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Null(_store.Head(_binding));
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(2, _store.Commits);
            Assert.Equal(ReadExecutionStatus.Ready, Read(committer, 1, "").Status);
        }

        // [Constraint] PRODUCT invariant 7: a publication after the cut lapsed is reported Uncertain, never as success,
        //   and the retry that reads it back answers Committed.
        [Fact]
        public void Freeze_AnswersUncertain_WhenPublishedAfterCutLapsed_ThenCommittedOnRetry()
        {
            HistoryCommitter committer = NewCommitter();
            Held(() =>
            {
                _store.HoldNext();
                ActivationFreeze freeze = Freeze(_binding, "meaning-a", 5);
                Task<ActivationCommitAnswer> late = Start(() => committer.Freeze(freeze, CancellationToken.None));
                Assert.True(_store.Entered(Watchdog), "the commit was never reached");
                _clock.Advance(TimeSpan.FromSeconds(10));
                _store.Release();
                Assert.True(late.Wait(Watchdog));
                Assert.Equal(ActivationCommitStatus.Uncertain, late.Result.Status);
                Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
                Assert.Equal(1, _store.Commits);
            });
        }

        // [Constraint] NotPublished answers from the cut: a stop after the lapse is Expired, otherwise Unavailable.
        [Fact]
        public void Freeze_AnswersFromTheCut_WhenStoreDidNotPublish()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.NotPublished, false);
            Assert.Equal(ActivationCommitStatus.Unavailable, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Held(() =>
            {
                _store.HoldNext();
                _store.ScriptNext(HistoryCommitStatus.NotPublished, false);
                ActivationFreeze freeze = Freeze(_binding, "meaning-a", 5);
                Task<ActivationCommitAnswer> stopped = Start(() => committer.Freeze(freeze, CancellationToken.None));
                Assert.True(_store.Entered(Watchdog));
                _clock.Advance(TimeSpan.FromSeconds(10));
                _store.Release();
                Assert.True(stopped.Wait(Watchdog));
                Assert.Equal(ActivationCommitStatus.Expired, stopped.Result.Status);
                Assert.Null(_store.Head(_binding));
            });
        }

        // [Constraint] genesis retry: with only head(0) published, the freeze commits revision 1 at head(0); a writer
        //   that presented no head would meet a Conflict and answer Uncertain.
        [Fact]
        public void Freeze_CommitsRevisionOneAtHeadZero_WhenOnlyHeadZeroIsPublished()
        {
            HistoryCommitter committer = NewCommitter();
            _store.Replace(_binding, new HistoryHead(0, 0, HistoryFormat.GenesisDigest), new byte[0]);
            Assert.Equal(ReadExecutionStatus.ExecutionAbsent, Read(committer, 0, "").Status);
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(1, _store.Head(_binding).Revision);
            Assert.Equal(ReadExecutionStatus.Ready, Read(committer, 1, "").Status);
        }

        // [Constraint] elapsed first at the actual end: a store call that stalled past the cut and then failed answers
        //   Expired, never Unavailable.
        [Fact]
        public void Freeze_AnswersExpired_WhenTheStoreFailsAfterTheCutLapsed()
        {
            HistoryCommitter committer = NewCommitter();
            Held(() =>
            {
                _store.HoldNext();
                _store.ScriptNext(HistoryCommitStatus.Unavailable, false);
                ActivationFreeze freeze = Freeze(_binding, "meaning-a", 5);
                Task<ActivationCommitAnswer> failed = Start(() => committer.Freeze(freeze, CancellationToken.None));
                Assert.True(_store.Entered(Watchdog), "the commit was never reached");
                _clock.Advance(TimeSpan.FromSeconds(10));
                _store.Release();
                Assert.True(failed.Wait(Watchdog));
                Assert.Equal(ActivationCommitStatus.Expired, failed.Result.Status);
                _store.ScriptNext(HistoryCommitStatus.Unavailable, false);
                Assert.Equal(ActivationCommitStatus.Unavailable, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            });
        }

        [Fact]
        public void ReadExecution_AnswersChanging_OnlyWhileThisProcessCommitActs()
        {
            HistoryCommitter committer = NewCommitter();
            Task<ActivationCommitAnswer> freeze = null;
            Held(() =>
            {
                _store.HoldNext();
                freeze = Start(() => committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None));
                Assert.True(_store.Entered(Watchdog), "the commit was never reached");
                int reads = _store.HeadReads;
                Assert.Equal(ReadExecutionStatus.Changing, Read(committer, 0, "").Status);
                Assert.Equal(reads, _store.HeadReads);
            });
            Assert.Equal(ActivationCommitStatus.Committed, freeze.Result.Status);
            Assert.Equal(ReadExecutionStatus.Ready, Read(committer, 1, "").Status);
        }

        // [Constraint] the gate is held across the store call: a second freeze of one execution reads nothing until the
        //   first returns, and answers Expired at its own cut; another execution is never behind that gate.
        [Fact]
        public void Freeze_WaitsBehindSameExecutionGate_AndExpiresAtItsCut_WhileOtherExecutionCommits()
        {
            HistoryCommitter committer = NewCommitter();
            ExecutionBinding otherBinding = HistorySpecimen.Binding("C:\\history-root", "exec-2");
            Task<ActivationCommitAnswer> first = null;
            Held(() =>
            {
                _store.HoldNext();
                first = Start(() => committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None));
                Assert.True(_store.Entered(Watchdog), "the commit was never reached");
                int reads = _store.HeadReads;
                ActivationFreeze second = Freeze(_binding, "meaning-a", 5);
                Task<ActivationCommitAnswer> waiting = Start(() => committer.Freeze(second, CancellationToken.None));
                Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(otherBinding, "meaning-o", 30), CancellationToken.None).Status);
                Assert.Equal(2, _store.MaximumConcurrentCommits);
                Assert.False(waiting.IsCompleted);
                _clock.Advance(TimeSpan.FromSeconds(10));
                Assert.True(waiting.Wait(Watchdog), "the waiting freeze did not answer at its cut");
                Assert.Equal(ActivationCommitStatus.Expired, waiting.Result.Status);
                Assert.Equal(reads + 1, _store.HeadReads);
            });
            Assert.Equal(ActivationCommitStatus.Committed, first.Result.Status);
        }

        [Fact]
        public void Freeze_AnswersStaleAuthority_AndPublishesNothing_WhenGrantIsRefusedOrForAnotherBinding()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.Stale, false);
            Assert.Equal(ActivationCommitStatus.StaleAuthority, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Null(_store.Head(_binding));
            ExecutionBinding other = HistorySpecimen.Binding("C:\\history-root", "exec-2");
            var foreign = new ActivationFreeze(HistorySpecimen.Grant(other, 7), HistorySpecimen.Activation(_binding, "meaning-a", 7), Cut(30));
            Assert.Equal(ActivationCommitStatus.StaleAuthority, committer.Freeze(foreign, CancellationToken.None).Status);
            Assert.Equal(1, _store.Commits);
        }

        [Fact]
        public void Freeze_AnswersUnavailable_AndCommitsNothing_WhenHeadIsUnreadable()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ReadAnswer = HistoryHeadStatus.Corrupt;
            Assert.Equal(ActivationCommitStatus.Unavailable, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(0, _store.Commits);
        }

        // [Constraint] size admission comes before encoding: a delta over the admitted body bound is refused with
        //   nothing submitted; one within it commits.
        [Fact]
        public void Freeze_RefusesDeltaOverTheAdmittedBound_BeforeAnythingIsSubmitted()
        {
            HistoryCommitter committer = NewCommitter();
            ActivationSnapshot plain = HistorySpecimen.Activation(_binding, "meaning-a", 7);
            var huge = new ActivationSnapshot(_binding, new string('i', (int)TestCommitBytes / 2), plain.ExternalReferences, plain.Settings, plain.Policy, plain.Deadline, plain.Activated, 0, plain.MeaningDigest, plain.LiveEpoch);
            Assert.Equal(ActivationCommitStatus.Unavailable, committer.Freeze(new ActivationFreeze(HistorySpecimen.Grant(_binding, 7), huge, Cut(30)), CancellationToken.None).Status);
            Assert.Equal(0, _store.Commits);
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
        }

        // [Constraint] the writer reuses its own fold only under the same grant at the same durable head; a new tenure
        //   or a head changed behind it folds again, and a reader always traverses the durable region.
        [Fact]
        public void WriterMemory_IsScopedToGrantAndHead_AndNeverAnswersReaders()
        {
            HistoryCommitter committer = NewCommitter();
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            int traversals = _store.ChunkReads;
            Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(traversals, _store.ChunkReads);
            Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(Freeze(_binding, "meaning-a", 30, epoch: 8), CancellationToken.None).Status);
            Assert.Equal(traversals + 1, _store.ChunkReads);
            Read(committer, 0, "");
            Read(committer, 0, "");
            Assert.Equal(traversals + 3, _store.ChunkReads);

            HistoryHead replaced;
            byte[] log = HistorySpecimen.Chain(_binding, new[] { HistorySpecimen.ActivationDelta(_binding, "meaning-z") }, out replaced);
            _store.Replace(_binding, replaced, log);
            ActivationCommitAnswer after = committer.Freeze(Freeze(_binding, "meaning-a", 30, epoch: 8), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Conflict, after.Status);
            Assert.Equal("meaning-z", after.Existing.MeaningDigest);
        }

        [Fact]
        public void WriterHeads_EvictIdleSlotsWithAmpleBytes_WithoutLosingUnsettledPublicationProofs()
        {
            var limits = new HistoryMemoryLimits(HistoryReadBudgets.Small().Read, 64, 2, 1024 * 1024,
                16 * 1024 * 1024, 64 * 1024 * 1024);
            var committer = new HistoryCommitter(null, null, null, _store, _clock, TestCommitBytes, limits);
            ExecutionBinding first = HistorySpecimen.Binding("C:\\history-root", "slot-first");
            ExecutionBinding second = HistorySpecimen.Binding("C:\\history-root", "slot-second");
            ExecutionBinding third = HistorySpecimen.Binding("C:\\history-root", "slot-third");
            foreach (ExecutionBinding binding in new[] { first, second })
            {
                _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, true);
                Assert.Equal(ActivationCommitStatus.Uncertain, committer.Freeze(Freeze(binding, "meaning-a", 30), CancellationToken.None).Status);
                // A different grant may read the fact but cannot consume the original uncertain receipt.
                Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(Freeze(binding, "meaning-a", 30, epoch: 8), CancellationToken.None).Status);
            }
            HistoryHead thirdHead;
            byte[] thirdLog = HistorySpecimen.Chain(third, new[] { HistorySpecimen.ActivationDelta(third, "meaning-third") }, out thirdHead);
            _store.Replace(third, thirdHead, thirdLog);

            ActivationCommitAnswer admitted = committer.Freeze(Freeze(third, "meaning-third", 30), CancellationToken.None);
            Assert.Equal(ActivationCommitStatus.Existing, admitted.Status);
            Assert.Equal("meaning-third", admitted.Existing.MeaningDigest);
            foreach (ExecutionBinding binding in new[] { first, second })
            {
                Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(binding, "meaning-a", 30), CancellationToken.None).Status);
                Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(Freeze(binding, "meaning-a", 30), CancellationToken.None).Status);
            }
            Assert.Equal(2, _store.Commits);
        }

        [Fact]
        public void WriterHeads_KeepBusySlots_ThenAdmitAnotherBindingAfterTheFoldsReturn()
        {
            var limits = new HistoryMemoryLimits(HistoryReadBudgets.Small().Read, 64, 2, 1024 * 1024,
                16 * 1024 * 1024, 64 * 1024 * 1024);
            var committer = new HistoryCommitter(null, null, null, _store, _clock, TestCommitBytes, limits);
            ExecutionBinding first = HistorySpecimen.Binding("C:\\history-root", "busy-first");
            ExecutionBinding second = HistorySpecimen.Binding("C:\\history-root", "busy-second");
            ExecutionBinding third = HistorySpecimen.Binding("C:\\history-root", "busy-third");
            foreach (ExecutionBinding binding in new[] { first, second, third })
            {
                HistoryHead head;
                byte[] log = HistorySpecimen.Chain(binding, new[] { HistorySpecimen.ActivationDelta(binding, "meaning-a") }, out head);
                _store.Replace(binding, head, log);
            }
            using (var entered = new CountdownEvent(2))
            using (var release = new ManualResetEventSlim(false))
            {
                Held(() =>
                {
                    try
                    {
                        int reads = 0;
                        _store.DuringFrameRead = () =>
                        {
                            if (Interlocked.Increment(ref reads) <= 2) entered.Signal();
                            if (!release.Wait(Watchdog)) throw new TimeoutException("held history folds were not released");
                        };
                        Task<ActivationCommitAnswer> a = Start(() => committer.Freeze(Freeze(first, "meaning-a", 30), CancellationToken.None));
                        Task<ActivationCommitAnswer> b = Start(() => committer.Freeze(Freeze(second, "meaning-a", 30), CancellationToken.None));
                        Assert.True(entered.Wait(Watchdog), "both actual folds must hold their slots");
                        Assert.Equal(ActivationCommitStatus.Unavailable, committer.Freeze(Freeze(third, "meaning-a", 30), CancellationToken.None).Status);
                        Assert.Equal(0, _store.Commits);
                        release.Set();
                        Assert.True(a.Wait(Watchdog));
                        Assert.True(b.Wait(Watchdog));
                        Assert.Equal(ActivationCommitStatus.Existing, a.Result.Status);
                        Assert.Equal(ActivationCommitStatus.Existing, b.Result.Status);
                        _store.DuringFrameRead = null;
                        Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(Freeze(third, "meaning-a", 30), CancellationToken.None).Status);
                        Assert.Equal(0, _store.Commits);
                    }
                    finally
                    {
                        _store.DuringFrameRead = null;
                        release.Set();
                    }
                });
            }
        }

        [Fact]
        public void ReadExecution_AnswersPinnedRecordMissing_AndTypedRefusals_NeverAnInventedRecord()
        {
            HistoryCommitter committer = NewCommitter();
            Assert.Equal(ReadExecutionStatus.ExecutionAbsent, Read(committer, 0, "").Status);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, Read(committer, 1, "").Unavailable);
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, Read(committer, 2, "").Unavailable);
            ReadExecutionResult terminal = Read(committer, 1, "terminal-1");
            Assert.Equal(ReadExecutionStatus.Unavailable, terminal.Status);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, terminal.Unavailable);
            Assert.Null(terminal.Page);

            _store.ReadAnswer = HistoryHeadStatus.Corrupt;
            Assert.Equal(RefusalExplanation.Corrupt, Read(committer, 0, "").Refusal);
            _store.ReadAnswer = HistoryHeadStatus.Incompatible;
            Assert.Equal(RefusalExplanation.IncompatibleFormat, Read(committer, 0, "").Refusal);
            _store.ReadAnswer = HistoryHeadStatus.Unavailable;
            ReadExecutionResult unavailable = Read(committer, 0, "");
            Assert.Equal(ReadExecutionStatus.Unavailable, unavailable.Status);
            Assert.Equal(ReadUnavailableReason.Storage, unavailable.Unavailable);
        }

        // [Constraint] a head whose committed region does not fold to exactly that head is Corrupt for readers and
        //   writers alike, and nothing is written.
        [Fact]
        public void ReadAndFreeze_RefuseCorrupt_WhenCommittedRegionDoesNotMatchTheHead()
        {
            HistoryCommitter committer = NewCommitter();
            HistoryHead head;
            byte[] log = HistorySpecimen.Chain(_binding, new[] { HistorySpecimen.ActivationDelta(_binding, "meaning-a") }, out head);
            _store.Replace(_binding, new HistoryHead(1, head.EndOffset, new string('f', 64)), log);
            Assert.Equal(RefusalExplanation.Corrupt, Read(committer, 0, "").Refusal);
            Assert.Equal(ActivationCommitStatus.Unavailable, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(0, _store.Commits);
        }

        // [Constraint] 248 case 4 (unit simulation over the held store): a failed read-back is not a settlement. After
        //   an unestablished freeze that did land, a retry whose head read fails answers Unavailable and must keep this
        //   process's only own-settlement provenance, so the next healthy exact retry still settles it once
        //   (Committed), then Existing, with no further commit.
        [Fact]
        public void Freeze_KeepsTheOwnSettlement_ThroughAFailedReadBack_AndSettlesOnceWhenHealthy()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, true);
            Assert.Equal(ActivationCommitStatus.Uncertain, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            _store.ReadAnswer = HistoryHeadStatus.Unavailable;
            Assert.Equal(ActivationCommitStatus.Unavailable, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            _store.ReadAnswer = null;
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(1, _store.Commits);
        }

        // [Constraint] 248 case 5 (unit simulation, controlled delivery): the own settlement is decided at the retry's
        //   original cut after its load. The cut lapsing while the head read is in progress answers Expired, never the
        //   settled Committed, and keeps the provenance; the next healthy exact retry settles once.
        [Fact]
        public void Freeze_DecidesTheOwnSettlementAtTheOriginalCut_WhenItLapsesDuringTheReadBack()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, true);
            Assert.Equal(ActivationCommitStatus.Uncertain, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            _store.DuringHeadRead = () => _clock.Advance(TimeSpan.FromSeconds(31));
            Assert.Equal(ActivationCommitStatus.Expired, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            _store.DuringHeadRead = null;
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(1, _store.Commits);
        }

        // [Constraint] 248 case 5, withdrawal (unit simulation): the call withdrawn while its head read is in progress
        //   answers Cancelled, never the settled Committed, and keeps the provenance for the next healthy exact retry.
        [Fact]
        public void Freeze_DecidesTheOwnSettlementWithTheOriginalCancellation_WhenWithdrawnDuringTheReadBack()
        {
            HistoryCommitter committer = NewCommitter();
            _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, true);
            Assert.Equal(ActivationCommitStatus.Uncertain, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            using (var withdrawal = new CancellationTokenSource())
            {
                _store.DuringHeadRead = () => withdrawal.Cancel();
                Assert.Equal(ActivationCommitStatus.Cancelled, committer.Freeze(Freeze(_binding, "meaning-a", 30), withdrawal.Token).Status);
            }
            _store.DuringHeadRead = null;
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(1, _store.Commits);
        }

        // [Constraint] ExecutionBinding declares ids that differ only in ASCII letter case to be one execution: reads
        //   and retries under an alias spelling find the committed fact and add none, from a fresh committer too; the
        //   activation id stays exact.
        [Fact]
        public void ReadAndFreeze_UnderAnAliasSpelling_FindTheCommittedActivation_AndWriteNoSecondFact()
        {
            HistoryCommitter committer = NewCommitter();
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            var alias = new ExecutionBinding(_binding.Root, "EXEC-1", _binding.ActivationId);
            var otherActivation = new ExecutionBinding(_binding.Root, "EXEC-1", _binding.ActivationId.ToUpperInvariant());

            foreach (HistoryCommitter reader in new[] { committer, NewCommitter() })
            {
                ReadExecutionResult read = reader.ReadExecution(new ReadExecutionRequest(alias, null, ExecutionReadSelection.ForSummary(), HistoryReadBudgets.Page(), HistoryReadBudgets.Work(), null, Cut(30)), CancellationToken.None);
                Assert.Equal(ReadExecutionStatus.Ready, read.Status);
                Assert.Equal("exec-1", read.Page.Summary.Activation.Binding.ExecutionId);
                Assert.Equal(ActivationCommitStatus.Existing, reader.Freeze(new ActivationFreeze(HistorySpecimen.Grant(alias, 7), HistorySpecimen.Activation(alias, "meaning-a", 7), Cut(30)), CancellationToken.None).Status);
            }
            Assert.Equal(1, _store.Commits);
            Assert.NotEqual(ReadExecutionStatus.Ready, committer.ReadExecution(new ReadExecutionRequest(otherActivation, null, ExecutionReadSelection.ForSummary(), HistoryReadBudgets.Page(), HistoryReadBudgets.Work(), null, Cut(30)), CancellationToken.None).Status);
            Assert.NotEqual(ActivationCommitStatus.Existing, committer.Freeze(new ActivationFreeze(HistorySpecimen.Grant(otherActivation, 7), HistorySpecimen.Activation(otherActivation, "meaning-a", 7), Cut(30)), CancellationToken.None).Status);
            Assert.Equal(1, _store.Commits);
        }

        // [Constraint] the alias spelling shares the execution's gate. The second freeze is proved parked in the gate's
        //   wait loop before the clock moves: it keeps re-reading the polling clock while it neither completes nor
        //   reads the head, so a late-scheduled task, or one behind its own gate, cannot pass for a gate wait. Only
        //   then does the cut lapse, and it answers Expired without having read anything.
        [Fact]
        public void Freeze_UnderAnAliasSpelling_WaitsBehindTheSameExecutionGate()
        {
            var clock = new PollingClock();
            HistoryCommitter committer = new HistoryCommitter(null, null, null, _store, clock, TestCommitBytes, HistoryReadBudgets.Small());
            var alias = new ExecutionBinding(_binding.Root, "Exec-1", _binding.ActivationId);
            Task<ActivationCommitAnswer> first = null;
            Held(() =>
            {
                _store.HoldNext();
                var held = new ActivationFreeze(HistorySpecimen.Grant(_binding, 7), HistorySpecimen.Activation(_binding, "meaning-a", 7), new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30)));
                first = Start(() => committer.Freeze(held, CancellationToken.None));
                Assert.True(_store.Entered(Watchdog), "the commit was never reached");
                int reads = _store.HeadReads;
                long before = clock.Readings;
                var second = new ActivationFreeze(HistorySpecimen.Grant(alias, 7), HistorySpecimen.Activation(alias, "meaning-a", 7), new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(5)));
                Task<ActivationCommitAnswer> waiting = Start(() => committer.Freeze(second, CancellationToken.None));

                Assert.True(SpinWait.SpinUntil(() => waiting.IsCompleted || clock.Readings >= before + 6, Watchdog), "the second freeze never polled the gate");
                Assert.False(waiting.IsCompleted, "the alias spelling must wait behind the same execution's gate");
                Assert.Equal(reads, _store.HeadReads);
                clock.Advance(TimeSpan.FromSeconds(10));
                Assert.True(waiting.Wait(Watchdog), "the waiting freeze did not answer at its cut");
                Assert.Equal(ActivationCommitStatus.Expired, waiting.Result.Status);
                Assert.Equal(reads, _store.HeadReads);
            });
            Assert.Equal(ActivationCommitStatus.Committed, first.Result.Status);
        }

        // [Constraint] the representative failed-arrangement control: an arrangement that fails after its commit is
        //   held, while an independent execution still commits, is released and drained, so its task completes and the
        //   injected failure is the one reported; an unfinished or faulted task is reported beside it, and with a clean
        //   body it fails the case.
        [Fact]
        public void HeldArrangement_ReleasesAndDrainsOnAFailedExit_KeepsThePrimaryFailure_AndReportsIncompleteCleanup()
        {
            HistoryCommitter committer = NewCommitter();
            ExecutionBinding other = HistorySpecimen.Binding("C:\\history-root", "exec-2");
            var injected = new InvalidOperationException("injected arrangement failure");
            Task<ActivationCommitAnswer> first = null;

            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => Held(() =>
            {
                _store.HoldNext();
                first = Start(() => committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None));
                Assert.True(_store.Entered(Watchdog), "the commit was never reached");
                Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(other, "meaning-o", 30), CancellationToken.None).Status);
                throw injected;
            }));
            Assert.Same(injected, thrown);
            Assert.True(first.IsCompleted);
            Assert.Equal(ActivationCommitStatus.Committed, first.Result.Status);
            Assert.Equal(2, _store.Commits);

            var never = new TaskCompletionSource<int>();
            AggregateException reported = Assert.Throws<AggregateException>(() => Held(() =>
            {
                _started.Add(never.Task);
                _started.Add(Task.FromException(new FormatException("injected fault")));
                throw injected;
            }, TimeSpan.FromMilliseconds(200)));
            Assert.Same(injected, reported.InnerException);
            Assert.Contains("did not complete", reported.Message);
            Assert.Contains("injected fault", reported.Message);

            _started.Add(never.Task);
            InvalidOperationException unfinished = Assert.Throws<InvalidOperationException>(() => Held(() => { }, TimeSpan.FromMilliseconds(200)));
            Assert.Contains("did not complete", unfinished.Message);
        }

        // [Constraint] the writer's unsettled commit is one slot per execution: an Uncertain freeze retried under an
        //   alias spelling settles that commit (Committed, one store commit), not a second one.
        [Fact]
        public void Freeze_UnderAnAliasSpelling_SettlesTheUnsettledCommitOfTheSameExecution()
        {
            HistoryCommitter committer = NewCommitter();
            var alias = new ExecutionBinding(_binding.Root, "EXEC-1", _binding.ActivationId);
            _store.ScriptNext(HistoryCommitStatus.EndedUnestablished, true);
            Assert.Equal(ActivationCommitStatus.Uncertain, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(alias, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(1, _store.Commits);
        }

        // [Constraint] the writer's own head memory is one entry per execution: after a commit, an alias spelling of
        //   the same execution answers from that memory and reads no chunk.
        [Fact]
        public void Freeze_UnderAnAliasSpelling_UsesTheWritersHeadMemory_AndTraversesNoChunk()
        {
            HistoryCommitter committer = NewCommitter();
            var alias = new ExecutionBinding(_binding.Root, "EXEC-1", _binding.ActivationId);
            Assert.Equal(ActivationCommitStatus.Committed, committer.Freeze(Freeze(_binding, "meaning-a", 30), CancellationToken.None).Status);
            int traversals = _store.ChunkReads;
            Assert.Equal(ActivationCommitStatus.Existing, committer.Freeze(Freeze(alias, "meaning-a", 30), CancellationToken.None).Status);
            Assert.Equal(traversals, _store.ChunkReads);
        }

        // [Constraint] a grant whose activation id differs from the binding's only in case is another activation's
        //   grant: StaleAuthority, nothing committed.
        [Fact]
        public void Freeze_AnswersStaleAuthority_ForAGrantWhoseActivationIdDiffersOnlyInCase()
        {
            HistoryCommitter committer = NewCommitter();
            var otherActivation = new ExecutionBinding(_binding.Root, _binding.ExecutionId, _binding.ActivationId.ToUpperInvariant());
            var freeze = new ActivationFreeze(HistorySpecimen.Grant(otherActivation, 7), HistorySpecimen.Activation(_binding, "meaning-a", 7), Cut(30));
            Assert.Equal(ActivationCommitStatus.StaleAuthority, committer.Freeze(freeze, CancellationToken.None).Status);
            Assert.Equal(0, _store.Commits);
        }

        // [Constraint] CommandOutcome is the committed fact projected: the stored Reference (same object, nothing
        //   rebuilt) and Uncertainty unchanged; EndedSession is the exact session of a Completed Succeeded EndSession
        //   whose answer named one, never for another intent, a failed or unobservable end, or one still unfinished.
        [Fact]
        public void Outcomes_CarryEndedSessionOnlyForASucceededCompletedEndSession()
        {
            var main2 = new ObservedSession("main", 2);
            ImmutableArray<CommandFact> lines = ImmutableArray.Create(
                Line(1, CommandIntent.EndSession, CommandStage.Completed, ObjectiveResultKind.Succeeded, main2),
                Line(2, CommandIntent.EndSession, CommandStage.Completed, ObjectiveResultKind.Succeeded, null),
                Line(3, CommandIntent.EndSession, CommandStage.Completed, ObjectiveResultKind.Failed, new ObservedSession("main", 3)),
                Line(4, CommandIntent.EndSession, CommandStage.Issued, null, null),
                Line(5, CommandIntent.EndSession, CommandStage.Completed, ObjectiveResultKind.Unobservable, main2),
                Line(6, CommandIntent.Navigate, CommandStage.Completed, ObjectiveResultKind.Succeeded, main2),
                Line(7, CommandIntent.EstablishSession, CommandStage.Completed, ObjectiveResultKind.Succeeded, main2),
                Line(8, CommandIntent.VerifyProperty, CommandStage.Uncertain, null, null, UncertaintyKind.ProviderLost),
                Line(9, CommandIntent.Navigate, CommandStage.Uncertain, null, null, UncertaintyKind.DeliveryUnconfirmed));
            var record = new HistoryRecord(_binding, 9, HistorySpecimen.Activation(_binding, "meaning-a", 7), lines, 7, ImmutableArray<LifecycleFact>.Empty, null, null);

            CommandOutcome[] outcomes = new CommandOutcome[lines.Length];
            for (int i = 0; i < lines.Length; i++) outcomes[i] = HistoryRevision.Outcome(lines[i]);

            Assert.Equal(9, outcomes.Length);
            Assert.Same(main2, outcomes[0].EndedSession);
            for (int i = 1; i < outcomes.Length; i++) Assert.Null(outcomes[i].EndedSession);
            for (int i = 0; i < outcomes.Length; i++)
            {
                Assert.Same(lines[i].Admission.Reference, outcomes[i].Reference);
                Assert.Equal(lines[i].Uncertainty, outcomes[i].Uncertainty);
            }
            Assert.Equal(UncertaintyKind.ProviderLost, outcomes[7].Uncertainty);
        }

        // [Constraint] CommandOutcome.ResultKind is the stored result's kind and absent without one. An Admitted,
        //   Issued or Uncertain line projects null, never an invented Succeeded; each Completed kind keeps its own;
        //   Stage and Uncertainty stay the stored ones.
        [Fact]
        public void Outcomes_CarryTheStoredResultKind_AndNoneForALineWithoutAResult()
        {
            ImmutableArray<CommandFact> lines = ImmutableArray.Create(
                Line(1, CommandIntent.Navigate, CommandStage.Admitted, null, null),
                Line(2, CommandIntent.Navigate, CommandStage.Issued, null, null),
                Line(3, CommandIntent.Navigate, CommandStage.Uncertain, null, null, UncertaintyKind.DeliveryUnconfirmed),
                Line(4, CommandIntent.Navigate, CommandStage.Completed, ObjectiveResultKind.Succeeded, null),
                Line(5, CommandIntent.Navigate, CommandStage.Completed, ObjectiveResultKind.Failed, null),
                Line(6, CommandIntent.Navigate, CommandStage.Completed, ObjectiveResultKind.WaitExpired, null),
                Line(7, CommandIntent.VerifyProperty, CommandStage.Completed, ObjectiveResultKind.Unobservable, null));
            var record = new HistoryRecord(_binding, 7, HistorySpecimen.Activation(_binding, "meaning-a", 7), lines, 7, ImmutableArray<LifecycleFact>.Empty, null, null);

            CommandOutcome[] outcomes = new CommandOutcome[lines.Length];
            for (int i = 0; i < lines.Length; i++) outcomes[i] = HistoryRevision.Outcome(lines[i]);

            var expected = new ObjectiveResultKind?[] { null, null, null, ObjectiveResultKind.Succeeded, ObjectiveResultKind.Failed, ObjectiveResultKind.WaitExpired, ObjectiveResultKind.Unobservable };
            Assert.Equal(expected.Length, outcomes.Length);
            for (int i = 0; i < outcomes.Length; i++)
            {
                Assert.Equal(expected[i], outcomes[i].ResultKind);
                Assert.Equal(lines[i].Stage, outcomes[i].Stage);
                Assert.Equal(lines[i].Uncertainty, outcomes[i].Uncertainty);
            }
        }

        private CommandFact Line(long sequence, CommandIntent intent, CommandStage stage, ObjectiveResultKind? kind, ObservedSession session, UncertaintyKind uncertainty = UncertaintyKind.None)
        {
            var meaning = new ProtectedCommandMeaning("line-" + sequence, (int)sequence, intent, "cmd", "target", "group", "main", "digest", WaitIntent.NotAWait, "page", ImmutableArray<string>.Empty, "", TimeSpan.FromSeconds(10), "default", intent == CommandIntent.VerifyCollection ? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "", ImmutableArray.Create("Column")) : intent == CommandIntent.WaitCondition ? new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty) : intent == CommandIntent.VerifyProperty ? new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty) : BrowserReadSelection.None);
            ObjectiveResult result = kind == null ? null : new ObjectiveResult(kind.Value, new CommandObservations("code", ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotApplicable, ImmutableArray<ResultPoll>.Empty, session, null, true, true, TimeSpan.Zero, HistorySpecimen.Time(6)));
            var admission = new CommandAdmission(new CommandReference(_binding.ExecutionId, "adm-" + sequence, sequence), meaning, EffectiveClassification.Blocking, HistorySpecimen.Time(8), sequence);
            return new CommandFact(admission, stage, null, result, uncertainty, null, ContinuationKind.Continue, 0, sequence);
        }
    }
}
