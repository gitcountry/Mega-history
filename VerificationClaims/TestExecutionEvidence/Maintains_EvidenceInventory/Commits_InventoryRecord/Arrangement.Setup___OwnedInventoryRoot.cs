// ◆ A unique storage root owned by one test: created empty, deleted at the end, an incomplete deletion reported as a
//   failure.
using System;
using System.IO;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] the root lives under the process temporary directory the run configured; nothing outside it is
    //   created or deleted.
    internal sealed class OwnedInventoryRoot : IDisposable
    {
        internal OwnedInventoryRoot()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mega-e1-inventory-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }
        internal StorageRoot Root { get { return new StorageRoot(Path); } }

        public void Dispose()
        {
            if (!Directory.Exists(Path)) return;
            Exception last = null;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try { Directory.Delete(Path, true); return; }
                catch (IOException e) { last = e; }
                catch (UnauthorizedAccessException e) { last = e; }
                System.Threading.Thread.Sleep(100);
            }
            throw new InvalidOperationException("owned inventory root cleanup incomplete: " + Path, last);
        }
    }
}
