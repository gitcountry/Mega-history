// ◆ Owns one unique temporary-frame root beneath this test assembly's isolated build output and removes it on
//   disposal, reporting a refused removal instead of leaving it behind.
using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Anything left in an owned root also fails the acceptance run, which hashes every file under its
    //   out-x\bin before and after; Snapshot lists every path beneath the root so a case can prove what changed.
    internal sealed class OwnedFrameRoot : IDisposable
    {
        private const string Prefix = "frames-";
        private readonly string _output;
        private bool _disposed;

        internal OwnedFrameRoot()
        {
            _output = IsolatedOutput();
            Path = System.IO.Path.Combine(_output, Prefix + Guid.NewGuid().ToString("N").Substring(0, 12));
            if (Directory.Exists(Path) || File.Exists(Path)) throw new InvalidOperationException("owned frame root already exists: " + Path);
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        internal string[] Snapshot()
        {
            return Directory.GetFileSystemEntries(Path, "*", SearchOption.AllDirectories).Select(p => p.Substring(Path.Length)).OrderBy(p => p, StringComparer.Ordinal).ToArray();
        }

        // [Workaround] Windows finishes deleting a file only when its last handle closes (a scanner can hold one for a
        //   moment), so removal is retried for at most 2 s; a hold that outlasts it is reported, never ignored.
        public void Dispose()
        {
            if (_disposed) return;
            string parent = System.IO.Path.GetDirectoryName(Path);
            if (!string.Equals(parent, _output, StringComparison.OrdinalIgnoreCase) || !System.IO.Path.GetFileName(Path).StartsWith(Prefix, StringComparison.Ordinal)) throw new InvalidOperationException("refusing to remove a directory outside the owned boundary: " + Path);
            Exception refused = null;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                if (!Directory.Exists(Path))
                {
                    _disposed = true;
                    return;
                }
                if ((File.GetAttributes(Path) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("owned frame root became a reparse point; not removed: " + Path);
                try
                {
                    Directory.Delete(Path, true);
                }
                catch (IOException failure) { refused = failure; }
                catch (UnauthorizedAccessException failure) { refused = failure; }
                Thread.Sleep(50);
            }
            if (!Directory.Exists(Path))
            {
                _disposed = true;
                return;
            }
            throw new InvalidOperationException("owned frame root was not removed; a handle still holds part of it: " + Path, refused);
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
