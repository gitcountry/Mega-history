// ◆ Tool case for the ExactChildProcess arrangement: a setup that fails after its child started ends that child.
using System;
using System.Diagnostics;
using Xunit;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    public sealed class ExactChildProcessToolTest
    {
        // [Constraint] a child that reports malformed readiness makes construction fail with the parse error; before
        //   rethrowing, the arrangement ended that started child: the owned Job confirmed cleanup with no live member,
        //   and the reported PID, read once the failure has returned, names no running process started before then.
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
