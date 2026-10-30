// ◆ The catalog's final original-cut answer after a qualified store handoff and real paging/decoding.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    public sealed class CatalogFinalCutUnitTest
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);
        private readonly StorageRoot _root = new StorageRoot("C:\\catalog-final-cut");

        private ActivationCatalog Subject(HeldCatalogStore store, TimeProvider clock)
        {
            var history = new ScriptedHistory(new List<string>());
            return new ActivationCatalog(_root, history, history, store, new ScriptedPause(), clock,
                new ExecutionReadPageBudget(1, 64 * 1024), new ExecutionReadWorkBudget(1024 * 1024, 64),
                ActivationSpecimen.CatalogReadLimits(1));
        }

        private EnumerateRequest Request(TimeProvider clock)
        { return new EnumerateRequest(_root, null, 4, 1 << 20, null, new MonotonicCut(clock.GetTimestamp(), Bound)); }

        private HeldCatalogStore Store(TimeProvider clock, bool damaged, bool reachedEnd = true)
        {
            CatalogEntryObservation good = ScriptedCatalogStore.Entry(_root, "good", new ExternalReferences("run", "test", "attempt"));
            ImmutableArray<CatalogEntryObservation> entries = damaged
                ? ImmutableArray.Create(good, new CatalogEntryObservation("damaged", CatalogEntryOutcome.Unreadable, null))
                : ImmutableArray.Create(good);
            return new HeldCatalogStore(() => { }, clock)
            { ReadAnswer = new CatalogRead(CatalogListingStatus.Listed, entries, reachedEnd) };
        }

        private void AssertDecoded(EnumerateResult answer, bool damaged, bool reachedEnd = true)
        {
            Assert.Equal(damaged ? EnumerateStatus.Partial : EnumerateStatus.Page, answer.Status);
            CatalogItem item = Assert.Single(answer.Items);
            Assert.Same(_root, item.Binding.Root);
            Assert.Equal("good", item.Binding.ExecutionId);
            Assert.Equal("run", item.ExternalReferences.Run);
            Assert.Equal("test", item.ExternalReferences.Test);
            Assert.Equal("attempt", item.ExternalReferences.Attempt);
            Assert.Equal(!damaged && reachedEnd, answer.TraversalComplete);
            if (reachedEnd) Assert.Null(answer.Continuation);
            else
            {
                Assert.NotNull(answer.Continuation);
                Assert.Equal(damaged ? "damaged" : "good", answer.Continuation.AfterKey);
            }
            Assert.Equal(damaged ? new[] { "damaged" } : new string[0], answer.DamagedKeys);
        }

        private static void AssertEmpty(EnumerateResult answer)
        {
            Assert.Empty(answer.Items);
            Assert.Empty(answer.DamagedKeys);
            Assert.Null(answer.Continuation);
            Assert.False(answer.TraversalComplete);
        }

        [Fact]
        public void EnumerateExecutions_RejectsLateFinalPages_AndDecodesAtTheLastPermittedTick()
        {
            var late = new EnumerateResult[2];
            for (int i = 0; i < late.Length; i++)
            {
                bool damaged = i == 1;
                bool reachedEnd = damaged;
                var clock = new UndeliveredTimerClock();
                HeldCatalogStore store = Store(clock, damaged, reachedEnd);
                ActivationCatalog subject = Subject(store, clock);
                EnumerateRequest healthyRequest = Request(clock);
                store.OnDelivery = () => clock.Advance(Bound - TimeSpan.FromTicks(1));
                EnumerateResult healthy = subject.EnumerateExecutions(healthyRequest, CancellationToken.None);
                Assert.Equal(healthyRequest.Cut, store.LastCut);
                Assert.Equal(TimeSpan.Zero, store.LastObservedElapsed);
                Assert.Equal(CutEnd.None, store.LastObservedEnd);
                Assert.Equal(Bound - TimeSpan.FromTicks(1), clock.GetElapsedTime(healthyRequest.Cut.EntryTimestamp));
                AssertDecoded(healthy, damaged, reachedEnd);

                EnumerateRequest lateRequest = Request(clock);
                store.OnDelivery = () => clock.Advance(Bound);
                late[i] = subject.EnumerateExecutions(lateRequest, CancellationToken.None);
                Assert.Equal(lateRequest.Cut, store.LastCut);
                Assert.Equal(TimeSpan.Zero, store.LastObservedElapsed);
                Assert.Equal(CutEnd.None, store.LastObservedEnd);
                Assert.Equal(Bound, clock.GetElapsedTime(lateRequest.Cut.EntryTimestamp));

                store.OnDelivery = null;
                AssertDecoded(subject.EnumerateExecutions(Request(clock), CancellationToken.None), damaged, reachedEnd);
                Assert.Equal(3, store.Reads);
            }
            Assert.Equal(new[] { EnumerateStatus.Expired, EnumerateStatus.Expired }, new[] { late[0].Status, late[1].Status });
            Assert.All(late, AssertEmpty);
        }

        [Fact]
        public void EnumerateExecutions_FinalAnswerChecksElapsedBeforeWithdrawal_AndReleasesItsCount()
        {
            var answers = new EnumerateResult[2];
            for (int i = 0; i < answers.Length; i++)
            {
                bool expired = i == 1;
                var clock = new UndeliveredTimerClock();
                HeldCatalogStore store = Store(clock, false);
                ActivationCatalog subject = Subject(store, clock);
                using (var withdrawal = new CancellationTokenSource())
                {
                    EnumerateRequest request = Request(clock);
                    store.OnDelivery = () => { if (expired) clock.Advance(Bound); withdrawal.Cancel(); };
                    answers[i] = subject.EnumerateExecutions(request, withdrawal.Token);
                    Assert.Equal(request.Cut, store.LastCut);
                    Assert.Equal(CutEnd.None, store.LastObservedEnd);
                    Assert.True(withdrawal.IsCancellationRequested);
                }
                store.OnDelivery = null;
                AssertDecoded(subject.EnumerateExecutions(Request(clock), CancellationToken.None), false);
                Assert.Equal(2, store.Reads);
            }
            Assert.Equal(new[] { EnumerateStatus.Cancelled, EnumerateStatus.Expired }, new[] { answers[0].Status, answers[1].Status });
            Assert.All(answers, AssertEmpty);
        }
    }
}
