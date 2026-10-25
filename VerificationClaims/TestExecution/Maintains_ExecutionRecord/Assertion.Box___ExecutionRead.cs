// ◆ Box cases for ExecutionRead through the public box factory over real storage: controlled box evidence with the
//   scripted write authority, not the M1 join.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionReadBoxTest : IDisposable
    {
        private readonly MaintainsExecutionRecordSetup _setup = new MaintainsExecutionRecordSetup();

        public void Dispose() { _setup.Dispose(); }

        // [Constraint] one settled revision survives reconstruction; pins the record cannot satisfy answer
        //   Unavailable(ExpectedRecordMissing), never an invented or older record; an unknown binding is Absent.
        [Fact]
        public void ReadExecution_ReturnsSettledRevision_AfterReconstruction_AndHonoursPins()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(_setup.Grant(binding, 2, GrantPurpose.Live), "inv-1", _setup.Cut()), CancellationToken.None).Status);
            IExecutionRead fresh = _setup.Compose().Read;
            ReadExecutionResult found = fresh.ReadExecution(new ReadExecutionRequest(binding, 1, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, found.Status);
            Assert.Equal(1, found.Snapshot.Revision);
            Assert.Empty(found.Snapshot.Commands);
            Assert.Null(found.Snapshot.Terminal);
            Assert.Null(found.Snapshot.RecordingClosure);
            ReadExecutionResult ahead = fresh.ReadExecution(new ReadExecutionRequest(binding, 2, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Unavailable, ahead.Status);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, ahead.Unavailable);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, fresh.ReadExecution(new ReadExecutionRequest(binding, 1, "terminal-x", _setup.Cut()), CancellationToken.None).Unavailable);
            Assert.Equal(ReadExecutionStatus.Absent, fresh.ReadExecution(new ReadExecutionRequest(offer.Activation.BindInvocation("inv-2"), 0, "", _setup.Cut()), CancellationToken.None).Status);
        }

        // [Constraint] a stored record keeps its producing clock coordinates in another process: a child process reads
        //   the activation's deadline (tick and domain) and two commands' Started observations exactly as written, each
        //   in its original domain (literal fixture domains). Two Started observations of different domains with
        //   overlapping UTC are Unordered by time (the same coordinates in one domain order by ticks), and the record
        //   still orders them by sequence. Representative of stored observations only; frame and video selection is not
        //   exercised here.
        [Fact]
        public void ReadExecution_InAnotherProcess_KeepsTheStoredClockCoordinates_AndTheirOriginalDomains()
        {
            const string first = "mega-clock-6f1d0c4e2b8a4f7d9e3c5a1b7d2f8e40", second = "mega-clock-0a9b8c7d6e5f40312a3b4c5d6e7f8091";
            var utcBefore = new DateTimeOffset(2026, 10, 25, 4, 0, 0, TimeSpan.Zero);
            var utcAfter = utcBefore.AddSeconds(5);
            var startedA = new ObservationTime(first, true, 5000000, 5000010, Disposition.Observed, utcBefore, utcAfter, TimeShape.Point, TimeSpan.FromTicks(1));
            var startedB = new ObservationTime(second, true, 9000000, 9000010, Disposition.Observed, utcBefore.AddSeconds(1), utcAfter.AddSeconds(1), TimeShape.Point, TimeSpan.FromTicks(1));

            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-clock");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            var deadline = new DeadlineCoordinates(123456789, first, TimeSpan.FromMinutes(20));
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant, "inv-clock", _setup.Cut(), deadline), CancellationToken.None).Status);
            Assert.Equal(AdmitStatus.Accepted, offer.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-1", 3), startedA, _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(AdmitStatus.Accepted, offer.History.AdmitCommand(new AdmitRequest(grant, ExecutionRecordSpecimen.Navigate("line-2", 4), startedB, _setup.Cut()), CancellationToken.None).Status);

            Dictionary<string, string> child = RecordReadChildSetup.Run(_setup.RootPath, "inv-clock");
            Assert.NotNull(child);
            Assert.Equal("123456789", child["deadline.tick"]);
            Assert.Equal(first, child["deadline.domain"]);
            Assert.Equal(first, child["command.1.domain"]);
            Assert.Equal("5000000", child["command.1.source"]);
            Assert.Equal("5000010", child["command.1.receipt"]);
            Assert.Equal(utcBefore.UtcTicks + "," + utcAfter.UtcTicks, child["command.1.utc"]);
            Assert.Equal(second, child["command.2.domain"]);
            Assert.Equal("9000000", child["command.2.source"]);

            Assert.Equal(OccurrenceOrder.Unordered, ObservedOrder.Compare(startedA, startedB));
            var sameDomainB = new ObservationTime(first, true, startedB.SourceTick, startedB.ReceiptTick, startedB.UtcDisposition, startedB.UtcBefore, startedB.UtcAfter, startedB.Shape, startedB.Precision);
            Assert.Equal(OccurrenceOrder.Before, ObservedOrder.Compare(startedA, sameDomainB));
            ReadExecutionResult read = _setup.Compose().Read.ReadExecution(new ReadExecutionRequest(binding, 0, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(1, read.Snapshot.Commands[0].Admission.Reference.Sequence);
            Assert.Equal(2, read.Snapshot.Commands[1].Admission.Reference.Sequence);
        }
    }
}
