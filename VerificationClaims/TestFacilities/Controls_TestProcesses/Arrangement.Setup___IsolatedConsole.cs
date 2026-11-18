//◆ Scope: Owns process console launch and standing in the existing neutral process facility.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Mega.Tests.TestFacilities.Controls_TestProcesses
{
    //◆ Invariant:    One reading of a console's standing, never of the reader alone. Attached: the reader was on a
    //◆               console, whose code pages and other attached processes were read then. Otherwise Error is the
    //◆               Win32 error of the refused read or attach: 6 when the process read has no console, 5 when the
    //◆               reader already had one.
    public sealed class ConsoleStanding
    {
        private ConsoleStanding(bool attached, int error, int inputCodePage, int outputCodePage, int[] clients)
        {
            Attached = attached;
            Error = error;
            InputCodePage = inputCodePage;
            OutputCodePage = outputCodePage;
            Clients = clients;
        }

        public bool Attached { get; }
        public int Error { get; }
        public int InputCodePage { get; }
        public int OutputCodePage { get; }
        public int[] Clients { get; }

        internal static ConsoleStanding On(int inputCodePage, int outputCodePage, int[] clients)
        {
            return new ConsoleStanding(true, 0, inputCodePage, outputCodePage, clients);
        }

        internal static ConsoleStanding None(int error)
        {
            return new ConsoleStanding(false, error, 0, 0, new int[0]);
        }

        public string Describe()
        {
            if (!Attached) return "none " + Number(Error);
            var clients = new StringBuilder();
            foreach (int client in Clients) clients.Append(clients.Length == 0 ? "" : ",").Append(Number(client));
            return "attached " + Number(InputCodePage) + " " + Number(OutputCodePage) + " "
                + (clients.Length == 0 ? "-" : clients.ToString());
        }

        public static ConsoleStanding Parse(string text)
        {
            string[] parts = text.Split(' ');
            if (parts.Length == 2 && parts[0] == "none") return None(Read(parts[1]));
            if (parts.Length != 4 || parts[0] != "attached") throw new FormatException("not a console standing: " + text);
            var clients = new List<int>();
            if (parts[3] != "-") foreach (string client in parts[3].Split(',')) clients.Add(Read(client));
            return On(Read(parts[1]), Read(parts[2]), clients.ToArray());
        }

        private static int Read(string text)
        {
            return int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }

    //◆ Scope:
    //◆   Covers:     The facility image's vectors and the standing reads behind them. report FILE writes the
    //◆               standing of the console it started on. own CODEPAGE FILE IMAGE [ARGUMENT...] sets the fresh
    //◆               console it alone is on to CODEPAGE, starts IMAGE on that console with its own standard handles,
    //◆               names the child in FILE.child, and reports the console again after the child ended. hold FILE
    //◆               EVENT reports its identity, then waits for the caller-owned event as a timeout calibration child.
    //◆               leave-held REPORT READY CHILD_EVENT ROOT_EVENT publishes both identities, waits for ROOT_EVENT,
    //◆               then exits while its hold child still awaits CHILD_EVENT. It changes no console code page.
    //◆   Excludes:   Any console another process shares: own refuses it and changes nothing. No vector uses the
    //◆               framework Console, so no read here sets an encoding.
    public static class IsolatedConsole
    {
        public const string Executable = "Mega.Tests.TestFacilities.Controls_TestProcesses.exe";
        public const int Usage = 2;
        public const int Refused = 3;
        private const int StdInput = -10;
        private const int StdOutput = -11;
        private const int StdError = -12;
        private const uint HandleFlagInherit = 1;
        private const int UseStdHandles = 0x100;
        private const uint Infinite = 0xFFFFFFFF;

        public static string ExecutablePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Executable); }
        }

        //◆ Invariant:    own writes the child's pid and creation ticks there, complete or not at all, right after
        //◆               the child was created.
        public static string ChildFile(string reportPath)
        {
            return reportPath + ".child";
        }

        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "report")
            {
                Write(args[1], new[] { "pid=" + Number(Process.GetCurrentProcess().Id), "standing=" + Own().Describe() });
                return 0;
            }
            if (args.Length == 3 && args[0] == "hold")
            {
                using (EventWaitHandle release = EventWaitHandle.OpenExisting(args[2]))
                {
                    using (Process self = Process.GetCurrentProcess())
                        Write(args[1], new[] { "pid=" + Number(self.Id),
                            "created=" + self.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture) });
                    release.WaitOne();
                    return 0;
                }
            }
            if (args.Length == 5 && args[0] == "leave-held")
                return Run(0, args[1], ExecutablePath, new[] { "hold", args[2], args[3] }, args[4]);
            int codePage;
            if (args.Length >= 4 && args[0] == "own" && int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out codePage) && codePage > 0)
                return Run(codePage, args[2], args[3], Tail(args, 4), null);
            return Usage;
        }

        //◆ Duty:
        //◆   Actor:      The calling process
        //◆   Do:         Read the console it is on; it stays on it.
        public static ConsoleStanding Own()
        {
            int self = Process.GetCurrentProcess().Id;
            var listed = new uint[64];
            uint count = GetConsoleProcessList(listed, (uint)listed.Length);
            if (count > listed.Length)
            {
                listed = new uint[count + 16];
                count = GetConsoleProcessList(listed, (uint)listed.Length);
            }
            if (count == 0 || count > listed.Length) return ConsoleStanding.None(Marshal.GetLastWin32Error());
            var clients = new List<int>();
            for (int at = 0; at < count; at++) if ((int)listed[at] != self) clients.Add((int)listed[at]);
            return ConsoleStanding.On((int)GetConsoleCP(), (int)GetConsoleOutputCP(), clients.ToArray());
        }

        //◆ Precondition:
        //◆   Requires:   The calling process is on no console.
        //◆   By:         The attach refuses with 5 and the caller keeps its own console.
        //◆ Duty:
        //◆   Actor:      The calling process
        //◆   Do:         Attach to the console of pid, read it from inside, and leave it again before answering.
        public static ConsoleStanding Of(int pid)
        {
            if (!AttachConsole((uint)pid)) return ConsoleStanding.None(Marshal.GetLastWin32Error());
            try
            {
                return Own();
            }
            finally
            {
                FreeConsole();
            }
        }

        //◆ Duty:
        //◆   Actor:      The calling test
        //◆   Do:         Start this image on a fresh hidden console inside the existing owned Job, with explicit
        //◆               standard handles. Return its complete normal/forced and cleanup observations.
        internal static JobLaunchResult RunOnFreshConsole(string arguments, string directory, int boundMs)
        {
            string token = Guid.NewGuid().ToString("N");
            return JobLaunch.RunOnFreshConsole(JobLaunch.Quote(ExecutablePath) + " " + arguments, directory,
                Path.Combine(directory, "console-" + token + ".out"),
                Path.Combine(directory, "console-" + token + ".err"), boundMs);
        }

        public static Dictionary<string, string> ReadReport(string path)
        {
            var report = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in File.ReadAllLines(path))
            {
                int split = line.IndexOf('=');
                if (split > 0) report[line.Substring(0, split)] = line.Substring(split + 1);
            }
            return report;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     The own vector refuses unless this process is the console's only attached process.
        //◇   Because:    A shared console is someone else's, such as the shell that runs the tests. Setting its code
        //◇               page would change their session; only a console made for this process is changed.
        private static int Run(int codePage, string reportPath, string image, string[] arguments,
            string rootExitEvent)
        {
            var lines = new List<string> { "pid=" + Number(Process.GetCurrentProcess().Id) };
            ConsoleStanding start = Own();
            lines.Add("start=" + start.Describe());
            if (rootExitEvent == null)
            {
                if (!start.Attached || start.Clients.Length != 0) return Refuse(reportPath, lines, "the console is not this process's alone");
                if (!SetConsoleCP((uint)codePage) || !SetConsoleOutputCP((uint)codePage))
                    return Refuse(reportPath, lines, "the code page could not be set: " + Number(Marshal.GetLastWin32Error()));
                ConsoleStanding set = Own();
                lines.Add("set=" + set.Describe());
                if (set.InputCodePage != codePage || set.OutputCodePage != codePage) return Refuse(reportPath, lines, "the code page read back differs");
            }
            IntPtr input = GetStdHandle(StdInput), output = GetStdHandle(StdOutput), error = GetStdHandle(StdError);
            foreach (IntPtr handle in new[] { input, output, error })
            {
                if (handle != IntPtr.Zero && handle != new IntPtr(-1)) SetHandleInformation(handle, HandleFlagInherit, HandleFlagInherit);
            }
            var startup = new StartupInfo { cb = Marshal.SizeOf(typeof(StartupInfo)), dwFlags = UseStdHandles, hStdInput = input, hStdOutput = output, hStdError = error };
            ProcessInformation child;
            if (!CreateProcess(image, CommandLine(image, arguments), IntPtr.Zero, IntPtr.Zero, true, 0, IntPtr.Zero, null, ref startup, out child))
                return Refuse(reportPath, lines, "the child could not be created: " + Number(Marshal.GetLastWin32Error()));
            CloseHandle(child.hThread);
            try
            {
                long created, exited, kernel, user;
                if (!GetProcessTimes(child.hProcess, out created, out exited, out kernel, out user)) throw new Win32Exception();
                string identity = Number(child.dwProcessId) + " " + DateTime.FromFileTimeUtc(created).Ticks.ToString(CultureInfo.InvariantCulture);
                Write(ChildFile(reportPath), new[] { identity });
                lines.Add("child=" + identity);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Close this process's own standard handles once the child holds them.
                //◇   Because:    Then the child is their last holder here, so a reader of those pipes sees their end
                //◇               when the child ends, exactly as if the child had been started directly.
                foreach (IntPtr handle in Distinct(input, output, error)) CloseHandle(handle);
                if (rootExitEvent != null)
                {
                    using (Process self = Process.GetCurrentProcess())
                        lines.Add("created=" + self.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture));
                    Write(reportPath, lines);
                    using (EventWaitHandle exit = EventWaitHandle.OpenExisting(rootExitEvent)) exit.WaitOne();
                    return 0;
                }
                WaitForSingleObject(child.hProcess, Infinite);
                uint code;
                if (!GetExitCodeProcess(child.hProcess, out code)) throw new Win32Exception();
                lines.Add("child-exit=" + code.ToString(CultureInfo.InvariantCulture));
                lines.Add("end=" + Own().Describe());
                Write(reportPath, lines);
                return unchecked((int)code);
            }
            finally
            {
                CloseHandle(child.hProcess);
            }
        }

        private static int Refuse(string reportPath, List<string> lines, string reason)
        {
            lines.Add("refused=" + reason);
            Write(reportPath, lines);
            return Refused;
        }

        private static List<IntPtr> Distinct(params IntPtr[] handles)
        {
            var distinct = new List<IntPtr>();
            foreach (IntPtr handle in handles)
            {
                if (handle != IntPtr.Zero && handle != new IntPtr(-1) && !distinct.Contains(handle)) distinct.Add(handle);
            }
            return distinct;
        }

        private static StringBuilder CommandLine(string image, string[] arguments)
        {
            var line = new StringBuilder(JobLaunch.Quote(image));
            foreach (string argument in arguments) line.Append(' ').Append(JobLaunch.Quote(argument));
            return line;
        }

        private static string[] Tail(string[] args, int from)
        {
            var tail = new string[args.Length - from];
            Array.Copy(args, from, tail, 0, tail.Length);
            return tail;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Publish each report by rename of a complete temporary file.
        //◇   Because:    A course polls the child file while this process runs; it must never read a partial one.
        private static void Write(string path, IEnumerable<string> lines)
        {
            string temporary = path + ".tmp";
            File.WriteAllLines(temporary, lines);
            File.Move(temporary, path);
        }

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct StartupInfo
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute;
            public int dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInformation
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [DllImport("kernel32", SetLastError = true)] private static extern uint GetConsoleProcessList(uint[] list, uint count);
        [DllImport("kernel32", SetLastError = true)] private static extern uint GetConsoleCP();
        [DllImport("kernel32", SetLastError = true)] private static extern uint GetConsoleOutputCP();
        [DllImport("kernel32", SetLastError = true)] private static extern bool SetConsoleCP(uint codePage);
        [DllImport("kernel32", SetLastError = true)] private static extern bool SetConsoleOutputCP(uint codePage);
        [DllImport("kernel32", SetLastError = true)] private static extern bool AttachConsole(uint processId);
        [DllImport("kernel32", SetLastError = true)] private static extern bool FreeConsole();
        [DllImport("kernel32", SetLastError = true)] private static extern IntPtr GetStdHandle(int which);
        [DllImport("kernel32", SetLastError = true)] private static extern bool SetHandleInformation(IntPtr handle, uint mask, uint flags);
        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool CreateProcess(string image, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, uint flags, IntPtr environment, string directory, ref StartupInfo startup, out ProcessInformation created);
        [DllImport("kernel32", SetLastError = true)] private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
        [DllImport("kernel32", SetLastError = true)] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32", SetLastError = true)] private static extern bool GetExitCodeProcess(IntPtr process, out uint code);
        [DllImport("kernel32", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);
    }
}
