//◆ Scope: Calibrates owned-child cleanup against a real Windows deletion refusal.
//◆ Best-known arts: positive/negative tool calibration.
//◇ Minimal sufficiency: proves arrangement cleanup only, not product ownership.
using System;
using System.IO;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    public sealed class OwnedChildSetupToolTest
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold an actual file open without delete sharing.
        //◇   Because:    A file this test holds open without delete sharing makes the root's removal fail for real; the
        //◇               refusal is reported and the root stays. Once the file is closed, the same Dispose completes
        //◇               and the root is gone. The child itself ended normally first, alone in its Job.
        [Fact]
        public void Dispose_ReportsDirectoryCleanupFailure_AndCanFinishAfterFileReleased()
        {
            var child = new OwnedChildSetup();
            string root = child.Root;
            try
            {
                using (new FileStream(Path.Combine(root, "held.txt"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    JobLaunchResult finished = child.Finish();
                    Assert.Equal(OwnedChildSetup.ExitCode, finished.ExitCode);
                    Assert.Equal(1, finished.TotalProcesses);

                    var refused = Assert.Throws<InvalidOperationException>(() => child.Dispose());
                    Assert.Contains("was not removed", refused.Message);
                    Assert.True(Directory.Exists(root));
                }

                child.Dispose();
                Assert.False(Directory.Exists(root));
            }
            finally
            {
                if (Directory.Exists(root)) child.Dispose();
            }
        }
    }
}
