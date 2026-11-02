//◆ Owns one fresh temp root for exclusion files and folder observations, removed when the case ends.
//◆ Best-known arts: per-case filesystem isolation; owner-driven cleanup.
//◇ Minimal sufficiency: one owned root with named subdirectories; no shared global fixture.
using System;
using System.IO;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ Under the process TEMP directory with a fresh GUID name, so concurrent cases and runs never share a
    //◆  root. Dispose runs after every held handle of the case was already closed, so the delete never races a
    //◆  live handle.
    internal sealed class DispatchFilesRootSetup : IDisposable
    {
        internal DispatchFilesRootSetup()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "mega-dispatch-files-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        internal string Sub(string name)
        {
            string sub = System.IO.Path.Combine(Path, name);
            Directory.CreateDirectory(sub);
            return sub;
        }

        //◇ A name under this root that is deliberately never created, for a missing-directory observation.
        internal string Uncreated(string name)
        {
            return System.IO.Path.Combine(Path, name);
        }

        public void Dispose()
        {
            if (Directory.Exists(Path)) Directory.Delete(Path, true);
        }
    }
}
