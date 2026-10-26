// ◆ Scripted IHostObservation for this unit's Protocol cases: readings from the case's controlled clock, scripted
//   failed readings and scripted process standings.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] reading n (1-based, in call order) is null when Unreadable(n) says so; otherwise its Timestamp is
    //   the clock's raw timestamp and Observed that same reading in persisted units, in one fixed test clock domain.
    internal sealed class ScriptedHostObservation : IHostObservation
    {
        internal const string Domain = "mega-clock-page-lifecycle-test";
        private readonly TimeProvider _clock;
        private readonly object _gate = new object();
        private readonly List<ObserveProcessesRequest> _observed = new List<ObserveProcessesRequest>();
        private int _readings;

        internal ScriptedHostObservation(TimeProvider clock)
        {
            _clock = clock;
            OnObserve = request => new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray<ProcessStanding>.Empty);
        }

        internal Func<int, bool> Unreadable { get; set; }
        internal Func<ObserveProcessesRequest, ObserveProcessesResult> OnObserve { get; set; }

        internal int Readings
        {
            get { lock (_gate) return _readings; }
        }

        internal ObserveProcessesRequest[] Observed()
        {
            lock (_gate) return _observed.ToArray();
        }

        internal ObservationTime Now()
        {
            long timestamp = _clock.GetTimestamp();
            DateTimeOffset utc = _clock.GetUtcNow();
            return new ObservationTime(Domain, false, 0, ObservedDuration.ToPersistedUnits(timestamp, _clock.TimestampFrequency), Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        public ClockReading ReadClock()
        {
            int reading;
            lock (_gate) reading = ++_readings;
            Func<int, bool> unreadable = Unreadable;
            if (unreadable != null && unreadable(reading)) return null;
            long timestamp = _clock.GetTimestamp();
            DateTimeOffset utc = _clock.GetUtcNow();
            return new ClockReading(timestamp, new ObservationTime(Domain, false, 0, ObservedDuration.ToPersistedUnits(timestamp, _clock.TimestampFrequency), Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1)));
        }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            lock (_gate) _observed.Add(request);
            return OnObserve(request);
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            throw new NotSupportedException("PageLifecycle never samples the machine");
        }
    }
}
