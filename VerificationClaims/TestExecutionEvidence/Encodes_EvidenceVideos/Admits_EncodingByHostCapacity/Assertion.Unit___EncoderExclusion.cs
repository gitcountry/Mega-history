//◆ Scope: Checks scoped encoder locks, contention, exact release and process-exit release on real files.
//◆ Best-known arts: native exclusion integration tests; controlled admission time.
//◇ Minimal sufficiency: owned directories and child processes only; no machine-wide lock model.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use a second real instance or process for each Busy witness, followed by healthy acquisition after
    //◇               a stopped call.
    //◇   Because:    The second owner distinguishes OS exclusion from a local guard. The healthy control rejects an
    //◇               implementation that always refuses.
    public sealed class EncoderExclusionUnitTest : IDisposable
    {
        private const string Scope = "machine";
        private static readonly TimeSpan Long = TimeSpan.FromHours(1);
        private readonly ExclusionRootSetup _root = new ExclusionRootSetup();
        private readonly string _directory;

        public EncoderExclusionUnitTest()
        {
            _directory = _root.Sub("locks");
        }

        public void Dispose()
        {
            _root.Dispose();
        }

        [Fact]
        public void Acquire_HeldScope_IsBusyForThisAndAnotherInstance_UntilTheExactHolderReleases()
        {
            IEncodingAdmission first = UnitFactory.Create(_directory, TimeProvider.System);
            IEncodingAdmission second = UnitFactory.Create(_directory, TimeProvider.System);
            ExclusionAnswer held = first.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None);
            Assert.Equal(ExclusionStatus.Held, held.Status);
            Assert.Equal(Scope, held.Scope);
            Assert.Equal(ExclusionStatus.Busy, first.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None).Status);
            ExclusionAnswer refused = second.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None);
            Assert.Equal(ExclusionStatus.Busy, refused.Status);

            second.Release(refused);
            second.Release(held);
            Assert.Equal(ExclusionStatus.Busy, second.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None).Status);

            first.Release(held);
            ExclusionAnswer next = second.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None);
            Assert.Equal(ExclusionStatus.Held, next.Status);
            Assert.Equal(ExclusionStatus.Busy, first.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None).Status);
            second.Release(next);
            Assert.Equal(ExclusionStatus.Held, Take(first));
        }

        [Fact]
        public void Release_AStaleOrRepeatedAnswer_NeverEndsALaterHoldOfTheSameScope()
        {
            IEncodingAdmission admission = UnitFactory.Create(_directory, TimeProvider.System);
            IEncodingAdmission contender = UnitFactory.Create(_directory, TimeProvider.System);
            ExclusionAnswer earlier = admission.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None);
            Assert.Equal(ExclusionStatus.Held, earlier.Status);
            admission.Release(earlier);
            ExclusionAnswer later = admission.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None);
            Assert.Equal(ExclusionStatus.Held, later.Status);

            admission.Release(earlier);
            admission.Release(null);
            Assert.Equal(ExclusionStatus.Busy, contender.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None).Status);

            admission.Release(later);
            Assert.Equal(ExclusionStatus.Held, Take(contender));
        }

        [Fact]
        public void Acquire_DistinctScopes_AreIndependent_AndAnySettingsTextNamesOneFile()
        {
            const string PathLike = @"C:\team/a:b*?""<>|  scope";
            IEncodingAdmission first = UnitFactory.Create(_directory, TimeProvider.System);
            IEncodingAdmission second = UnitFactory.Create(_directory, TimeProvider.System);
            ExclusionAnswer machine = first.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None);
            ExclusionAnswer other = second.Acquire(PathLike, Cut(TimeProvider.System), CancellationToken.None);
            Assert.Equal(ExclusionStatus.Held, machine.Status);
            Assert.Equal(ExclusionStatus.Held, other.Status);
            Assert.Equal(ExclusionStatus.Busy, first.Acquire(PathLike, Cut(TimeProvider.System), CancellationToken.None).Status);
            Assert.Equal(2, Directory.GetFiles(_directory).Length);
            first.Release(machine);
            second.Release(other);
        }

        [Fact]
        public void Acquire_MissingDirectory_IsCreated_InvalidDirectoryOrScope_IsUnavailableAndTouchesNothing()
        {
            string missing = Path.Combine(_root.Path, "created", "below");
            IEncodingAdmission creating = UnitFactory.Create(missing, TimeProvider.System);
            ExclusionAnswer held = creating.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None);
            Assert.Equal(ExclusionStatus.Held, held.Status);
            Assert.Single(Directory.GetFiles(missing));
            creating.Release(held);

            foreach (string invalid in new[] { null, "", "relative-locks", @"C:relative", @"\rooted-only" })
            {
                IEncodingAdmission refused = UnitFactory.Create(invalid, TimeProvider.System);
                Assert.Equal(ExclusionStatus.Unavailable, refused.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None).Status);
            }
            IEncodingAdmission admission = UnitFactory.Create(_directory, TimeProvider.System);
            Assert.Equal(ExclusionStatus.Unavailable, admission.Acquire("", Cut(TimeProvider.System), CancellationToken.None).Status);
            Assert.Equal(ExclusionStatus.Unavailable, admission.Acquire(null, Cut(TimeProvider.System), CancellationToken.None).Status);
            Assert.Empty(Directory.GetFiles(_directory));
            Assert.False(Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "relative-locks")));
            Assert.Equal(ExclusionStatus.Held, Take(admission));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Inject a stop before directory creation, before open, and at final answer classification.
        //◇   Because:    The first two leave no directory or no lock file respectively. The final stop must close the
        //◇               already-opened handle, which a second acquisition witnesses.
        [Fact]
        public void Acquire_LapsedOrWithdrawnBeforeEachSubmission_SubmitsNothingFurther()
        {
            var clock = new ReadCountingClock();
            string directory = Path.Combine(_root.Path, "admitted");
            var exclusion = new EncoderExclusion(directory, clock);

            MonotonicCut cut = Cut(clock);
            clock.LapseAt(clock.Reads);
            Assert.Equal(ExclusionStatus.Expired, exclusion.TryAcquire(Scope, cut, CancellationToken.None).Status);
            Assert.False(Directory.Exists(directory));
            clock.Reset();

            using (var withdrawn = new CancellationTokenSource())
            {
                cut = Cut(clock);
                clock.At(clock.Reads, withdrawn.Cancel);
                Assert.Equal(ExclusionStatus.Unavailable, exclusion.TryAcquire(Scope, cut, withdrawn.Token).Status);
            }
            Assert.False(Directory.Exists(directory));
            clock.Reset();

            cut = Cut(clock);
            long stamp = clock.Reads;
            clock.LapseAt(stamp + 1);
            Assert.Equal(ExclusionStatus.Expired, exclusion.TryAcquire(Scope, cut, CancellationToken.None).Status);
            Assert.Equal(stamp + 3, clock.Reads);
            Assert.True(Directory.Exists(directory));
            Assert.Empty(Directory.GetFiles(directory));
            clock.Reset();

            using (var withdrawn = new CancellationTokenSource())
            {
                cut = Cut(clock);
                clock.At(clock.Reads + 1, withdrawn.Cancel);
                Assert.Equal(ExclusionStatus.Unavailable, exclusion.TryAcquire(Scope, cut, withdrawn.Token).Status);
            }
            Assert.Empty(Directory.GetFiles(directory));
            clock.Reset();

            cut = Cut(clock);
            stamp = clock.Reads;
            clock.LapseAt(stamp + 2);
            Assert.Equal(ExclusionStatus.Expired, exclusion.TryAcquire(Scope, cut, CancellationToken.None).Status);
            Assert.Equal(stamp + 3, clock.Reads);
            Assert.Single(Directory.GetFiles(directory));
            var contender = new EncoderExclusion(directory, TimeProvider.System);
            ExclusionAnswer proof = contender.TryAcquire(Scope, Cut(TimeProvider.System), CancellationToken.None);
            Assert.Equal(ExclusionStatus.Held, proof.Status);
            contender.Release(proof);
            clock.Reset();

            ExclusionAnswer healthy = exclusion.TryAcquire(Scope, Cut(clock), CancellationToken.None);
            Assert.Equal(ExclusionStatus.Held, healthy.Status);
            Assert.Equal(ExclusionStatus.Busy, contender.TryAcquire(Scope, Cut(TimeProvider.System), CancellationToken.None).Status);
            exclusion.Release(healthy);
        }

        [Fact]
        public void RealSecondProcess_HoldsTheScope_ThisProcessIsBusy_UntilTheChildReleases()
        {
            string control = _root.Sub("control-release");
            IEncodingAdmission admission = UnitFactory.Create(_directory, TimeProvider.System);
            using (var child = new ExclusionChildRunSetup(_directory, Scope, control))
            {
                Assert.True(child.WaitReady(), child.Diagnostics());
                Assert.Equal(ExclusionStatus.Busy, admission.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None).Status);
                Assert.True(child.ChildAlive());
                Assert.True(child.RequestRelease(), child.Diagnostics());
                ExclusionAnswer held = admission.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None);
                Assert.Equal(ExclusionStatus.Held, held.Status);
                Assert.True(child.ChildAlive());
                JobLaunchResult ended = child.Complete(false);
                Assert.Equal(ExclusionChildSetup.Released, ended.ExitCode);
                admission.Release(held);
            }
        }

        [Fact]
        public void RealSecondProcess_KilledWhileHolding_ReleasesTheOsHold_ThenThisProcessAcquires()
        {
            string control = _root.Sub("control-kill");
            IEncodingAdmission admission = UnitFactory.Create(_directory, TimeProvider.System);
            using (var child = new ExclusionChildRunSetup(_directory, Scope, control))
            {
                Assert.True(child.WaitReady(), child.Diagnostics());
                Assert.Equal(ExclusionStatus.Busy, admission.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None).Status);
                JobLaunchResult ended = child.Complete(true);
                Assert.Equal(ExclusionChildSetup.AbruptExit, ended.ExitCode);
                Assert.False(File.Exists(ExclusionChildSetup.ReleasedFile(control)));
            }
            Assert.Equal(ExclusionStatus.Held, Take(admission));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Calibrate with an inheritable handle on another file, then close each handle in this process.
        //◇   Because:    The child must keep the calibration file held while the encoder lock becomes available,
        //◇               distinguishing a noninherited lock from a probe that never inherited.
        [Fact]
        public void LockHandle_IsNotInherited_ByAChildThatInheritsEveryInheritableHandle()
        {
            string control = _root.Sub("control-inherit");
            string probe = Path.Combine(_root.Path, "inheritable.probe");
            IEncodingAdmission admission = UnitFactory.Create(_directory, TimeProvider.System);
            IEncodingAdmission contender = UnitFactory.Create(_directory, TimeProvider.System);
            ExclusionAnswer held = admission.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None);
            Assert.Equal(ExclusionStatus.Held, held.Status);
            var inheritable = new FileStream(probe, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Inheritable);
            using (var child = new InheritingChildSetup(control))
            {
                try
                {
                    Assert.True(child.WaitReady());
                }
                finally
                {
                    inheritable.Dispose();
                    admission.Release(held);
                }
                Assert.True(child.Alive);
                Assert.ThrowsAny<IOException>(() => new FileStream(probe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete).Dispose());
                Assert.Equal(ExclusionStatus.Held, Take(contender));
                Assert.Equal(ExclusionChildSetup.Released, child.Exit());
            }
            new FileStream(probe, FileMode.Open, FileAccess.Read, FileShare.None).Dispose();
        }

        private ExclusionStatus Take(IEncodingAdmission admission)
        {
            ExclusionAnswer answer = admission.Acquire(Scope, Cut(TimeProvider.System), CancellationToken.None);
            admission.Release(answer);
            return answer.Status;
        }

        private static MonotonicCut Cut(TimeProvider clock)
        {
            return new MonotonicCut(clock.GetTimestamp(), Long);
        }
    }
}
