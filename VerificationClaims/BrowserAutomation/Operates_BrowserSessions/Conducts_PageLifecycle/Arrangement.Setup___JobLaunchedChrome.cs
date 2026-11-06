//◆ Owns a suspended pinned Chrome root in a kill-on-close Job with no inherited handles.
//◆ Best-known arts: OS containment; explicit process ownership.
//◇ Minimal sufficiency: This is Unit cleanup machinery, not B1 or Product proof.
using System;
using System.Collections.Immutable;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ the one pinned local proof image: Chrome for Testing 149.0.7827.55 at this path, verified by
    //◆  its SHA-256 before every use; never a system Chrome substitute or a download.
    internal static class PinnedChrome
    {
        internal const string Image = @"C:\MegaTools\ms-playwright\chromium-1228\chrome-win64\chrome.exe";
        internal const string Sha256 = "b798f9e53a98d29eb7f36f8c409f905d3184780a04d2bcb56989067194784bd1";

        internal static string ActualSha256()
        {
            using (var sha = new SHA256Managed())
            using (FileStream image = File.OpenRead(Image))
            {
                byte[] hash = sha.ComputeHash(image);
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }

        //◆ a fresh directory under this run's own TEMP (the acceptance route sets it per launched
        //◆  process), so profiles never land in a shared or default location.
        internal static string ProfileRoot()
        {
            string root = Path.Combine(Path.GetTempPath(), "mega-chrome-profiles");
            Directory.CreateDirectory(root);
            return root;
        }
    }

    //◆ Launch creates the image suspended with bInheritHandles false, assigns it to this arrangement's
    //◆  kill-on-close Job, then resumes it, so Chrome and every descendant are contained before running; the start
    //◆  time comes from the retained handle. Retire terminates the Job, observes the root's exit through that
    //◆  handle, and returns a still-held driver pin only after observing that handle signal too, so its Retired
    //◆  carries the same meaning the shipping box's does.
    //◆ The provider reaches Launch (its requested containment is kept for the case), ObserveContainedMembers
    //◆  (counted; it answers Observed with the root alone and Partial coverage, ObservedAt not established, since the
    //◆  provider never reads that answer), Retire, and now Register and ReleaseExited for the one SDK driver it
    //◆  authenticates; Intervene still fails the case if called.
    //◆ Register and ReleaseExited are real handle work, not stubs: Register opens the announced identifier
    //◆  and admits it only on an exact creation-time match, and ReleaseExited answers Released only after it
    //◆  observed that handle signal. Neither ever answers success unconditionally, discovers a process, or acts on
    //◆  an identity it does not hold.
    //◆ Proof limit: everything here is this arrangement's own mechanical custody over real handles. A case
    //◆  using it proves the provider's own driver handshake, pin and exit accounting against a real driver; it is
    //◆  never evidence about the shipping Controls_OwnedProcesses implementation or B1 containment, whose public
    //◆  join remains owed to the Pair.
    //◆ Where it is still less strict than that port, named rather than implied: it holds one pin for one
    //◆  scope instead of a registry of claims per scope, it has no acquisition slot so it refuses a concurrent
    //◆  registration busy rather than queueing it, and it observes only its own single launched root and single
    //◆  driver. It is therefore more permissive at Register than production in those respects, and a case passing
    //◆  here does not establish that production admits the same identity.
    internal sealed class JobLaunchedChrome : IOwnedProcessControl, IDisposable
    {
        private readonly object _gate = new object();
        private IntPtr _job;
        private IntPtr _process;
        //◆ the one driver pin this arrangement holds for the provider: an actual process handle to the
        //◆  exact identity the provider authenticated, and the identity it was opened for.
        private IntPtr _driverPin;
        private ProcessRef _driver;
        private ProcessRef _root;
        private int _launches;
        private int _observations;
        private int _registrations;
        private int _registrationAsked;
        private int _releases;
        private ProcessContainment? _containment;

        internal int Launches { get { lock (_gate) return _launches; } }
        internal int Observations { get { lock (_gate) return _observations; } }
        //◆ how many driver identities this arrangement admitted and how many pins it returned after an
        //◆  observed exit; a case reads them to tell an unregistered driver from a registered one left unjoined.
        internal int Registrations { get { lock (_gate) return _registrations; } }
        internal int Releases { get { lock (_gate) return _releases; } }
        internal bool DriverPinHeld { get { lock (_gate) return _driverPin != IntPtr.Zero; } }
        //◆ the exact identity this arrangement adopted, so a case can ask this port about it by reference
        //◆  rather than rebuilding one from a pid.
        internal ProcessRef Driver { get { lock (_gate) return _driver; } }

        //◆ Drops this arrangement's driver pin without terminating that process, and reports under the same
        //◆  lock whether the handle was signalled at the instant it went away. That is exactly what a real scope
        //◆  retirement by the pin's owner leaves behind for a later caller: the entry is gone, so ReleaseExited
        //◆  answers NoPin, and NoPin says nothing at all about whether the process exited.
        //◆ wasSignalled false therefore establishes positively, from this arrangement's own retained
        //◆  handle, that the process was still running at the moment its pin was dropped. It is not counted as a
        //◆  release, because nothing was released after an observed exit.
        //◇ A case needs this premise to exist before it can require a refusal of it; asserting the premise
        //◇  without establishing it would be the same defect as asserting an unestablished caret.
        internal bool DropDriverPinWithoutTerminating(out bool wasSignalled)
        {
            wasSignalled = false;
            lock (_gate)
            {
                if (_driverPin == IntPtr.Zero) return false;
                wasSignalled = Signalled(_driverPin);
                CloseHandle(_driverPin);
                _driverPin = IntPtr.Zero;
                _driver = null;
                return true;
            }
        }
        internal ProcessContainment? Containment { get { lock (_gate) return _containment; } }

        //◆ when set, this arrangement adopts no driver identity and answers the refusal the production port
        //◆  itself gives once its scope has been retired. Nothing else changes: the provider's own handshake still
        //◆  runs and completes, so the case that sets it reaches the real state of an authenticated driver that no
        //◆  owner adopted. It is inert unless a case sets it, and it fabricates no success anywhere.
        internal bool RefusesDriverRegistration { get; set; }
        //◆ the identifier this arrangement was last asked to adopt, whatever it answered, so a case can
        //◆  reach the exact process the provider authenticated instead of searching for one. It is the request's own
        //◆  value and is no evidence at all about that process.
        internal int RegistrationAsked { get { lock (_gate) return _registrationAsked; } }

        //◆ when set, the observation with this ordinal and every later one first waits SlowObservation
        //◆  (real time, outside the gate), so a case can tell whether a provider call waits for its observation.
        internal int SlowFrom { get; set; } = int.MaxValue;
        internal TimeSpan SlowObservation { get; set; }
        internal ProcessRef Root { get { lock (_gate) return _root; } }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _launches++;
                _containment = request.Containment;
                if (_job != IntPtr.Zero) return new LaunchResult(LaunchStatus.Refused, null, 0, OwnedRefusal.AcquisitionBusy);
                _job = CreateJobObject(IntPtr.Zero, null);
                if (_job == IntPtr.Zero) return new LaunchResult(LaunchStatus.Failed, null, Marshal.GetLastWin32Error(), OwnedRefusal.None);
                var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
                limits.BasicLimitInformation.LimitFlags = KillOnJobClose;
                if (!SetInformationJobObject(_job, ExtendedLimitInformation, ref limits, Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION)))) return new LaunchResult(LaunchStatus.Failed, null, Marshal.GetLastWin32Error(), OwnedRefusal.None);
                var startup = new STARTUPINFO();
                startup.cb = Marshal.SizeOf(typeof(STARTUPINFO));
                PROCESS_INFORMATION created;
                var command = new StringBuilder(CommandLine(request.Image, request.Arguments));
                if (!CreateProcess(request.Image, command, IntPtr.Zero, IntPtr.Zero, false, CreateSuspended | CreateNoWindow, IntPtr.Zero, null, ref startup, out created)) return new LaunchResult(LaunchStatus.Failed, null, Marshal.GetLastWin32Error(), OwnedRefusal.None);
                _process = created.hProcess;
                if (!AssignProcessToJobObject(_job, created.hProcess))
                {
                    int error = Marshal.GetLastWin32Error();
                    TerminateProcess(created.hProcess, 1);
                    CloseHandle(created.hThread);
                    return new LaunchResult(LaunchStatus.Failed, null, error, OwnedRefusal.None);
                }
                ResumeThread(created.hThread);
                CloseHandle(created.hThread);
                long creation, exit, kernel, user;
                if (!GetProcessTimes(created.hProcess, out creation, out exit, out kernel, out user)) return new LaunchResult(LaunchStatus.Unknown, null, 0, OwnedRefusal.None);
                _root = new ProcessRef(created.dwProcessId, DateTimeOffset.FromFileTime(creation), request.Scope);
                return new LaunchResult(LaunchStatus.Launched, _root, 0, OwnedRefusal.None);
            }
        }

        //◆ Settles this scope the way the shipping box's own cleanup settles one: the Job is terminated and
        //◆  the root's exit observed through the retained handle, and a driver pin still held is released only after
        //◆  this arrangement observed that exact handle signal. Retired therefore establishes, for every member this
        //◆  arrangement ever admitted, an observed exit followed by a released pin; a member not so observed stays
        //◆  in StillOwned and the answer is Owed. An empty StillOwned with Owed establishes nothing either way.
        //◆ It never terminates the driver: that process is the SDK's to end, and this call only waits out the
        //◆  exit the SDK's own disposal causes. Where the shipping box first requests a kill on every held pin, this
        //◆  is the weaker action with the same answer, named here rather than implied.
        //◇ Until now this ignored the driver pin entirely and answered Retired on the Job root alone. No Unit
        //◇  case could therefore present the provider with a pin that its own scope's retirement had already
        //◇  released after an observed exit, which is the exact shape of the gap the real B1 join found. The 17
        //◇  cases that retire the provider first are unaffected: their driver pin is already returned by then, so
        //◇  there is nothing here to wait for.
        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                bool rootExited = true;
                if (_job != IntPtr.Zero)
                {
                    if (!TerminateJobObject(_job, 1)) throw new Win32Exception(Marshal.GetLastWin32Error());
                    rootExited = WaitForSingleObject(_process, ExitWaitMilliseconds) == 0;
                }
                ProcessRef driverOwed = null;
                if (_driverPin != IntPtr.Zero)
                {
                    if (WaitForSingleObject(_driverPin, DriverExitWaitMilliseconds) == 0)
                    {
                        CloseHandle(_driverPin);
                        _driverPin = IntPtr.Zero;
                        _driver = null;
                        _releases++;
                    }
                    else driverOwed = _driver;
                }
                if (rootExited && driverOwed == null) return new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
                if (rootExited) return new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(driverOwed));
                if (driverOwed == null) return new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(_root));
                return new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(_root, driverOwed));
            }
        }

        //◆ a native loss of the exact root alone (its children are left to end by themselves or by
        //◆  Retire), for the distinct-loss case.
        internal void KillRoot()
        {
            lock (_gate)
            {
                if (_process == IntPtr.Zero) throw new InvalidOperationException("nothing launched");
                if (!TerminateProcess(_process, 9)) throw new Win32Exception(Marshal.GetLastWin32Error());
                WaitForSingleObject(_process, ExitWaitMilliseconds);
            }
        }

        internal bool RootExited
        {
            get { lock (_gate) return _process != IntPtr.Zero && WaitForSingleObject(_process, 0) == 0; }
        }

        //◆ The one stimulus no existing member of this arrangement can stage: the exact registered driver,
        //◆  stopped the way a scope owner stops an adopted member, while this arrangement still holds its pin.
        //◆  The retained pin is opened Synchronize|QueryLimitedInformation and therefore cannot terminate, so
        //◆  this opens its own terminate-capable handle for the RETAINED identity and refuses unless that
        //◆  handle's own creation time equals the registered one to the tick — the same equality Register admits
        //◆  by, so a recycled identifier is never targeted and a pid alone never targets anything.
        //◆ The exit is then observed through the RETAINED pin, which is the handle whose identity this
        //◆  arrangement established, bounded by its own existing driver-exit wait; the answer is that observation
        //◆  and nothing weaker. The pin stays held, so the ordinary Retire still releases it only after its own
        //◆  observed exit, and only the temporary handle is closed here.
        //◆ Proof limit: this is this arrangement's own mechanical stop of one process it holds. It is NOT the
        //◆  shipping Controls_OwnedProcesses cleanup and claims nothing about it: no registry, claim, cleanup
        //◆  budget, Job or scope closure is involved, and no process is discovered.
        internal bool KillDriver()
        {
            int pid;
            DateTimeOffset registered;
            IntPtr pin;
            lock (_gate)
            {
                if (_driverPin == IntPtr.Zero || _driver == null) throw new InvalidOperationException("no driver pin is held");
                pin = _driverPin;
                pid = _driver.Pid;
                registered = _driver.StartTime;
            }
            IntPtr terminable = OpenProcess(ProcessTerminate | Synchronize | QueryLimitedInformation, false, pid);
            if (terminable == IntPtr.Zero) return false;
            try
            {
                long creation, exit, kernel, user;
                if (!GetProcessTimes(terminable, out creation, out exit, out kernel, out user)) return false;
                var observed = new DateTimeOffset(DateTime.FromFileTimeUtc(creation), TimeSpan.Zero);
                if (observed.UtcTicks != registered.UtcTicks) return false;
                if (!TerminateProcess(terminable, 9)) return false;
            }
            finally
            {
                CloseHandle(terminable);
            }
            return WaitForSingleObject(pin, DriverExitWaitMilliseconds) == 0;
        }

        //◆ the Job's own accounting of processes still active (every Chrome descendant included).
        internal int ActiveProcesses()
        {
            lock (_gate)
            {
                if (_job == IntPtr.Zero) return 0;
                JOBOBJECT_BASIC_ACCOUNTING_INFORMATION accounting;
                if (!QueryInformationJobObject(_job, BasicAccountingInformation, out accounting, Marshal.SizeOf(typeof(JOBOBJECT_BASIC_ACCOUNTING_INFORMATION)), IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error());
                return (int)accounting.ActiveProcesses;
            }
        }

        //◆ closing the kill-on-close Job ends anything left; the case still asserts its own cleanup first.
        //◆  A driver pin still held is closed here too, which releases this arrangement's handle without
        //◆  terminating that process: the driver is the SDK's to end, and an unreleased pin at disposal is the
        //◆  case's own failure to have joined it, not something disposal may claim it joined.
        public void Dispose()
        {
            lock (_gate)
            {
                if (_job != IntPtr.Zero) CloseHandle(_job);
                if (_process != IntPtr.Zero) CloseHandle(_process);
                if (_driverPin != IntPtr.Zero) CloseHandle(_driverPin);
                _job = IntPtr.Zero;
                _process = IntPtr.Zero;
                _driverPin = IntPtr.Zero;
                _driver = null;
            }
        }

        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            int ordinal;
            lock (_gate) ordinal = ++_observations;
            if (ordinal >= SlowFrom) Thread.Sleep(SlowObservation);
            lock (_gate)
            {
                if (_job == IntPtr.Zero) return new ContainedMembersResult(ContainedMembersStatus.NoContainment, ImmutableArray<ProcessRef>.Empty, ContainedMembersCoverage.Unknown, 0, OwnedRefusal.None, null);
                return new ContainedMembersResult(ContainedMembersStatus.Observed, ImmutableArray.Create(_root), ContainedMembersCoverage.Partial, 0, OwnedRefusal.None, null);
            }
        }

        //◆ Adopts the one exact process the provider authenticated, by opening a handle to the announced
        //◆  identifier and admitting it only when that handle's own creation time equals the supplied expected start
        //◆  time to the tick. A mismatch is AlreadyExited, because the identifier is then held by another process and
        //◆  is never adopted; an unopenable or unreadable identifier is Unavailable. The handle is retained as this
        //◆  arrangement's one driver pin so its exit can later be observed through it.
        //◆ Nothing here discovers a process: no scan, no image or parent matching, and an identifier alone
        //◆  never admits anything. A second registration while a pin is held is refused busy, because this
        //◆  arrangement holds exactly one driver.
        //◆ Proof limit: this is the arrangement's own mechanical pin over real handles, so a case using it
        //◆  proves the provider's handshake and exit accounting against a real driver. It is never evidence about the
        //◆  shipping Controls_OwnedProcesses implementation, whose own public join stays owed to the Pair.
        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            //◆ the same refusals the production port makes before any native call: a malformed request, and
            //◆  an expected start time before the FILETIME epoch, which no Windows creation time can be, so no
            //◆  identity was ever established.
            if (request == null || request.Scope == null || string.IsNullOrEmpty(request.Scope.ScopeId) || request.Pid <= 0
                || request.ExpectedStartTime.UtcTicks < FileTimeEpochTicks) return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.Invalid);
            lock (_gate) _registrationAsked = request.Pid;
            //◆ the scope-closed refusal, before any native call and before anything is held: no pin, no
            //◆  identity and no accounting of a registration that did not happen.
            if (RefusesDriverRegistration) return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.RetiredScope);
            CutEnd before = request.Cut.End(TimeProvider.System.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (before != CutEnd.None) return new RegisterResult(before == CutEnd.Expired ? RegisterStatus.Expired : RegisterStatus.Cancelled, null, OwnedRefusal.None);
            lock (_gate)
            {
                if (_driverPin != IntPtr.Zero) return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.AcquisitionBusy);
            }
            IntPtr pin = OpenProcess(Synchronize | QueryLimitedInformation, false, request.Pid);
            if (pin == IntPtr.Zero) return new RegisterResult(RegisterStatus.Unavailable, null, OwnedRefusal.None);
            long creation, exit, kernel, user;
            if (!GetProcessTimes(pin, out creation, out exit, out kernel, out user))
            {
                CloseHandle(pin);
                return new RegisterResult(RegisterStatus.Unavailable, null, OwnedRefusal.None);
            }
            var observed = new DateTimeOffset(DateTime.FromFileTimeUtc(creation), TimeSpan.Zero);
            //◆ the production port's own decision order after its pin: a start time other than the expected
            //◆  one is AlreadyExited, this host process's own identity is Invalid, and an identity whose one exit
            //◆  observation already shows it exited is never admitted.
            if (observed.UtcTicks != request.ExpectedStartTime.UtcTicks)
            {
                CloseHandle(pin);
                return new RegisterResult(RegisterStatus.AlreadyExited, null, OwnedRefusal.None);
            }
            if (request.Pid == GetCurrentProcessId())
            {
                CloseHandle(pin);
                return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.Invalid);
            }
            if (Signalled(pin))
            {
                CloseHandle(pin);
                return new RegisterResult(RegisterStatus.AlreadyExited, null, OwnedRefusal.None);
            }
            var adopted = new ProcessRef(request.Pid, observed, request.Scope);
            lock (_gate)
            {
                if (_driverPin != IntPtr.Zero)
                {
                    CloseHandle(pin);
                    return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.AcquisitionBusy);
                }
                _driverPin = pin;
                _driver = adopted;
                _registrations++;
            }
            return new RegisterResult(RegisterStatus.Registered, adopted, OwnedRefusal.None);
        }

        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        {
            throw new NotSupportedException("the provider never intervenes on a process");
        }

        //◆ Returns the driver pin only after this arrangement observed that exact process exit through its
        //◆  own retained handle, by ONE instant poll of the handle's signalled state and never a wait, so a caller
        //◆  gets the same answer shape the production port gives: the cut is read elapsed first, then cancellation;
        //◆  an identity this arrangement does not hold answers NoPin, which says nothing about that process's exit;
        //◆  an unsignalled handle keeps its pin and answers Owed. It never terminates, reopens or adopts anything.
        //◇ The port's own word is "Passively"; the "never a wait" documentation lives at the production
        //◇  Mechanism (NativeProcessHost.cs: "Zero timeout: an instant poll of the process object's signalled
        //◇  state, never a wait"). An adapter that waited would answer Released in the one window production
        //◇  answers Owed, and a green case would then not establish what shipping needs. Convergence across
        //◇  contract-permitted retries is the case's business, not this Mechanism's.
        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = cut.End(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (before != CutEnd.None) return before == CutEnd.Expired ? ExitPinRelease.Expired : ExitPinRelease.Cancelled;
            IntPtr pin;
            lock (_gate)
            {
                if (process == null || _driverPin == IntPtr.Zero || _driver == null
                    || process.Pid != _driver.Pid || process.StartTime.UtcTicks != _driver.StartTime.UtcTicks) return ExitPinRelease.NoPin;
                pin = _driverPin;
            }
            if (!Signalled(pin)) return ExitPinRelease.Owed;
            lock (_gate)
            {
                if (_driverPin == pin)
                {
                    CloseHandle(_driverPin);
                    _driverPin = IntPtr.Zero;
                    _driver = null;
                    _releases++;
                }
            }
            return ExitPinRelease.Released;
        }

        //◆ one instant poll of the handle's signalled state; never a wait.
        private static bool Signalled(IntPtr handle)
        {
            return WaitForSingleObject(handle, 0) == 0;
        }

        private static string CommandLine(string image, ImmutableArray<string> arguments)
        {
            var line = new StringBuilder(Quote(image));
            foreach (string argument in arguments) line.Append(' ').Append(Quote(argument));
            return line.ToString();
        }

        private static string Quote(string argument)
        {
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return argument;
            var quoted = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in argument)
            {
                if (c == '\\')
                {
                    slashes++;
                    continue;
                }
                quoted.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                slashes = 0;
                quoted.Append(c);
            }
            return quoted.Append('\\', slashes * 2).Append('"').ToString();
        }

        //◆ how long the arrangement waits for its root to exit after its own kill.
        //◇ Generous, because under heavy machine load a terminated Chrome root was seen to take more than 20 s.
        internal const uint ExitWaitMilliseconds = 60000;
        //◆ how long a scope retirement here waits out a held driver pin's exit before reporting that driver
        //◆  still owned. It is a wait only inside Retire; ReleaseExited still polls once and never waits.
        internal const uint DriverExitWaitMilliseconds = 30000;
        private const uint CreateSuspended = 0x00000004;
        private const uint CreateNoWindow = 0x08000000;
        private const uint KillOnJobClose = 0x00002000;
        private const int BasicAccountingInformation = 1;
        private const int ExtendedLimitInformation = 9;
        //◆ the least access a driver pin needs: wait on the object for its exit, and read its creation
        //◆  time to confirm the identity. No terminate and no memory or token right is requested.
        private const int Synchronize = 0x00100000;
        private const int QueryLimitedInformation = 0x1000;
        //◆ requested only on the temporary handle KillDriver opens for an already-registered identity; the
        //◆  retained pin's own access is unchanged and still carries no terminate right.
        private const int ProcessTerminate = 0x0001;
        //◆ 1601-01-01T00:00:00Z, the FILETIME epoch, in UtcTicks: the production port's own floor for an
        //◆  expected start time, below which no identity was ever established.
        private const long FileTimeEpochTicks = 504911232000000000;

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION { public long PerProcessUserTimeLimit; public long PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize; public UIntPtr MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass; public uint SchedulingClass; }
        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS { public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount; }
        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION { public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation; public IO_COUNTERS IoInfo; public UIntPtr ProcessMemoryLimit; public UIntPtr JobMemoryLimit; public UIntPtr PeakProcessMemoryUsed; public UIntPtr PeakJobMemoryUsed; }
        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_ACCOUNTING_INFORMATION { public long TotalUserTime, TotalKernelTime, ThisPeriodTotalUserTime, ThisPeriodTotalKernelTime; public uint TotalPageFaultCount, TotalProcesses, ActiveProcesses, TotalTerminatedProcesses; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO { public int cb; public string lpReserved, lpDesktop, lpTitle; public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags; public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError; }
        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION info, int length);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool QueryInformationJobObject(IntPtr job, int infoClass, out JOBOBJECT_BASIC_ACCOUNTING_INFORMATION info, int length, IntPtr returnLength);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateJobObject(IntPtr job, uint exitCode);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool CreateProcess(string application, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, uint flags, IntPtr environment, string directory, ref STARTUPINFO startup, out PROCESS_INFORMATION information);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint ResumeThread(IntPtr thread);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateProcess(IntPtr process, uint exitCode);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(int desiredAccess, bool inheritHandle, int processId);
        [DllImport("kernel32.dll")] private static extern int GetCurrentProcessId();
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);
    }
}
