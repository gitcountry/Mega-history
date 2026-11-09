//◆ Scope: Checks that a failed child setup ends the child it already started.
//◆ Best-known arts: failure-path cleanup calibration.
//◇ Minimal sufficiency: one owned child; no product process claim.
using System;
using System.Diagnostics;
using Xunit;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    public sealed class ExactChildProcessToolTest
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Check both the owned Job and reported identity.
        //◇   Because:    Cleanup must account for the specific started process and leave no live Job member.
        [Fact]
        public void Construction_EndsTheStartedChild_WhenItsReadinessIsMalformed()
        {
            FormatException failure = Assert.Throws<FormatException>(() => new ExactChildProcess(0, false, true));
            DateTime returned = DateTime.UtcNow;
            Assert.False(failure.Data.Contains("OwnedChildCleanupFailure"), failure.Data["OwnedChildCleanupFailure"] as string);
            Assert.True((bool)failure.Data["OwnedChildStarted"]);
            Assert.True((bool)failure.Data["OwnedChildCleanupConfirmed"]);
            Assert.Equal(0, (int)failure.Data["OwnedChildLiveMembers"]);
            int pid = (int)failure.Data["OwnedChildPid"];
            Assert.True(pid > 0);
            try
            {
                using (Process reused = Process.GetProcessById(pid))
                    Assert.True(reused.HasExited || reused.StartTime.ToUniversalTime() > returned, "the failed setup's child " + pid + " is still running");
            }
            catch (ArgumentException) { }
        }
    }
}
