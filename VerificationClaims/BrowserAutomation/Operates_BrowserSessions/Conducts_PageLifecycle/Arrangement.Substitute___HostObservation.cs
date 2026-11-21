//◆ Scope: Supply controlled clock readings, read failures and scripted process standings.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    Unreadable selects missing readings by one-based call order. Timestamp and Observed otherwise
    //◆               represent one reading in the fixed test domain.
    internal sealed class ScriptedHostObservation : IHostObservation
    {
        internal const string Domain = "mega-clock-page-lifecycle-test";
        private readonly TimeProvider _clock;
        private readonly object _gate = new object();
        private readonly List<ObserveProcessesRequest> _observed = new List<ObserveProcessesRequest>();
        private int _readings;
        private int _throwOnRead;

        internal ScriptedHostObservation(TimeProvider clock)
        {
            _clock = clock;
            OnObserve = request => new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray<ProcessStanding>.Empty);
        }

        private Func<int, bool> _unreadable;
        internal Func<int, bool> Unreadable
        {
            get { return Volatile.Read(ref _unreadable); }
            set { Volatile.Write(ref _unreadable, value); }
        }

        //◆ Duty:
        //◆   Actor:      Test
        //◆   Do:         Set the throwing read only while a real Chrome callback is expected and no other path reads
        //◆               time.
        internal bool ThrowOnRead
        {
            get { return Volatile.Read(ref _throwOnRead) != 0; }
            set { Volatile.Write(ref _throwOnRead, value ? 1 : 0); }
        }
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
            if (ThrowOnRead) throw new InvalidOperationException("scripted clock failure");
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
