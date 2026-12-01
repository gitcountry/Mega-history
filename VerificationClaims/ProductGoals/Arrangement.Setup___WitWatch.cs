//◆ Scope: Temporary witness marks and outside watcher of every owned Job member for the Slim driver.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Mega.Tests.ProductGoals
{
    internal static class WitWatch
    {
        private static readonly object Gate = new object();
        private static FileStream _file;
        private static bool _off;
        private static Thread _watcher;
        private static volatile bool _stop;
        private static long _scans;
        private static long _lastScanQpc;
        private static long _maxScanGapQpc;
        private static readonly Dictionary<int, Tracked> Seen = new Dictionary<int, Tracked>();

        private sealed class Tracked
        {
            internal int Pid;
            internal int Parent;
            internal string Name;
            internal string Image;
            internal string CommandLine;
            internal string UserDataDir;
            internal string Found;
            internal long Created;
            internal uint Priority;
            internal IntPtr Handle;
            internal long DetectQpc;
            internal long SignaledQpc;
        }

        internal static void Mark(string label)
        {
            long qpc;
            QueryPerformanceCounter(out qpc);
            long utc;
            GetSystemTimePreciseAsFileTime(out utc);
            Write(qpc, utc, label);
        }

        private static void Write(long qpc, long utc, string label)
        {
            lock (Gate)
            {
                if (_off) return;
                try
                {
                    if (_file == null)
                    {
                        string root = Environment.GetEnvironmentVariable("WIT_OUT");
                        if (string.IsNullOrEmpty(root)) { _off = true; return; }
                        string role = Environment.GetEnvironmentVariable("WIT_ROLE");
                        if (string.IsNullOrEmpty(role)) role = "X";
                        _file = new FileStream(Path.Combine(root, "drv-" + role + "-" + GetCurrentProcessId().ToString(CultureInfo.InvariantCulture) + ".tsv"),
                            FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                        long frequency;
                        QueryPerformanceFrequency(out frequency);
                        byte[] head = Encoding.UTF8.GetBytes(GetCurrentProcessId() + "\t0\t" + qpc + "\t" + utc + "\tqpc.frequency " + frequency + "\n");
                        _file.Write(head, 0, head.Length);
                    }
                    byte[] line = Encoding.UTF8.GetBytes(GetCurrentProcessId() + "\t" + GetCurrentThreadId() + "\t" + qpc + "\t" + utc + "\t" + label.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ') + "\n");
                    _file.Write(line, 0, line.Length);
                    _file.Flush();
                }
                catch (Exception) { _off = true; }
            }
        }

        internal static bool On
        {
            get { return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WIT_OUT")); }
        }

        internal static string Label(List<string> instruction)
        {
            var parts = new List<string>();
            for (int i = 0; i < instruction.Count && i < 8; i++)
            {
                string part = instruction[i] ?? "null";
                parts.Add(part.Length > 60 ? part.Substring(0, 60) + "~" : part);
            }
            return string.Join(" ", parts);
        }

        internal static string Answer(string result)
        {
            if (result == null) return "null";
            return result.Length > 200 ? result.Substring(0, 200) + "~" : result;
        }

        internal static void StartWatcher()
        {
            if (!On) return;
            int self = GetCurrentProcessId();
            IntPtr own = OpenProcess(QueryLimited | Synchronize, false, self);
            long created, exited, kernel, user;
            GetProcessTimes(own, out created, out exited, out kernel, out user);
            lock (Seen) Seen[self] = new Tracked { Pid = self, Parent = 0, Name = "self", Created = created, Handle = own, Found = "self" };
            _watcher = new Thread(Watch) { IsBackground = true, Name = "witness watcher", Priority = ThreadPriority.AboveNormal };
            _watcher.Start();
            Mark("watch.start");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     List every tracked member whose retained handle is still unsignalled, right after an answer.
        //◇   Because:    A live old process at that instant needs no cross-process clock alignment.
        internal static void Alive(string label)
        {
            if (_watcher == null) return;
            var text = new StringBuilder("alive ").Append(label).Append(" |");
            lock (Seen)
            {
                foreach (Tracked t in Seen.Values)
                {
                    if (t.Parent == 0) continue;
                    if (WaitForSingleObject(t.Handle, 0) == 258) text.Append(' ').Append(t.Pid.ToString(CultureInfo.InvariantCulture));
                }
            }
            Mark(text.ToString());
        }

        internal static void StopWatcher()
        {
            if (_watcher == null) return;
            _stop = true;
            _watcher.Join(5000);
            Mark("watch.stop scans=" + _scans + " maxScanGapQpc=" + _maxScanGapQpc);
            Accounting();
            lock (Seen)
            {
                foreach (Tracked t in Seen.Values)
                {
                    long created, exited, kernel, user;
                    bool read = GetProcessTimes(t.Handle, out created, out exited, out kernel, out user);
                    uint code;
                    bool gotCode = GetExitCodeProcess(t.Handle, out code);
                    Mark("proc " + t.Pid + " " + t.Parent + " " + t.Created + " " + (read ? exited : -1) + " "
                        + (gotCode ? code.ToString(CultureInfo.InvariantCulture) : "?") + " " + t.Priority + " " + t.DetectQpc + " "
                        + (read ? kernel + " " + user : "? ?") + " sig=" + t.SignaledQpc + " found=" + t.Found + " " + t.Name
                        + " | " + (t.Image ?? "?") + " | " + (t.CommandLine ?? "?"));
                }
                var roots = new List<string>();
                foreach (Tracked t in Seen.Values)
                {
                    if (t.UserDataDir == null) continue;
                    bool exists = Directory.Exists(t.UserDataDir);
                    Mark("profile " + t.Pid + " exists=" + (exists ? "yes" : "no") + " | " + t.UserDataDir);
                    string root = Path.GetDirectoryName(t.UserDataDir);
                    if (root != null && !roots.Contains(root)) roots.Add(root);
                }
                foreach (string root in roots)
                {
                    string[] left = Directory.Exists(root) ? Directory.GetDirectories(root) : new string[0];
                    var names = new StringBuilder();
                    foreach (string folder in left) names.Append(' ').Append(Path.GetFileName(folder));
                    Mark("profile-root " + left.Length + " | " + root + " |" + names);
                }
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Windows JOBOBJECT_BASIC_ACCOUNTING_INFORMATION (class 1).
        //◇   Fact:       A null handle selects this process's immediate Job; TotalProcesses counts every process ever
        //◇               associated with it, nested Job members included. ActiveProcesses is at offset 40.
        private static void Accounting()
        {
            IntPtr buffer = Marshal.AllocHGlobal(48);
            try
            {
                if (!QueryInformationJobObject(IntPtr.Zero, 1, buffer, 48, IntPtr.Zero)) { Mark("job.accounting unreadable " + Marshal.GetLastWin32Error()); return; }
                int total = Marshal.ReadInt32(buffer, 36);
                int active = Marshal.ReadInt32(buffer, 40);
                int terminated = Marshal.ReadInt32(buffer, 44);
                int tracked;
                lock (Seen) tracked = Seen.Count;
                Mark("job.accounting total=" + total + " active=" + active + " terminated=" + terminated + " tracked=" + tracked);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        private static void Watch()
        {
            while (!_stop)
            {
                try { Scan(); }
                catch (Exception failure) { Mark("watch.fault " + failure.Message); }
                Thread.Sleep(15);
            }
            try { Scan(); }
            catch (Exception) { }
        }

        private static void Scan()
        {
            long now;
            QueryPerformanceCounter(out now);
            if (_lastScanQpc != 0 && now - _lastScanQpc > _maxScanGapQpc) _maxScanGapQpc = now - _lastScanQpc;
            _lastScanQpc = now;
            _scans++;
            lock (Seen)
            {
                foreach (Tracked t in Seen.Values)
                {
                    if (t.SignaledQpc != 0 || t.Parent == 0) continue;
                    if (WaitForSingleObject(t.Handle, 0) != 0) continue;
                    long signaled;
                    QueryPerformanceCounter(out signaled);
                    t.SignaledQpc = signaled;
                }
            }
            foreach (int pid in JobMembers())
            {
                lock (Seen) { if (Seen.ContainsKey(pid)) continue; }
                Track(pid, -1, null, "job");
            }
            IntPtr snapshot = CreateToolhelp32Snapshot(SnapProcess, 0);
            if (snapshot == new IntPtr(-1)) return;
            var entries = new List<Entry>();
            try
            {
                var entry = new Entry { Size = (uint)Marshal.SizeOf(typeof(Entry)) };
                if (!Process32FirstW(snapshot, ref entry)) return;
                do { entries.Add(entry); entry.Size = (uint)Marshal.SizeOf(typeof(Entry)); }
                while (Process32NextW(snapshot, ref entry));
            }
            finally { CloseHandle(snapshot); }
            bool added = true;
            while (added)
            {
                added = false;
                foreach (Entry e in entries)
                {
                    int pid = (int)e.ProcessId;
                    int parent = (int)e.ParentProcessId;
                    lock (Seen)
                    {
                        if (Seen.ContainsKey(pid) || !Seen.ContainsKey(parent)) continue;
                    }
                    if (Track(pid, parent, e.ExeFile, "tree")) added = true;
                }
            }
        }

        //◆ Invariant:    A member is kept only with its creation time read through the retained handle. A tree
        //◆               candidate must not predate its tracked parent; a Job candidate must still be listed once
        //◆               its handle pins the PID, or else not predate a tracked parent.
        private static bool Track(int pid, int parent, string name, string found)
        {
            long qpc;
            QueryPerformanceCounter(out qpc);
            IntPtr handle = OpenProcess(QueryLimited | Synchronize, false, pid);
            if (handle == IntPtr.Zero) return false;
            long created, exited, kernel, user;
            if (!GetProcessTimes(handle, out created, out exited, out kernel, out user)) { CloseHandle(handle); return false; }
            if (parent < 0) parent = (int)Parent(handle);
            Tracked parentTrack;
            lock (Seen) Seen.TryGetValue(parent, out parentTrack);
            if (found == "tree" && (parentTrack == null || created < parentTrack.Created)) { CloseHandle(handle); return false; }
            if (found == "job" && !JobMembers().Contains(pid) && (parentTrack == null || created < parentTrack.Created))
            {
                CloseHandle(handle);
                return false;
            }
            string image = SlimSteps.Image(handle);
            string commandLine = SlimSteps.CommandLine(handle);
            var t = new Tracked
            {
                Pid = pid, Parent = parent, Name = name ?? (image == null ? "?" : Path.GetFileName(image)), Created = created, Handle = handle,
                Priority = GetPriorityClass(handle), DetectQpc = qpc, Image = image, CommandLine = Short(commandLine),
                UserDataDir = UserDataDir(commandLine), Found = found + (parentTrack == null ? "-orphan" : ""),
            };
            lock (Seen)
            {
                if (Seen.ContainsKey(pid)) { CloseHandle(handle); return false; }
                Seen[pid] = t;
            }
            return true;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Chromium switches.
        //◇   Fact:       Only the browser process is started without --type=; its --user-data-dir names the profile.
        private static string UserDataDir(string commandLine)
        {
            if (commandLine == null || commandLine.Contains("--type=")) return null;
            const string Switch = "--user-data-dir=";
            int at = commandLine.IndexOf(Switch, StringComparison.Ordinal);
            if (at < 0) return null;
            at += Switch.Length;
            if (at < commandLine.Length && commandLine[at] == '"')
            {
                int close = commandLine.IndexOf('"', at + 1);
                return close < 0 ? null : commandLine.Substring(at + 1, close - at - 1);
            }
            int end = commandLine.IndexOf(' ', at);
            return end < 0 ? commandLine.Substring(at) : commandLine.Substring(at, end - at);
        }

        private static string Short(string text)
        {
            if (text == null) return null;
            text = text.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
            return text.Length > 400 ? text.Substring(0, 400) : text;
        }

        private static List<int> JobMembers()
        {
            const int Capacity = 4096;
            int size = 8 + Capacity * IntPtr.Size;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                var pids = new List<int>();
                if (!QueryInformationJobObject(IntPtr.Zero, 3, buffer, (uint)size, IntPtr.Zero)) return pids;
                int listed = Marshal.ReadInt32(buffer, 4);
                for (int i = 0; i < listed; i++) pids.Add((int)Marshal.ReadIntPtr(buffer, 8 + i * IntPtr.Size).ToInt64());
                return pids;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Windows PROCESS_BASIC_INFORMATION (0).
        //◇   Fact:       The parent PID is the last of six pointer-sized fields.
        private static long Parent(IntPtr process)
        {
            int size = 6 * IntPtr.Size;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                int returned;
                if (NtQueryInformationProcess(process, 0, buffer, size, out returned) != 0) return -1;
                return Marshal.ReadIntPtr(buffer, 5 * IntPtr.Size).ToInt64();
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Entry
        {
            public uint Size;
            public uint Usage;
            public uint ProcessId;
            public IntPtr DefaultHeapId;
            public uint ModuleId;
            public uint Threads;
            public uint ParentProcessId;
            public int PriorityBase;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string ExeFile;
        }

        private const uint SnapProcess = 0x2;
        private const uint QueryLimited = 0x1000;
        private const uint Synchronize = 0x100000;
        [DllImport("kernel32")] private static extern bool QueryPerformanceCounter(out long value);
        [DllImport("kernel32")] private static extern bool QueryPerformanceFrequency(out long value);
        [DllImport("kernel32")] private static extern void GetSystemTimePreciseAsFileTime(out long value);
        [DllImport("kernel32")] private static extern int GetCurrentProcessId();
        [DllImport("kernel32")] private static extern int GetCurrentThreadId();
        [DllImport("kernel32", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool Process32FirstW(IntPtr snapshot, ref Entry entry);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool Process32NextW(IntPtr snapshot, ref Entry entry);
        [DllImport("kernel32", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32", SetLastError = true)] private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
        [DllImport("kernel32", SetLastError = true)] private static extern bool GetExitCodeProcess(IntPtr process, out uint code);
        [DllImport("kernel32", SetLastError = true)] private static extern uint GetPriorityClass(IntPtr process);
        [DllImport("kernel32", SetLastError = true)] private static extern bool QueryInformationJobObject(IntPtr job, int cls, IntPtr info, uint size, IntPtr returned);
        [DllImport("ntdll")] private static extern int NtQueryInformationProcess(IntPtr process, int cls, IntPtr info, int size, out int returned);
        [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32")] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    }
}
