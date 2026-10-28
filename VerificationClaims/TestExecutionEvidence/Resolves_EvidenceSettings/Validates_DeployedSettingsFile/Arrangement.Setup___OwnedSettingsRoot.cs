// ◆ Owns one unique settings directory beneath this test assembly's isolated build output and removes it on
//   disposal, reporting a refused deletion instead of leaving it behind.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    // [Constraint] Anything left under the isolated output also fails the acceptance run, which hashes every file
    //   under out-x\bin before and after; this setup reports it first, against the case that owned the root. Each
    //   case owns its own root, so parallel cases never share a file.
    internal sealed class OwnedSettingsRoot : IDisposable
    {
        private const string Prefix = "settings-";
        private const uint SetSparse = 0x000900C4;
        private readonly string _output;
        private bool _disposed;

        internal OwnedSettingsRoot()
        {
            _output = IsolatedOutput();
            Path = System.IO.Path.Combine(_output, Prefix + Guid.NewGuid().ToString("N").Substring(0, 12));
            if (Directory.Exists(Path) || System.IO.File.Exists(Path)) throw new InvalidOperationException("owned settings root already exists: " + Path);
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        internal string File(string name) { return System.IO.Path.Combine(Path, name); }

        internal string Write(string name, byte[] bytes)
        {
            string file = File(name);
            System.IO.File.WriteAllBytes(file, bytes);
            return file;
        }

        // [Constraint] A successful exclusive open establishes that no earlier file handle remains.
        internal void RequireExclusiveOpen(string file)
        {
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }

        // [Constraint] a sparse file whose declared length is `length` with no allocated data.
        internal string WriteSparse(string name, long length)
        {
            string file = File(name);
            using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                int returned;
                if (!DeviceIoControl(stream.SafeFileHandle, SetSparse, IntPtr.Zero, 0, IntPtr.Zero, 0, out returned, IntPtr.Zero)) throw new InvalidOperationException("the owned root does not accept sparse files: error " + Marshal.GetLastWin32Error());
                stream.SetLength(length);
            }
            return file;
        }

        // [Workaround] Windows finishes deleting a file only when its last handle closes (a scanner can hold one for a
        //   moment), so removal is retried for at most 2 s; a hold that outlasts it is reported, never ignored.
        public void Dispose()
        {
            if (_disposed) return;
            if (!string.Equals(System.IO.Path.GetDirectoryName(Path), _output, StringComparison.OrdinalIgnoreCase) || !System.IO.Path.GetFileName(Path).StartsWith(Prefix, StringComparison.Ordinal)) throw new InvalidOperationException("refusing to remove a directory outside the owned boundary: " + Path);
            if (!Directory.Exists(Path))
            {
                _disposed = true;
                return;
            }
            if ((System.IO.File.GetAttributes(Path) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("owned settings root became a reparse point; not removed: " + Path);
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
            throw new InvalidOperationException("owned settings root was not removed; a handle still holds part of it: " + Path, refused);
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

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint code, IntPtr input, int inputSize, IntPtr output, int outputSize, out int returned, IntPtr overlapped);
    }
}
