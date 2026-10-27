// ◆ Controlled host readings for the sampling loop: numbered samples with their own observation times, scripted
//   unreadable answers, and a held call the case releases (bounded); records every request.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    internal sealed class ScriptedHostReadings : IHostObservation, IDisposable
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private readonly object _gate = new object();
        private readonly List<MachineSampleRequest> _requests = new List<MachineSampleRequest>();
        private readonly List<MachineSample> _answered = new List<MachineSample>();
        private readonly HashSet<int> _unreadable = new HashSet<int>();
        private readonly HashSet<int> _selfUnavailable = new HashSet<int>();
        private readonly SemaphoreSlim _released = new SemaphoreSlim(0);
        private int _held = -1;
        private bool _heldEntered;
        private int _returned;

        // [Constraint] call `call` (0-based) answers Unavailable with no sample.
        internal void Unreadable(int call) { lock (_gate) _unreadable.Add(call); }

        // [Constraint] call `call` answers the first requested process's counters (Self when present) Unavailable.
        internal void SelfCountersUnavailable(int call) { lock (_gate) _selfUnavailable.Add(call); }

        // [Constraint] call `call` waits, after recording its request, until Release (bounded).
        internal void Hold(int call) { lock (_gate) _held = call; }

        internal void Release() { _released.Release(); }

        internal IReadOnlyList<MachineSampleRequest> Requests { get { lock (_gate) return _requests.ToArray(); } }
        // [Constraint] the sample each call answered, null for an unreadable one.
        internal IReadOnlyList<MachineSample> Answered { get { lock (_gate) return _answered.ToArray(); } }
        internal int Returned { get { lock (_gate) return _returned; } }

        internal bool AwaitHeld()
        {
            DateTime limit = DateTime.UtcNow + Watchdog;
            lock (_gate)
            {
                while (!_heldEntered)
                {
                    TimeSpan left = limit - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero) return false;
                    Monitor.Wait(_gate, left);
                }
                return true;
            }
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            int call;
            bool hold;
            lock (_gate)
            {
                call = _requests.Count;
                _requests.Add(request);
                hold = call == _held;
                if (hold)
                {
                    _heldEntered = true;
                    Monitor.PulseAll(_gate);
                }
            }
            if (hold && !_released.Wait(Watchdog)) throw new TimeoutException("the case never released the held sample read");
            lock (_gate)
            {
                MachineSample sample = _unreadable.Contains(call) ? null : Sample(call, request, _selfUnavailable.Contains(call));
                _answered.Add(sample);
                _returned++;
                return sample == null ? new MachineSampleResult(ReadingStatus.Unavailable, null) : new MachineSampleResult(ReadingStatus.Found, sample);
            }
        }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("the sampling loop observes no process standing"); }
        public ClockReading ReadClock() { throw new InvalidOperationException("the sampling loop stamps from its own TimeProvider"); }

        // [Constraint] a sample for every requested process, CPU Unavailable without Previous (as the real reader
        //   answers the first sample), and a member's private bytes Unavailable, so a counter gap stays inside it.
        private static MachineSample Sample(int call, MachineSampleRequest request, bool firstUnavailable)
        {
            var own = new OwnProcessSample[request.OwnProcesses.Length];
            for (int i = 0; i < own.Length; i++)
            {
                Disposition counters = firstUnavailable && i == 0 ? Disposition.Unavailable : Disposition.Observed;
                own[i] = new OwnProcessSample(request.OwnProcesses[i], new Measured<double>(Disposition.Unavailable, 0), new Measured<TimeSpan>(counters, TimeSpan.FromSeconds(call)),
                    new Measured<long>(i == own.Length - 1 ? Disposition.Unavailable : counters, 1000 + call), new Measured<long>(counters, 1), new Measured<long>(counters, 2));
            }
            Disposition cpu = request.Previous == null ? Disposition.Unavailable : Disposition.Observed;
            var observed = new ObservationTime("mega-clock-test", false, 0, 1000 + call, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, new TimeSpan(1));
            return new MachineSample(new Measured<double>(cpu, 10), new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(call)), new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(2 * call + 1)),
                new Measured<long>(Disposition.Observed, 1), new Measured<long>(Disposition.Observed, 2), new Measured<long>(Disposition.Observed, 3), ImmutableArray.Create(own), observed);
        }

        public void Dispose()
        {
            _released.Release(16);
            _released.Dispose();
        }
    }
}
