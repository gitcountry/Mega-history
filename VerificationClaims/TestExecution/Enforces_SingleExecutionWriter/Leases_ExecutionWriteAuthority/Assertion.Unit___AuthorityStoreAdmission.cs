// ◆ Native admission of the actual AuthorityStore on controlled time and real owned files: a lapse or a withdrawal on
//   one named check stops the next filesystem submission, and each stop is followed by a healthy progression.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] Controlled-clock evidence, kept apart from the real OS stalls of the oplock partition. A
    //   SteppingClock with no step places the stimulus on one numbered check of AuthorityStore's admission order (the
    //   cut is stamped on read s, the checks follow from s + 1). The absent side effect is observed on real files: no
    //   directory, no file, an unchanged record, no leftover temporary, or for an open a real oplock that is never
    //   broken while the healthy control does break it. A root query has no side effect; only the read count shows
    //   that it was not submitted.
    public sealed class AuthorityStoreAdmissionUnitTest : IDisposable
    {
        private static readonly TimeSpan Long = TimeSpan.FromHours(1);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Unbroken = TimeSpan.FromMilliseconds(500);
        private readonly List<AuthorityRootSetup> _roots = new List<AuthorityRootSetup>();
        private readonly List<FileOpenOplock> _oplocks = new List<FileOpenOplock>();
        private readonly List<Task> _pending = new List<Task>();
        private readonly List<Tuple<AuthorityStore, ExecutionBinding, Func<MonotonicCut>>> _holds = new List<Tuple<AuthorityStore, ExecutionBinding, Func<MonotonicCut>>>();
        private readonly SteppingClock _clock = new SteppingClock(TimeSpan.Zero);
        private readonly AuthorityRootSetup _root;
        private readonly AuthorityStore _store;

        public AuthorityStoreAdmissionUnitTest()
        {
            _root = new AuthorityRootSetup();
            _roots.Add(_root);
            _store = new AuthorityStore(new StorageRoot(_root.Path), _clock);
        }

        [Fact]
        public void Take_LapsedOrWithdrawnBeforeTheDirectoryIsCreated_CreatesNothing()
        {
            ExecutionBinding binding = Binding("exec-directory");
            long stamp = _clock.Reads;
            _clock.LapseAt(stamp + 2);
            Assert.Equal(ExclusionStatus.Expired, _store.TakeExclusion(binding, Cut(), CancellationToken.None).Status);
            Assert.Equal(stamp + 4, _clock.Reads);
            Assert.Empty(Directory.EnumerateFileSystemEntries(_root.Path));

            using (var withdrawn = new CancellationTokenSource())
            {
                stamp = _clock.Reads;
                _clock.At(stamp + 2, withdrawn.Cancel);
                Assert.Equal(ExclusionStatus.Unavailable, _store.TakeExclusion(binding, Cut(), withdrawn.Token).Status);
            }
            Assert.Empty(Directory.EnumerateFileSystemEntries(_root.Path));

            Assert.Equal(ExclusionStatus.Held, Take(_store, binding, Cut));
        }

        [Fact]
        public void Take_LapsedOrWithdrawnBeforeTheOpen_CreatesTheDirectoryButNoLockFile()
        {
            ExecutionBinding lapsing = Binding("exec-lapsing");
            long stamp = _clock.Reads;
            _clock.LapseAt(stamp + 3);
            Assert.Equal(ExclusionStatus.Expired, _store.TakeExclusion(lapsing, Cut(), CancellationToken.None).Status);
            Assert.Equal(stamp + 5, _clock.Reads);
            string directory = Directory.GetDirectories(_root.Path).Single();
            Assert.Empty(Directory.GetFiles(directory));

            using (var withdrawn = new CancellationTokenSource())
            {
                stamp = _clock.Reads;
                _clock.At(stamp + 3, withdrawn.Cancel);
                Assert.Equal(ExclusionStatus.Unavailable, _store.TakeExclusion(lapsing, Cut(), withdrawn.Token).Status);
            }
            Assert.Empty(Directory.GetFiles(directory));

            Assert.Equal(ExclusionStatus.Held, Take(_store, lapsing, Cut));
            Assert.Single(Directory.GetFiles(directory));
        }

        [Fact]
        public void Take_LapsedOrWithdrawnBeforeOpeningAnExistingLockFile_NeverOpensIt()
        {
            ExecutionBinding binding = Binding("exec-existing");
            FileOpenOplock oplock = Oplock(PrepareLockFile(binding));

            long stamp = _clock.Reads;
            _clock.LapseAt(stamp + 3);
            Assert.Equal(ExclusionStatus.Expired, Bounded(() => _store.TakeExclusion(binding, Cut(), CancellationToken.None).Status, "the lapsed take"));
            var withdrawn = new CancellationTokenSource();
            stamp = _clock.Reads;
            _clock.At(stamp + 3, withdrawn.Cancel);
            Assert.Equal(ExclusionStatus.Unavailable, Bounded(() => _store.TakeExclusion(binding, Cut(), withdrawn.Token).Status, "the withdrawn take"));
            Assert.False(oplock.WaitBreak(Unbroken), "a lapsed or withdrawn take opened the lock file");

            Task<ExclusionStatus> healthy = Pending(() => Take(SystemStore(), binding, SystemCut));
            Assert.True(oplock.WaitBreak(Watchdog), "calibration: the healthy take's open did not break the oplock");
            oplock.Close();
            Assert.True(healthy.Wait(Watchdog));
            Assert.Equal(ExclusionStatus.Held, healthy.Result);
        }

        [Fact]
        public void Probe_LapsedBeforeTheOpen_NeverOpensTheLockFile()
        {
            ExecutionBinding binding = Binding("exec-probed");
            FileOpenOplock oplock = Oplock(PrepareLockFile(binding));

            long stamp = _clock.Reads;
            _clock.LapseAt(stamp + 1);
            Assert.Equal(ExclusionStatus.Expired, Bounded(() => _store.ProbeExclusion(binding, Cut(), CancellationToken.None).Status, "the lapsed probe"));
            Assert.Equal(stamp + 3, _clock.Reads);
            Assert.False(oplock.WaitBreak(Unbroken), "a lapsed probe opened the lock file");

            Task<ExclusionStatus> healthy = Pending(() => SystemStore().ProbeExclusion(binding, SystemCut(), CancellationToken.None).Status);
            Assert.True(oplock.WaitBreak(Watchdog), "calibration: the healthy probe's open did not break the oplock");
            oplock.Close();
            Assert.True(healthy.Wait(Watchdog));
            Assert.Equal(ExclusionStatus.Released, healthy.Result);
        }

        [Fact]
        public void Probe_LapsedAfterANotFoundOpen_NeverQueriesTheRootNorClaimsFree()
        {
            ExecutionBinding binding = Binding("exec-absent");
            long stamp = _clock.Reads;
            _clock.LapseAt(stamp + 2);

            Assert.Equal(ExclusionStatus.Expired, _store.ProbeExclusion(binding, Cut(), CancellationToken.None).Status);

            Assert.Equal(stamp + 4, _clock.Reads);
            Assert.Equal(ExclusionStatus.Released, _store.ProbeExclusion(binding, Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void Release_AfterItsCutLapsed_StillClosesTheOwnedHandle_AndAnswersExpired()
        {
            ExecutionBinding binding = Binding("exec-release");
            Assert.Equal(ExclusionStatus.Held, Take(_store, binding, Cut));

            Assert.Equal(ExclusionStatus.Expired, _store.ReleaseExclusion(binding, new MonotonicCut(_clock.GetTimestamp(), TimeSpan.Zero), CancellationToken.None).Status);

            Assert.Equal(ExclusionStatus.Held, Take(SystemStore(), binding, SystemCut));
            Assert.Equal(ExclusionStatus.Released, _store.ReleaseExclusion(binding, Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void ReadEpoch_LapsedBeforeTheOpen_NeverOpensTheRecord()
        {
            ExecutionBinding binding = Binding("exec-record");
            FileOpenOplock oplock = Oplock(WriteFirstRecord(binding));

            long stamp = _clock.Reads;
            _clock.LapseAt(stamp + 1);
            Assert.Equal(EpochReadStatus.Expired, Bounded(() => _store.ReadEpoch(binding, Cut(), CancellationToken.None).Status, "the lapsed read"));
            Assert.False(oplock.WaitBreak(Unbroken), "a lapsed read opened the record");

            Task<EpochRead> healthy = Pending(() => SystemStore().ReadEpoch(binding, SystemCut(), CancellationToken.None));
            Assert.True(oplock.WaitBreak(Watchdog), "calibration: the healthy read's open did not break the oplock");
            oplock.Close();
            Assert.True(healthy.Wait(Watchdog));
            Assert.Equal(EpochReadStatus.Found, healthy.Result.Status);
            Assert.Equal(1, healthy.Result.Epoch);
        }

        [Fact]
        public void ReadEpoch_LapsedAfterANotFoundOpenOrBetweenReads_NeverClaimsAbsentOrARecord()
        {
            ExecutionBinding absent = Binding("exec-unwritten");
            long stamp = _clock.Reads;
            _clock.LapseAt(stamp + 2);
            Assert.Equal(EpochReadStatus.Expired, _store.ReadEpoch(absent, Cut(), CancellationToken.None).Status);
            Assert.Equal(stamp + 4, _clock.Reads);
            Assert.Equal(EpochReadStatus.Absent, _store.ReadEpoch(absent, Cut(), CancellationToken.None).Status);

            ExecutionBinding written = Binding("exec-written");
            WriteFirstRecord(written);
            stamp = _clock.Reads;
            _clock.LapseAt(stamp + 3);
            Assert.Equal(EpochReadStatus.Expired, _store.ReadEpoch(written, Cut(), CancellationToken.None).Status);
            Assert.Equal(stamp + 5, _clock.Reads);
            Assert.Equal(EpochReadStatus.Found, _store.ReadEpoch(written, Cut(), CancellationToken.None).Status);
        }

        // [Constraint] Over an existing record a write checks on reads s + 1 to s + 3 (reading it), then s + 4 (stale
        //   listing), s + 5 (creating the temporary), s + 6 (write), s + 7 (flush), s + 8 (rename), s + 9 (commit
        //   flush). Stopped at or before the creation check no file appears in the directory; from the write check on
        //   the temporary is created and removed again, which calibrates the observer.
        [Fact]
        public void WriteEpoch_StoppedBeforeTheRename_NeverChangesTheRecordAndLeavesNoFile()
        {
            ExecutionBinding binding = Binding("exec-replace");
            Assert.Equal(ExclusionStatus.Held, Take(_store, binding, Cut));
            string directory = Directory.GetDirectories(_root.Path).Single();
            string[] unwritten = Directory.GetFiles(directory);
            Assert.Equal(EpochWriteStatus.Committed, _store.WriteEpoch(binding, 1, "fence-one", 0, Cut(), CancellationToken.None).Status);
            string[] files = Directory.GetFiles(directory);
            string record = files.Except(unwritten).Single();
            byte[] original = File.ReadAllBytes(record);

            using (var watcher = new FileSystemWatcher(directory) { NotifyFilter = NotifyFilters.FileName, IncludeSubdirectories = false })
            {
                var created = new ConcurrentQueue<string>();
                watcher.Created += (sender, change) => created.Enqueue(change.Name);
                watcher.EnableRaisingEvents = true;
                foreach (int check in new[] { 4, 5, 6, 7, 8 })
                {
                    string ignored;
                    while (created.TryDequeue(out ignored)) { }
                    long stamp = _clock.Reads;
                    _clock.LapseAt(stamp + check);
                    Assert.Equal(EpochWriteStatus.Expired, _store.WriteEpoch(binding, 2, "fence-two", 1, Cut(), CancellationToken.None).Status);
                    Assert.Equal(files, Directory.GetFiles(directory));
                    Assert.Equal(original, File.ReadAllBytes(record));
                    Assert.Equal(check > 5, Observed(created));
                }
            }
            using (var withdrawn = new CancellationTokenSource())
            {
                long stamp = _clock.Reads;
                _clock.At(stamp + 6, withdrawn.Cancel);
                Assert.Equal(EpochWriteStatus.Unavailable, _store.WriteEpoch(binding, 2, "fence-two", 1, Cut(), withdrawn.Token).Status);
            }
            Assert.Equal(files, Directory.GetFiles(directory));
            Assert.Equal(original, File.ReadAllBytes(record));

            long healthy = _clock.Reads;
            Assert.Equal(EpochWriteStatus.Committed, _store.WriteEpoch(binding, 2, "fence-two", 1, Cut(), CancellationToken.None).Status);
            Assert.Equal(healthy + 10, _clock.Reads);
            EpochRead now = SystemStore().ReadEpoch(binding, SystemCut(), CancellationToken.None);
            Assert.Equal(EpochReadStatus.Found, now.Status);
            Assert.Equal(2, now.Epoch);
        }

        [Fact]
        public void WriteEpoch_LapsedAfterTheRenameBeforeItsCommitFlush_AnswersUnknown_NeverCommittedNorExpired()
        {
            ExecutionBinding binding = Binding("exec-unflushed");
            Assert.Equal(ExclusionStatus.Held, Take(_store, binding, Cut));
            Assert.Equal(EpochWriteStatus.Committed, _store.WriteEpoch(binding, 1, "fence-one", 0, Cut(), CancellationToken.None).Status);
            string directory = Directory.GetDirectories(_root.Path).Single();
            int files = Directory.GetFiles(directory).Length;

            long stamp = _clock.Reads;
            _clock.LapseAt(stamp + 9);
            Assert.Equal(EpochWriteStatus.Unknown, _store.WriteEpoch(binding, 2, "fence-two", 1, Cut(), CancellationToken.None).Status);

            EpochRead visible = SystemStore().ReadEpoch(binding, SystemCut(), CancellationToken.None);
            Assert.Equal(EpochReadStatus.Found, visible.Status);
            Assert.Equal(2, visible.Epoch);
            Assert.Equal(files, Directory.GetFiles(directory).Length);
            Assert.Equal(EpochWriteStatus.Committed, _store.WriteEpoch(binding, 3, "fence-three", 2, Cut(), CancellationToken.None).Status);
        }

        // [Constraint] The stale temporary is a real one: a file named as the temporary a stopped write actually
        //   created (seen by the observer), as an interrupted writer leaves it. With it present the write checks the
        //   stale listing on read s + 4 and its deletion on s + 5.
        [Fact]
        public void WriteEpoch_LapsedBeforeStaleRemoval_LeavesTheStaleTemporary_ThenAHealthyWriteRemovesIt()
        {
            ExecutionBinding binding = Binding("exec-stale");
            Assert.Equal(ExclusionStatus.Held, Take(_store, binding, Cut));
            Assert.Equal(EpochWriteStatus.Committed, _store.WriteEpoch(binding, 1, "fence-one", 0, Cut(), CancellationToken.None).Status);
            string directory = Directory.GetDirectories(_root.Path).Single();
            string temporary;
            using (var watcher = new FileSystemWatcher(directory) { NotifyFilter = NotifyFilters.FileName, IncludeSubdirectories = false })
            {
                var created = new ConcurrentQueue<string>();
                watcher.Created += (sender, change) => created.Enqueue(change.Name);
                watcher.EnableRaisingEvents = true;
                long first = _clock.Reads;
                _clock.LapseAt(first + 6);
                Assert.Equal(EpochWriteStatus.Expired, _store.WriteEpoch(binding, 2, "fence-two", 1, Cut(), CancellationToken.None).Status);
                Assert.True(Observed(created), "the stopped write's temporary was not observed");
                Assert.True(created.TryDequeue(out temporary));
            }
            string stale = Path.Combine(directory, temporary);
            File.WriteAllText(stale, "left by an interrupted writer");

            foreach (int check in new[] { 4, 5 })
            {
                long stamp = _clock.Reads;
                _clock.LapseAt(stamp + check);
                Assert.Equal(EpochWriteStatus.Expired, _store.WriteEpoch(binding, 2, "fence-two", 1, Cut(), CancellationToken.None).Status);
                Assert.True(File.Exists(stale), "a write stopped at check " + check + " still removed the stale temporary");
            }

            Assert.Equal(EpochWriteStatus.Committed, _store.WriteEpoch(binding, 2, "fence-two", 1, Cut(), CancellationToken.None).Status);
            Assert.False(File.Exists(stale));
        }

        // [Constraint] Over an existing record the read takes checks s + 1 to s + 3 and the classification reads
        //   s + 4, so a Conflict found as the cut lapses answers elapsed-first.
        [Fact]
        public void WriteEpoch_ConflictFoundAsTheCutLapses_AnswersElapsedFirst_ThenConflict()
        {
            ExecutionBinding binding = Binding("exec-conflict");
            Assert.Equal(ExclusionStatus.Held, Take(_store, binding, Cut));
            Assert.Equal(EpochWriteStatus.Committed, _store.WriteEpoch(binding, 1, "fence-one", 0, Cut(), CancellationToken.None).Status);

            long stamp = _clock.Reads;
            _clock.LapseAt(stamp + 4);
            Assert.Equal(EpochWriteStatus.Expired, _store.WriteEpoch(binding, 3, "fence-three", 2, Cut(), CancellationToken.None).Status);
            Assert.Equal(stamp + 5, _clock.Reads);

            Assert.Equal(EpochWriteStatus.Conflict, _store.WriteEpoch(binding, 3, "fence-three", 2, Cut(), CancellationToken.None).Status);
        }

        public void Dispose()
        {
            var problems = new List<string>();
            foreach (FileOpenOplock oplock in _oplocks) oplock.Close();
            foreach (Task pending in _pending)
            {
                if (!pending.Wait(Watchdog)) problems.Add("a store call did not end after its oplock closed");
            }
            foreach (Tuple<AuthorityStore, ExecutionBinding, Func<MonotonicCut>> hold in _holds)
            {
                ExclusionStatus released = hold.Item1.ReleaseExclusion(hold.Item2, hold.Item3(), CancellationToken.None).Status;
                if (released != ExclusionStatus.Released) problems.Add("hold on " + hold.Item2.ExecutionId + " answered " + released + " to release");
            }
            foreach (AuthorityRootSetup root in _roots)
            {
                try { root.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        // [Constraint] The lock file is the only file a take adds to a fresh execution's directory.
        private string PrepareLockFile(ExecutionBinding binding)
        {
            var before = new HashSet<string>(Directory.GetDirectories(_root.Path), StringComparer.OrdinalIgnoreCase);
            AuthorityStore store = SystemStore();
            Assert.Equal(ExclusionStatus.Held, store.TakeExclusion(binding, SystemCut(), CancellationToken.None).Status);
            Assert.Equal(ExclusionStatus.Released, store.ReleaseExclusion(binding, SystemCut(), CancellationToken.None).Status);
            string directory = Directory.GetDirectories(_root.Path).Single(d => !before.Contains(d));
            return Directory.GetFiles(directory).Single();
        }

        // [Constraint] The record is the one file a committed first write adds beside the lock file.
        private string WriteFirstRecord(ExecutionBinding binding)
        {
            string lockFile = PrepareLockFile(binding);
            AuthorityStore store = SystemStore();
            Assert.Equal(ExclusionStatus.Held, store.TakeExclusion(binding, SystemCut(), CancellationToken.None).Status);
            Assert.Equal(EpochWriteStatus.Committed, store.WriteEpoch(binding, 1, "fence-one", 0, SystemCut(), CancellationToken.None).Status);
            Assert.Equal(ExclusionStatus.Released, store.ReleaseExclusion(binding, SystemCut(), CancellationToken.None).Status);
            return Directory.GetFiles(Path.GetDirectoryName(lockFile)).Single(f => !string.Equals(f, lockFile, StringComparison.OrdinalIgnoreCase));
        }

        // [Constraint] Change notification is asynchronous, so a creation is awaited for at most 1 s in every phase;
        //   the phases that do create one show that this window observes it.
        private static bool Observed(ConcurrentQueue<string> created)
        {
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (waited.Elapsed < TimeSpan.FromSeconds(1))
            {
                if (!created.IsEmpty) return true;
                Thread.Sleep(10);
            }
            return !created.IsEmpty;
        }

        private FileOpenOplock Oplock(string path)
        {
            FileOpenOplock oplock = FileOpenOplock.Open(path);
            _oplocks.Add(oplock);
            return oplock;
        }

        // [Constraint] A call that must submit no open runs off the test thread: if it does submit one, the oplock
        //   holds it, the bounded wait fails the case, and disposal closes the oplock so the call can end.
        private T Bounded<T>(Func<T> call, string what)
        {
            Task<T> task = Pending(call);
            Assert.True(task.Wait(TimeSpan.FromSeconds(2)), what + " did not return: it submitted an open that the oplock holds");
            return task.Result;
        }

        private Task<T> Pending<T>(Func<T> call)
        {
            Task<T> task = Task.Factory.StartNew(call, TaskCreationOptions.LongRunning);
            _pending.Add(task);
            return task;
        }

        private AuthorityStore SystemStore()
        {
            return new AuthorityStore(new StorageRoot(_root.Path), TimeProvider.System);
        }

        private ExecutionBinding Binding(string execution)
        {
            return new ExecutionBinding(new StorageRoot(_root.Path), execution, "activation-1");
        }

        private MonotonicCut Cut()
        {
            return new MonotonicCut(_clock.GetTimestamp(), Long);
        }

        private static MonotonicCut SystemCut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }

        private ExclusionStatus Take(AuthorityStore store, ExecutionBinding binding, Func<MonotonicCut> cut)
        {
            ExclusionStatus taken = store.TakeExclusion(binding, cut(), CancellationToken.None).Status;
            if (taken == ExclusionStatus.Held) lock (_holds) _holds.Add(Tuple.Create(store, binding, cut));
            return taken;
        }
    }
}
