//◆ Runs a bounded child course with exact identity and observed owned-Job cleanup.
//◆ Best-known arts: process containment; explicit resource ownership.
//◇ Minimal sufficiency: One Job contains the child tree without process-name cleanup.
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
    //◆ ExitCode is a known value only when RootExitEstablished (the root ended and its exit code and time
    //◆  were read).
    public int ExitCode;
    public bool RootExitEstablished;
    public bool TimedOut;
    //◆ The launcher's own console as observed just before the launch (not a fact about the child). When
    //◆  attached, CREATE_NO_WINDOW is omitted so a console-subsystem child inherits that console; a GUI child starts
    //◆  unattached either way. When not attached, a console child gets its own windowless console, whose host is an
    //◆  ordinary Job member.
    public bool LauncherConsoleAttached;
    //◆ The root's exact identity (its handle is retained until the deciding observation, so the pid cannot
    //◆  be reused).
    public int ChildPid;
    //◆ Null when the initial creation-time observation was unavailable; never a default timestamp fact.
    public DateTime? ChildCreatedUtc;
    public DateTime ChildExitedUtc;
    //◆ Raw Job accounting at the deciding observation: every process ever associated, and the accounting
    //◆  count that keeps an exited process while any handle references it. Neither is evidence of a live process.
    public int TotalProcesses;
    public int AccountedActive;
    //◆ The deciding observation of the Job's own members and how many were observed still running.
    public JobMember[] Members = new JobMember[0];
    public int LiveMembers;
    //◆ The Job's membership changed while the deciding observation was taken (recorded with the adverse
    //◆  fact it kept).
    public bool MembershipChanged;
    //◆ Why the observation could not establish every member's state (null when it did); such a run fails
    //◆  closed.
    public string Unestablished;
    public bool ForcedCleanup;
    public bool CleanupConfirmed;
    public long ElapsedMs;
    //◆ Generic completion: the root ended within its bound and no member was live or unestablished after
    //◆  it. Descendants that ended are allowed here; a one-child arrangement also requires SingleProcess.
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

//◆ One observed member of the launcher's own Job. Identity is the pid plus the creation time read through
//◆  an opened handle whose Job membership was confirmed; the image name is diagnostic only. State: live, exited, gone
//◆  (no longer exists) or unknown.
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

//◇ Windows PowerShell Add-Type compiles this helper as C# 5.
public static class JobLaunch
{
    public static JobLaunchResult Run(string commandLine, string workingDirectory, string stdoutPath, string stderrPath, int timeoutMs, IntPtr extraInheritable)
    {
        return Launch(commandLine, workingDirectory, stdoutPath, stderrPath, timeoutMs, extraInheritable, IntPtr.Zero, 0);
    }

    //◆ The child receives exactly this complete environment and nothing of the launcher's: a mandatory
    //◆  block, passed as a sorted Unicode block. Every name is nonempty and holds no '=' or NUL, every value is
    //◆  non-null without NUL, and names are distinct ignoring case; otherwise ArgumentException before any Job or child
    //◆  exists. Containment, inheritance and observation are Run's.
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
        //◇ an empty block is still terminated by two NULs; the marshaller appends the final one.
        if (names.Count == 0) block.Append('\0');
        IntPtr native = Marshal.StringToHGlobalUni(block.ToString());
        try
        {
            //◆ CREATE_UNICODE_ENVIRONMENT.
            return Launch(commandLine, workingDirectory, stdoutPath, stderrPath, timeoutMs, IntPtr.Zero, native, 0x400);
        }
        finally { Marshal.FreeHGlobal(native); }
    }

    private static JobLaunchResult Launch(string commandLine, string workingDirectory, string stdoutPath, string stderrPath, int timeoutMs, IntPtr extraInheritable, IntPtr environment, uint environmentFlags)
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
            //◇ JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE retires job members when its handle closes.
            limits.BasicLimitInformation.LimitFlags = 0x2000;
            int size = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            if (!SetInformationJobObject(job, 9, ref limits, (uint)size)) throw new Win32Exception();

            var security = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf(typeof(SECURITY_ATTRIBUTES)), bInheritHandle = true };
            using (SafeFileHandle stdout = CreateFile(stdoutPath, 0x40000000, 1, ref security, 2, 0x80, IntPtr.Zero))
            using (SafeFileHandle stderr = CreateFile(stderrPath, 0x40000000, 1, ref security, 2, 0x80, IntPtr.Zero))
            {
                if (stdout.IsInvalid || stderr.IsInvalid) throw new Win32Exception();
                //◆ Only these handles may be inherited (plus an explicitly named calibration handle, never
                //◆  by default).
                IntPtr[] list = extraInheritable == IntPtr.Zero ? new[] { stdout.DangerousGetHandle(), stderr.DangerousGetHandle() } : new[] { stdout.DangerousGetHandle(), stderr.DangerousGetHandle(), extraInheritable };
                IntPtr listMemory = Marshal.AllocHGlobal(IntPtr.Size * list.Length);
                //◆ the owned Job itself, given at creation so the child is never outside it (no unassigned
                //◆  interval).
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
                    //◆ PROC_THREAD_ATTRIBUTE_JOB_LIST (Windows 10 / Server 2016+): the child is created
                    //◆  already in this kill-on-close Job. Where unsupported this fails here, before any child exists.
                    if (!UpdateProcThreadAttribute(attributes, 0, (IntPtr)0x2000D, jobMemory, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero)) throw new Win32Exception();

                    var info = new STARTUPINFOEX();
                    info.StartupInfo.cb = Marshal.SizeOf(typeof(STARTUPINFOEX));
                    //◇ STARTF_USESTDHANDLES selects only the explicitly supplied standard handles.
                    info.StartupInfo.dwFlags = 0x100;
                    info.StartupInfo.hStdInput = IntPtr.Zero;
                    info.StartupInfo.hStdOutput = stdout.DangerousGetHandle();
                    info.StartupInfo.hStdError = stderr.DangerousGetHandle();
                    info.lpAttributeList = attributes;
                    PROCESS_INFORMATION process;
                    //◆ A console child inherits the launcher's own console when there is one, so no further
                    //◆  console host joins this Job; without one it gets its own windowless console (CREATE_NO_WINDOW),
                    //◆  whose host is an ordinary Job member.
                    result.LauncherConsoleAttached = LauncherConsoleAttached();
                    //◆ CREATE_SUSPENDED | EXTENDED_STARTUPINFO_PRESENT, plus CREATE_NO_WINDOW only without
                    //◆  a console to share
                    if (!CreateProcess(null, commandLine, IntPtr.Zero, IntPtr.Zero, true, 0x4 | 0x80000 | environmentFlags | (result.LauncherConsoleAttached ? 0u : 0x08000000u), environment, workingDirectory, ref info, out process)) throw new Win32Exception();
                    result.ChildPid = process.dwProcessId;
                    rootHandle = process.hProcess;
                    try
                    {
                        //◆ from here the child exists inside the owned Job: a failed read, resume or wait
                        //◆  is recorded in rootFailure and goes through the one containment block below; nothing throws
                        //◆  past an owned child.
                        long started, unusedExit, unusedKernel, unusedUser;
                        if (!GetProcessTimes(process.hProcess, out started, out unusedExit, out unusedKernel, out unusedUser)) rootFailure = "root creation time could not be read (error " + Marshal.GetLastWin32Error() + ")";
                        else result.ChildCreatedUtc = DateTime.FromFileTimeUtc(started);
                        if (rootFailure == null)
                        {
                            if (ResumeThread(process.hThread) == 0xFFFFFFFF) rootFailure = "root could not be resumed (error " + Marshal.GetLastWin32Error() + ")";
                            else rootResumed = true;
                        }
                        uint wait = rootFailure == null ? WaitForSingleObject(process.hProcess, (uint)timeoutMs) : 0xFFFFFFFF;
                        if (wait == 0x102)
                        {
                            result.TimedOut = true;
                            TerminateJobObject(job, 2);
                            WaitForSingleObject(process.hProcess, 10000);
                        }
                        else if (wait != 0 && rootFailure == null) rootFailure = "root wait failed";
                        //◆ The root's exit facts count only after its end is established and both reads
                        //◆  succeed; otherwise the failure is kept (never a default exit code or a zero exit time).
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

            //◆ After the root (still held): one complete observation of the Job's own members decides. A
            //◆  live member or an unestablished observation is contained here and fails the run; exited members are
            //◆  recorded and never closed for anyone else. The bounded loop below only confirms containment after a
            //◆  failure; it never decides a verdict.
            JobObservation verdict = Observe(job, result.ChildPid, result.ChildCreatedUtc);
            result.TotalProcesses = verdict.Total; result.AccountedActive = verdict.Active; result.Members = verdict.Members; result.LiveMembers = verdict.Live; result.MembershipChanged = verdict.Changed;
            result.Unestablished = rootFailure ?? verdict.Unestablished;
            if (verdict.Live > 0 || result.Unestablished != null)
            {
                result.ForcedCleanup = true;
                TerminateJobObject(job, 3);
                JobObservation after = Observe(job, result.ChildPid, result.ChildCreatedUtc);
                //◇ A never-resumed single root cannot create a new application descendant.
                //◆ When this complete stable observation establishes no other member, close its kill-on-close Job
                //◆  before joining its retained exact handle. Other member/unknown courses retain the Job observation
                //◆  handle.
                //◇ Closing it cannot prove their complete join.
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
                    //◆ confirmed only when the retained exact root handle is signalled too, so the root's
                    //◆  end is observed itself.
                    result.CleanupConfirmed = after.Live == 0 && after.Unestablished == null && WaitForSingleObject(rootHandle, 0) == 0;
                }
            }
            else result.CleanupConfirmed = true;
        }
        finally { if (rootHandle != IntPtr.Zero) CloseHandle(rootHandle); if (job != IntPtr.Zero) CloseHandle(job); }
        result.ElapsedMs = watch.ElapsedMilliseconds;
        return result;
    }

    //◆ Whether this launcher process is attached to a console now: a pre-launch observation, not a fact
    //◆  about any child.
    public static bool LauncherConsoleAttached() { return GetConsoleProcessList(new uint[1], 1) > 0; }

    //◆ The standard Windows argument split (CommandLineToArgvW), the way the CLR's own argument split
    //◆  follows; element 0 is the image as written. Null when there is no command line. The one shared home
    //◆  for every owner that selects a member by an exact argument position, never by searching raw text.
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

    //◆ The standard Windows argument quoting that CommandLineToArgvW and the CLR invert exactly.
    //◆ Assertion.Product___GigaWalkingCourse.cs keeps its own copy of this body deliberately:
    //◆  Invoke-JenkinsCampaign.ps1 -Course Giga hashes that file as the Jenkins oracle, so its bytes are
    //◆  evidence identity rather than a duplicate to fold in here.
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

    //◆ One complete observation: accounting, the Job's own pid list, each member's identity and state,
    //◆  accounting again. A round with a live or unknown member decides at once (even if membership also changed): an
    //◆  adverse fact is never retried away. Only a round whose members all ended or are gone repeats when
    //◆  TotalProcesses changed (a member joined meanwhile); bounded, and membership that never settles fails closed.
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
        //◆ SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION: enough to confirm membership, identity and
        //◆  state; nothing that acts.
        IntPtr handle = OpenProcess(0x00100000 | 0x1000, false, pid);
        if (handle == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();
            //◆ ERROR_INVALID_PARAMETER: no process has this identifier now, so the listed member no longer
            //◆  exists.
            if (error == 87) member.State = "gone"; else member.Detail = "pid " + pid + " could not be opened (error " + error + ")";
            return member;
        }
        try
        {
            bool inJob;
            if (!IsProcessInJob(handle, job, out inJob)) { member.Detail = "membership of pid " + pid + " could not be read (error " + Marshal.GetLastWin32Error() + ")"; return member; }
            //◆ The identifier now names a process outside this Job: the listed member ended and its pid was
            //◆  reused.
            if (!inJob) { member.State = "gone"; return member; }
            long created, exited, kernel, user;
            if (!GetProcessTimes(handle, out created, out exited, out kernel, out user)) { member.Detail = "times of pid " + pid + " could not be read (error " + Marshal.GetLastWin32Error() + ")"; return member; }
            member.CreatedUtc = DateTime.FromFileTimeUtc(created);
            //◆ the root's handle is held, so its pid cannot be reused: the pid identifies it, and a known
            //◆  creation time must agree.
            member.IsRoot = pid == rootPid;
            if (member.IsRoot && rootCreated.HasValue && member.CreatedUtc != rootCreated.Value) { member.Detail = "pid " + pid + " matches the retained root but not its creation time"; return member; }
            member.ImageName = ImageNameOf(handle);
            uint state = WaitForSingleObject(handle, 0);
            if (state == 0x102) { member.State = "live"; return member; }
            if (state != 0) { member.Detail = "state of pid " + pid + " could not be read"; return member; }
            //◆ Exit facts are read only now that the wait established the exit; an unreadable code or a
            //◆  zero exit time stays unknown.
            uint code;
            if (!GetExitCodeProcess(handle, out code)) { member.Detail = "exit code of pid " + pid + " could not be read"; return member; }
            if (!GetProcessTimes(handle, out created, out exited, out kernel, out user) || exited == 0) { member.Detail = "exit time of pid " + pid + " could not be established"; return member; }
            member.ExitCode = unchecked((int)code); member.ExitedUtc = DateTime.FromFileTimeUtc(exited); member.State = "exited";
            return member;
        }
        finally { CloseHandle(handle); }
    }

    //◆ Diagnostic only, never a decision input: the member's executable file name (no directory, so no user
    //◆  path).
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

    //◆ JobObjectBasicProcessIdList (two DWORD counts, then ULONG_PTR identifiers); the buffer grows until
    //◆  the list is complete.
    private static int[] ProcessIds(IntPtr job)
    {
        int capacity = 16;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            int size = 8 + IntPtr.Size * capacity;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                //◇ ERROR_MORE_DATA (234) still reports the assigned count.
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

    //◆ Calibration only: an inheritable event the caller may pass (or not) to see what a child can open.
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
