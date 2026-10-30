// ◆ Real-file unit cases for CatalogStore on an owned root: append-once entries, ordinal listing with bounds and
//   restart, per-key faults, tail lifetime and cut handling. Logical time is controlled.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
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
    // [Constraint] entry files are found by listing the owned root, never by a private name; the write tail is a
    //   scripted admission (the real authority join is M1).
    public sealed class CatalogStoreUnitTest : IDisposable
    {
        private readonly OwnedCatalogRoot _root = new OwnedCatalogRoot();
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly ScriptedWriteTail _tail = new ScriptedWriteTail();
        private readonly ITestOutputHelper _output;
        public CatalogStoreUnitTest(ITestOutputHelper output) { _output = output; }

        public void Dispose() { _root.Dispose(); }

        private CatalogStore NewStore() { return new CatalogStore(_root.Root, _tail, _clock, 16); }
        private MonotonicCut Cut() { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        private CatalogItem Item(string key, string run) { return new CatalogItem(new ExecutionBinding(_root.Root, key, "act-" + key), new ExternalReferences(run, null, "")); }
        private WriterGrant Grant(CatalogItem item) { return ActivationSpecimen.Grant(item.Binding, 3); }

        private CatalogWriteStatus Append(CatalogStore store, CatalogItem item) { return store.Append(Grant(item), item, Cut(), CancellationToken.None).Status; }
        private CatalogRead List(CatalogStore store, string afterKey, int maxItems, long maxBytes) { return store.Read(_root.Root, afterKey, maxItems, maxBytes, 8L * 1024 * 1024, Cut(), CancellationToken.None); }

        [Fact]
        public void Read_UsesTheSmallerOwnerWindow_AndStillTraversesEveryOrdinalKey()
        {
            var store = new CatalogStore(_root.Root, _tail, _clock, 2);
            foreach (string key in new[] { "_key", "0key" }) Assert.Equal(CatalogWriteStatus.Committed, Append(store, Item(key, "run")));
            Assert.True(List(store, null, 10, 1 << 20).ReachedEnd);
            foreach (string key in new[] { "z-key", "b-key", "a-key" }) Assert.Equal(CatalogWriteStatus.Committed, Append(store, Item(key, "run")));
            var seen = new List<string>();
            string after = null;
            bool ended;
            do
            {
                CatalogRead page = List(store, after, 10, 1 << 20);
                Assert.Equal(CatalogListingStatus.Listed, page.Status);
                Assert.InRange(page.Entries.Length, 1, 2);
                seen.AddRange(page.Entries.Select(e => e.Key));
                after = page.Entries[page.Entries.Length - 1].Key;
                ended = page.ReachedEnd;
                Assert.Equal(seen.Count == 5, ended);
            } while (!ended);
            Assert.Equal(new[] { "0key", "_key", "a-key", "b-key", "z-key" }, seen.ToArray());
        }

        [Fact]
        public void PublicPages_KeepRequestLimitsAndPartialHistory_AcrossSmallerOwnerWindows()
        {
            var store = new CatalogStore(_root.Root, _tail, _clock, 2);
            foreach (string key in new[] { "z-key", "y-key", "n-key", "b-key", "a-key", "_key", "0key" }) Assert.Equal(CatalogWriteStatus.Committed, Append(store, Item(key, "run")));
            string damaged = _root.Files().OrderBy(p => p, StringComparer.Ordinal).ElementAt(2);
            using (var file = new FileStream(damaged, FileMode.Open, FileAccess.Write)) file.SetLength(CatalogEntryFormat.MaxEntryBytes + 1L);
            var history = new ScriptedHistory(new List<string>());
            var catalog = new ActivationCatalog(_root.Root, history, history, store, new ScriptedPause(), _clock,
                new ExecutionReadPageBudget(1, 64 * 1024), new ExecutionReadWorkBudget(1024 * 1024, 64), ActivationSpecimen.CatalogReadLimits(1));
            CatalogContinuation next = null;
            var items = new List<string>();
            var faults = new List<string>();
            int pages = 0;
            do
            {
                EnumerateResult page = catalog.EnumerateExecutions(new EnumerateRequest(_root.Root, null, 10, 1 << 20, next, Cut()), CancellationToken.None);
                Assert.True(page.Status == EnumerateStatus.Page || page.Status == EnumerateStatus.Partial);
                items.AddRange(page.Items.Select(i => i.Binding.ExecutionId));
                faults.AddRange(page.DamagedKeys);
                next = page.Continuation;
                if (next != null) { Assert.Equal(10, next.MaxItems); Assert.Equal(1 << 20, next.MaxBytes); }
                Assert.False(page.TraversalComplete);
                pages++;
            } while (next != null);
            Assert.Equal(4, pages);
            Assert.Equal(new[] { "0key", "_key", "b-key", "n-key", "y-key", "z-key" }, items.ToArray());
            Assert.Equal(new[] { "a-key" }, faults.ToArray());
        }

        [Fact]
        public void ListingExpiryOrWithdrawal_StopsDuringEnumeration_WithoutReportingAnEnd()
        {
            CatalogStore writer = NewStore();
            foreach (string key in new[] { "z-key", "y-key", "n-key", "b-key", "a-key", "_key", "0key" }) Assert.Equal(CatalogWriteStatus.Committed, Append(writer, Item(key, "run")));
            foreach (bool cancel in new[] { false, true })
            {
                using (var source = new CancellationTokenSource())
                {
                    var clock = new ListingStepClock(reading => { if (cancel && reading == 4) source.Cancel(); });
                    var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(cancel ? 100 : 3));
                    var store = new CatalogStore(_root.Root, _tail, clock, 2);
                    CatalogRead read = store.Read(_root.Root, null, 10, 1 << 20, 8L * 1024 * 1024, cut, source.Token);
                    Assert.Equal(cancel ? CatalogListingStatus.Unavailable : CatalogListingStatus.Expired, read.Status);
                    Assert.Empty(read.Entries);
                    Assert.False(read.ReachedEnd);
                    Assert.InRange(clock.Readings, 4, 5);
                }
            }
            Assert.Equal(2, List(new CatalogStore(_root.Root, _tail, _clock, 2), null, 10, 1 << 20).Entries.Length);
        }

        [Fact]
        public void RealFixedWindow_ReportsScaledDirectoryAllocationAndOriginalCutCompletion()
        {
            AppDomain.MonitoringIsEnabled = true;
            CatalogStore writer = NewStore();
            int created = 0;
            foreach (int count in new[] { 64, 1024 })
            {
                while (created < count)
                {
                    string key = "scale-" + created.ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
                    Assert.Equal(CatalogWriteStatus.Committed, Append(writer, Item(key, "run")));
                    created++;
                }
                TimeProvider time = TimeProvider.System;
                var reader = new CatalogStore(_root.Root, _tail, time, 2);
                Assert.Equal(CatalogListingStatus.Listed, reader.Read(_root.Root, null, 10, 1 << 20, 8L * 1024 * 1024,
                    new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None).Status);
                long before = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
                var watch = Stopwatch.StartNew();
                CatalogRead read = reader.Read(_root.Root, null, 10, 1 << 20, 8L * 1024 * 1024, new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None);
                watch.Stop();
                long allocated = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - before;
                Assert.Equal(CatalogListingStatus.Listed, read.Status);
                Assert.False(read.ReachedEnd);
                Assert.Equal(new[] { "scale-000000", "scale-000001" }, read.Entries.Select(e => e.Key).ToArray());
                _output.WriteLine("directory={0}; window=2; returned={1}; allocated={2}; elapsedMs={3}; AppDomain cumulative allocation, not live peak", count, read.Entries.Length, allocated, watch.Elapsed.TotalMilliseconds);
            }
        }

        [Fact]
        public void Append_ThenRead_ListsEntriesOnceInOrdinalKeyOrder_AfterRestart()
        {
            CatalogStore store = NewStore();
            bool[] entryWrittenBeforeRelease = new bool[1];
            _tail.OnDispose = () => entryWrittenBeforeRelease[0] = _root.Files().Any(f => f.EndsWith("\\0key.entry", StringComparison.Ordinal));
            // [Constraint] ordinal order: '0' < '_' < 'a' by code unit; culture order would put '_' first.
            foreach (string key in new[] { "b-key", "_key", "a-key", "0key" }) Assert.Equal(CatalogWriteStatus.Committed, Append(store, Item(key, "run-" + key)));
            CatalogRead read = List(NewStore(), null, 10, 1 << 20);
            Assert.Equal(CatalogListingStatus.Listed, read.Status);
            Assert.True(read.ReachedEnd);
            Assert.Equal(new[] { "0key", "_key", "a-key", "b-key" }, read.Entries.Select(e => e.Key).ToArray());
            Assert.All(read.Entries, e => Assert.Equal(CatalogEntryOutcome.Read, e.Outcome));
            CatalogItem decoded = CatalogEntryFormat.Decode(read.Entries[2].Bytes, _root.Root, "a-key");
            Assert.Equal("run-a-key", decoded.ExternalReferences.Run);
            Assert.Equal("act-a-key", decoded.Binding.ActivationId);
            Assert.Equal(4, _root.Files().Length);
            Assert.Equal(0, _tail.Held);
            Assert.Equal(4, _tail.Disposals);
            Assert.True(entryWrittenBeforeRelease[0], "the tail was given back before the entry was written");
            Assert.Equal("0key", _tail.LastPresented.Binding.ExecutionId);
        }

        [Fact]
        public void Append_AnswersExistingForEqualEntry_AndConflictForDifferent_NeverRewriting()
        {
            CatalogStore store = NewStore();
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, Item("k1", "run-1")));
            string file = _root.Files().Single();
            byte[] before = File.ReadAllBytes(file);
            Assert.Equal(CatalogWriteStatus.Existing, Append(NewStore(), Item("k1", "run-1")));
            Assert.Equal(CatalogWriteStatus.Conflict, Append(store, Item("k1", "run-2")));
            Assert.Equal(before, File.ReadAllBytes(file));
            Assert.Single(_root.Files());
        }

        // [Constraint] item and byte bounds stop a listing early, ReachedEnd false, never reading more than maxBytes
        //   of entry bytes; afterKey resumes strictly after the last key.
        [Fact]
        public void Read_StopsAtItemAndByteBounds_AndResumesAfterKey()
        {
            CatalogStore store = NewStore();
            foreach (string key in new[] { "k1", "k2", "k3" }) Append(store, Item(key, "run"));
            CatalogRead firstTwo = List(store, null, 2, 1 << 20);
            Assert.Equal(new[] { "k1", "k2" }, firstTwo.Entries.Select(e => e.Key).ToArray());
            Assert.False(firstTwo.ReachedEnd);
            CatalogRead rest = List(store, "k2", 2, 1 << 20);
            Assert.Equal(new[] { "k3" }, rest.Entries.Select(e => e.Key).ToArray());
            Assert.True(rest.ReachedEnd);
            long entryBytes = new FileInfo(_root.Files().OrderBy(f => f, StringComparer.Ordinal).First()).Length;
            CatalogRead exact = List(store, null, 10, entryBytes);
            Assert.Equal(new[] { "k1" }, exact.Entries.Select(e => e.Key).ToArray());
            Assert.False(exact.ReachedEnd);
            CatalogRead below = List(store, null, 10, entryBytes - 1);
            Assert.Empty(below.Entries);
            Assert.False(below.ReachedEnd);
        }

        // [Constraint] a key whose file cannot be read or exceeds the entry bound is reported with that outcome and no
        //   bytes; the listing continues past it and nothing is repaired.
        [Fact]
        public void Read_ReportsUnreadableAndOversizeKeys_AndContinues()
        {
            CatalogStore store = NewStore();
            foreach (string key in new[] { "k1", "k2", "k3" }) Append(store, Item(key, "run"));
            string[] files = _root.Files().OrderBy(f => f, StringComparer.Ordinal).ToArray();
            using (var stream = new FileStream(files[2], FileMode.Open, FileAccess.Write)) stream.SetLength(CatalogEntryFormat.MaxEntryBytes + 1L);
            CatalogRead read;
            using (new FileStream(files[0], FileMode.Open, FileAccess.Read, FileShare.None))
            {
                read = List(store, null, 10, 1 << 20);
            }
            Assert.Equal(new[] { CatalogEntryOutcome.Unreadable, CatalogEntryOutcome.Read, CatalogEntryOutcome.Oversize }, read.Entries.Select(e => e.Outcome).ToArray());
            Assert.Null(read.Entries[0].Bytes);
            Assert.Null(read.Entries[2].Bytes);
            Assert.True(read.ReachedEnd);
            Assert.Equal(CatalogEntryFormat.MaxEntryBytes + 1L, new FileInfo(files[2]).Length);
        }

        [Fact]
        public void Read_AnswersIndexAbsent_WhenNothingWasAppended()
        {
            Assert.Equal(CatalogListingStatus.IndexAbsent, List(NewStore(), null, 10, 1 << 20).Status);
            Assert.Empty(_root.Files());
        }

        // [Constraint] absence is never inferred from an error: a root that does not exist, or a drive that is not
        //   mapped, answers Unavailable on read and on append, and append never creates the missing root.
        [Fact]
        public void ReadAndAppend_AnswerUnavailable_WhenRootIsMissingOrUnreachable()
        {
            string missing = Path.Combine(_root.Path, "no-such-root");
            var unreachableRoots = new System.Collections.Generic.List<string> { missing };
            string unmapped = UnmappedDriveRoot();
            if (unmapped != null) unreachableRoots.Add(unmapped);
            foreach (string path in unreachableRoots)
            {
                var root = new StorageRoot(path);
                var store = new CatalogStore(root, _tail, _clock, 16);
                Assert.Equal(CatalogListingStatus.Unavailable, store.Read(root, null, 10, 1 << 20, 8L * 1024 * 1024, Cut(), CancellationToken.None).Status);
                var item = new CatalogItem(new ExecutionBinding(root, "k1", "act-k1"), null);
                Assert.Equal(CatalogWriteStatus.Unavailable, store.Append(ActivationSpecimen.Grant(item.Binding, 3), item, Cut(), CancellationToken.None).Status);
            }
            Assert.False(Directory.Exists(missing));
            Assert.Equal(0, _tail.Held);
            Assert.NotNull(unmapped);
        }

        // [Constraint] a damaged existing entry is neither conflicting reuse nor repaired: appending the equal item
        //   answers Unavailable and the file keeps its damaged bytes.
        [Fact]
        public void Append_AnswersUnavailable_AndKeepsBytes_WhenExistingEntryIsCorrupt()
        {
            CatalogStore store = NewStore();
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, Item("k1", "run")));
            string file = _root.Files().Single();
            byte[] good = File.ReadAllBytes(file);
            byte[] torn = new byte[good.Length - 3];
            Array.Copy(good, torn, torn.Length);
            File.WriteAllBytes(file, torn);
            Assert.Equal(CatalogWriteStatus.Unavailable, Append(store, Item("k1", "run")));
            Assert.Equal(torn, File.ReadAllBytes(file));
            File.WriteAllBytes(file, new byte[0]);
            Assert.Equal(CatalogWriteStatus.Unavailable, Append(store, Item("k1", "run")));
            Assert.Empty(File.ReadAllBytes(file));
        }

        // [Constraint] every field round-trips exactly: null references, and null versus empty text in each.
        [Fact]
        public void Append_ThenRead_KeepsEveryEntryFieldExactly_IncludingNullVersusEmpty()
        {
            CatalogStore store = NewStore();
            var withReferences = new CatalogItem(new ExecutionBinding(_root.Root, "k1", "act-k1"), new ExternalReferences(null, "", "attempt"));
            var withoutReferences = new CatalogItem(new ExecutionBinding(_root.Root, "k2", ""), null);
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, withReferences));
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, withoutReferences));
            CatalogRead read = List(NewStore(), null, 10, 1 << 20);
            CatalogItem first = CatalogEntryFormat.Decode(read.Entries[0].Bytes, _root.Root, "k1");
            Assert.Equal(_root.Path, first.Binding.Root.Identity);
            Assert.Equal("k1", first.Binding.ExecutionId);
            Assert.Equal("act-k1", first.Binding.ActivationId);
            Assert.Null(first.ExternalReferences.Run);
            Assert.Equal("", first.ExternalReferences.Test);
            Assert.Equal("attempt", first.ExternalReferences.Attempt);
            CatalogItem second = CatalogEntryFormat.Decode(read.Entries[1].Bytes, _root.Root, "k2");
            Assert.Equal("", second.Binding.ActivationId);
            Assert.Null(second.ExternalReferences);
        }

        private static string UnmappedDriveRoot()
        {
            var used = new System.Collections.Generic.HashSet<char>();
            foreach (string drive in Directory.GetLogicalDrives()) used.Add(char.ToUpperInvariant(drive[0]));
            for (char letter = 'Z'; letter >= 'D'; letter--) if (!used.Contains(letter)) return letter + ":\\mega-root";
            return null;
        }

        [Fact]
        public void Append_WritesNothing_WhenTailRefusedOrBindingUnlikeGrant()
        {
            CatalogStore store = NewStore();
            _tail.Answer = BeginTailStatus.Stale;
            Assert.Equal(CatalogWriteStatus.Closed, Append(store, Item("k1", "run")));
            _tail.Answer = BeginTailStatus.Closed;
            Assert.Equal(CatalogWriteStatus.Closed, Append(store, Item("k1", "run")));
            _tail.Answer = BeginTailStatus.Admitted;
            Assert.Equal(CatalogWriteStatus.Unavailable, store.Append(Grant(Item("k2", "run")), Item("k1", "run"), Cut(), CancellationToken.None).Status);
            Assert.Equal(CatalogWriteStatus.Unavailable, Append(store, new CatalogItem(new ExecutionBinding(_root.Root, "..", "act"), null)));
            Assert.Equal(CatalogWriteStatus.Unavailable, Append(store, Item("Sp ace", "run")));
            Assert.Equal(2, _tail.Begun);
            Assert.Empty(_root.Files());
        }

        // [Constraint] only the canonical execution id is a key: the authority's grammar; a capitalized spelling is the
        //   same key, folded (see the capitalized-id Fact). Anything else is refused before admission, and a
        //   96-character canonical key is accepted.
        [Fact]
        public void Append_RefusesNonCanonicalKeys_BeforeAdmission_AndAcceptsCanonicalAtLengthBound()
        {
            CatalogStore store = NewStore();
            string[] refused = { new string('a', 97), ".lead", "trail.", "con", "nul.x", "com1", "com0", "lpt0", "lpt9.y", "sp ace", "slash\\x" };
            foreach (string key in refused) Assert.Equal(CatalogWriteStatus.Unavailable, Append(store, Item(key, "run")));
            Assert.Equal(0, _tail.Begun);
            Assert.Empty(_root.Files());
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, Item(new string('a', 96), "run")));
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, Item("com10", "run")));
        }

        // [Constraint] the catalog never enumerates the root's execution directories: one holding only authority files
        //   is ignored, and an execution whose canonical id is "catalog" keeps its directory apart from the catalog's
        //   own entries.
        [Fact]
        public void Read_ListsOnlyCatalogEntries_EvenBesideAnExecutionDirectoryNamedCatalog()
        {
            string hex = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
            Directory.CreateDirectory(Path.Combine(_root.Path, "catalog"));
            File.WriteAllText(Path.Combine(_root.Path, "catalog", "authority.lock"), "");
            Directory.CreateDirectory(Path.Combine(_root.Path, "fedcba9876543210"));
            File.WriteAllText(Path.Combine(_root.Path, "fedcba9876543210", "authority.lock"), "");
            CatalogStore store = NewStore();
            Assert.Equal(CatalogListingStatus.IndexAbsent, List(store, null, 10, 1 << 20).Status);
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, Item("catalog", "run-c")));
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, Item(hex, "run-h")));
            CatalogRead read = List(NewStore(), null, 10, 1 << 20);
            Assert.Equal(new[] { hex, "catalog" }, read.Entries.Select(e => e.Key).ToArray());
            Assert.Equal("run-c", CatalogEntryFormat.Decode(read.Entries[1].Bytes, _root.Root, "catalog").ExternalReferences.Run);
            Assert.Equal(new[] { "authority.lock" }, Directory.GetFiles(Path.Combine(_root.Path, "catalog")).Select(Path.GetFileName).ToArray());
        }

        [Fact]
        public void AppendAndRead_AnswerExpiredBeforeNativeWork_WhenCutAlreadyLapsed()
        {
            MonotonicCut cut = Cut();
            _clock.Advance(TimeSpan.FromSeconds(31));
            CatalogItem item = Item("k1", "run");
            Assert.Equal(CatalogWriteStatus.Expired, NewStore().Append(Grant(item), item, cut, CancellationToken.None).Status);
            Assert.Equal(CatalogListingStatus.Expired, NewStore().Read(_root.Root, null, 10, 1 << 20, 8L * 1024 * 1024, cut, CancellationToken.None).Status);
            Assert.Equal(0, _tail.Begun);
            Assert.Empty(_root.Files());
        }

        // [Constraint] ExecutionBinding declares ids that differ only in ASCII letter case to be one execution: one
        //   entry file named by the lower spelling, the stored entry keeps the committed spelling, and an alias append
        //   reads the stored entry and writes no second fact. The activation id stays exact.
        [Fact]
        public void Append_UnderAnAliasSpelling_ReadsTheStoredEntry_AndWritesNoSecondFact()
        {
            CatalogStore store = NewStore();
            CatalogItem committed = Item("exec-alias", "run-1");
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, committed));
            string file = _root.Files().Single();
            byte[] before = File.ReadAllBytes(file);
            ExecutionBinding aliasBinding = new ExecutionBinding(_root.Root, "EXEC-Alias", committed.Binding.ActivationId);
            CatalogItem alias = new CatalogItem(aliasBinding, committed.ExternalReferences);

            Assert.Equal(CatalogWriteStatus.Existing, store.Append(ActivationSpecimen.Grant(aliasBinding, 3), alias, Cut(), CancellationToken.None).Status);
            Assert.Equal(CatalogWriteStatus.Existing, store.Append(ActivationSpecimen.Grant(committed.Binding, 3), alias, Cut(), CancellationToken.None).Status);
            Assert.Equal(CatalogWriteStatus.Existing, store.Append(ActivationSpecimen.Grant(aliasBinding, 3), committed, Cut(), CancellationToken.None).Status);
            Assert.Equal(CatalogWriteStatus.Existing, Append(NewStore(), alias));

            Assert.Equal(file, _root.Files().Single());
            Assert.Equal(before, File.ReadAllBytes(file));
            CatalogRead read = List(NewStore(), null, 10, 1 << 20);
            Assert.Equal("exec-alias", CatalogEntryFormat.Decode(read.Entries.Single().Bytes, _root.Root, read.Entries.Single().Key).Binding.ExecutionId);
        }

        [Fact]
        public void Append_ACapitalizedExecutionId_WritesOneEntryNamedByTheLowerSpelling_KeepingTheCommittedSpelling()
        {
            CatalogStore store = NewStore();
            CatalogItem capitalized = Item("Exec-Upper", "run-1");

            Assert.Equal(CatalogWriteStatus.Committed, Append(store, capitalized));

            string file = _root.Files().Single();
            Assert.Equal("exec-upper.entry", Path.GetFileName(file));
            CatalogRead read = List(NewStore(), null, 10, 1 << 20);
            Assert.Equal("exec-upper", read.Entries.Single().Key);
            Assert.Equal("Exec-Upper", CatalogEntryFormat.Decode(read.Entries.Single().Bytes, _root.Root, "exec-upper").Binding.ExecutionId);
            Assert.Equal(CatalogWriteStatus.Existing, Append(NewStore(), new CatalogItem(new ExecutionBinding(_root.Root, "exec-upper", capitalized.Binding.ActivationId), capitalized.ExternalReferences)));
            Assert.Single(_root.Files());
        }

        [Fact]
        public void Append_AnAliasSpellingWithAnotherActivationOrReferences_IsAConflict_NeverASecondFact()
        {
            CatalogStore store = NewStore();
            CatalogItem committed = Item("exec-alias", "run-1");
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, committed));
            byte[] before = File.ReadAllBytes(_root.Files().Single());
            ExecutionBinding otherActivation = new ExecutionBinding(_root.Root, "EXEC-ALIAS", "ACT-EXEC-ALIAS");
            ExecutionBinding sameActivation = new ExecutionBinding(_root.Root, "EXEC-ALIAS", committed.Binding.ActivationId);

            Assert.Equal(CatalogWriteStatus.Conflict, Append(store, new CatalogItem(otherActivation, committed.ExternalReferences)));
            Assert.Equal(CatalogWriteStatus.Conflict, Append(store, new CatalogItem(sameActivation, new ExternalReferences("run-2", null, ""))));
            Assert.Equal(CatalogWriteStatus.Unavailable, Append(store, new CatalogItem(new ExecutionBinding(_root.Root, "exec-\u0131lias", "act"), committed.ExternalReferences)));
            Assert.Equal(before, File.ReadAllBytes(_root.Files().Single()));
        }

        // [Constraint] the fold's edge letters: 'A' and 'Z' are folded, so the spellings of one id are one entry; an
        //   alias append of the same fact never writes a second file.
        [Fact]
        public void Append_FoldsTheEdgeLettersAAndZ_ToOneEntryPerExecution()
        {
            CatalogStore store = NewStore();
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, Make("AZ-id", "act-1", "r", null, "")));
            Assert.Equal("az-id.entry", Path.GetFileName(_root.Files().Single()));
            foreach (string spelling in new[] { "az-id", "aZ-ID", "Az-Id", "AZ-ID" }) Assert.Equal(CatalogWriteStatus.Existing, Append(store, Make(spelling, "act-1", "r", null, "")));
            Assert.Single(_root.Files());
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, Make("zzz", "act-2", "r", null, "")));
            Assert.Equal(CatalogWriteStatus.Existing, Append(store, Make("ZZZ", "act-2", "r", null, "")));
            Assert.Equal(2, _root.Files().Length);
        }

        // [Constraint] only the ExecutionId ignores case: under an alias spelling the Run, Test and Attempt references
        //   and the activation id stay exact, so a case difference in any of them is a Conflict, never the same fact.
        [Fact]
        public void Append_UnderAnAliasSpelling_KeepsReferencesAndActivationCaseExact()
        {
            CatalogStore store = NewStore();
            Assert.Equal(CatalogWriteStatus.Committed, Append(store, Make("exec-q", "act-1", "run-A", "t", "a")));
            Assert.Equal(CatalogWriteStatus.Conflict, Append(store, Make("EXEC-Q", "act-1", "RUN-a", "t", "a")));
            Assert.Equal(CatalogWriteStatus.Conflict, Append(store, Make("EXEC-Q", "act-1", "run-A", "T", "a")));
            Assert.Equal(CatalogWriteStatus.Conflict, Append(store, Make("EXEC-Q", "act-1", "run-A", "t", "A")));
            Assert.Equal(CatalogWriteStatus.Conflict, Append(store, Make("EXEC-Q", "ACT-1", "run-A", "t", "a")));
            Assert.Equal(CatalogWriteStatus.Existing, Append(store, Make("EXEC-Q", "act-1", "run-A", "t", "a")));
            Assert.Single(_root.Files());
        }

        // [Constraint] a grant naming another activation id that differs only in case is not the item's grant: nothing
        //   is admitted and nothing is written; the same activation under an alias execution spelling is.
        [Fact]
        public void Append_RefusesAGrantWhoseActivationIdDiffersOnlyInCase_AndAdmitsTheAliasExecutionSpelling()
        {
            CatalogStore store = NewStore();
            CatalogItem item = Make("exec-z", "act-z", "r", null, "");
            Assert.Equal(CatalogWriteStatus.Unavailable, store.Append(ActivationSpecimen.Grant(new ExecutionBinding(_root.Root, "EXEC-Z", "ACT-Z"), 3), item, Cut(), CancellationToken.None).Status);
            Assert.Empty(_root.Files());
            Assert.Equal(CatalogWriteStatus.Committed, store.Append(ActivationSpecimen.Grant(new ExecutionBinding(_root.Root, "EXEC-Z", "act-z"), 3), item, Cut(), CancellationToken.None).Status);
        }

        private CatalogItem Make(string id, string activation, string run, string test, string attempt)
        {
            return new CatalogItem(new ExecutionBinding(_root.Root, id, activation), new ExternalReferences(run, test, attempt));
        }
    }
}
