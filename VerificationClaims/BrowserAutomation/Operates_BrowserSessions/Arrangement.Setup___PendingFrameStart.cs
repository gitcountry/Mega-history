//◆ Scope: Own a fresh Browser box and callers for start/retire before binding.
//◆ Best-known arts: public-interface testing; owned concurrent callers.
//◇ Minimal sufficiency: One Box isolates pending-start retirement without a provider session.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    //◆ Scope:
    //◆   Covers:     Real queue, protocol and delivery through the public composition.
    //◆   Excludes:   Neighbor boxes, a browser provider and decoded images.
    internal sealed class PendingFrameStartCase
    {
        internal static readonly TimeSpan CallBudget = TimeSpan.FromSeconds(30);
        private readonly CancellationTokenSource _caller = new CancellationTokenSource();
        private readonly UncalledFrameProcesses _processes = new UncalledFrameProcesses();
        private readonly UncalledFrameObservation _observation = new UncalledFrameObservation();
        private readonly UncalledFrameAuthorization _authorization = new UncalledFrameAuthorization();
        private Thread _start;
        private Thread _retire;
        private FrameControlAnswer _startAnswer;
        private FrameRetireAnswer _retireAnswer;
        private Exception _startFailure;
        private Exception _retireFailure;
        private BrowserSessionsOffer _box;

        private PendingFrameStartCase()
        {
            string id = Guid.NewGuid().ToString("N");
            Clock = new HeldTimestampClock();
            Sink = new UncalledFrameSink();
            Binding = new ExecutionBinding(new StorageRoot("frame-root-" + id), "frame-" + id, "activation-" + id);
            Other = new ExecutionBinding(Binding.Root, "other-" + id, "other-activation-" + id);
            long stamp = Clock.GetTimestamp();
            StartRequest = new StartFramesRequest(Binding, new FrameBounds(64, 640, 480, TimeSpan.FromMilliseconds(100), 60), new MonotonicCut(stamp, CallBudget));
            var cutoff = new ObservationTime("frame-clock-" + id, true, stamp, stamp, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
            Retirement = new RetireFramesRequest(Binding, cutoff);
            ForeignRetirement = new RetireFramesRequest(Other, cutoff);
        }

        internal HeldTimestampClock Clock { get; }
        internal UncalledFrameSink Sink { get; }
        internal ExecutionBinding Binding { get; }
        internal ExecutionBinding Other { get; }
        internal StartFramesRequest StartRequest { get; }
        internal RetireFramesRequest Retirement { get; }
        internal RetireFramesRequest ForeignRetirement { get; }
        internal IFrameStreamControl Frames { get { return _box.Frames; } }
        internal bool Withdrawn { get { return _caller.IsCancellationRequested; } }

        internal static void Run(string course, Action<PendingFrameStartCase> body)
        {
            var owned = new PendingFrameStartCase();
            var failures = new List<Exception>();
            try
            {
                owned._box = BrowserSessionsBox.Create(new BrowserSessionsOptions(new BrowserLaunchTerms("unlaunched-browser", "uncreated-profile", 640, 480), owned.Clock), owned._processes, owned._observation, owned._authorization);
                body(owned);
            }
            catch (Exception primary) { failures.Add(primary); }
            finally { owned.Cleanup(failures); }
            if (failures.Count > 0) throw new AggregateException("U02 " + course + " at " + owned.Binding.ExecutionId, failures);
        }

        internal void StartHeld()
        {
            Clock.Arm();
            _start = new Thread(() =>
            {
                try { _startAnswer = Frames.StartFrames(StartRequest, Sink, _caller.Token); }
                catch (Exception failure) { _startFailure = failure; }
            }) { IsBackground = true, Name = "Mega U02 start caller" };
            _start.Start();
            Clock.AwaitEntry();
            RequireHeld();
        }

        internal void RequireHeld()
        {
            Require(_start != null && Clock.EnteredOn == _start.ManagedThreadId, "the actual start caller did not enter the clock");
            Require(!Clock.Released && !_start.Join(0), "start is no longer held before binding");
        }

        internal FrameRetireAnswer RetireWhileHeld()
        {
            RequireHeld();
            _retire = new Thread(() =>
            {
                try { _retireAnswer = Frames.RetireFrames(Retirement); }
                catch (Exception failure) { _retireFailure = failure; }
            }) { IsBackground = true, Name = "Mega U02 retirement caller" };
            _retire.Start();
            Require(_retire.Join(HeldTimestampClock.Watchdog), "retirement waited for the held start");
            Rethrow(_retireFailure);
            RequireHeld();
            return _retireAnswer;
        }

        internal void Withdraw() { _caller.Cancel(); }

        internal FrameControlAnswer ReleaseAndJoinStart()
        {
            Clock.Release();
            Require(_start != null && _start.Join(HeldTimestampClock.Watchdog), "the released start caller did not join");
            Rethrow(_startFailure);
            return _startAnswer;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Request retirement at least once, then read standing.
        //◇   Because:    The real delivery end is the witness, rather than a local flag or elapsed delay.
        internal FrameRetireAnswer RetireToEnd()
        {
            var elapsed = Stopwatch.StartNew();
            var pause = new SpinWait();
            do
            {
                FrameRetireAnswer answer = Frames.RetireFrames(Retirement);
                if (answer.Status == FrameRetireStatus.Retired) return answer;
                Require(answer.Status == FrameRetireStatus.Owed && answer.Owed == FrameOwedStage.Delivery, "unexpected frame retirement standing");
                Require(elapsed.Elapsed < HeldTimestampClock.Watchdog, "the actual frame delivery remains owed");
                pause.SpinOnce();
            } while (true);
        }

        internal void RequireNoNeighboursOrImages()
        {
            Require(_processes.Calls == 0 && _observation.Calls == 0 && _authorization.Calls == 0 && Sink.Offers == 0, "an unconfigured browser neighbour or sink was called");
        }

        private void Cleanup(List<Exception> failures)
        {
            try { Clock.Release(); }
            catch (Exception failure) { failures.Add(failure); }
            bool startJoined = Join(_start, "start", failures);
            bool retireJoined = Join(_retire, "retirement", failures);
            if (startJoined) Add(_startFailure, failures);
            if (retireJoined) Add(_retireFailure, failures);
            if (_box != null)
            {
                try { RetireToEnd(); }
                catch (Exception failure) { failures.Add(failure); }
            }
            try { RequireNoNeighboursOrImages(); }
            catch (Exception failure) { failures.Add(failure); }
            if (startJoined && retireJoined)
            {
                try { _caller.Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
                try { Clock.Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
            }
        }

        private static bool Join(Thread caller, string name, List<Exception> failures)
        {
            if (caller == null) return true;
            try
            {
                if ((caller.ThreadState & System.Threading.ThreadState.Unstarted) != 0) return true;
                Require(caller.Join(HeldTimestampClock.Watchdog), "the " + name + " caller remains owned");
                return true;
            }
            catch (Exception failure) { failures.Add(failure); return false; }
        }

        private static void Add(Exception failure, List<Exception> failures)
        {
            if (failure != null && !failures.Contains(failure)) failures.Add(failure);
        }

        private static void Rethrow(Exception failure)
        {
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
