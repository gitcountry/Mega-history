// ◆ Catalog request and returned-graph admission, a real-file window boundary and independent pool configuration.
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
using Xunit.Abstractions;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    public sealed class CatalogReadCapacityUnitTest
    {
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly StorageRoot _root = new StorageRoot("C:\\catalog-capacity");
        private readonly ITestOutputHelper _output;
        public CatalogReadCapacityUnitTest(ITestOutputHelper output) { _output = output; }

        private ActivationCatalog Subject(ICatalogStore store, int count, long bytes)
        {
            var history = new ScriptedHistory(new List<string>());
            var limits = new ExecutionReadAdmissionLimits(count, bytes, bytes, 65536, 131072, TimeSpan.FromMinutes(1));
            return new ActivationCatalog(_root, history, history, store, new ScriptedPause(), _clock,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(1048576, 64), limits);
        }

        private MonotonicCut Cut() { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        private EnumerateRequest Request(ExecutionSelector selector = null)
        { return new EnumerateRequest(_root, selector, 1, 65536, null, Cut()); }

        [Fact]
        public void EnumerateExecutions_AdmitsItsBorrowedRequestBeforeStore_AndRejectsAnOversizedReturnedGraph()
        {
            CatalogEntryObservation good = ScriptedCatalogStore.Entry(_root, "good", null);
            var store = new HeldCatalogStore(() => { }, _clock)
            { ReadAnswer = new CatalogRead(CatalogListingStatus.Listed, ImmutableArray.Create(good), true) };
            ActivationCatalog actual = Subject(store, 1, 32768);
            var large = new ExecutionSelector(new string('x', 20000), null);
            EnumerateResult denied = actual.EnumerateExecutions(Request(large), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Unavailable, denied.Status);
            Assert.Equal(0, store.Reads);
            Assert.Empty(denied.Items); Assert.Empty(denied.DamagedKeys);
            Assert.Null(denied.Continuation); Assert.False(denied.TraversalComplete);
            Assert.Equal("good", Assert.Single(actual.EnumerateExecutions(Request(), CancellationToken.None).Items).Binding.ExecutionId);

            // [Constraint] deliberately invalid producer reply: a borrowed large byte graph must be rejected before
            //   decoding, even though these bytes would otherwise merely become a damaged key.
            store.ReadAnswer = new CatalogRead(CatalogListingStatus.Listed,
                ImmutableArray.Create(new CatalogEntryObservation("large", CatalogEntryOutcome.Read, new byte[65536])), true);
            EnumerateResult oversized = actual.EnumerateExecutions(Request(), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Unavailable, oversized.Status);
            Assert.Empty(oversized.Items); Assert.Empty(oversized.DamagedKeys);
            Assert.Null(oversized.Continuation); Assert.False(oversized.TraversalComplete);
            store.ReadAnswer = new CatalogRead(CatalogListingStatus.Listed, ImmutableArray.Create(good), true);
            EnumerateResult healthy = actual.EnumerateExecutions(Request(), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, healthy.Status); Assert.True(healthy.TraversalComplete);
            Assert.Equal("good", Assert.Single(healthy.Items).Binding.ExecutionId);
            Assert.Equal(3, store.Reads);
        }

        [Fact]
        public void Read_RequiresTheWholeOwnedWindow_AndItsExactEnvelopeTraversesTheRealRows()
        {
            using (var root = new OwnedCatalogRoot())
            {
                bool succeeded = false;
                try
                {
                    var tail = new ScriptedWriteTail();
                    var store = new CatalogStore(root.Root, tail, _clock, 1);
                    foreach (string key in new[] { "z", "a", "m" })
                    {
                        var binding = new ExecutionBinding(root.Root, key, "act-" + key);
                        CatalogWrite written = store.Append(ActivationSpecimen.Grant(binding, 3), new CatalogItem(binding, null), Cut(), CancellationToken.None);
                        Assert.Equal(CatalogWriteStatus.Committed, written.Status);
                    }
                    // [Constraint] independently reduced from the documented logical charge model for W=1,
                    //   a 65536-byte raw allowance and this root's UTF-16 length. No subject charge helper is called.
                    long envelope = 344318L + 10L * root.Path.Length;
                    CatalogRead denied = store.Read(root.Root, null, 1, 65536, envelope - 1, Cut(), CancellationToken.None);
                    Assert.Equal(CatalogListingStatus.Unavailable, denied.Status);
                    Assert.Empty(denied.Entries); Assert.False(denied.ReachedEnd);
                    string after = null;
                    var seen = new List<string>();
                    for (int page = 0; page < 3; page++)
                    {
                        CatalogRead read = store.Read(root.Root, after, 1, 65536, envelope, Cut(), CancellationToken.None);
                        Assert.Equal(CatalogListingStatus.Listed, read.Status);
                        CatalogEntryObservation entry = Assert.Single(read.Entries);
                        Assert.Equal(CatalogEntryOutcome.Read, entry.Outcome);
                        CatalogItem decoded = CatalogEntryFormat.Decode(entry.Bytes, root.Root, entry.Key);
                        Assert.NotNull(decoded); Assert.Equal(entry.Key, decoded.Binding.ExecutionId);
                        seen.Add(entry.Key); after = entry.Key;
                        Assert.Equal(page == 2, read.ReachedEnd);
                    }
                    Assert.Equal(new[] { "a", "m", "z" }, seen.ToArray());
                    Assert.Equal(0, tail.Held);
                    succeeded = true;
                }
                finally
                {
                    if (!succeeded) { root.Preserve(); _output.WriteLine("retained catalog capacity inputs: " + root.Path); }
                }
            }
        }

        [Fact]
        public void Construction_RejectsNonpositiveKAndAnOverflowingIndependentPool_BeforeAnyRead()
        {
            var store = new HeldCatalogStore(() => { }, _clock);
            Assert.Throws<ArgumentException>(() => Subject(store, 1, 0));
            Assert.Throws<ArgumentException>(() => Subject(store, 1, -1));
            Assert.Throws<ArgumentException>(() => Subject(store, 2, long.MaxValue));
            Assert.Equal(0, store.Reads);
            EnumerateResult healthy = Subject(store, 1, 32768).EnumerateExecutions(Request(), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, healthy.Status); Assert.True(healthy.TraversalComplete);
            Assert.Equal(1, store.Reads);
        }
    }
}
