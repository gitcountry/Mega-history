// ◆ A unique storage root owned by one test: created empty, listed for discovery, deleted at the end, with an
//   incomplete deletion reported as a failure.
using System;
using System.IO;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal sealed class OwnedCatalogRoot : IDisposable
    {
        internal OwnedCatalogRoot()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mega-d1-catalog-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }
        internal StorageRoot Root { get { return new StorageRoot(Path); } }

        // [Constraint] every file under the root, so a test finds what the store created without naming its layout.
        internal string[] Files() { return Directory.GetFiles(Path, "*", SearchOption.AllDirectories); }

        internal string OnlyFile()
        {
            string[] files = Files();
            if (files.Length != 1) throw new InvalidOperationException("expected exactly one file under the owned root, found " + files.Length + ": " + string.Join(", ", files));
            return files[0];
        }

        // [Constraint] deletes only this root; a failure is thrown so the run reports the incomplete cleanup.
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
            throw new InvalidOperationException("owned catalog root cleanup incomplete: " + Path, last);
        }
    }
}
