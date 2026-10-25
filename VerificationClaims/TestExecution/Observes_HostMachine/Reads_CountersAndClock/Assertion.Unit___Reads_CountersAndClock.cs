// ◆ Unit cases for HostObservation's protocol, ResourceInterval and ClockCoordinates over a scripted port and
//   controlled time (unit simulation; the native port is WindowsCountersUnitTest).
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Observes_HostMachine.Reads_CountersAndClock;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    public sealed class Reads_CountersAndClockUnitTest
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(30);
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly ScriptedHostCounters _port = new ScriptedHostCounters();

        private HostObservation NewObservation() { return new HostObservation(_port, _clock); }
        private MonotonicCut Cut() { return new MonotonicCut(_clock.GetTimestamp(), Bound); }

        private static Measured<TimeSpan> Time(long ticks) { return new Measured<TimeSpan>(Disposition.Observed, new TimeSpan(ticks)); }
        private static Measured<TimeSpan> Missing() { return new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero); }

        // [Constraint] the one interval rule: (Δpart / Δcapacity) x 100, clamped at 100, and Unavailable for another or
        //   empty domain, any input not Observed, a counter that went back, or no capacity elapsed.
        [Fact]
        public void Share_IsTheDeltaRatio_OverOneMeasurableInterval_AndUnavailableOtherwise()
        {
            const string d = HostSpecimen.Domain;
            Measured<double> half = ResourceInterval.Share(d, d, Time(100), Time(150), Time(1000), Time(1100));
            Assert.Equal(Disposition.Observed, half.Disposition);
            Assert.Equal(50.0, half.Value, 10);
            Measured<double> idle = ResourceInterval.Share(d, d, Time(100), Time(100), Time(1000), Time(1100));
            Assert.Equal(Disposition.Observed, idle.Disposition);
            Assert.Equal(0.0, idle.Value, 10);
            Measured<double> skewed = ResourceInterval.Share(d, d, Time(0), Time(130), Time(1000), Time(1100));
            Assert.Equal(Disposition.Observed, skewed.Disposition);
            Assert.Equal(100.0, skewed.Value, 10);

            Assert.Equal(Disposition.Unavailable, ResourceInterval.Share(d, d + "x", Time(100), Time(150), Time(1000), Time(1100)).Disposition);
            Assert.Equal(Disposition.Unavailable, ResourceInterval.Share("", "", Time(100), Time(150), Time(1000), Time(1100)).Disposition);
            Assert.Equal(Disposition.Unavailable, ResourceInterval.Share(null, d, Time(100), Time(150), Time(1000), Time(1100)).Disposition);
            Assert.Equal(Disposition.Unavailable, ResourceInterval.Share(d, d, Missing(), Time(150), Time(1000), Time(1100)).Disposition);
            Assert.Equal(Disposition.Unavailable, ResourceInterval.Share(d, d, Time(100), Missing(), Time(1000), Time(1100)).Disposition);
            Assert.Equal(Disposition.Unavailable, ResourceInterval.Share(d, d, Time(100), Time(150), Missing(), Time(1100)).Disposition);
            Assert.Equal(Disposition.Unavailable, ResourceInterval.Share(d, d, Time(100), Time(150), Time(1000), Missing()).Disposition);
            Assert.Equal(Disposition.Unavailable, ResourceInterval.Share(d, d, Time(150), Time(100), Time(1000), Time(1100)).Disposition);
            Assert.Equal(Disposition.Unavailable, ResourceInterval.Share(d, d, Time(100), Time(150), Time(1100), Time(1000)).Disposition);
            Assert.Equal(Disposition.Unavailable, ResourceInterval.Share(d, d, Time(100), Time(100), Time(1000), Time(1000)).Disposition);
        }

        // [Constraint] the port's standings come back unchanged, in request order: the same objects, so source time,
        //   finding time and exit facts are never relabelled, and an Unknown row is never made Exited.
        [Fact]
        public void ObserveProcesses_ReturnsThePortStandingsUnchanged_InRequestOrder()
        {
            ProcessRef alive = HostSpecimen.Process(100, 1), unknown = HostSpecimen.Process(200, 2), exited = HostSpecimen.Process(300, 3);
            ProcessCounter[] rows = { HostSpecimen.Row(alive, ProcessState.Alive, TimeSpan.Zero), HostSpecimen.Row(unknown, ProcessState.Unknown, TimeSpan.Zero), HostSpecimen.Row(exited, ProcessState.Exited, TimeSpan.Zero) };
            _port.Processes = requested => ImmutableArray.Create(rows);

            ObserveProcessesResult result = NewObservation().ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(alive, unknown, exited), Cut()), CancellationToken.None);
            Assert.Equal(ReadingStatus.Found, result.Status);
            Assert.Equal(3, result.Standings.Length);
            for (int i = 0; i < 3; i++) Assert.Same(rows[i].Standing, result.Standings[i]);
            Assert.Equal(ProcessState.Unknown, result.Standings[1].State);
        }

        // [Constraint] a missing, extra, reordered, foreign (other PID or other start time) or empty port row makes the
        //   whole reading Unavailable with no standings; the exact rows of the twin case above are Found.
        [Fact]
        public void ObserveProcesses_AnswersUnavailable_ForAnyRowThatIsNotExactlyTheRequestedProcess()
        {
            ProcessRef first = HostSpecimen.Process(100, 1), second = HostSpecimen.Process(200, 2);
            var request = new ObserveProcessesRequest(ImmutableArray.Create(first, second), Cut());
            var answers = new[]
            {
                ImmutableArray.Create(HostSpecimen.Row(first, ProcessState.Alive, TimeSpan.Zero)),
                ImmutableArray.Create(HostSpecimen.Row(first, ProcessState.Alive, TimeSpan.Zero), HostSpecimen.Row(second, ProcessState.Alive, TimeSpan.Zero), HostSpecimen.Row(second, ProcessState.Alive, TimeSpan.Zero)),
                ImmutableArray.Create(HostSpecimen.Row(second, ProcessState.Alive, TimeSpan.Zero), HostSpecimen.Row(first, ProcessState.Alive, TimeSpan.Zero)),
                ImmutableArray.Create(HostSpecimen.Row(first, ProcessState.Alive, TimeSpan.Zero), HostSpecimen.Row(HostSpecimen.Process(201, 2), ProcessState.Alive, TimeSpan.Zero)),
                ImmutableArray.Create(HostSpecimen.Row(first, ProcessState.Alive, TimeSpan.Zero), HostSpecimen.Row(HostSpecimen.Process(200, 9), ProcessState.Exited, TimeSpan.Zero)),
                ImmutableArray.Create(HostSpecimen.Row(first, ProcessState.Alive, TimeSpan.Zero), null),
                default(ImmutableArray<ProcessCounter>),
            };
            foreach (ImmutableArray<ProcessCounter> answer in answers)
            {
                ImmutableArray<ProcessCounter> scripted = answer;
                _port.Processes = requested => scripted;
                ObserveProcessesResult result = NewObservation().ObserveProcesses(request, CancellationToken.None);
                Assert.Equal(ReadingStatus.Unavailable, result.Status);
                Assert.Empty(result.Standings);
            }
        }

        // [Constraint] admission and the final answer use the original cut and token, elapsed first: ended before the
        //   call, nothing reaches the port; lapsed or withdrawn after the port step returns (controlled delivery), the
        //   answer is Expired or Cancelled with no standings; the same request with the cut open is Found.
        [Fact]
        public void ObserveProcesses_AnswersFromTheOriginalCut_BeforeAndAfterThePortStep()
        {
            ProcessRef process = HostSpecimen.Process(100, 1);
            _port.Processes = requested => ImmutableArray.Create(HostSpecimen.Row(process, ProcessState.Alive, TimeSpan.Zero));
            HostObservation observation = NewObservation();

            MonotonicCut lapsedFirst = Cut();
            _clock.Advance(Bound);
            Assert.Equal(ReadingStatus.Expired, observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(process), lapsedFirst), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(ReadingStatus.Cancelled, observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(process), Cut()), withdrawn.Token).Status);
            }
            Assert.Equal(0, _port.ProcessReads);

            _port.AfterReadProcesses = () => _clock.Advance(Bound);
            ObserveProcessesResult lapsedAfter = observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(process), Cut()), CancellationToken.None);
            Assert.Equal(ReadingStatus.Expired, lapsedAfter.Status);
            Assert.Empty(lapsedAfter.Standings);
            using (var withdrawn = new CancellationTokenSource())
            {
                _port.AfterReadProcesses = () => withdrawn.Cancel();
                Assert.Equal(ReadingStatus.Cancelled, observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(process), Cut()), withdrawn.Token).Status);
            }
            _port.AfterReadProcesses = null;
            Assert.Equal(ReadingStatus.Found, observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(process), Cut()), CancellationToken.None).Status);
            Assert.Equal(3, _port.ProcessReads);
        }

        // [Constraint] a first sample has every readable field Observed and no CPU share; the next sample's machine CPU
        //   is Δbusy / Δcapacity over the interval from the caller's Previous, and an own process's share uses the same
        //   machine capacity, matched to its previous entry by exact PID and start time only.
        [Fact]
        public void SampleMachine_DerivesMachineAndOwnShares_OverTheIntervalSinceTheCallersPrevious()
        {
            ProcessRef kept = HostSpecimen.Process(100, 1), restarted = HostSpecimen.Process(200, 2), restartedAgain = HostSpecimen.Process(200, 7);
            HostObservation observation = NewObservation();
            _port.Machine = HostSpecimen.Machine(TimeSpan.FromSeconds(600), TimeSpan.FromSeconds(1000), 10);
            _port.Processes = requested => ImmutableArray.Create(HostSpecimen.Row(kept, ProcessState.Alive, TimeSpan.FromSeconds(10)), HostSpecimen.Row(restarted, ProcessState.Alive, TimeSpan.FromSeconds(5)));
            MachineSampleResult first = observation.SampleMachine(new MachineSampleRequest("C:\\root", ImmutableArray.Create(kept, restarted), null, Cut()), CancellationToken.None);
            Assert.Equal(ReadingStatus.Found, first.Status);
            Assert.Equal(Disposition.Unavailable, first.Sample.CpuPercent.Disposition);
            Assert.Equal(TimeSpan.FromSeconds(400), first.Sample.CpuBusyTime.Value);
            Assert.Equal(TimeSpan.FromSeconds(1000), first.Sample.CpuCapacityTime.Value);
            Assert.Equal(6000, first.Sample.MemoryInUseBytes.Value);
            Assert.Equal(2000, first.Sample.MemoryAvailableBytes.Value);
            Assert.Equal(50000, first.Sample.FreeDiskBytes.Value);
            Assert.Equal(HostSpecimen.Domain, first.Sample.Observed.ClockDomain);
            Assert.Equal(10, first.Sample.Observed.ReceiptTick);
            Assert.All(first.Sample.Own, own => Assert.Equal(Disposition.Unavailable, own.CpuPercentOfMachine.Disposition));
            Assert.Equal(4096, first.Sample.Own[0].PrivateBytes.Value);
            Assert.Equal(100, first.Sample.Own[0].IoReadBytes.Value);
            Assert.Equal(200, first.Sample.Own[0].IoWriteBytes.Value);

            _port.Machine = HostSpecimen.Machine(TimeSpan.FromSeconds(650), TimeSpan.FromSeconds(1200), 20);
            _port.Processes = requested => ImmutableArray.Create(HostSpecimen.Row(kept, ProcessState.Alive, TimeSpan.FromSeconds(30)), HostSpecimen.Row(restartedAgain, ProcessState.Alive, TimeSpan.FromSeconds(6)));
            MachineSampleResult second = observation.SampleMachine(new MachineSampleRequest("C:\\root", ImmutableArray.Create(kept, restartedAgain), first.Sample, Cut()), CancellationToken.None);
            Assert.Equal(ReadingStatus.Found, second.Status);
            Assert.Equal(Disposition.Observed, second.Sample.CpuPercent.Disposition);
            Assert.Equal(75.0, second.Sample.CpuPercent.Value, 10);
            Assert.Equal(Disposition.Observed, second.Sample.Own[0].CpuPercentOfMachine.Disposition);
            Assert.Equal(10.0, second.Sample.Own[0].CpuPercentOfMachine.Value, 10);
            Assert.Equal(Disposition.Unavailable, second.Sample.Own[1].CpuPercentOfMachine.Disposition);
        }

        // [Constraint] each unreadable machine or own-process field is Unavailable on its own, and a previous sample of
        //   another clock domain gives no CPU share, while the readable fields stay Observed.
        [Fact]
        public void SampleMachine_MarksEachUnreadableField_AndAnotherDomain_Unavailable()
        {
            ProcessRef own = HostSpecimen.Process(100, 1);
            HostObservation observation = NewObservation();
            _port.Machine = HostSpecimen.Machine(TimeSpan.FromSeconds(600), TimeSpan.FromSeconds(1000), 10);
            _port.Processes = requested => ImmutableArray.Create(HostSpecimen.Row(own, ProcessState.Alive, TimeSpan.FromSeconds(10)));
            MachineSample before = observation.SampleMachine(new MachineSampleRequest("C:\\root", ImmutableArray.Create(own), null, Cut()), CancellationToken.None).Sample;

            var otherBoot = new RawClock(HostSpecimen.Now, 20, HostSpecimen.Now, HostSpecimen.Domain + "-next");
            _port.Machine = new CounterSnapshot(true, TimeSpan.FromSeconds(650), TimeSpan.FromSeconds(1200), false, 0, 0, false, 0, otherBoot);
            _port.Processes = requested => ImmutableArray.Create(new ProcessCounter(HostSpecimen.Standing(own, ProcessState.Alive, 5), true, TimeSpan.FromSeconds(20), false, 0, false, 0, 0));
            MachineSample after = observation.SampleMachine(new MachineSampleRequest("C:\\root", ImmutableArray.Create(own), before, Cut()), CancellationToken.None).Sample;
            Assert.Equal(Disposition.Unavailable, after.CpuPercent.Disposition);
            Assert.Equal(Disposition.Observed, after.CpuBusyTime.Disposition);
            Assert.Equal(Disposition.Unavailable, after.MemoryInUseBytes.Disposition);
            Assert.Equal(Disposition.Unavailable, after.MemoryAvailableBytes.Disposition);
            Assert.Equal(Disposition.Unavailable, after.FreeDiskBytes.Disposition);
            Assert.Equal(Disposition.Unavailable, after.Own[0].CpuPercentOfMachine.Disposition);
            Assert.Equal(Disposition.Observed, after.Own[0].ProcessorTime.Disposition);
            Assert.Equal(Disposition.Unavailable, after.Own[0].PrivateBytes.Disposition);
            Assert.Equal(Disposition.Unavailable, after.Own[0].IoReadBytes.Disposition);
            Assert.Equal(Disposition.Unavailable, after.Own[0].IoWriteBytes.Disposition);

            _port.Machine = new CounterSnapshot(false, TimeSpan.Zero, TimeSpan.Zero, true, 6000, 2000, true, 50000, HostSpecimen.Clock(30));
            _port.Processes = requested => ImmutableArray.Create(new ProcessCounter(HostSpecimen.Standing(own, ProcessState.Alive, 5), false, TimeSpan.Zero, true, 4096, true, 1, 2));
            MachineSample unreadableCpu = observation.SampleMachine(new MachineSampleRequest("C:\\root", ImmutableArray.Create(own), before, Cut()), CancellationToken.None).Sample;
            Assert.Equal(Disposition.Unavailable, unreadableCpu.CpuBusyTime.Disposition);
            Assert.Equal(Disposition.Unavailable, unreadableCpu.CpuCapacityTime.Disposition);
            Assert.Equal(Disposition.Unavailable, unreadableCpu.CpuPercent.Disposition);
            Assert.Equal(Disposition.Unavailable, unreadableCpu.Own[0].ProcessorTime.Disposition);
            Assert.Equal(Disposition.Unavailable, unreadableCpu.Own[0].CpuPercentOfMachine.Disposition);
            Assert.Equal(Disposition.Observed, unreadableCpu.MemoryInUseBytes.Disposition);
        }

        // [Constraint] admission and the final answer use the original cut: ended before, the port is never asked;
        //   lapsed exactly after the machine step, no process is read; lapsed or withdrawn exactly after the process
        //   step, the answer is Expired or Cancelled with no sample; with the cut open it is Found.
        [Fact]
        public void SampleMachine_AnswersFromTheOriginalCut_BeforeAndAfterEachPortStep()
        {
            ProcessRef own = HostSpecimen.Process(100, 1);
            _port.Machine = HostSpecimen.Machine(TimeSpan.FromSeconds(600), TimeSpan.FromSeconds(1000), 10);
            _port.Processes = requested => ImmutableArray.Create(HostSpecimen.Row(own, ProcessState.Alive, TimeSpan.FromSeconds(10)));
            HostObservation observation = NewObservation();
            Func<MonotonicCut, MachineSampleRequest> request = cut => new MachineSampleRequest("C:\\root", ImmutableArray.Create(own), null, cut);

            MonotonicCut lapsedFirst = Cut();
            _clock.Advance(Bound);
            Assert.Equal(ReadingStatus.Expired, observation.SampleMachine(request(lapsedFirst), CancellationToken.None).Status);
            Assert.Equal(0, _port.MachineReads);

            _port.AfterReadMachine = () => _clock.Advance(Bound);
            MachineSampleResult afterMachine = observation.SampleMachine(request(Cut()), CancellationToken.None);
            Assert.Equal(ReadingStatus.Expired, afterMachine.Status);
            Assert.Null(afterMachine.Sample);
            Assert.Equal(1, _port.MachineReads);
            Assert.Equal(0, _port.ProcessReads);
            _port.AfterReadMachine = null;

            _port.AfterReadProcesses = () => _clock.Advance(Bound);
            Assert.Equal(ReadingStatus.Expired, observation.SampleMachine(request(Cut()), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                _port.AfterReadProcesses = () => withdrawn.Cancel();
                MachineSampleResult cancelled = observation.SampleMachine(request(Cut()), withdrawn.Token);
                Assert.Equal(ReadingStatus.Cancelled, cancelled.Status);
                Assert.Null(cancelled.Sample);
            }
            _port.AfterReadProcesses = null;
            Assert.Equal(ReadingStatus.Found, observation.SampleMachine(request(Cut()), CancellationToken.None).Status);
        }

        // [Constraint] ReadClock keeps the tick (persisted units of the received timestamp) and the clock domain, and
        //   makes only UTC Unavailable when a backward step is detected inside the one read; an equal pair of reads is
        //   no step, and an unresolved (empty) domain is passed through.
        [Fact]
        public void ReadClock_MakesOnlyUtcUnavailable_ForABackwardStepInsideTheRead()
        {
            HostObservation observation = NewObservation();
            _port.Clock = new RawClock(HostSpecimen.Now, 12345, HostSpecimen.Now.AddTicks(7), HostSpecimen.Domain);
            ClockReading usable = observation.ReadClock();
            Assert.Equal(Disposition.Observed, usable.Observed.UtcDisposition);
            Assert.Equal(HostSpecimen.Now, usable.Observed.UtcBefore);
            Assert.Equal(ObservedDuration.ToPersistedUnits(12345, _clock.TimestampFrequency), usable.Observed.ReceiptTick);
            Assert.Equal(HostSpecimen.Domain, usable.Observed.ClockDomain);

            _port.Clock = new RawClock(HostSpecimen.Now, 12345, HostSpecimen.Now.AddTicks(-1), HostSpecimen.Domain);
            ClockReading backward = observation.ReadClock();
            Assert.Equal(Disposition.Unavailable, backward.Observed.UtcDisposition);
            Assert.Equal(usable.Observed.ReceiptTick, backward.Observed.ReceiptTick);
            Assert.Equal(HostSpecimen.Domain, backward.Observed.ClockDomain);

            _port.Clock = new RawClock(HostSpecimen.Now, 12345, HostSpecimen.Now, "");
            ClockReading unresolved = observation.ReadClock();
            Assert.Equal(Disposition.Observed, unresolved.Observed.UtcDisposition);
            Assert.Equal("", unresolved.Observed.ClockDomain);
        }

        // [Constraint] decision 2: ReadClock carries the raw timestamp of the same reading beside its persisted
        //   observation, so an elapsed-first decision against a MonotonicCut uses TimeProvider.GetElapsedTime(entry,
        //   that timestamp). With a frequency of 3 per second the persisted coordinates overstate this 2/3 s interval
        //   by one unit: the raw reading leaves a cut of 6666667 units open while the persisted ticks would call it
        //   lapsed. The observation keeps the read's asymmetric UTC bracket and the clock's precision (one 1/3 s
        //   period, rounded up), with no source time.
        [Fact]
        public void ReadClock_ExposesTheRawTimestampOfTheSameReading_BesideItsFloorConvertedObservation()
        {
            var coarse = new CoarseClock();
            var observation = new HostObservation(_port, coarse);
            const long entry = 2;
            var cut = new MonotonicCut(entry, new TimeSpan(6666667));
            _port.Clock = new RawClock(HostSpecimen.Now, 4, HostSpecimen.Now.AddTicks(7), HostSpecimen.Domain);

            ClockReading reading = observation.ReadClock();

            Assert.Equal(4, reading.Timestamp);
            Assert.Equal(13333333, reading.Observed.ReceiptTick);
            Assert.Equal(HostSpecimen.Domain, reading.Observed.ClockDomain);
            Assert.False(reading.Observed.SourceKnown);
            Assert.Equal(Disposition.Observed, reading.Observed.UtcDisposition);
            Assert.Equal(HostSpecimen.Now, reading.Observed.UtcBefore);
            Assert.Equal(HostSpecimen.Now.AddTicks(7), reading.Observed.UtcAfter);
            Assert.Equal(TimeShape.Point, reading.Observed.Shape);
            Assert.Equal(new TimeSpan(3333334), reading.Observed.Precision);
            Assert.False(cut.Lapsed(coarse.GetElapsedTime(cut.EntryTimestamp, reading.Timestamp)));
            Assert.True(cut.Lapsed(new TimeSpan(reading.Observed.ReceiptTick - ObservedDuration.ToPersistedUnits(entry, coarse.TimestampFrequency))));
        }

        // [Constraint] Root's clock-absence ruling: a received reading with no domain (null) keeps it null, never a
        //   substituted or empty one, beside the same reading's raw timestamp, its persisted tick and its asymmetric
        //   UTC bracket.
        [Fact]
        public void ReadClock_KeepsAnUnknownDomainUnknown_WithTheSameRawTimestampAndBracket()
        {
            var coarse = new CoarseClock();
            var observation = new HostObservation(_port, coarse);
            _port.Clock = new RawClock(HostSpecimen.Now, 4, HostSpecimen.Now.AddTicks(7), null);

            ClockReading reading = observation.ReadClock();

            Assert.Null(reading.Observed.ClockDomain);
            Assert.Equal(4, reading.Timestamp);
            Assert.Equal(13333333, reading.Observed.ReceiptTick);
            Assert.Equal(Disposition.Observed, reading.Observed.UtcDisposition);
            Assert.Equal(HostSpecimen.Now, reading.Observed.UtcBefore);
            Assert.Equal(HostSpecimen.Now.AddTicks(7), reading.Observed.UtcAfter);
            Assert.False(reading.Observed.SourceKnown);
            Assert.Equal(new TimeSpan(3333334), reading.Observed.Precision);
        }

        // [Constraint] Root's whole-clock-failure ruling: with no raw reading established, ReadClock answers null,
        //   never a made-up reading; an established one is answered as read, even a raw 0 whose domain is
        //   unestablished.
        [Fact]
        public void ReadClock_AnswersNull_OnlyWhenNoRawReadingWasEstablished()
        {
            HostObservation observation = NewObservation();
            _port.Clock = null;

            Assert.Null(observation.ReadClock());

            _port.Clock = new RawClock(HostSpecimen.Now, 0, HostSpecimen.Now, null);
            ClockReading zero = observation.ReadClock();
            Assert.NotNull(zero);
            Assert.Equal(0, zero.Timestamp);
            Assert.Null(zero.Observed.ClockDomain);
        }

        // [Constraint] an OS-recorded exit is related as the UTC interval [exit, exit + resolution] only between the
        //   process start and a usable finding; otherwise source coordinates and UTC are Unavailable. No source tick is
        //   derived, and ReceiptTick is always the finding's.
        [Fact]
        public void ExitTime_IsRelatedOnlyBetweenStartAndAUsableFinding_WithNoDerivedSourceTick()
        {
            const long frequency = 10000000;
            RawClock finding = HostSpecimen.Clock(777);
            DateTimeOffset start = HostSpecimen.Now.AddMinutes(-10);
            DateTimeOffset exit = HostSpecimen.Now.AddMinutes(-1);
            TimeSpan resolution = TimeSpan.FromMilliseconds(15.625);

            ObservationTime related = ClockCoordinates.Exit(finding, frequency, start, exit, resolution);
            Assert.Equal(Disposition.Observed, related.UtcDisposition);
            Assert.Equal(exit, related.UtcBefore);
            Assert.Equal(exit + resolution, related.UtcAfter);
            Assert.Equal(TimeShape.Interval, related.Shape);
            Assert.False(related.SourceKnown);
            Assert.Equal(777, related.ReceiptTick);
            Assert.Equal(HostSpecimen.Domain, related.ClockDomain);
            Assert.Equal(Disposition.Observed, ClockCoordinates.Exit(finding, frequency, exit, exit, resolution).UtcDisposition);
            Assert.Equal(Disposition.Observed, ClockCoordinates.Exit(finding, frequency, start, HostSpecimen.Now, resolution).UtcDisposition);

            var unrelated = new[]
            {
                ClockCoordinates.Exit(finding, frequency, start, start.AddTicks(-1), resolution),
                ClockCoordinates.Exit(finding, frequency, start, HostSpecimen.Now.AddTicks(1), resolution),
                ClockCoordinates.Exit(finding, frequency, start, exit, TimeSpan.Zero),
                ClockCoordinates.Exit(new RawClock(HostSpecimen.Now, 777, HostSpecimen.Now.AddTicks(-1), HostSpecimen.Domain), frequency, start, exit, resolution),
            };
            foreach (ObservationTime time in unrelated)
            {
                Assert.Equal(Disposition.Unavailable, time.UtcDisposition);
                Assert.False(time.SourceKnown);
                Assert.Equal(777, time.ReceiptTick);
            }
        }
    }
}
