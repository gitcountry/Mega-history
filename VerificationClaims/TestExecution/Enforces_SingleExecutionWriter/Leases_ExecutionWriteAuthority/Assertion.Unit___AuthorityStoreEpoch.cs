// ◆ Real-effects Unit composition: actual AuthorityStore epoch and fence persistence on owned roots, under damaged
//   records, a competing writer, restart and an owned child killed mid-advance. Kept apart from the exclusion cases.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] No private file name or record format is asserted: the record is discovered as the one file an
    //   epoch write adds to the execution directory, which is itself the one directory a take adds to a fresh root.
    //   Damage is applied to those discovered bytes. A power loss is not simulated; a process killed mid-advance is.
    // [Constraint] Runs JobLaunch children, so it shares the InheritableHandles collection (AuthorityStoreUnitTest).
    [Collection("InheritableHandles")]
    public sealed class AuthorityStoreEpochUnitTest : IDisposable
    {
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private readonly TimeProvider _clock = TimeProvider.System;
        private readonly List<AuthorityRootSetup> _roots = new List<AuthorityRootSetup>();
        private readonly List<Tuple<AuthorityStore, ExecutionBinding, TimeProvider>> _holds = new List<Tuple<AuthorityStore, ExecutionBinding, TimeProvider>>();
        private readonly AuthorityRootSetup _root;

        public AuthorityStoreEpochUnitTest()
        {
            _root = NewRoot();
        }

        public void Dispose()
        {
            var problems = new List<string>();
            foreach (Tuple<AuthorityStore, ExecutionBinding, TimeProvider> hold in _holds)
            {
                MonotonicCut cleanup;
                ExclusionStatus released = ReleaseHeld(hold, out cleanup);
                if (released != ExclusionStatus.Released) problems.Add("hold on " + hold.Item2.ExecutionId + " answered " + released + " to release");
            }
            foreach (AuthorityRootSetup root in _roots)
            {
                try { root.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        [Fact]
        public void Epoch_IsAbsentUntilWritten_ThenFoundWithItsFence_ByAFreshStore()
        {
            ExecutionBinding binding = Binding(_root, "exec-epoch");
            AuthorityStore writer = Store(_root);
            Assert.Equal(EpochReadStatus.Absent, Read(writer, binding).Status);
            Assert.Equal(ExclusionStatus.Held, Take(writer, binding));
            Assert.Equal(EpochReadStatus.Absent, Read(writer, binding).Status);

            Assert.Equal(EpochWriteStatus.Committed, Write(writer, binding, 1, "fence-one", 0));
            AssertFound(Read(writer, binding), 1, "fence-one");
            Assert.Equal(EpochWriteStatus.Committed, Write(writer, binding, 2, "fence-two", 1));
            Assert.Equal(ExclusionStatus.Released, Release(writer, binding));

            AuthorityStore restarted = Store(_root);
            AssertFound(Read(restarted, binding), 2, "fence-two");
            Assert.Equal(ExclusionStatus.Held, Take(restarted, binding));
            Assert.Equal(EpochWriteStatus.Committed, Write(restarted, binding, 3, "fence-three", 2));
            AssertFound(Read(Store(_root), binding), 3, "fence-three");
        }

        [Fact]
        public void WriteEpoch_StaleExpectationOrNonAdvance_IsRefused_AndLeavesTheRecord()
        {
            ExecutionBinding binding = Binding(_root, "exec-expect");
            AuthorityStore writer = Store(_root);
            Assert.Equal(ExclusionStatus.Held, Take(writer, binding));
            Assert.Equal(EpochWriteStatus.Committed, Write(writer, binding, 1, "fence-one", 0));

            Assert.Equal(EpochWriteStatus.Conflict, Write(writer, binding, 2, "stale", 0));
            Assert.Equal(EpochWriteStatus.Conflict, Write(writer, binding, 3, "ahead", 2));
            Assert.Equal(EpochWriteStatus.Unavailable, Write(writer, binding, 1, "same", 1));
            Assert.Equal(EpochWriteStatus.Unavailable, Write(writer, binding, 2, "two\nlines", 1));
            Assert.Equal(EpochWriteStatus.Unavailable, Write(writer, binding, 2, "", 1));
            Assert.Equal(EpochWriteStatus.Unavailable, Write(writer, binding, 2, new string('f', 257), 1));
            AssertFound(Read(writer, binding), 1, "fence-one");

            Assert.Equal(EpochWriteStatus.Committed, Write(writer, binding, 2, new string('f', 256), 1));
            AssertFound(Read(writer, binding), 2, new string('f', 256));
        }

        [Fact]
        public void WriteEpoch_WithoutTheExclusion_IsUnavailable_WhileTheHolderAdvances()
        {
            ExecutionBinding binding = Binding(_root, "exec-compete");
            AuthorityStore holder = Store(_root);
            AuthorityStore competitor = Store(_root);
            Assert.Equal(EpochWriteStatus.Unavailable, Write(competitor, binding, 1, "competitor", 0));
            Assert.Equal(ExclusionStatus.Held, Take(holder, binding));
            Assert.Equal(EpochWriteStatus.Committed, Write(holder, binding, 1, "holder-one", 0));

            Assert.Equal(EpochWriteStatus.Unavailable, Write(competitor, binding, 2, "competitor", 1));
            Assert.Equal(ExclusionStatus.Busy, Take(competitor, binding));
            Assert.Equal(EpochWriteStatus.Unavailable, Write(competitor, binding, 2, "competitor", 1));
            AssertFound(Read(competitor, binding), 1, "holder-one");
            Assert.Equal(EpochWriteStatus.Committed, Write(holder, binding, 2, "holder-two", 1));

            Assert.Equal(ExclusionStatus.Released, Release(holder, binding));
            Assert.Equal(EpochWriteStatus.Unavailable, Write(holder, binding, 3, "released", 2));
            Assert.Equal(ExclusionStatus.Held, Take(competitor, binding));
            Assert.Equal(EpochWriteStatus.Committed, Write(competitor, binding, 3, "competitor-three", 2));
            AssertFound(Read(holder, binding), 3, "competitor-three");
        }

        // [Constraint] A reader that opened the record before a write, sharing read and delete but not write, keeps
        //   reading the previous record whole after the write commits: the record is replaced as a file, never
        //   rewritten in place (an in-place writer could not even open it for writing).
        [Fact]
        public void WriteEpoch_ReplacesTheRecordWhole_SoAnEarlierReaderStillReadsThePreviousRecordIntact()
        {
            ExecutionBinding binding = Binding(_root, "exec-replace");
            AuthorityStore writer = Store(_root);
            Assert.Equal(ExclusionStatus.Held, Take(writer, binding));
            string directory = TheOnlyDirectory(_root);
            string[] before = Directory.GetFiles(directory);
            Assert.Equal(EpochWriteStatus.Committed, Write(writer, binding, 1, "fence-one", 0));
            string record = Directory.GetFiles(directory).Except(before).Single();
            byte[] previous = File.ReadAllBytes(record);

            using (var earlier = new FileStream(record, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                Assert.Equal(EpochWriteStatus.Committed, Write(writer, binding, 2, "fence-two", 1));

                var seen = new byte[previous.Length + 1];
                int length = earlier.Read(seen, 0, seen.Length);
                Assert.Equal(previous, seen.Take(length).ToArray());
            }
            AssertFound(Read(Store(_root), binding), 2, "fence-two");
        }

        [Fact]
        public void DamagedRecord_IsCorruptForEveryTruncationAndByteFlip_AndIsNeverReplaced()
        {
            ExecutionBinding binding = Binding(_root, "exec-damage");
            AuthorityStore writer = Store(_root);
            Assert.Equal(ExclusionStatus.Held, Take(writer, binding));
            string directory = TheOnlyDirectory(_root);
            string[] before = Directory.GetFiles(directory);
            Assert.Equal(EpochWriteStatus.Committed, Write(writer, binding, 7, "fence-seven", 0));
            string record = Directory.GetFiles(directory).Except(before).Single();
            byte[] whole = File.ReadAllBytes(record);

            for (int length = 0; length < whole.Length; length++)
            {
                File.WriteAllBytes(record, whole.Take(length).ToArray());
                Assert.Equal(EpochReadStatus.Corrupt, Read(writer, binding).Status);
            }
            for (int at = 0; at < whole.Length; at++)
            {
                byte[] flipped = (byte[])whole.Clone();
                flipped[at] ^= 0x01;
                File.WriteAllBytes(record, flipped);
                Assert.Equal(EpochReadStatus.Corrupt, Read(writer, binding).Status);
            }

            byte[] damaged = whole.Take(whole.Length / 2).ToArray();
            File.WriteAllBytes(record, damaged);
            Assert.Equal(EpochWriteStatus.Conflict, Write(writer, binding, 8, "fence-eight", 7));
            Assert.Equal(damaged, File.ReadAllBytes(record));

            File.WriteAllBytes(record, whole);
            AssertFound(Read(writer, binding), 7, "fence-seven");
            Assert.Equal(EpochWriteStatus.Committed, Write(writer, binding, 8, "fence-eight", 7));
            AssertFound(Read(Store(_root), binding), 8, "fence-eight");
        }

        [Fact]
        public void InterruptedWriter_KilledMidAdvance_LeavesAWholeRecord_AndTheNextHolderAdvancesIt()
        {
            int cleanFiles = CleanLayoutFileCount();
            ExecutionBinding binding = Binding(_root, "exec-interrupted");
            for (int round = 0; round < 3; round++)
            {
                AuthorityRootSetup control = NewRoot();
                long reported;
                using (var child = new AuthorityChildRunSetup(_root.Path, "exec-interrupted", control.Path, true))
                {
                    bool ready = child.WaitReady();
                    Assert.True(ready, ready ? null : "the advancing child never held the exclusion: " + child.Diagnostics());
                    reported = child.WaitAdvanced();
                    Assert.True(reported > 0, reported > 0 ? null : "the child never reported its advances: " + child.Diagnostics());
                    JobLaunchResult ended = child.Complete(true);
                    Assert.Equal(AuthorityStoreChildSetup.AbruptExit, ended.ExitCode);
                }

                AuthorityStore next = Store(_root);
                Assert.Equal(ExclusionStatus.Held, Take(next, binding));
                EpochRead survived = Read(next, binding);
                Assert.Equal(EpochReadStatus.Found, survived.Status);
                Assert.True(survived.Epoch >= reported, "the record went back to epoch " + survived.Epoch + " after " + reported + " was reported");
                Assert.True(survived.Fence == "child-" + survived.Epoch || survived.Fence == "parent-" + survived.Epoch, "fence " + survived.Fence + " does not belong to epoch " + survived.Epoch);
                Assert.Equal(EpochWriteStatus.Committed, Write(next, binding, survived.Epoch + 1, "parent-" + (survived.Epoch + 1), survived.Epoch));
                Assert.Equal(cleanFiles, Directory.GetFiles(TheOnlyDirectory(_root)).Length);
                Assert.Equal(ExclusionStatus.Released, Release(next, binding));
            }
        }

        [Fact]
        public void LapsedOrWithdrawnEpochCalls_ChangeNothing()
        {
            ExecutionBinding binding = Binding(_root, "exec-lapsed");
            AuthorityStore writer = Store(_root);
            Assert.Equal(ExclusionStatus.Held, Take(writer, binding));
            string directory = TheOnlyDirectory(_root);
            int files = Directory.GetFiles(directory).Length;
            var lapsed = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.Zero);

            Assert.Equal(EpochWriteStatus.Expired, writer.WriteEpoch(binding, 1, "late", 0, lapsed, CancellationToken.None).Status);
            Assert.Equal(EpochReadStatus.Expired, writer.ReadEpoch(binding, lapsed, CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(EpochWriteStatus.Unavailable, writer.WriteEpoch(binding, 1, "withdrawn", 0, Cut(), withdrawn.Token).Status);
                Assert.Equal(EpochWriteStatus.Expired, writer.WriteEpoch(binding, 1, "both", 0, lapsed, withdrawn.Token).Status);
                Assert.Equal(EpochReadStatus.Unavailable, writer.ReadEpoch(binding, Cut(), withdrawn.Token).Status);
            }

            Assert.Equal(files, Directory.GetFiles(directory).Length);
            Assert.Equal(EpochReadStatus.Absent, Read(writer, binding).Status);
            Assert.Equal(EpochWriteStatus.Committed, Write(writer, binding, 1, "healthy", 0));
        }

        // [Constraint] A first write takes its eight admission checks (AuthorityStore's order) on reads n + 1 to n + 8
        //   after the cut is stamped at n; the cut lapses from read n + 9, which only a classification taken after the
        //   replacement would read.
        [Fact]
        public void WriteEpoch_ReplacedBeforeItsCutLapses_AnswersCommitted_NeverHidingTheDurableAdvance()
        {
            var clock = new SteppingClock(TimeSpan.Zero);
            var root = new StorageRoot(_root.Path);
            var writer = new AuthorityStore(root, clock);
            ExecutionBinding binding = Binding(_root, "exec-late-write");
            Assert.Equal(ExclusionStatus.Held, writer.TakeExclusion(binding, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1)), CancellationToken.None).Status);
            var held = Tuple.Create(writer, binding, (TimeProvider)clock);
            _holds.Add(held);

            long stamp = clock.Reads;
            clock.LapseAt(stamp + 9);
            EpochWriteStatus written = writer.WriteEpoch(binding, 1, "just-in-time", 0, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1)), CancellationToken.None).Status;

            Assert.Equal(EpochWriteStatus.Committed, written);
            Assert.Equal(stamp + 9, clock.Reads);
            AssertFound(Read(Store(_root), binding), 1, "just-in-time");

            // [Constraint] The next read fires the scripted one-day lapse. Cleanup must stamp its own fresh cut in
            //   this writer's domain, not the class's System domain or the operation's earlier cut.
            MonotonicCut cleanup;
            Assert.Equal(ExclusionStatus.Released, ReleaseHeld(held, out cleanup));
            Assert.Equal(TimeSpan.FromDays(1).Ticks, cleanup.EntryTimestamp);
        }

        [Fact]
        public void ReadEpoch_DeniedRecord_IsUnavailable_NeverAbsentNorCorrupt_AndIsNeverReplaced()
        {
            ExecutionBinding binding = Binding(_root, "exec-denied-record");
            AuthorityStore writer = Store(_root);
            Assert.Equal(ExclusionStatus.Held, Take(writer, binding));
            string directory = TheOnlyDirectory(_root);
            string[] before = Directory.GetFiles(directory);
            Assert.Equal(EpochWriteStatus.Committed, Write(writer, binding, 1, "fence-one", 0));
            string record = Directory.GetFiles(directory).Except(before).Single();
            var deny = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.ReadData, AccessControlType.Deny);
            FileSecurity security = File.GetAccessControl(record);
            security.AddAccessRule(deny);
            File.SetAccessControl(record, security);
            try
            {
                Assert.Equal(EpochReadStatus.Unavailable, Read(Store(_root), binding).Status);
                Assert.Equal(EpochWriteStatus.Unavailable, Write(writer, binding, 2, "fence-two", 1));
            }
            finally
            {
                security.RemoveAccessRule(deny);
                File.SetAccessControl(record, security);
            }
            AssertFound(Read(Store(_root), binding), 1, "fence-one");
        }

        [Fact]
        public void ReadEpoch_RecordHeldWithoutSharing_IsUnavailable_NeverAbsentNorCorrupt()
        {
            ExecutionBinding binding = Binding(_root, "exec-shared-record");
            AuthorityStore writer = Store(_root);
            Assert.Equal(ExclusionStatus.Held, Take(writer, binding));
            string directory = TheOnlyDirectory(_root);
            string[] before = Directory.GetFiles(directory);
            Assert.Equal(EpochWriteStatus.Committed, Write(writer, binding, 1, "fence-one", 0));
            string record = Directory.GetFiles(directory).Except(before).Single();

            using (new FileStream(record, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.Equal(EpochReadStatus.Unavailable, Read(Store(_root), binding).Status);
                Assert.Equal(EpochWriteStatus.Unavailable, Write(writer, binding, 2, "fence-two", 1));
            }

            AssertFound(Read(Store(_root), binding), 1, "fence-one");
        }

        [Fact]
        public void ForeignRootEpochCalls_AreUnavailable_AndTouchNeitherRoot()
        {
            AuthorityRootSetup other = NewRoot();
            AuthorityStore near = Store(_root);
            ExecutionBinding nearBinding = Binding(_root, "exec-shared");
            ExecutionBinding farBinding = Binding(other, "exec-shared");
            Assert.Equal(ExclusionStatus.Held, Take(near, nearBinding));
            Assert.Equal(EpochWriteStatus.Committed, Write(near, nearBinding, 1, "near-one", 0));

            Assert.Equal(EpochReadStatus.Unavailable, Read(near, farBinding).Status);
            Assert.Equal(EpochWriteStatus.Unavailable, Write(near, farBinding, 2, "foreign", 1));
            Assert.Equal(EpochWriteStatus.Unavailable, Write(near, farBinding, 1, "foreign", 0));

            Assert.Empty(Directory.EnumerateFileSystemEntries(other.Path));
            AssertFound(Read(near, nearBinding), 1, "near-one");
        }

        // [Constraint] WriteAuthority over the real store on controlled time: the stimulus lands inside the real epoch
        //   step, and another store's take then shows whether the failed acquisition left the lock held.
        [Fact]
        public void Acquire_LapsedOrWithdrawnInsideTheRealEpochStep_LeavesNoOrphanedLock()
        {
            var clock = new UndeliveredTimerClock();
            var root = new StorageRoot(_root.Path);
            ExecutionBinding binding = Binding(_root, "exec-orphan");
            var lapsing = new WriteAuthority(root, new SteppedAuthorityStore(new AuthorityStore(root, clock), ControlledAuthorityStore.Read, () => clock.Advance(TimeSpan.FromSeconds(25))), clock);

            AcquireResult lapsed = lapsing.Acquire(new AcquireRequest(binding, "holder-a", GrantPurpose.Live, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(20))), CancellationToken.None);

            Assert.Equal(AcquireStatus.Expired, lapsed.Status);
            Assert.Null(lapsed.Grant);
            AuthorityStore other = Store(_root);
            Assert.Equal(ExclusionStatus.Held, Take(other, binding));
            Assert.Equal(ExclusionStatus.Released, Release(other, binding));

            using (var withdrawn = new CancellationTokenSource())
            {
                var withdrawing = new WriteAuthority(root, new SteppedAuthorityStore(new AuthorityStore(root, clock), ControlledAuthorityStore.Write, () => withdrawn.Cancel()), clock);
                AcquireResult cancelled = withdrawing.Acquire(new AcquireRequest(binding, "holder-a", GrantPurpose.Live, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(20))), withdrawn.Token);
                Assert.Equal(AcquireStatus.Cancelled, cancelled.Status);
                Assert.Null(cancelled.Grant);
            }
            Assert.Equal(ExclusionStatus.Held, Take(other, binding));
            Assert.Equal(EpochReadStatus.Absent, Read(other, binding).Status);
            Assert.Equal(EpochWriteStatus.Committed, Write(other, binding, 1, "after-abandonment", 0));
        }

        [Fact]
        public void ReadEpoch_MissingOrUnmappedRoot_IsUnavailable_WhileAnExistingRootWithoutARecordIsAbsent()
        {
            string missing = Path.Combine(_root.Path, "missing-root");
            string unmapped = null;
            var present = new HashSet<char>();
            foreach (DriveInfo drive in DriveInfo.GetDrives()) present.Add(char.ToUpperInvariant(drive.Name[0]));
            for (char letter = 'Z'; letter >= 'D' && unmapped == null; letter--) if (!present.Contains(letter) && !Directory.Exists(letter + @":\")) unmapped = letter + @":\";
            Assert.NotNull(unmapped);

            foreach (string unreachable in new[] { missing, unmapped })
            {
                var store = new AuthorityStore(new StorageRoot(unreachable), _clock);
                Assert.Equal(EpochReadStatus.Unavailable, store.ReadEpoch(new ExecutionBinding(new StorageRoot(unreachable), "exec-epoch", "activation-1"), Cut(), CancellationToken.None).Status);
            }

            Assert.Equal(EpochReadStatus.Absent, Read(Store(_root), Binding(_root, "exec-epoch")).Status);
            Assert.False(Directory.Exists(missing));
        }

        // [Constraint] The file count of an execution directory after one take and one committed write, measured on
        //   a separate fresh root rather than named.
        private int CleanLayoutFileCount()
        {
            AuthorityRootSetup reference = NewRoot();
            ExecutionBinding binding = Binding(reference, "exec-reference");
            AuthorityStore store = Store(reference);
            Assert.Equal(ExclusionStatus.Held, Take(store, binding));
            Assert.Equal(EpochWriteStatus.Committed, Write(store, binding, 1, "reference", 0));
            int count = Directory.GetFiles(TheOnlyDirectory(reference)).Length;
            Assert.Equal(ExclusionStatus.Released, Release(store, binding));
            return count;
        }

        private static string TheOnlyDirectory(AuthorityRootSetup root)
        {
            return Directory.GetDirectories(root.Path).Single();
        }

        private static void AssertFound(EpochRead read, long epoch, string fence)
        {
            Assert.Equal(EpochReadStatus.Found, read.Status);
            Assert.Equal(epoch, read.Epoch);
            Assert.Equal(fence, read.Fence);
        }

        private AuthorityRootSetup NewRoot()
        {
            var root = new AuthorityRootSetup();
            _roots.Add(root);
            return root;
        }

        private AuthorityStore Store(AuthorityRootSetup root)
        {
            return new AuthorityStore(new StorageRoot(root.Path), _clock);
        }

        private static ExecutionBinding Binding(AuthorityRootSetup root, string execution)
        {
            return new ExecutionBinding(new StorageRoot(root.Path), execution, "activation-1");
        }

        private MonotonicCut Cut()
        {
            return new MonotonicCut(_clock.GetTimestamp(), Generous);
        }

        private ExclusionStatus Take(AuthorityStore store, ExecutionBinding binding)
        {
            ExclusionStatus taken = store.TakeExclusion(binding, Cut(), CancellationToken.None).Status;
            if (taken == ExclusionStatus.Held) _holds.Add(Tuple.Create(store, binding, _clock));
            return taken;
        }

        private static ExclusionStatus ReleaseHeld(Tuple<AuthorityStore, ExecutionBinding, TimeProvider> hold, out MonotonicCut cleanup)
        {
            cleanup = new MonotonicCut(hold.Item3.GetTimestamp(), Generous);
            return hold.Item1.ReleaseExclusion(hold.Item2, cleanup, CancellationToken.None).Status;
        }

        private ExclusionStatus Release(AuthorityStore store, ExecutionBinding binding)
        {
            return store.ReleaseExclusion(binding, Cut(), CancellationToken.None).Status;
        }

        private EpochRead Read(AuthorityStore store, ExecutionBinding binding)
        {
            return store.ReadEpoch(binding, Cut(), CancellationToken.None);
        }

        private EpochWriteStatus Write(AuthorityStore store, ExecutionBinding binding, long epoch, string fence, long expected)
        {
            return store.WriteEpoch(binding, epoch, fence, expected, Cut(), CancellationToken.None).Status;
        }
    }
}
