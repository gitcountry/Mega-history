//◆ Scope: Launches one bounded child in an owned Windows Job, quotes arguments and observes cleanup.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestFacilities.Controls_TestProcesses
{
public sealed class JobLaunchResult
{
    //◆ BoundInference:
    //◆   From:       RootExitEstablished.
    //◆   Warrants:   The exact root exited and its code and exit time are known.
    public int ExitCode;
    public bool RootExitEstablished;
    public bool TimedOut;
    //◆ BoundInference:
    //◆   From:       The pre-launch console observation.
    //◆   Warrants:   Whether the launcher was attached. Ordinary Run uses it to select child creation flags.
    //◆   LeavesOpen: Whether the child acquired the console.
    public bool LauncherConsoleAttached;
    //◆ Invariant:    The retained root handle prevents PID reuse until the deciding observation.
    public int ChildPid;
    //◆ BoundInference:
    //◆   From:       Null initial creation time.
    //◆   Warrants:   No creation-time reading was established.
    public DateTime? ChildCreatedUtc;
    public DateTime ChildExitedUtc;
    //◆ BoundInference:
    //◆   From:       Job accounting counts.
    //◆   Warrants:   AccountedActive can include exited members with retained handles, so a count alone cannot
    //◆               establish liveness.
    public int TotalProcesses;
    public int AccountedActive;
    public JobMember[] Members = new JobMember[0];
    public int LiveMembers;
    //◆ BoundInference:
    //◆   From:       Membership changed during observation.
    //◆   Warrants:   The observed set cannot establish complete retirement.
    public bool MembershipChanged;
    //◆ BoundInference:
    //◆   From:       A membership-observation fault.
    //◆   Warrants:   The result cannot establish each member’s state and cannot pass.
    public string Unestablished;
    public bool ForcedCleanup;
    public bool CleanupConfirmed;
    public long ElapsedMs;
    //◆ Invariant:    Normal completion permits exited descendants. A one-process course also requires SingleProcess.
    public bool NormalCompletion { get { return RootExitEstablished && !TimedOut && !ForcedCleanup && CleanupConfirmed && Unestablished == null && LiveMembers == 0; } }
    public bool SingleProcess { get { return TotalProcesses == 1; } }
    public string Describe()
    {
        var text = new StringBuilder();
        text.Append("exit=").Append(RootExitEstablished ? ExitCode.ToString() : "unknown").Append(" timeout=").Append(TimedOut).Append(" launcherConsole=").Append(LauncherConsoleAttached ? "attached" : "none").Append(" root=").Append(ChildPid).Append(" created=").Append(ChildCreatedUtc.HasValue ? ChildCreatedUtc.Value.ToString("o") : "unknown");
        if (RootExitEstablished) text.Append(" ended=").Append(ChildExitedUtc.ToString("o"));
        text.Append(" total=").Append(TotalProcesses).Append(" accountedActive=").Append(AccountedActive).Append(" live=").Append(LiveMembers).Append(" membershipChanged=").Append(MembershipChanged);
        text.Append(" forced=").Append(ForcedCleanup).Append(" confirmed=").Append(CleanupConfirmed).Append(" unestablished=").Append(Unestablished ?? "none").Append(" members=[");
        for (int i = 0; i < Members.Length; i++) text.Append(i == 0 ? "" : "; ").Append(Members[i].Describe());
        return text.Append("]").ToString();
    }
}

//◆ Invariant:    Member identity uses PID and creation time through an opened handle whose Job membership was
//◆               confirmed.
public sealed class JobMember
{
    public int Pid;
    public DateTime CreatedUtc;
    public bool IsRoot;
    public string State;
    public int ExitCode;
    public DateTime ExitedUtc;
    public string ImageName;
    public string Detail;
    public string Describe()
    {
        var text = new StringBuilder("pid=").Append(Pid);
        if (CreatedUtc != DateTime.MinValue) text.Append(" created=").Append(CreatedUtc.ToString("o"));
        if (IsRoot) text.Append(" root");
        text.Append(" ").Append(State);
        if (State == "exited") text.Append("(").Append(ExitCode).Append(")@").Append(ExitedUtc.ToString("o"));
        if (ImageName != null) text.Append(" image=").Append(ImageName);
        if (Detail != null) text.Append(" detail=").Append(Detail);
        return text.ToString();
    }
}

//◇ JustifyNonobviousChoice:
//◇   Choice:     Use C# 5 syntax.
//◇   Because:    Windows PowerShell compiles this source with Add-Type.
public static class JobLaunch
{
    public static JobLaunchResult Run(string commandLine, string workingDirectory, string stdoutPath, string stderrPath, int timeoutMs, IntPtr extraInheritable)
    {
        return Launch(commandLine, workingDirectory, stdoutPath, stderrPath, timeoutMs, extraInheritable, IntPtr.Zero, 0, false);
    }

    //◆ Scope: Uses the same owned Job and explicit inherited handles on a new hidden console.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Observe the whole Job's natural exit inside the original cut for this mode.
    //◇   Because:    Its requested console can still have a live system-started host when the root exits. This mode
    //◇               accepts any exact member that ends inside that cut. Use ordinary Run when nothing may outlive
    //◇               the root; executable names never authorize this difference.
    public static JobLaunchResult RunOnFreshConsole(string commandLine, string workingDirectory,
        string stdoutPath, string stderrPath, int timeoutMs)
    {
        return Launch(commandLine, workingDirectory, stdoutPath, stderrPath, timeoutMs,
            IntPtr.Zero, IntPtr.Zero, 0, true);
    }

    //◆ Precondition: RunWithEnvironment requires a complete block. Use distinct case-insensitive names without equals
    //◆               or NUL, and non-null values without NUL. Run inherits instead.
    public static JobLaunchResult RunWithEnvironment(string commandLine, string workingDirectory, IDictionary<string, string> environment, string stdoutPath, string stderrPath, int timeoutMs)
    {
        if (environment == null) throw new ArgumentNullException("environment");
        var names = new List<string>(environment.Keys);
        names.Sort(StringComparer.OrdinalIgnoreCase);
        var block = new StringBuilder();
        for (int i = 0; i < names.Count; i++)
        {
            string name = names[i], value = environment[name];
            if (string.IsNullOrEmpty(name) || name.IndexOf('=') >= 0 || name.IndexOf('\0') >= 0) throw new ArgumentException("environment name is empty or holds '=' or NUL", "environment");
            if (value == null || value.IndexOf('\0') >= 0) throw new ArgumentException("environment value of " + name + " is null or holds NUL", "environment");
            if (i > 0 && string.Equals(names[i - 1], name, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("environment names differ only in case: " + name, "environment");
            block.Append(name).Append('=').Append(value).Append('\0');
        }
        //◆ Invariant:    An empty environment still ends in two NULs. The marshaller adds the final one.
        if (names.Count == 0) block.Append('\0');
        IntPtr native = Marshal.StringToHGlobalUni(block.ToString());
        try
        {
            return Launch(commandLine, workingDirectory, stdoutPath, stderrPath, timeoutMs, IntPtr.Zero, native, 0x400, false);
        }
        finally { Marshal.FreeHGlobal(native); }
    }

    private static JobLaunchResult Launch(string commandLine, string workingDirectory, string stdoutPath,
        string stderrPath, int timeoutMs, IntPtr extraInheritable, IntPtr environment, uint environmentFlags,
        bool freshConsole)
    {
        var result = new JobLaunchResult();
        var watch = Stopwatch.StartNew();
        IntPtr job = CreateJobObject(IntPtr.Zero, null);
        if (job == IntPtr.Zero) throw new Win32Exception();
        IntPtr rootHandle = IntPtr.Zero;
        string rootFailure = null;
        bool rootResumed = false;
        try
        {
            var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            limits.BasicLimitInformation.LimitFlags = 0x2000;
            int size = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            if (!SetInformationJobObject(job, 9, ref limits, (uint)size)) throw new Win32Exception();

            var security = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf(typeof(SECURITY_ATTRIBUTES)), bInheritHandle = true };
            using (SafeFileHandle stdout = CreateFile(stdoutPath, 0x40000000, 1, ref security, 2, 0x80, IntPtr.Zero))
            using (SafeFileHandle stderr = CreateFile(stderrPath, 0x40000000, 1, ref security, 2, 0x80, IntPtr.Zero))
            {
                if (stdout.IsInvalid || stderr.IsInvalid) throw new Win32Exception();
                //◆ Invariant:    Only the selected standard handles and an explicitly supplied calibration handle can
                //◆               be inherited.
                IntPtr[] list = extraInheritable == IntPtr.Zero ? new[] { stdout.DangerousGetHandle(), stderr.DangerousGetHandle() } : new[] { stdout.DangerousGetHandle(), stderr.DangerousGetHandle(), extraInheritable };
                IntPtr listMemory = Marshal.AllocHGlobal(IntPtr.Size * list.Length);
                //◆ Invariant:    The child is created in the owned Job, with no unassigned interval.
                IntPtr jobMemory = Marshal.AllocHGlobal(IntPtr.Size);
                IntPtr attributes = IntPtr.Zero;
                try
                {
                    Marshal.Copy(list, 0, listMemory, list.Length);
                    Marshal.WriteIntPtr(jobMemory, job);
                    IntPtr attributeSize = IntPtr.Zero;
                    InitializeProcThreadAttributeList(IntPtr.Zero, 2, 0, ref attributeSize);
                    attributes = Marshal.AllocHGlobal(attributeSize);
                    if (!InitializeProcThreadAttributeList(attributes, 2, 0, ref attributeSize)) throw new Win32Exception();
                    if (!UpdateProcThreadAttribute(attributes, 0, (IntPtr)0x20002, listMemory, (IntPtr)(IntPtr.Size * list.Length), IntPtr.Zero, IntPtr.Zero)) throw new Win32Exception();
                    //◆ Invariant:    At-creation Job assignment through PROC_THREAD_ATTRIBUTE_JOB_LIST requires Windows
                    //◆               10 or Server 2016.
                    if (!UpdateProcThreadAttribute(attributes, 0, (IntPtr)0x2000D, jobMemory, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero)) throw new Win32Exception();

                    var info = new STARTUPINFOEX();
                    info.StartupInfo.cb = Marshal.SizeOf(typeof(STARTUPINFOEX));
                    info.StartupInfo.dwFlags = freshConsole ? 0x101 : 0x100;
                    info.StartupInfo.wShowWindow = 0;
                    info.StartupInfo.hStdInput = IntPtr.Zero;
                    info.StartupInfo.hStdOutput = stdout.DangerousGetHandle();
                    info.StartupInfo.hStdError = stderr.DangerousGetHandle();
                    info.lpAttributeList = attributes;
                    PROCESS_INFORMATION process;
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Keep ordinary Run's console behavior; the named fresh-console entry selects a
                    //◇               new console with STARTF_USESHOWWINDOW/SW_HIDE.
                    //◇   Because:    Console calibration may change only a console it owns. All modes keep the same
                    //◇               explicit handles and at-creation Job custody.
                    result.LauncherConsoleAttached = LauncherConsoleAttached();
                    uint consoleFlags = freshConsole ? 0x10u : (result.LauncherConsoleAttached ? 0u : 0x08000000u);
                    if (!CreateProcess(null, commandLine, IntPtr.Zero, IntPtr.Zero, true,
                        0x4 | 0x80000 | environmentFlags | consoleFlags, environment, workingDirectory,
                        ref info, out process)) throw new Win32Exception();
                    result.ChildPid = process.dwProcessId;
                    rootHandle = process.hProcess;
                    try
                    {
                        //◆ Duty:
                        //◆   When:       After successful creation.
                        //◆   Actor:      The launcher
                        //◆   Do:         Keep the root handle and clean the owned Job on observation, resume or wait
                        //◆               failure.
                        long started, unusedExit, unusedKernel, unusedUser;
                        if (!GetProcessTimes(process.hProcess, out started, out unusedExit, out unusedKernel, out unusedUser)) rootFailure = "root creation time could not be read (error " + Marshal.GetLastWin32Error() + ")";
                        else result.ChildCreatedUtc = DateTime.FromFileTimeUtc(started);
                        if (rootFailure == null)
                        {
                            if (ResumeThread(process.hThread) == 0xFFFFFFFF) rootFailure = "root could not be resumed (error " + Marshal.GetLastWin32Error() + ")";
                            else rootResumed = true;
                        }
                        uint rootWaitMs = freshConsole ? (uint)Math.Max(0L, (long)timeoutMs - watch.ElapsedMilliseconds) : (uint)timeoutMs;
                        uint wait = rootFailure == null ? WaitForSingleObject(process.hProcess, rootWaitMs) : 0xFFFFFFFF;
                        if (wait == 0x102)
                        {
                            result.TimedOut = true;
                            result.ForcedCleanup = true;
                            TerminateJobObject(job, 2);
                            WaitForSingleObject(process.hProcess, 10000);
                        }
                        else if (wait != 0 && rootFailure == null) rootFailure = "root wait failed";
                        //◆ Invariant:    Root exit facts require an established end and both exit readings.
                        uint code; long created, exited, kernel, user;
                        if (rootFailure == null)
                        {
                            if (WaitForSingleObject(process.hProcess, 0) != 0) rootFailure = "root did not end";
                            else if (!GetExitCodeProcess(process.hProcess, out code)) rootFailure = "root exit code could not be read (error " + Marshal.GetLastWin32Error() + ")";
                            else if (!GetProcessTimes(process.hProcess, out created, out exited, out kernel, out user) || exited == 0) rootFailure = "root exit time could not be established";
                            else { result.ExitCode = unchecked((int)code); result.ChildExitedUtc = DateTime.FromFileTimeUtc(exited); result.RootExitEstablished = true; }
                        }
                    }
                    finally { CloseHandle(process.hThread); }
                }
                finally
                {
                    if (attributes != IntPtr.Zero) { DeleteProcThreadAttributeList(attributes); Marshal.FreeHGlobal(attributes); }
                    Marshal.FreeHGlobal(listMemory);
                    Marshal.FreeHGlobal(jobMemory);
                }
            }

            //◆ BoundInference:
            //◆   From:       The deciding Job observation with the exact root held.
            //◆   Warrants:   Live or unestablished members fail the run. Later observations can confirm containment,
            //◆               not change the verdict.
            JobObservation verdict = freshConsole && result.RootExitEstablished && !result.TimedOut && rootFailure == null
                ? AwaitFreshConsoleJob(job, result, watch, timeoutMs)
                : Observe(job, result.ChildPid, result.ChildCreatedUtc);
            result.TotalProcesses = verdict.Total; result.AccountedActive = verdict.Active; result.Members = verdict.Members; result.LiveMembers = verdict.Live; result.MembershipChanged = verdict.Changed;
            result.Unestablished = rootFailure ?? verdict.Unestablished;
            if (verdict.Live > 0 || result.Unestablished != null)
            {
                result.ForcedCleanup = true;
                TerminateJobObject(job, 3);
                JobObservation after = Observe(job, result.ChildPid, result.ChildCreatedUtc);
                //◆ Invariant:    A never-resumed root cannot create an application descendant.
                //◆ Duty:
                //◆   Actor:      The launcher
                //◆   Do:         Close the kill-on-close Job before joining the exact root if the stable observation
                //◆               established only a never-resumed root. Otherwise retain the Job for observation.
                //◆ BoundInference:
                //◆   From:       Closing the last handle to this kill-on-close Job with other members.
                //◆   Warrants:   Termination is requested.
                //◆   LeavesOpen: Whether those members have exited.
                bool onlyUnstartedRoot = !rootResumed && !after.Changed && after.Unestablished == null && after.Total == 1 &&
                    (after.Members.Length == 0 || (after.Members.Length == 1 && after.Members[0].IsRoot));
                if (onlyUnstartedRoot && CloseHandle(job))
                {
                    job = IntPtr.Zero;
                    result.CleanupConfirmed = WaitForSingleObject(rootHandle, 5000) == 0;
                }
                else
                {
                    for (int i = 0; i < 100 && (after.Live > 0 || after.Unestablished != null); i++) { System.Threading.Thread.Sleep(50); after = Observe(job, result.ChildPid, result.ChildCreatedUtc); }
                    //◆ Invariant:    Confirmed cleanup also requires the exact retained root handle to be signalled.
                    result.CleanupConfirmed = after.Live == 0 && after.Unestablished == null && WaitForSingleObject(rootHandle, 0) == 0;
                }
            }
            else result.CleanupConfirmed = true;
        }
        finally { if (rootHandle != IntPtr.Zero) CloseHandle(rootHandle); if (job != IntPtr.Zero) CloseHandle(job); }
        result.ElapsedMs = watch.ElapsedMilliseconds;
        return result;
    }

    //◆ Invariant:    One entry stopwatch bounds the root and every exact member wait. A later clean census cannot
    //◆               turn an expired cut or unknown observation into normal completion.
    private static JobObservation AwaitFreshConsoleJob(IntPtr job, JobLaunchResult result, Stopwatch watch,
        int timeoutMs)
    {
        while (true)
        {
            JobObservation current = Observe(job, result.ChildPid, result.ChildCreatedUtc);
            if (current.Unestablished != null) return current;
            if (result.TimedOut || watch.ElapsedMilliseconds >= timeoutMs)
            {
                result.TimedOut = true;
                return current;
            }
            if (current.Live == 0) return current;
            JobMember live = null;
            foreach (JobMember member in current.Members)
                if (member.State == "live") { live = member; break; }
            if (live == null)
            {
                current.Unestablished = "the Job's live count names no observed live member";
                return current;
            }
            IntPtr handle = OpenProcess(0x00100000 | 0x1000, false, live.Pid);
            if (handle == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                if (error == 87) continue;
                current.Unestablished = "pid " + live.Pid + " could not be opened for its wait (error " + error + ")";
                return current;
            }
            try
            {
                bool inJob;
                if (!IsProcessInJob(handle, job, out inJob))
                {
                    current.Unestablished = "membership of pid " + live.Pid + " could not be revalidated (error " + Marshal.GetLastWin32Error() + ")";
                    return current;
                }
                if (inJob)
                {
                    long created, exited, kernel, user;
                    if (!GetProcessTimes(handle, out created, out exited, out kernel, out user))
                    {
                        current.Unestablished = "times of pid " + live.Pid + " could not be revalidated (error " + Marshal.GetLastWin32Error() + ")";
                        return current;
                    }
                    if (DateTime.FromFileTimeUtc(created) == live.CreatedUtc)
                    {
                        long left = (long)timeoutMs - watch.ElapsedMilliseconds;
                        if (left <= 0) result.TimedOut = true;
                        else
                        {
                            uint waited = WaitForSingleObject(handle, (uint)left);
                            if (waited != 0 && waited != 0x102)
                                current.Unestablished = "wait for pid " + live.Pid + " returned " + waited;
                            else if (waited == 0x102 || watch.ElapsedMilliseconds >= timeoutMs)
                                result.TimedOut = true;
                        }
                    }
                    //◆ Invariant: A changed creation time establishes reuse, not permission to wait on that process.
                }
                //◆ Invariant: An opened PID outside this Job establishes that its old member is gone. Only a fresh
                //◆            census may supply another identity to wait on.
            }
            finally
            {
                if (!CloseHandle(handle))
                {
                    string failure = "wait handle of pid " + live.Pid + " did not close";
                    current.Unestablished = current.Unestablished == null ? failure : current.Unestablished + "; " + failure;
                }
            }
            if (current.Unestablished != null) return current;
        }
    }

    public static bool LauncherConsoleAttached() { return GetConsoleProcessList(new uint[1], 1) > 0; }

    public static string[] Arguments(string commandLine)
    {
        if (commandLine == null) return null;
        int count;
        IntPtr list = CommandLineToArgvW(commandLine, out count);
        if (list == IntPtr.Zero) throw new Win32Exception();
        try
        {
            var arguments = new string[count];
            for (int i = 0; i < count; i++) arguments[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(list, i * IntPtr.Size));
            return arguments;
        }
        finally { LocalFree(list); }
    }

    public static string Quote(string argument)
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

    private sealed class JobObservation { public int Total; public int Active; public JobMember[] Members; public int Live; public string Unestablished; public bool Changed; }

    //◆ Invariant:    A deciding membership observation compares Job accounting with the PID list and exact state of
    //◆               each member.
    private static JobObservation Observe(IntPtr job, int rootPid, DateTime? rootCreated)
    {
        for (int round = 0; round < 8; round++)
        {
            JOBOBJECT_BASIC_ACCOUNTING_INFORMATION before = Accounting(job);
            int[] ids = ProcessIds(job);
            var members = new List<JobMember>();
            int live = 0; string unknown = null;
            foreach (int id in ids)
            {
                JobMember member = Member(job, id, rootPid, rootCreated);
                if (member.State == "live") live++;
                if (member.State == "unknown" && unknown == null) unknown = member.Detail;
                members.Add(member);
            }
            JOBOBJECT_BASIC_ACCOUNTING_INFORMATION after = Accounting(job);
            bool changed = after.TotalProcesses != before.TotalProcesses;
            if (live > 0 || unknown != null || !changed)
                return new JobObservation { Total = (int)after.TotalProcesses, Active = (int)after.ActiveProcesses, Members = members.ToArray(), Live = live, Unestablished = unknown, Changed = changed };
        }
        JOBOBJECT_BASIC_ACCOUNTING_INFORMATION last = Accounting(job);
        return new JobObservation { Total = (int)last.TotalProcesses, Active = (int)last.ActiveProcesses, Members = new JobMember[0], Live = 0, Unestablished = "Job membership kept changing across 8 observation rounds", Changed = true };
    }

    private static JobMember Member(IntPtr job, int pid, int rootPid, DateTime? rootCreated)
    {
        var member = new JobMember { Pid = pid, State = "unknown" };
        IntPtr handle = OpenProcess(0x00100000 | 0x1000, false, pid);
        if (handle == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();
            //◆ BoundInference:
            //◆   From:       ERROR_INVALID_PARAMETER from the member open.
            //◆   Warrants:   No process currently owns that PID.
            if (error == 87) member.State = "gone"; else member.Detail = "pid " + pid + " could not be opened (error " + error + ")";
            return member;
        }
        try
        {
            bool inJob;
            if (!IsProcessInJob(handle, job, out inJob)) { member.Detail = "membership of pid " + pid + " could not be read (error " + Marshal.GetLastWin32Error() + ")"; return member; }
            //◆ BoundInference:
            //◆   From:       An opened PID outside this Job.
            //◆   Warrants:   The old member is gone. The PID now identifies a different process.
            if (!inJob) { member.State = "gone"; return member; }
            long created, exited, kernel, user;
            if (!GetProcessTimes(handle, out created, out exited, out kernel, out user)) { member.Detail = "times of pid " + pid + " could not be read (error " + Marshal.GetLastWin32Error() + ")"; return member; }
            member.CreatedUtc = DateTime.FromFileTimeUtc(created);
            member.IsRoot = pid == rootPid;
            if (member.IsRoot && rootCreated.HasValue && member.CreatedUtc != rootCreated.Value) { member.Detail = "pid " + pid + " matches the retained root but not its creation time"; return member; }
            member.ImageName = ImageNameOf(handle);
            uint state = WaitForSingleObject(handle, 0);
            if (state == 0x102) { member.State = "live"; return member; }
            if (state != 0) { member.Detail = "state of pid " + pid + " could not be read"; return member; }
            uint code;
            if (!GetExitCodeProcess(handle, out code)) { member.Detail = "exit code of pid " + pid + " could not be read"; return member; }
            if (!GetProcessTimes(handle, out created, out exited, out kernel, out user) || exited == 0) { member.Detail = "exit time of pid " + pid + " could not be established"; return member; }
            member.ExitCode = unchecked((int)code); member.ExitedUtc = DateTime.FromFileTimeUtc(exited); member.State = "exited";
            return member;
        }
        finally { CloseHandle(handle); }
    }

    //◆ Scope:        Reports a member executable leaf only for diagnostics, without paths or decision authority.
    private static string ImageNameOf(IntPtr process)
    {
        var name = new StringBuilder(1024);
        int size = name.Capacity;
        return QueryFullProcessImageName(process, 0, name, ref size) ? Path.GetFileName(name.ToString()) : null;
    }

    private static JOBOBJECT_BASIC_ACCOUNTING_INFORMATION Accounting(IntPtr job)
    {
        var accounting = new JOBOBJECT_BASIC_ACCOUNTING_INFORMATION();
        if (!QueryInformationJobObject(job, 1, ref accounting, (uint)Marshal.SizeOf(typeof(JOBOBJECT_BASIC_ACCOUNTING_INFORMATION)), IntPtr.Zero)) throw new Win32Exception();
        return accounting;
    }

    private static int[] ProcessIds(IntPtr job)
    {
        int capacity = 16;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            int size = 8 + IntPtr.Size * capacity;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                //◆ Invariant:    ERROR_MORE_DATA still supplies the assigned process count.
                if (!QueryInformationJobObject(job, 3, buffer, (uint)size, IntPtr.Zero) && Marshal.GetLastWin32Error() != 234) throw new Win32Exception();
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

    //◆ Scope:        Offers a caller-selected inheritable event only for calibration.
    public static IntPtr CreateInheritableEvent()
    {
        var security = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf(typeof(SECURITY_ATTRIBUTES)), bInheritHandle = true };
        IntPtr handle = CreateEvent(ref security, true, false, null);
        if (handle == IntPtr.Zero) throw new Win32Exception();
        return handle;
    }
    public static void Close(IntPtr handle) { CloseHandle(handle); }

    [StructLayout(LayoutKind.Sequential)] struct SECURITY_ATTRIBUTES { public int nLength; public IntPtr lpSecurityDescriptor; public bool bInheritHandle; }
    [StructLayout(LayoutKind.Sequential)] struct JOBOBJECT_BASIC_LIMIT_INFORMATION { public long PerProcessUserTimeLimit; public long PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize; public UIntPtr MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass; public uint SchedulingClass; }
    [StructLayout(LayoutKind.Sequential)] struct IO_COUNTERS { public ulong a, b, c, d, e, f; }
    [StructLayout(LayoutKind.Sequential)] struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION { public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation; public IO_COUNTERS IoInfo; public UIntPtr ProcessMemoryLimit; public UIntPtr JobMemoryLimit; public UIntPtr PeakProcessMemoryUsed; public UIntPtr PeakJobMemoryUsed; }
    [StructLayout(LayoutKind.Sequential)] struct JOBOBJECT_BASIC_ACCOUNTING_INFORMATION { public long TotalUserTime; public long TotalKernelTime; public long ThisPeriodTotalUserTime; public long ThisPeriodTotalKernelTime; public uint TotalPageFaultCount; public uint TotalProcesses; public uint ActiveProcesses; public uint TotalTerminatedProcesses; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STARTUPINFO { public int cb; public string lpReserved; public string lpDesktop; public string lpTitle; public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags; public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError; }
    [StructLayout(LayoutKind.Sequential)] struct STARTUPINFOEX { public STARTUPINFO StartupInfo; public IntPtr lpAttributeList; }
    [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string name);
    [DllImport("kernel32", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int cls, ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION info, uint size);
    [DllImport("kernel32", SetLastError = true)] static extern bool QueryInformationJobObject(IntPtr job, int cls, ref JOBOBJECT_BASIC_ACCOUNTING_INFORMATION info, uint size, IntPtr ret);
    [DllImport("kernel32", SetLastError = true)] static extern bool QueryInformationJobObject(IntPtr job, int cls, IntPtr info, uint size, IntPtr ret);
    [DllImport("kernel32", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32", SetLastError = true)] static extern uint GetConsoleProcessList(uint[] list, uint count);
    [DllImport("kernel32", SetLastError = true)] static extern bool IsProcessInJob(IntPtr process, IntPtr job, out bool result);
    [DllImport("kernel32", SetLastError = true)] static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);
    [DllImport("kernel32", SetLastError = true)] static extern bool TerminateJobObject(IntPtr job, uint code);
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, ref SECURITY_ATTRIBUTES security, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32", SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
    [DllImport("kernel32", SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returnSize);
    [DllImport("kernel32")] static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CreateProcess(string app, string commandLine, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string cwd, ref STARTUPINFOEX info, out PROCESS_INFORMATION process);
    [DllImport("kernel32", SetLastError = true)] static extern uint ResumeThread(IntPtr thread);
    [DllImport("kernel32")] static extern uint WaitForSingleObject(IntPtr handle, uint ms);
    [DllImport("kernel32", SetLastError = true)] static extern bool GetExitCodeProcess(IntPtr process, out uint code);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CreateEvent(ref SECURITY_ATTRIBUTES security, bool manual, bool initial, string name);
    [DllImport("shell32", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string commandLine, out int count);
    [DllImport("kernel32")] static extern IntPtr LocalFree(IntPtr memory);
}

}
