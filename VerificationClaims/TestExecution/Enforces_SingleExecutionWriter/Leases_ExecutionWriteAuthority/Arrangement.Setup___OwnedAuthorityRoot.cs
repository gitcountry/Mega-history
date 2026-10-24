// ◆ Owns one unique authority-store directory beneath this test assembly's isolated build output and removes it on
//   disposal, reporting a refused deletion instead of leaving it behind.
using System;
using System.IO;
using System.Threading;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] Anything left in an owned root also fails the acceptance run, which hashes every file under its
    //   out-x\bin before and after; this setup reports it first, against the case that owned the root.
    internal sealed class AuthorityRootSetup : IDisposable
    {
        private const string Prefix = "authority-";
        private readonly string _output;
        private bool _disposed;

        // [Constraint] The isolated root is <root>\out-x\bin\ (shared bin) or <root>\out-x\bin\<project>\ (one folder
        //   per project, SDK route 97).
        internal AuthorityRootSetup()
        {
            _output = IsolatedOutput();
            Path = System.IO.Path.Combine(_output, Prefix + Guid.NewGuid().ToString("N").Substring(0, 12));
            if (Directory.Exists(Path) || File.Exists(Path)) throw new InvalidOperationException("owned authority root already exists: " + Path);
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        // [Workaround] Windows finishes deleting a file only when its last handle closes (a scanner can hold one for a
        //   moment), so removal is retried for at most 2 s; a hold that outlasts it is reported, never ignored, and a
        //   later Dispose tries again.
        public void Dispose()
        {
            if (_disposed) return;
            string parent = System.IO.Path.GetDirectoryName(Path);
            if (!string.Equals(parent, _output, StringComparison.OrdinalIgnoreCase) || !System.IO.Path.GetFileName(Path).StartsWith(Prefix, StringComparison.Ordinal)) throw new InvalidOperationException("refusing to remove a directory outside the owned boundary: " + Path);
            if (!Directory.Exists(Path))
            {
                _disposed = true;
                return;
            }
            if ((File.GetAttributes(Path) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("owned authority root became a reparse point; not removed: " + Path);
            Exception refused = null;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                try
                {
                    Directory.Delete(Path, true);
                }
                catch (IOException failure) { refused = failure; }
                catch (UnauthorizedAccessException failure) { refused = failure; }
                if (!Directory.Exists(Path))
                {
                    _disposed = true;
                    return;
                }
                Thread.Sleep(50);
            }
            throw new InvalidOperationException("owned authority root was not removed; a handle or process still holds part of it: " + Path, refused);
        }

        private static string IsolatedOutput()
        {
            string output = System.IO.Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
            var folder = new DirectoryInfo(output);
            bool shared = folder.Name == "bin" && folder.Parent != null && folder.Parent.Name.StartsWith("out-", StringComparison.Ordinal);
            bool perProject = folder.Parent != null && folder.Parent.Name == "bin" && folder.Parent.Parent != null && folder.Parent.Parent.Name.StartsWith("out-", StringComparison.Ordinal);
            if (!shared && !perProject) throw new InvalidOperationException("the test assembly is not running from an isolated out-*\\bin output: " + output);
            return output;
        }
    }
}
