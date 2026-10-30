// ◆ Calibrates the owned authority root: unique creation beneath the isolated output, a refused removal reported
//   while a handle holds part of it, and removal once released.
using System;
using System.IO;
using Xunit;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    public sealed class OwnedAuthorityRootToolTest
    {
        [Fact]
        public void Constructor_CreatesDistinctEmptyRootsBeneathTheIsolatedOutput_AndDisposeRemovesThem()
        {
            var first = new AuthorityRootSetup();
            var second = new AuthorityRootSetup();
            try
            {
                string output = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
                Assert.NotEqual(first.Path, second.Path);
                foreach (AuthorityRootSetup root in new[] { first, second })
                {
                    Assert.Equal(output, Path.GetDirectoryName(root.Path), StringComparer.OrdinalIgnoreCase);
                    Assert.True(Directory.Exists(root.Path));
                    Assert.Empty(Directory.EnumerateFileSystemEntries(root.Path));
                }
                File.WriteAllText(Path.Combine(first.Path, "content.txt"), "owned");
            }
            finally
            {
                first.Dispose();
                second.Dispose();
            }

            Assert.False(Directory.Exists(first.Path));
            Assert.False(Directory.Exists(second.Path));
        }

        [Fact]
        public void Dispose_ReportsARefusedRemoval_WhileAHandleHoldsAFile_ThenRemovesTheRootOnceReleased()
        {
            var root = new AuthorityRootSetup();
            string held = Path.Combine(root.Path, "held.bin");
            try
            {
                using (new FileStream(held, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => root.Dispose());
                    Assert.Contains(root.Path, refused.Message);
                    Assert.True(File.Exists(held));
                }

                root.Dispose();

                Assert.False(Directory.Exists(root.Path));
            }
            finally
            {
                root.Dispose();
            }
        }
    }
}
