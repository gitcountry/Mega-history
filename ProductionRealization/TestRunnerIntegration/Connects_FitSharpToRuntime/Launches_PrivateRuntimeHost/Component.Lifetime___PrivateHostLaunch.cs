//◆ Owns fixture host launch and exact-pin cleanup without supervising host work.
//◆ Best-known arts: exact resource ownership; separation of responsibilities.
//◇ Minimal sufficiency: launch and release only; no private-host supervisor.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    //◆ Lifetime: reserve pending Start and an autonomous cleanup continuation before launching. Setup that
    //◆  loses to Retire never publishes late; if cleanup cannot be established, launch nothing. Before Started
    //◆  publication, failed setup cleans only its own exact child and joins the existing late-acquisition cleanup,
    //◆  never a shared scope kill. Every non-Launched result of a launch call that may have reached creation keeps that
    //◆  own-scope cleanup duty, even with a null Process (a created process whose identity could not be read); a scope
    //◆  with no resource retires on its first attempt. After Started publication retain the actual ProcessRef and
    //◆  passively drive ReleaseExited until Released/NoPin, even for the last/abandoned fixture. NoPin closes only this
    //◆  pin duty, never asserts the host exited. Caller withdrawal, channel closure, activation failure and Retire
    //◆  never turn a published healthy host into a kill target. Each paced cleanup attempt gets its own bounded cut
    //◆  from the supplied TimeProvider; never reuse the spent Start cut, busy-spin or extend a caller's bound. Keep one
    //◆  owned continuation per launch, no shared watcher registry. Actual completion disposes its wake resources
    //◆  without requiring a future call. Retire observes this real join and closes admission but does not destroy the
    //◆  only continuation while the pin remains owed. No gate spans native/control or callback/disposal calls. No
    //◆  finalizer, assumed Dispose hook or next-fixture opportunism owns the last cleanup. A live/unknown host retains
    //◆  its pin; this never gates durable release or the next test. The host's own lifecycle decides its exit.
    //◆  Runner-process exit ends these local resources without asserting the host's outcome.
    //◆ Protocol: Self comes from read.ReadMembers(this launch scope).Self; while the caller remains
    //◆  eligible, unavailable => Failed, no child launched. Elapsed/withdrawn precedes that no-child answer.
    //◆  Bootstrap is the Entry's immutable input, not platform randomness drawn here. Launch arguments are
    //◆  exactly LaunchBootstrap's argument vector (its ArgumentCount positions: endpoint, invariant runner PID/start
    //◆  ticks and Bootstrap.AuthenticationDigest computed by its Entry), filled by those named positions. The unique
    //◆  per-launch endpoint supplies the launch scope key, never a reused external script label. Started returns
    //◆  ChannelBinding of that same Bootstrap and the actual launched Host. This is input/dataflow design, not a claim
    //◆  of executed transport/security proof.
    internal sealed class PrivateHostLaunch : IRuntimeLaunch
    {
        //◆ private cleanup pace and per-attempt bound, not product/VM admission settings. One wake and one
        //◆  attempt at a time; a later attempt gets a fresh cut, never a busy spin or an extension of the caller's
        //◆  original bound.
        private static readonly TimeSpan ExitReleasePace = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan ExitReleaseAttemptBound = TimeSpan.FromSeconds(2);
        private readonly IOwnedProcessControl _processes;
        private readonly IOwnedProcessRead _read;
        private readonly string _hostImage;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly object _backoffGate = new object();
        private Thread _cleanup;
        private bool _admitted;
        private bool _closed;
        private bool _pending;
        private bool _ready;
        private bool _ended;
        private bool _scopeOwed;
        private OwnedScope _scope;
        private ProcessRef _published;
        //◆ Original wake-completion failure retains unjoined standing, never a successful join.
        //◆  Arbitrary-provider resource settlement after that fault cannot be established by these inputs.
        //◇ Retire must be able to observe a failed timer bind using only a framework interface.
        private IDisposable _unjoinedWake;
        private long _wakes;

        internal PrivateHostLaunch(IOwnedProcessControl processes, IOwnedProcessRead read, string hostImage, TimeProvider time)
        {
            _processes = processes;
            _read = read;
            _hostImage = hostImage;
            _time = time;
        }

        public RuntimeLaunchAnswer Start(string scriptIdentity, LaunchBootstrap bootstrap, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                if (_closed || _admitted) return Answer(RuntimeLaunchStatus.Failed);
                _admitted = true;
                _pending = true;
            }
            try
            {
                var cleanup = new Thread(CleanupEntry) { IsBackground = true, Name = "Mega private-host pin cleanup" };
                cleanup.Start();
                lock (_gate) _cleanup = cleanup;
                while (true)
                {
                    TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
                    CutEnd end = cut.End(elapsed, cancellation.IsCancellationRequested);
                    lock (_gate)
                    {
                        if (end != CutEnd.None) return EndAnswer(end);
                        if (_closed || _ended) return Answer(RuntimeLaunchStatus.Failed);
                        if (_ready) break;
                        Monitor.Wait(_gate, PollWithin(cut.Remaining(elapsed)));
                    }
                }
                if (bootstrap == null || string.IsNullOrEmpty(bootstrap.Endpoint)) return Answer(RuntimeLaunchStatus.Failed);
                var scope = new OwnedScope(bootstrap.Endpoint, OwnedScopeKind.Execution);
                OwnedMembers members = _read.ReadMembers(scope);
                CutEnd observed = Ended(cut, cancellation);
                if (observed != CutEnd.None) return EndAnswer(observed);
                if (members == null || members.Self == null) return Answer(RuntimeLaunchStatus.Failed);
                var arguments = new string[LaunchBootstrap.ArgumentCount];
                arguments[LaunchBootstrap.ArgumentEndpoint] = bootstrap.Endpoint;
                arguments[LaunchBootstrap.ArgumentRunnerPid] = members.Self.Pid.ToString(CultureInfo.InvariantCulture);
                arguments[LaunchBootstrap.ArgumentRunnerStartUtcTicks] = members.Self.StartTime.UtcTicks.ToString(CultureInfo.InvariantCulture);
                arguments[LaunchBootstrap.ArgumentAuthenticationDigest] = bootstrap.AuthenticationDigest;
                var request = new LaunchRequest(scope, _hostImage, ImmutableArray.Create(arguments),
                    ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ProcessContainment.None, cut);
                CutEnd before = Ended(cut, cancellation);
                lock (_gate)
                {
                    if (before != CutEnd.None) return EndAnswer(before);
                    if (_closed) return Answer(RuntimeLaunchStatus.Failed);
                    _scope = scope;
                    _scopeOwed = true;
                }
                LaunchResult launched = _processes.Launch(request, cancellation);
                var binding = launched != null && launched.Status == LaunchStatus.Launched && launched.Process != null
                    ? new ChannelBinding(bootstrap, launched.Process) : null;
                CutEnd last = Ended(cut, cancellation);
                lock (_gate)
                {
                    if (last != CutEnd.None) return EndAnswer(last);
                    if (_closed) return Answer(RuntimeLaunchStatus.Failed);
                    if (binding != null)
                    {
                        var answer = new RuntimeLaunchAnswer(RuntimeLaunchStatus.Started, launched.Process, members.Self, binding);
                        _published = launched.Process;
                        _scopeOwed = false;
                        return answer;
                    }
                    if (launched != null && launched.Status == LaunchStatus.Expired) return Answer(RuntimeLaunchStatus.Expired);
                    if (launched != null && launched.Status == LaunchStatus.Cancelled) return Answer(RuntimeLaunchStatus.Cancelled);
                    return Answer(RuntimeLaunchStatus.Failed);
                }
            }
            finally
            {
                lock (_gate)
                {
                    _pending = false;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        public RuntimeLaunchRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _closed = true;
                Monitor.PulseAll(_gate);
            }
            while (true)
            {
                TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
                CutEnd end = cut.End(elapsed, cancellation.IsCancellationRequested);
                Thread cleanup;
                lock (_gate)
                {
                    cleanup = _cleanup;
                    if (end != CutEnd.None) return RuntimeLaunchRetireAnswer.Owed;
                    if (!_pending && (cleanup == null || _ended)) break;
                    Monitor.Wait(_gate, PollWithin(cut.Remaining(elapsed)));
                }
            }
            Thread activity;
            lock (_gate) activity = _cleanup;
            while (activity != null && !activity.Join(TimeSpan.Zero))
            {
                TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
                if (cut.End(elapsed, cancellation.IsCancellationRequested) != CutEnd.None) return RuntimeLaunchRetireAnswer.Owed;
                activity.Join(PollWithin(cut.Remaining(elapsed)));
            }
            CutEnd final = Ended(cut, cancellation);
            lock (_gate) return final == CutEnd.None && _unjoinedWake == null && !_scopeOwed && _published == null
                ? RuntimeLaunchRetireAnswer.Retired : RuntimeLaunchRetireAnswer.Owed;
        }

        //◆ Keep the thread entry free of timer types so a bind failure during JIT reaches this boundary.
        private void CleanupEntry()
        {
            try { Cleanup(); }
            catch (Exception error) when (error is FileNotFoundException || error is FileLoadException
                || error is TypeLoadException || error is BadImageFormatException)
            {
                lock (_gate)
                {
                    _ended = true;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void Cleanup()
        {
            ITimer wake = null;
            try
            {
                try
                {
                    wake = _time.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                    lock (_gate)
                    {
                        _ready = true;
                        Monitor.PulseAll(_gate);
                    }
                }
                catch (Exception)
                {
                    return;
                }
                lock (_gate)
                {
                    while (_pending) Monitor.Wait(_gate);
                }
                bool owed;
                lock (_gate) owed = _scopeOwed || _published != null;
                while (owed)
                {
                    try
                    {
                        var attempt = new MonotonicCut(_time.GetTimestamp(), ExitReleaseAttemptBound);
                        ProcessRef published;
                        OwnedScope scope;
                        lock (_gate) { published = _published; scope = _scope; }
                        if (published != null)
                        {
                            ExitPinRelease release = _processes.ReleaseExited(published, attempt, CancellationToken.None);
                            owed = release != ExitPinRelease.Released && release != ExitPinRelease.NoPin;
                        }
                        else
                        {
                            RetireOwnedResult retired = _processes.Retire(new RetireOwnedRequest(scope, attempt), CancellationToken.None);
                            owed = retired == null || retired.Status != RetireOwnedStatus.Retired;
                        }
                    }
                    catch (Exception)
                    {
                        owed = true;
                    }
                    if (owed) Pace(wake);
                }
                lock (_gate)
                {
                    _scope = null;
                    _published = null;
                    _scopeOwed = false;
                }
            }
            finally
            {
                if (wake != null)
                {
                    try { JoinWake(wake).Wait(); }
                    catch (Exception)
                    {
                        lock (_gate) _unjoinedWake = wake;
                    }
                }
                lock (_gate)
                {
                    _ended = true;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        private void Pace(ITimer wake)
        {
            try
            {
                var pace = new MonotonicCut(_time.GetTimestamp(), ExitReleasePace);
                while (true)
                {
                    long seen;
                    lock (_gate) seen = _wakes;
                    TimeSpan elapsed = _time.GetElapsedTime(pace.EntryTimestamp);
                    if (pace.Lapsed(elapsed)) return;
                    if (!wake.Change(MonotonicCut.ArmInterval(pace.Remaining(elapsed)), Timeout.InfiniteTimeSpan))
                    {
                        PauseAfterWakeFailure();
                        return;
                    }
                    lock (_gate)
                    {
                        if (_wakes == seen) Monitor.Wait(_gate);
                    }
                }
            }
            catch (Exception) { PauseAfterWakeFailure(); }
        }

        //◆ An unarmed or throwing wake must not discard ownership or turn repeated failures into a spin.
        //◆  This real-time backoff neither restamps a caller's cut nor establishes any resource as joined.
        private void PauseAfterWakeFailure()
        {
            lock (_backoffGate) Monitor.Wait(_backoffGate, ExitReleasePace);
        }

        private static async Task JoinWake(ITimer wake)
        {
            await wake.DisposeAsync();
        }

        private void Wake(object state)
        {
            lock (_gate)
            {
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }

        private CutEnd Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private static TimeSpan PollWithin(TimeSpan remaining)
        {
            var poll = TimeSpan.FromMilliseconds(10);
            return remaining < poll ? remaining : poll;
        }

        private static RuntimeLaunchAnswer EndAnswer(CutEnd end)
        {
            return Answer(end == CutEnd.Expired ? RuntimeLaunchStatus.Expired : RuntimeLaunchStatus.Cancelled);
        }

        private static RuntimeLaunchAnswer Answer(RuntimeLaunchStatus status)
        {
            return new RuntimeLaunchAnswer(status, null, null, null);
        }
    }
}
