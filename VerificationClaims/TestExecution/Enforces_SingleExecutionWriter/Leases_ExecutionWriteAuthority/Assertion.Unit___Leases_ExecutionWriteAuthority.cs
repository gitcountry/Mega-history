// ◆ WriteAuthority and AuthorityLedger protocol over a scripted store and controlled time (G2). Real exclusion and
//   epoch persistence are the AuthorityStore partitions' claims, not this one's.
using System;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] Every case moves time only by an explicit Advance, inside the store step it is meant for; the 10 s
    //   waits bound the test's own rendezvous and never stand in for the product's cut.
    public sealed class Leases_ExecutionWriteAuthorityUnitTest
    {
        private const string RootIdentity = @"C:\controlled\authority-root";
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(20);
        private static readonly TimeSpan PastBudget = TimeSpan.FromSeconds(25);
        private static readonly TimeSpan Rendezvous = TimeSpan.FromSeconds(10);

        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly ControlledAuthorityStore _store = new ControlledAuthorityStore();
        private readonly StorageRoot _root = new StorageRoot(RootIdentity);
        private readonly WriteAuthority _authority;

        public Leases_ExecutionWriteAuthorityUnitTest()
        {
            _authority = new WriteAuthority(_root, _store, _clock);
        }

        [Fact]
        public void Acquire_TakesTheExclusionAndDurablyAdvancesTheEpoch_BeforeGranting()
        {
            _store.Durable("exec-1", 4, "earlier-fence");
            ExecutionBinding binding = Binding("exec-1");

            AcquireResult result = Acquire(binding, "holder-a", GrantPurpose.Live);

            Assert.Equal(AcquireStatus.Acquired, result.Status);
            Assert.Equal("Take,ReadEpoch,WriteEpoch", _store.Sequence());
            StoreCall write = _store.Calls[2];
            Assert.Equal(5, write.Epoch);
            Assert.Equal(4, write.ExpectedEpoch);
            WriterGrant grant = result.Grant;
            Assert.Same(binding, grant.Binding);
            Assert.Equal("holder-a", grant.Holder);
            Assert.Equal(GrantPurpose.Live, grant.Purpose);
            Assert.Equal(5, grant.Epoch);
            Assert.Equal(write.Fence, grant.Fence);
            Assert.False(string.IsNullOrEmpty(grant.Fence));
            Assert.NotEqual("earlier-fence", grant.Fence);
            Assert.Equal(5, _store.DurableEpoch("exec-1"));

            AcquireResult first = Acquire(Binding("exec-2"), "holder-a", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Acquired, first.Status);
            Assert.Equal(1, first.Grant.Epoch);
            StoreCall firstWrite = _store.Calls[5];
            Assert.Equal(ControlledAuthorityStore.Write, firstWrite.Operation);
            Assert.Equal(0, firstWrite.ExpectedEpoch);
            Assert.NotEqual(grant.Fence, first.Grant.Fence);

            IWriteTail tail;
            Assert.Equal(BeginTailStatus.Admitted, Begin(grant, out tail));
            tail.Dispose();
        }

        [Fact]
        public void Acquire_EpochNotCommitted_GrantsNothing_AndReleasesTheExclusion()
        {
            foreach (EpochWriteStatus failed in new[] { EpochWriteStatus.Conflict, EpochWriteStatus.Unknown, EpochWriteStatus.Unavailable })
            {
                var store = new ControlledAuthorityStore();
                var authority = new WriteAuthority(_root, store, _clock);
                store.Next(ControlledAuthorityStore.Write, () => new EpochWrite(failed));

                AcquireResult refused = authority.Acquire(new AcquireRequest(Binding("exec-1"), "holder-a", GrantPurpose.Live, Cut()), CancellationToken.None);

                Assert.Equal(AcquireStatus.Unavailable, refused.Status);
                Assert.Null(refused.Grant);
                Assert.Equal("Take,ReadEpoch,WriteEpoch,Release", store.Sequence());
                AcquireResult retry = authority.Acquire(new AcquireRequest(Binding("exec-1"), "holder-a", GrantPurpose.Live, Cut()), CancellationToken.None);
                Assert.Equal(AcquireStatus.Acquired, retry.Status);
                Assert.Equal(1, retry.Grant.Epoch);
            }

            _store.Next(ControlledAuthorityStore.Read, () => new EpochRead(EpochReadStatus.Corrupt, 0, null));
            AcquireResult corrupt = Acquire(Binding("exec-3"), "holder-a", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Unavailable, corrupt.Status);
            Assert.Null(corrupt.Grant);
            Assert.Equal("Take,ReadEpoch,Release", _store.Sequence());
        }

        [Fact]
        public void Acquire_SameLiveHolderRetry_AnswersExisting_WithTheSameGrantAndNoNewEpoch()
        {
            WriterGrant granted = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Grant;
            int calls = _store.Calls.Count;

            AcquireResult retry = Acquire(new ExecutionBinding(new StorageRoot(RootIdentity), "exec-1", "act-1"), "holder-a", GrantPurpose.Live);

            Assert.Equal(AcquireStatus.Existing, retry.Status);
            Assert.Equal(granted.Epoch, retry.Grant.Epoch);
            Assert.Equal(granted.Fence, retry.Grant.Fence);
            Assert.Equal(granted.Holder, retry.Grant.Holder);
            Assert.Equal(granted.Purpose, retry.Grant.Purpose);
            Assert.Equal(calls, _store.Calls.Count);
        }

        [Fact]
        public void Acquire_AnotherHolderPurposeOrActivation_IsBusyWhileTheTenureLives_ThenALaterEpochFollowsRelease()
        {
            ExecutionBinding binding = Binding("exec-1");
            WriterGrant live = Acquire(binding, "holder-a", GrantPurpose.Live).Grant;
            int calls = _store.Calls.Count;

            Assert.Equal(AcquireStatus.Busy, Acquire(binding, "holder-b", GrantPurpose.Live).Status);
            Assert.Equal(AcquireStatus.Busy, Acquire(binding, "holder-a", GrantPurpose.Recovery).Status);
            Assert.Equal(AcquireStatus.Busy, Acquire(Binding("exec-1", "act-2"), "holder-a", GrantPurpose.Live).Status);
            Assert.Equal(AcquireStatus.Busy, Acquire(Binding("EXEC-1"), "holder-b", GrantPurpose.Recovery).Status);
            Assert.Equal(calls, _store.Calls.Count);

            Assert.Equal(AuthorityReleaseStatus.Released, Release(live).Status);
            AcquireResult later = Acquire(binding, "holder-b", GrantPurpose.Recovery);

            Assert.Equal(AcquireStatus.Acquired, later.Status);
            Assert.Equal(live.Epoch + 1, later.Grant.Epoch);
            Assert.NotEqual(live.Fence, later.Grant.Fence);
            IWriteTail tail;
            Assert.Equal(BeginTailStatus.Stale, Begin(live, out tail));
            Assert.Null(tail);
            Assert.Equal(BeginTailStatus.Admitted, Begin(later.Grant, out tail));
            tail.Dispose();
        }

        [Fact]
        public void Acquire_StoreBusy_IsRetriedBriefly_ThenAnswersBusyHoldingNothing()
        {
            for (int i = 0; i < 4; i++) _store.Next(ControlledAuthorityStore.Take, ExclusionStatus.Busy);

            Assert.Equal(AcquireStatus.Busy, Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Status);

            Assert.Equal(4, _store.Count(ControlledAuthorityStore.Take));
            Assert.Equal("Take,Take,Take,Take", _store.Sequence());
            Assert.Equal(AcquireStatus.Acquired, Acquire(Binding("exec-1"), "holder-b", GrantPurpose.Live).Status);
        }

        [Fact]
        public void Acquire_MomentaryBusy_IsRetriedWithinTheCut_ButNeverPastIt()
        {
            _store.Next(ControlledAuthorityStore.Take, ExclusionStatus.Busy);
            _store.Next(ControlledAuthorityStore.Take, ExclusionStatus.Busy);

            Assert.Equal(AcquireStatus.Acquired, Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Status);
            Assert.Equal(3, _store.Count(ControlledAuthorityStore.Take));

            _store.Next(ControlledAuthorityStore.Take, () => { _clock.Advance(PastBudget); return new ExclusionOutcome(ExclusionStatus.Busy); });
            Assert.Equal(AcquireStatus.Expired, Acquire(Binding("exec-2"), "holder-a", GrantPurpose.Live).Status);
            Assert.Equal(4, _store.Count(ControlledAuthorityStore.Take));
        }

        [Fact]
        public void Acquire_LapsedOrCancelledBeforeStart_TouchesNoStore()
        {
            using (var cancelled = new CancellationTokenSource())
            {
                cancelled.Cancel();
                var lapsed = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.Zero);

                Assert.Equal(AcquireStatus.Expired, _authority.Acquire(new AcquireRequest(Binding("exec-1"), "holder-a", GrantPurpose.Live, lapsed), cancelled.Token).Status);
                Assert.Equal(AcquireStatus.Cancelled, _authority.Acquire(new AcquireRequest(Binding("exec-1"), "holder-a", GrantPurpose.Live, Cut()), cancelled.Token).Status);
            }

            Assert.Empty(_store.Calls);
            Assert.Equal(AcquireStatus.Acquired, Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Status);
        }

        [Fact]
        public void Acquire_StoreDidNotTake_GrantsNothing_AndAdvancesNoEpoch()
        {
            using (var withdrawn = new CancellationTokenSource())
            {
                _store.Next(ControlledAuthorityStore.Take, ExclusionStatus.Expired);
                _store.Next(ControlledAuthorityStore.Take, ExclusionStatus.Unavailable);
                _store.Next(ControlledAuthorityStore.Take, () => { withdrawn.Cancel(); return new ExclusionOutcome(ExclusionStatus.Unavailable); });

                Assert.Equal(AcquireStatus.Expired, Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Status);
                Assert.Equal(AcquireStatus.Unavailable, Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Status);
                Assert.Equal(AcquireStatus.Cancelled, _authority.Acquire(new AcquireRequest(Binding("exec-1"), "holder-a", GrantPurpose.Live, Cut()), withdrawn.Token).Status);
            }

            Assert.Equal("Take,Release,Take,Release,Take,Release", _store.Sequence());
            foreach (StoreCall call in _store.Calls) if (call.Operation == ControlledAuthorityStore.Release) AssertAbandonment(call);
            AcquireResult healthy = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Acquired, healthy.Status);
            Assert.Equal(1, healthy.Grant.Epoch);
        }

        [Fact]
        public void Acquire_LapsedOrWithdrawnDuringTheEpochStep_ReleasesTheExclusionUnderItsOwnBudget()
        {
            _store.Next(ControlledAuthorityStore.Read, () => { _clock.Advance(PastBudget); return new EpochRead(EpochReadStatus.Found, 3, "f3"); });
            AcquireResult lapsed = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Expired, lapsed.Status);
            Assert.Null(lapsed.Grant);
            Assert.Equal("Take,ReadEpoch,Release", _store.Sequence());
            AssertAbandonment(_store.Calls[2]);

            using (var withdrawn = new CancellationTokenSource())
            {
                _store.Next(ControlledAuthorityStore.Write, () => { withdrawn.Cancel(); return new EpochWrite(EpochWriteStatus.Unavailable); });
                AcquireResult cancelled = _authority.Acquire(new AcquireRequest(Binding("exec-2"), "holder-a", GrantPurpose.Live, Cut()), withdrawn.Token);
                Assert.Equal(AcquireStatus.Cancelled, cancelled.Status);
                Assert.Null(cancelled.Grant);
            }
            StoreCall abandoned = _store.Calls[_store.Calls.Count - 1];
            Assert.Equal(ControlledAuthorityStore.Release, abandoned.Operation);
            AssertAbandonment(abandoned);

            Assert.Equal(AcquireStatus.Acquired, Acquire(Binding("exec-1"), "holder-b", GrantPurpose.Recovery).Status);
            Assert.Equal(AcquireStatus.Acquired, Acquire(Binding("exec-2"), "holder-b", GrantPurpose.Recovery).Status);
        }

        [Fact]
        public void Acquire_CutLapsesDuringTheEpochWrite_AnswersExpired_AndTheRetryFindsTheGrantExisting()
        {
            _store.Next(ControlledAuthorityStore.Write, _store.CommitThen(() => _clock.Advance(PastBudget)));

            AcquireResult late = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Expired, late.Status);
            Assert.Null(late.Grant);

            AcquireResult retry = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Existing, retry.Status);
            Assert.Equal(1, retry.Grant.Epoch);
            Assert.Equal(_store.Calls[2].Fence, retry.Grant.Fence);
            Assert.Equal("Take,ReadEpoch,WriteEpoch", _store.Sequence());
        }

        [Fact]
        public void Acquire_ConcurrentAttemptsDuringAStalledStoreCall_AnswerWithoutWaiting()
        {
            using (var entered = new ManualResetEventSlim())
            using (var resume = new ManualResetEventSlim())
            {
                _store.Next(ControlledAuthorityStore.Take, () =>
                {
                    entered.Set();
                    if (!resume.Wait(Rendezvous)) throw new TimeoutException("the stalled take was never resumed");
                    return new ExclusionOutcome(ExclusionStatus.Held);
                });
                AcquireResult stalled = null;
                Task first = Task.Run(() => { stalled = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live); });
                try
                {
                    Assert.True(entered.Wait(Rendezvous), "the first attempt never reached its store call");
                    Assert.Equal(AcquireStatus.Unavailable, Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Status);
                    Assert.Equal(AcquireStatus.Busy, Acquire(Binding("exec-1"), "holder-b", GrantPurpose.Live).Status);
                    Assert.Equal(1, _store.Count(ControlledAuthorityStore.Take));
                    Assert.Equal(AcquireStatus.Acquired, Acquire(Binding("exec-2"), "holder-b", GrantPurpose.Live).Status);
                }
                finally
                {
                    resume.Set();
                }
                Assert.True(first.Wait(Rendezvous), "the stalled attempt did not finish after its store call returned");
                Assert.Equal(AcquireStatus.Acquired, stalled.Status);
                Assert.Equal(1, stalled.Grant.Epoch);
            }
        }

        [Fact]
        public void BeginTail_AdmitsOnlyAGrantEqualInEveryField()
        {
            WriterGrant grant = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Grant;
            IWriteTail tail;
            var copy = new WriterGrant(new ExecutionBinding(new StorageRoot(RootIdentity), "exec-1", "act-1"), "holder-a", grant.Epoch, grant.Fence, GrantPurpose.Live);
            Assert.Equal(BeginTailStatus.Admitted, Begin(copy, out tail));
            Assert.NotNull(tail);
            tail.Dispose();

            WriterGrant[] changed =
            {
                new WriterGrant(grant.Binding, "holder-b", grant.Epoch, grant.Fence, grant.Purpose),
                new WriterGrant(grant.Binding, grant.Holder, grant.Epoch + 1, grant.Fence, grant.Purpose),
                new WriterGrant(grant.Binding, grant.Holder, grant.Epoch, grant.Fence + "0", grant.Purpose),
                new WriterGrant(grant.Binding, grant.Holder, grant.Epoch, grant.Fence, GrantPurpose.Recovery),
                new WriterGrant(Binding("exec-1", "act-2"), grant.Holder, grant.Epoch, grant.Fence, grant.Purpose),
                new WriterGrant(new ExecutionBinding(new StorageRoot(@"C:\controlled\other-root"), "exec-1", "act-1"), grant.Holder, grant.Epoch, grant.Fence, grant.Purpose),
            };
            foreach (WriterGrant forged in changed)
            {
                Assert.Equal(BeginTailStatus.Stale, Begin(forged, out tail));
                Assert.Null(tail);
            }
            Assert.Equal(BeginTailStatus.Stale, _authority.BeginTail(new BeginTailRequest(null), out tail));
            Assert.Null(tail);
            Assert.Equal(BeginTailStatus.Stale, _authority.BeginTail(null, out tail));
            Assert.Null(tail);

            Assert.Equal(AuthorityReleaseStatus.Released, Release(grant).Status);
        }

        [Fact]
        public void Release_WhileATailActs_AnswersOwedAndClosesAdmission_ThenReleasesOnceItEnds()
        {
            ExecutionBinding binding = Binding("exec-1");
            WriterGrant grant = Acquire(binding, "holder-a", GrantPurpose.Live).Grant;
            IWriteTail first, second, late;
            Assert.Equal(BeginTailStatus.Admitted, Begin(grant, out first));
            Assert.Equal(BeginTailStatus.Admitted, Begin(grant, out second));
            first.Dispose();
            first.Dispose();

            ReleaseResult owed = Release(grant);

            Assert.Equal(AuthorityReleaseStatus.Owed, owed.Status);
            Assert.Equal(1, owed.Acting);
            Assert.Equal(0, _store.Count(ControlledAuthorityStore.Release));
            Assert.Equal(BeginTailStatus.Closed, Begin(grant, out late));
            Assert.Null(late);
            Assert.Equal(AcquireStatus.Busy, Acquire(binding, "holder-b", GrantPurpose.Recovery).Status);
            Assert.Equal(AuthorityStanding.Valid, ReadAuthority(binding, grant).Standing);

            second.Dispose();
            Assert.Equal(AuthorityReleaseStatus.Released, Release(grant).Status);
            Assert.Equal(1, _store.Count(ControlledAuthorityStore.Release));
            Assert.Equal(BeginTailStatus.Closed, Begin(grant, out late));
            Assert.Null(late);
        }

        [Fact]
        public void Release_StaleOrForgedGrant_IsStaleAuthority_AndLeavesTheLiveTenureUntouched()
        {
            WriterGrant grant = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Grant;
            var forged = new WriterGrant(grant.Binding, grant.Holder, grant.Epoch, "forged-fence", grant.Purpose);

            Assert.Equal(AuthorityReleaseStatus.StaleAuthority, Release(forged).Status);
            Assert.Equal(AuthorityReleaseStatus.StaleAuthority, _authority.Release(new ReleaseRequest(null, Cut()), CancellationToken.None).Status);
            Assert.Equal(AuthorityReleaseStatus.StaleAuthority, _authority.Release(null, CancellationToken.None).Status);
            Assert.Equal(0, _store.Count(ControlledAuthorityStore.Release));

            IWriteTail tail;
            Assert.Equal(BeginTailStatus.Admitted, Begin(grant, out tail));
            tail.Dispose();
            Assert.Equal(AuthorityReleaseStatus.Released, Release(grant).Status);
        }

        [Fact]
        public void Release_UnconfirmedNativeRelease_StaysRetained_UntilARetryConfirmsIt()
        {
            ExecutionBinding binding = Binding("exec-1");
            WriterGrant grant = Acquire(binding, "holder-a", GrantPurpose.Live).Grant;
            IWriteTail tail;
            _store.Next(ControlledAuthorityStore.Release, ExclusionStatus.ReleaseUnknown);

            Assert.Equal(AuthorityReleaseStatus.Retained, Release(grant).Status);
            Assert.Equal(AuthorityStanding.Retained, ReadAuthority(binding, grant).Standing);
            Assert.Equal(AcquireStatus.Busy, Acquire(binding, "holder-b", GrantPurpose.Recovery).Status);
            Assert.Equal(BeginTailStatus.Closed, Begin(grant, out tail));

            _store.Next(ControlledAuthorityStore.Release, ExclusionStatus.Unavailable);
            Assert.Equal(AuthorityReleaseStatus.Retained, Release(grant).Status);
            Assert.Equal(AuthorityStanding.Retained, ReadAuthority(binding, grant).Standing);
            _store.Next(ControlledAuthorityStore.Release, ExclusionStatus.Expired);
            Assert.Equal(AuthorityReleaseStatus.Expired, Release(grant).Status);
            Assert.Equal(AuthorityStanding.Retained, ReadAuthority(binding, grant).Standing);

            Assert.Equal(AuthorityReleaseStatus.Released, Release(grant).Status);
            Assert.Equal(AuthorityStanding.Released, ReadAuthority(binding, grant).Standing);
            Assert.Equal(4, _store.Count(ControlledAuthorityStore.Release));
            Assert.Equal(AcquireStatus.Acquired, Acquire(binding, "holder-b", GrantPurpose.Recovery).Status);
        }

        [Fact]
        public void Release_LapsedOrWithdrawnNativeAttempt_LeavesTheTenureRetained_NotValid()
        {
            _store.Durable("exec-1", 4, "f4");
            ExecutionBinding binding = Binding("exec-1");
            WriterGrant grant = Acquire(binding, "holder-a", GrantPurpose.Live).Grant;
            IWriteTail tail;
            _store.Next(ControlledAuthorityStore.Release, () => { _clock.Advance(PastBudget); return new ExclusionOutcome(ExclusionStatus.Expired); });

            Assert.Equal(AuthorityReleaseStatus.Expired, Release(grant).Status);

            ReadAuthorityResult retained = ReadAuthority(binding, grant);
            Assert.Equal(AuthorityStanding.Retained, retained.Standing);
            Assert.Equal(5, retained.Epoch);
            _store.Durable("exec-1", 6, "f6");
            Assert.Equal(6, ReadAuthority(binding, grant).Epoch);
            Assert.Equal(BeginTailStatus.Closed, Begin(grant, out tail));
            Assert.Equal(AcquireStatus.Busy, Acquire(binding, "holder-b", GrantPurpose.Recovery).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                _store.Next(ControlledAuthorityStore.Release, () => { withdrawn.Cancel(); return new ExclusionOutcome(ExclusionStatus.Unavailable); });
                Assert.Equal(AuthorityReleaseStatus.Cancelled, _authority.Release(new ReleaseRequest(grant, Cut()), withdrawn.Token).Status);
            }
            Assert.Equal(AuthorityStanding.Retained, ReadAuthority(binding, grant).Standing);

            Assert.Equal(AuthorityReleaseStatus.Released, Release(grant).Status);
            Assert.Equal(AuthorityStanding.Released, ReadAuthority(binding, grant).Standing);
            Assert.Equal(AcquireStatus.Acquired, Acquire(binding, "holder-b", GrantPurpose.Recovery).Status);
        }

        [Fact]
        public void Release_ConfirmedLateOrRepeated_AnswersElapsedFirstThenReleased_WithOneNativeRelease()
        {
            WriterGrant grant = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Grant;
            _store.Next(ControlledAuthorityStore.Release, () => { _clock.Advance(PastBudget); return new ExclusionOutcome(ExclusionStatus.Released); });

            Assert.Equal(AuthorityReleaseStatus.Expired, Release(grant).Status);
            Assert.Equal(AuthorityReleaseStatus.Released, Release(grant).Status);
            Assert.Equal(AuthorityReleaseStatus.Released, Release(grant).Status);
            Assert.Equal(1, _store.Count(ControlledAuthorityStore.Release));
        }

        [Fact]
        public void ReadTenure_OwnTenure_IsHeldUntilReleased_AndAnEarlierEpochHasEnded()
        {
            _store.Durable("exec-1", 4, "f4");
            ExecutionBinding binding = Binding("exec-1");
            WriterGrant grant = Acquire(binding, "holder-a", GrantPurpose.Live).Grant;
            int calls = _store.Calls.Count;

            TenureAnswer held = ReadTenure(binding, 5);
            TenureAnswer earlier = ReadTenure(binding, 4);

            Assert.Equal(TenureStanding.Held, held.Standing);
            Assert.Equal(5, held.CurrentEpoch);
            Assert.Equal(TenureStanding.Ended, earlier.Standing);
            Assert.Equal(5, earlier.CurrentEpoch);
            Assert.Equal(calls, _store.Calls.Count);
            Assert.Equal(AuthorityReleaseStatus.Released, Release(grant).Status);
            TenureAnswer released = ReadTenure(binding, 5);
            Assert.Equal(TenureStanding.Ended, released.Standing);
            Assert.Equal(5, released.CurrentEpoch);

            // [Constraint] Once this process no longer holds the exclusion, CurrentEpoch is the durable epoch; an
            //   unreadable record leaves the own epoch, and Ended still stands.
            _store.Durable("exec-1", 9, "f9");
            TenureAnswer advanced = ReadTenure(binding, 5);
            Assert.Equal(TenureStanding.Ended, advanced.Standing);
            Assert.Equal(9, advanced.CurrentEpoch);
            _store.Next(ControlledAuthorityStore.Read, () => new EpochRead(EpochReadStatus.Unavailable, 0, null));
            TenureAnswer unread = ReadTenure(binding, 5);
            Assert.Equal(TenureStanding.Ended, unread.Standing);
            Assert.Equal(5, unread.CurrentEpoch);
        }

        [Fact]
        public void ReadTenure_WithoutOwnTenure_IsEndedOnlyWhenTheExclusionIsFreeOrTheEpochAdvanced()
        {
            ExecutionBinding binding = Binding("exec-1");
            _store.Durable("exec-1", 7, "f7");

            _store.Next(ControlledAuthorityStore.Probe, ExclusionStatus.Held);
            TenureAnswer held = ReadTenure(binding, 7);
            Assert.Equal(TenureStanding.Held, held.Standing);
            Assert.Equal(7, held.CurrentEpoch);
            Assert.Equal("ReadEpoch,Probe", _store.Sequence());

            _store.Next(ControlledAuthorityStore.Probe, ExclusionStatus.Released);
            Assert.Equal(TenureStanding.Ended, ReadTenure(binding, 7).Standing);

            _store.Durable("exec-1", 8, "f8");
            TenureAnswer advanced = ReadTenure(binding, 7);
            Assert.Equal(TenureStanding.Ended, advanced.Standing);
            Assert.Equal(8, advanced.CurrentEpoch);
            Assert.Equal(2, _store.Count(ControlledAuthorityStore.Probe));

            _store.Next(ControlledAuthorityStore.Probe, ExclusionStatus.Unavailable);
            Assert.Equal(TenureStanding.Unavailable, ReadTenure(binding, 8).Standing);
            _store.Next(ControlledAuthorityStore.Read, () => new EpochRead(EpochReadStatus.Corrupt, 0, null));
            Assert.Equal(TenureStanding.Unavailable, ReadTenure(binding, 8).Standing);
            _store.Next(ControlledAuthorityStore.Read, () => new EpochRead(EpochReadStatus.Unavailable, 0, null));
            Assert.Equal(TenureStanding.Unavailable, ReadTenure(binding, 8).Standing);
            Assert.Equal(3, _store.Count(ControlledAuthorityStore.Probe));
        }

        [Fact]
        public void ReadAuthority_ReportsTheStandingAndEpochThisProcessCanEstablish()
        {
            _store.Durable("exec-1", 2, "f2");
            ExecutionBinding binding = Binding("exec-1");
            WriterGrant grant = Acquire(binding, "holder-a", GrantPurpose.Live).Grant;
            var forged = new WriterGrant(binding, grant.Holder, grant.Epoch, "forged-fence", grant.Purpose);
            WriterGrant other = Acquire(Binding("exec-2"), "holder-a", GrantPurpose.Live).Grant;

            ReadAuthorityResult valid = ReadAuthority(binding, grant);
            Assert.Equal(AuthorityReadStatus.Found, valid.Status);
            Assert.Equal(AuthorityStanding.Valid, valid.Standing);
            Assert.Equal(3, valid.Epoch);
            Assert.Equal(AuthorityStanding.Valid, ReadAuthority(binding, null).Standing);
            ReadAuthorityResult stale = ReadAuthority(binding, forged);
            Assert.Equal(AuthorityStanding.Stale, stale.Standing);
            Assert.Equal(3, stale.Epoch);
            ReadAuthorityResult absent = ReadAuthority(Binding("exec-9"), null);
            Assert.Equal(AuthorityReadStatus.Found, absent.Status);
            Assert.Equal(AuthorityStanding.Absent, absent.Standing);
            Assert.Equal(0, absent.Epoch);

            ReadAuthorityResult foreignGrant = ReadAuthority(binding, other);
            Assert.Equal(AuthorityReadStatus.Refused, foreignGrant.Status);
            Assert.Equal(AuthorityRefusal.Foreign, foreignGrant.Refusal);
            Assert.Equal(AuthorityRefusal.Foreign, ReadAuthority(new ExecutionBinding(new StorageRoot(@"C:\controlled\other-root"), "exec-1", "act-1"), null).Refusal);
            Assert.Equal(AuthorityRefusal.Invalid, ReadAuthority(Binding(".."), null).Refusal);

            Assert.Equal(AuthorityReleaseStatus.Released, Release(grant).Status);
            ReadAuthorityResult released = ReadAuthority(binding, grant);
            Assert.Equal(AuthorityReadStatus.Found, released.Status);
            Assert.Equal(AuthorityStanding.Released, released.Standing);
            Assert.Equal(3, released.Epoch);
        }

        [Fact]
        public void Requests_MalformedAreRefusedInvalid_AndAnotherRootForeign_WithoutTouchingTheStore()
        {
            Assert.Equal(AuthorityRefusal.Invalid, _authority.Acquire(null, CancellationToken.None).Refusal);
            Assert.Equal(AuthorityRefusal.Invalid, Acquire(null, "holder-a", GrantPurpose.Live).Refusal);
            Assert.Equal(AuthorityRefusal.Invalid, Acquire(Binding("exec-1"), "", GrantPurpose.Live).Refusal);
            Assert.Equal(AuthorityRefusal.Invalid, Acquire(Binding("exec-1"), null, GrantPurpose.Live).Refusal);
            Assert.Equal(AuthorityRefusal.Invalid, Acquire(Binding("exec-1"), "holder-a", (GrantPurpose)7).Refusal);
            Assert.Equal(AuthorityRefusal.Invalid, Acquire(Binding("exec-1", ""), "holder-a", GrantPurpose.Live).Refusal);
            foreach (string unusable in new[] { "", "..", ".hidden", "trailing.", @"a\b", "a/b", "a b", "CON", "con.log", "Lpt1", "com9.x", "é", new string('a', 97) })
            {
                AcquireResult refused = Acquire(Binding(unusable), "holder-a", GrantPurpose.Live);
                Assert.Equal(AcquireStatus.Refused, refused.Status);
                Assert.Equal(AuthorityRefusal.Invalid, refused.Refusal);
            }
            AcquireResult foreign = Acquire(new ExecutionBinding(new StorageRoot(@"C:\controlled\other-root"), "exec-1", "act-1"), "holder-a", GrantPurpose.Live);
            Assert.Equal(AcquireStatus.Refused, foreign.Status);
            Assert.Equal(AuthorityRefusal.Foreign, foreign.Refusal);
            Assert.Equal(TenureStanding.Unavailable, _authority.ReadTenure(null, CancellationToken.None).Standing);
            Assert.Equal(TenureStanding.Unavailable, ReadTenure(Binding("exec-1"), 0).Standing);
            Assert.Empty(_store.Calls);

            Assert.Equal(AcquireStatus.Acquired, Acquire(Binding(new string('a', 96)), "holder-a", GrantPurpose.Live).Status);
            Assert.Equal(AcquireStatus.Acquired, Acquire(Binding("com10.run_2-b"), "holder-a", GrantPurpose.Live).Status);
        }

        // [Constraint] ExecutionBinding declares ids that differ only in ASCII letter case to be one execution: the
        //   held grant keeps the acquiring spelling, and Root and ActivationId stay exact.
        [Fact]
        public void Acquire_SameHolderUnderAnAliasSpelling_AnswersExistingWithTheHeldGrant_AndTouchesNoStore()
        {
            WriterGrant held = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Grant;
            int calls = _store.Calls.Count;

            foreach (string alias in new[] { "EXEC-1", "Exec-1", "eXeC-1" })
            {
                AcquireResult again = Acquire(Binding(alias), "holder-a", GrantPurpose.Live);

                Assert.True(again.Status == AcquireStatus.Existing, alias + " is the held execution");
                Assert.Same(held, again.Grant);
            }
            Assert.Equal(calls, _store.Calls.Count);
            Assert.Equal("exec-1", held.Binding.ExecutionId);
        }

        [Fact]
        public void BeginTailReadAuthorityAndRelease_AcceptTheHeldGrantUnderAnAliasSpelling_OnceOnly()
        {
            WriterGrant held = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Grant;
            ExecutionBinding alias = Binding("EXEC-1");
            var aliasGrant = new WriterGrant(alias, held.Holder, held.Epoch, held.Fence, held.Purpose);
            IWriteTail tail;

            Assert.Equal(AuthorityStanding.Valid, ReadAuthority(alias, held).Standing);
            Assert.Equal(AuthorityStanding.Valid, ReadAuthority(Binding("exec-1"), aliasGrant).Standing);
            Assert.Equal(BeginTailStatus.Admitted, Begin(aliasGrant, out tail));
            tail.Dispose();
            Assert.Equal(AuthorityReleaseStatus.Released, Release(aliasGrant).Status);
            Assert.Equal(1, _store.Count(ControlledAuthorityStore.Release));
            Assert.Equal(AuthorityReleaseStatus.Released, Release(held).Status);
            Assert.Equal(1, _store.Count(ControlledAuthorityStore.Release));
            Assert.Equal(BeginTailStatus.Closed, Begin(aliasGrant, out tail));
        }

        [Fact]
        public void Identity_KeepsDistinctExecutionsActivationsRootsAndNonAsciiLookalikesApart()
        {
            WriterGrant held = Acquire(Binding("exec-1"), "holder-a", GrantPurpose.Live).Grant;
            IWriteTail tail;

            Assert.Equal(AcquireStatus.Busy, Acquire(Binding("EXEC-1", "ACT-1"), "holder-a", GrantPurpose.Live).Status);
            Assert.Equal(BeginTailStatus.Stale, Begin(new WriterGrant(Binding("EXEC-1", "ACT-1"), held.Holder, held.Epoch, held.Fence, held.Purpose), out tail));
            Assert.Equal(BeginTailStatus.Stale, Begin(new WriterGrant(Binding("exec-2"), held.Holder, held.Epoch, held.Fence, held.Purpose), out tail));
            Assert.Equal(AuthorityRefusal.Foreign, ReadAuthority(Binding("EXEC-1"), new WriterGrant(Binding("exec-2"), held.Holder, held.Epoch, held.Fence, held.Purpose)).Refusal);
            Assert.Equal(AuthorityRefusal.Foreign, ReadAuthority(Binding("EXEC-1", "ACT-1"), held).Refusal);
            foreach (string lookalike in new[] { "exec-\u0131", "exec-\u212A", "\u017Fexec-1" })
            {
                Assert.Equal(AuthorityRefusal.Invalid, Acquire(Binding(lookalike), "holder-a", GrantPurpose.Live).Refusal);
            }
            Assert.Equal(AuthorityStanding.Valid, ReadAuthority(Binding("exec-1"), held).Standing);
        }

        // [Constraint] An abandonment release runs under its own live cut, not the caller's lapsed one, and without the
        //   caller's cancellation; otherwise a real store would keep the handle.
        private void AssertAbandonment(StoreCall call)
        {
            Assert.Equal(ControlledAuthorityStore.Release, call.Operation);
            Assert.False(call.CancelledAtCall, "the abandonment carried the caller's cancellation");
            Assert.Equal(CutEnd.None, call.Cut.End(_clock.GetElapsedTime(call.Cut.EntryTimestamp), false));
        }

        private ExecutionBinding Binding(string execution, string activation = "act-1")
        {
            return new ExecutionBinding(_root, execution, activation);
        }

        private MonotonicCut Cut()
        {
            return new MonotonicCut(_clock.GetTimestamp(), Budget);
        }

        private AcquireResult Acquire(ExecutionBinding binding, string holder, GrantPurpose purpose)
        {
            return _authority.Acquire(new AcquireRequest(binding, holder, purpose, Cut()), CancellationToken.None);
        }

        private ReleaseResult Release(WriterGrant grant)
        {
            return _authority.Release(new ReleaseRequest(grant, Cut()), CancellationToken.None);
        }

        private BeginTailStatus Begin(WriterGrant grant, out IWriteTail tail)
        {
            return _authority.BeginTail(new BeginTailRequest(grant), out tail);
        }

        private ReadAuthorityResult ReadAuthority(ExecutionBinding binding, WriterGrant grant)
        {
            return _authority.ReadAuthority(new ReadAuthorityRequest(binding, grant, Cut()), CancellationToken.None);
        }

        private TenureAnswer ReadTenure(ExecutionBinding binding, long epoch)
        {
            return _authority.ReadTenure(new ReadTenureRequest(binding, epoch, Cut()), CancellationToken.None);
        }
    }
}
