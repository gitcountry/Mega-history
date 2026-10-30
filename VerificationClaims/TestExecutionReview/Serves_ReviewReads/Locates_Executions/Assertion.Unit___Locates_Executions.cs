// ◆ Unit cases for ExecutionDiscovery over a scripted catalog page and scripted owner reads: the page passes through
//   unchanged (status, completeness, continuation) and each listed execution carries its own readiness.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    public sealed class Locates_ExecutionsUnitTest
    {
        private static readonly ReviewReadLimits Limits = new ReviewReadLimits(2, 16000000, 128, 1048576,
            8000000, 7, 65536, 65536, 65536, 65536, 262144);
        private static readonly ExecutionBinding A = RecordAnswers.Binding("exec-a1", "act-a");
        private static readonly ExecutionBinding B = RecordAnswers.Binding("exec-b2", "act-b");
        private static readonly ExecutionBinding C = RecordAnswers.Binding("exec-c3", "act-c");
        private static readonly ExecutionSelector Selector = new ExecutionSelector(null, new ExternalReferences("run-4", null, null));
        private static readonly MonotonicCut Cut = new MonotonicCut(4200, TimeSpan.FromSeconds(30));

        private static EnumerateResult PageOf(EnumerateStatus status, bool complete, CatalogContinuation next, params ExecutionBinding[] listed)
        {
            var items = new CatalogItem[listed.Length];
            for (int i = 0; i < listed.Length; i++) items[i] = new CatalogItem(listed[i], new ExternalReferences("run-4", "test-" + i, null));
            return new EnumerateResult(status, ImmutableArray.Create(items), complete, next, status == EnumerateStatus.Partial ? ImmutableArray.Create("key-damaged") : ImmutableArray<string>.Empty);
        }

        private static CatalogContinuation Next(string afterKey)
        {
            return new CatalogContinuation(RecordAnswers.Root, Selector, afterKey, 3, 1024 * 1024, true, true);
        }

        private static LocateRequest Request(CatalogContinuation continuation)
        {
            return new LocateRequest(RecordAnswers.Root, Selector, 3, 1024 * 1024, continuation, Cut);
        }

        private static LocateAnswer Locate(ListedRecordReads reads, LocateRequest request, CancellationToken cancellation)
        {
            return UnitFactory.Create(reads, reads, Limits).LocateExecutions(request, cancellation);
        }

        [Fact]
        public void LocateExecutions_TooSmallDeclaredProfileReadsNothing_AndASufficientProfileKeepsTheSamePage()
        {
            var reads = new ListedRecordReads(PageOf(EnumerateStatus.Page, true, null, A));
            reads.Answer(A, RecordAnswers.Published(A));
            var small = new ReviewReadLimits(1, 1024, 128, 1048576, 8000000, 7,
                65536, 65536, 65536, 65536, 262144);
            AssertEmpty(LocateStatus.Unavailable,
                UnitFactory.Create(reads, reads, small).LocateExecutions(Request(null), CancellationToken.None));
            Assert.Empty(reads.Calls);
            LocateAnswer healthy = Locate(reads, Request(null), CancellationToken.None);
            Assert.Equal(LocateStatus.Page, healthy.Status);
            Assert.True(healthy.TraversalComplete);
            Assert.Same(A, Assert.Single(healthy.Items).Item.Binding);
            Assert.Equal(ReadinessKind.Published, healthy.Items[0].Readiness.Kind);
        }

        private static void AssertEmpty(LocateStatus status, LocateAnswer answer)
        {
            Assert.True(status == answer.Status, "expected " + status + " but was " + answer.Status);
            Assert.False(answer.Items.IsDefault);
            Assert.Empty(answer.Items);
            Assert.False(answer.TraversalComplete);
            Assert.Null(answer.Continuation);
        }

        [Fact]
        public void LocateExecutions_AnActiveCallKeepsItsOwnQuota_AndASourceFaultReleasesItForHealthyProgress()
        {
            var limits = new ReviewReadLimits(1, 16000000, 128, 1048576, 8000000, 7,
                65536, 65536, 65536, 65536, 262144);
            var reads = new ListedRecordReads(PageOf(EnumerateStatus.Page, true, null, A));
            var peerReads = new ListedRecordReads(PageOf(EnumerateStatus.Page, true, null, B));
            reads.Answer(A, RecordAnswers.Published(A));
            peerReads.Answer(B, RecordAnswers.Published(B));
            ILocateExecutions subject = UnitFactory.Create(reads, reads, limits);
            ILocateExecutions peer = UnitFactory.Create(peerReads, peerReads, limits);
            LocateAnswer denied = null, independent = null;
            var fault = new InvalidOperationException("the active catalog answer failed");
            using (var caller = new CancellationTokenSource())
            {
                reads.BeforeCatalogAnswer = () =>
                {
                    denied = subject.LocateExecutions(Request(null), caller.Token);
                    independent = peer.LocateExecutions(Request(null), caller.Token);
                    throw fault;
                };
                try
                {
                    Assert.Same(fault, Assert.Throws<InvalidOperationException>(
                        () => subject.LocateExecutions(Request(null), caller.Token)));
                }
                finally { reads.BeforeCatalogAnswer = null; }

                AssertEmpty(LocateStatus.Unavailable, denied);
                Assert.Equal(LocateStatus.Page, independent.Status);
                Assert.Same(B, Assert.Single(independent.Items).Item.Binding);
                Assert.Equal(ReadinessKind.Published, independent.Items[0].Readiness.Kind);
                LocateAnswer healthy = subject.LocateExecutions(Request(null), caller.Token);
                Assert.Equal(LocateStatus.Page, healthy.Status);
                Assert.True(healthy.TraversalComplete);
                Assert.Same(A, Assert.Single(healthy.Items).Item.Binding);
                Assert.Equal(ReadinessKind.Published, healthy.Items[0].Readiness.Kind);
                Assert.Equal(3, reads.Calls.Length);
                Assert.Equal(2, peerReads.Calls.Length);
                foreach (OwnerCall call in reads.Calls)
                {
                    Assert.Equal(Cut.EntryTimestamp, call.Cut.EntryTimestamp);
                    Assert.Equal(Cut.Bound, call.Cut.Bound);
                    Assert.Equal(caller.Token, call.Token);
                }
            }
        }


        // [Constraint] the request reaches the catalog unchanged; each listed item, in listing order, carries the
        //   readiness of its own binding's answers, read under the request's cut and token; the page's status,
        //   completeness and continuation come back as the catalog gave them.
        [Fact]
        public void LocateExecutions_AttachesEachListedExecutionsOwnReadiness_AndReturnsThePageUnchanged()
        {
            CatalogContinuation previous = Next("key-0");
            CatalogContinuation next = Next("key-3");
            var reads = new ListedRecordReads(PageOf(EnumerateStatus.Page, false, next, A, B, C));
            OwnerAnswers published = RecordAnswers.Published(A);
            OwnerAnswers running = RecordAnswers.Running(B);
            OwnerAnswers absent = RecordAnswers.ActivationAbsent(C);
            reads.Answer(A, published);
            reads.Answer(B, running);
            reads.Answer(C, absent);

            using (var caller = new CancellationTokenSource())
            {
                LocateAnswer answer = Locate(reads, Request(previous), caller.Token);

                Assert.Equal(LocateStatus.Page, answer.Status);
                Assert.False(answer.TraversalComplete);
                Assert.Same(next, answer.Continuation);
                Assert.Equal(3, answer.Items.Length);
                for (int i = 0; i < 3; i++) Assert.Same(reads.Page.Items[i], answer.Items[i].Item);
                Assert.Same(published.Derived, answer.Items[0].Readiness);
                Assert.Same(running.Derived, answer.Items[1].Readiness);
                Assert.Same(absent.Derived, answer.Items[2].Readiness);

                Assert.Same(RecordAnswers.Root, reads.Requested.Root);
                Assert.Same(Selector, reads.Requested.Selector);
                Assert.Equal(3, reads.Requested.MaxItems);
                Assert.Equal(1024 * 1024, reads.Requested.MaxBytes);
                Assert.Same(previous, reads.Requested.Continuation);
                foreach (OwnerCall call in reads.Calls)
                {
                    Assert.Equal(Cut.EntryTimestamp, call.Cut.EntryTimestamp);
                    Assert.Equal(Cut.Bound, call.Cut.Bound);
                    Assert.Equal(caller.Token, call.Token);
                    if (call.Binding != null) Assert.Contains(call.Binding, new[] { A, B, C });
                }
                Assert.Equal(4, reads.Calls.Length);
            }
        }

        // [Constraint] a Partial page is disclosed as Partial with the readiness of what it did list; it never
        //   completes a traversal.
        [Fact]
        public void LocateExecutions_DisclosesPartial_WithTheListedExecutionsReadiness()
        {
            var reads = new ListedRecordReads(PageOf(EnumerateStatus.Partial, false, Next("key-9"), A));
            OwnerAnswers published = RecordAnswers.Published(A);
            reads.Answer(A, published);

            LocateAnswer answer = Locate(reads, Request(null), CancellationToken.None);

            Assert.Equal(LocateStatus.Partial, answer.Status);
            Assert.False(answer.TraversalComplete);
            Assert.Same(published.Derived, answer.Items[0].Readiness);
        }

        // [Constraint] a Partial page names each damaged catalog key it skipped, in the catalog's order, beside the
        //   executions it did list; a clean page and a failed listing name none.
        [Fact]
        public void LocateExecutions_DisclosesEachDamagedKeyOfAPartialPage_AndNoneOtherwise()
        {
            var partialPage = new EnumerateResult(EnumerateStatus.Partial, ImmutableArray.Create(new CatalogItem(A, null)), false,
                Next("key-7"), ImmutableArray.Create("key-2", "key-5"));
            var partial = new ListedRecordReads(partialPage);
            partial.Answer(A, RecordAnswers.Published(A));
            var clean = new ListedRecordReads(PageOf(EnumerateStatus.Page, true, null, A));
            clean.Answer(A, RecordAnswers.Published(A));
            var refused = new ListedRecordReads(new EnumerateResult(EnumerateStatus.Refused, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray.Create("key-9")));

            LocateAnswer disclosed = Locate(partial, Request(null), CancellationToken.None);
            LocateAnswer none = Locate(clean, Request(null), CancellationToken.None);
            LocateAnswer failed = Locate(refused, Request(null), CancellationToken.None);

            Assert.Equal(LocateStatus.Partial, disclosed.Status);
            Assert.Equal(new[] { "key-2", "key-5" }, disclosed.DamagedKeys);
            Assert.Same(A, Assert.Single(disclosed.Items).Item.Binding);
            Assert.False(none.DamagedKeys.IsDefault);
            Assert.Empty(none.DamagedKeys);
            Assert.Equal(LocateStatus.Refused, failed.Status);
            Assert.False(failed.DamagedKeys.IsDefault);
            Assert.Empty(failed.DamagedKeys);
        }

        // [Constraint] an empty page claims absence (TraversalComplete) only when the catalog's complete clean
        //   traversal does; an empty filtered page in mid-traversal does not, and keeps its continuation.
        [Fact]
        public void LocateExecutions_ClaimsACompleteTraversal_OnlyWhenTheCatalogDoes()
        {
            CatalogContinuation next = Next("key-6");
            var complete = new ListedRecordReads(PageOf(EnumerateStatus.Page, true, null));
            var midway = new ListedRecordReads(PageOf(EnumerateStatus.Page, false, next));

            LocateAnswer none = Locate(complete, Request(null), CancellationToken.None);
            LocateAnswer notYet = Locate(midway, Request(null), CancellationToken.None);

            Assert.Equal(LocateStatus.Page, none.Status);
            Assert.Empty(none.Items);
            Assert.True(none.TraversalComplete);
            Assert.Equal(LocateStatus.Page, notYet.Status);
            Assert.Empty(notYet.Items);
            Assert.False(notYet.TraversalComplete);
            Assert.Same(next, notYet.Continuation);
        }

        // [Constraint] each failed listing keeps its own status, lists nothing and reads no record.
        [Fact]
        public void LocateExecutions_KeepsTheCatalogsFailure_WithNothingListedOrRead()
        {
            EnumerateStatus[] failed = { EnumerateStatus.Refused, EnumerateStatus.Unavailable, EnumerateStatus.Expired, EnumerateStatus.Cancelled };
            LocateStatus[] expected = { LocateStatus.Refused, LocateStatus.Unavailable, LocateStatus.Expired, LocateStatus.Cancelled };

            for (int i = 0; i < failed.Length; i++)
            {
                var reads = new ListedRecordReads(new EnumerateResult(failed[i], ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty));
                AssertEmpty(expected[i], Locate(reads, Request(null), CancellationToken.None));
                Assert.Single(reads.Calls);
            }
        }

        // [Constraint] owner reads that answer Expired (the cut lapsed during the page) leave that item's readiness the
        //   rules' Unavailable(ReadFailed), while an item read before it keeps its observed readiness.
        [Fact]
        public void LocateExecutions_AttachesTheUnreadableReadiness_ForAnItemWhoseReadsExpired()
        {
            var reads = new ListedRecordReads(PageOf(EnumerateStatus.Page, true, null, A, B));
            OwnerAnswers published = RecordAnswers.Published(A);
            OwnerAnswers expired = RecordAnswers.Unreadable(B);
            reads.Answer(A, published);
            reads.Answer(B, expired);

            LocateAnswer answer = Locate(reads, Request(null), CancellationToken.None);

            Assert.Equal(ReadinessKind.Published, answer.Items[0].Readiness.Kind);
            Assert.Same(expired.Derived, answer.Items[1].Readiness);
            Assert.Equal(ReadinessUnavailable.ReadFailed, answer.Items[1].Readiness.Unavailable);
            Assert.True(answer.TraversalComplete);
        }

        [Fact]
        public void LocateExecutions_RefusesAMissingRequest_WithNothingRead()
        {
            var reads = new ListedRecordReads(PageOf(EnumerateStatus.Page, true, null, A));

            AssertEmpty(LocateStatus.Refused, Locate(reads, null, CancellationToken.None));
            Assert.Empty(reads.Calls);
        }

        [Fact]
        public void LocateExecutions_AnswersUnavailable_WhenTheCatalogAnswersNothing()
        {
            var reads = new ListedRecordReads(null);

            AssertEmpty(LocateStatus.Unavailable, Locate(reads, Request(null), CancellationToken.None));
        }

        // [Constraint] a listed item without a binding reads nothing and an owner answering nothing derives nothing:
        //   both are Unavailable(ReadFailed), while the other items keep their own readiness.
        [Fact]
        public void LocateExecutions_AttachesUnavailable_ForAnItemWithoutABinding_OrAnOwnerAnsweringNothing()
        {
            var page = new EnumerateResult(EnumerateStatus.Page, ImmutableArray.Create(new CatalogItem(null, null), new CatalogItem(A, null), new CatalogItem(B, null)), true, null, ImmutableArray<string>.Empty);
            var reads = new ListedRecordReads(page);
            OwnerAnswers running = RecordAnswers.Running(A);
            OwnerAnswers published = RecordAnswers.Published(B);
            reads.Answer(A, new OwnerAnswers(running.History, running.Evidence, null, running.Derived));
            reads.Answer(B, published);

            LocateAnswer answer = Locate(reads, Request(null), CancellationToken.None);

            Assert.Equal(ReadinessKind.Unavailable, answer.Items[0].Readiness.Kind);
            Assert.Equal(ReadinessUnavailable.ReadFailed, answer.Items[0].Readiness.Unavailable);
            Assert.Equal(ReadinessKind.Unavailable, answer.Items[1].Readiness.Kind);
            Assert.Equal(ReadinessUnavailable.ReadFailed, answer.Items[1].Readiness.Unavailable);
            Assert.Same(published.Derived, answer.Items[2].Readiness);
            Assert.Equal(3, reads.Calls.Length);
        }

        [Fact]
        public void UnitFactoryCreate_BuildsANewWorkingDiscoveryOnEachCall()
        {
            var reads = new ListedRecordReads(PageOf(EnumerateStatus.Page, true, null, A));
            reads.Answer(A, RecordAnswers.Running(A));
            ILocateExecutions first = UnitFactory.Create(reads, reads, Limits);
            ILocateExecutions second = UnitFactory.Create(reads, reads, Limits);

            Assert.NotSame(first, second);
            Assert.Equal(ReadinessKind.Running, first.LocateExecutions(Request(null), CancellationToken.None).Items[0].Readiness.Kind);
        }
    }
}
