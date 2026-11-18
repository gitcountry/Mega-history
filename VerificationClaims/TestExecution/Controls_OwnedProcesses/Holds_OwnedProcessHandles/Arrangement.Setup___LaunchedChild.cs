//◆ Scope: Owns the compiled worker, descendant, launcher and probe modes, and each owned child root's cleanup.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Mega.Tests.TestFacilities.Controls_TestTime;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Scope:        Workers publish exact identity, await release and exit 29; probes reset the known event; launchers
    //◆               report real calls. Tree workers record their immediate Job before spawning, then publish and
    //◆               release/join their own grandchild.
    internal static class LaunchedChild
    {
        internal const int WorkerExitCode = 29;
        internal const string GrandchildFolder = "grandchild";
        private const string FirstJobFile = "first-job.txt";
        private static readonly TimeSpan Published = TimeSpan.FromSeconds(10);

        internal static string Executable
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles.exe"); }
        }

        internal static int Run(string[] args)
        {
            if (args.Length == 2 && args[0] == "worker") return ChildRoot.PublishThenAwaitRelease(args[1], WorkerExitCode);
            if (args.Length == 2 && args[0] == "tree-worker") return TreeWorker(args[1]);
            if (args.Length == 3 && args[0] == "inherit-probe") return Probe(args[1], args[2]);
            if (args.Length >= 3 && args[0] == "env-probe") return EnvironmentProbe(args);
            if (args.Length >= 2 && args[0] == "args-probe") return ArgumentProbe(args);
            if (args.Length == 2 && args[0] == "hidden-probe") return HiddenProbe(args[1]);
            if (args.Length == 4 && args[0] == "launcher") return Launcher(args[1], args[2], args[3]);
            return 64;
        }

        internal static NativeLaunchSpec WorkerSpec(string workerRoot)
        {
            return new NativeLaunchSpec(Executable, ImmutableArray.Create("worker", workerRoot), ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ConsoleAttachment.Ordinary);
        }

        //◆ Precondition: The tree worker's root must exist; its grandchild folder is created by the tree worker itself.
        internal static NativeLaunchSpec TreeWorkerSpec(string treeRoot)
        {
            return new NativeLaunchSpec(Executable, ImmutableArray.Create("tree-worker", treeRoot), ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ConsoleAttachment.Ordinary);
        }

        internal static string GrandchildOf(string treeRoot)
        {
            return Path.Combine(treeRoot, GrandchildFolder);
        }

        //◆ Invariant:    The tree worker's first-act record, waited for at most the publication bound: the pids its
        //◆               immediate Job listed at that act; empty when that Job's list could not be read (no Job); null
        //◆               when no record appeared.
        internal static int[] ReadFirstJobPids(string treeRoot)
        {
            string path = Path.Combine(treeRoot, FirstJobFile);
            var waited = Stopwatch.StartNew();
            while (!File.Exists(path) && waited.Elapsed < Published) Thread.Sleep(20);
            if (!File.Exists(path)) return null;
            string record = File.ReadAllText(path);
            if (!record.StartsWith("pids ", StringComparison.Ordinal)) return new int[0];
            string listed = record.Substring(5);
            return listed.Length == 0 ? new int[0] : listed.Split(',').Select(pid => int.Parse(pid, NumberStyles.None, CultureInfo.InvariantCulture)).ToArray();
        }

        internal static bool FirstJobRecorded(string treeRoot)
        {
            return File.Exists(Path.Combine(treeRoot, FirstJobFile));
        }

        internal static void ReleaseGrandchild(string treeRoot)
        {
            string folder = GrandchildOf(treeRoot);
            string release = Path.Combine(folder, "release");
            if (Directory.Exists(folder) && !File.Exists(release)) File.WriteAllText(release, "release");
        }

        //◆ Invariant:    The pid list of the Job this process is immediately in (JobObjectBasicProcessIdList through a
        //◆               null Job handle): "pids <p1,p2,...>", or "none <error>" when it cannot be read. The buffer
        //◆               grows while the assigned count exceeds what was listed, at most eight times.
        private static string ImmediateJobPids()
        {
            int capacity = 64;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int size = 8 + IntPtr.Size * capacity;
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    if (!QueryInformationJobObject(IntPtr.Zero, 3, buffer, (uint)size, IntPtr.Zero))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error != 234) return "none " + error.ToString(CultureInfo.InvariantCulture);
                    }
                    int assigned = Marshal.ReadInt32(buffer, 0), listed = Marshal.ReadInt32(buffer, 4);
                    if (listed < assigned)
                    {
                        capacity = assigned + 64;
                        continue;
                    }
                    var pids = new List<string>();
                    for (int at = 0; at < listed; at++) pids.Add(Marshal.ReadIntPtr(buffer, 8 + at * IntPtr.Size).ToInt64().ToString(CultureInfo.InvariantCulture));
                    return "pids " + string.Join(",", pids);
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            return "none 234";
        }

        private static int TreeWorker(string root)
        {
            string staged = Path.Combine(root, FirstJobFile + ".tmp");
            File.WriteAllText(staged, ImmediateJobPids());
            File.Move(staged, Path.Combine(root, FirstJobFile));
            string grandchild = GrandchildOf(root);
            Directory.CreateDirectory(grandchild);
            using (Process.Start(new ProcessStartInfo(Executable, "worker " + ChildRoot.Quote(grandchild)) { UseShellExecute = false, CreateNoWindow = true }))
            {
            }
            int code = ChildRoot.PublishThenAwaitRelease(root, WorkerExitCode);
            ReleaseGrandchild(root);
            return code;
        }

        //◆ Duty:
        //◆   Actor:      The child arrangement
        //◆   Do:         Runs a launcher action as the root of a fresh Controls_TestProcesses kill-on-close Job and
        //◆               returns the facility's own account of every member; the report is read separately.
        internal static JobLaunchResult RunLauncher(ChildRoot root, string action, string workerRoot)
        {
            string command = ChildRoot.Quote(Executable) + " launcher " + action + " " + ChildRoot.Quote(ReportOf(root)) + " " + ChildRoot.Quote(workerRoot);
            return JobLaunch.Run(command, root.Path, Path.Combine(root.Path, "stdout.txt"), Path.Combine(root.Path, "stderr.txt"), 60000, IntPtr.Zero);
        }

        internal static string ReportOf(ChildRoot root)
        {
            return Path.Combine(root.Path, "report.txt");
        }

        internal static Dictionary<string, string> ReadReport(string path)
        {
            var report = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!File.Exists(path)) return report;
            foreach (string line in File.ReadAllLines(path))
            {
                int at = line.IndexOf('=');
                if (at > 0) report[line.Substring(0, at)] = line.Substring(at + 1);
            }
            return report;
        }

        private static int Probe(string handleValue, string resultPath)
        {
            long value = long.Parse(handleValue, CultureInfo.InvariantCulture);
            bool reset = ResetEvent(new IntPtr(value));
            int error = reset ? 0 : Marshal.GetLastWin32Error();
            File.WriteAllText(resultPath, "reset=" + reset + " error=" + error.ToString(CultureInfo.InvariantCulture));
            return 0;
        }

        private static int EnvironmentProbe(string[] args)
        {
            var lines = new List<string>();
            for (int at = 2; at < args.Length; at++)
            {
                string value = Environment.GetEnvironmentVariable(args[at]);
                lines.Add(value == null ? args[at] : args[at] + "=" + value);
            }
            File.WriteAllLines(args[1], lines);
            return 0;
        }

        //◆ Invariant:    Writes each argument after the result path as this child received it, one per line, each as
        //◆               its UTF-16 code units in hexadecimal, so quotes, spaces, backslashes and empty arguments
        //◆               survive the file.
        private static int ArgumentProbe(string[] args)
        {
            var lines = new List<string>();
            for (int at = 2; at < args.Length; at++) lines.Add(Hex(args[at]));
            File.WriteAllLines(args[1], lines);
            return 0;
        }

        private static int HiddenProbe(string resultPath)
        {
            File.WriteAllLines(resultPath, HiddenEnvironment.Entries());
            return 0;
        }

        internal static string Hex(string text)
        {
            var hex = new System.Text.StringBuilder("u");
            foreach (char unit in text) hex.Append(((int)unit).ToString("x4", CultureInfo.InvariantCulture));
            return hex.ToString();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Put hidden-drive and stdio changes in the owned launcher.
        //◇   Because:    Hidden-drive and stdio mutations occur only in this owned launcher, never the shared test
        //◇               host.
        private static int Launcher(string action, string reportPath, string workerRoot)
        {
            var lines = new List<string>();
            var cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
            if (action == "kill")
            {
                var host = new NativeProcessHost(TimeProvider.System);
                NativeLaunchOutcome created = host.Create(WorkerSpec(workerRoot), cut, CancellationToken.None);
                lines.Add("create=" + created.Status);
                if (created.Process != null)
                {
                    lines.Add("pid=" + created.Process.Pid.ToString(CultureInfo.InvariantCulture));
                    lines.Add("start=" + Ticks(created.Process.StartTime));
                    int published;
                    DateTimeOffset publishedStart;
                    lines.Add("published=" + (ChildRoot.ReadPublished(workerRoot, Published, out published, out publishedStart) ? published.ToString(CultureInfo.InvariantCulture) + " " + publishedStart.UtcTicks.ToString(CultureInfo.InvariantCulture) : "none"));
                    NativeExitOutcome killed = host.Terminate(created.Process, InterventionKind.Kill, cut, CancellationToken.None);
                    lines.Add("terminate=" + killed.Status);
                    lines.Add("code=" + killed.ExitCode.ToString(CultureInfo.InvariantCulture));
                    host.Release(created.Process);
                    lines.Add("released=" + created.Process.Handle.IsClosed);
                }
            }
            else if (action == "independent")
            {
                var composed = new ComposedOwnedProcesses(new NativeProcessHost(TimeProvider.System), TimeProvider.System, Executable);
                IndependentLaunchResult launched = composed.Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray.Create("worker", workerRoot), cut), CancellationToken.None);
                lines.Add("acquisitions=" + composed.RetireAcquisitions(cut, CancellationToken.None));
                lines.Add("disposition=" + launched.Disposition);
                lines.Add("creation=" + launched.Creation);
                if (launched.Process != null)
                {
                    lines.Add("pid=" + launched.Process.Pid.ToString(CultureInfo.InvariantCulture));
                    lines.Add("start=" + launched.Process.StartTime.UtcTicks.ToString(CultureInfo.InvariantCulture));
                    lines.Add("scope=" + (launched.Process.Scope == null ? "none" : launched.Process.Scope.ScopeId));
                }
                int published;
                DateTimeOffset publishedStart;
                lines.Add("published=" + (ChildRoot.ReadPublished(workerRoot, Published, out published, out publishedStart) ? published.ToString(CultureInfo.InvariantCulture) + " " + publishedStart.UtcTicks.ToString(CultureInfo.InvariantCulture) : "none"));
            }
            else if (action == "lapsed")
            {
                var clock = new UndeliveredTimerClock();
                var host = new NativeProcessHost(clock);
                var lapsed = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                clock.Advance(TimeSpan.FromSeconds(2));
                NativeLaunchOutcome expired = host.Create(WorkerSpec(workerRoot), lapsed, CancellationToken.None);
                lines.Add("lapsed=" + expired.Status + " process=" + (expired.Process == null ? "none" : "present"));
                BoundedOwnedProcesses processes = new ComposedOwnedProcesses(host, clock, Executable).Processes;
                IndependentLaunchResult independent = processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray.Create("worker", workerRoot), lapsed), CancellationToken.None);
                lines.Add("independent=" + independent.Disposition + " " + independent.Creation);
                using (var withdrawal = new CancellationTokenSource())
                {
                    withdrawal.Cancel();
                    var live = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
                    NativeLaunchOutcome withdrawn = host.Create(WorkerSpec(workerRoot), live, withdrawal.Token);
                    lines.Add("withdrawn=" + withdrawn.Status + " process=" + (withdrawn.Process == null ? "none" : "present"));
                    IndependentLaunchResult independentWithdrawn = processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray.Create("worker", workerRoot), live), withdrawal.Token);
                    lines.Add("independentWithdrawn=" + independentWithdrawn.Disposition + " " + independentWithdrawn.Creation);
                }
                var stepping = new SteppingClock();
                var steppingHost = new NativeProcessHost(stepping);
                NativeLaunchSpec overlay = Overlay(ImmutableArray.Create("worker", workerRoot), new EnvironmentEntry("MEGA_B1_ADDED", "added"));
                var beforeRead = new MonotonicCut(stepping.GetTimestamp(), TimeSpan.FromHours(1));
                stepping.LapseAt(stepping.Reads + 2);
                NativeLaunchOutcome readLapsed = steppingHost.Create(overlay, beforeRead, CancellationToken.None);
                lines.Add("readLapsed=" + readLapsed.Status + " process=" + (readLapsed.Process == null ? "none" : "present"));
                using (var readWithdrawal = new CancellationTokenSource())
                {
                    var liveRead = new MonotonicCut(stepping.GetTimestamp(), TimeSpan.FromHours(1));
                    stepping.WithdrawAt(stepping.Reads + 2, readWithdrawal);
                    NativeLaunchOutcome readWithdrawn = steppingHost.Create(overlay, liveRead, readWithdrawal.Token);
                    lines.Add("readWithdrawn=" + readWithdrawn.Status + " process=" + (readWithdrawn.Process == null ? "none" : "present"));
                }
            }
            else if (action == "hidden")
            {
                lines.Add("markerAdded=" + HiddenEnvironment.EnsureMarker());
                lines.Add("parentHidden=" + string.Join(",", HiddenEnvironment.Entries()));
                var host = new NativeProcessHost(TimeProvider.System);
                NativeLaunchOutcome overlaid = host.Create(Overlay(ImmutableArray.Create("hidden-probe", Path.Combine(workerRoot, "overlay.txt")), new EnvironmentEntry("MEGA_B1_ADDED", "added")), cut, CancellationToken.None);
                lines.Add("overlay=" + Ended(host, overlaid, cut));
                NativeLaunchOutcome plain = host.Create(new NativeLaunchSpec(Executable, ImmutableArray.Create("hidden-probe", Path.Combine(workerRoot, "plain.txt")), ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ConsoleAttachment.Ordinary), cut, CancellationToken.None);
                lines.Add("plain=" + Ended(host, plain, cut));
                lines.Add("parentAdded=" + (Environment.GetEnvironmentVariable("MEGA_B1_ADDED") ?? "unset"));
            }
            else if (action == "malformed")
            {
                var host = new NativeProcessHost(TimeProvider.System);
                ImmutableArray<string> arguments = ImmutableArray.Create("worker", workerRoot);
                lines.Add("missingEnvironment=" + Attempt(host, new NativeLaunchSpec(Executable, arguments, default(ImmutableArray<EnvironmentEntry>), StdioInheritance.Disabled, ConsoleAttachment.Ordinary), cut));
                lines.Add("missingArguments=" + Attempt(host, new NativeLaunchSpec(Executable, default(ImmutableArray<string>), ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ConsoleAttachment.Ordinary), cut));
                lines.Add("duplicate=" + Attempt(host, Overlay(arguments, new EnvironmentEntry("MEGA_B1_ENTRY", "1"), new EnvironmentEntry("mega_b1_entry", "2")), cut));
                lines.Add("equalsInName=" + Attempt(host, Overlay(arguments, new EnvironmentEntry("MEGA=B1", "1")), cut));
                lines.Add("emptyName=" + Attempt(host, Overlay(arguments, new EnvironmentEntry("", "1")), cut));
                lines.Add("nullValue=" + Attempt(host, Overlay(arguments, new EnvironmentEntry("MEGA_B1_ENTRY", null)), cut));
                lines.Add("nullEntry=" + Attempt(host, new NativeLaunchSpec(Executable, arguments, ImmutableArray.Create(new EnvironmentEntry[] { null }), StdioInheritance.Disabled, ConsoleAttachment.Ordinary), cut));
                lines.Add("ownedPipes=" + Attempt(host, new NativeLaunchSpec(Executable, arguments, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.OwnedPipes, ConsoleAttachment.Ordinary), cut));
                lines.Add("unknownConsole=" + Attempt(host, new NativeLaunchSpec(Executable, arguments, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, (ConsoleAttachment)7), cut));
            }
            else if (action == "stdio-plain" || action == "stdio-contained" || action == "stdio-independent") StandardHandleCase(action.Substring(6), workerRoot, cut, lines);
            else lines.Add("action=unknown");
            File.WriteAllLines(reportPath, lines);
            return 0;
        }

        //◆ Invariant:    The console probe: cmd.exe, a console image. It writes before-out.txt, echoes mega-stdio-out
        //◆               to its standard output (a refused write's message discarded), writes before-err.txt, then
        //◆               echoes mega-stdio-err to its standard error as its last command, so its observed end follows
        //◆               both attempted writes. The probe root may hold no character cmd would parse as syntax.
        internal static string ConsoleProbe
        {
            get { return Path.Combine(Environment.SystemDirectory, "cmd.exe"); }
        }

        private static ImmutableArray<string> ConsoleProbeArguments(string root)
        {
            if (root.IndexOfAny(new[] { ' ', '"', '&', '^', '(', ')', '%', '!', '<', '>', '|' }) >= 0) throw new InvalidOperationException("the probe root holds a character cmd would parse: " + root);
            string script = "echo ran>" + Path.Combine(root, "before-out.txt") + "& (echo mega-stdio-out)2>nul& echo ran>" + Path.Combine(root, "before-err.txt") + "& echo mega-stdio-err 1>&2";
            return ImmutableArray.Create("/d", "/c", script);
        }

        //◆ Invariant:    The pipes are made this launcher's standard handles only inside this launcher process, which
        //◆               ends with the case; the shared test host's own handles are only its parent's and are never
        //◆               touched. The launcher's write ends are closed (and its previous handles restored) only after
        //◆               the probe ended, so each pipe's drain then reads everything any writer sent and sees whether a
        //◆               writer is still left.
        private static void StandardHandleCase(string course, string probeRoot, MonotonicCut cut, List<string> lines)
        {
            lines.Add("console=" + (AttachConsole(AttachParentProcess) ? "attached" : "none " + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture)));
            ImmutableArray<string> arguments = ConsoleProbeArguments(probeRoot);
            var spec = new NativeLaunchSpec(ConsoleProbe, arguments, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ConsoleAttachment.Ordinary);
            using (var output = new StandardPipe(StandardPipe.Output))
            using (var error = new StandardPipe(StandardPipe.Error))
            {
                var host = new NativeProcessHost(TimeProvider.System);
                if (course == "plain")
                {
                    NativeLaunchOutcome created = host.Create(spec, cut, CancellationToken.None);
                    lines.Add("launch=" + created.Status);
                    if (created.Process != null)
                    {
                        lines.Add("exit=" + host.AwaitExit(created.Process, cut, CancellationToken.None).Status);
                        host.Release(created.Process);
                    }
                }
                else if (course == "contained")
                {
                    NativeContainedLaunch created = host.CreateContained(spec, cut, CancellationToken.None);
                    lines.Add("launch=" + created.Status);
                    if (created.Process != null)
                    {
                        lines.Add("exit=" + host.AwaitExit(created.Process, cut, CancellationToken.None).Status);
                        lines.Add("containment=" + host.TerminateContainment(created.Containment, cut, CancellationToken.None).Status);
                        host.Release(created.Process);
                        host.ReleaseContainment(created.Containment);
                    }
                }
                else
                {
                    var composed = new ComposedOwnedProcesses(host, TimeProvider.System, ConsoleProbe);
                    IndependentLaunchResult launched = composed.Processes.LaunchIndependent(new IndependentLaunchRequest(arguments, cut), CancellationToken.None);
                    lines.Add("acquisitions=" + composed.RetireAcquisitions(cut, CancellationToken.None));
                    lines.Add("launch=" + launched.Disposition);
                    if (launched.Process != null) lines.Add("exit=" + EndOf(launched.Process.Pid, launched.Process.StartTime, Published));
                }
                output.Restore();
                error.Restore();
                string writers;
                lines.Add("out=" + output.Drain(Published, out writers));
                lines.Add("outWriters=" + writers);
                lines.Add("err=" + error.Drain(Published, out writers));
                lines.Add("errWriters=" + writers);
            }
            lines.Add("beforeOut=" + File.Exists(Path.Combine(probeRoot, "before-out.txt")));
            lines.Add("beforeErr=" + File.Exists(Path.Combine(probeRoot, "before-err.txt")));
        }

        //◆ Invariant:    How a process this launcher no longer holds ended: Exited when a handle opened on its pid
        //◆               reads its own start time and is signalled within bound; Gone when no process has that pid any
        //◆               more; otherwise Running, Other (the pid now names another process) or Unestablished.
        private static string EndOf(int pid, DateTimeOffset start, TimeSpan bound)
        {
            using (Microsoft.Win32.SafeHandles.SafeWaitHandle process = OpenProcess(0x00100000 | 0x1000, false, pid))
            {
                if (process.IsInvalid) return Marshal.GetLastWin32Error() == 87 ? "Gone" : "Unestablished";
                long created, exited, kernel, user;
                if (!GetProcessTimes(process, out created, out exited, out kernel, out user)) return "Unestablished";
                if (new DateTimeOffset(DateTime.FromFileTimeUtc(created), TimeSpan.Zero) != start) return "Other";
                return WaitForSingleObject(process, (uint)bound.TotalMilliseconds) == 0 ? "Exited" : "Running";
            }
        }

        //◆ Invariant:    Who holds a pid now, read by this test alone (an open with SYNCHRONIZE and
        //◆               PROCESS_QUERY_LIMITED_INFORMATION, closed at once): "absent" when the open is refused with
        //◆               ERROR_INVALID_PARAMETER, "same" or "other" by the start time read through the opened handle
        //◆               against the given one, "unread <error>" otherwise.
        internal static string PidHolder(int pid, DateTimeOffset start)
        {
            using (Microsoft.Win32.SafeHandles.SafeWaitHandle process = OpenProcess(0x00100000 | 0x1000, false, pid))
            {
                if (process.IsInvalid)
                {
                    int refused = Marshal.GetLastWin32Error();
                    return refused == 87 ? "absent" : "unread " + refused.ToString(CultureInfo.InvariantCulture);
                }
                long created, exited, kernel, user;
                if (!GetProcessTimes(process, out created, out exited, out kernel, out user)) return "unread " + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture);
                return new DateTimeOffset(DateTime.FromFileTimeUtc(created), TimeSpan.Zero) == start ? "same" : "other";
            }
        }

        private const uint AttachParentProcess = 0xFFFFFFFF;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(uint processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(Microsoft.Win32.SafeHandles.SafeWaitHandle process, out long creation, out long exit, out long kernel, out long user);

        internal static NativeLaunchSpec Overlay(ImmutableArray<string> arguments, params EnvironmentEntry[] entries)
        {
            return new NativeLaunchSpec(Executable, arguments, ImmutableArray.Create(entries), StdioInheritance.Disabled, ConsoleAttachment.Ordinary);
        }

        private static string Ended(NativeProcessHost host, NativeLaunchOutcome created, MonotonicCut cut)
        {
            if (created.Process == null) return created.Status + " none " + created.Win32Error.ToString(CultureInfo.InvariantCulture);
            var waited = Stopwatch.StartNew();
            NativeExitOutcome observed = host.ObserveExit(created.Process, cut, CancellationToken.None);
            while (observed.Status == NativeExitStatus.StillRunning && waited.Elapsed < Published)
            {
                Thread.Sleep(20);
                observed = host.ObserveExit(created.Process, cut, CancellationToken.None);
            }
            host.Release(created.Process);
            return created.Status + " " + observed.Status + " " + observed.ExitCode.ToString(CultureInfo.InvariantCulture);
        }

        private static string Attempt(NativeProcessHost host, NativeLaunchSpec spec, MonotonicCut cut)
        {
            NativeLaunchOutcome outcome = host.Create(spec, cut, CancellationToken.None);
            if (outcome.Process != null) host.Terminate(outcome.Process, InterventionKind.Kill, cut, CancellationToken.None);
            return outcome.Status + " " + outcome.Win32Error.ToString(CultureInfo.InvariantCulture) + " " + (outcome.Process == null ? "none" : "present");
        }

        private static string Ticks(DateTimeOffset? time)
        {
            return time.HasValue ? time.Value.UtcTicks.ToString(CultureInfo.InvariantCulture) : "none";
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ResetEvent(IntPtr handle);

        //◇ CiteReliedOnFact:
        //◇   Source:     The Windows Job query used by the arrangement.
        //◇   Fact:       A null Job handle reads the Job the calling process is immediately in.
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool QueryInformationJobObject(IntPtr job, int informationClass, IntPtr information, uint length, IntPtr returned);

        //◆ Invariant:    A handle on a live process a case arranged, with SYNCHRONIZE and
        //◆               PROCESS_QUERY_LIMITED_INFORMATION only: a kill through it is refused for lack of
        //◆               PROCESS_TERMINATE, a real refused kill. Invalid when the open is refused; the case owns and
        //◆               closes it.
        internal static Microsoft.Win32.SafeHandles.SafeWaitHandle OpenWithoutTerminate(int pid)
        {
            return OpenProcess(0x00100000 | 0x1000, false, pid);
        }

        //◆ Invariant:    The exit code read through such a handle once its process was observed exited within bound;
        //◆               null when it was not, or when the wait or the read was refused.
        internal static int? ExitCodeWithin(Microsoft.Win32.SafeHandles.SafeWaitHandle process, TimeSpan bound)
        {
            if (WaitForSingleObject(process, (uint)bound.TotalMilliseconds) != 0) return null;
            uint code;
            return GetExitCodeProcess(process, out code) ? (int)code : (int?)null;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern Microsoft.Win32.SafeHandles.SafeWaitHandle OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(Microsoft.Win32.SafeHandles.SafeWaitHandle handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeProcess(Microsoft.Win32.SafeHandles.SafeWaitHandle process, out uint exitCode);
    }

    //◆ Duty:
    //◆   Actor:      The child arrangement
    //◆   Do:         Reads hidden =X: entries from the raw block, encoding whole NAME=value strings as sorted ordinal
    //◆               Hex values. Only an owned launcher sets =Q:=Q:\mega-b1; the shared host's environment is
    //◆               read-only.
    internal static class HiddenEnvironment
    {
        private const string MarkerName = "=Q:";
        private const string MarkerValue = "Q:\\mega-b1";

        internal static string Marker { get { return LaunchedChild.Hex(MarkerName + "=" + MarkerValue); } }

        internal static string[] Entries()
        {
            IntPtr block = GetEnvironmentStrings();
            if (block == IntPtr.Zero) throw new InvalidOperationException("the environment block could not be read (error " + Marshal.GetLastWin32Error() + ")");
            var entries = new List<string>();
            try
            {
                int offset = 0;
                while (true)
                {
                    string entry = Marshal.PtrToStringUni(block + offset);
                    if (string.IsNullOrEmpty(entry)) break;
                    if (entry[0] == '=') entries.Add(LaunchedChild.Hex(entry));
                    offset += (entry.Length + 1) * 2;
                }
            }
            finally { FreeEnvironmentStrings(block); }
            entries.Sort(StringComparer.Ordinal);
            return entries.ToArray();
        }

        internal static bool EnsureMarker()
        {
            if (Array.IndexOf(Entries(), Marker) >= 0) return false;
            if (!SetEnvironmentVariable(MarkerName, MarkerValue)) throw new InvalidOperationException("the hidden marker could not be set (error " + Marshal.GetLastWin32Error() + ")");
            return true;
        }

        [DllImport("kernel32.dll", EntryPoint = "GetEnvironmentStringsW", SetLastError = true)]
        private static extern IntPtr GetEnvironmentStrings();

        [DllImport("kernel32.dll", EntryPoint = "FreeEnvironmentStringsW")]
        private static extern bool FreeEnvironmentStrings(IntPtr block);

        [DllImport("kernel32.dll", EntryPoint = "SetEnvironmentVariableW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetEnvironmentVariable(string name, string value);
    }

    //◆ Invariant:    The calibrated inheritable-handle witness: an inheritable manual-reset event of this process,
    //◆               armed before a launch. Only a child that inherited this very handle can reset it, so a still-armed
    //◆               event after the child ran shows the handle was not inherited, by identity rather than by handle
    //◆               value.
    internal sealed class InheritanceWitness : IDisposable
    {
        private readonly IntPtr _event = JobLaunch.CreateInheritableEvent();

        internal IntPtr Handle { get { return _event; } }
        internal string Value { get { return _event.ToInt64().ToString(CultureInfo.InvariantCulture); } }

        internal void Arm()
        {
            if (!SetEvent(_event)) throw new InvalidOperationException("the witness event could not be armed (error " + Marshal.GetLastWin32Error() + ")");
        }

        internal bool StillArmed()
        {
            uint state = WaitForSingleObject(_event, 0);
            if (state != 0 && state != 0x102) throw new InvalidOperationException("the witness event could not be read (error " + Marshal.GetLastWin32Error() + ")");
            return state == 0;
        }

        public void Dispose()
        {
            JobLaunch.Close(_event);
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetEvent(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    }

    //◆ Scope:        Owns one inheritable launcher stdout/stderr pipe; Restore reinstates the old handle and closes its
    //◆               writer once. Bounded Drain returns escaped ASCII plus writer status closed/open or unread<error>;
    //◆               it never implies a join.
    internal sealed class StandardPipe : IDisposable
    {
        internal const int Output = -11;
        internal const int Error = -12;
        private const int ErrorBrokenPipe = 109;
        private readonly int _which;
        private readonly IntPtr _previous;
        private IntPtr _read, _write;

        internal StandardPipe(int which)
        {
            _which = which;
            _previous = GetStdHandle(which);
            var security = new SecurityAttributes { Length = Marshal.SizeOf(typeof(SecurityAttributes)), Inherit = true };
            if (!CreatePipe(out _read, out _write, ref security, 65536)) throw new InvalidOperationException("the pipe could not be created (error " + Marshal.GetLastWin32Error() + ")");
            if (!SetStdHandle(which, _write))
            {
                int refused = Marshal.GetLastWin32Error();
                CloseHandle(_write);
                CloseHandle(_read);
                throw new InvalidOperationException("the pipe could not be made a standard handle (error " + refused + ")");
            }
        }

        internal void Restore()
        {
            if (_write == IntPtr.Zero) return;
            SetStdHandle(_which, _previous);
            CloseHandle(_write);
            _write = IntPtr.Zero;
        }

        internal string Drain(TimeSpan bound, out string writers)
        {
            var received = new System.Text.StringBuilder();
            var buffer = new byte[4096];
            var waited = Stopwatch.StartNew();
            while (true)
            {
                int available;
                if (!PeekNamedPipe(_read, IntPtr.Zero, 0, IntPtr.Zero, out available, IntPtr.Zero))
                {
                    int error = Marshal.GetLastWin32Error();
                    writers = error == ErrorBrokenPipe ? "closed" : "unread " + error.ToString(CultureInfo.InvariantCulture);
                    return Escaped(received);
                }
                if (available > 0)
                {
                    int read;
                    if (!ReadFile(_read, buffer, Math.Min(available, buffer.Length), out read, IntPtr.Zero))
                    {
                        writers = "unread " + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture);
                        return Escaped(received);
                    }
                    received.Append(System.Text.Encoding.ASCII.GetString(buffer, 0, read));
                    continue;
                }
                if (waited.Elapsed > bound)
                {
                    writers = "open";
                    return Escaped(received);
                }
                Thread.Sleep(20);
            }
        }

        public void Dispose()
        {
            Restore();
            if (_read == IntPtr.Zero) return;
            CloseHandle(_read);
            _read = IntPtr.Zero;
        }

        private static string Escaped(System.Text.StringBuilder received)
        {
            return received.ToString().Replace("\r", "\\r").Replace("\n", "\\n");
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SecurityAttributes
        {
            public int Length;
            public IntPtr Descriptor;
            public bool Inherit;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CreatePipe(out IntPtr read, out IntPtr write, ref SecurityAttributes security, int size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int which);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetStdHandle(int which, IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool PeekNamedPipe(IntPtr pipe, IntPtr buffer, int size, IntPtr read, out int available, IntPtr left);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(IntPtr file, byte[] buffer, int size, out int read, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
    }

    //◆ Invariant:    One unique directory beneath this test assembly's isolated build output, owned by one case and
    //◆               removed on disposal once the grandchild published under it has ended; a refused removal or an
    //◆               owed child is reported, never ignored, and a later Dispose tries again. Anything left there also
    //◆               fails the acceptance run, which hashes every file under out-x\bin before and after.
    internal sealed class ChildRoot : IDisposable
    {
        private const string PidFile = "pid.txt";
        private const string ReleaseFile = "release";
        private const string HoldFile = "hold";
        private static readonly TimeSpan Unreleased = TimeSpan.FromSeconds(120);
        private static readonly TimeSpan Disposal = TimeSpan.FromSeconds(2);
        private readonly string _output;
        private readonly string _prefix;
        private bool _expectsGrandchild;
        private bool _disposed;

        internal ChildRoot(string prefix)
        {
            _output = IsolatedOutput();
            _prefix = prefix;
            Path = System.IO.Path.Combine(_output, prefix + Guid.NewGuid().ToString("N").Substring(0, 12));
            if (Directory.Exists(Path) || File.Exists(Path)) throw new InvalidOperationException("owned child root already exists: " + Path);
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        internal static string Quote(string path)
        {
            return "\"" + path + "\"";
        }

        internal void Release()
        {
            string release = System.IO.Path.Combine(Path, ReleaseFile);
            if (!File.Exists(release)) File.WriteAllText(release, "release");
        }

        //◆ Duty:
        //◆   Actor:      The creator of a tree whose descendant no Job reclaims
        //◆   Do:         Mark this root before its tree can run, so disposal refuses a grandchild folder whose
        //◆               identity it cannot read instead of removing it. A root that expects nothing keeps the
        //◆               ordinary course, which is why a contained tree killed before publication still cleans.
        internal void ExpectGrandchild()
        {
            _expectsGrandchild = true;
        }

        //◆ Duty:
        //◆   Actor:      A case that must keep a real child alive across an act of its owner
        //◆   Do:         Place the hold before that child's release can exist, and end the hold on every path. The
        //◆               held child is alive by order, not by timing; its own 120 s bound still ends it.
        internal static void Hold(string root)
        {
            string hold = System.IO.Path.Combine(root, HoldFile);
            if (!File.Exists(hold)) File.WriteAllText(hold, "hold");
        }

        internal static bool Held(string root)
        {
            return File.Exists(System.IO.Path.Combine(root, HoldFile));
        }

        internal static void EndHold(string root)
        {
            string hold = System.IO.Path.Combine(root, HoldFile);
            if (File.Exists(hold)) File.Delete(hold);
        }

        internal bool WaitPublished(TimeSpan bound, Func<bool> gaveUp, out int pid)
        {
            DateTimeOffset unused;
            var waited = Stopwatch.StartNew();
            while (waited.Elapsed < bound)
            {
                if (TryReadPublished(Path, out pid, out unused)) return true;
                if (gaveUp()) return TryReadPublished(Path, out pid, out unused);
                Thread.Sleep(20);
            }
            return TryReadPublished(Path, out pid, out unused);
        }

        internal static bool ReadPublished(string root, TimeSpan bound, out int pid, out DateTimeOffset start)
        {
            var waited = Stopwatch.StartNew();
            while (waited.Elapsed < bound)
            {
                if (TryReadPublished(root, out pid, out start)) return true;
                Thread.Sleep(20);
            }
            return TryReadPublished(root, out pid, out start);
        }

        //◆ Duty:
        //◆   Actor:      The child arrangement
        //◆   Do:         Child side. The pid and this process's own start time (System.Diagnostics, UTC ticks) appear
        //◆               at once by rename. The wait for the release file is bounded, so a forgotten child still ends
        //◆               by itself (70). While a hold file lies in this root the child does not act on its release,
        //◆               under that same bound.
        internal static int PublishThenAwaitRelease(string root, int exitCode)
        {
            DateTime started;
            int pid;
            using (Process self = Process.GetCurrentProcess())
            {
                pid = self.Id;
                started = self.StartTime.ToUniversalTime();
            }
            string staged = System.IO.Path.Combine(root, PidFile + ".tmp");
            File.WriteAllText(staged, pid.ToString(CultureInfo.InvariantCulture) + " " + started.Ticks.ToString(CultureInfo.InvariantCulture));
            File.Move(staged, System.IO.Path.Combine(root, PidFile));
            string release = System.IO.Path.Combine(root, ReleaseFile);
            string hold = System.IO.Path.Combine(root, HoldFile);
            var waited = Stopwatch.StartNew();
            while (!File.Exists(release) || File.Exists(hold))
            {
                if (waited.Elapsed > Unreleased) return 70;
                Thread.Sleep(20);
            }
            return exitCode;
        }

        //◆ Precondition: For a root that expects a grandchild, its caller has already joined the creator of that tree.
        //◆   By:         Each caller's own cleanup gate. Only then does an absent grandchild folder mean no grandchild
        //◆               exists, because the tree worker creates that folder after its first managed act; a live
        //◆               creator could otherwise make it, or recreate this root, after the removal.
        //◆ Duty:
        //◆   Actor:      This root, as the only owner that removes it
        //◆   Do:         Join the grandchild this root already published before removing anything, because the removal
        //◆               takes away the release file that descendant waits for. An owed or unestablished child is
        //◆               reported and nothing is removed, so the release and the identity stay and a later Dispose
        //◆               converges. Never terminate, never recreate what was removed.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Spend one two-second allowance on the join and the removal retries together.
        //◇   Because:    Windows finishes deleting a file only when its last handle closes (a scanner can hold one for
        //◇               a moment), which is what the 2 s was for. The join shares that same window, measured once at
        //◇               entry, so accounting for the child cannot silently double the time a disposal may take.
        public void Dispose()
        {
            if (_disposed) return;
            if (!string.Equals(System.IO.Path.GetDirectoryName(Path), _output, StringComparison.OrdinalIgnoreCase) || !System.IO.Path.GetFileName(Path).StartsWith(_prefix, StringComparison.Ordinal)) throw new InvalidOperationException("refusing to remove a directory outside the owned boundary: " + Path);
            var allowance = Stopwatch.StartNew();
            string owed = OwedGrandchild(allowance);
            if (owed != null) throw new InvalidOperationException("cleanup refused: " + owed + "; this root is kept with its release and identity: " + Path);
            Exception refused = null;
            do
            {
                try { Directory.Delete(Path, true); }
                catch (IOException failure) { refused = failure; }
                catch (UnauthorizedAccessException failure) { refused = failure; }
                if (!Directory.Exists(Path)) break;
                Thread.Sleep(50);
            }
            while (allowance.Elapsed < Disposal);
            if (Directory.Exists(Path)) throw new InvalidOperationException("cleanup refused: owned child root was not removed; a handle or process still holds part of it: " + Path, refused);
            _disposed = true;
        }

        //◆ Invariant:    Null only when this root owes nothing: it published no grandchild and expects none, or that
        //◆               exact published identity is established gone or ended. Otherwise the text of what is owed,
        //◆               naming the identity actually available.
        private string OwedGrandchild(Stopwatch allowance)
        {
            string folder = LaunchedChild.GrandchildOf(Path);
            int pid;
            DateTimeOffset born;
            if (!TryReadPublished(folder, out pid, out born))
            {
                if (!_expectsGrandchild || !Directory.Exists(folder)) return null;
                return "the grandchild expected in " + folder + " published no readable identity";
            }
            string identity = "grandchild pid " + pid.ToString(CultureInfo.InvariantCulture) + " born " + born.UtcDateTime.ToString("o", CultureInfo.InvariantCulture) + " in " + folder;
            string unestablished;
            if (Ended(pid, born, allowance, out unestablished)) return null;
            if (unestablished != null) return identity + " could not be established: " + unestablished;
            return identity + " still ran when its root was to be removed";
        }

        //◆ Invariant:    True only on an established end of that exact identity: the pid holds no process, the process
        //◆               it holds was actually read at another birth, or this root observed its exit through a handle
        //◆               it opened. A denied or ambiguous read answers false and names itself in unestablished.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Ask the operating system once more after a refused read.
        //◇   Because:    A child that ends between the lookup and the first handle read can leave that read refused.
        //◇               The second question can still establish absence; it never turns a refusal into success.
        private static bool Ended(int pid, DateTimeOffset born, Stopwatch allowance, out string unestablished)
        {
            unestablished = null;
            try
            {
                using (Process grandchild = Process.GetProcessById(pid))
                {
                    if (grandchild.StartTime.ToUniversalTime() != born.UtcDateTime) return true;
                    return grandchild.WaitForExit(Remaining(allowance));
                }
            }
            catch (ArgumentException) { return true; }
            catch (InvalidOperationException failure) { unestablished = failure.Message; }
            catch (System.ComponentModel.Win32Exception failure) { unestablished = failure.Message; }
            if (!Gone(pid, born)) return false;
            unestablished = null;
            return true;
        }

        //◆ Invariant:    True only on an answer that this exact identity no longer exists: the pid holds no process,
        //◆               or the process it holds was read at another birth. A refused read answers false.
        private static bool Gone(int pid, DateTimeOffset born)
        {
            try
            {
                using (Process now = Process.GetProcessById(pid)) return now.StartTime.ToUniversalTime() != born.UtcDateTime;
            }
            catch (ArgumentException) { return true; }
            catch (InvalidOperationException) { return false; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        private static int Remaining(Stopwatch allowance)
        {
            TimeSpan left = Disposal - allowance.Elapsed;
            return left > TimeSpan.Zero ? (int)left.TotalMilliseconds : 0;
        }

        private static bool TryReadPublished(string root, out int pid, out DateTimeOffset start)
        {
            pid = 0;
            start = default(DateTimeOffset);
            string path = System.IO.Path.Combine(root, PidFile);
            if (!File.Exists(path)) return false;
            string[] parts;
            try { parts = File.ReadAllText(path).Split(' '); }
            catch (IOException) { return false; }
            long ticks;
            if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out pid) || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out ticks)) return false;
            start = new DateTimeOffset(ticks, TimeSpan.Zero);
            return true;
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
