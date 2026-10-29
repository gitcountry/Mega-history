// ◆ Box cases for ExecutionRead through the public box factory over real storage: controlled box evidence with the
//   scripted write authority, not the M1 join.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionReadBoxTest : IDisposable
    {
        private readonly MaintainsExecutionRecordSetup _setup = new MaintainsExecutionRecordSetup();
        private readonly ITestOutputHelper _output;

        public ExecutionReadBoxTest(ITestOutputHelper output) { _output = output; }

        public void Dispose() { _setup.Dispose(); }

        // [Constraint] characterization of one publicly admitted near-bound row, not a browser-generated payload,
        //   universal memory certificate or shipping profile. All nested fields belong to the same frozen command.
        //   The narrower experimental allowance is reported independently; the wider fixture must finish complete
        //   selections under one real ten-second cut. Process/domain counters include harness and transient overlap;
        //   no forced GC, profiler or quiet-machine assumption makes them an object-size oracle.
        [Fact]
        public void PublicNearBoundCommand_ProgressesWithinOneOriginalCut_WithMeasuredFixtureAdmission()
        {
            AppDomain.MonitoringIsEnabled = true;
            long began = Stopwatch.GetTimestamp();
            Measure("before", began);
            const int fields = 4185000;
            var values = ImmutableArray.Create(new string[fields]);
            var meaning = new ProtectedCommandMeaning("near-bound", 1, CommandIntent.Navigate, "navigate",
                "target\uD800\0\uDC00", "group", "s1", ValueDigest.Of(values), WaitIntent.NotAWait, "page", values,
                null, TimeSpan.FromSeconds(10), "fixture", BrowserReadSelection.None);
            ExecutionRecordOffer producer = ExecutionRecordBox.Create(MaintainsExecutionRecordSetup.Options(_setup.Root,
                TimeProvider.System, 64L * 1024 * 1024, 160L * 1024 * 1024), _setup.Authority);
            ExecutionBinding binding = producer.Activation.BindInvocation("near-bound");
            WriterGrant grant = _setup.Grant(binding, 2, GrantPurpose.Live);
            MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(10)); }
            ActivateResult activation = producer.Activation.Activate(ExecutionRecordSpecimen.Activation(grant,
                "near-bound", Cut()), CancellationToken.None);
            _output.WriteLine("publicActivate={0}; refusal={1}; wideWriterScratchBytes=167772160", activation.Status, activation.Refusal);
            Assert.Equal(ActivateStatus.Accepted, activation.Status);
            AdmitResult admitted = producer.History.AdmitCommand(new AdmitRequest(grant, meaning,
                ExecutionRecordSpecimen.Time(2000), Cut()), CancellationToken.None);
            _output.WriteLine("publicAdmit={0}; refusal={1}", admitted.Status, admitted.Refusal);
            Assert.Equal(AdmitStatus.Accepted, admitted.Status);
            Measure("admitted", began);
            CommandReference reference = admitted.Admission.Reference;
            IssueResult issued = producer.Effects.AuthorizeEffect(new IssueRequest(grant, reference, "attempt",
                EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), Cut()), CancellationToken.None);
            Assert.Equal(IssueStatus.FreshIssued, issued.Status);
            Assert.Equal(ResultStatus.Accepted, producer.History.RecordCommandResult(new ResultRequest(grant, reference,
                "attempt", ExecutionRecordSpecimen.Result(ObjectiveResultKind.Succeeded, 3000, "result\uD800\0\uDC00"), Cut()), CancellationToken.None).Status);
            long logBytes = _setup.HistoryLogBytes();
            Assert.InRange(logBytes, 3L * fields, 32L * 1024 * 1024);
            Measure("committed", began);
            _output.WriteLine("cardinality={0}; committedEncodedBytes={1}; encodedBodyLimit=4194304; declaredDecodedLimit=67108864; narrowRetained=33554432; wideRetained=67108864", fields, logBytes);

            IExecutionRead narrow = ExecutionRecordBox.Create(MaintainsExecutionRecordSetup.Options(_setup.Root,
                TimeProvider.System), _setup.Authority).Read;
            ReadExecutionResult narrowAnswer = ReadMeasured(narrow, binding, ExecutionReadSelection.ForCommandReference(reference), null, Cut());
            _output.WriteLine("narrowActual={0}; unavailable={1}; refusal={2}", narrowAnswer.Status, narrowAnswer.Unavailable, narrowAnswer.Refusal);
            // [Constraint] capacity is observed here, never relabelled as complete compatibility. A future smaller
            //   representation may fit; if it does, it must preserve the same full admitted row.
            if (narrowAnswer.Status == ReadExecutionStatus.Ready) AssertNearBoundRow(narrowAnswer, reference, fields, meaning);
            else
            {
                Assert.Equal(ReadExecutionStatus.Unavailable, narrowAnswer.Status);
                Assert.Equal(ReadUnavailableReason.ReaderCapacity, narrowAnswer.Unavailable);
            }
            Measure("narrow-returned", began);

            IExecutionRead reopened = ExecutionRecordBox.Create(MaintainsExecutionRecordSetup.Options(_setup.Root,
                TimeProvider.System, 64L * 1024 * 1024, 160L * 1024 * 1024), _setup.Authority).Read;
            MonotonicCut original = Cut();
            ReadExecutionResult header = ReadMeasured(reopened, binding, ExecutionReadSelection.ForSummary(), null, original);
            Assert.Equal(ReadExecutionStatus.Ready, header.Status);
            Assert.Equal(1, header.Page.Summary.DistinctCommandCount);
            Assert.Equal(reference.Sequence, header.Page.Summary.CommandHighWater);
            ReadExecutionResult exact = ReadMeasured(reopened, binding, ExecutionReadSelection.ForCommandReference(reference), header.Page.Pin, original);
            Measure("wide-query-returned-before-oracle", began);
            AssertNearBoundRow(exact, reference, fields, meaning);
            Measure("wide-complete", began);
            Dictionary<string, string> child = RecordReadChildSetup.Measure(_setup.RootPath, "near-bound", reference.Sequence);
            Assert.NotNull(child);
            foreach (KeyValuePair<string, string> reading in child) _output.WriteLine("read-child {0}={1}", reading.Key, reading.Value);
            Assert.Equal("True", child["launch.normal"]);
            Assert.Equal("0", child["launch.exitCode"]);
            Assert.Equal(child["launch.pid"], child["before.pid"]);
            Assert.Equal(child["launch.birthUtcTicks"], child["before.birthUtcTicks"]);
            Assert.Equal("Ready", child["summary.status"]);
            Assert.Equal("Ready", child["exact.status"]);
            Assert.Equal(header.Page.Pin.TailDigest, child["pin.tailDigest"]);
            Assert.Equal(reference.AdmissionId, child["command.admissionId"]);
            Assert.Equal(reference.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture), child["command.sequence"]);
            Assert.Equal(fields.ToString(System.Globalization.CultureInfo.InvariantCulture), child["command.fields"]);
            Assert.Equal("-1", child["command.firstNonNull"]);
            Assert.Equal("True", child["command.rawFidelity"]);
            Assert.Equal(0, _setup.Authority.Held);
        }

        private static void AssertNearBoundRow(ReadExecutionResult answer, CommandReference reference, int fields,
            ProtectedCommandMeaning meaning)
        {
            Assert.Equal(ReadExecutionStatus.Ready, answer.Status);
            Assert.Equal(ExecutionPageEnd.Complete, answer.Page.Commands.End);
            CommandFact row = Assert.Single(answer.Page.Commands.Items);
            Assert.Equal(reference.AdmissionId, row.Admission.Reference.AdmissionId);
            Assert.Equal(reference.Sequence, row.Admission.Reference.Sequence);
            Assert.Equal(CommandStage.Completed, row.Stage);
            Assert.Equal("attempt", row.Issuance.AttemptId);
            Assert.Equal(meaning.OriginalTarget, row.Admission.Meaning.OriginalTarget);
            Assert.Equal(fields, row.Admission.Meaning.OriginalFields.Length);
            Assert.All(row.Admission.Meaning.OriginalFields, value => Assert.Null(value));
            Assert.Equal(ObjectiveResultKind.Succeeded, row.Result.Kind);
            Assert.Equal("result\uD800\0\uDC00", row.Result.Observations.ProviderCode);
        }

        private ReadExecutionResult ReadMeasured(IExecutionRead reader, ExecutionBinding binding,
            ExecutionReadSelection selection, ExecutionHistoryPin pin, MonotonicCut original)
        {
            ExecutionReadCursor cursor = null;
            long completed = -1, offset = -1;
            try
            {
                for (int step = 0; step < 256; step++)
                {
                    ReadExecutionResult answer = reader.ReadExecution(new ReadExecutionRequest(binding,
                        new ExecutionReadExpectation(pin, 0, ""), selection, new ExecutionReadPageBudget(128, 4L * 1024 * 1024),
                        new ExecutionReadWorkBudget(1024 * 1024, 64), cursor, original), CancellationToken.None);
                    if (answer.Status != ReadExecutionStatus.Scanning)
                    {
                        _output.WriteLine("selection={0}; calls={1}; actual={2}; completedPasses={3}; offset={4}", selection.Kind, step + 1, answer.Status, completed, offset);
                        return answer;
                    }
                    ExecutionReadProgress progress = answer.Progress;
                    Assert.True(progress.CompletedPasses > completed || progress.CompletedPasses == completed && progress.NextOffset > offset);
                    completed = progress.CompletedPasses; offset = progress.NextOffset; cursor = progress.Continuation;
                }
                throw new InvalidOperationException("near-bound read exceeded its controlled scan watchdog");
            }
            finally { reader.ReleaseRead(cursor); }
        }

        private void Measure(string stage, long began)
        {
            using (Process process = Process.GetCurrentProcess())
            {
                process.Refresh();
                _output.WriteLine("stage={0}; is64Bit={1}; allocatedDomainBytes={2}; privateBytes={3}; peakPagefileBytes={4}; workingSetBytes={5}; processCpuTicks={6}; wallTicks={7}; stopwatchFrequency={8}; sharedMachine=true",
                    stage, Environment.Is64BitProcess, AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize,
                    process.PrivateMemorySize64, process.PeakPagedMemorySize64, process.WorkingSet64,
                    process.TotalProcessorTime.Ticks, Stopwatch.GetTimestamp() - began, Stopwatch.Frequency);
                _output.WriteLine("stage={0}; gcHeapEstimateBytes={1}; collectionsGen0={2}; collectionsGen1={3}; collectionsGen2={4}; forcedGc=false",
                    stage, GC.GetTotalMemory(false), GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
            }
        }

        // [Constraint] one settled revision survives reconstruction; pins the record cannot satisfy answer
        //   Unavailable(ExpectedRecordMissing), never an invented or older record; an unknown binding is Absent.
        [Fact]
        public void ReadExecution_ReturnsSettledRevision_AfterReconstruction_AndHonoursPins()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(_setup.Grant(binding, 2, GrantPurpose.Live), "inv-1", _setup.Cut()), CancellationToken.None).Status);
            IExecutionRead fresh = _setup.Compose().Read;
            ReadExecutionResult found = _setup.Read(fresh, binding, ExecutionReadSelection.ForSummary(), 1);
            Assert.Equal(ReadExecutionStatus.Ready, found.Status);
            Assert.Equal(1, found.Page.Pin.Revision);
            Assert.Equal(0, found.Page.Summary.DistinctCommandCount);
            Assert.Null(found.Page.Summary.Terminal);
            Assert.Null(found.Page.Summary.RecordingClosure);
            ReadExecutionResult ahead = _setup.Read(fresh, binding, ExecutionReadSelection.ForSummary(), 2);
            Assert.Equal(ReadExecutionStatus.Unavailable, ahead.Status);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, ahead.Unavailable);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, _setup.Read(fresh, binding, ExecutionReadSelection.ForSummary(), 1, "terminal-x").Unavailable);
            Assert.Equal(ReadExecutionStatus.ExecutionAbsent, _setup.Read(fresh, offer.Activation.BindInvocation("inv-2"), ExecutionReadSelection.ForSummary()).Status);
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
            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForCommands());
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            Assert.Equal(1, read.Page.Commands.Items[0].Admission.Reference.Sequence);
            Assert.Equal(2, read.Page.Commands.Items[1].Admission.Reference.Sequence);
        }
    }
}
