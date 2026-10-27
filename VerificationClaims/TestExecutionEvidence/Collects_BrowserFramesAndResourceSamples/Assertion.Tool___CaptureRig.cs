// ◆ The media arrangement retains real available input bytes and their location on a primary failure while closing
//   its controlled sources and owned recording gate.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.CaptureValues;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public sealed class CaptureRigToolTest
    {
        [Fact]
        public void Run_PreservesThePrimaryFailureAndAvailableInputs_AfterItsOwnedCleanup()
        {
            using (var release = new ManualResetEventSlim(false))
            {
                var rig = new CaptureRig();
                string input = Path.Combine(rig.Root, "case-input.txt");
                var primary = new InvalidOperationException("the case assertion failed");
                Task<BoundaryAnswer> arrivedAfterRelease = null;
                Task<BoundaryAnswer> acting = null;

                Exception actual = Record.Exception(() => rig.Run(_ =>
                {
                    File.WriteAllText(input, "available input before the primary assertion failed");
                    Assert.Equal(CaptureStatus.Degraded, rig.Start().Status);
                    rig.Stream.Offer(At(3));
                    Assert.Equal(BoundaryStatus.Protected, rig.Boundary(Command("cmd-failed-case", 17), BoundaryPhase.Start, null, 12).Status);
                    rig.Stream.Offer(At(13));
                    rig.Inventory.HoldJobs(release);
                    rig.Inventory.ReleaseHeldJobs();
                    arrivedAfterRelease = Task.Run(() => rig.Boundary(Command("cmd-failed-case", 17), BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 13.5));
                    rig.OwnBoundary(arrivedAfterRelease);
                    Assert.True(arrivedAfterRelease.Wait(TimeSpan.FromSeconds(10)), "a later admitted call waited on a released hold");
                    Assert.Equal(BoundaryStatus.WindowDelivered, arrivedAfterRelease.Result.Status);
                    Assert.Equal(BoundaryStatus.Protected, rig.Boundary(Command("cmd-held-failure", 18), BoundaryPhase.Start, null, 12).Status);
                    rig.Inventory.HoldJobs(release);
                    acting = Task.Run(() => rig.Boundary(Command("cmd-held-failure", 18), BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, 13.5));
                    rig.OwnBoundary(acting);
                    Assert.True(rig.Inventory.JobEntered.Wait(TimeSpan.FromSeconds(10)), "the owned boundary never reached its held job");
                    throw primary;
                }));

                Assert.Same(primary, actual);
                Assert.True(acting.IsCompleted);
                Assert.Equal(BoundaryStatus.WindowDelivered, acting.Result.Status);
                Assert.Equal("available input before the primary assertion failed", File.ReadAllText(input));
                Assert.Equal("available input before the primary assertion failed", File.ReadAllText(Path.Combine(rig.Root + ".retained", "case-input.txt")));
                Assert.Throws<ObjectDisposedException>(() => rig.Inventory.JobEntered.Wait(0));
            }
        }
    }
}
