// ◆ Actual process-local clock readings and this executing test process's alive identity; no external death inferred.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    internal sealed class PreAcquireObservation : IHostObservation
    {
        private readonly ProcessRef _self;
        private readonly string _domain;
        internal PreAcquireObservation(ProcessRef self, string domain) { _self = self; _domain = domain; }
        public ClockReading ReadClock()
        {
            DateTimeOffset before = TimeProvider.System.GetUtcNow();
            long stamp = TimeProvider.System.GetTimestamp();
            DateTimeOffset after = TimeProvider.System.GetUtcNow();
            long persisted = ObservedDuration.ToPersistedUnits(stamp, TimeProvider.System.TimestampFrequency);
            long period = Math.Max(1, (long)Math.Ceiling((double)TimeSpan.TicksPerSecond / TimeProvider.System.TimestampFrequency));
            TimeSpan precision = TimeSpan.FromTicks(Math.Max(period, (after - before).Ticks));
            return new ClockReading(stamp, new ObservationTime(_domain, false, 0, persisted, after >= before ? Disposition.Observed : Disposition.Unavailable, before, after, TimeShape.Interval, precision));
        }
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new ObserveProcessesResult(end == CutEnd.Expired ? ReadingStatus.Expired : ReadingStatus.Cancelled, ImmutableArray<ProcessStanding>.Empty);
            var result = ImmutableArray.CreateBuilder<ProcessStanding>();
            foreach (ProcessRef process in request.Processes)
            {
                PreAcquireCase.Require(process.Pid == _self.Pid && process.StartTime == _self.StartTime, "unarranged process observation");
                ObservationTime observed = ReadClock().Observed;
                var source = new ObservationTime(_domain, false, 0, observed.ReceiptTick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, observed.Precision);
                result.Add(new ProcessStanding(process, ProcessState.Alive, new Measured<int>(Disposition.Absent, 0), source, observed));
            }
            return new ObserveProcessesResult(ReadingStatus.Found, result.ToImmutable());
        }
        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation) { throw new InvalidOperationException("no machine sample in this Pair"); }
    }
}
