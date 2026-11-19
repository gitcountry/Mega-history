//◆ Scope: Owns real process control, provider and retirement participants and the exact registered driver handle.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     Real SDK, B1 custody and the browser retirement activity; control calls are forwarded unchanged.
    //◆   Excludes:   The shipping fixture, Record authorization and nonempty authored-operation tables.
    internal sealed class NativeProviderRetirement : IOwnedProcessControl, IDisposable
    {
        private readonly OwnedProcessesOffer _owned;
        private readonly string _profiles;
        private Process _driver;
        private bool _suspended;

        internal NativeProviderRetirement()
        {
            _owned = OwnedProcessesBox.Create(new OwnedProcessesOptions(TimeProvider.System, null));
            string id = Guid.NewGuid().ToString("N");
            _profiles = Path.Combine(Path.GetTempPath(), "native-retire-" + id);
            Directory.CreateDirectory(_profiles);
            Binding = new ExecutionBinding(new StorageRoot("native-retirement"), "exec-" + id, "activation-1");
            Scope = new OwnedScope("scope-" + id, OwnedScopeKind.Execution);
            var host = new ScriptedHostObservation(TimeProvider.System);
            Provider = new ChromeProvider(this, host, new RecordingIngress(), TimeProvider.System);
            Cleanup = new BrowserRetirement(this, Provider, new OutstandingOperations(TimeProvider.System),
                new PageTable(), new BoundaryLosses(), host, TimeProvider.System);
            if (!Cleanup.Admit(Binding, Scope)) throw new InvalidOperationException("native retirement was not admitted");
        }

        internal ExecutionBinding Binding { get; }
        internal OwnedScope Scope { get; }
        internal ChromeProvider Provider { get; }
        internal BrowserRetirement Cleanup { get; }
        internal bool DriverExited => _driver != null && _driver.WaitForExit(0);

        internal MonotonicCut Cut(TimeSpan duration)
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), duration);
        }

        internal IProviderPage Open()
        {
            if (PinnedChrome.ActualSha256() != PinnedChrome.Sha256)
                throw new InvalidOperationException("the native retirement's Chrome image is not the pin");
            string image = PinnedChrome.ImageUnder(Environment.GetEnvironmentVariable(PinnedChrome.BrowserRootVariable));
            ProviderStatus opened = Provider.Open(new BrowserLaunchTerms(image, _profiles, 800, 600), Scope,
                new SessionRef(Binding.ExecutionId, "session-1"), Cut(TimeSpan.FromSeconds(60)),
                CancellationToken.None, out IProviderPage page, out _, out string code, out _);
            if (opened != ProviderStatus.Done || page == null || _driver == null)
                throw new InvalidOperationException("native retirement open answered " + opened + ":" + code);
            return page;
        }

        internal void SuspendDriver()
        {
            if (_driver == null || NtSuspendProcess(_driver.Handle) != 0)
                throw new InvalidOperationException("the exact registered driver could not be suspended");
            _suspended = true;
        }

        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            return _owned.Control.Launch(request, cancellation);
        }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            RegisterResult result = _owned.Control.Register(request, cancellation);
            if (result.Status == RegisterStatus.Registered)
            {
                Process held = Process.GetProcessById(result.Process.Pid);
                try
                {
                    if (held.StartTime.ToUniversalTime() != result.Process.StartTime.UtcDateTime)
                        throw new InvalidOperationException("the registered driver's exact identity changed");
                    _ = held.Handle;
                    if (_driver != null) throw new InvalidOperationException("a second driver was registered");
                    _driver = held;
                }
                catch { held.Dispose(); throw; }
            }
            return result;
        }

        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            return _owned.Control.Retire(request, cancellation);
        }

        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            return _owned.Control.ReleaseExited(process, cut, cancellation);
        }

        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            return _owned.Control.ObserveContainedMembers(scope, cut, cancellation);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Rescue a failed oracle with a direct, fresh scope observation and provider retirement.
        //◇   Because:    A red for the activity's ordering must not leave its managed loop or native children alive.
        //◆ Scope:        This rescue is teardown only and cannot satisfy the assertion's earlier retirement oracle.
        public void Dispose()
        {
            var failures = new List<Exception>();
            try
            {
                if (_suspended && _driver != null && !_driver.HasExited && NtResumeProcess(_driver.Handle) != 0)
                    throw new InvalidOperationException("the exact driver could not be resumed for cleanup");
            }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                RetireOwnedResult stopped = _owned.Control.Retire(
                    new RetireOwnedRequest(Scope, Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
                ProviderCloseOutcome provider = Provider.Retire(Scope, stopped, Cut(TimeSpan.FromSeconds(30)), CancellationToken.None);
                if (provider.Status != ProviderStatus.Done)
                    throw new InvalidOperationException("provider rescue remains owed: " + Provider.ReadRetirementDiagnosis());
            }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
                BrowserRetireAnswer answer;
                do
                {
                    answer = Cleanup.Retire(Cut(TimeSpan.FromSeconds(5)), CancellationToken.None);
                    if (answer.Status == BrowserRetireStatus.Retired) break;
                    Thread.Sleep(25);
                } while (DateTime.UtcNow < deadline);
                if (answer.Status != BrowserRetireStatus.Retired)
                    throw new InvalidOperationException("native retirement activity did not join at cleanup");
            }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                if (_owned.Retirement.Retire(Cut(TimeSpan.FromSeconds(30)), CancellationToken.None)
                    != AcquisitionRetirementStatus.Retired)
                    throw new InvalidOperationException("the real process owner did not join");
            }
            catch (Exception failure) { failures.Add(failure); }
            if (_driver != null) _driver.Dispose();
            if (failures.Count == 0 && Directory.GetFileSystemEntries(_profiles).Length == 0)
                Directory.Delete(_profiles);
            if (failures.Count > 0) throw new AggregateException("native retirement cleanup at " + _profiles, failures);
        }

        [DllImport("ntdll.dll")]
        private static extern int NtSuspendProcess(IntPtr process);
        [DllImport("ntdll.dll")]
        private static extern int NtResumeProcess(IntPtr process);
    }
}
