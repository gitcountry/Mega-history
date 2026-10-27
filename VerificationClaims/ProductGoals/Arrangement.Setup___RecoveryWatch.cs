// ◆ The recovery-watch arrangement: this test executable, as the owned Job's root, starts the shipping EXE in recovery
//   mode as its own child, so the recovery and every process it starts stay members of that one Job, and observes
//   those members to their end; it never ends a process and the assertions own every oracle.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Child side (Run, in the Job root): the request's lines are the bound in milliseconds, then the image
    //   and its arguments in ChildText form. The image starts with this root's own complete environment, no window (so
    //   it gets its own windowless console, whose host is one more Job member) and redirected output. After its end,
    //   every other member of this root's own Job is observed: creation time, parent pid, whether its image is the
    //   started image, and its raw command line read while it is live; then its end, within the bound. A member that
    //   joins meanwhile is observed too; the watch ends when a listing shows no unobserved member and every observed
    //   one has ended. The report is written whole (beside, then renamed). Exit Settled only when the started image and
    //   every member were observed to end within the bound, otherwise Unsettled; nothing is ended here, so at a lapsed
    //   bound the launching Job's own containment is the cleanup.
    internal static class RecoveryWatch
    {
        internal const int Settled = 0;
        internal const int Unsettled = 3;
        internal const string Executable = "Mega.Tests.ProductGoals.exe";

        internal static int Run(string requestPath, string reportPath)
        {
            Stopwatch clock = Stopwatch.StartNew();
            string[] request = File.ReadAllLines(requestPath);
            long bound = long.Parse(request[0], NumberStyles.None, CultureInfo.InvariantCulture);
            string image = ChildText.Decode(request[1]);
            var line = new StringBuilder();
            for (int i = 2; i < request.Length; i++) line.Append(i == 2 ? "" : " ").Append(Quote(ChildText.Decode(request[i])));
            int self;
            using (Process current = Process.GetCurrentProcess()) self = current.Id;
            var info = new ProcessStartInfo(image, line.ToString())
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(requestPath)),
            };
            var report = new List<string>();
            var members = new Dictionary<int, Member>();
            bool settled;
            try
            {
                using (Process started = Process.Start(info))
                {
                    Task<string> output = started.StandardOutput.ReadToEndAsync();
                    Task<string> error = started.StandardError.ReadToEndAsync();
                    bool ended = started.WaitForExit(Remaining(clock, bound));
                    report.Add("started " + started.Id.ToString(CultureInfo.InvariantCulture) + " " + (ended ? started.ExitCode.ToString(CultureInfo.InvariantCulture) : "~"));
                    settled = Observe(self, started.Id, image, members, clock, bound) && ended;
                    bool read = Task.WaitAll(new Task[] { output, error }, Remaining(clock, bound));
                    report.Add("output " + ChildText.Encode(read ? output.Result : null));
                    report.Add("error " + ChildText.Encode(read ? error.Result : null));
                }
                foreach (Member member in members.Values) report.Add(member.Line());
            }
            finally
            {
                foreach (Member member in members.Values) member.Close();
            }
            string beside = reportPath + ".tmp";
            File.WriteAllLines(beside, report);
            File.Move(beside, reportPath);
            return settled ? Settled : Unsettled;
        }

        private static bool Observe(int self, int started, string image, Dictionary<int, Member> members, Stopwatch clock, long bound)
        {
            while (true)
            {
                bool fresh = false;
                foreach (int id in JobProcessIds())
                {
                    if (id == self || id == started || members.ContainsKey(id)) continue;
                    members.Add(id, Member.Open(id, image));
                    fresh = true;
                }
                bool open = false;
                foreach (Member member in members.Values)
                {
                    member.AwaitEnd(Remaining(clock, bound));
                    if (member.State != "exited" && member.State != "gone") open = true;
                }
                if (!fresh && !open) return true;
                if (Remaining(clock, bound) == 0) return false;
            }
        }

        private static int Remaining(Stopwatch clock, long bound)
        {
            long left = bound - clock.ElapsedMilliseconds;
            return left <= 0 ? 0 : left > int.MaxValue ? int.MaxValue : (int)left;
        }

        // [Constraint] The standard Windows argument quoting that CommandLineToArgvW and the CLR invert exactly.
        internal static string Quote(string argument)
        {
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return argument;
            var text = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in argument)
            {
                if (c == '\\') { slashes++; continue; }
                text.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                slashes = 0;
                text.Append(c);
            }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }

        // [Constraint] JobObjectBasicProcessIdList of this process's own (innermost) Job: a null Job handle names it.
        //   The buffer grows until the list is complete; a failed query throws (the root then exits Faulted).
        private static int[] JobProcessIds()
        {
            int capacity = 16;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int size = 8 + IntPtr.Size * capacity;
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    if (!QueryInformationJobObject(IntPtr.Zero, 3, buffer, (uint)size, IntPtr.Zero) && Marshal.GetLastWin32Error() != 234) throw new Win32Exception();
                    int assigned = Marshal.ReadInt32(buffer, 0), listed = Marshal.ReadInt32(buffer, 4);
                    if (listed < assigned) { capacity = assigned + 32; continue; }
                    var ids = new int[listed];
                    for (int i = 0; i < listed; i++) ids[i] = (int)Marshal.ReadIntPtr(buffer, 8 + i * IntPtr.Size).ToInt64();
                    return ids;
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
            throw new InvalidOperationException("the Job's process identifier list kept growing");
        }

        // [Constraint] One observed member. Its identity is the pid, confirmed by a listing of this Job taken after the
        //   handle was opened (the held handle keeps the pid from reuse), plus its creation time. State: live, exited
        //   (exit code and time read after the wait established the end), gone (no longer listed or no longer existing:
        //   ended, exit facts unknown) or unknown (not openable). A fact that could not be read stays absent ("~").
        private sealed class Member
        {
            private IntPtr _handle;
            private int _pid;
            private int _parent = -1;
            private long _created;
            private bool _startedImage;
            private string _image;
            private string _commandLine;
            private int? _exitCode;
            private long _exited;
            private string _detail;

            internal string State { get; private set; }

            internal static Member Open(int pid, string image)
            {
                var member = new Member { _pid = pid, State = "unknown" };
                // [Constraint] SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION: enough to identify, read and await;
                //   nothing that acts on the process.
                IntPtr handle = OpenProcess(0x00100000 | 0x1000, false, pid);
                if (handle == IntPtr.Zero)
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error == 87) member.State = "gone"; else member._detail = "open error " + error.ToString(CultureInfo.InvariantCulture);
                    return member;
                }
                if (Array.IndexOf(JobProcessIds(), pid) < 0)
                {
                    CloseHandle(handle);
                    member.State = "gone";
                    return member;
                }
                member._handle = handle;
                long created, exited, kernel, user;
                if (GetProcessTimes(handle, out created, out exited, out kernel, out user)) member._created = created;
                var basic = new ProcessBasicInformation();
                int returned;
                if (NtQueryInformationProcess(handle, 0, ref basic, Marshal.SizeOf(typeof(ProcessBasicInformation)), out returned) == 0) member._parent = (int)basic.InheritedFromUniqueProcessId.ToUInt64();
                var name = new StringBuilder(1024);
                int length = name.Capacity;
                member._image = QueryFullProcessImageName(handle, 0, name, ref length) ? Path.GetFullPath(name.ToString()) : null;
                member._startedImage = member._image != null && string.Equals(member._image, Path.GetFullPath(image), StringComparison.OrdinalIgnoreCase);
                member._commandLine = CommandLineOf(handle);
                member.State = "live";
                member.AwaitEnd(0);
                return member;
            }

            internal void AwaitEnd(int milliseconds)
            {
                if (State != "live") return;
                uint wait = WaitForSingleObject(_handle, (uint)milliseconds);
                if (wait == 0x102) return;
                if (wait != 0) { State = "unknown"; _detail = "wait failed"; return; }
                uint code;
                long created, exited, kernel, user;
                if (!GetExitCodeProcess(_handle, out code) || !GetProcessTimes(_handle, out created, out exited, out kernel, out user) || exited == 0) { State = "unknown"; _detail = "exit facts unreadable"; return; }
                _exitCode = unchecked((int)code);
                _exited = exited;
                State = "exited";
            }

            internal void Close()
            {
                if (_handle != IntPtr.Zero) CloseHandle(_handle);
                _handle = IntPtr.Zero;
            }

            // [Constraint] "member <pid> <parent> <created> <started image 1|0> <state> <exit code> <exited>
            //   <command line> <detail> <queried image>", times as UTC FILETIME ticks, text in ChildText form.
            internal string Line()
            {
                return "member " + _pid.ToString(CultureInfo.InvariantCulture) + " " + _parent.ToString(CultureInfo.InvariantCulture) + " " +
                    (_created == 0 ? "~" : _created.ToString(CultureInfo.InvariantCulture)) + " " + (_startedImage ? "1" : "0") + " " + State + " " +
                    (_exitCode.HasValue ? _exitCode.Value.ToString(CultureInfo.InvariantCulture) : "~") + " " +
                    (_exited == 0 ? "~" : _exited.ToString(CultureInfo.InvariantCulture)) + " " + ChildText.Encode(_commandLine) + " " + ChildText.Encode(_detail) + " " + ChildText.Encode(_image);
            }

            // [Constraint] ProcessCommandLineInformation (60): a UNICODE_STRING whose buffer follows it in the same
            //   output; null when it could not be read.
            private static string CommandLineOf(IntPtr handle)
            {
                int size;
                NtQueryInformationProcess(handle, 60, IntPtr.Zero, 0, out size);
                if (size <= 0) return null;
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    if (NtQueryInformationProcess(handle, 60, buffer, size, out size) != 0) return null;
                    int bytes = Marshal.ReadInt16(buffer, 0) & 0xFFFF;
                    IntPtr text = Marshal.ReadIntPtr(buffer, IntPtr.Size);
                    return text == IntPtr.Zero ? null : Marshal.PtrToStringUni(text, bytes / 2);
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessBasicInformation
        {
            public IntPtr ExitStatus;
            public IntPtr PebBaseAddress;
            public UIntPtr AffinityMask;
            public IntPtr BasePriority;
            public UIntPtr UniqueProcessId;
            public UIntPtr InheritedFromUniqueProcessId;
        }

        [DllImport("kernel32", SetLastError = true)] private static extern bool QueryInformationJobObject(IntPtr job, int cls, IntPtr info, uint size, IntPtr ret);
        [DllImport("kernel32", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32", SetLastError = true)] private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);
        [DllImport("kernel32")] private static extern uint WaitForSingleObject(IntPtr handle, uint ms);
        [DllImport("kernel32", SetLastError = true)] private static extern bool GetExitCodeProcess(IntPtr process, out uint code);
        [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("ntdll")] private static extern int NtQueryInformationProcess(IntPtr process, int cls, ref ProcessBasicInformation info, int size, out int returned);
        [DllImport("ntdll")] private static extern int NtQueryInformationProcess(IntPtr process, int cls, IntPtr info, int size, out int returned);
    }

    // [Constraint] Test side: owns nothing beyond this run's files in the given case folder, which its case owns. Runs
    //   the recovery-watch root in an owned Job with the case's complete explicit environment, bounded by the watch
    //   bound plus a margin, and reads back what the root reported.
    internal static class RecoveryWatchLaunch
    {
        private const int Margin = 60000;

        internal static string ExecutablePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, RecoveryWatch.Executable); }
        }

        internal static WatchedRecovery Run(string caseFolder, IDictionary<string, string> environment, int boundMs, params string[] arguments)
        {
            return RunImage(caseFolder, environment, boundMs, ShippingRuntimeCommand.ExecutablePath, arguments);
        }

        // [Constraint] The calibration may name an ordinary process instead of recovery, through the identical
        //   watch/Job path, so a short-lived child which disappears before observation can be challenged faithfully.
        internal static WatchedRecovery RunImage(string caseFolder, IDictionary<string, string> environment, int boundMs, string image, params string[] arguments)
        {
            string name = "watch-" + Guid.NewGuid().ToString("N");
            string requestPath = Path.Combine(caseFolder, name + ".request");
            string reportPath = Path.Combine(caseFolder, name + ".report");
            var request = new List<string> { boundMs.ToString(CultureInfo.InvariantCulture), ChildText.Encode(image) };
            foreach (string argument in arguments) request.Add(ChildText.Encode(argument));
            File.WriteAllLines(requestPath, request);
            string stdout = Path.Combine(caseFolder, name + ".out");
            string stderr = Path.Combine(caseFolder, name + ".err");
            string line = RecoveryWatch.Quote(ExecutablePath) + " recovery-watch " + RecoveryWatch.Quote(requestPath) + " " + RecoveryWatch.Quote(reportPath);
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(line, caseFolder, environment, stdout, stderr, boundMs + Margin);
            string[] report = File.Exists(reportPath) ? File.ReadAllLines(reportPath) : new string[0];
            return new WatchedRecovery(launch, report, File.Exists(stderr) ? File.ReadAllText(stderr) : "");
        }
    }

    // [Constraint] One watch as reported: the Job's facts, the started recovery (pid, exit code when it ended, its
    //   output) and every other member the root observed. Nothing here decides an outcome.
    internal sealed class WatchedRecovery
    {
        internal WatchedRecovery(JobLaunchResult launch, string[] report, string rootError)
        {
            Launch = launch;
            RootError = rootError;
            var members = new List<WatchedMember>();
            foreach (string line in report)
            {
                string[] parts = line.Split(' ');
                if (parts[0] == "started")
                {
                    RecoveryPid = int.Parse(parts[1], CultureInfo.InvariantCulture);
                    if (parts[2] != "~") RecoveryExitCode = int.Parse(parts[2], CultureInfo.InvariantCulture);
                }
                else if (parts[0] == "output") Output = ChildText.Decode(parts[1]);
                else if (parts[0] == "error") Error = ChildText.Decode(parts[1]);
                else if (parts[0] == "member") members.Add(new WatchedMember(parts));
            }
            Members = members.ToArray();
        }

        internal JobLaunchResult Launch { get; }
        internal string RootError { get; }
        internal int RecoveryPid { get; }
        internal int? RecoveryExitCode { get; }
        internal string Output { get; }
        internal string Error { get; }
        internal WatchedMember[] Members { get; }

        internal string Describe()
        {
            var text = new StringBuilder(Launch.Describe());
            text.Append(" recovery=").Append(RecoveryPid).Append(" exit=").Append(RecoveryExitCode.HasValue ? RecoveryExitCode.Value.ToString(CultureInfo.InvariantCulture) : "unknown");
            text.Append(" stdout=[").Append(Output).Append("] stderr=[").Append(Error).Append("] watched=[");
            for (int i = 0; i < Members.Length; i++) text.Append(i == 0 ? "" : "; ").Append(Members[i].Describe());
            return text.Append("] rootError=[").Append(RootError).Append("]").ToString();
        }
    }

    internal sealed class WatchedMember
    {
        internal WatchedMember(string[] parts)
        {
            Pid = int.Parse(parts[1], CultureInfo.InvariantCulture);
            Parent = int.Parse(parts[2], CultureInfo.InvariantCulture);
            if (parts[3] != "~") Created = DateTime.FromFileTimeUtc(long.Parse(parts[3], CultureInfo.InvariantCulture));
            StartedImage = parts[4] == "1";
            State = parts[5];
            if (parts[6] != "~") ExitCode = int.Parse(parts[6], CultureInfo.InvariantCulture);
            if (parts[7] != "~") Exited = DateTime.FromFileTimeUtc(long.Parse(parts[7], CultureInfo.InvariantCulture));
            CommandLine = ChildText.Decode(parts[8]);
            Detail = ChildText.Decode(parts[9]);
            Image = ChildText.Decode(parts[10]);
        }

        internal int Pid { get; }
        internal int Parent { get; }
        internal DateTime? Created { get; }
        internal bool StartedImage { get; }
        internal string State { get; }
        internal int? ExitCode { get; }
        internal DateTime? Exited { get; }
        internal string CommandLine { get; }
        internal string Detail { get; }
        internal string Image { get; }

        // [Constraint] The raw command line split by CommandLineToArgvW, the Windows parser the CLR's own argument
        //   split follows; element 0 is the image as written. Null when no command line was read.
        internal string[] Arguments()
        {
            if (CommandLine == null) return null;
            int count;
            IntPtr list = CommandLineToArgvW(CommandLine, out count);
            if (list == IntPtr.Zero) throw new Win32Exception();
            try
            {
                var arguments = new string[count];
                for (int i = 0; i < count; i++) arguments[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(list, i * IntPtr.Size));
                return arguments;
            }
            finally { LocalFree(list); }
        }

        internal string Describe()
        {
            return "pid=" + Pid + " parent=" + Parent + " startedImage=" + StartedImage + " " + State + (ExitCode.HasValue ? "(" + ExitCode.Value + ")" : "") +
                " created=" + (Created.HasValue ? Created.Value.ToString("o") : "unknown") + " ended=" + (Exited.HasValue ? Exited.Value.ToString("o") : "unknown") +
                " image=[" + Image + "] commandLine=[" + CommandLine + "]" + (Detail == null ? "" : " detail=" + Detail);
        }

        [DllImport("shell32", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CommandLineToArgvW(string commandLine, out int count);
        [DllImport("kernel32")] private static extern IntPtr LocalFree(IntPtr memory);
    }
}
