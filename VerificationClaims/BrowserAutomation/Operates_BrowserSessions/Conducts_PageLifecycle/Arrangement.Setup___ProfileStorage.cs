// ◆ Owns real profile-storage roots and junction stimuli; the process neighbour refuses before creating any child.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] Filesystem/native-slot cases only. No Chrome or B1 process-creation proof. Each instance owns a
    //   unique test root; an optional shared profile parent belongs to its supplying arrangement. Subject absence
    //   assertions precede teardown. Cleanup preserves both primary and cleanup failures and refuses a reparse root.
    internal sealed class ProfileStorage : IDisposable
    {
        private readonly List<string> _junctions = new List<string>();
        private readonly string _identity = Guid.NewGuid().ToString("N");
        private readonly OwnedScope _scope;
        internal ProfileStorage(string sharedParent = null, TimeProvider time = null)
        {
            Root = Path.Combine(Path.GetTempPath(), "mega-profile-storage-" + _identity);
            Directory.CreateDirectory(Root);
            Parent = sharedParent ?? Path.Combine(Root, "profiles");
            Clock = time ?? TimeProvider.System;
            Directory.CreateDirectory(Parent);
            Evidence = Path.Combine(Root, "accepted-evidence.txt");
            File.WriteAllText(Evidence, "accepted input sentinel");
            Processes = new ScriptedOwnedProcessControl(Clock);
            Processes.OnLaunch = (request, token) =>
            {
                Launches++;
                return new LaunchResult(LaunchStatus.Refused, null, 0, OwnedRefusal.AcquisitionClosed);
            };
            var observation = new ScriptedHostObservation(Clock);
            Provider = new ChromeProvider(Processes, observation, new RecordingIngress(), Clock);
            var operations = new OutstandingOperations(Clock);
            Cleanup = new BrowserRetirement(Processes, Provider, operations, new PageTable(), new BoundaryLosses(), observation, Clock);
            _scope = new OwnedScope("profile-" + _identity, OwnedScopeKind.Execution);
            if (!Cleanup.Admit(new ExecutionBinding(new StorageRoot(_identity), "exec-1", "activation-1"), _scope))
                throw new InvalidOperationException("fresh profile setup admission was refused");
        }

        internal string Root { get; }
        internal string Parent { get; }
        internal string Evidence { get; }
        internal TimeProvider Clock { get; }
        internal ScriptedOwnedProcessControl Processes { get; }
        internal ChromeProvider Provider { get; }
        internal BrowserRetirement Cleanup { get; }
        internal int Launches { get; private set; }
        internal string Leaf { get { return Path.Combine(Parent, Provider.ReadProfiles()[0].LeafId); } }
        internal ProviderStatus Open(CancellationToken cancellation = default(CancellationToken))
        {
            IProviderPage page;
            ImmutableArray<ProcessRef> members;
            string code;
            ProviderDiagnostics diagnostics;
            return Provider.Open(new BrowserLaunchTerms("refused-before-native-launch", Parent, 800, 600), _scope, new SessionRef("exec-profile", "session-1", 1),
                new Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(30)), cancellation, out page, out members, out code, out diagnostics);
        }
        internal BrowserRetireAnswer Retire()
        {
            return Cleanup.Retire(new Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None);
        }

        internal void Junction(string link, string target)
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /c mklink /J \"" + link + "\" \"" + target + "\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process child = Process.Start(start))
            {
                if (child == null) throw new InvalidOperationException("junction stimulus did not start");
                if (!child.WaitForExit(10000))
                {
                    child.Kill();
                    if (!child.WaitForExit(10000)) throw new InvalidOperationException("junction stimulus cleanup unconfirmed");
                    throw new TimeoutException("junction stimulus timed out");
                }
                if (child.ExitCode != 0) throw new InvalidOperationException("junction stimulus failed");
            }
            _junctions.Add(link);
            if ((File.GetAttributes(link) & FileAttributes.ReparsePoint) == 0) throw new InvalidOperationException("junction stimulus was not established");
        }

        internal static void With(Action<ProfileStorage> body, TimeProvider time = null)
        {
            ProfileStorage storage = null;
            Exception failure = null;
            try { storage = new ProfileStorage(null, time); body(storage); }
            catch (Exception primary) { failure = primary; }
            finally
            {
                if (storage != null)
                {
                    try { storage.Dispose(); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("profile assertion and cleanup failed", failure, cleanup); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        public void Dispose()
        {
            BrowserRetireAnswer retired = Retire();
            if (retired.Status != BrowserRetireStatus.Retired) throw new InvalidOperationException("profile owner remains active");
            foreach (string link in _junctions)
                if (Directory.Exists(link)) Directory.Delete(link, false);
            if ((File.GetAttributes(Root) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("owned test root became redirected");
            Directory.Delete(Root, true);
        }
    }

    // [Constraint] Native case stimulus: the next timestamp after actual parent creation lapses the cut or cancels
    //   the caller. It positively observes that filesystem effect, not an implementation-specific reading count.
    internal sealed class ParentCreationClock : TimeProvider
    {
        private string _parent;
        private bool _expire;
        private CancellationTokenSource _withdrawn;
        private int _armed;
        private int _observed;
        private long _offset;
        internal bool ParentCreated { get { return Volatile.Read(ref _observed) != 0; } }
        internal void Arm(string parent, bool expire, CancellationTokenSource withdrawn)
        { _parent = parent; _expire = expire; _withdrawn = withdrawn; Volatile.Write(ref _armed, 1); }
        public override long TimestampFrequency { get { return TimeProvider.System.TimestampFrequency; } }
        public override long GetTimestamp()
        {
            if (Volatile.Read(ref _armed) != 0)
            {
                bool present = false;
                try { present = (File.GetAttributes(_parent) & FileAttributes.Directory) != 0; }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
                if (present && Interlocked.Exchange(ref _armed, 0) != 0)
                {
                    Volatile.Write(ref _observed, 1);
                    if (_expire) Interlocked.Add(ref _offset, TimestampFrequency * 40);
                    else _withdrawn.Cancel();
                }
            }
            return TimeProvider.System.GetTimestamp() + Interlocked.Read(ref _offset);
        }
        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        { return TimeProvider.System.CreateTimer(callback, state, dueTime, period); }
    }
}
