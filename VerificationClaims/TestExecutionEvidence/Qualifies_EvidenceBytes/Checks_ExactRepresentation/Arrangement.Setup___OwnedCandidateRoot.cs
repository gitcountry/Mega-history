//◆ Scope: Owns an isolated candidate directory and reports refused teardown deletion.
//◆ Best-known arts: per-case filesystem isolation; fail-visible cleanup.
//◇ Minimal sufficiency: removes only its own root, never a shared deployment tree.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use an outside sibling whose name extends the root's name.
        //◇   Because:    A naive string prefix would admit this sibling as an inside path.
        internal string Sibling { get { return Path + "x"; } }

        internal string Write(string name, byte[] bytes)
        {
            string file = System.IO.Path.Combine(Path, name);
            File.WriteAllBytes(file, bytes);
            return file;
        }

        //◆ BoundInference:
        //◆   From:       An exclusive read/write open after the candidate read.
        //◆   Warrants:   No conflicting candidate-reader handle remains.
        internal void RequireExclusiveOpen(string file)
        {
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Set the large candidate's length on a sparse file.
        //◇   Because:    The case can exercise declared length without writing a multi-gigabyte payload.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Retry removal after transient sharing failures.
        //◇   Because:    A Windows sharing hold can outlast a single deletion attempt.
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
