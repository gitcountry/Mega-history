// ◆ Unit cases for the bounded final wait over scripted record reads and readiness, and the real poll pause on a
//   stepping clock: exits and their precedence, polling progress, the cut, withdrawal and refusals.
using System;
using System.Runtime.ExceptionServices;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Waits_ForFinalReadiness
{
    public sealed class Waits_ForFinalReadinessUnitTest
    {
        private static readonly ReviewReadLimits Limits = new ReviewReadLimits(2, 16000000, 128, 1048576,
            8000000, 7, 65536, 65536, 65536, 65536, 262144);
        // [Constraint] pure read-binding guard only, not admission of a durable non-ASCII execution id.
        [Fact]
        public void FinalWaitBinding_KeepsAsciiAliases_WithoutUnicodeRootOrActivationCaseWidening()
        {
            var root = new StorageRoot("root-key");
            var key = new ExecutionBinding(root, "exec-k", "activation");
            Assert.True(BoundedFinalWait.SameBinding(key, new ExecutionBinding(root, "EXEC-K", "activation")));
            Assert.False(BoundedFinalWait.SameBinding(key, new ExecutionBinding(root, "exec-\u212A", "activation")));
            Assert.False(BoundedFinalWait.SameBinding(key, new ExecutionBinding(new StorageRoot("ROOT-KEY"),
                "exec-k", "activation")));
            Assert.False(BoundedFinalWait.SameBinding(key, new ExecutionBinding(root, "exec-k", "ACTIVATION")));
        }

        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private static readonly ExecutionBinding A = RecordAnswers.Binding("exec-a1", "act-a");
        private static readonly ExecutionBinding B = RecordAnswers.Binding("exec-b2", "act-b");
        private static readonly ExecutionBinding C = RecordAnswers.Binding("exec-c3", "act-c");

        private readonly SteppingClock _clock = new SteppingClock();
        private readonly ScriptedRecordReads _reads;

        public Waits_ForFinalReadinessUnitTest()
        {
            _reads = new ScriptedRecordReads(_clock);
        }

        [Fact]
        public void WaitForFinalization_TooSmallDeclaredProfileReadsNothing_AndASufficientProfileKeepsTheSameSelection()
        {
            _reads.Script(A, RecordAnswers.Published(A));
            var small = new ReviewReadLimits(1, 1024, 128, 1048576, 8000000, 7,
                65536, 65536, 65536, 65536, 262144);
            var request = new FinalWaitRequest(ImmutableArray.Create(A), Seconds(10), Seconds(1));
            FinalWaitAnswer pressure = UnitFactory.Create(_reads, _reads, _clock, small)
                .WaitForFinalization(request, CancellationToken.None);
            Assert.Equal(FinalWaitExit.InvalidOrReportFailure, pressure.Exit);
            Assert.Empty(pressure.Readiness);
            AssertNothingReadOrWaited();
            FinalWaitAnswer healthy = Wait(request, CancellationToken.None);
            Assert.Equal(FinalWaitExit.Ready, healthy.Exit);
            Assert.Equal(ReadinessKind.Published, Assert.Single(healthy.Readiness).Kind);
        }

        private FinalWaitAnswer Wait(TimeSpan budget, TimeSpan poll, params ExecutionBinding[] selection)
        {
            return Wait(new FinalWaitRequest(ImmutableArray.Create(selection), budget, poll), CancellationToken.None);
        }

        private FinalWaitAnswer Wait(FinalWaitRequest request, CancellationToken cancellation)
        {
            IFinalWait wait = UnitFactory.Create(_reads, _reads, _clock, Limits);
            return wait.WaitForFinalization(request, cancellation);
        }

        private static TimeSpan Seconds(double seconds)
        {
            return TimeSpan.FromSeconds(seconds);
        }

        private static void AssertOnePerSelected(int selected, FinalWaitAnswer answer)
        {
            Assert.False(answer.Readiness.IsDefault);
            Assert.Equal(selected, answer.Readiness.Length);
            foreach (Readiness readiness in answer.Readiness)
                Assert.NotNull(readiness);
        }

        private static void AssertUnobserved(Readiness readiness)
        {
            Assert.Equal(ReadinessKind.Unavailable, readiness.Kind);
            Assert.Equal(ReadinessUnavailable.ReadFailed, readiness.Unavailable);
            Assert.False(string.IsNullOrEmpty(readiness.UnavailableWhat));
        }

        private void AssertNothingReadOrWaited()
        {
            Assert.Empty(_reads.Calls);
            Assert.Empty(_clock.Armed);
            Assert.Equal(TimeSpan.Zero, _clock.Elapsed);
        }


        [Fact]
        public void WaitForFinalization_AnswersReady_WithNothingReadOrWaited_WhenTheSelectionIsEmpty()
        {
            FinalWaitAnswer answer = Wait(Seconds(600), Seconds(1));

            Assert.Equal(FinalWaitExit.Ready, answer.Exit);
            AssertOnePerSelected(0, answer);
            AssertNothingReadOrWaited();
        }

        [Fact]
        public void WaitForFinalization_AnswersReady_AfterOneRoundWithoutWaiting_WhenEverySelectedExecutionIsPublished()
        {
            _reads.Script(A, RecordAnswers.Published(A));
            _reads.Script(B, RecordAnswers.Published(B));

            FinalWaitAnswer answer = Wait(Seconds(600), Seconds(1), A, B);

            Assert.Equal(FinalWaitExit.Ready, answer.Exit);
            AssertOnePerSelected(2, answer);
            Assert.Equal(ReadinessKind.Published, answer.Readiness[0].Kind);
            Assert.Equal(ReadinessKind.Published, answer.Readiness[1].Kind);
            Assert.Empty(_clock.Armed);
            Assert.Equal(1, _reads.Count("readiness", A.ExecutionId));
            Assert.Equal(1, _reads.Count("readiness", B.ExecutionId));
        }

        // [Constraint] healthy progress: the wait keeps polling at its interval until the last execution publishes,
        //   then answers 0 at once; A settled first and its later reads would fail, so re-reading it would degrade the
        //   answer to 3; each binding's catalog membership is established once.
        [Fact]
        public void WaitForFinalization_PollsAtTheInterval_UntilTheLastExecutionPublishes_WithoutRereadingSettledOnes()
        {
            _reads.Script(A, RecordAnswers.Published(A), RecordAnswers.Unreadable(A));
            _reads.Script(B, RecordAnswers.Running(B), RecordAnswers.PendingWork(B), RecordAnswers.PendingWork(B), RecordAnswers.Published(B));

            FinalWaitAnswer answer = Wait(Seconds(600), Seconds(2), A, B);

            Assert.Equal(FinalWaitExit.Ready, answer.Exit);
            AssertOnePerSelected(2, answer);
            Assert.Equal(ReadinessKind.Published, answer.Readiness[0].Kind);
            Assert.Equal(ReadinessKind.Published, answer.Readiness[1].Kind);
            Assert.Equal(new[] { Seconds(2), Seconds(2), Seconds(2) }, _clock.Armed);
            Assert.Equal(Seconds(6), _clock.Elapsed);
            Assert.Equal(1, _reads.Count("readiness", A.ExecutionId));
            Assert.Equal(4, _reads.Count("readiness", B.ExecutionId));
            Assert.Equal(1, _reads.Count("catalog", A.ExecutionId));
            Assert.Equal(1, _reads.Count("catalog", B.ExecutionId));
        }

        // [Constraint] work still pending at the budget: the wait returns at the budget (the last pause is only the
        //   remainder), answers 3 and reports the pending work unchanged; every read carries the one cut stamped at
        //   entry and none is made at or after it.
        [Fact]
        public void WaitForFinalization_AnswersDeadlineUnresolved_AtTheBudget_WithThePendingWorkReportedUnchanged()
        {
            _reads.Script(A, RecordAnswers.PendingWork(A));

            FinalWaitAnswer answer = Wait(Seconds(10), Seconds(3), A);

            Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
            AssertOnePerSelected(1, answer);
            Assert.Equal(ReadinessKind.TerminalPendingWork, answer.Readiness[0].Kind);
            Assert.Equal(new[] { PendingWorkReason.SealOwed, PendingWorkReason.PublishOwed }, answer.Readiness[0].Pending);
            Assert.Equal(new[] { Seconds(3), Seconds(3), Seconds(3), Seconds(1) }, _clock.Armed);
            Assert.Equal(Seconds(10), _clock.Elapsed);
            Assert.Equal(4, _reads.Count("readiness", A.ExecutionId));
            foreach (ReadCall call in _reads.Calls)
            {
                Assert.True(call.At < Seconds(10), call.Read + " read at " + call.At + ", at or after the cut");
                Assert.Equal(0, call.Cut.EntryTimestamp);
                Assert.Equal(Seconds(10), call.Cut.Bound);
            }
        }

        [Fact]
        public void WaitForFinalization_AnswersTerminalFailed_WithoutWaiting_WhenEveryExecutionSettledAndOneFinalizationFailed()
        {
            _reads.Script(A, RecordAnswers.Published(A));
            _reads.Script(B, RecordAnswers.FinalizationFailed(B));

            FinalWaitAnswer answer = Wait(Seconds(600), Seconds(1), A, B);

            Assert.Equal(FinalWaitExit.TerminalFailedOrIncomplete, answer.Exit);
            AssertOnePerSelected(2, answer);
            Assert.Equal(ReadinessKind.Published, answer.Readiness[0].Kind);
            Assert.Equal(ReadinessKind.FinalizationFailed, answer.Readiness[1].Kind);
            Assert.Equal(PublicationFailureReason.SourcePayloadMismatch, answer.Readiness[1].Failure.Reason);
            Assert.Empty(_clock.Armed);
        }

        // [Constraint] a failed finalization outranks unresolved work (1 before 3), but the wait still runs until every
        //   selected execution settles or the budget ends, and reports the other's latest readiness.
        [Fact]
        public void WaitForFinalization_WaitsOutTheBudgetAndAnswersTerminalFailed_WhenOneFailedAndAnotherStaysRunning()
        {
            _reads.Script(A, RecordAnswers.FinalizationFailed(A));
            _reads.Script(B, RecordAnswers.Running(B));

            FinalWaitAnswer answer = Wait(Seconds(4), Seconds(1), A, B);

            Assert.Equal(FinalWaitExit.TerminalFailedOrIncomplete, answer.Exit);
            AssertOnePerSelected(2, answer);
            Assert.Equal(ReadinessKind.FinalizationFailed, answer.Readiness[0].Kind);
            Assert.Equal(ReadinessKind.Running, answer.Readiness[1].Kind);
            Assert.Equal(Seconds(4), _clock.Elapsed);
            Assert.Equal(1, _reads.Count("readiness", A.ExecutionId));
            Assert.Equal(4, _reads.Count("readiness", B.ExecutionId));
        }

        // [Constraint] an absent activation, a write in progress and a failed read are unresolved at the budget: 3,
        //   never 1 and never 0, each with its own readiness.
        [Fact]
        public void WaitForFinalization_AnswersDeadlineUnresolved_NeverTerminalFailed_ForAbsentActivationChangingOrUnreadable()
        {
            _reads.Script(A, RecordAnswers.ActivationAbsent(A));
            _reads.Script(B, RecordAnswers.HistoryChanging(B));
            _reads.Script(C, RecordAnswers.Unreadable(C));

            FinalWaitAnswer answer = Wait(Seconds(2), Seconds(1), A, B, C);

            Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
            AssertOnePerSelected(3, answer);
            Assert.Equal(ReadinessKind.ActivationAbsent, answer.Readiness[0].Kind);
            Assert.Equal(ReadinessKind.Unavailable, answer.Readiness[1].Kind);
            Assert.Equal(ReadinessUnavailable.Changing, answer.Readiness[1].Unavailable);
            Assert.Equal(ReadinessKind.Unavailable, answer.Readiness[2].Kind);
            Assert.Equal(ReadinessUnavailable.ReadFailed, answer.Readiness[2].Unavailable);
            Assert.Equal(Seconds(2), _clock.Elapsed);
        }


        // [Constraint] the catalog lists exec-b2 only under another activation, so the selected binding is not
        //   indexed: NotIndexed, exit 2 ahead of a FinalizationFailed and a Running execution, after the one round (no
        //   wait), and no record read is made for it.
        [Fact]
        public void WaitForFinalization_AnswersInvalidAfterOneRound_WhenACompleteCleanTraversalDoesNotListTheBinding()
        {
            ExecutionBinding otherActivation = RecordAnswers.Binding("exec-b2", "act-other");
            _reads.Script(A, RecordAnswers.Running(A));
            _reads.Script(B, RecordAnswers.Published(B));
            _reads.Script(C, RecordAnswers.FinalizationFailed(C));

            FinalWaitAnswer answer = Wait(Seconds(600), Seconds(1), A, otherActivation, C);

            Assert.Equal(FinalWaitExit.InvalidOrReportFailure, answer.Exit);
            AssertOnePerSelected(3, answer);
            Assert.Equal(ReadinessKind.Running, answer.Readiness[0].Kind);
            Assert.Equal(ReadinessKind.NotIndexed, answer.Readiness[1].Kind);
            Assert.Equal(ReadinessUnavailable.None, answer.Readiness[1].Unavailable);
            Assert.Equal(ReadinessKind.FinalizationFailed, answer.Readiness[2].Kind);
            Assert.Empty(_clock.Armed);
            Assert.Equal(1, _reads.Count("catalog", "exec-b2"));
            Assert.Equal(0, _reads.Count("readiness", "exec-b2"));
        }

        // [Constraint] exactly permitted: ids differing only in letter case are one execution, so this binding is
        //   listed.
        [Fact]
        public void WaitForFinalization_TreatsTheBindingAsListed_WhenTheCatalogIdDiffersOnlyInLetterCase()
        {
            _reads.Script(A, RecordAnswers.Published(A));

            FinalWaitAnswer answer = Wait(Seconds(600), Seconds(1), RecordAnswers.Binding("EXEC-A1", "act-a"));

            Assert.Equal(FinalWaitExit.Ready, answer.Exit);
            Assert.Equal(ReadinessKind.Published, answer.Readiness[0].Kind);
        }

        // [Constraint] membership follows the catalog's continuation over a clean multi-page traversal: listed on a
        //   later page is indexed; a clean traversal that ends without it is not.
        [Fact]
        public void WaitForFinalization_FollowsCatalogContinuations_ToListedOrToAnEndWithoutTheBinding()
        {
            _reads.Script(A, RecordAnswers.Published(A));
            var continued = new CatalogContinuation(RecordAnswers.Root, new ExecutionSelector("exec-a1", null), "key-1", 128, 1024 * 1024, true, true);
            EnumerateRequest second = null;
            bool listOnSecondPage = true;
            _reads.Catalog = request =>
            {
                if (request.Continuation == null) return new EnumerateResult(EnumerateStatus.Page, ImmutableArray<CatalogItem>.Empty, false, continued, ImmutableArray<string>.Empty);
                second = request;
                return new EnumerateResult(EnumerateStatus.Page, listOnSecondPage ? ImmutableArray.Create(new CatalogItem(A, null)) : ImmutableArray<CatalogItem>.Empty, true, null, ImmutableArray<string>.Empty);
            };

            FinalWaitAnswer listed = Wait(Seconds(600), Seconds(1), A);
            listOnSecondPage = false;
            FinalWaitAnswer unlisted = Wait(Seconds(600), Seconds(1), A);

            Assert.Equal(FinalWaitExit.Ready, listed.Exit);
            Assert.Equal(FinalWaitExit.InvalidOrReportFailure, unlisted.Exit);
            Assert.Equal(ReadinessKind.NotIndexed, unlisted.Readiness[0].Kind);
            Assert.Same(continued, second.Continuation);
            Assert.Same(RecordAnswers.Root, second.Root);
            Assert.Equal("exec-a1", second.Selector.ExecutionId);
            Assert.True(second.MaxItems > 0);
            Assert.True(second.MaxBytes >= 64 * 1024, "a page budget below one maximal catalog entry is refused");
        }

        // [Constraint] a traversal that is not complete and clean never establishes absence: Partial to the end, a
        //   refusal, an unavailable listing, an expired one, a Page ending without a continuation but not complete, and
        //   a Partial page claiming completeness each leave the binding Unavailable(ReadFailed), retried every round,
        //   with no record read and exit 3 at the budget, never 2.
        [Fact]
        public void WaitForFinalization_NeverAnswersNotIndexed_WhenTheTraversalIsNotCompleteAndClean()
        {
            EnumerateResult[] unestablished =
            {
                new EnumerateResult(EnumerateStatus.Partial, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray.Create("key-damaged")),
                new EnumerateResult(EnumerateStatus.Refused, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty),
                new EnumerateResult(EnumerateStatus.Unavailable, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty),
                new EnumerateResult(EnumerateStatus.Expired, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty),
                new EnumerateResult(EnumerateStatus.Page, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty),
                new EnumerateResult(EnumerateStatus.Partial, ImmutableArray<CatalogItem>.Empty, true, null, ImmutableArray.Create("key-damaged")),
            };

            foreach (EnumerateResult listing in unestablished)
            {
                var clock = new SteppingClock();
                var reads = new ScriptedRecordReads(clock);
                reads.Script(A, RecordAnswers.Published(A));
                reads.Catalog = request => listing;
                IFinalWait wait = UnitFactory.Create(reads, reads, clock, Limits);

                FinalWaitAnswer answer = wait.WaitForFinalization(new FinalWaitRequest(ImmutableArray.Create(A), Seconds(2), Seconds(1)), CancellationToken.None);

                Assert.True(FinalWaitExit.DeadlineUnresolved == answer.Exit, listing.Status + ": exit " + answer.Exit);
                AssertUnobserved(answer.Readiness[0]);
                Assert.Equal(2, reads.Count("catalog", A.ExecutionId));
                Assert.Equal(0, reads.Count("readiness", A.ExecutionId));
            }
        }

        // [Constraint] a Partial page that lists the binding establishes it: a damaged key elsewhere does not hide it.
        [Fact]
        public void WaitForFinalization_TreatsTheBindingAsListed_WhenAPartialPageListsIt()
        {
            _reads.Script(A, RecordAnswers.Published(A));
            _reads.Catalog = request => new EnumerateResult(EnumerateStatus.Partial, ImmutableArray.Create(new CatalogItem(A, null)), false, null, ImmutableArray.Create("key-damaged"));

            FinalWaitAnswer answer = Wait(Seconds(600), Seconds(1), A);

            Assert.Equal(FinalWaitExit.Ready, answer.Exit);
        }


        // [Constraint] lapse placement: A's readiness acquisition outlasts the whole budget mid-round, so B is never
        //   read (its readiness stays not observed), no pause is armed, and the answer is 3 although nothing failed.
        [Fact]
        public void WaitForFinalization_ReadsNoFurtherBindingAndArmsNoPause_WhenTheCutLapsesMidRound()
        {
            _reads.Script(A, RecordAnswers.Running(A));
            _reads.Script(B, RecordAnswers.Published(B));
            _reads.OnRead = call => { if (call.Read == "readiness" && call.ExecutionId == A.ExecutionId) _clock.Advance(Seconds(5)); };

            FinalWaitAnswer answer = Wait(Seconds(3), Seconds(1), A, B);

            Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
            AssertOnePerSelected(2, answer);
            Assert.Equal(ReadinessKind.Unavailable, answer.Readiness[0].Kind);
            Assert.Equal(ReadinessUnavailable.ReadFailed, answer.Readiness[0].Unavailable);
            AssertUnobserved(answer.Readiness[1]);
            Assert.Equal(0, _reads.Count("catalog", B.ExecutionId));
            Assert.Equal(0, _reads.Count("readiness", B.ExecutionId));
            Assert.Empty(_clock.Armed);
        }

        // [Constraint] a withdrawal during round 2 ends the wait unresolved: B is not read again, nothing else is
        //   armed, and the answer is 3 even though B would have published.
        [Fact]
        public void WaitForFinalization_EndsUnresolvedReadingNoFurtherBinding_WhenTheCallerWithdrawsMidRound()
        {
            _reads.Script(A, RecordAnswers.Running(A));
            _reads.Script(B, RecordAnswers.Running(B), RecordAnswers.Published(B));
            using (var withdraw = new CancellationTokenSource())
            {
                _reads.OnRead = call => { if (call.Read == "readiness" && call.ExecutionId == A.ExecutionId && _reads.Count("readiness", A.ExecutionId) == 2) withdraw.Cancel(); };

                FinalWaitAnswer answer = Wait(new FinalWaitRequest(ImmutableArray.Create(A, B), Seconds(600), Seconds(1)), withdraw.Token);

                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                Assert.Equal(ReadinessKind.Running, answer.Readiness[1].Kind);
                Assert.Equal(1, _reads.Count("readiness", B.ExecutionId));
                Assert.Equal(new[] { Seconds(1) }, _clock.Armed);
            }
        }

        [Fact]
        public void WaitForFinalization_ReadsNothing_WhenTheCallerWithdrewBeforeTheWait()
        {
            _reads.Script(A, RecordAnswers.Published(A));
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();

                FinalWaitAnswer answer = Wait(new FinalWaitRequest(ImmutableArray.Create(A), Seconds(600), Seconds(1)), withdrawn.Token);

                Assert.Equal(FinalWaitExit.DeadlineUnresolved, answer.Exit);
                AssertUnobserved(answer.Readiness[0]);
                AssertNothingReadOrWaited();
            }
        }

        // [Constraint] the pause's timer never fires here, so only the withdrawal can end the wait; the real-time
        //   watchdog only bounds the case.
        [Fact]
        public void WaitForFinalization_ReturnsUnresolved_WhenTheCallerWithdrawsDuringThePause()
        {
            _reads.Script(A, RecordAnswers.Running(A));
            _clock.HoldTimers = true;
            using (var withdraw = new CancellationTokenSource())
            {
                Task<FinalWaitAnswer> running = Task.Run(() => Wait(new FinalWaitRequest(ImmutableArray.Create(A), Seconds(600), Seconds(1)), withdraw.Token));
                Exception failure = null;
                try
                {
                    DateTime giveUp = DateTime.UtcNow + Watchdog;
                    while (_clock.Armed.Length == 0 && DateTime.UtcNow < giveUp) Thread.Sleep(5);
                    Assert.Single(_clock.Armed);
                    Assert.False(running.Wait(100), "the wait returned although its pause never ended");
                    withdraw.Cancel();

                    Assert.True(running.Wait(Watchdog), "the wait ignored the withdrawal during its pause");
                    Assert.Equal(FinalWaitExit.DeadlineUnresolved, running.Result.Exit);
                    Assert.Equal(ReadinessKind.Running, running.Result.Readiness[0].Kind);
                    Assert.Equal(1, _reads.Count("readiness", A.ExecutionId));
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { withdraw.Cancel(); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("final-wait assertion and cancellation failed", failure, cleanup); }
                    try { Assert.True(running.Wait(Watchdog), "the owned final wait did not join during cleanup"); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("final-wait assertion and join failed", failure, cleanup); }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }


        [Fact]
        public void WaitForFinalization_AnswersInvalidWithNothingReadOrWaited_ForAMalformedOrOutOfRangeRequest()
        {
            _reads.Script(A, RecordAnswers.Published(A));
            FinalWaitRequest[] invalid =
            {
                null,
                new FinalWaitRequest(default(ImmutableArray<ExecutionBinding>), Seconds(600), Seconds(1)),
                new FinalWaitRequest(ImmutableArray.Create(A, null), Seconds(600), Seconds(1)),
                new FinalWaitRequest(ImmutableArray.Create(new ExecutionBinding(null, "exec-a1", "act-a")), Seconds(600), Seconds(1)),
                new FinalWaitRequest(ImmutableArray.Create(RecordAnswers.Binding("", "act-a")), Seconds(600), Seconds(1)),
                new FinalWaitRequest(ImmutableArray.Create(RecordAnswers.Binding("exec-a1", "")), Seconds(600), Seconds(1)),
                new FinalWaitRequest(ImmutableArray.Create(A), TimeSpan.FromTicks(-1), Seconds(1)),
                new FinalWaitRequest(ImmutableArray.Create(A), Seconds(86400) + TimeSpan.FromTicks(1), Seconds(1)),
                new FinalWaitRequest(ImmutableArray.Create(A), Seconds(600), TimeSpan.FromMilliseconds(50) - TimeSpan.FromTicks(1)),
                new FinalWaitRequest(ImmutableArray.Create(A), Seconds(600), TimeSpan.FromMilliseconds(10000) + TimeSpan.FromTicks(1)),
            };

            for (int i = 0; i < invalid.Length; i++)
            {
                FinalWaitAnswer answer = Wait(invalid[i], CancellationToken.None);
                Assert.True(FinalWaitExit.InvalidOrReportFailure == answer.Exit, "request " + i + ": exit " + answer.Exit);
                AssertOnePerSelected(0, answer);
            }
            AssertNothingReadOrWaited();
        }

        // [Constraint] exactly permitted: the range bounds themselves are accepted. A zero budget reads nothing and
        //   answers 3 for a non-empty selection (never 2, never 0).
        [Fact]
        public void WaitForFinalization_AcceptsTheBoundsOfTheRange_AndAnswersUnresolvedWithNothingRead_ForAZeroBudget()
        {
            _reads.Script(A, RecordAnswers.Published(A));

            Assert.Equal(FinalWaitExit.Ready, Wait(Seconds(86400), TimeSpan.FromMilliseconds(50), A).Exit);
            Assert.Equal(FinalWaitExit.Ready, Wait(Seconds(1), TimeSpan.FromMilliseconds(10000), A).Exit);
            Assert.Equal(2, _reads.Count("readiness", A.ExecutionId));

            var clock = new SteppingClock();
            var reads = new ScriptedRecordReads(clock);
            reads.Script(A, RecordAnswers.Published(A));
            IFinalWait wait = UnitFactory.Create(reads, reads, clock, Limits);
            FinalWaitAnswer zero = wait.WaitForFinalization(new FinalWaitRequest(ImmutableArray.Create(A), TimeSpan.Zero, Seconds(1)), CancellationToken.None);

            Assert.Equal(FinalWaitExit.DeadlineUnresolved, zero.Exit);
            AssertUnobserved(zero.Readiness[0]);
            Assert.Empty(reads.Calls);
            Assert.Empty(clock.Armed);
        }

        [Fact]
        public void UnitFactoryCreate_BuildsANewWorkingWaitOnEachCall()
        {
            _reads.Script(A, RecordAnswers.Published(A));
            IFinalWait first = UnitFactory.Create(_reads, _reads, _clock, Limits);
            IFinalWait second = UnitFactory.Create(_reads, _reads, _clock, Limits);

            Assert.NotSame(first, second);
            Assert.Equal(FinalWaitExit.Ready, first.WaitForFinalization(new FinalWaitRequest(ImmutableArray.Create(A), Seconds(600), Seconds(1)), CancellationToken.None).Exit);
        }
    }
}
