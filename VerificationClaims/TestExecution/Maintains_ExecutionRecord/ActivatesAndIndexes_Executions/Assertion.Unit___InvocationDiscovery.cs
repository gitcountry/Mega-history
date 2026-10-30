// ◆ Discovery and activation-read cases at their own unit, over scripted catalog and history protocols; not proof of
//   durable box discovery.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    public sealed class InvocationDiscoveryUnitTest
    {
        private static readonly StorageRoot Root = new StorageRoot("C:\\catalog-root");
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly List<string> _calls = new List<string>();
        private readonly ScriptedCatalogStore _catalog;
        private readonly ScriptedHistory _history;
        private readonly ActivationCatalog _subject;
        private readonly ExecutionReadPageBudget _pageBudget = new ExecutionReadPageBudget(1, 64 * 1024);
        private readonly ExecutionReadWorkBudget _workBudget = new ExecutionReadWorkBudget(1024 * 1024, 64);

        [Fact]
        public void ReadActivation_QualifiesOnlyAsciiAliases_AndRejectsAnotherUnicodeCasePin()
        {
            _catalog.MustNotBeUsed = true;
            foreach (bool ascii in new[] { true, false })
            {
                var binding = new ExecutionBinding(Root, ascii ? "exec-1" : "\u00c9xec-1", "act-1");
                var other = new ExecutionBinding(Root, ascii ? "EXEC-1" : "\u00e9xec-1", "act-1");
                var activation = new ActivationSnapshot(binding, "invocation-1", null, null, null, null, null, 1, "digest", 3);
                _history.Reads.Enqueue(new ReadExecutionResult(new ExecutionReadPage(new ExecutionHistoryPin(other, 1, 256, new string('a', 64)),
                    ExecutionReadSelection.ForSummary(), new ExecutionSummary(activation, null, null, 0, 0, 0, null, false))));
                Assert.Equal(ascii ? ReadActivationStatus.Found : ReadActivationStatus.Unavailable,
                    _subject.ReadActivation(new ReadActivationRequest(binding, "digest", Cut()), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void ReadActivation_AdvancesSummaryScanAtTheOriginalCut_AndReleasesItsCursor()
        {
            _catalog.MustNotBeUsed = true;
            ActivationSnapshot frozen = Activation("digest-scan");
            var cursor = new ExecutionReadCursor("activation-scan");
            ExecutionHistoryPin pin = ScriptedHistory.Pin(frozen);
            _history.Reads.Enqueue(new ReadExecutionResult(ReadExecutionStatus.Scanning, new ExecutionReadProgress(pin, 0, 80, cursor)));
            _history.Reads.Enqueue(new ReadExecutionResult(ReadExecutionStatus.Scanning, new ExecutionReadProgress(pin, 0, 160, cursor)));
            _history.Reads.Enqueue(ScriptedHistory.Found(frozen));
            MonotonicCut cut = Cut();
            ReadActivationResult answer = _subject.ReadActivation(new ReadActivationRequest(frozen.Binding, "digest-scan", cut), CancellationToken.None);
            Assert.Equal(ReadActivationStatus.Found, answer.Status);
            Assert.Same(frozen, answer.Activation);
            Assert.All(_history.Requests, read =>
            {
                Assert.Equal(ExecutionReadKind.Summary, read.Selection.Kind);
                Assert.Same(frozen.Binding, read.Binding);
                Assert.Equal(cut, read.Cut);
                Assert.Same(_pageBudget, read.PageBudget);
                Assert.Same(_workBudget, read.WorkBudget);
            });
            Assert.Same(cursor, _history.Requests[1].Continuation);
            Assert.Same(cursor, _history.Requests[2].Continuation);
            Assert.Same(cursor, Assert.Single(_history.Released));
        }

        [Fact]
        public void ReadActivation_EndedScanReleasesItsCursor_AndAFreshCallCanReadTheActivation()
        {
            ActivationSnapshot frozen = Activation("digest-expiry");
            var cursor = new ExecutionReadCursor("activation-expired");
            _history.Reads.Enqueue(new ReadExecutionResult(ReadExecutionStatus.Scanning,
                new ExecutionReadProgress(ScriptedHistory.Pin(frozen), 0, 80, cursor)));
            _history.OnRead = () => _clock.Advance(TimeSpan.FromSeconds(31));
            MonotonicCut original = Cut();
            Assert.Equal(ReadActivationStatus.Expired, _subject.ReadActivation(new ReadActivationRequest(frozen.Binding, "", original), CancellationToken.None).Status);
            Assert.Same(cursor, Assert.Single(_history.Released));
            _history.OnRead = null;
            _history.Reads.Enqueue(ScriptedHistory.Found(frozen));
            Assert.Equal(ReadActivationStatus.Found, _subject.ReadActivation(new ReadActivationRequest(frozen.Binding, "", Cut()), CancellationToken.None).Status);
            Assert.Null(_history.Requests[1].Continuation);
            Assert.Equal(original, _history.Requests[0].Cut);
        }
        private readonly ScriptedPause _pause = new ScriptedPause();

        public InvocationDiscoveryUnitTest()
        {
            _catalog = new ScriptedCatalogStore(_calls);
            _history = new ScriptedHistory(_calls);
            _subject = new ActivationCatalog(Root, _history, _history, _catalog, _pause, _clock, _pageBudget, _workBudget, ActivationSpecimen.CatalogReadLimits(1));
        }

        private MonotonicCut Cut() { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        private EnumerateRequest First(int maxItems) { return new EnumerateRequest(Root, null, maxItems, 1 << 20, null, Cut()); }
        private EnumerateRequest Next(EnumerateResult previous) { CatalogContinuation c = previous.Continuation; return new EnumerateRequest(c.Root, c.Selector, c.MaxItems, c.MaxBytes, c, Cut()); }
        private static CatalogEntryObservation Entry(string key) { return ScriptedCatalogStore.Entry(Root, key, new ExternalReferences("run-" + key, null, "")); }
        private static CatalogEntryObservation Unreadable(string key) { return new CatalogEntryObservation(key, CatalogEntryOutcome.Unreadable, null); }

        private ActivationSnapshot Activation(string digest)
        {
            ExecutionBinding binding = _subject.BindInvocation("inv-1");
            ActivateRequest request = ActivationSpecimen.Request(ActivationSpecimen.Grant(binding, 2), "inv-1", Cut());
            return ActivationSpecimen.Frozen(request, binding, digest, 2);
        }

        [Fact]
        public void EnumerateExecutions_AnswersPartial_WhenKnownIndexEntryCannotBeRead()
        {
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(true, Entry("k1"), Unreadable("k2"), Entry("k3")));
            EnumerateResult page = _subject.EnumerateExecutions(First(10), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Partial, page.Status);
            Assert.Equal(new[] { "k2" }, page.DamagedKeys);
            Assert.Equal(new[] { "k1", "k3" }, new[] { page.Items[0].Binding.ExecutionId, page.Items[1].Binding.ExecutionId });
            Assert.False(page.TraversalComplete);
        }

        // [Constraint] entry bytes that fail validation are damage too: torn bytes, or a valid entry of another root or
        //   filed under another key.
        [Fact]
        public void EnumerateExecutions_DisclosesEntriesFailingValidation_AsDamagedKeys()
        {
            CatalogEntryObservation good = Entry("k1");
            byte[] torn = new byte[good.Bytes.Length - 1];
            Array.Copy(good.Bytes, torn, torn.Length);
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(true,
                new CatalogEntryObservation("k1", CatalogEntryOutcome.Read, torn),
                ScriptedCatalogStore.Entry(new StorageRoot("C:\\other-root"), "k2", null),
                new CatalogEntryObservation("k3", CatalogEntryOutcome.Read, Entry("k4").Bytes),
                new CatalogEntryObservation("k5", CatalogEntryOutcome.Oversize, null)));
            EnumerateResult page = _subject.EnumerateExecutions(First(10), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Partial, page.Status);
            Assert.Equal(new[] { "k1", "k2", "k3", "k5" }, page.DamagedKeys);
            Assert.Empty(page.Items);
        }

        [Fact]
        public void EnumerateExecutions_CompletesTraversal_OnlyWhenEveryPageFromTheFirstKeyWasClean()
        {
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(false, Entry("k1"), Entry("k2")));
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(true, Entry("k3")));
            EnumerateResult first = _subject.EnumerateExecutions(First(2), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, first.Status);
            Assert.False(first.TraversalComplete);
            Assert.Equal("k2", first.Continuation.AfterKey);
            EnumerateResult last = _subject.EnumerateExecutions(Next(first), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, last.Status);
            Assert.True(last.TraversalComplete);
            Assert.Null(last.Continuation);
            Assert.Equal(new string[] { null, "k2" }, _catalog.ListedAfter);

            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(false, Unreadable("k1"), Entry("k2")));
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(true, Entry("k3")));
            EnumerateResult damaged = _subject.EnumerateExecutions(First(2), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Partial, damaged.Status);
            Assert.False(damaged.Continuation.CleanSoFar);
            EnumerateResult after = _subject.EnumerateExecutions(Next(damaged), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, after.Status);
            Assert.False(after.TraversalComplete);
        }

        // [Constraint] a listing stopped by its byte or item bound is an ordinary Page with a continuation; an absent
        //   index is an empty complete traversal.
        [Fact]
        public void EnumerateExecutions_AnswersPageWithContinuation_WhenListingStoppedAtBound()
        {
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(false, Entry("k1")));
            EnumerateResult bounded = _subject.EnumerateExecutions(First(5), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, bounded.Status);
            Assert.Empty(bounded.DamagedKeys);
            Assert.NotNull(bounded.Continuation);
            Assert.False(bounded.TraversalComplete);

            _catalog.Listings.Enqueue(new CatalogRead(CatalogListingStatus.IndexAbsent, System.Collections.Immutable.ImmutableArray<CatalogEntryObservation>.Empty, false));
            EnumerateResult none = _subject.EnumerateExecutions(First(5), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, none.Status);
            Assert.Empty(none.Items);
            Assert.True(none.TraversalComplete);
        }

        [Fact]
        public void EnumerateExecutions_RefusesRequestOrContinuationBoundToOtherRootSelectorOrLimits_BeforeListing()
        {
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(false, Entry("k1")));
            EnumerateResult first = _subject.EnumerateExecutions(First(1), CancellationToken.None);
            CatalogContinuation c = first.Continuation;
            Assert.Equal(EnumerateStatus.Refused, _subject.EnumerateExecutions(new EnumerateRequest(Root, null, 2, c.MaxBytes, c, Cut()), CancellationToken.None).Status);
            Assert.Equal(EnumerateStatus.Refused, _subject.EnumerateExecutions(new EnumerateRequest(Root, new ExecutionSelector("k9", null), 1, c.MaxBytes, c, Cut()), CancellationToken.None).Status);
            Assert.Equal(EnumerateStatus.Refused, _subject.EnumerateExecutions(new EnumerateRequest(new StorageRoot("C:\\other-root"), null, 1, c.MaxBytes, null, Cut()), CancellationToken.None).Status);
            Assert.Equal(EnumerateStatus.Refused, _subject.EnumerateExecutions(new EnumerateRequest(Root, null, 0, c.MaxBytes, null, Cut()), CancellationToken.None).Status);
            var foreignContinuation = new CatalogContinuation(new StorageRoot("C:\\other-root"), c.Selector, c.AfterKey, c.MaxItems, c.MaxBytes, c.FromStart, c.CleanSoFar);
            Assert.Equal(EnumerateStatus.Refused, _subject.EnumerateExecutions(new EnumerateRequest(Root, null, 1, c.MaxBytes, foreignContinuation, Cut()), CancellationToken.None).Status);
            Assert.Equal(EnumerateStatus.Refused, _subject.EnumerateExecutions(new EnumerateRequest(Root, null, 1, c.MaxBytes + 1, c, Cut()), CancellationToken.None).Status);
            Assert.Single(_catalog.ListedAfter);
        }

        [Fact]
        public void EnumerateExecutions_KeepsOnlySelectedItems_ButDisclosesEveryDamagedKey()
        {
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(true, Entry("k1"), Unreadable("k2"), Entry("k3")));
            EnumerateResult page = _subject.EnumerateExecutions(new EnumerateRequest(Root, new ExecutionSelector(null, new ExternalReferences("run-k3", null, null)), 10, 1 << 20, null, Cut()), CancellationToken.None);
            Assert.Single(page.Items);
            Assert.Equal("k3", page.Items[0].Binding.ExecutionId);
            Assert.Equal(new[] { "k2" }, page.DamagedKeys);
        }

        [Fact]
        public void ReadActivation_AnswersFound_WhenHistoryFoundButCatalogUnavailable()
        {
            _catalog.MustNotBeUsed = true;
            ActivationSnapshot frozen = Activation("digest-1");
            _history.Reads.Enqueue(ScriptedHistory.Found(frozen));
            ReadActivationResult read = _subject.ReadActivation(new ReadActivationRequest(frozen.Binding, "", Cut()), CancellationToken.None);
            Assert.Equal(ReadActivationStatus.Found, read.Status);
            Assert.Same(frozen, read.Activation);
            Assert.Equal(new[] { "history.read" }, _calls);
        }

        [Fact]
        public void ReadActivation_AuthenticatesAssertedDigest_AndAnswersAbsent()
        {
            ActivationSnapshot frozen = Activation("digest-1");
            _history.Reads.Enqueue(ScriptedHistory.Found(frozen));
            Assert.Equal(ReadActivationStatus.Found, _subject.ReadActivation(new ReadActivationRequest(frozen.Binding, "digest-1", Cut()), CancellationToken.None).Status);
            _history.Reads.Enqueue(ScriptedHistory.Found(frozen));
            ReadActivationResult mismatch = _subject.ReadActivation(new ReadActivationRequest(frozen.Binding, "digest-2", Cut()), CancellationToken.None);
            Assert.Equal(ReadActivationStatus.Refused, mismatch.Status);
            Assert.Equal(RefusalExplanation.DigestMismatch, mismatch.Refusal);
            Assert.Null(mismatch.Activation);
            Assert.Equal(ReadActivationStatus.Absent, _subject.ReadActivation(new ReadActivationRequest(frozen.Binding, "", Cut()), CancellationToken.None).Status);
        }

        // [Constraint] Changing is re-read only after one pause each time: settled reads answer, and when the pauses
        //   carry the controlled clock past the cut the answer is Expired with no read after the lapse.
        [Fact]
        public void ReadActivation_PausesBetweenChangingReads_UntilSettledOrCut()
        {
            ActivationSnapshot frozen = Activation("digest-1");
            _history.Reads.Enqueue(ScriptedHistory.Status(ReadExecutionStatus.Changing, RefusalExplanation.None));
            _history.Reads.Enqueue(ScriptedHistory.Status(ReadExecutionStatus.Changing, RefusalExplanation.None));
            _history.Reads.Enqueue(ScriptedHistory.Found(frozen));
            Assert.Equal(ReadActivationStatus.Found, _subject.ReadActivation(new ReadActivationRequest(frozen.Binding, "", Cut()), CancellationToken.None).Status);
            Assert.Equal(3, _calls.Count);
            Assert.Equal(2, _pause.Pauses);

            _calls.Clear();
            MonotonicCut cut = Cut();
            for (int i = 0; i < 4; i++) _history.Reads.Enqueue(ScriptedHistory.Status(ReadExecutionStatus.Changing, RefusalExplanation.None));
            _pause.OnPause = () => _clock.Advance(TimeSpan.FromSeconds(11));
            Assert.Equal(ReadActivationStatus.Expired, _subject.ReadActivation(new ReadActivationRequest(frozen.Binding, "", cut), CancellationToken.None).Status);
            Assert.Equal(3, _calls.Count);
            Assert.Equal(5, _pause.Pauses);
        }

        // [Constraint] MaxBytes below one maximal entry is refused before listing; exactly one maximal entry is a valid
        //   budget.
        [Fact]
        public void EnumerateExecutions_RefusesBudgetBelowOneMaximalEntry_AndAcceptsExactlyOne()
        {
            Assert.Equal(EnumerateStatus.Refused, _subject.EnumerateExecutions(new EnumerateRequest(Root, null, 5, CatalogEntryFormat.MaxEntryBytes - 1, null, Cut()), CancellationToken.None).Status);
            Assert.Empty(_catalog.ListedAfter);
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(true, Entry("k1")));
            EnumerateResult page = _subject.EnumerateExecutions(new EnumerateRequest(Root, null, 5, CatalogEntryFormat.MaxEntryBytes, null, Cut()), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, page.Status);
            Assert.Single(page.Items);
        }

        private static int IndexOf(byte[] haystack, byte[] needle)
        {
            for (int i = 0; i + needle.Length <= haystack.Length; i++)
            {
                int j = 0;
                while (j < needle.Length && haystack[i + j] == needle[j]) j++;
                if (j == needle.Length) return i;
            }
            return -1;
        }

        // [Constraint] the entry digest alone: same length, root, key and structure; one character of Run changed.
        [Fact]
        public void EnumerateExecutions_DisclosesEntryWhoseRunCharacterChanged_AsDamaged()
        {
            byte[] bytes = (byte[])Entry("k1").Bytes.Clone();
            int run = IndexOf(bytes, System.Text.Encoding.Unicode.GetBytes("run-k1"));
            Assert.True(run > 0, "the Run text was not found in the entry");
            bytes[run] = (byte)'s';
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(true, new CatalogEntryObservation("k1", CatalogEntryOutcome.Read, bytes)));
            EnumerateResult page = _subject.EnumerateExecutions(First(10), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Partial, page.Status);
            Assert.Equal(new[] { "k1" }, page.DamagedKeys);
        }

        // [Constraint] ExecutionBinding declares ids that differ only in ASCII letter case to be one execution: a
        //   selector or continuation naming an execution under an alias spelling is the same selection, and an entry
        //   stored with a capitalized id is filed under, and valid for, the lower spelling. The stored spelling is
        //   returned unchanged.
        [Fact]
        public void EnumerateExecutions_SelectsAnExecutionByAnAliasSpelling_AndAcceptsTheContinuationOfAnAliasSelector()
        {
            CatalogEntryObservation capitalized = new CatalogEntryObservation("k2-cap", CatalogEntryOutcome.Read,
                CatalogEntryFormat.Encode(new CatalogItem(new ExecutionBinding(Root, "K2-Cap", "act-k2"), new ExternalReferences("run-k2", null, ""))));
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(false, Entry("k1"), capitalized));
            EnumerateResult first = _subject.EnumerateExecutions(new EnumerateRequest(Root, new ExecutionSelector("k2-CAP", null), 10, 1 << 20, null, Cut()), CancellationToken.None);

            Assert.Equal(EnumerateStatus.Page, first.Status);
            Assert.Empty(first.DamagedKeys);
            Assert.Equal("K2-Cap", first.Items.Single().Binding.ExecutionId);
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(true));
            CatalogContinuation continuation = first.Continuation;
            EnumerateResult next = _subject.EnumerateExecutions(new EnumerateRequest(Root, new ExecutionSelector("K2-cap", null), continuation.MaxItems, continuation.MaxBytes, continuation, Cut()), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, next.Status);
        }

        [Fact]
        public void EnumerateExecutions_KeepsDistinctIdsNonAsciiLookalikesAndOtherKeysApart()
        {
            CatalogEntryObservation misfiled = new CatalogEntryObservation("other-key", CatalogEntryOutcome.Read,
                CatalogEntryFormat.Encode(new CatalogItem(new ExecutionBinding(Root, "K2-Cap", "act-k2"), new ExternalReferences("run-k2", null, ""))));
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(true, Entry("k2"), Entry("k20"), misfiled));
            EnumerateResult page = _subject.EnumerateExecutions(new EnumerateRequest(Root, new ExecutionSelector("K2", null), 10, 1 << 20, null, Cut()), CancellationToken.None);

            Assert.Equal(new[] { "k2" }, page.Items.Select(i => i.Binding.ExecutionId).ToArray());
            Assert.Equal(new[] { "other-key" }, page.DamagedKeys);
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(true, Entry("k2")));
            Assert.Empty(_subject.EnumerateExecutions(new EnumerateRequest(Root, new ExecutionSelector("k\u0131", null), 10, 1 << 20, null, Cut()), CancellationToken.None).Items);
            _catalog.Listings.Enqueue(ScriptedCatalogStore.Listed(false, Entry("k1")));
            EnumerateResult bounded = _subject.EnumerateExecutions(new EnumerateRequest(Root, new ExecutionSelector("k1", null), 1, 1 << 20, null, Cut()), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Refused, _subject.EnumerateExecutions(new EnumerateRequest(Root, new ExecutionSelector("k2", null), 1, 1 << 20, bounded.Continuation, Cut()), CancellationToken.None).Status);
        }
    }
}
