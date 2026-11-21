//◆ Scope: Checks native-attempt orchestration and exact existing-output verification cases.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Scope:
    //◆   Covers:     Exercise the real EncodingAttempt and EncodeJobSlot with scripted native responses and a manual
    //◆               clock. Absent host and admission ports make use by verify-only or retirement routes fail.
    //◆   Excludes:   Media Foundation, filesystem, and real-process behavior.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use literal expected presentation and duration in container units.
    //◇   Because:    The expected values come from independent hand calculation under the declared conversion.
    public sealed class EncodingAttemptUnitTest
    {
        private const string Execution = "e1f2a3b4c5d6e7f8091a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d5e6f70";
        private const string Other = "0f1e2d3c4b5a69788796a5b4c3d2e1f00f1e2d3c4b5a69788796a5b4c3d2e1f0";
        private const string Output = "videos/job-1/attempt-1.mp4";
        private const string Scratch = "C:\\mega-scratch\\exec\\attempt-1.mp4";
        private const string Digest = "6e340b9cffb37a989ca544e6bb780a2c78901d3fb33738768511a30617afa01d";
        private const string OtherDigest = "b7c1d2e3f4a5968778695a4b3c2d1e0fb7c1d2e3f4a5968778695a4b3c2d1e0f";
        private const long MaxVideoBytes = 100663296;
        private const long FreeDisk = 4294967296;

        private enum FailureStep { Begin, Slice, Finalization, Ending }

        //◆ Scope:
        //◆   Covers:     Returned causes at all four concluded input-failure exits, with the existing null fallback.
        //◆   Excludes:   A native trigger or a new result collection; the encoder and session replies are scripted.
        [Fact]
        public void ProcessVideo_PreservesEachConcludedNativeCause_WithoutExtraCallsOrChangingItsVerdict()
        {
            var actual = new List<string>();
            var expected = new List<string>();
            foreach (FailureStep step in new[] {
                FailureStep.Begin, FailureStep.Slice, FailureStep.Finalization, FailureStep.Ending })
            {
                foreach (string cause in new[] { null, "the accepted input digest changed" })
                {
                    var port = new EncoderPort();
                    var admission = new AdmissionPort();
                    var host = new HostObservationPort();
                    var session = new EncoderSessionPort();
                    var slot = new EncodeJobSlot();
                    var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
                    ExclusionAnswer hold = Hold();
                    host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
                    admission.WillDecide(Start());
                    admission.WillAcquire(hold);
                    if (step == FailureStep.Begin)
                        port.WillBegin(new EncodeOutcome(EncodeStatus.Failed, Scratch, cause, null, null), null);
                    else
                    {
                        port.WillBegin(Outcome(EncodeStatus.Started), session);
                        if (step == FailureStep.Slice)
                            session.WillSlice(new EncodeSlice(EncodeStatus.Failed, 0, false, cause));
                        else if (step == FailureStep.Finalization)
                        {
                            session.WillSlice(Written(EncodeStatus.Started, 1, true));
                            session.WillFinalize(new EncodeOutcome(EncodeStatus.Failed, Scratch, cause, null, null));
                        }
                        else
                        {
                            session.WillSlice(Written(EncodeStatus.Unresumable, 0, false));
                            session.WillAbandon(new EncodeOutcome(EncodeStatus.Failed, Scratch, cause, null, null));
                        }
                    }
                    port.WillRemoveScratch(CleanupOutcome.Removed);

                    VideoProcessingAnswer answer = subject.ProcessVideo(Processing(Live()), CancellationToken.None);
                    Assert.Equal(VideoProcessingStatus.Irrecoverable, answer.Status);
                    Assert.Equal(VideoPendingReason.None, answer.Pending);
                    Assert.Null(slot.ReadActive());
                    Assert.Equal(1, admission.ReleaseCalls);
                    Assert.Same(hold, admission.LastReleased);
                    Assert.Equal(1, port.BeginCalls);
                    Assert.Equal(0, port.DecodeCalls);
                    Assert.Equal(0, port.RetireCalls);
                    Assert.Equal(1, port.CleanupCalls);
                    Assert.Equal(step == FailureStep.Begin ? 0 : 1, session.EncodeCalls);
                    Assert.Equal(step == FailureStep.Finalization ? 1 : 0, session.FinalizeCalls);
                    Assert.Equal(step == FailureStep.Ending ? 1 : 0, session.AbandonCalls);
                    actual.Add(answer.IrrecoverableReason);
                    string lead = step == FailureStep.Begin
                        ? "the encoder rejected this job's frozen representation"
                        : "the encoder rejected this attempt's accepted frames";
                    expected.Add(cause == null ? lead : lead + ": " + cause);
                }
            }
            Assert.Equal(expected, actual);
        }

        //◆ Scope:
        //◆   Covers:     Check the exact verified locator and observed binding.
        //◆   Excludes:   Input deletion, record authority and durable completion.
        [Fact]
        public void ProcessVideo_ReturnsVerifiedCandidateWithoutPublishingOrRecordingCompletion()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            var content = new ContentBinding(4096, Digest);
            ExclusionAnswer hold = Hold();
            WillRunHealthy(port, admission, host, session, content, hold);

            VideoProcessingAnswer answer = subject.ProcessVideo(Processing(cut), CancellationToken.None);

            Assert.Equal(VideoProcessingStatus.Verified, answer.Status);
            Assert.NotNull(answer.VerifiedOutput);
            Assert.Equal(Scratch, answer.VerifiedOutput.Locator);
            Assert.Same(content, answer.VerifiedOutput.Content);
            Assert.Equal(VideoPendingReason.None, answer.Pending);
            Assert.Null(answer.IrrecoverableReason);
            Assert.Null(answer.Scratch);
            Assert.Equal(0, port.CleanupCalls);
            Assert.Equal(0, session.AbandonCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, port.PrepareCalls);
            Assert.Equal(Scratch, port.BegunJob.ScratchLocator);
            Assert.Equal("attempt-1", port.BegunJob.AttemptId);
            Assert.Equal(cut.EntryTimestamp, port.BegunCut.EntryTimestamp);
            Assert.Equal(cut.Bound, port.BegunCut.Bound);
            Assert.Equal(Capture().SampleCadence, session.SlicedFor);
            Assert.Equal(VideoFileLocation.Scratch, port.DecodedTarget.Location);
            Assert.Equal(Scratch, port.DecodedTarget.Locator);
            Assert.Equal("job-1", port.DecodedTarget.JobId);
            Assert.Equal("attempt-1", port.DecodedTarget.AttemptId);
            Assert.Equal(1, port.DecodedExpectedFrames);
            Assert.Equal("mega-encoder-scope", admission.AcquiredScope);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.Null(slot.ReadActive());
            Assert.False(slot.InCall);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe the first job's live session before and after its terminal, then run a distinct job on
        //◇               the same instance.
        //◇   Because:    The scripted owner would refuse the distinct job if the first session remained held.
        //◆ Scope:
        //◆   Covers:     Exercise release of the exact token and slot and admission of an independent successor.
        //◆   Excludes:   Physical release by the real native owner.
        [Fact]
        public void ProcessVideo_ASecondDistinctJobCompletesOnTheSameInstanceAfterTheFirstTerminal()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var first = new EncoderSessionPort();
            var second = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            var firstContent = new ContentBinding(4096, Digest);
            var secondContent = new ContentBinding(8192, OtherDigest);
            ExclusionAnswer firstHold = Hold();
            ExclusionAnswer secondHold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(firstHold);
            port.WillBegin(Outcome(EncodeStatus.Started), first);
            first.WillSlice(Written(EncodeStatus.Started, 0, false));
            host.WillSample(Found(Machine(Disposition.Observed, 96.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Pause());
            Assert.Equal(VideoPendingReason.Cpu,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Pending);
            Assert.True(port.LiveSessionHeld);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, admission.ReleaseCalls);

            host.WillSample(Found(Machine(Disposition.Observed, 11.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            first.WillSlice(Written(EncodeStatus.Started, 1, true));
            first.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, firstContent, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer one = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, one.Status);
            Assert.Equal(Scratch, one.VerifiedOutput.Locator);
            Assert.Same(firstContent, one.VerifiedOutput.Content);
            Assert.False(port.LiveSessionHeld);
            Assert.Null(slot.ReadActive());
            Assert.False(slot.InCall);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(firstHold, admission.Releases[0]);

            host.WillSample(Found(Machine(Disposition.Observed, 12.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(secondHold);
            port.WillBegin(Outcome(EncodeStatus.Started), second);
            second.WillSlice(Written(EncodeStatus.Started, 1, true));
            second.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, secondContent, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer two = subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None);

            Assert.Equal(VideoProcessingStatus.Verified, two.Status);
            Assert.Equal("C:\\mega-scratch\\exec\\attempt-2.mp4", two.VerifiedOutput.Locator);
            Assert.Same(secondContent, two.VerifiedOutput.Content);
            Assert.Equal(VideoPendingReason.None, two.Pending);
            Assert.Null(two.IrrecoverableReason);
            Assert.Null(two.Scratch);
            Assert.Equal(2, port.BeginCalls);
            Assert.Equal("attempt-2", port.BegunJob.AttemptId);
            Assert.Equal(1, first.FinalizeCalls);
            Assert.Equal(1, second.FinalizeCalls);
            Assert.Equal(0, first.AbandonCalls);
            Assert.Equal(0, second.AbandonCalls);
            Assert.Equal(2, admission.AcquireCalls);
            Assert.Equal(2, admission.ReleaseCalls);
            Assert.Same(secondHold, admission.Releases[1]);
            Assert.Equal(0, port.CleanupCalls);
            Assert.Equal(2, port.DecodeCalls);
            Assert.Equal("attempt-2", port.DecodedTarget.AttemptId);
            Assert.Equal("job-2", port.DecodedTarget.JobId);
            Assert.False(port.LiveSessionHeld);
            Assert.Null(slot.ReadActive());
            Assert.False(slot.InCall);
        }

        //◆ Scope:        Exercise distinct execution and activation identities and invalid scratch path forms before
        //◆               native work.
        [Fact]
        public void ProcessVideo_RefusesForeignBindingAndEscapingPathsBeforeNativeWork()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ImmutableArray<WindowFact> windows = Windows();
            VideoSpecification specification = Specification();
            CaptureTerms capture = Capture();
            AdmissionTerms terms = Terms();
            VideoJob job = Job("job-1");
            var binding = new ExecutionBinding(new StorageRoot("C:\\mega-root"), Execution, "activation-1");

            Assert.Equal(VideoProcessingStatus.Refused, subject.ProcessVideo(null, CancellationToken.None).Status);
            ProcessVideoRequest[] unbound =
            {
                Request(null, job, windows, specification, capture, terms, "attempt-1", Scratch, cut),
                Request(new ExecutionBinding(null, Execution, "activation-1"), job, windows, specification, capture,
                    terms, "attempt-1", Scratch, cut),
                Request(new ExecutionBinding(new StorageRoot(""), Execution, "activation-1"), job, windows,
                    specification, capture, terms, "attempt-1", Scratch, cut),
                Request(new ExecutionBinding(new StorageRoot("C:\\mega-root"), "", "activation-1"), job, windows,
                    specification, capture, terms, "attempt-1", Scratch, cut),
                Request(new ExecutionBinding(new StorageRoot("C:\\mega-root"), Execution, null), job, windows,
                    specification, capture, terms, "attempt-1", Scratch, cut),
                Request(binding, null, windows, specification, capture, terms, "attempt-1", Scratch, cut),
                Request(binding, Job(""), windows, specification, capture, terms, "attempt-1", Scratch, cut),
                Request(binding, job, windows, specification, capture, terms, "", Scratch, cut),
                Request(binding, job, windows, null, capture, terms, "attempt-1", Scratch, cut),
                Request(binding, job, windows, specification, null, terms, "attempt-1", Scratch, cut),
                Request(binding, job, windows, specification, Cadence(TimeSpan.Zero), terms, "attempt-1", Scratch, cut),
                Request(binding, job, default(ImmutableArray<WindowFact>), specification, capture, terms, "attempt-1",
                    Scratch, cut),
                Request(binding, job, ImmutableArray.Create(Window("w-1", 10000000, 0)), specification, capture, terms,
                    "attempt-1", Scratch, cut),
                Request(binding, job, windows, specification, capture, terms, "attempt-1", Scratch, cut,
                    default(ImmutableArray<MissingExtent>))
            };
            foreach (ProcessVideoRequest request in unbound)
                Assert.Equal(VideoProcessingStatus.Refused,
                    subject.ProcessVideo(request, CancellationToken.None).Status);

            string[] escaping =
            {
                null, "", "scratch\\attempt-1.mp4", "\\mega-scratch\\a.mp4", "/mega-scratch/a.mp4", "C:a.mp4",
                "C:\\", "C:\\mega-scratch\\..\\a.mp4", "C:\\mega-scratch\\.\\a.mp4", "C:\\mega-scratch\\\\a.mp4",
                "C:\\mega-scratch\\a:b.mp4", "C:\\mega-scratch\\a.mp4\\", "1:\\mega-scratch\\a.mp4"
            };
            foreach (string locator in escaping)
                Assert.Equal(VideoProcessingStatus.Refused, subject.ProcessVideo(
                    Request(binding, job, windows, specification, capture, terms, "attempt-1", locator, cut),
                    CancellationToken.None).Status);

            Assert.Equal(0, host.SampleCalls);
            Assert.Equal(0, admission.DecideCalls);
            Assert.Equal(0, admission.AcquireCalls);
            Assert.Equal(0, port.BeginCalls);
            Assert.Equal(0, port.PrepareCalls);
            Assert.Equal(0, port.CleanupCalls);
            Assert.Null(slot.ReadActive());

            var session = new EncoderSessionPort();
            var content = new ContentBinding(4096, Digest);
            WillRunHealthy(port, admission, host, session, content, Hold());
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);

            //◆ BoundInference:
            //◆   From:       An otherwise valid UNC scratch path.
            //◆   Warrants:   The request reaches machine observation; the earlier refusals concern path shape.
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Defer(VideoPendingReason.Unknown));
            VideoProcessingAnswer unc = subject.ProcessVideo(
                Request(binding, Job("job-9"), windows, specification, capture, terms, "attempt-9",
                    "\\\\host\\share\\mega-scratch\\attempt-9.mp4", cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, unc.Status);
            Assert.Equal("\\\\host\\share\\mega-scratch\\", host.SampledRoot);

            string[] files = { "C:\\attempt-root.mp4", "\\\\host\\share\\attempt-root.mp4", "C:/folder/mixed\\attempt.mp4" };
            string[] directories = { "C:\\", "\\\\host\\share\\", "C:/folder/mixed\\" };
            for (int i = 0; i < files.Length; i++)
            {
                host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
                admission.WillDecide(Defer(VideoPendingReason.Unknown));
                Assert.Equal(VideoProcessingStatus.Pending, subject.ProcessVideo(
                    Request(binding, Job("job-root"), windows, specification, capture, terms, "attempt-root",
                        files[i], cut), CancellationToken.None).Status);
                Assert.Equal(directories[i], host.SampledRoot);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Change only a default versus explicitly empty Losses array in an otherwise valid request.
        //◇   Because:    It isolates loss presence. The default leg touches no collaborator and keeps no slot, while
        //◇               the empty control reaches a verified encode.
        [Fact]
        public void ProcessVideo_AnUnestablishedLossArrayIsRefusedWithNoNativeWork_WhileTheObservedEmptyAnswerProgresses()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();

            ProcessVideoRequest unestablished = Request(Binding(Execution), Job("job-1"), Windows(),
                Specification(), Capture(), Terms(), "attempt-1", Scratch, cut,
                default(ImmutableArray<MissingExtent>));
            Assert.True(unestablished.Losses.IsDefault);
            Assert.False(EncodeTimeline.Represented(unestablished.Windows).IsDefault);

            Assert.Equal(VideoProcessingStatus.Refused,
                subject.ProcessVideo(unestablished, CancellationToken.None).Status);
            Assert.Equal(0, host.SampleCalls);
            Assert.Equal(0, admission.DecideCalls);
            Assert.Equal(0, admission.AcquireCalls);
            Assert.Equal(0, port.BeginCalls);
            Assert.Equal(0, port.PrepareCalls);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Equal(0, port.CleanupCalls);
            Assert.Null(slot.ReadActive());
            Assert.False(slot.InCall);

            var session = new EncoderSessionPort();
            WillRunHealthy(port, admission, host, session, new ContentBinding(4096, Digest), Hold());
            ProcessVideoRequest established = Request(Binding(Execution), Job("job-1"), Windows(),
                Specification(), Capture(), Terms(), "attempt-1", Scratch, cut,
                ImmutableArray<MissingExtent>.Empty);
            Assert.True(established.Losses.IsEmpty);
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.ProcessVideo(established, CancellationToken.None).Status);
            Assert.Equal(1, port.BeginCalls);
            Assert.False(port.BegunJob.Losses.IsDefault);
            Assert.True(port.BegunJob.Losses.IsEmpty);
        }

        //◆ Scope:        Check the original elapsed-first cut and withdrawal before native work, followed by a healthy
        //◆               request.
        [Fact]
        public void ProcessVideo_ElapsedOriginalCutDoesNotStartAnAttempt()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());

            Assert.Equal(VideoProcessingStatus.Expired,
                subject.ProcessVideo(Processing(Ended()), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(VideoProcessingStatus.Cancelled,
                    subject.ProcessVideo(Processing(Live()), withdrawn.Token).Status);
                Assert.Equal(VideoProcessingStatus.Expired,
                    subject.ProcessVideo(Processing(Ended()), withdrawn.Token).Status);
            }
            Assert.Equal(0, host.SampleCalls);
            Assert.Equal(0, admission.AcquireCalls);
            Assert.Equal(0, port.BeginCalls);
            Assert.Equal(0, port.PrepareCalls);
            Assert.Null(slot.ReadActive());

            var session = new EncoderSessionPort();
            var content = new ContentBinding(4096, Digest);
            WillRunHealthy(port, admission, host, session, content, Hold());
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.ProcessVideo(Processing(Live()), CancellationToken.None).Status);
        }

        //◆ Scope:        Distinguish unobserved resources, known low disk and a healthy sample.
        [Fact]
        public void ProcessVideo_UnknownCpuOrDiskDefersWithoutInventingLowSpace()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();

            MachineSample unreadableCpu = Machine(Disposition.Unavailable, 0.0, Disposition.Observed, FreeDisk);
            host.WillSample(Found(unreadableCpu));
            admission.WillDecide(Defer(VideoPendingReason.Unknown));
            VideoProcessingAnswer unknown = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, unknown.Status);
            Assert.Equal(VideoPendingReason.Unknown, unknown.Pending);
            Assert.Same(unreadableCpu, admission.DecidedSample);
            Assert.Equal(MaxVideoBytes, admission.DecidedMaxOutputBytes);
            Assert.False(admission.DecidedRunning);
            Assert.Equal("C:\\mega-scratch\\exec\\", host.SampledRoot);
            Assert.True(host.SampledOwnProcessesPresent);
            Assert.Equal(0, host.SampledOwnProcessCount);
            Assert.Equal(0, admission.AcquireCalls);
            Assert.Equal(0, port.BeginCalls);
            Assert.Null(slot.ReadActive());

            host.WillSample(Reading(ReadingStatus.Unavailable));
            admission.WillDecide(Defer(VideoPendingReason.Unknown));
            Assert.Equal(VideoPendingReason.Unknown,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Pending);
            Assert.Null(admission.DecidedSample);

            //◆ BoundInference:
            //◆   From:       The previous sample supplied after a no-start deferral.
            //◆   Warrants:   The prior reading belongs to this EncodingAttempt even after the slot was freed.
            Assert.Same(unreadableCpu, host.SampledPrevious);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Defer(VideoPendingReason.Unknown));
            Assert.Equal(VideoPendingReason.Unknown, subject.ProcessVideo(
                Request(Binding(Execution), Job("job-1"), Windows(), Specification(), Capture(), null, "attempt-1",
                    Scratch, cut), CancellationToken.None).Pending);
            Assert.Null(admission.DecidedTerms);

            MachineSample lowDisk = Machine(Disposition.Observed, 10.0, Disposition.Observed, MaxVideoBytes - 1);
            host.WillSample(Found(lowDisk));
            admission.WillDecide(Defer(VideoPendingReason.Disk));
            VideoProcessingAnswer disk = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, disk.Status);
            Assert.Equal(VideoPendingReason.Disk, disk.Pending);
            Assert.Same(lowDisk, admission.DecidedSample);
            Assert.Equal(MaxVideoBytes, admission.DecidedMaxOutputBytes);
            Assert.Equal(0, admission.AcquireCalls);
            Assert.Equal(0, port.BeginCalls);

            var session = new EncoderSessionPort();
            var content = new ContentBinding(4096, Digest);
            WillRunHealthy(port, admission, host, session, content, Hold());
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);
            Assert.Equal(1, port.BeginCalls);
        }

        //◆ Scope:        Observe pause and continuation through the same attempt, then admission of a separate job.
        [Fact]
        public void ProcessVideo_RepeatedCpuPausesRemainPendingThenHealthyWorkProgresses()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Started, 0, false));
            host.WillSample(Found(Machine(Disposition.Observed, 96.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Pause());
            VideoProcessingAnswer paused = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, paused.Status);
            Assert.Equal(VideoPendingReason.Cpu, paused.Pending);
            Assert.Null(paused.VerifiedOutput);
            Assert.Null(paused.IrrecoverableReason);
            Assert.NotNull(slot.ReadActive());
            Assert.True(admission.DecidedRunning);
            Assert.Equal(0, admission.ReleaseCalls);

            host.WillSample(Found(Machine(Disposition.Observed, 99.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Pause());
            VideoProcessingAnswer again = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, again.Status);
            Assert.Equal(VideoPendingReason.Cpu, again.Pending);
            Assert.True(admission.DecidedRunning);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(0, admission.ReleaseCalls);
            Assert.Equal(0, port.CleanupCalls);

            var content = new ContentBinding(4096, Digest);
            host.WillSample(Found(Machine(Disposition.Observed, 11.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer done = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, done.Status);
            Assert.Same(content, done.VerifiedOutput.Content);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.Null(slot.ReadActive());

            var next = new EncoderSessionPort();
            WillRunHealthy(port, admission, host, next, content, Hold());
            Assert.Equal(VideoProcessingStatus.Verified, subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None).Status);
        }

        //◆ Scope:
        //◆   Covers:     Keep the native-call name paired with the supplied HRESULT.
        //◆   Excludes:   Inferring irrecoverable accepted inputs from startup uncertainty.
        [Fact]
        public void ProcessVideo_ObservedStartupFailurePreservesDiagnosticsAndAllowsFreshWork()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();
            var startup = new EncodeOutcome(EncodeStatus.StartupFailed, Scratch,
                "the sink writer could not be created", "MFCreateSinkWriterFromURL", -2147024882);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(startup, null);
            port.WillRemoveScratch(CleanupOutcome.Removed);
            VideoProcessingAnswer failed = subject.ProcessVideo(Processing(cut), CancellationToken.None);

            Assert.Equal(VideoProcessingStatus.Unavailable, failed.Status);
            Assert.Null(failed.IrrecoverableReason);
            Assert.Null(failed.VerifiedOutput);
            Assert.Equal(CleanupOutcome.Removed, failed.Scratch);
            Assert.Equal(Scratch, port.CleanedLocator);
            Assert.Equal("MFCreateSinkWriterFromURL", startup.NativeCall);
            Assert.Equal(-2147024882, startup.NativeHResult);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.Null(slot.ReadActive());

            var session = new EncoderSessionPort();
            var content = new ContentBinding(4096, Digest);
            WillRunHealthy(port, admission, host, session, content, Hold());
            VideoProcessingAnswer fresh = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, fresh.Status);
            Assert.Equal(2, port.BeginCalls);
            Assert.Equal(2, admission.AcquireCalls);
        }

        [Fact]
        public void ProcessVideo_UnconfirmedScratchRemovalReleasesTheSlotForAnotherJob()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.StartupFailed), null);
            port.WillRemoveScratch(CleanupOutcome.RemovalUnconfirmed);

            VideoProcessingAnswer failed = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Unavailable, failed.Status);
            Assert.Equal(CleanupOutcome.RemovalUnconfirmed, failed.Scratch);
            Assert.Same(hold, admission.LastReleased);
            Assert.Null(slot.ReadActive());

            WillRunHealthy(port, admission, host, new EncoderSessionPort(), new ContentBinding(4096, Digest), Hold());
            VideoProcessingAnswer next = subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, next.Status);
            Assert.Equal(2, port.BeginCalls);
        }

        [Fact]
        public void Retire_PreservesExactAttemptWhileDiscardCleanupRemainsOwed()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(Hold());
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Failed, 0, false));
            port.WillRemoveScratch(CleanupOutcome.Remaining);
            var pending = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, pending.Status);
            EncodeJob retained = slot.ReadActive();
            Assert.NotNull(retained);

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            port.WillRemoveScratch(CleanupOutcome.Remaining);
            VideoRetirement retirement = subject.Retire(cut, CancellationToken.None);

            Assert.Equal(VideoRetirementStatus.Owed, retirement.Status);
            Assert.Equal(retained.AttemptId, retirement.AttemptId);
            Assert.Same(retained, slot.ReadActive());
        }

        //◆ Scope:
        //◆   Covers:     An escaping scratch removal at this attempt's own discard: the exact attempt, its hold and
        //◆               the owed removal stay, and only a removal that actually returns discharges them.
        //◆   Excludes:   The physical cause of the escape and real file removal.
        [Fact]
        public void ProcessVideo_AnEscapedScratchRemovalKeepsTheAttemptAndItsOwedRemoval_UntilOneActuallyReturns()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Failed, 0, false));
            port.WillFailRemoveScratch(new InvalidOperationException("the scratch removal failed"));

            VideoProcessingAnswer pending = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, pending.Status);
            Assert.Equal(VideoPendingReason.NativeTail, pending.Pending);
            Assert.Equal(CleanupOutcome.Remaining, pending.Scratch);
            EncodeJob retained = slot.ReadActive();
            Assert.NotNull(retained);
            Assert.Equal(Scratch, port.CleanedLocator);
            Assert.Equal(1, port.CleanupCalls);
            Assert.Equal(0, admission.ReleaseCalls);

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            port.WillRemoveScratch(CleanupOutcome.Removed);
            VideoRetirement retirement = subject.Retire(cut, CancellationToken.None);

            Assert.Equal(VideoRetirementStatus.Retired, retirement.Status);
            Assert.Equal(2, port.CleanupCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.Null(slot.ReadActive());
        }

        [Fact]
        public void Retire_RepeatsJoinedNativeFailureWithoutReleasingTheAttempt()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(Hold());
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Failed, 0, false));
            port.WillRemoveScratch(CleanupOutcome.Remaining);
            Assert.Equal(VideoProcessingStatus.Pending,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);
            EncodeJob retained = slot.ReadActive();

            for (int observation = 0; observation < 2; observation++)
            {
                port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Failed, null));
                VideoRetirement failed = subject.Retire(cut, CancellationToken.None);
                Assert.Equal(VideoRetirementStatus.Failed, failed.Status);
                Assert.Equal(retained.AttemptId, failed.AttemptId);
                Assert.Same(retained, slot.ReadActive());
            }

            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Equal(1, port.CleanupCalls);
        }

        //◆ Scope:        Separate definite bad bytes from transient I/O and unfinished scratch cleanup.
        [Fact]
        public void ProcessVideo_ConclusiveFaultWaitsForActualCleanupBeforeReleasingItsSlot()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Unavailable, 0, false));
            VideoProcessingAnswer transient = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, transient.Status);
            Assert.Equal(VideoPendingReason.IoFailure, transient.Pending);
            Assert.Null(transient.IrrecoverableReason);
            Assert.Equal(0, port.CleanupCalls);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, admission.ReleaseCalls);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Failed, 0, false));
            port.WillRemoveScratch(CleanupOutcome.Remaining);
            VideoProcessingAnswer owed = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, owed.Status);
            Assert.Equal(VideoPendingReason.NativeTail, owed.Pending);
            Assert.Null(owed.IrrecoverableReason);
            Assert.Null(owed.VerifiedOutput);
            Assert.Equal(CleanupOutcome.Remaining, owed.Scratch);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal("attempt-1", slot.ReadActive().AttemptId);
            Assert.Equal(0, admission.ReleaseCalls);

            int sampled = host.SampleCalls;
            port.WillRemoveScratch(CleanupOutcome.AlreadyAbsent);
            VideoProcessingAnswer settled = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, settled.Status);
            Assert.Equal(CleanupOutcome.AlreadyAbsent, settled.Scratch);
            Assert.Equal(sampled, host.SampleCalls);
            Assert.Equal(2, port.CleanupCalls);
            Assert.Null(slot.ReadActive());
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(0, session.AbandonCalls);
        }

        //◆ BoundInference:
        //◆   From:       A scripted latched session refusal followed by established scratch absence.
        //◆   Warrants:   This turn submits the ending, returns the exact hold and frees the slot and phase.
        //◆               Pending/AttemptEnded is custody of this attempt only.
        //◆ BoundInference:
        //◆   From:       Unlatched Unavailable, unconfirmed scratch absence or removal still owed.
        //◆   Warrants:   Unlatched Unavailable keeps the resumable session. Unconfirmed absence reports Unknown.
        //◆               Removal still owed retains the exact attempt and reports Pending/NativeTail.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Record the owed ending before submission and explicitly observe the scripted retained reply
        //◇               and its delivery.
        //◇   Because:    A lapsed or late ending must resume exactly once without another opening, slice or finalize.
        //◇               Later independent jobs witness custody release.
        //◆ Scope:
        //◆   Covers:     Model the documented retained-reply protocol with a controlled port.
        //◆   Excludes:   Media Foundation timing and the step from which a real tail originated.
        [Fact]
        public void ProcessVideo_EndsItsUnresumableSessionInThisTurnAndReleasesEverything_ThenResumesThatExactEndingWhenItLapsed()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            var first = new EncoderSessionPort();
            ExclusionAnswer hold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.Started), first);
            first.WillSlice(Written(EncodeStatus.Unavailable, 0, false));
            VideoProcessingAnswer transient = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, transient.Status);
            Assert.Equal(VideoPendingReason.IoFailure, transient.Pending);
            Assert.Equal(0, first.AbandonCalls);
            Assert.Equal(0, port.CleanupCalls);
            Assert.Equal(0, admission.ReleaseCalls);
            Assert.NotNull(slot.ReadActive());
            Assert.True(port.LiveSessionHeld);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            first.WillSlice(Written(EncodeStatus.Unresumable, 0, false));
            first.WillAbandon(Outcome(EncodeStatus.Abandoned));
            port.WillRemoveScratch(CleanupOutcome.Removed);
            VideoProcessingAnswer ended = subject.ProcessVideo(Processing(cut), CancellationToken.None);

            Assert.Equal(VideoProcessingStatus.Pending, ended.Status);
            Assert.Equal(VideoPendingReason.AttemptEnded, ended.Pending);
            Assert.Equal(CleanupOutcome.Removed, ended.Scratch);
            Assert.Null(ended.IrrecoverableReason);
            Assert.Null(ended.VerifiedOutput);
            Assert.Equal(1, first.AbandonCalls);
            Assert.Equal(0, first.FinalizeCalls);
            Assert.Equal(2, first.EncodeCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, port.CleanupCalls);
            Assert.Equal(Scratch, port.CleanedLocator);
            Assert.Equal(0, port.DecodeCalls);
            Assert.False(port.LiveSessionHeld);
            Assert.Null(slot.ReadActive());
            Assert.False(slot.InCall);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);

            var second = new EncoderSessionPort();
            ExclusionAnswer secondHold = Hold();
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(secondHold);
            port.WillBegin(Outcome(EncodeStatus.Started), second);
            second.WillSlice(Written(EncodeStatus.Unresumable, 0, false));
            second.WillAbandon(Outcome(EncodeStatus.Abandoned));
            port.WillRemoveScratch(CleanupOutcome.RemovalUnconfirmed);
            VideoProcessingAnswer unconfirmed = subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, unconfirmed.Status);
            Assert.Equal(VideoPendingReason.Unknown, unconfirmed.Pending);
            Assert.Equal(CleanupOutcome.RemovalUnconfirmed, unconfirmed.Scratch);
            Assert.Equal(1, second.AbandonCalls);
            Assert.Equal(2, admission.ReleaseCalls);
            Assert.Same(secondHold, admission.LastReleased);
            Assert.Null(slot.ReadActive());

            var third = new EncoderSessionPort();
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(Hold());
            port.WillBegin(Outcome(EncodeStatus.Started), third);
            third.WillSlice(Written(EncodeStatus.Unresumable, 0, false));
            third.WillAbandon(Outcome(EncodeStatus.Abandoned));
            port.WillRemoveScratch(CleanupOutcome.Remaining);
            VideoProcessingAnswer owedRemoval = subject.ProcessVideo(
                Processing(cut, Other, "job-3", "attempt-3"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, owedRemoval.Status);
            Assert.Equal(VideoPendingReason.NativeTail, owedRemoval.Pending);
            Assert.Equal(CleanupOutcome.Remaining, owedRemoval.Scratch);
            Assert.Equal("attempt-3", slot.ReadActive().AttemptId);
            Assert.Equal(2, admission.ReleaseCalls);

            port.WillRemoveScratch(CleanupOutcome.Removed);
            VideoProcessingAnswer removed = subject.ProcessVideo(
                Processing(cut, Other, "job-3", "attempt-3"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, removed.Status);
            Assert.Equal(VideoPendingReason.AttemptEnded, removed.Pending);
            Assert.Equal(CleanupOutcome.Removed, removed.Scratch);
            Assert.Equal(1, third.AbandonCalls);
            Assert.Equal(1, third.EncodeCalls);
            Assert.Equal(3, port.BeginCalls);
            Assert.Equal(3, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());

            var fourth = new EncoderSessionPort();
            int cleaned = port.CleanupCalls;
            using (var withdrawn = new CancellationTokenSource())
            {
                host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
                admission.WillDecide(Start());
                admission.WillAcquire(Hold());
                port.WillBegin(Outcome(EncodeStatus.Started), fourth);
                fourth.WillWithdrawDuringSlice(withdrawn);
                fourth.WillSlice(Written(EncodeStatus.Unresumable, 0, false));
                VideoProcessingAnswer stopped = subject.ProcessVideo(
                    Processing(cut, Other, "job-4", "attempt-4"), withdrawn.Token);
                Assert.Equal(VideoProcessingStatus.Cancelled, stopped.Status);
                Assert.Null(stopped.Scratch);
                Assert.Equal(0, fourth.AbandonCalls);
                Assert.Equal(cleaned, port.CleanupCalls);
                Assert.Equal(3, admission.ReleaseCalls);
                //◆ BoundInference:
                //◆   From:       A resumption while ending is owed.
                //◆   Warrants:   The same key and scratch remain held.
                Assert.Equal("attempt-4", slot.ReadActive().AttemptId);
                Assert.Equal("attempt-4", port.BegunJob.AttemptId);
                Assert.Equal("C:\\mega-scratch\\exec\\attempt-4.mp4", port.BegunJob.ScratchLocator);
                Assert.False(slot.InCall);
            }

            fourth.WillAbandon(Outcome(EncodeStatus.Abandoned));
            port.WillRemoveScratch(CleanupOutcome.Removed);
            VideoProcessingAnswer resumed = subject.ProcessVideo(
                Processing(cut, Other, "job-4", "attempt-4"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, resumed.Status);
            Assert.Equal(VideoPendingReason.AttemptEnded, resumed.Pending);
            Assert.Equal(CleanupOutcome.Removed, resumed.Scratch);
            Assert.Equal(1, fourth.AbandonCalls);
            Assert.Equal(1, fourth.EncodeCalls);
            Assert.Equal(0, fourth.FinalizeCalls);
            Assert.Equal(4, port.BeginCalls);
            Assert.Equal(4, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());

            var fifth = new EncoderSessionPort();
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(Hold());
            port.WillBegin(Outcome(EncodeStatus.Started), fifth);
            fifth.WillSlice(Written(EncodeStatus.Unresumable, 0, false));
            port.WillRetainCompletedAbandon(Outcome(EncodeStatus.Abandoned));
            VideoProcessingAnswer late = subject.ProcessVideo(
                Processing(cut, Other, "job-5", "attempt-5"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, late.Status);
            Assert.Equal(VideoPendingReason.NativeTail, late.Pending);
            Assert.True(port.RetainedReplyHeld, "the arrangement did not actually reserve this owner, so "
                + "nothing below would be about a retained reply at all");
            Assert.Equal(0, port.RetainedDeliveries);
            Assert.Equal(1, fifth.AbandonCalls);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(4, admission.ReleaseCalls);

            port.WillRemoveScratch(CleanupOutcome.Removed);
            VideoProcessingAnswer taken = subject.ProcessVideo(
                Processing(cut, Other, "job-5", "attempt-5"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, taken.Status);
            Assert.Equal(VideoPendingReason.AttemptEnded, taken.Pending);
            Assert.Equal(CleanupOutcome.Removed, taken.Scratch);
            Assert.Equal(2, fifth.AbandonCalls);
            Assert.Equal(1, port.RetainedDeliveries);
            Assert.False(port.RetainedReplyHeld);
            Assert.Equal(1, fifth.EncodeCalls);
            Assert.Equal(5, port.BeginCalls);
            Assert.Equal(5, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());

            var sixth = new EncoderSessionPort();
            int cleanedBeforeEscape = port.CleanupCalls;
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(Hold());
            port.WillBegin(Outcome(EncodeStatus.Started), sixth);
            sixth.WillSlice(Written(EncodeStatus.Unresumable, 0, false));
            var escaped = new InvalidOperationException("the ending call failed");
            sixth.WillFailAbandon(escaped);
            Assert.Same(escaped, Assert.Throws<InvalidOperationException>(
                () => subject.ProcessVideo(Processing(cut, Other, "job-6", "attempt-6"),
                    CancellationToken.None)));
            Assert.False(slot.InCall);
            Assert.Equal("attempt-6", slot.ReadActive().AttemptId);
            Assert.Equal(1, sixth.AbandonCalls);
            Assert.Equal(1, sixth.EncodeCalls);
            Assert.Equal(cleanedBeforeEscape, port.CleanupCalls);
            Assert.Equal(5, admission.ReleaseCalls);

            sixth.WillAbandon(Outcome(EncodeStatus.Abandoned));
            port.WillRemoveScratch(CleanupOutcome.Removed);
            VideoProcessingAnswer afterEscape = subject.ProcessVideo(
                Processing(cut, Other, "job-6", "attempt-6"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, afterEscape.Status);
            Assert.Equal(VideoPendingReason.AttemptEnded, afterEscape.Pending);
            Assert.Equal(CleanupOutcome.Removed, afterEscape.Scratch);
            Assert.Equal(2, sixth.AbandonCalls);
            Assert.Equal(1, sixth.EncodeCalls);
            Assert.Equal(0, sixth.FinalizeCalls);
            Assert.Equal(6, port.BeginCalls);
            Assert.Equal(6, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());

            var healthy = new EncoderSessionPort();
            WillRunHealthy(port, admission, host, healthy, new ContentBinding(4096, Digest), Hold());
            VideoProcessingAnswer verified = subject.ProcessVideo(
                Processing(cut, Other, "job-7", "attempt-7"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, verified.Status);
            Assert.Equal(VideoPendingReason.None, verified.Pending);
            Assert.Equal(7, port.BeginCalls);
            Assert.Equal(1, healthy.EncodeCalls);
            Assert.Equal(1, healthy.FinalizeCalls);
            Assert.Equal(0, healthy.AbandonCalls);
            Assert.Equal(7, admission.ReleaseCalls);
        }

        //◆ Scope:        Exercise an unresumable finalize and Abandon in the same entered turn. Check the prior slice
        //◆               and finalize are not replayed.
        [Fact]
        public void ProcessVideo_OwesTheSameEndingWhenItsFinalizeCannotResume_WithoutReissuingThatFinalize()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Unresumable));
            session.WillAbandon(Outcome(EncodeStatus.Abandoned));
            port.WillRemoveScratch(CleanupOutcome.Removed);

            VideoProcessingAnswer ended = subject.ProcessVideo(Processing(cut), CancellationToken.None);

            Assert.Equal(VideoProcessingStatus.Pending, ended.Status);
            Assert.Equal(VideoPendingReason.AttemptEnded, ended.Pending);
            Assert.Equal(CleanupOutcome.Removed, ended.Scratch);
            Assert.Null(ended.IrrecoverableReason);
            Assert.Null(ended.VerifiedOutput);
            Assert.Equal(1, session.FinalizeCalls);
            Assert.Equal(1, session.AbandonCalls);
            Assert.Equal(1, session.EncodeCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Equal(1, port.CleanupCalls);
            Assert.Equal(Scratch, port.CleanedLocator);
            Assert.False(port.LiveSessionHeld);
            Assert.Null(slot.ReadActive());
            Assert.False(slot.InCall);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
        }

        //◆ Scope:        Refuse a second execution with the same job ID and resume the exact original attempt.
        [Fact]
        public void ProcessVideo_UnfinishedCallRetainsExactAttemptAndExclusion()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Unfinished, 0, false));
            VideoProcessingAnswer tail = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, tail.Status);
            Assert.Equal(VideoPendingReason.NativeTail, tail.Pending);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, admission.ReleaseCalls);

            int sampled = host.SampleCalls;
            VideoProcessingAnswer foreign = subject.ProcessVideo(
                Processing(cut, Other, "job-1", "attempt-1"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, foreign.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, foreign.Pending);
            Assert.Equal(sampled, host.SampleCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, admission.AcquireCalls);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Change the retry's requested locator and windows.
            //◇   Because:    The decode must still use the attempt's first retained inputs and original scratch file.
            var content = new ContentBinding(4096, Digest);
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            ProcessVideoRequest switched = Request(Binding(Execution), Job("job-1"),
                ImmutableArray.Create(Window("w-other", 0, 20000000)), Specification(), Capture(), Terms(),
                "attempt-1", "C:\\mega-scratch\\exec\\switched.mp4", cut);
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.ProcessVideo(switched, CancellationToken.None).Status);
            Assert.Equal(Scratch, port.DecodedTarget.Locator);
            Assert.Equal("C:\\mega-scratch\\exec\\", host.SampledRoot);
            Assert.Equal(1, port.DecodedExpectedFrames);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(1, admission.ReleaseCalls);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold one completed Slice, Finalize or DecodeBack reply in the scripted encoder.
        //◇   Because:    Each case differs only in the retained step. Replaying an earlier step returns Busy and cannot
        //◇               reach a later retained answer.
        //◆ Scope:
        //◆   Covers:     Observe an Unfinished delivery after a scripted completion, including positive reservation and
        //◆               exact consumption.
        //◆   Excludes:   A still-acting body, real Media Foundation timing, and attribution of a real native tail to a
        //◆               particular step.
        [Fact]
        public void ProcessVideo_AResumedCallMustRetrieveTheRetainedFinalizeReply_NotReissueTheSliceBeforeIt()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(Hold());
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            port.WillRetainCompletedFinalize(Outcome(EncodeStatus.Finalized));

            VideoProcessingAnswer tail = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, tail.Status);
            Assert.Equal(VideoPendingReason.NativeTail, tail.Pending);
            Assert.Equal(1, session.EncodeCalls);
            Assert.Equal(1, session.FinalizeCalls);
            Assert.Equal(0, port.DecodeCalls);
            Assert.True(port.RetainedReplyHeld, "the arrangement did not actually reserve this owner, so "
                + "nothing below would be about a retained reply at all");
            Assert.Equal(0, port.RetainedDeliveries);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, admission.ReleaseCalls);

            //◆ BoundInference:
            //◆   From:       The retained Finalize reply.
            //◆   Warrants:   Resume exact Finalize and then verification without replaying the slice.
            var content = new ContentBinding(4096, Digest);
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer resumed = subject.ProcessVideo(Processing(cut), CancellationToken.None);

            Assert.True(session.FinalizeCalls == 2, "the resumption answered " + resumed.Status + "/"
                + resumed.Pending + " after " + session.EncodeCalls + " slice and " + session.FinalizeCalls
                + " finalize calls: it re-issued the slice this owner refuses while holding the completed "
                + "Finalize reply, so that reply is unreachable and this attempt keeps its session, its "
                + "exclusion and the one slot with no remaining route to a terminal answer");
            Assert.Equal(1, session.EncodeCalls);
            Assert.Equal(1, port.RetainedDeliveries);
            Assert.False(port.RetainedReplyHeld);
            Assert.Equal(VideoProcessingStatus.Verified, resumed.Status);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());

            var next = new EncoderSessionPort();
            WillRunHealthy(port, admission, host, next, content, Hold());
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.ProcessVideo(Processing(cut, Execution, "job-2", "attempt-2"),
                    CancellationToken.None).Status);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Assert the independent successor's own slice and finalize calls.
            //◇   Because:    Verified alone could pass after stale phase bypassed both calls and consumed a matching
            //◇               scripted decode.
            Assert.Equal(1, next.EncodeCalls);
            Assert.Equal(1, next.FinalizeCalls);
        }

        //◆ BoundInference:
        //◆   From:       The retained DecodeBack reply.
        //◆   Warrants:   Resume that exact decode. Earlier slice or finalize cannot take it.
        [Fact]
        public void ProcessVideo_AResumedCallMustRetrieveTheRetainedDecodeReply_NotReissueTheSliceBeforeIt()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            var content = new ContentBinding(4096, Digest);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(Hold());
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillRetainCompletedDecode(
                Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));

            VideoProcessingAnswer tail = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, tail.Status);
            Assert.Equal(VideoPendingReason.NativeTail, tail.Pending);
            Assert.Equal(1, session.EncodeCalls);
            Assert.Equal(1, session.FinalizeCalls);
            Assert.Equal(1, port.DecodeCalls);
            Assert.True(port.RetainedReplyHeld, "the arrangement did not actually reserve this owner, so "
                + "nothing below would be about a retained reply at all");
            Assert.Equal(0, port.RetainedDeliveries);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, admission.ReleaseCalls);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            VideoProcessingAnswer resumed = subject.ProcessVideo(Processing(cut), CancellationToken.None);

            Assert.True(port.DecodeCalls == 2, "the resumption answered " + resumed.Status + "/"
                + resumed.Pending + " after " + session.EncodeCalls + " slice, " + session.FinalizeCalls
                + " finalize and " + port.DecodeCalls + " decode calls: it re-issued the slice this owner "
                + "refuses while holding the completed decode reply, so the verification this attempt already "
                + "paid for is unreachable and its custody is kept with no route to a terminal answer");
            Assert.Equal(1, port.RetainedDeliveries);
            Assert.False(port.RetainedReplyHeld);
            Assert.Equal(VideoProcessingStatus.Verified, resumed.Status);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Include the retained Slice as the positive control.
        //◇   Because:    The first resumed operation matches the retained reply here, while the identical initial
        //◇               resumption would stall on later phases.
        [Fact]
        public void ProcessVideo_AResumedCallSelfDeliversARetainedSliceReply_BecauseItReissuesThatStepFirst()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            var content = new ContentBinding(4096, Digest);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(Hold());
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            port.WillRetainCompletedSlice(Written(EncodeStatus.Started, 1, true));

            VideoProcessingAnswer tail = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, tail.Status);
            Assert.Equal(VideoPendingReason.NativeTail, tail.Pending);
            Assert.Equal(1, session.EncodeCalls);
            Assert.Equal(0, session.FinalizeCalls);
            Assert.True(port.RetainedReplyHeld);
            Assert.Equal(0, port.RetainedDeliveries);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer resumed = subject.ProcessVideo(Processing(cut), CancellationToken.None);

            Assert.Equal(VideoProcessingStatus.Verified, resumed.Status);
            Assert.Equal(2, session.EncodeCalls);
            Assert.Equal(1, port.RetainedDeliveries);
            Assert.False(port.RetainedReplyHeld);
            Assert.Equal(1, session.FinalizeCalls);
            Assert.Equal(1, port.DecodeCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            Assert.Equal(VideoRetirementStatus.Retired, subject.Retire(cut, CancellationToken.None).Status);
            Assert.Equal(1, admission.ReleaseCalls);
        }

        //◆ Scope:        Observe caller withdrawal, retained native custody and later cleanup through the exact
        //◆               attempt.
        [Fact]
        public void ProcessVideo_CancellationDoesNotReplayOrAbandonAnActingNativeCall()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            using (var withdrawn = new CancellationTokenSource())
            {
                host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
                admission.WillDecide(Start());
                admission.WillAcquire(hold);
                port.WillBegin(Outcome(EncodeStatus.Started), session);
                session.WillWithdrawDuringSlice(withdrawn);
                session.WillSlice(Written(EncodeStatus.Started, 0, false));
                VideoProcessingAnswer cancelled = subject.ProcessVideo(Processing(cut), withdrawn.Token);
                Assert.Equal(VideoProcessingStatus.Cancelled, cancelled.Status);
                Assert.Null(cancelled.VerifiedOutput);
                Assert.Null(cancelled.IrrecoverableReason);
                Assert.NotNull(slot.ReadActive());
                Assert.Equal(0, session.AbandonCalls);
                Assert.Equal(0, admission.ReleaseCalls);
                Assert.Equal(0, port.CleanupCalls);
                Assert.Equal(1, session.EncodeCalls);
            }

            var content = new ContentBinding(4096, Digest);
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.ProcessVideo(Processing(Live()), CancellationToken.None).Status);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(0, session.AbandonCalls);
        }

        //◆ Scope:        Check unchanged faults and retained custody across escaped opening, slicing and finalize, with
        //◆               later healthy progress.
        [Fact]
        public void ProcessVideo_ThrownNativePortDoesNotDropActualCustody()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            var opening = new InvalidOperationException("the opening call failed");
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillFailBegin(opening);
            Assert.Same(opening, Assert.Throws<InvalidOperationException>(
                () => subject.ProcessVideo(Processing(cut), CancellationToken.None)));
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, admission.ReleaseCalls);
            Assert.Equal(0, port.CleanupCalls);

            var slicing = new InvalidOperationException("the acting slice failed");
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillFailSlice(slicing);
            Assert.Same(slicing, Assert.Throws<InvalidOperationException>(
                () => subject.ProcessVideo(Processing(cut), CancellationToken.None)));
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, session.AbandonCalls);
            Assert.Equal(0, admission.ReleaseCalls);
            Assert.Equal(1, admission.AcquireCalls);

            var ending = new InvalidOperationException("the finalize call failed");
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFailFinalize(ending);
            Assert.Same(ending, Assert.Throws<InvalidOperationException>(
                () => subject.ProcessVideo(Processing(cut), CancellationToken.None)));
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, admission.ReleaseCalls);

            var content = new ContentBinding(4096, Digest);
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
        }

        //◆ Scope:        Check unestablished native replies retain the exact original attempt and established session.
        [Fact]
        public void ProcessVideo_MissingNativeReplyStaysUnknownUntilExactAttemptIsObserved()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(null, null);
            VideoProcessingAnswer missing = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Uncertain, missing.Status);
            Assert.Null(missing.VerifiedOutput);
            Assert.Null(missing.IrrecoverableReason);
            Assert.Null(missing.Scratch);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, port.CleanupCalls);
            Assert.Equal(0, admission.ReleaseCalls);

            Assert.Equal(VideoProcessingStatus.Busy, subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None).Status);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(null);
            Assert.Equal(VideoProcessingStatus.Uncertain,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, session.AbandonCalls);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(null);
            VideoProcessingAnswer unended = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Uncertain, unended.Status);
            Assert.Null(unended.VerifiedOutput);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Equal(0, admission.ReleaseCalls);

            var content = new ContentBinding(4096, Digest);
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);
            Assert.Equal(2, port.BeginCalls);
            Assert.Equal(0, port.CleanupCalls);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use equal total and count with a wrong interior timing sample.
        //◇   Because:    A total-only comparison would verify it. The exact candidate stays available for later
        //◇               observation.
        [Fact]
        public void ProcessVideo_UnestablishedOrInteriorTimingMismatchNeverVerifiesCandidate()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            var content = new ContentBinding(4096, Digest);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(Hold());
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 3999)));
            VideoProcessingAnswer drifted = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Uncertain, drifted.Status);
            Assert.Null(drifted.VerifiedOutput);
            Assert.Null(drifted.IrrecoverableReason);
            Assert.Equal(0, port.CleanupCalls);
            Assert.Equal(0, admission.ReleaseCalls);
            Assert.NotNull(slot.ReadActive());

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Finalized, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 0, new DecodedSample(0, 4000)));
            Assert.Equal(VideoProcessingStatus.Uncertain,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);
            Assert.Equal(0, port.CleanupCalls);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Finalized, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer verified = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, verified.Status);
            Assert.Equal(Scratch, verified.VerifiedOutput.Locator);
            Assert.Same(content, verified.VerifiedOutput.Content);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(3, port.DecodeCalls);
        }

        //◆ Scope:
        //◆   Covers:     Check an independently observed oversize candidate is refused and only its scratch is removed.
        //◆   Excludes:   Publishing, durable completion and disposal of worker-owned inputs.
        [Fact]
        public void ProcessVideo_OutputOverFrozenByteCapIsNeverVerified()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();
            var over = new ContentBinding(MaxVideoBytes + 1, Digest);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, over, 4000, new DecodedSample(0, 4000)));
            port.WillRemoveScratch(CleanupOutcome.Removed);
            VideoProcessingAnswer oversize = subject.ProcessVideo(Processing(cut), CancellationToken.None);

            Assert.Equal(VideoProcessingStatus.Irrecoverable, oversize.Status);
            Assert.Null(oversize.VerifiedOutput);
            Assert.NotNull(oversize.IrrecoverableReason);
            Assert.Equal(CleanupOutcome.Removed, oversize.Scratch);
            Assert.Equal(Scratch, port.CleanedLocator);
            Assert.Equal(1, port.CleanupCalls);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());

            var exact = new ContentBinding(MaxVideoBytes, Digest);
            var next = new EncoderSessionPort();
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(Hold());
            port.WillBegin(Outcome(EncodeStatus.Started), next);
            next.WillSlice(Written(EncodeStatus.Started, 1, true));
            next.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, exact, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer bound = subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, bound.Status);
            Assert.Same(exact, bound.VerifiedOutput.Content);
            Assert.Equal(1, port.CleanupCalls);
        }

        //◆ Scope:        Verify existing output through the scripted exact decode, without raw frames, a fresh encode
        //◆               or an inferred prior digest.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Spell the retired layout id as a literal.
        //◇   Because:    No constant names it any more, and a prefix written before it was retired can still record
        //◇               it, so the case must establish that this exact recorded id is refused rather than that some
        //◇               arbitrary string is.
        [Fact]
        public void VerifyExisting_UsesTheCurrentLayout_AndRefusesTheRetiredOrAnUnknownRule()
        {
            var clock = new ManualClock();
            var port = new EncoderPort();
            var subject = new EncodingAttempt(port, null, null, new EncodeJobSlot(), clock);
            var cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            VideoVerificationRequest initial = Verification(cut);
            var windows = ImmutableArray.Create(Window("w-1", 0, 30000000));
            var content = new ContentBinding(4096, "accepted-content");
            var retired = new VideoVerificationRequest(initial.Binding, initial.Job, windows, initial.Specification,
                initial.Capture, initial.AttemptId, initial.OutputRelativePath, cut, "mp4-mega-encoder-layout-v1");
            var current = new VideoVerificationRequest(initial.Binding, initial.Job, windows, initial.Specification,
                initial.Capture, initial.AttemptId, initial.OutputRelativePath, cut, VideoRules.Mp4V2RuleId);
            var unknown = new VideoVerificationRequest(initial.Binding, initial.Job, windows, initial.Specification,
                initial.Capture, initial.AttemptId, initial.OutputRelativePath, cut, "unknown-layout");

            Assert.Equal(VideoProcessingStatus.Refused, subject.VerifyExisting(retired, CancellationToken.None).Status);
            Assert.Equal(VideoProcessingStatus.Refused, subject.VerifyExisting(unknown, CancellationToken.None).Status);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Null(port.DecodedTarget);

            DecodeBackOutcome compact = Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 12000));
            port.WillDecode(compact);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, subject.VerifyExisting(current, CancellationToken.None).Status);
            Assert.Equal(2, port.DecodedExpectedFrames);
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 2, content, 4000,
                new DecodedSample(0, 11000), new DecodedSample(11000, 1000)));
            Assert.Equal(VideoProcessingStatus.Verified, subject.VerifyExisting(current, CancellationToken.None).Status);
            Assert.Equal(2, port.DecodeCalls);
        }

        [Fact]
        public void VerifyExisting_VerifiesExactPublishedOutputWithoutReencodingOrCopyBack()
        {
            var clock = new ManualClock();
            var port = new EncoderPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, null, null, slot, clock);
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            var content = new ContentBinding(4096, "6e340b9cffb37a989ca544e6bb780a2c78901d3fb33738768511a30617afa01d");
            //◆ BoundInference:
            //◆   From:       A one-second interval at timescale 4000.
            //◆   Warrants:   One sample at presentation zero with duration 4000.
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));

            VideoProcessingAnswer answer = subject.VerifyExisting(Verification(cut), CancellationToken.None);

            Assert.Equal(VideoProcessingStatus.Verified, answer.Status);
            Assert.NotNull(answer.VerifiedOutput);
            Assert.Equal(Output, answer.VerifiedOutput.Locator);
            Assert.Same(content, answer.VerifiedOutput.Content);
            Assert.Equal(VideoPendingReason.None, answer.Pending);
            Assert.Null(answer.IrrecoverableReason);
            Assert.Null(answer.Scratch);
            Assert.Equal(0, port.BeginCalls);
            Assert.Equal(1, port.DecodeCalls);
            Assert.Equal(1, port.DecodedExpectedFrames);
            Assert.Equal(VideoFileLocation.PublishedOutput, port.DecodedTarget.Location);
            Assert.Equal(Output, port.DecodedTarget.Locator);
            Assert.Equal("job-1", port.DecodedTarget.JobId);
            Assert.Equal("attempt-1", port.DecodedTarget.AttemptId);
            Assert.Equal(Execution, port.DecodedTarget.Binding.ExecutionId);
            Assert.Equal(cut.EntryTimestamp, port.DecodedCut.EntryTimestamp);
            Assert.Equal(cut.Bound, port.DecodedCut.Bound);
            Assert.Null(slot.ReadActive());

            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 3999)));
            VideoProcessingAnswer drifted = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Uncertain, drifted.Status);
            Assert.Null(drifted.VerifiedOutput);

            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 2, content, 4000, new DecodedSample(0, 2000),
                new DecodedSample(2000, 2000)));
            VideoProcessingAnswer counted = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, counted.Status);
            Assert.Null(counted.VerifiedOutput);
            Assert.NotNull(counted.IrrecoverableReason);

            port.WillDecode(Decoded(DecodeBackStatus.Undecodable, 0, content, 4000));
            Assert.Equal(VideoProcessingStatus.Irrecoverable,
                subject.VerifyExisting(Verification(cut), CancellationToken.None).Status);

            var over = new ContentBinding(MaxVideoBytes + 1, "4db1c9e4b3f6b2c1a0987654321fedcba0123456789abcdef0123456789abcde");
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, over, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer oversize = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, oversize.Status);
            Assert.Null(oversize.VerifiedOutput);
            Assert.NotNull(oversize.IrrecoverableReason);

            var exact = new ContentBinding(MaxVideoBytes, "9ab0cd12ef3456789abcdef0123456789abcdef0123456789abcdef012345678");
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, exact, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer bound = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, bound.Status);
            Assert.Same(exact, bound.VerifiedOutput.Content);
            Assert.Equal(0, port.BeginCalls);
            Assert.Equal(6, port.DecodeCalls);
        }

        [Fact]
        public void VerifyExisting_RefusesChangedPathWhileOriginalDecodeIsOwed()
        {
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            AssertHeldVerificationRefuses(cut,
                Verification(cut, Execution, "job-1", "attempt-1", "videos/job-1/other.mp4"));
        }

        [Fact]
        public void VerifyExisting_RefusesChangedByteLimitWhileOriginalDecodeIsOwed()
        {
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            var specification = new VideoSpecification(960, 600, 4, 700000, 4095);
            AssertHeldVerificationRefuses(cut,
                Verification(cut, Execution, "job-1", "attempt-1", Output, specification));
        }

        [Fact]
        public void VerifyExisting_BusyRetainsOwedDecodeWithoutClaimingAFreshOne()
        {
            var port = new EncoderPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, null, null, slot, new ManualClock());
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            VideoVerificationRequest original = Verification(cut);

            port.WillDecode(Decoded(DecodeBackStatus.Busy, 0, null, 0));
            Assert.Equal(VideoProcessingStatus.Busy, subject.VerifyExisting(original, CancellationToken.None).Status);
            Assert.Null(slot.ReadActive());

            port.WillDecode(Decoded(DecodeBackStatus.Unfinished, 0, null, 0));
            Assert.Equal(VideoPendingReason.NativeTail, subject.VerifyExisting(original, CancellationToken.None).Pending);
            EncodeJob held = slot.ReadActive();
            Assert.NotNull(held);

            port.WillDecode(Decoded(DecodeBackStatus.Busy, 0, null, 0));
            Assert.Equal(VideoProcessingStatus.Busy, subject.VerifyExisting(original, CancellationToken.None).Status);
            Assert.Same(held, slot.ReadActive());
            VideoVerificationRequest other =
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4");
            Assert.Equal(VideoProcessingStatus.Busy, subject.VerifyExisting(other, CancellationToken.None).Status);
            Assert.Equal(3, port.DecodeCalls);

            var content = new ContentBinding(4096, Digest);
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer completed = subject.VerifyExisting(original, CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, completed.Status);
            Assert.Equal(Output, completed.VerifiedOutput.Locator);
            Assert.Same(content, completed.VerifiedOutput.Content);
            Assert.Null(slot.ReadActive());
            Assert.Equal(4, port.DecodeCalls);
        }

        [Fact]
        public void ProcessVideo_CannotTakeTheSameAttemptFromAnOwedPublishedDecode()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            VideoVerificationRequest original = Verification(cut);

            port.WillDecode(Decoded(DecodeBackStatus.Unfinished, 0, null, 0));
            Assert.Equal(VideoPendingReason.NativeTail, subject.VerifyExisting(original, CancellationToken.None).Pending);
            EncodeJob held = slot.ReadActive();
            Assert.NotNull(held);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Defer(VideoPendingReason.Unknown));
            VideoProcessingAnswer busy = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, busy.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, busy.Pending);
            Assert.Equal(0, host.SampleCalls);
            Assert.Equal(0, admission.DecideCalls);
            Assert.Same(held, slot.ReadActive());

            var content = new ContentBinding(4096, Digest);
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer completed = subject.VerifyExisting(original, CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, completed.Status);
            Assert.Same(content, completed.VerifiedOutput.Content);
            Assert.Null(slot.ReadActive());
            Assert.Equal(2, port.DecodeCalls);
        }

        private static void AssertHeldVerificationRefuses(MonotonicCut cut, VideoVerificationRequest changed)
        {
            var port = new EncoderPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, null, null, slot, new ManualClock());
            VideoVerificationRequest original = Verification(cut);

            port.WillDecode(Decoded(DecodeBackStatus.Unfinished, 0, null, 0));
            Assert.Equal(VideoPendingReason.NativeTail, subject.VerifyExisting(original, CancellationToken.None).Pending);
            EncodeJob held = slot.ReadActive();
            Assert.NotNull(held);

            var content = new ContentBinding(4096, Digest);
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            Assert.Equal(VideoProcessingStatus.Refused, subject.VerifyExisting(changed, CancellationToken.None).Status);
            Assert.Same(held, slot.ReadActive());
            Assert.Equal(1, port.DecodeCalls);

            VideoProcessingAnswer completed = subject.VerifyExisting(original, CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, completed.Status);
            Assert.Equal(Output, completed.VerifiedOutput.Locator);
            Assert.Same(content, completed.VerifiedOutput.Content);
            Assert.Equal(Output, port.DecodedTarget.Locator);
            Assert.Equal(1, port.DecodedExpectedFrames);
            Assert.Null(slot.ReadActive());
            Assert.Equal(2, port.DecodeCalls);
        }

        //◆ Scope:
        //◆   Covers:     Observe pre-native refusal of incomplete identities, invalid path forms and unrepresentable
        //◆               windows.
        //◆   Excludes:   Whether an otherwise complete binding names the native port's configured source root.
        [Fact]
        public void VerifyExisting_RefusesForeignBindingAndUnauthorizedFinalPath()
        {
            var clock = new ManualClock();
            var port = new EncoderPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, null, null, slot, clock);
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            ImmutableArray<WindowFact> windows = Windows();
            VideoSpecification specification = Specification();
            CaptureTerms capture = Capture();
            var binding = new ExecutionBinding(new StorageRoot("C:\\mega-root"), Execution, "activation-1");
            VideoJob job = Job("job-1");

            Assert.Equal(VideoProcessingStatus.Refused, subject.VerifyExisting(null, CancellationToken.None).Status);
            VideoVerificationRequest[] unbound =
            {
                Verification(null, job, windows, specification, capture, "attempt-1", Output, cut),
                Verification(new ExecutionBinding(null, Execution, "activation-1"), job, windows,
                    specification, capture, "attempt-1", Output, cut),
                Verification(new ExecutionBinding(new StorageRoot(""), Execution, "activation-1"), job,
                    windows, specification, capture, "attempt-1", Output, cut),
                Verification(new ExecutionBinding(new StorageRoot("C:\\mega-root"), "", "activation-1"),
                    job, windows, specification, capture, "attempt-1", Output, cut),
                Verification(new ExecutionBinding(new StorageRoot("C:\\mega-root"), Execution, null),
                    job, windows, specification, capture, "attempt-1", Output, cut),
                Verification(binding, null, windows, specification, capture, "attempt-1", Output, cut),
                Verification(binding, Job(""), windows, specification, capture, "attempt-1", Output, cut),
                Verification(binding, job, windows, specification, capture, "", Output, cut),
                Verification(binding, job, windows, null, capture, "attempt-1", Output, cut),
                Verification(binding, job, windows, specification, null, "attempt-1", Output, cut),
                Verification(binding, job, default(ImmutableArray<WindowFact>), specification, capture,
                    "attempt-1", Output, cut),
                Verification(binding, job, ImmutableArray.Create(Window("w-1", 10000000, 0)),
                    specification, capture, "attempt-1", Output, cut)
            };
            foreach (VideoVerificationRequest request in unbound)
                Assert.Equal(VideoProcessingStatus.Refused, subject.VerifyExisting(request, CancellationToken.None).Status);

            string[] unauthorized =
            {
                null, "", "\\videos\\a.mp4", "/videos/a.mp4", "C:\\videos\\a.mp4", "C:a.mp4", "..\\a.mp4",
                "videos/../../a.mp4", "videos/./a.mp4", "videos//a.mp4", "videos\\a:b.mp4", "videos/a.mp4/"
            };
            foreach (string path in unauthorized)
                Assert.Equal(VideoProcessingStatus.Refused, subject.VerifyExisting(
                    Verification(binding, job, windows, specification, capture, "attempt-1", path, cut),
                    CancellationToken.None).Status);

            Assert.Equal(VideoProcessingStatus.Expired, subject.VerifyExisting(
                Verification(new MonotonicCut(0L, TimeSpan.Zero)), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(VideoProcessingStatus.Cancelled,
                    subject.VerifyExisting(Verification(cut), withdrawn.Token).Status);
            }

            Assert.Equal(0, port.DecodeCalls);
            Assert.Equal(0, port.BeginCalls);
            Assert.Null(slot.ReadActive());
            var content = new ContentBinding(2048, "11223344556677889900aabbccddeeff11223344556677889900aabbccddeeff");
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.VerifyExisting(Verification(cut), CancellationToken.None).Status);
            Assert.Equal(1, port.DecodeCalls);
        }

        //◆ Scope:
        //◆   Covers:     Observe exact per-call decode targets and returned custody through the scripted seam.
        //◆               Unavailable cannot promote an earlier digest.
        //◆   Excludes:   Physical file sharing. The independent native held-read case checks one stable hash, parse and
        //◆               decode across write/delete contention.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use an earlier verified digest, unavailable and unfinished replies, then another healthy exact
        //◇               decode.
        //◇   Because:    The sequence separates fresh evidence from a stale digest and witnesses slot retention while
        //◇               work may act.
        [Fact]
        public void VerifyExisting_UnavailableDecodeNeverPromotesPriorDigestToVerified()
        {
            var clock = new ManualClock();
            var port = new EncoderPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, null, null, slot, clock);
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            var content = new ContentBinding(4096, "6e340b9cffb37a989ca544e6bb780a2c78901d3fb33738768511a30617afa01d");

            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.VerifyExisting(Verification(cut), CancellationToken.None).Status);

            port.WillDecode(Decoded(DecodeBackStatus.Unavailable, 0, null, 0));
            VideoProcessingAnswer unavailable = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, unavailable.Status);
            Assert.Equal(VideoPendingReason.IoFailure, unavailable.Pending);
            Assert.Null(unavailable.VerifiedOutput);
            Assert.Null(unavailable.IrrecoverableReason);

            port.WillDecode(null);
            VideoProcessingAnswer missing = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Uncertain, missing.Status);
            Assert.Null(missing.VerifiedOutput);

            port.WillDecode(Decoded(DecodeBackStatus.Unfinished, 0, null, 0));
            VideoProcessingAnswer unfinished = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, unfinished.Status);
            Assert.Equal(VideoPendingReason.NativeTail, unfinished.Pending);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal("attempt-1", slot.ReadActive().AttemptId);
            VideoProcessingAnswer foreign = subject.VerifyExisting(
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, foreign.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, foreign.Pending);
            Assert.Equal(4, port.DecodeCalls);

            var fault = new InvalidOperationException("the native decode failed");
            port.WillFailDecode(fault);
            Assert.Same(fault, Assert.Throws<InvalidOperationException>(
                () => subject.VerifyExisting(Verification(cut), CancellationToken.None)));
            Assert.NotNull(slot.ReadActive());

            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer healthy = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, healthy.Status);
            Assert.Same(content, healthy.VerifiedOutput.Content);
            Assert.Null(slot.ReadActive());
            Assert.Equal(0, port.BeginCalls);
            Assert.Equal(6, port.DecodeCalls);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Throw once from the first terminal release and observe the exact token before a successful
        //◇               retry.
        //◇   Because:    The caller must keep the attempt and token until release returns. Dropping the token early
        //◇               could let later retirement claim success while exclusion still stands.
        //◆ Scope:
        //◆   Covers:     Exercise the escaped admission-port contract.
        //◆   Excludes:   A real FileStream close failure. The exclusion-custody retro16 probe reproduced no such
        //◆               ordinary failure.
        [Fact]
        public void ProcessVideo_EscapedReleaseKeepsTheExactHoldUntilAReleaseActuallyReturns()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            var content = new ContentBinding(4096, Digest);
            ExclusionAnswer hold = Hold();

            WillRunHealthy(port, admission, host, session, content, hold);
            var fault = new InvalidOperationException("the exclusion port could not establish this release");
            admission.WillFailRelease(fault);

            InvalidOperationException escaped = Assert.Throws<InvalidOperationException>(
                () => subject.ProcessVideo(Processing(cut), CancellationToken.None));
            Assert.Same(fault, escaped);

            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal("attempt-1", slot.ReadActive().AttemptId);
            Assert.False(slot.InCall);

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));

            VideoProcessingAnswer again = subject.ProcessVideo(Processing(cut), CancellationToken.None);

            Assert.Equal(VideoProcessingStatus.Verified, again.Status);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(2, admission.ReleaseCalls);
            Assert.Same(hold, admission.Releases[0]);
            Assert.Same(hold, admission.Releases[1]);
            Assert.Null(slot.ReadActive());
            Assert.False(slot.InCall);
        }

        //◆ Scope:        Apply the same token-retention rule during retirement. The next retirement repeats only the
        //◆               previously unestablished release.
        [Fact]
        public void Retire_EscapedReleaseClaimsNoRetirementAndOffersTheSameHoldAgain()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Unfinished, 0, false));
            Assert.Equal(VideoProcessingStatus.Pending,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);
            Assert.NotNull(slot.ReadActive());
            Assert.False(slot.InCall);
            Assert.Equal(0, admission.ReleaseCalls);

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            var fault = new InvalidOperationException("the exclusion port could not establish this release");
            admission.WillFailRelease(fault);
            InvalidOperationException escaped = Assert.Throws<InvalidOperationException>(
                () => subject.Retire(cut, CancellationToken.None));
            Assert.Same(fault, escaped);

            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal("attempt-1", slot.ReadActive().AttemptId);

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            VideoRetirement retired = subject.Retire(cut, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Retired, retired.Status);
            Assert.Null(retired.AttemptId);
            Assert.Equal(2, admission.ReleaseCalls);
            Assert.Same(hold, admission.Releases[0]);
            Assert.Same(hold, admission.Releases[1]);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Null(slot.ReadActive());
            Assert.False(slot.InCall);
        }

        //◆ BoundInference:
        //◆   From:       Acquire throws without returning a token.
        //◆   Warrants:   The attempt's tenure remains unknown and no further acquisition is admitted. Retirement keeps
        //◆               that exact attempt and cannot claim Retired, even after the native join. A separate instance
        //◆               remains eligible to progress.
        [Fact]
        public void ProcessVideo_EscapedAcquireLeavesAnUnknownTenureThatNeverRetiresOrReacquires()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            var fault = new InvalidOperationException("the exclusion port could not establish this acquisition");
            admission.WillFailAcquire(fault);

            InvalidOperationException escaped = Assert.Throws<InvalidOperationException>(
                () => subject.ProcessVideo(Processing(cut), CancellationToken.None));
            Assert.Same(fault, escaped);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(0, admission.ReleaseCalls);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal("attempt-1", slot.ReadActive().AttemptId);
            Assert.False(slot.InCall);
            Assert.Equal(0, port.BeginCalls);

            int sampled = host.SampleCalls;
            int decided = admission.DecideCalls;
            VideoProcessingAnswer repeated = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Uncertain, repeated.Status);
            Assert.Equal(VideoPendingReason.None, repeated.Pending);
            Assert.Null(repeated.VerifiedOutput);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(0, admission.ReleaseCalls);
            Assert.Equal(sampled, host.SampleCalls);
            Assert.Equal(decided, admission.DecideCalls);
            Assert.Equal(0, port.BeginCalls);
            Assert.NotNull(slot.ReadActive());

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Ask verification for the exact attempt with unknown acquisition.
            //◇   Because:    It must return without decode and preserve the original active object, or retirement could
            //◇               owe a replacement instead of the possibly held scope.
            EncodeJob entered = slot.ReadActive();
            VideoProcessingAnswer checked0 = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Uncertain, checked0.Status);
            Assert.Equal(VideoPendingReason.None, checked0.Pending);
            Assert.Null(checked0.VerifiedOutput);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Same(entered, slot.ReadActive());
            Assert.False(slot.InCall);

            VideoProcessingAnswer elsewhere = subject.VerifyExisting(
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4"),
                CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, elsewhere.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, elsewhere.Pending);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Same(entered, slot.ReadActive());

            VideoProcessingAnswer newcomer = subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, newcomer.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, newcomer.Pending);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(0, port.BeginCalls);
            Assert.Same(entered, slot.ReadActive());

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            VideoRetirement failed = subject.Retire(cut, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Failed, failed.Status);
            Assert.Equal("attempt-1", failed.AttemptId);
            Assert.Equal(Execution, failed.Binding.ExecutionId);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, admission.ReleaseCalls);

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            VideoRetirement still = subject.Retire(cut, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Failed, still.Status);
            Assert.Equal("attempt-1", still.AttemptId);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, admission.ReleaseCalls);
            Assert.Equal(2, port.RetireCalls);

            var freshPort = new EncoderPort();
            var freshAdmission = new AdmissionPort();
            var freshHost = new HostObservationPort();
            var freshSession = new EncoderSessionPort();
            var freshSlot = new EncodeJobSlot();
            var healthy = new EncodingAttempt(freshPort, freshAdmission, freshHost, freshSlot, new ManualClock());
            var content = new ContentBinding(4096, Digest);
            ExclusionAnswer hold = Hold();
            WillRunHealthy(freshPort, freshAdmission, freshHost, freshSession, content, hold);
            Assert.Equal(VideoProcessingStatus.Verified,
                healthy.ProcessVideo(Processing(cut), CancellationToken.None).Status);
            Assert.Equal(1, freshAdmission.AcquireCalls);
            Assert.Equal(1, freshAdmission.ReleaseCalls);
            Assert.Same(hold, freshAdmission.LastReleased);
            Assert.Null(freshSlot.ReadActive());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Make the opening fail without a session, then let its scratch removal succeed and its hold
        //◇               release escape.
        //◇   Because:    The remaining exact hold alone must make verification Busy. Clearing the attempt would let a
        //◇               different job borrow a scope it never acquired.
        [Fact]
        public void ProcessVideo_EscapedReleaseWithNoSessionKeepsTheTokenAndRefusesEveryOtherRoute()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.StartupFailed), null);
            port.WillRemoveScratch(CleanupOutcome.Removed);
            var fault = new InvalidOperationException("the exclusion port could not establish this release");
            admission.WillFailRelease(fault);

            Assert.Same(fault, Assert.Throws<InvalidOperationException>(
                () => subject.ProcessVideo(Processing(cut), CancellationToken.None)));
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.Equal(1, port.CleanupCalls);
            EncodeJob entered = slot.ReadActive();
            Assert.NotNull(entered);
            Assert.Equal("attempt-1", entered.AttemptId);

            VideoProcessingAnswer busy = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, busy.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, busy.Pending);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Same(entered, slot.ReadActive());

            VideoProcessingAnswer elsewhere = subject.VerifyExisting(
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4"),
                CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, elsewhere.Status);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Same(entered, slot.ReadActive());

            VideoProcessingAnswer newcomer = subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, newcomer.Status);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Same(entered, slot.ReadActive());

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            port.WillBegin(Outcome(EncodeStatus.StartupFailed), null);
            port.WillRemoveScratch(CleanupOutcome.Removed);
            VideoProcessingAnswer settled = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Unavailable, settled.Status);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(2, admission.ReleaseCalls);
            Assert.Same(hold, admission.Releases[0]);
            Assert.Same(hold, admission.Releases[1]);
            Assert.Null(slot.ReadActive());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Advance the manual clock or withdraw at the scripted release return.
        //◇   Because:    The test isolates this unit's elapsed-first delivery after established cleanup, without a
        //◇               sleep or an OS shim.
        //◆ BoundInference:
        //◆   From:       Release returns but the original retirement cut or token ends.
        //◆   Warrants:   This attempt remains held for later delivery, while the completed release is never replayed.
        [Fact]
        public void Retire_ClassifiesTheOriginalCutAfterItsOwnReleaseAndKeepsTheAttemptForALaterRetirement()
        {
            var clock = new ManualClock();
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var session = new EncoderSessionPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, clock);
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Unfinished, 0, false));
            Assert.Equal(VideoProcessingStatus.Pending,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            admission.WhenReleased(() => clock.Advance(TimeSpan.FromMinutes(5)));
            VideoRetirement late = subject.Retire(cut, CancellationToken.None);

            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.Equal(VideoRetirementStatus.Expired, late.Status);
            Assert.Equal("attempt-1", late.AttemptId);
            Assert.Equal(Execution, late.Binding.ExecutionId);
            EncodeJob kept = slot.ReadActive();
            Assert.NotNull(kept);

            MonotonicCut fresh = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            VideoProcessingAnswer restarted = subject.ProcessVideo(Processing(fresh), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Refused, restarted.Status);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Same(kept, slot.ReadActive());
            VideoProcessingAnswer rechecked = subject.VerifyExisting(Verification(fresh), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Refused, rechecked.Status);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Same(kept, slot.ReadActive());

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            VideoRetirement done = subject.Retire(fresh, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Retired, done.Status);
            Assert.Null(done.AttemptId);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());
            Assert.Equal(2, port.RetireCalls);

            var otherPort = new EncoderPort();
            var otherAdmission = new AdmissionPort();
            var otherHost = new HostObservationPort();
            var otherSession = new EncoderSessionPort();
            var otherSlot = new EncodeJobSlot();
            var withdrawnOwner = new EncodingAttempt(otherPort, otherAdmission, otherHost, otherSlot,
                new ManualClock());
            ExclusionAnswer otherHold = Hold();
            otherHost.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            otherAdmission.WillDecide(Start());
            otherAdmission.WillAcquire(otherHold);
            otherPort.WillBegin(Outcome(EncodeStatus.Started), otherSession);
            otherSession.WillSlice(Written(EncodeStatus.Unfinished, 0, false));
            Assert.Equal(VideoProcessingStatus.Pending,
                withdrawnOwner.ProcessVideo(Processing(cut), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                otherPort.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
                otherAdmission.WhenReleased(withdrawn.Cancel);
                VideoRetirement cancelled = withdrawnOwner.Retire(cut, withdrawn.Token);
                Assert.Equal(VideoRetirementStatus.Cancelled, cancelled.Status);
                Assert.Equal("attempt-1", cancelled.AttemptId);
                Assert.Equal(1, otherAdmission.ReleaseCalls);
                Assert.Same(otherHold, otherAdmission.LastReleased);
                Assert.NotNull(otherSlot.ReadActive());
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Remove every other guard by arranging no session and a completed hold release before the late
        //◇               retirement answer.
        //◇   Because:    Closed admission alone must prevent fresh processing or verification from restarting work or
        //◇               discarding the terminal delivery.
        //◆ Scope:
        //◆   Covers:     Exercise the port-boundary protocol.
        //◆   Excludes:   Native FileStream close behavior.
        [Fact]
        public void Retire_AfterLateCleanupWithNoSessionRefusesBothEntrancesAndStillDeliversOnce()
        {
            var clock = new ManualClock();
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, clock);
            MonotonicCut cut = Live();
            ExclusionAnswer hold = Hold();

            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.StartupFailed), null);
            port.WillRemoveScratch(CleanupOutcome.Remaining);
            VideoProcessingAnswer owed = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, owed.Status);
            Assert.Equal(VideoPendingReason.NativeTail, owed.Pending);
            Assert.Equal(CleanupOutcome.Remaining, owed.Scratch);
            Assert.Equal(0, admission.ReleaseCalls);
            Assert.NotNull(slot.ReadActive());

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            port.WillRemoveScratch(CleanupOutcome.AlreadyAbsent);
            admission.WhenReleased(() => clock.Advance(TimeSpan.FromMinutes(5)));
            VideoRetirement late = subject.Retire(cut, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Expired, late.Status);
            Assert.Equal("attempt-1", late.AttemptId);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            EncodeJob kept = slot.ReadActive();
            Assert.NotNull(kept);

            MonotonicCut fresh = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            VideoProcessingAnswer restarted = subject.ProcessVideo(Processing(fresh), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Refused, restarted.Status);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(2, port.CleanupCalls);
            Assert.Same(kept, slot.ReadActive());

            VideoProcessingAnswer rechecked = subject.VerifyExisting(Verification(fresh), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Refused, rechecked.Status);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Same(kept, slot.ReadActive());

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            VideoRetirement done = subject.Retire(fresh, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Retired, done.Status);
            Assert.Null(done.AttemptId);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());
            Assert.Equal(2, port.RetireCalls);
        }

        //◆ Scope:        Check elapsed and withdrawn retirement preserve the exact attempt and exclusion until the
        //◆               native owner reports physical completion.
        [Fact]
        public void Retire_KeepsOwedNativeCustodyUntilThreadCallbacksAndTeardownActuallyJoin()
        {
            var clock = new ManualClock();
            var port = new EncoderPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, null, null, slot, clock);
            MonotonicCut live = new MonotonicCut(0L, TimeSpan.FromSeconds(30));

            port.WillDecode(Decoded(DecodeBackStatus.Unfinished, 0, null, 0));
            Assert.Equal(VideoProcessingStatus.Pending,
                subject.VerifyExisting(Verification(live), CancellationToken.None).Status);
            Assert.NotNull(slot.ReadActive());

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Owed, null));
            VideoRetirement owed = subject.Retire(live, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Owed, owed.Status);
            Assert.Equal(Execution, owed.Binding.ExecutionId);
            Assert.Equal("job-1", owed.JobId);
            Assert.Equal("attempt-1", owed.AttemptId);
            Assert.Equal(live.EntryTimestamp, port.RetiredCut.EntryTimestamp);
            Assert.NotNull(slot.ReadActive());

            MonotonicCut ended = new MonotonicCut(0L, TimeSpan.Zero);
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Expired, null));
            VideoRetirement expired = subject.Retire(ended, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Expired, expired.Status);
            Assert.Equal("attempt-1", expired.AttemptId);
            Assert.NotNull(slot.ReadActive());

            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Owed, null));
                VideoRetirement cancelled = subject.Retire(live, withdrawn.Token);
                Assert.Equal(VideoRetirementStatus.Cancelled, cancelled.Status);
                Assert.Equal("attempt-1", cancelled.AttemptId);
                Assert.NotNull(slot.ReadActive());
            }

            EncodeJob acting = slot.ReadActive();
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Owed, acting));
            Assert.Equal("attempt-1", subject.Retire(live, CancellationToken.None).AttemptId);

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            VideoRetirement retired = subject.Retire(live, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Retired, retired.Status);
            Assert.Null(retired.Binding);
            Assert.Null(retired.JobId);
            Assert.Null(retired.AttemptId);
            Assert.Null(slot.ReadActive());
            Assert.Equal(5, port.RetireCalls);
        }

        //◆ Scope:        Check closure refuses the held attempt and foreign attempts alike while retirement can still
        //◆               drain the exact held work.
        [Fact]
        public void Retire_ClosesNewAdmissionWithoutStoppingRequiredOwnedCleanup()
        {
            var clock = new ManualClock();
            var port = new EncoderPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, null, null, slot, clock);
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));

            port.WillDecode(Decoded(DecodeBackStatus.Unfinished, 0, null, 0));
            subject.VerifyExisting(Verification(cut), CancellationToken.None);
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Owed, null));
            Assert.Equal(VideoRetirementStatus.Owed, subject.Retire(cut, CancellationToken.None).Status);

            EncodeJob held = slot.ReadActive();
            Assert.NotNull(held);
            Assert.Equal("attempt-1", held.AttemptId);

            VideoProcessingAnswer foreign = subject.VerifyExisting(
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Refused, foreign.Status);
            Assert.Equal(1, port.DecodeCalls);
            Assert.Same(held, slot.ReadActive());

            VideoProcessingAnswer own = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Refused, own.Status);
            Assert.Equal(1, port.DecodeCalls);
            Assert.Same(held, slot.ReadActive());

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            Assert.Equal(VideoRetirementStatus.Retired, subject.Retire(cut, CancellationToken.None).Status);
            Assert.Null(slot.ReadActive());
            Assert.Equal(1, port.DecodeCalls);
            Assert.Equal(0, port.BeginCalls);

            VideoProcessingAnswer later = subject.VerifyExisting(
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Refused, later.Status);
            Assert.Equal(1, port.DecodeCalls);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold an entered protocol call in a controlled port while the native port reports Retired.
        //◇   Because:    The protocol must observe its own turn still acting, even after the mechanism has joined.
        //◆ Scope:
        //◆   Covers:     Exercise an owned rendezvous and slot interleaving.
        //◆   Excludes:   Media Foundation, host sampling and native exclusion implementation.
        [Fact]
        public void Retire_DoesNotRetireThisOwner_WhileItsOwnAdmittedCallStillActsPastTheNativeReturn()
        {
            var clock = new ManualClock();
            var port = new EncoderPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, null, null, slot, clock);
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            var content = new ContentBinding(4096, "6e340b9cffb37a989ca544e6bb780a2c78901d3fb33738768511a30617afa01d");
            VideoProcessingAnswer held = null;
            Exception escaped = null;
            bool returned = false;

            using (var entered = new ManualResetEventSlim(false))
            using (var release = new ManualResetEventSlim(false))
            {
                port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
                port.WillHoldDecode(entered, release, TimeSpan.FromSeconds(20));
                var caller = new Thread(() =>
                {
                    try { held = subject.VerifyExisting(Verification(cut), CancellationToken.None); }
                    catch (Exception thrown) { escaped = thrown; }
                });
                caller.IsBackground = true;
                try
                {
                    caller.Start();
                    Assert.True(entered.Wait(TimeSpan.FromSeconds(20)), "the admitted call never reached the port");
                    Assert.True(slot.InCall);

                    port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
                    VideoRetirement duringCall = subject.Retire(cut, CancellationToken.None);
                    Assert.Equal(VideoRetirementStatus.Owed, duringCall.Status);
                    Assert.Equal("job-1", duringCall.JobId);
                    Assert.Equal("attempt-1", duringCall.AttemptId);
                    Assert.NotNull(slot.ReadActive());
                    Assert.True(slot.InCall);
                }
                //◆ Duty:
                //◆   Actor:      The case.
                //◆   Do:         Release the held port and join its caller on every exit, including assertion failure.
                finally
                {
                    release.Set();
                    returned = caller.Join(TimeSpan.FromSeconds(20));
                }
            }

            Assert.True(returned, "the held caller did not return within its bound");
            Assert.Null(escaped);
            Assert.NotNull(held);
            Assert.Equal(VideoProcessingStatus.Verified, held.Status);
            Assert.Same(content, held.VerifiedOutput.Content);
            Assert.False(slot.InCall);
            Assert.Null(slot.ReadActive());

            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            VideoRetirement after = subject.Retire(cut, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Retired, after.Status);
            Assert.Null(after.AttemptId);

            Assert.Equal(VideoProcessingStatus.Refused, subject.VerifyExisting(
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4"),
                CancellationToken.None).Status);
            Assert.Equal(0, port.BeginCalls);
            Assert.Equal(1, port.DecodeCalls);
            Assert.Equal(2, port.RetireCalls);
        }

        private static MonotonicCut Live() { return new MonotonicCut(0L, TimeSpan.FromSeconds(30)); }

        private static MonotonicCut Ended() { return new MonotonicCut(0L, TimeSpan.Zero); }

        private static ExecutionBinding Binding(string executionId)
        {
            return new ExecutionBinding(new StorageRoot("C:\\mega-root"), executionId, "activation-1");
        }

        private static AdmissionTerms Terms()
        {
            return new AdmissionTerms(90, 95, "mega-encoder-scope", TimeSpan.FromSeconds(60));
        }

        private static ProcessVideoRequest Processing(MonotonicCut cut)
        {
            return Processing(cut, Execution, "job-1", "attempt-1");
        }

        private static ProcessVideoRequest Processing(MonotonicCut cut, string executionId, string jobId,
            string attemptId)
        {
            return Request(Binding(executionId), Job(jobId), Windows(), Specification(), Capture(), Terms(),
                attemptId, attemptId == "attempt-1" ? Scratch : "C:\\mega-scratch\\exec\\" + attemptId + ".mp4", cut);
        }

        //◆ Invariant:    Ordinary requests explicitly state empty observed losses. The unestablished-loss case supplies
        //◆               default itself.
        private static ProcessVideoRequest Request(ExecutionBinding binding, VideoJob job,
            ImmutableArray<WindowFact> windows, VideoSpecification specification, CaptureTerms capture,
            AdmissionTerms admission, string attemptId, string scratchLocator, MonotonicCut cut,
            ImmutableArray<MissingExtent>? losses = null)
        {
            return new ProcessVideoRequest(binding, job, windows,
                losses ?? ImmutableArray<MissingExtent>.Empty, specification, capture, admission, attemptId,
                scratchLocator, cut);
        }

        private static CaptureTerms Cadence(TimeSpan sampleCadence)
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(250), 960, 600, 55, 196608, TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368, 2097152, sampleCadence, 10000);
        }

        private static MachineSample Machine(Disposition cpuState, double cpuPercent, Disposition diskState,
            long freeDiskBytes)
        {
            return new MachineSample(new Measured<double>(cpuState, cpuPercent),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(10)),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(40)),
                new Measured<long>(Disposition.Observed, 4294967296L),
                new Measured<long>(Disposition.Observed, 2147483648L),
                new Measured<long>(diskState, freeDiskBytes), ImmutableArray<OwnProcessSample>.Empty, Point(0));
        }

        private static MachineSampleResult Found(MachineSample sample)
        {
            return new MachineSampleResult(ReadingStatus.Found, sample);
        }

        private static MachineSampleResult Reading(ReadingStatus status)
        {
            return new MachineSampleResult(status, null);
        }

        private static AdmissionDecision Start()
        {
            return new AdmissionDecision(AdmissionDecisionKind.Start, VideoPendingReason.None);
        }

        private static AdmissionDecision Continue()
        {
            return new AdmissionDecision(AdmissionDecisionKind.Continue, VideoPendingReason.None);
        }

        private static AdmissionDecision Pause()
        {
            return new AdmissionDecision(AdmissionDecisionKind.Pause, VideoPendingReason.Cpu);
        }

        private static AdmissionDecision Defer(VideoPendingReason reason)
        {
            return new AdmissionDecision(AdmissionDecisionKind.Defer, reason);
        }

        private static ExclusionAnswer Hold()
        {
            return new ExclusionAnswer(ExclusionStatus.Held, "mega-encoder-scope");
        }

        private static EncodeOutcome Outcome(EncodeStatus status)
        {
            return new EncodeOutcome(status, Scratch, null, null, null);
        }

        private static EncodeSlice Written(EncodeStatus status, int framesWritten, bool allFramesWritten)
        {
            return new EncodeSlice(status, framesWritten, allFramesWritten);
        }

        //◆ Scope:
        //◆   Covers:     Script one complete healthy encode and matching decode.
        //◆   Excludes:   Scratch removal or publication.
        private static void WillRunHealthy(EncoderPort port, AdmissionPort admission, HostObservationPort host,
            EncoderSessionPort session, ContentBinding content, ExclusionAnswer hold)
        {
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
        }

        private static VideoVerificationRequest Verification(MonotonicCut cut)
        {
            return Verification(cut, Execution, "job-1", "attempt-1", Output);
        }

        private static VideoVerificationRequest Verification(MonotonicCut cut, string executionId, string jobId,
            string attemptId, string output, VideoSpecification specification = null)
        {
            var binding = new ExecutionBinding(new StorageRoot("C:\\mega-root"), executionId, "activation-1");
            return Verification(binding, Job(jobId), Windows(), specification ?? Specification(), Capture(),
                attemptId, output, cut);
        }

        //◆ Scope:        Arranges a verification request of the one supported layout rule.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Name the rule here rather than in each row.
        //◇   Because:    The rule is the supported one in every row, so each refusal row stays attributable to its
        //◇               own named fault. The retired and unknown ids are named at their own case.
        private static VideoVerificationRequest Verification(ExecutionBinding binding, VideoJob job,
            ImmutableArray<WindowFact> windows, VideoSpecification specification, CaptureTerms capture,
            string attemptId, string output, MonotonicCut cut)
        {
            return new VideoVerificationRequest(binding, job, windows, specification, capture, attemptId, output,
                cut, VideoRules.Mp4V2RuleId);
        }

        private static DecodeBackOutcome Decoded(DecodeBackStatus status, int frames, ContentBinding binding,
            long timescale, params DecodedSample[] samples)
        {
            return new DecodeBackOutcome(status, frames, binding, ImmutableArray.Create(samples), timescale);
        }

        private static VideoJob Job(string jobId)
        {
            return new VideoJob(jobId, "profile-attempt", "mega-clock-attempt", 0, 10000000,
                ImmutableArray.Create("w-1"));
        }

        private static VideoSpecification Specification()
        {
            return new VideoSpecification(960, 600, 4, 700000, MaxVideoBytes);
        }

        private static CaptureTerms Capture()
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(250), 960, 600, 55, 196608, TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368, 2097152, TimeSpan.FromSeconds(1), 10000);
        }

        private static ImmutableArray<WindowFact> Windows()
        {
            return ImmutableArray.Create(Window("w-1", 0, 10000000));
        }

        private static WindowFact Window(string windowId, long from, long to)
        {
            var frame = new FrameReference("occurrence-" + windowId, "frames/frame.jpg", new ContentBinding(10, "ab"),
                null, Point(from), Point(from), FrameRepresentation.Observed, 1);
            return new WindowFact(windowId, new CommandReference("exec-attempt", "admission-attempt", 1),
                TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                    TriggerClass.BlockingFailure),
                "profile-attempt", Point(from), Point(to), false, Point(from), ImmutableArray.Create(frame),
                ImmutableArray<MissingExtent>.Empty);
        }

        private static ObservationTime Point(long tick)
        {
            return new ObservationTime("mega-clock-attempt", true, tick, tick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
    }
}
