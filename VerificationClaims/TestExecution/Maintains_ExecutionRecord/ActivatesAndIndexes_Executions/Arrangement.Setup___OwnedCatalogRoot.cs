// ◆ A unique storage root owned by one test: empty initially, listed for discovery and removed at owner exit;
//   a case may retain its failed diagnostic inputs, and incomplete requested deletion is a failure.
using System;
using System.IO;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal sealed class OwnedCatalogRoot : IDisposable
    {
        private bool _preserved;
        internal OwnedCatalogRoot()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mega-d1-catalog-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }
        internal void Preserve() { _preserved = true; }
        internal StorageRoot Root { get { return new StorageRoot(Path); } }

        // [Constraint] every file under the root, so a test finds what the store created without naming its layout.
        internal string[] Files() { return Directory.GetFiles(Path, "*", SearchOption.AllDirectories); }

        // [Constraint] deletes only this root; a failure is thrown so the run reports the incomplete cleanup.
        public void Dispose()
        {
            if (_preserved) return;
            if (!Directory.Exists(Path)) return;
            Exception last = null;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try { Directory.Delete(Path, true); return; }
                catch (IOException e) { last = e; }
                catch (UnauthorizedAccessException e) { last = e; }
                System.Threading.Thread.Sleep(100);
            }
            throw new InvalidOperationException("owned catalog root cleanup incomplete: " + Path, last);
        }
    }
}
