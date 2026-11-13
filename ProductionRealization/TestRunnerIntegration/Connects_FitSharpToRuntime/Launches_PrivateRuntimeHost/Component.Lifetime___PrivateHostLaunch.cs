//◆ Scope: Owns fixture host launch and exact-pin cleanup without supervising host work.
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
    //◆ Duty:
    //◆   Actor:      Private host launch.
    //◆   Do:         Reserve a pending Start and establish one autonomous cleanup continuation before launching. Refuse
    //◆               late publication after Retire. If creation might have occurred without publication, retain the
    //◆               exact launch-scope duty even when the Process identity is absent.
    //◆ Duty:
    //◆   When:       Started has been published.
    //◆   Actor:      Private host launch.
    //◆   Do:         Keep the actual ProcessRef and drive passive ReleaseExited until Released or NoPin. Retire
    //◆               observes cleanup without dismantling the sole continuation. Do not hold the state lock across
    //◆               native, control, callback or disposal work.
    //◆ BoundInference:
    //◆   From:       NoPin.
    //◆   Warrants:   The local pin duty is closed. Runner exit closes its local resources.
    //◆   LeavesOpen: The host's exit and outcome.
    //◆ Precondition:
    //◆   Requires:   Exact Self from ReadMembers for this launch scope, while the original cut and caller still allow
    //◆               Start.
    //◆   By:         Check elapsed and withdrawal before treating unavailable Self as Failed without launching.
    //◆ Invariant:    The Entry's immutable bootstrap supplies the positional launch vector. The unique endpoint keys
    //◆               the scope, independent of external script labels. Started returns that same bootstrap bound to the
    //◆               actual launched Host.
    internal sealed class PrivateHostLaunch : IRuntimeLaunch
    {
        //◆ Invariant:    At most one wake and cleanup attempt act at a time. Every paced cleanup attempt gets a fresh
        //◆               supplied-clock cut without extending the caller's cut.
        //◆ Scope:
        //◆   Covers:     Internal cleanup pacing and bounds.
        //◆   Excludes:   Product or VM admission settings.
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
        //◆ BoundInference:
        //◆   From:       A failed wake disposal join.
        //◆   Warrants:   The original wake remains unjoined.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the failed wake through a framework interface.
        //◇   Because:    Retire must see its standing even if timer binding fails.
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
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Start the host on no console.
                //◇   Because:    On the runner's console the host takes its code page; at 65001 the browser driver's
                //◇               input then begins with the UTF-8 preamble and no session establishes.
                var request = new LaunchRequest(scope, _hostImage, ImmutableArray.Create(arguments),
                    ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ProcessContainment.None,
                    ConsoleAttachment.Detached, cut);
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep timer types out of the thread entry.
        //◇   Because:    A JIT bind failure must reach this boundary before any host starts.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use real-time pacing when the wake fails or cannot arm.
        //◇   Because:    Repeated failure must retain the cleanup duty without spinning, restamping a caller cut or
        //◇               claiming a join.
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
