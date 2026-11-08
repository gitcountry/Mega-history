//◆ Owns one uniquely named directory under the isolated out-*\bin output and reports refused teardown deletion.
//◆ Best-known arts: per-case filesystem isolation; fail-visible cleanup.
//◇ Minimal sufficiency: one owned directory per instance; no shared state and no configurable root.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestFacilities.Controls_OwnedRoots
{
    //◆ Each instance owns one directory named <prefix> plus a unique leaf, created under the isolated output this
    //◆  test assembly runs from. Removal is refused for a directory outside that boundary and for a root that became
    //◆  a reparse point, is retried while a handle still holds part of it, and reports the retained path naming this
    //◆  instance's noun, so a failure still names which case's root leaked.
    //◇ Anything left under the isolated output also fails the acceptance run, which hashes every file under
    //◇  out-x\bin before and after; the owner reports it first, against the case that owned the root.
    public sealed class OwnedRoot : IDisposable
    {
        private const uint SetSparse = 0x000900C4;
        private readonly string _output;
        private readonly string _prefix;
        private readonly string _noun;
        private bool _disposed;

        public OwnedRoot(string prefix, string noun)
        {
            _prefix = prefix;
            _noun = noun;
            _output = IsolatedOutput();
            Path = System.IO.Path.Combine(_output, prefix + Guid.NewGuid().ToString("N").Substring(0, 12));
            if (Directory.Exists(Path) || File.Exists(Path)) throw new InvalidOperationException("owned " + noun + " root already exists: " + Path);
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        //◆ a sparse file whose declared length is `length` with no allocated data, so a case can offer a
        //◆  multi-gigabyte candidate without writing it.
        public string WriteSparse(string name, long length)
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

        //◆ Removes one directory inside this instance's boundary: its own root, or a sibling beside the root whose
        //◆  name extends the root's. A directory that is already gone is removed work, not a failure.
        //◇ Windows finishes deleting a file only when its last handle closes (a scanner can hold one for a
        //◇  moment), so removal is retried for at most 2 s; a hold that outlasts it is reported, never ignored.
        public void Remove(string directory)
        {
            if (!string.Equals(System.IO.Path.GetDirectoryName(directory), _output, StringComparison.OrdinalIgnoreCase) || !System.IO.Path.GetFileName(directory).StartsWith(_prefix, StringComparison.Ordinal)) throw new InvalidOperationException("refusing to remove a directory outside the owned boundary: " + directory);
            if (!Directory.Exists(directory)) return;
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("owned " + _noun + " root became a reparse point; not removed: " + directory);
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
            throw new InvalidOperationException("owned " + _noun + " root was not removed; a handle still holds part of it: " + directory, refused);
        }

        //◆ Removes the owned root once; a refused removal leaves this instance undisposed, so the owner can retry it.
        public void Dispose()
        {
            if (_disposed) return;
            Remove(Path);
            _disposed = true;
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
