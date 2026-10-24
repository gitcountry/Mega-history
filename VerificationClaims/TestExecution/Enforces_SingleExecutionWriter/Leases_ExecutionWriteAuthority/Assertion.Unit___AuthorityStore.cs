// ◆ Real-effects Unit composition: actual AuthorityStore, real Windows file sharing on owned roots and owned child
//   processes (G3/G4). Epoch persistence and the protocol are not exercised here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] The system clock drives these real-effect cases with a generous cut; the 10 s rendezvous bounds are
    //   the test's own watchdogs. A competing holder is always another real handle (another store or a child
    //   process), never a scripted Busy. Disposal releases every hold a case took, then removes the owned roots, and
    //   fails the case when either is refused.
    // [Constraint] InheritableHandles collection: the inheriting child would duplicate any inheritable handle this
    //   test host holds at its launch, and JobLaunch creates inheritable output handles, so every class that does
    //   either runs in this one collection and never beside another.
    [Collection("InheritableHandles")]
    public sealed class AuthorityStoreUnitTest : IDisposable
    {
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Rendezvous = TimeSpan.FromSeconds(10);
        private readonly TimeProvider _clock = TimeProvider.System;
        private readonly List<AuthorityRootSetup> _roots = new List<AuthorityRootSetup>();
        private readonly List<KeyValuePair<AuthorityStore, ExecutionBinding>> _holds = new List<KeyValuePair<AuthorityStore, ExecutionBinding>>();
        private readonly AuthorityRootSetup _root;

        public AuthorityStoreUnitTest()
        {
            _root = NewRoot();
        }

        public void Dispose()
        {
            var problems = new List<string>();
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

        [Fact]
        public void Construction_IsInert_AndLeavesNoExecutionDirectory()
        {
            string missing = Path.Combine(_root.Path, "not-yet-created");

            AuthorityStore present = Store(_root);
            var absent = new AuthorityStore(new StorageRoot(missing), _clock);

            Assert.Empty(Directory.EnumerateFileSystemEntries(_root.Path));
            Assert.False(Directory.Exists(missing));
            Assert.Equal(ExclusionStatus.Unavailable, absent.TakeExclusion(new ExecutionBinding(new StorageRoot(missing), "exec-inert", "activation-1"), Cut(), CancellationToken.None).Status);
            Assert.False(Directory.Exists(missing));
            Assert.Equal(ExclusionStatus.Held, Take(present, Binding(_root, "exec-inert")));
            Assert.Equal(ExclusionStatus.Released, Release(present, Binding(_root, "exec-inert")));
        }

        [Fact]
        public void TakeProbeRelease_ReacquiresAfterConfirmedRelease()
        {
            AuthorityStore holder = Store(_root);
            AuthorityStore observer = Store(_root);
            ExecutionBinding binding = Binding(_root, "exec-cycle");

            Assert.Equal(ExclusionStatus.Released, Probe(observer, binding));
            Assert.Equal(ExclusionStatus.Held, Take(holder, binding));
            Assert.Equal(ExclusionStatus.Held, Probe(observer, binding));
            Assert.Equal(ExclusionStatus.Held, Take(holder, binding));
            Assert.Equal(ExclusionStatus.Released, Release(holder, binding));
            Assert.Equal(ExclusionStatus.Released, Probe(observer, binding));
            Assert.Equal(ExclusionStatus.Held, Take(holder, binding));
            Assert.Equal(ExclusionStatus.Released, Release(holder, binding));
            Assert.Equal(ExclusionStatus.Held, Take(observer, binding));
            Assert.Equal(ExclusionStatus.Released, Release(observer, binding));
        }

        [Fact]
        public void CompetingStore_IsBusyUntilTheHeldHandleCloses()
        {
            AuthorityStore first = Store(_root);
            AuthorityStore second = Store(_root);
            ExecutionBinding binding = Binding(_root, "exec-compete");

            Assert.Equal(ExclusionStatus.Held, Take(first, binding));
            Assert.Equal(ExclusionStatus.Busy, Take(second, binding));
            Assert.Equal(ExclusionStatus.Held, Probe(second, binding));
            Assert.Equal(ExclusionStatus.Busy, Take(second, binding));
            Assert.Equal(ExclusionStatus.Released, Release(first, binding));
            Assert.Equal(ExclusionStatus.Held, Take(second, binding));
            Assert.Equal(ExclusionStatus.Busy, Take(first, binding));
            Assert.Equal(ExclusionStatus.Released, Release(second, binding));
        }

        [Fact]
        public void DifferentExecutionIds_AcquireIndependently()
        {
            AuthorityStore left = Store(_root);
            AuthorityStore right = Store(_root);

            Assert.Equal(ExclusionStatus.Held, Take(left, Binding(_root, "exec-one")));
            Assert.Equal(ExclusionStatus.Held, Take(right, Binding(_root, "exec-two")));
            Assert.Equal(ExclusionStatus.Busy, Take(right, Binding(_root, "exec-one")));
            Assert.Equal(ExclusionStatus.Busy, Take(left, Binding(_root, "exec-two")));

            Assert.Equal(ExclusionStatus.Busy, Take(right, Binding(_root, "EXEC-ONE")));
            Assert.Equal(ExclusionStatus.Released, Release(left, Binding(_root, "EXEC-ONE")));
            Assert.Equal(ExclusionStatus.Held, Take(right, Binding(_root, "exec-one")));

            Assert.Equal(ExclusionStatus.Released, Release(right, Binding(_root, "exec-one")));
            Assert.Equal(ExclusionStatus.Released, Release(right, Binding(_root, "exec-two")));
        }

        [Fact]
        public void DifferentActivations_StillCompeteForOneExecutionExclusion()
        {
            AuthorityStore first = Store(_root);
            AuthorityStore second = Store(_root);

            Assert.Equal(ExclusionStatus.Held, Take(first, Binding(_root, "exec-shared", "activation-1")));
            Assert.Equal(ExclusionStatus.Busy, Take(second, Binding(_root, "exec-shared", "activation-2")));
            Assert.Equal(ExclusionStatus.Released, Release(first, Binding(_root, "exec-shared", "activation-1")));
            Assert.Equal(ExclusionStatus.Held, Take(second, Binding(_root, "exec-shared", "activation-2")));
            Assert.Equal(ExclusionStatus.Released, Release(second, Binding(_root, "exec-shared", "activation-2")));
        }

        // [Constraint] Equal execution/activation IDs leave the configured storage root as the only distinguishing
        //   identity.
        // [Constraint] Also close a mistakenly accepted foreign hold if a regression sends it to the supplied root.
        [Fact]
        public void ForeignRootTake_IsUnavailable_WithoutAcquiringEitherExecution()
        {
            AuthorityRootSetup other = NewRoot();
            AuthorityStore store = Store(_root);
            ExecutionBinding foreign = Binding(other, "exec-shared");

            ExclusionStatus taken = Take(store, foreign);

            Assert.Equal(ExclusionStatus.Unavailable, taken);
            Assert.Empty(Directory.EnumerateFileSystemEntries(_root.Path));
            Assert.Empty(Directory.EnumerateFileSystemEntries(other.Path));
            Assert.Equal(ExclusionStatus.Held, Take(Store(_root), Binding(_root, "exec-shared")));
            Assert.Equal(ExclusionStatus.Held, Take(Store(other), foreign));
        }

        [Fact]
        public void ForeignRootRelease_IsUnavailable_AndPreservesBothRootsHolds()
        {
            AuthorityRootSetup other = NewRoot();
            AuthorityStore near = Store(_root);
            AuthorityStore far = Store(other);
            ExecutionBinding nearBinding = Binding(_root, "exec-shared");
            ExecutionBinding farBinding = Binding(other, "exec-shared");
            Assert.Equal(ExclusionStatus.Held, Take(near, nearBinding));
            Assert.Equal(ExclusionStatus.Held, Take(far, farBinding));

            Assert.Equal(ExclusionStatus.Unavailable, Release(near, farBinding));

            Assert.Equal(ExclusionStatus.Held, Probe(Store(_root), nearBinding));
            Assert.Equal(ExclusionStatus.Held, Probe(Store(other), farBinding));
            Assert.Equal(ExclusionStatus.Released, Release(near, nearBinding));
            Assert.Equal(ExclusionStatus.Released, Release(far, farBinding));
        }

        [Fact]
        public void ForeignRootProbe_IsUnavailable_RegardlessOfEitherRootsStanding()
        {
            AuthorityRootSetup other = NewRoot();
            AuthorityStore store = Store(_root);
            AuthorityStore far = Store(other);
            ExecutionBinding farBinding = Binding(other, "exec-shared");

            Assert.Equal(ExclusionStatus.Unavailable, Probe(store, farBinding));
            Assert.Equal(ExclusionStatus.Held, Take(far, farBinding));
            Assert.Equal(ExclusionStatus.Unavailable, Probe(store, farBinding));
            Assert.Equal(ExclusionStatus.Held, Take(store, Binding(_root, "exec-shared")));
            Assert.Equal(ExclusionStatus.Unavailable, Probe(store, farBinding));
            Assert.Equal(ExclusionStatus.Released, Release(far, farBinding));
            Assert.Equal(ExclusionStatus.Unavailable, Probe(store, farBinding));
        }

        [Fact]
        public void ExpiredTake_DoesNotCreateOrHoldAnExecutionFile()
        {
            AuthorityStore store = Store(_root);
            ExecutionBinding binding = Binding(_root, "exec-expired");
            var lapsed = new MonotonicCut(_clock.GetTimestamp(), TimeSpan.Zero);

            Assert.Equal(ExclusionStatus.Expired, store.TakeExclusion(binding, lapsed, CancellationToken.None).Status);
            using (var cancelled = new CancellationTokenSource())
            {
                cancelled.Cancel();
                Assert.Equal(ExclusionStatus.Expired, store.TakeExclusion(binding, lapsed, cancelled.Token).Status);
            }

            Assert.Empty(Directory.EnumerateFileSystemEntries(_root.Path));
            Assert.Equal(ExclusionStatus.Released, Release(store, binding));
            Assert.Equal(ExclusionStatus.Held, Take(Store(_root), binding));
        }

        [Fact]
        public void CancelledTake_DoesNotAcquire_AndLaterHealthyTakeProgresses()
        {
            AuthorityStore store = Store(_root);
            ExecutionBinding binding = Binding(_root, "exec-cancelled");
            using (var cancelled = new CancellationTokenSource())
            {
                cancelled.Cancel();
                Assert.Equal(ExclusionStatus.Unavailable, store.TakeExclusion(binding, Cut(), cancelled.Token).Status);
            }

            Assert.Equal(ExclusionStatus.Released, Probe(Store(_root), binding));
            Assert.Equal(ExclusionStatus.Held, Take(store, binding));
            Assert.Equal(ExclusionStatus.Busy, Take(Store(_root), binding));
            Assert.Equal(ExclusionStatus.Released, Release(store, binding));
        }

        [Fact]
        public void Release_IsRepeatable_WithoutClaimingAnotherStoresHold()
        {
            AuthorityStore holder = Store(_root);
            AuthorityStore bystander = Store(_root);
            ExecutionBinding binding = Binding(_root, "exec-repeat");
            Assert.Equal(ExclusionStatus.Held, Take(holder, binding));

            Assert.Equal(ExclusionStatus.Released, Release(bystander, binding));
            Assert.Equal(ExclusionStatus.Released, Release(bystander, binding));
            Assert.Equal(ExclusionStatus.Held, Probe(bystander, binding));
            Assert.Equal(ExclusionStatus.Busy, Take(bystander, binding));

            Assert.Equal(ExclusionStatus.Released, Release(holder, binding));
            Assert.Equal(ExclusionStatus.Released, Release(holder, binding));
            Assert.Equal(ExclusionStatus.Held, Take(bystander, binding));
            Assert.Equal(ExclusionStatus.Released, Release(bystander, binding));
        }

        [Fact]
        public void DistinctOwnedRoots_HoldConcurrently_WithAnObservedRendezvous()
        {
            AuthorityRootSetup other = NewRoot();
            AuthorityRootSetup[] roots = { _root, other };
            var observed = new ExclusionStatus[2, 4];
            var met = new bool[2, 2];
            using (var rendezvous = new Barrier(2))
            {
                var holders = new Task[2];
                for (int i = 0; i < 2; i++)
                {
                    int side = i;
                    holders[side] = Task.Factory.StartNew(() =>
                    {
                        AuthorityStore store = Store(roots[side]);
                        ExecutionBinding binding = Binding(roots[side], "exec-shared");
                        observed[side, 0] = store.TakeExclusion(binding, Cut(), CancellationToken.None).Status;
                        met[side, 0] = rendezvous.SignalAndWait(Rendezvous);
                        observed[side, 1] = Store(roots[side]).ProbeExclusion(binding, Cut(), CancellationToken.None).Status;
                        observed[side, 2] = Store(roots[1 - side]).ProbeExclusion(Binding(roots[1 - side], "exec-shared"), Cut(), CancellationToken.None).Status;
                        met[side, 1] = rendezvous.SignalAndWait(Rendezvous);
                        observed[side, 3] = store.ReleaseExclusion(binding, Cut(), CancellationToken.None).Status;
                    }, TaskCreationOptions.LongRunning);
                }
                Assert.True(Task.WaitAll(holders, TimeSpan.FromSeconds(30)), "the concurrent holders did not finish");
            }

            for (int side = 0; side < 2; side++)
            {
                Assert.True(met[side, 0] && met[side, 1], "the holders did not meet while both held");
                Assert.Equal(ExclusionStatus.Held, observed[side, 0]);
                Assert.Equal(ExclusionStatus.Held, observed[side, 1]);
                Assert.Equal(ExclusionStatus.Held, observed[side, 2]);
                Assert.Equal(ExclusionStatus.Released, observed[side, 3]);
            }
        }

        [Fact]
        public void RealChild_NormalRelease_JoinsAndAllowsHealthyReacquisition()
        {
            AuthorityRootSetup control = NewRoot();
            ExecutionBinding binding = Binding(_root, "exec-child");
            AuthorityStore parent = Store(_root);
            using (var child = new AuthorityChildRunSetup(_root.Path, "exec-child", control.Path))
            {
                bool ready = child.WaitReady();
                Assert.True(ready, ready ? null : "the child never held the exclusion: " + child.Diagnostics());
                Assert.Equal(ExclusionStatus.Busy, Take(parent, binding));
                Assert.Equal(ExclusionStatus.Held, Probe(parent, binding));

                Assert.Equal("released Released", child.RequestRelease());
                Assert.True(child.ChildAlive());
                Assert.Equal(ExclusionStatus.Held, Take(parent, binding));
                JobLaunchResult ended = child.Complete(false);
                Assert.Equal(AuthorityStoreChildSetup.Released, ended.ExitCode);
            }
            Assert.Equal(ExclusionStatus.Released, Release(parent, binding));
            Assert.Equal(ExclusionStatus.Held, Take(Store(_root), binding));
        }

        [Fact]
        public void RealChild_AbruptExit_ReleasesOsHold_ThenHealthyReacquisitionProgresses()
        {
            AuthorityRootSetup control = NewRoot();
            ExecutionBinding binding = Binding(_root, "exec-child");
            AuthorityStore parent = Store(_root);
            using (var child = new AuthorityChildRunSetup(_root.Path, "exec-child", control.Path))
            {
                bool ready = child.WaitReady();
                Assert.True(ready, ready ? null : "the child never held the exclusion: " + child.Diagnostics());
                Assert.Equal(ExclusionStatus.Busy, Take(parent, binding));
                Assert.True(child.ChildAlive());

                JobLaunchResult ended = child.Complete(true);

                Assert.Equal(AuthorityStoreChildSetup.AbruptExit, ended.ExitCode);
                Assert.False(child.ReleaseStarted);
            }
            Assert.Equal(ExclusionStatus.Held, Take(parent, binding));
            Assert.Equal(ExclusionStatus.Released, Release(parent, binding));
        }

        [Fact]
        public void Probe_MissingOrUnmappedRoot_IsUnavailable_WhileAnExistingRootWithoutTheExecutionIsReleased()
        {
            string missing = Path.Combine(_root.Path, "missing-root");
            string unmapped = UnmappedDriveRoot();
            Assert.NotNull(unmapped);

            foreach (string unreachable in new[] { missing, unmapped })
            {
                var store = new AuthorityStore(new StorageRoot(unreachable), _clock);
                var binding = new ExecutionBinding(new StorageRoot(unreachable), "exec-probe", "activation-1");
                Assert.Equal(ExclusionStatus.Unavailable, store.ProbeExclusion(binding, Cut(), CancellationToken.None).Status);
                Assert.Equal(ExclusionStatus.Unavailable, store.TakeExclusion(binding, Cut(), CancellationToken.None).Status);
            }

            Assert.False(Directory.Exists(missing));
            Assert.Equal(ExclusionStatus.Released, Probe(Store(_root), Binding(_root, "exec-probe")));
            Assert.Empty(Directory.EnumerateFileSystemEntries(_root.Path));
        }

        [Fact]
        public void Probe_DeniedLockFile_IsUnavailable_NeitherFreeNorHeld()
        {
            ExecutionBinding binding = Binding(_root, "exec-denied");
            AuthorityStore store = Store(_root);
            Assert.Equal(ExclusionStatus.Held, Take(store, binding));
            Assert.Equal(ExclusionStatus.Released, Release(store, binding));
            string lockFile = Directory.GetFiles(Directory.GetDirectories(_root.Path).Single()).Single();
            var deny = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.ReadData, AccessControlType.Deny);
            FileSecurity security = File.GetAccessControl(lockFile);
            security.AddAccessRule(deny);
            File.SetAccessControl(lockFile, security);
            try
            {
                Assert.Equal(ExclusionStatus.Unavailable, Probe(Store(_root), binding));
                Assert.Equal(ExclusionStatus.Unavailable, Take(Store(_root), binding));
            }
            finally
            {
                security.RemoveAccessRule(deny);
                File.SetAccessControl(lockFile, security);
            }
            Assert.Equal(ExclusionStatus.Released, Probe(Store(_root), binding));
        }

        [Fact]
        public void HeldLock_CannotBeDeletedOrRenamed_NorItsDirectoryMoved_UntilRelease()
        {
            AuthorityStore holder = Store(_root);
            ExecutionBinding binding = Binding(_root, "exec-pinned");
            Assert.Equal(ExclusionStatus.Held, Take(holder, binding));
            string directory = Directory.GetDirectories(_root.Path).Single();
            string lockFile = Directory.GetFiles(directory).Single();

            Assert.True(Refused(() => File.Delete(lockFile)), "the held lock file was deleted");
            Assert.True(Refused(() => File.Move(lockFile, lockFile + ".moved")), "the held lock file was renamed");
            Assert.True(Refused(() => Directory.Move(directory, directory + "-moved")), "the held lock's directory was moved");
            Assert.True(Refused(() => Directory.Delete(directory, true)), "the held lock's directory was deleted");
            Assert.True(File.Exists(lockFile));
            Assert.Equal(ExclusionStatus.Busy, Take(Store(_root), binding));

            Assert.Equal(ExclusionStatus.Released, Release(holder, binding));
            Directory.Delete(directory, true);
            Assert.False(Directory.Exists(directory));
            Assert.Equal(ExclusionStatus.Held, Take(Store(_root), binding));
        }

        [Fact]
        public void LockHandle_IsNotInherited_ByAChildThatInheritsEveryInheritableHandle()
        {
            AuthorityRootSetup control = NewRoot();
            AuthorityStore holder = Store(_root);
            ExecutionBinding binding = Binding(_root, "exec-inherit");
            Assert.Equal(ExclusionStatus.Held, Take(holder, binding));
            using (var child = new InheritingChildSetup(control.Path))
            {
                child.Launch();
                Assert.True(child.WaitReady(), "the inheriting child never became ready");
                child.CloseParentControl();
                Assert.Equal(ExclusionStatus.Released, Release(holder, binding));

                Assert.True(child.Alive);
                Assert.True(child.ControlHeld(), "calibration: the launch did not inherit the deliberately inheritable control handle");
                Assert.Equal(ExclusionStatus.Held, Take(Store(_root), binding));

                Assert.Equal(AuthorityStoreChildSetup.Released, child.Exit());
                Assert.False(child.ControlHeld());
            }
        }

        private static bool Refused(Action change)
        {
            try { change(); return false; }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }

        // [Constraint] A drive letter with no volume in this logon session, as a root this process cannot reach.
        private static string UnmappedDriveRoot()
        {
            var present = new HashSet<char>();
            foreach (DriveInfo drive in DriveInfo.GetDrives()) present.Add(char.ToUpperInvariant(drive.Name[0]));
            for (char letter = 'Z'; letter >= 'D'; letter--)
            {
                string root = letter + @":\";
                if (!present.Contains(letter) && !Directory.Exists(root)) return root;
            }
            return null;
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

        private static ExecutionBinding Binding(AuthorityRootSetup root, string execution, string activation = "activation-1")
        {
            return new ExecutionBinding(new StorageRoot(root.Path), execution, activation);
        }

        private MonotonicCut Cut()
        {
            return new MonotonicCut(_clock.GetTimestamp(), Generous);
        }

        // [Constraint] Every Held take is recorded so disposal releases it even when the case failed first.
        private ExclusionStatus Take(AuthorityStore store, ExecutionBinding binding)
        {
            ExclusionStatus taken = store.TakeExclusion(binding, Cut(), CancellationToken.None).Status;
            if (taken == ExclusionStatus.Held) lock (_holds) _holds.Add(new KeyValuePair<AuthorityStore, ExecutionBinding>(store, binding));
            return taken;
        }

        private ExclusionStatus Release(AuthorityStore store, ExecutionBinding binding)
        {
            return store.ReleaseExclusion(binding, Cut(), CancellationToken.None).Status;
        }

        private ExclusionStatus Probe(AuthorityStore store, ExecutionBinding binding)
        {
            return store.ProbeExclusion(binding, Cut(), CancellationToken.None).Status;
        }
    }
}
