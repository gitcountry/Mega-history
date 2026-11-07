//◆ Tests capture promises and session observations through the public Box boundary.
//◆ Best-known arts: public contract testing; independent interval oracle; field-by-field readback.
//◇ Minimal sufficiency: Canonical windows need no duplicate frame catalog or batch platform.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts
{
    public sealed class CaptureFactsTest
    {
        //◆ Preserve exact promised frame metadata and uncertain retry; Capture proves actual flush and containment.
        [Fact]
        public void RecordWindow_PreservesTheAcceptedFramePromiseAndExactProvenance()
        {
            using (var arrangement = new BoxArrangement("record-window"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);

                WindowFact baseline = Window(arrangement, "win-1");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Capture.RecordWindow(baseline, arrangement.Cut(), CancellationToken.None).Status);

                WindowFact read = ReadEvidence(arrangement, offer, arrangement.Binding)
                    .Single(f => f.Kind == EvidenceFactKind.Window && f.Window.WindowId == "win-1").Window;
                AssertWindow(baseline, read);

                //◇ An independently rebuilt retry, not the same instance, so Existing cannot rest on reference
                //◇ identity.
                WindowFact retry = Window(arrangement, "win-1");
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Capture.RecordWindow(retry, arrangement.Cut(), CancellationToken.None).Status);

                //◆ A command named for a foreign execution is refused, never attributed by convenience.
                FactWriteAnswer foreign = offer.Capture.RecordWindow(Window(arrangement, "win-1",
                    commandExecutionId: "other-execution"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreign.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreign.Fault);

                var mutations = new List<KeyValuePair<string, WindowFact>>
                {
                    new KeyValuePair<string, WindowFact>("ProfileDigest",
                        Window(arrangement, "win-1", profileDigest: "profile-2")),
                    new KeyValuePair<string, WindowFact>("Clamped", Window(arrangement, "win-1", clamped: true)),
                    new KeyValuePair<string, WindowFact>("Frames.Sequence",
                        Window(arrangement, "win-1", frameSequence: 9L)),
                    new KeyValuePair<string, WindowFact>("Missing.Reason",
                        Window(arrangement, "win-1", missingReason: "changed")),
                    new KeyValuePair<string, WindowFact>("LifecycleFactIdentity",
                        Window(arrangement, "win-1", lifecycleFactIdentity: "life-x")),
                };
                foreach (KeyValuePair<string, WindowFact> mutation in mutations)
                {
                    FactWriteAnswer answer = offer.Capture.RecordWindow(mutation.Value, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.True(FactWriteStatus.Conflict == answer.Status,
                        mutation.Key + " expected Conflict but was " + answer.Status);
                }
            }
        }

        //◆ Include null/gap distinctions and boundary process identity; do not infer resource attribution.
        [Fact]
        public void RecordSample_PreservesCpuMemoryProcessAndMissingReadingFacts()
        {
            using (var arrangement = new BoxArrangement("record-sample"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);

                ResourceSample baseline = Sample(arrangement, "tick-1");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Capture.RecordSample(baseline, arrangement.Cut(), CancellationToken.None).Status);

                ResourceSample read = ReadEvidence(arrangement, offer, arrangement.Binding)
                    .Single(f => f.Kind == EvidenceFactKind.ResourceSample && f.ResourceSample.TickId == "tick-1")
                    .ResourceSample;
                AssertSample(baseline, read);

                ResourceSample retry = Sample(arrangement, "tick-1");
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Capture.RecordSample(retry, arrangement.Cut(), CancellationToken.None).Status);

                var mutations = new List<KeyValuePair<string, ResourceSample>>
                {
                    new KeyValuePair<string, ResourceSample>("CpuPercent",
                        Sample(arrangement, "tick-1", cpuPercent: 99.9)),
                    new KeyValuePair<string, ResourceSample>("MemoryAvailableBytes.Disposition",
                        Sample(arrangement, "tick-1", memoryAvailableDisposition: Disposition.Unavailable)),
                    new KeyValuePair<string, ResourceSample>("MemoryAvailableBytes.Value",
                        Sample(arrangement, "tick-1", memoryAvailable: 2000000L)),
                };
                foreach (KeyValuePair<string, ResourceSample> mutation in mutations)
                {
                    FactWriteAnswer answer = offer.Capture.RecordSample(mutation.Value, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.True(FactWriteStatus.Conflict == answer.Status,
                        mutation.Key + " expected Conflict but was " + answer.Status);
                }
            }
        }

        //◆ A gap remains distinguishable from an observed empty interval or a qualified artifact.
        [Fact]
        public void RecordGap_PreservesDeclaredCoverageLossWithoutFalseVideoSuccess()
        {
            using (var arrangement = new BoxArrangement("record-gap"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);

                GapFact baseline = Gap(arrangement, "gap-1");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Capture.RecordGap(baseline, arrangement.Cut(), CancellationToken.None).Status);

                //◇ The accepted fact is the Gap family alone; it is never read back as a Window, Still or Artifact.
                RecordedEvidence recorded = ReadEvidence(arrangement, offer, arrangement.Binding)
                    .Single(f => f.Kind == EvidenceFactKind.Gap && f.Gap.Identity == "gap-1");
                Assert.Equal(EvidenceFactKind.Gap, recorded.Kind);
                Assert.Null(recorded.Job);
                Assert.Null(recorded.Artifact);
                AssertGap(baseline, recorded.Gap);

                GapFact retry = Gap(arrangement, "gap-1");
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Capture.RecordGap(retry, arrangement.Cut(), CancellationToken.None).Status);

                FactWriteAnswer foreign = offer.Capture.RecordGap(
                    Gap(arrangement, "gap-1", commandExecutionId: "other-execution"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreign.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreign.Fault);

                FactWriteAnswer changedKind = offer.Capture.RecordGap(Gap(arrangement, "gap-1",
                    kind: GapKind.Unknown), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, changedKind.Status);
            }
        }

        //◆ A gap whose origin is outside the declared set would encode a code no reader can decode back into a
        //◆ source, so this boundary refuses it rather than writing it or quietly dropping it to unestablished. An
        //◆ absent origin is a different thing entirely: it is the row's own honest statement that its source was
        //◆ never established, and it stays writable and durable, which is what keeps a disclosure of a refusal
        //◆ recordable instead of refusable in turn.
        //◇ The two cases differ in that one argument alone, so a guard that outlawed uncertainty along with the
        //◇ invalid value, or admitted both, would show here.
        [Fact]
        public void RecordGap_RefusesAnOriginOutsideTheDeclaredSet_AndKeepsAnUnestablishedOneWritable()
        {
            using (var arrangement = new BoxArrangement("record-gap-origin"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);

                GapFact outside = Gap(arrangement, "gap-outside", origin: (EvidenceSourceKind)99);
                FactWriteAnswer refused = offer.Capture.RecordGap(outside, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.Invalid, refused.Fault);

                GapFact unestablished = Gap(arrangement, "gap-unestablished", origin: null);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Capture.RecordGap(unestablished, arrangement.Cut(), CancellationToken.None).Status);

                //◇ Read back at its own locator: the unestablished origin is durable and is not a stated source.
                RecordedEvidence[] rows = ReadEvidence(arrangement, offer, arrangement.Binding)
                    .Where(f => f.Kind == EvidenceFactKind.Gap).ToArray();
                Assert.Single(rows);
                Assert.Equal("gap-unestablished", rows[0].Gap.Identity);
                Assert.Null(rows[0].Gap.Origin);
            }
        }

        //◆ No job formation before capture closes; inconsistent second closure is a conflict.
        [Fact]
        public void CloseCapture_LatchesItsFinalBoundaryAndConvergesExactRetry()
        {
            using (var arrangement = new BoxArrangement("close-capture"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                offer.Capture.RecordWindow(Window(arrangement, "win-1"), arrangement.Cut(), CancellationToken.None);
                offer.Capture.RecordStill(Still(arrangement, "still-1"), arrangement.Cut(), CancellationToken.None);
                offer.Capture.RecordGap(Gap(arrangement, "gap-1"), arrangement.Cut(), CancellationToken.None);

                //◆ A closure naming an identity this record never recorded is refused rather than sealed over.
                FactWriteAnswer unresolved = offer.Capture.CloseCapture(Closure(arrangement, "close-missing",
                    windowIds: ImmutableArray.Create("win-bogus")), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unresolved.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, unresolved.Fault);

                CaptureClosure baseline = Closure(arrangement, "close-1",
                    stillIds: ImmutableArray.Create("still-1"), gapIds: ImmutableArray.Create("gap-1"));
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Capture.CloseCapture(baseline, arrangement.Cut(), CancellationToken.None).Status);

                CaptureClosure retry = Closure(arrangement, "close-1",
                    stillIds: ImmutableArray.Create("still-1"), gapIds: ImmutableArray.Create("gap-1"));
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Capture.CloseCapture(retry, arrangement.Cut(), CancellationToken.None).Status);

                FactWriteAnswer differing = offer.Capture.CloseCapture(
                    Closure(arrangement, "close-1", reason: CaptureClosureReason.Deadline,
                        stillIds: ImmutableArray.Create("still-1"), gapIds: ImmutableArray.Create("gap-1")),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, differing.Status);

                //◆ Window and Still are sealed by the accepted closure; the resource/gap family stays writable.
                FactWriteAnswer sealedWindow = offer.Capture.RecordWindow(Window(arrangement, "win-after"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, sealedWindow.Status);
                Assert.Equal(RecordFault.Closed, sealedWindow.Fault);
                FactWriteAnswer sealedStill = offer.Capture.RecordStill(Still(arrangement, "still-after"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, sealedStill.Status);
                Assert.Equal(RecordFault.Closed, sealedStill.Fault);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Capture.RecordGap(Gap(arrangement, "gap-after"), arrangement.Cut(), CancellationToken.None)
                        .Status);
            }
        }

        //◆ Record preserves the supplied job; actual500-unit union and unique membership belong to Capture/Worker.
        [Fact]
        public void DefineRecoveredJob_PreservesCanonicalClosedWindowIdsWithoutASecondFrameCatalog()
        {
            using (var arrangement = new BoxArrangement("define-job"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                offer.Capture.RecordWindow(Window(arrangement, "win-1"), arrangement.Cut(), CancellationToken.None);
                offer.Capture.RecordWindow(Window(arrangement, "win-2"), arrangement.Cut(), CancellationToken.None);

                offer = OpenRecovery(arrangement, offer);
                //◆ No job formation before capture closes.
                FactWriteAnswer early = offer.Work.DefineRecoveredJob(Job(arrangement, "job-1",
                    ImmutableArray.Create("win-1", "win-2")), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, early.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, early.Fault);

                Assert.Equal(FactWriteStatus.Committed, offer.Work.CloseRecoveredCapture(
                    Closure(arrangement, "close-1", windowIds: ImmutableArray.Create("win-1", "win-2")),
                    arrangement.Cut(), CancellationToken.None).Status);

                VideoJob baseline = Job(arrangement, "job-1", ImmutableArray.Create("win-1", "win-2"));
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.DefineRecoveredJob(baseline, arrangement.Cut(), CancellationToken.None).Status);

                VideoJob read = ReadEvidence(arrangement, offer, arrangement.Binding)
                    .Single(f => f.Kind == EvidenceFactKind.Job && f.Job.JobId == "job-1").Job;
                Assert.Equal<string>(baseline.WindowIds, read.WindowIds);

                //◆ No invented membership: a window this record never closed cannot be unioned by naming it.
                FactWriteAnswer unresolved = offer.Work.DefineRecoveredJob(
                    Job(arrangement, "job-2", ImmutableArray.Create("win-bogus")), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unresolved.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, unresolved.Fault);

                FactWriteAnswer empty = offer.Work.DefineRecoveredJob(
                    new VideoJob("job-3", "profile-1", "clock-1", 1L, 2L, ImmutableArray<string>.Empty),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, empty.Status);
                Assert.Equal(RecordFault.Invalid, empty.Fault);
            }
        }

        //◆ Compare independently authored job fields; cross-execution media separation belongs to Capture/Product.
        [Fact]
        public void DefineRecoveredJob_PreservesProfileClockExtentAndWindowOrderAcrossReadback()
        {
            using (var arrangement = new BoxArrangement("define-job-fields"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                offer.Capture.RecordWindow(Window(arrangement, "win-1"), arrangement.Cut(), CancellationToken.None);
                offer.Capture.RecordWindow(Window(arrangement, "win-2"), arrangement.Cut(), CancellationToken.None);
                offer.Capture.CloseCapture(Closure(arrangement, "close-1",
                    windowIds: ImmutableArray.Create("win-1", "win-2")), arrangement.Cut(), CancellationToken.None);

                offer = OpenRecovery(arrangement, offer);
                //◇ Window order is the producer's own union order, deliberately not win-1-first.
                VideoJob baseline = new VideoJob("job-X", "profile-A", "clock-A", 100L, 200L,
                    ImmutableArray.Create("win-2", "win-1"));
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Work.DefineRecoveredJob(baseline, arrangement.Cut(), CancellationToken.None).Status);

                VideoJob read = ReadEvidence(arrangement, offer, arrangement.Binding)
                    .Single(f => f.Kind == EvidenceFactKind.Job && f.Job.JobId == "job-X").Job;
                Assert.Equal("profile-A", read.ProfileDigest);
                Assert.Equal("clock-A", read.ClockDomain);
                Assert.Equal(100L, read.FirstTick);
                Assert.Equal(200L, read.LastTick);
                Assert.Equal<string>(ImmutableArray.Create("win-2", "win-1"), read.WindowIds);

                var mutations = new List<KeyValuePair<string, VideoJob>>
                {
                    new KeyValuePair<string, VideoJob>("ProfileDigest",
                        new VideoJob("job-X", "profile-B", "clock-A", 100L, 200L,
                            ImmutableArray.Create("win-2", "win-1"))),
                    new KeyValuePair<string, VideoJob>("ClockDomain",
                        new VideoJob("job-X", "profile-A", "clock-B", 100L, 200L,
                            ImmutableArray.Create("win-2", "win-1"))),
                    new KeyValuePair<string, VideoJob>("FirstTick",
                        new VideoJob("job-X", "profile-A", "clock-A", 101L, 200L,
                            ImmutableArray.Create("win-2", "win-1"))),
                    new KeyValuePair<string, VideoJob>("LastTick",
                        new VideoJob("job-X", "profile-A", "clock-A", 100L, 201L,
                            ImmutableArray.Create("win-2", "win-1"))),
                    new KeyValuePair<string, VideoJob>("WindowIds.Order",
                        new VideoJob("job-X", "profile-A", "clock-A", 100L, 200L,
                            ImmutableArray.Create("win-1", "win-2"))),
                };
                foreach (KeyValuePair<string, VideoJob> mutation in mutations)
                {
                    FactWriteAnswer answer = offer.Work.DefineRecoveredJob(mutation.Value, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.True(FactWriteStatus.Conflict == answer.Status,
                        mutation.Key + " expected Conflict but was " + answer.Status);
                }
            }
        }

        //◆ Reopen actual accepted facts; the same JobId/meaning converges and a changed definition conflicts.
        [Fact]
        public void DefineRecoveredJob_ConvergesAfterLostReplyWithoutDuplicatingQueuedWork()
        {
            using (var arrangement = new BoxArrangement("define-job-retry"))
            {
                ExecutionFactsOffer first = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, first.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                first.Capture.RecordWindow(Window(arrangement, "win-1"), arrangement.Cut(), CancellationToken.None);
                first.Capture.CloseCapture(Closure(arrangement, "close-1",
                    windowIds: ImmutableArray.Create("win-1")), arrangement.Cut(), CancellationToken.None);
                first = OpenRecovery(arrangement, first);
                VideoJob baseline = Job(arrangement, "job-Y", ImmutableArray.Create("win-1"));
                Assert.Equal(FactWriteStatus.Committed,
                    first.Work.DefineRecoveredJob(baseline, arrangement.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer closed = first.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                //◇ A fresh course over the same root stands in for a lost reply: the caller retries against a
                //◇  reopened writer rather than the one that actually accepted the row.
                ExecutionFactsOffer second = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, second.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Recovery, arrangement.Cut(), CancellationToken.None).Status);
                VideoJob retry = Job(arrangement, "job-Y", ImmutableArray.Create("win-1"));
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    second.Work.DefineRecoveredJob(retry, arrangement.Cut(), CancellationToken.None).Status);

                ImmutableArray<RecordedEvidence> facts = ReadEvidence(arrangement, second, arrangement.Binding);
                Assert.Equal(1, facts.Count(f => f.Kind == EvidenceFactKind.Job && f.Job.JobId == "job-Y"));

                FactWriteAnswer changed = second.Work.DefineRecoveredJob(
                    new VideoJob("job-Y", "profile-2", "clock-1", 10L, 20L, ImmutableArray.Create("win-1")),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, changed.Status);
            }
        }

        private static ExecutionFactsOffer OpenRecovery(BoxArrangement arrangement, ExecutionFactsOffer live)
        {
            RecordCloseAnswer closed = live.Control.Close(arrangement.Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            ExecutionFactsOffer recovery = arrangement.Offer();
            Assert.Equal(RecordOpenStatus.Opened, recovery.Control.Open(arrangement.Binding,
                RecordOpenPurpose.Recovery, arrangement.Cut(), CancellationToken.None).Status);
            return recovery;
        }

        //◆ Record preserves retained intent; Worker proves actual bytes survive completed-video cleanup.
        [Fact]
        public void RecordStill_PreservesRetainedDispositionAcrossRetryAndReadback()
        {
            using (var arrangement = new BoxArrangement("record-still"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);

                StillFact baseline = Still(arrangement, "still-1");
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Capture.RecordStill(baseline, arrangement.Cut(), CancellationToken.None).Status);

                StillFact read = ReadEvidence(arrangement, offer, arrangement.Binding)
                    .Single(f => f.Kind == EvidenceFactKind.Still && f.Still.StillId == "still-1").Still;
                AssertStill(baseline, read);

                StillFact retry = Still(arrangement, "still-1");
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Capture.RecordStill(retry, arrangement.Cut(), CancellationToken.None).Status);

                FactWriteAnswer foreign = offer.Capture.RecordStill(
                    Still(arrangement, "still-1", commandExecutionId: "other-execution"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreign.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreign.Fault);

                FactWriteAnswer changedFrame = offer.Capture.RecordStill(
                    Still(arrangement, "still-1", frameSequence: 7L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, changedFrame.Status);
            }
        }

        //◆ Preserve exact observed execution/session/receipt-time coverage; never attribute a command to it.
        //◇ Surviving home of the CommandFacts SessionDiagnostics stub (owed since mi31-record-command237),
        //◇ proving IRecordCapture.RecordSessionDiagnostics per ROOT-SESSION-DIAGNOSTICS-BACKEND18.md.
        [Fact]
        public void RecordSessionDiagnostics_PreservesUnknownActivityAndExactSessionWithoutCommandAttribution()
        {
            using (var arrangement = new BoxArrangement("session-diagnostics"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);

                //◆ A reading with a real session and real cumulative execution-wide totals, never this batch's own.
                UnassignedDiagnostics baseline = Diagnostics(arrangement, "diag-1",
                    new ObservedSession("session-1", 1), 1200L, 30L, 4096L, true, 4);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Capture.RecordSessionDiagnostics(baseline, arrangement.Cut(), CancellationToken.None)
                        .Status);

                UnassignedDiagnostics read = ReadEvidence(arrangement, offer, arrangement.Binding)
                    .Single(f => f.Kind == EvidenceFactKind.SessionDiagnostics
                        && f.SessionDiagnostics.Identity == "diag-1").SessionDiagnostics;
                Assert.Equal(baseline.Session.SessionId, read.Session.SessionId);
                Assert.Equal(baseline.Received, read.Received);
                Assert.Equal(baseline.Dropped, read.Dropped);
                Assert.Equal(baseline.DroppedBytes, read.DroppedBytes);
                Assert.Equal(baseline.CountsExact, read.CountsExact);
                Assert.Equal(baseline.CallbacksActing, read.CallbacksActing);

                //◇ A null Session and zero events is still a real, durable reading, never an unestablished
                //◇  placeholder: the five cumulative fields still report their own exact, zero, totals.
                UnassignedDiagnostics empty = Diagnostics(arrangement, "diag-2", null, 0L, 0L, 0L, true, 0);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Capture.RecordSessionDiagnostics(empty, arrangement.Cut(), CancellationToken.None)
                        .Status);
                UnassignedDiagnostics emptyRead = ReadEvidence(arrangement, offer, arrangement.Binding)
                    .Single(f => f.Kind == EvidenceFactKind.SessionDiagnostics
                        && f.SessionDiagnostics.Identity == "diag-2").SessionDiagnostics;
                Assert.Null(emptyRead.Session);
                Assert.Equal(0L, emptyRead.Received);
                Assert.True(emptyRead.CountsExact);

                //◇ An independently rebuilt retry, not the same instance, so Existing cannot rest on reference
                //◇  identity.
                UnassignedDiagnostics retry = Diagnostics(arrangement, "diag-1", new ObservedSession("session-1", 1),
                    1200L, 30L, 4096L, true, 4);
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Capture.RecordSessionDiagnostics(retry, arrangement.Cut(), CancellationToken.None)
                        .Status);

                //◆ A changed cumulative count under the same identity conflicts rather than overwriting a total.
                FactWriteAnswer changed = offer.Capture.RecordSessionDiagnostics(
                    Diagnostics(arrangement, "diag-1", new ObservedSession("session-1", 1), 1300L, 30L, 4096L, true,
                        4), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, changed.Status);
            }
        }

        private static UnassignedDiagnostics Diagnostics(BoxArrangement arrangement, string identity,
            ObservedSession session, long received, long dropped, long droppedBytes, bool countsExact,
            int callbacksActing)
        {
            return new UnassignedDiagnostics(identity, session, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.Observed, received, dropped, droppedBytes, countsExact, callbacksActing,
                arrangement.Observed(900000L));
        }

        private static WindowFact Window(BoxArrangement arrangement, string windowId,
            string profileDigest = "profile-1", bool clamped = false, long frameSequence = 1L,
            string missingReason = "frame dropped", string lifecycleFactIdentity = null,
            string commandExecutionId = null)
        {
            CommandReference command = new CommandReference(commandExecutionId ?? arrangement.Binding.ExecutionId,
                "adm-1", 1L);
            FrameReference frame = new FrameReference("frame-1", "frames/frame-1.png",
                new ContentBinding(2048L, "sha-frame-1"), new ObservedSession("session-1", 1),
                arrangement.Observed(500000L), arrangement.Observed(500010L), FrameRepresentation.Observed,
                frameSequence);
            MissingExtent missing = new MissingExtent(arrangement.Observed(500020L), arrangement.Observed(500030L),
                missingReason);
            return new WindowFact(windowId, command, TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure),
                profileDigest, arrangement.Observed(500001L), arrangement.Observed(500002L), clamped,
                arrangement.Observed(500003L), ImmutableArray.Create(frame), ImmutableArray.Create(missing),
                lifecycleFactIdentity);
        }

        private static void AssertWindow(WindowFact expected, WindowFact actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.WindowId, actual.WindowId);
            Assert.Equal(expected.Command.ExecutionId, actual.Command.ExecutionId);
            Assert.Equal(expected.Command.AdmissionId, actual.Command.AdmissionId);
            Assert.Equal(expected.Command.Sequence, actual.Command.Sequence);
            Assert.Equal(expected.TriggerClass, actual.TriggerClass);
            Assert.Equal(expected.Obligation.Source, actual.Obligation.Source);
            Assert.Equal(expected.Obligation.Requirement, actual.Obligation.Requirement);
            Assert.Equal(expected.Obligation.TriggerClass, actual.Obligation.TriggerClass);
            Assert.Equal(expected.ProfileDigest, actual.ProfileDigest);
            Assert.Equal(expected.From.SourceTick, actual.From.SourceTick);
            Assert.Equal(expected.To.SourceTick, actual.To.SourceTick);
            Assert.Equal(expected.Clamped, actual.Clamped);
            Assert.Equal(expected.Mark.SourceTick, actual.Mark.SourceTick);
            Assert.Equal(expected.Frames.Length, actual.Frames.Length);
            Assert.Equal(expected.Frames[0].Identity, actual.Frames[0].Identity);
            Assert.Equal(expected.Frames[0].RelativePath, actual.Frames[0].RelativePath);
            Assert.Equal(expected.Frames[0].Content.Length, actual.Frames[0].Content.Length);
            Assert.Equal(expected.Frames[0].Content.Sha256, actual.Frames[0].Content.Sha256);
            Assert.Equal(expected.Frames[0].Session.SessionId, actual.Frames[0].Session.SessionId);
            Assert.Equal(expected.Frames[0].Representation, actual.Frames[0].Representation);
            Assert.Equal(expected.Frames[0].Sequence, actual.Frames[0].Sequence);
            Assert.Equal(expected.Missing.Length, actual.Missing.Length);
            Assert.Equal(expected.Missing[0].Reason, actual.Missing[0].Reason);
            Assert.Equal(expected.LifecycleFactIdentity, actual.LifecycleFactIdentity);
        }

        private static StillFact Still(BoxArrangement arrangement, string stillId, long frameSequence = 1L,
            string commandExecutionId = null)
        {
            CommandReference command = new CommandReference(commandExecutionId ?? arrangement.Binding.ExecutionId,
                "adm-2", 1L);
            FrameReference frame = new FrameReference("still-frame-1", "stills/still-1.png",
                new ContentBinding(4096L, "sha-still-1"), new ObservedSession("session-1", 1),
                arrangement.Observed(510000L), arrangement.Observed(510010L), FrameRepresentation.Held,
                frameSequence);
            return new StillFact(stillId, command,
                new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null),
                frame);
        }

        private static void AssertStill(StillFact expected, StillFact actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.StillId, actual.StillId);
            Assert.Equal(expected.Command.ExecutionId, actual.Command.ExecutionId);
            Assert.Equal(expected.Obligation.Source, actual.Obligation.Source);
            Assert.Equal(expected.Obligation.Requirement, actual.Obligation.Requirement);
            Assert.Equal(expected.Frame.Identity, actual.Frame.Identity);
            Assert.Equal(expected.Frame.Content.Sha256, actual.Frame.Content.Sha256);
            Assert.Equal(expected.Frame.Representation, actual.Frame.Representation);
            Assert.Equal(expected.Frame.Sequence, actual.Frame.Sequence);
        }

        private static ResourceSample Sample(BoxArrangement arrangement, string tickId, double cpuPercent = 42.5,
            long memoryAvailable = 1000000L, Disposition memoryAvailableDisposition = Disposition.Observed)
        {
            ProcessResources own1 = new ProcessResources(new ParticipantIdentity(4100, arrangement.Moment(3),
                "runner"), new Measured<double>(Disposition.Observed, 12.5),
                new Measured<System.TimeSpan>(Disposition.Observed, System.TimeSpan.FromSeconds(5)),
                new Measured<long>(Disposition.Observed, 2048000L), new Measured<long>(Disposition.Observed, 4096L),
                new Measured<long>(Disposition.Observed, 2048L));
            ProcessResources own2 = new ProcessResources(new ParticipantIdentity(4200, arrangement.Moment(4),
                "encoder"), new Measured<double>(Disposition.Unavailable, 0.0),
                new Measured<System.TimeSpan>(Disposition.Unavailable, System.TimeSpan.Zero),
                new Measured<long>(Disposition.Unavailable, 0L), new Measured<long>(Disposition.Absent, 0L),
                new Measured<long>(Disposition.Absent, 0L));
            return new ResourceSample(tickId, new Measured<double>(Disposition.Observed, cpuPercent),
                new Measured<System.TimeSpan>(Disposition.Observed, System.TimeSpan.FromSeconds(10)),
                new Measured<System.TimeSpan>(Disposition.Observed, System.TimeSpan.FromSeconds(20)),
                new Measured<long>(Disposition.Observed, 500000L),
                new Measured<long>(memoryAvailableDisposition, memoryAvailable),
                new Measured<long>(Disposition.Observed, 999000L), ImmutableArray.Create(own1, own2),
                arrangement.Observed(600000L));
        }

        private static void AssertSample(ResourceSample expected, ResourceSample actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.TickId, actual.TickId);
            Assert.Equal(expected.CpuPercent.Disposition, actual.CpuPercent.Disposition);
            Assert.Equal(expected.CpuPercent.Value, actual.CpuPercent.Value);
            Assert.Equal(expected.MemoryAvailableBytes.Disposition, actual.MemoryAvailableBytes.Disposition);
            Assert.Equal(expected.MemoryAvailableBytes.Value, actual.MemoryAvailableBytes.Value);
            Assert.Equal(expected.Own.Length, actual.Own.Length);
            Assert.Equal(expected.Own[0].Process.Pid, actual.Own[0].Process.Pid);
            Assert.Equal(expected.Own[0].Process.StartTime, actual.Own[0].Process.StartTime);
            Assert.Equal(expected.Own[1].Process.Pid, actual.Own[1].Process.Pid);
            Assert.Equal(expected.Own[1].CpuPercentOfMachine.Disposition, actual.Own[1].CpuPercentOfMachine
                .Disposition);
            Assert.Equal(expected.Own[1].IoReadBytes.Disposition, actual.Own[1].IoReadBytes.Disposition);
        }

        //◆ origin defaults to the source this gap's own producer observes; a case states another value, or an
        //◆  explicitly unestablished one, exactly as its producer would.
        private static GapFact Gap(BoxArrangement arrangement, string identity, GapKind kind = GapKind.Missing,
            string commandExecutionId = null, EvidenceSourceKind? origin = EvidenceSourceKind.ResourceSeries)
        {
            CommandReference command = commandExecutionId == null
                ? null : new CommandReference(commandExecutionId, "adm-3", 1L);
            MissingExtent extent = new MissingExtent(arrangement.Observed(700000L), arrangement.Observed(700010L),
                "extent-reason");
            return new GapFact(identity, "source-1", origin, kind, "source lost", command,
                "win-1", extent,
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                arrangement.Observed(700020L));
        }

        private static void AssertGap(GapFact expected, GapFact actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.Identity, actual.Identity);
            Assert.Equal(expected.Source, actual.Source);
            //◆ The typed origin survives the append and the read back at its locator, distinctly from the raw
            //◆ Source text beside it, so a consumer reads the producer's own value and not that text.
            Assert.Equal(expected.Origin, actual.Origin);
            Assert.Equal(expected.Kind, actual.Kind);
            Assert.Equal(expected.Reason, actual.Reason);
            Assert.Equal(expected.WindowId, actual.WindowId);
            Assert.Equal(expected.Extent.Reason, actual.Extent.Reason);
        }

        private static CaptureClosure Closure(BoxArrangement arrangement, string identity,
            CaptureClosureReason reason = CaptureClosureReason.Ended, ImmutableArray<string>? windowIds = null,
            ImmutableArray<string>? stillIds = null, ImmutableArray<string>? gapIds = null)
        {
            return new CaptureClosure(identity, 1L, arrangement.Observed(800000L), reason,
                windowIds ?? ImmutableArray.Create("win-1"), stillIds ?? ImmutableArray<string>.Empty,
                gapIds ?? ImmutableArray<string>.Empty);
        }

        private static VideoJob Job(BoxArrangement arrangement, string jobId, ImmutableArray<string> windowIds)
        {
            return new VideoJob(jobId, "profile-1", "clock-1", 1000L, 2000L, windowIds);
        }

        //◆ Every accepted Evidence fact of one execution, read through the public bounded reader, with the real
        //◆  reader's own close answer observed.
        private static ImmutableArray<RecordedEvidence> ReadEvidence(BoxArrangement arrangement,
            ExecutionFactsOffer offer, ExecutionBinding binding)
        {
            SourceRead sources = offer.Read.ReadSources(arrangement.Root, binding, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            IEvidenceFactReader reader;
            Assert.Equal(RecordReadStatus.Read, offer.Read.OpenEvidence(arrangement.Root, sources.Evidence,
                out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
            EvidencePage page = reader.ReadNext(50, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, page.Status);
            Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            return page.Facts;
        }
    }
}
