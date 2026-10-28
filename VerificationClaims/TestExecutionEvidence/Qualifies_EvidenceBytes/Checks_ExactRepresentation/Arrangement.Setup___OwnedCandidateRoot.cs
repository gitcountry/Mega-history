// ◆ Owns one unique candidate directory beneath this test assembly's isolated build output and removes it on
//   disposal, reporting a refused deletion instead of leaving it behind.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    // [Constraint] Anything left under the isolated output also fails the acceptance run, which hashes every file
    //   under out-x\bin before and after; this setup reports it first, against the case that owned the root.
    internal sealed class OwnedCandidateRoot : IDisposable
    {
        private const string Prefix = "candidates-";
        private readonly string _output;
        private bool _disposed;

        internal OwnedCandidateRoot()
        {
            _output = IsolatedOutput();
            Path = System.IO.Path.Combine(_output, Prefix + Guid.NewGuid().ToString("N").Substring(0, 12));
            if (Directory.Exists(Path) || File.Exists(Path)) throw new InvalidOperationException("owned candidate root already exists: " + Path);
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        // [Constraint] the beside-the-root sibling whose name extends the root's, for the prefix-containment case;
        //   created under the same isolated output and removed with this root.
        internal string Sibling { get { return Path + "x"; } }

        internal string Write(string name, byte[] bytes)
        {
            string file = System.IO.Path.Combine(Path, name);
            File.WriteAllBytes(file, bytes);
            return file;
        }

        // [Constraint] A successful exclusive open establishes that no earlier file handle remains.
        internal void RequireExclusiveOpen(string file)
        {
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }

        // [Constraint] a sparse file whose declared length is `length` with no allocated data, so a case can offer a
        //   multi-gigabyte candidate without writing it.
        internal string WriteSparse(string name, long length)
        {
            string file = System.IO.Path.Combine(Path, name);
            using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                int returned;
                if (!DeviceIoControl(stream.SafeFileHandle, SetSparse, IntPtr.Zero, 0, IntPtr.Zero, 0, out returned, IntPtr.Zero)) throw new InvalidOperationException("the owned root does not accept sparse files: error " + Marshal.GetLastWin32Error());
                stream.SetLength(length);
            }
            return file;
        }

        private const uint SetSparse = 0x000900C4;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint code, IntPtr input, int inputSize, IntPtr output, int outputSize, out int returned, IntPtr overlapped);

        internal string WriteSibling(string name, byte[] bytes)
        {
            Directory.CreateDirectory(Sibling);
            string file = System.IO.Path.Combine(Sibling, name);
            File.WriteAllBytes(file, bytes);
            return file;
        }

        // [Workaround] Windows finishes deleting a file only when its last handle closes (a scanner can hold one for a
        //   moment), so removal is retried for at most 2 s; a hold that outlasts it is reported, never ignored.
        public void Dispose()
        {
            if (_disposed) return;
            Remove(Sibling);
            Remove(Path);
            _disposed = true;
        }

        private void Remove(string directory)
        {
            if (!string.Equals(System.IO.Path.GetDirectoryName(directory), _output, StringComparison.OrdinalIgnoreCase) || !System.IO.Path.GetFileName(directory).StartsWith(Prefix, StringComparison.Ordinal)) throw new InvalidOperationException("refusing to remove a directory outside the owned boundary: " + directory);
            if (!Directory.Exists(directory)) return;
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("owned candidate root became a reparse point; not removed: " + directory);
            Exception refused = null;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                try
                {
                    Directory.Delete(directory, true);
                }
                catch (IOException failure) { refused = failure; }
                catch (UnauthorizedAccessException failure) { refused = failure; }
                if (!Directory.Exists(directory)) return;
                Thread.Sleep(50);
            }
            throw new InvalidOperationException("owned candidate root was not removed; a handle still holds part of it: " + directory, refused);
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
