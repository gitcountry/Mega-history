// ◆ A scripted host observation (IHostObservation): clock readings from the WakeClock and the runner's standing.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] ReadClock answers one reading of the WakeClock (raw timestamp, its persisted tick in Domain, an
    //   observed UTC bracket), or null while FailReadings is positive (no raw reading established); AfterRead runs on
    //   the calling thread once a reading is made, just before ReadClock returns it, so a case can act exactly there.
    //   ObserveProcesses answers RunnerState for every requested process.
    internal sealed class ScriptedHost : IHostObservation
    {
        private readonly object _gate = new object();
        private readonly CallJournal _journal;
        private readonly WakeClock _clock;
        private readonly List<ClockReading> _readings = new List<ClockReading>();
        private readonly List<ObserveProcessesRequest> _observations = new List<ObserveProcessesRequest>();
        private int _failures;

        internal ScriptedHost(CallJournal journal, WakeClock clock)
        {
            _journal = journal;
            _clock = clock;
            Domain = LifecycleRig.Domain;
            RunnerState = ProcessState.Alive;
        }

        internal string Domain { get; set; }
        internal ProcessState RunnerState { get; set; }
        internal Action AfterRead { get; set; }
        internal Func<ObserveProcessesRequest, CancellationToken, ObserveProcessesResult> OnObserve { get; set; }

        internal ClockReading[] Readings { get { lock (_gate) return _readings.ToArray(); } }
        internal ObserveProcessesRequest[] Observations { get { lock (_gate) return _observations.ToArray(); } }

        internal void FailReadings(int count)
        {
            lock (_gate) _failures = count;
        }

        public ClockReading ReadClock()
        {
            _journal.Add("ReadClock");
            lock (_gate)
            {
                if (_failures > 0)
                {
                    _failures--;
                    return null;
                }
            }
            long now = _clock.GetTimestamp();
            var observed = new ObservationTime(Domain, false, 0, ObservedDuration.ToPersistedUnits(now, _clock.TimestampFrequency), Disposition.Observed, _clock.GetUtcNow(), _clock.GetUtcNow(), TimeShape.Point, TimeSpan.FromTicks(1));
            var reading = new ClockReading(now, observed);
            lock (_gate) _readings.Add(reading);
            Action after = AfterRead;
            if (after != null) after();
            return reading;
        }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            _journal.Add("ObserveProcesses");
            lock (_gate) _observations.Add(request);
            Func<ObserveProcessesRequest, CancellationToken, ObserveProcessesResult> observe = OnObserve;
            if (observe != null) return observe(request, cancellation);
            long now = _clock.GetTimestamp();
            var finding = new ObservationTime(LifecycleRig.Domain, false, 0, ObservedDuration.ToPersistedUnits(now, _clock.TimestampFrequency), Disposition.Observed, _clock.GetUtcNow(), _clock.GetUtcNow(), TimeShape.Point, TimeSpan.FromTicks(1));
            var standings = new List<ProcessStanding>();
            foreach (ProcessRef process in request.Processes)
            {
                ProcessState state = RunnerState;
                var exitCode = new Measured<int>(state == ProcessState.Exited ? Disposition.Observed : Disposition.Absent, 0);
                standings.Add(new ProcessStanding(process, state, exitCode, finding, finding));
            }
            return new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.CreateRange(standings));
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation) { throw new NotSupportedException("the lifecycle samples nothing"); }
    }
}
