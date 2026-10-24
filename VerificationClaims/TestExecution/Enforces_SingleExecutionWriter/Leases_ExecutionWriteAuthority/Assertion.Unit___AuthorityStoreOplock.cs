// ◆ Real-effects own-unit progress and exclusive native-use claims under a real oplock-held open (G5). The watchdog
//   bounds the fixture, never simulates the product cut.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] Discover the one fixture-owned file through the actual store; no private lock filename or encoded
    //   layout is asserted.
    // [Constraint] A stalled call is established positively: the oplock's break notification shows its open arrived,
    //   and the call has not returned when the other call's answer is read. Disposal closes every oplock first, so a
    //   stalled call always ends before holds are released and roots removed.
    public sealed class AuthorityStoreOplockUnitTest : IDisposable
    {
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Prompt = TimeSpan.FromSeconds(5);
        private readonly TimeProvider _clock = TimeProvider.System;
        private readonly List<AuthorityRootSetup> _roots = new List<AuthorityRootSetup>();
        private readonly List<FileOpenOplockSetup> _oplocks = new List<FileOpenOplockSetup>();
        private readonly List<Task> _stalled = new List<Task>();
        private readonly List<KeyValuePair<AuthorityStore, ExecutionBinding>> _holds = new List<KeyValuePair<AuthorityStore, ExecutionBinding>>();
        private readonly AuthorityRootSetup _root;

        public AuthorityStoreOplockUnitTest()
        {
            _root = new AuthorityRootSetup();
            _roots.Add(_root);
        }

        [Fact]
        public void Take_DifferentExecutionProgresses_BeforeTheOtherNativeOpenReturns()
        {
            AuthorityStore store = Store();
            ExecutionBinding held = Binding("exec-stalled");
            ExecutionBinding other = Binding("exec-other");
            FileOpenOplockSetup oplock = OplockOn(store, held);
            Task<ExclusionStatus> stalled = Stall(store, held);

            Assert.Equal(ExclusionStatus.Held, Promptly(() => Take(store, other)));

            Assert.False(stalled.IsCompleted, "the stalled take returned before its open was released");
            oplock.Close();
            Assert.True(stalled.Wait(Watchdog), "the stalled take did not return after its open was released");
            Assert.Equal(ExclusionStatus.Held, stalled.Result);
            Assert.Equal(ExclusionStatus.Busy, Take(Store(), held));
        }

        [Fact]
        public void Release_DifferentExecutionProgresses_BeforeTheOtherNativeOpenReturns()
        {
            AuthorityStore store = Store();
            ExecutionBinding held = Binding("exec-stalled");
            ExecutionBinding other = Binding("exec-other");
            Assert.Equal(ExclusionStatus.Held, Take(store, other));
            FileOpenOplockSetup oplock = OplockOn(store, held);
            Task<ExclusionStatus> stalled = Stall(store, held);

            Assert.Equal(ExclusionStatus.Released, Promptly(() => store.ReleaseExclusion(other, Cut(), CancellationToken.None).Status));
            Assert.Equal(ExclusionStatus.Held, Promptly(() => Take(Store(), other)));

            Assert.False(stalled.IsCompleted, "the stalled take returned before its open was released");
            oplock.Close();
            Assert.True(stalled.Wait(Watchdog), "the stalled take did not return after its open was released");
            Assert.Equal(ExclusionStatus.Held, stalled.Result);
        }

        [Fact]
        public void SameExecutionPending_IsUnavailableOrReleaseUnknown_ThenSettlesNormally()
        {
            AuthorityStore store = Store();
            ExecutionBinding held = Binding("exec-stalled");
            FileOpenOplockSetup oplock = OplockOn(store, held);
            Task<ExclusionStatus> stalled = Stall(store, held);

            Assert.Equal(ExclusionStatus.Unavailable, Promptly(() => Take(store, held)));
            Assert.Equal(ExclusionStatus.ReleaseUnknown, Promptly(() => store.ReleaseExclusion(held, Cut(), CancellationToken.None).Status));
            Assert.Equal(ExclusionStatus.Unavailable, Promptly(() => store.ProbeExclusion(held, Cut(), CancellationToken.None).Status));
            Assert.Equal(EpochWriteStatus.Unavailable, store.WriteEpoch(held, 1, "while-pending", 0, Cut(), CancellationToken.None).Status);

            Assert.False(stalled.IsCompleted, "the stalled take returned before its open was released");
            oplock.Close();
            Assert.True(stalled.Wait(Watchdog), "the stalled take did not return after its open was released");
            Assert.Equal(ExclusionStatus.Held, stalled.Result);
            Assert.Equal(ExclusionStatus.Held, Take(store, held));
            Assert.Equal(ExclusionStatus.Released, store.ReleaseExclusion(held, Cut(), CancellationToken.None).Status);
            Assert.Equal(ExclusionStatus.Held, Take(Store(), held));
        }

        // [Constraint] A real native sharing denial reached after the original cut lapsed (a controlled late-denial
        //   schedule): another store really holds the file; the contender's controlled clock advances 5 s on every
        //   read, so against a 20 s cut stamped at 0 the root query (5), directory (10) and open (15) checks admit the
        //   open, and the final classification reads 20. Elapsed-first: Expired, never Busy. The twin on a free file
        //   opens at 15, finds the cut lapsed at its admission check (20) and closes the late handle again: Expired,
        //   and nothing stays held.
        [Fact]
        public void Take_LateNativeSharingDenial_AnswersExpired_NotBusy()
        {
            ExecutionBinding binding = Binding("exec-late");
            AuthorityStore holder = Store();
            Assert.Equal(ExclusionStatus.Held, Take(holder, binding));
            var contenderClock = new SteppingClock(TimeSpan.FromSeconds(5));
            var contender = new AuthorityStore(new StorageRoot(_root.Path), contenderClock);

            ExclusionStatus denied = contender.TakeExclusion(binding, new MonotonicCut(contenderClock.GetTimestamp(), TimeSpan.FromSeconds(20)), CancellationToken.None).Status;

            Assert.Equal(ExclusionStatus.Expired, denied);
            Assert.Equal(5, contenderClock.Reads);
            Assert.Equal(ExclusionStatus.Released, holder.ReleaseExclusion(binding, Cut(), CancellationToken.None).Status);

            var lateClock = new SteppingClock(TimeSpan.FromSeconds(5));
            var late = new AuthorityStore(new StorageRoot(_root.Path), lateClock);
            ExclusionStatus opened = late.TakeExclusion(binding, new MonotonicCut(lateClock.GetTimestamp(), TimeSpan.FromSeconds(20)), CancellationToken.None).Status;
            Assert.Equal(ExclusionStatus.Expired, opened);
            Assert.Equal(6, lateClock.Reads);
            Assert.Equal(ExclusionStatus.Held, Take(Store(), binding));
        }

        // [Constraint] WriteAuthority over the real store on controlled time: a real oplock holds the native epoch read
        //   open while the cut lapses; the late read answers Expired, the attempt abandons its lock, and another store
        //   then takes that lock.
        [Fact]
        public void Acquire_EpochReadStalledPastTheCut_AbandonsItsLock_SoAnotherStoreTakesIt()
        {
            ExecutionBinding binding = Binding("exec-stalled-epoch");
            AuthorityStore seed = Store();
            Assert.Equal(ExclusionStatus.Held, seed.TakeExclusion(binding, Cut(), CancellationToken.None).Status);
            string directory = Directory.GetDirectories(_root.Path).Single();
            string[] before = Directory.GetFiles(directory);
            Assert.Equal(EpochWriteStatus.Committed, seed.WriteEpoch(binding, 1, "seed", 0, Cut(), CancellationToken.None).Status);
            string record = Directory.GetFiles(directory).Except(before).Single();
            Assert.Equal(ExclusionStatus.Released, seed.ReleaseExclusion(binding, Cut(), CancellationToken.None).Status);
            FileOpenOplockSetup oplock = FileOpenOplockSetup.Open(record);
            _oplocks.Add(oplock);
            var clock = new UndeliveredTimerClock();
            var root = new StorageRoot(_root.Path);
            var authority = new WriteAuthority(root, new AuthorityStore(root, clock), clock);

            Task<AcquireResult> acquiring = Task.Factory.StartNew(() => authority.Acquire(new AcquireRequest(binding, "holder-a", GrantPurpose.Live, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(20))), CancellationToken.None), TaskCreationOptions.LongRunning);
            _stalled.Add(acquiring);
            Assert.True(oplock.WaitBreak(Watchdog), "the acquisition's epoch read never reached its native open");
            Assert.False(acquiring.IsCompleted, "the epoch read returned before its open was released");
            clock.Advance(TimeSpan.FromSeconds(25));
            oplock.Close();

            Assert.True(acquiring.Wait(Watchdog), "the acquisition did not return after its epoch read was released");
            Assert.Equal(AcquireStatus.Expired, acquiring.Result.Status);
            Assert.Null(acquiring.Result.Grant);
            Assert.Equal(ExclusionStatus.Held, Take(Store(), binding));
        }

        public void Dispose()
        {
            var problems = new List<string>();
            foreach (FileOpenOplockSetup oplock in _oplocks) oplock.Close();
            foreach (Task stalled in _stalled)
            {
                if (!stalled.Wait(Watchdog)) problems.Add("a stalled store call did not end after its oplock closed");
            }
            foreach (KeyValuePair<AuthorityStore, ExecutionBinding> hold in _holds)
            {
                ExclusionStatus released = hold.Key.ReleaseExclusion(hold.Value, Cut(), CancellationToken.None).Status;
                if (released != ExclusionStatus.Released) problems.Add("hold on " + hold.Value.ExecutionId + " answered " + released + " to release");
            }
            foreach (AuthorityRootSetup root in _roots)
            {
                try { root.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        // [Constraint] The lock file is the only file a take and release add under a fresh execution's directory; the
        //   oplock is placed on it while nothing holds it.
        private FileOpenOplockSetup OplockOn(AuthorityStore store, ExecutionBinding binding)
        {
            var before = new HashSet<string>(Directory.GetDirectories(_root.Path), StringComparer.OrdinalIgnoreCase);
            Assert.Equal(ExclusionStatus.Held, store.TakeExclusion(binding, Cut(), CancellationToken.None).Status);
            Assert.Equal(ExclusionStatus.Released, store.ReleaseExclusion(binding, Cut(), CancellationToken.None).Status);
            string directory = null;
            foreach (string candidate in Directory.GetDirectories(_root.Path)) if (!before.Contains(candidate)) { Assert.Null(directory); directory = candidate; }
            Assert.NotNull(directory);
            string[] files = Directory.GetFiles(directory);
            Assert.Single(files);
            FileOpenOplockSetup oplock = FileOpenOplockSetup.Open(files[0]);
            _oplocks.Add(oplock);
            return oplock;
        }

        private Task<ExclusionStatus> Stall(AuthorityStore store, ExecutionBinding binding)
        {
            FileOpenOplockSetup oplock = _oplocks[_oplocks.Count - 1];
            Task<ExclusionStatus> stalled = Task.Factory.StartNew(() => Take(store, binding), TaskCreationOptions.LongRunning);
            _stalled.Add(stalled);
            Assert.True(oplock.WaitBreak(Watchdog), "the take never reached its native open");
            return stalled;
        }

        private static T Promptly<T>(Func<T> call)
        {
            Task<T> answered = Task.Run(call);
            Assert.True(answered.Wait(Prompt), "the call waited behind the stalled native open");
            return answered.Result;
        }

        private AuthorityStore Store()
        {
            return new AuthorityStore(new StorageRoot(_root.Path), _clock);
        }

        private ExecutionBinding Binding(string execution)
        {
            return new ExecutionBinding(new StorageRoot(_root.Path), execution, "activation-1");
        }

        private MonotonicCut Cut()
        {
            return new MonotonicCut(_clock.GetTimestamp(), Generous);
        }

        private ExclusionStatus Take(AuthorityStore store, ExecutionBinding binding)
        {
            ExclusionStatus taken = store.TakeExclusion(binding, Cut(), CancellationToken.None).Status;
            if (taken == ExclusionStatus.Held) lock (_holds) _holds.Add(new KeyValuePair<AuthorityStore, ExecutionBinding>(store, binding));
            return taken;
        }
    }
}
