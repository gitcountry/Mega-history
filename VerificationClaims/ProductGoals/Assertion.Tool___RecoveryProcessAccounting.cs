//◆ Scope: Checks that a missed actual child cannot prove complete observation or no replay.
using System;
using System.IO;
using System.Linq;
using Xunit;
namespace Mega.Tests.ProductGoals
{
    public sealed class RecoveryProcessAccountingToolTest
    {
        private const int RefusalBoundMs = 60000;
        [Fact]
        public void RecoveryWatch_MissedShortLivedChildCannotProveNoReplay_EvenWhenObservedArgumentsNameNoBrowser()
        {
            ShippingRuntimeCommand.WithRoots("watch-calibration", command =>
            {
                string image = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "System32", "cmd.exe");
                WatchedRecovery watched = RecoveryWatchLaunch.RunImage(command.Root, command.CompleteEnvironment(), RefusalBoundMs,
                    image, "/d", "/c", image, "/d", "/c", "echo", "mega-recovery-missed-child");
                Console.Error.WriteLine("missed-child calibration: " + watched.Describe());
                Assert.True(watched.Launch.NormalCompletion && watched.Launch.ExitCode == RecoveryWatch.Settled && watched.RecoveryExitCode == 0, watched.Describe());
                Assert.Contains("mega-recovery-missed-child", watched.Output);
                //◆ BoundInference:
                //◆   From:       The root on its launcher's console, no watched member, and a Job count of exactly the
                //◆               root, the started cmd and one more.
                //◆   Warrants:   The refusal rests on the one inner cmd, which ends before its parent and so before
                //◆               the watch looks, and on nothing else.
                Assert.True(watched.RootConsoleAttached, watched.Describe());
                Assert.Empty(watched.Members);
                Assert.True(watched.Launch.TotalProcesses == watched.Members.Length + 3, watched.Describe());
                Assert.False(CompleteProcessObservation(watched), watched.Describe());
            });
        }
        private static bool CompleteProcessObservation(WatchedRecovery run)
        {
            return run.Launch.NormalCompletion && !run.Launch.MembershipChanged &&
                run.Launch.TotalProcesses == run.Members.Length + 2 &&
                run.Members.All(m => m.Created.HasValue && m.Parent >= 0 && !string.IsNullOrEmpty(m.Image) && !string.IsNullOrEmpty(m.CommandLine) &&
                    m.State == "exited" && m.ExitCode.HasValue && m.Exited.HasValue);
        }
    }
}