//◆ Checks native-attempt orchestration and exact existing-output verification cases.
//◆ Best-known arts: owner-local contract cases; independent observations; healthy progression.
//◇ Minimal sufficiency: explicit owed cases replace obsolete private arrangements, not their useful guarantees.
using System;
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
    //◆ Composition of the filled cases: the real EncodingAttempt and EncodeJobSlot, a scripted IEncoder port
    //◆  and a manual clock. The capacity-admission and host-observation ports are supplied as null, so any use of
    //◆  them by the verification or retirement route fails its case; no case here establishes Media Foundation,
    //◆  filesystem or real-process behaviour, and none claims a mock native integration.
    //◆ Every expected decoded presentation and duration below is written out in container units, derived by
    //◆  hand from the conversion EncodeTimeline.Compare declares, never from the subject's arithmetic.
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

        //◆ Verify exact returned locator/content; no input deletion, Record capability or durable Completed claim.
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
            //◇ The candidate is certified, not published: no scratch removal, no input deletion, no abandon.
            Assert.Null(answer.Scratch);
            Assert.Equal(0, port.CleanupCalls);
            Assert.Equal(0, session.AbandonCalls);
            //◇ One attempt was begun, on the job's own frozen inputs and its own cut.
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, port.PrepareCalls);
            Assert.Equal(Scratch, port.BegunJob.ScratchLocator);
            Assert.Equal("attempt-1", port.BegunJob.AttemptId);
            Assert.Equal(cut.EntryTimestamp, port.BegunCut.EntryTimestamp);
            Assert.Equal(cut.Bound, port.BegunCut.Bound);
            Assert.Equal(Capture().SampleCadence, session.SlicedFor);
            //◇ Verification decoded this attempt's own scratch file for exactly the represented interval count.
            Assert.Equal(VideoFileLocation.Scratch, port.DecodedTarget.Location);
            Assert.Equal(Scratch, port.DecodedTarget.Locator);
            Assert.Equal("job-1", port.DecodedTarget.JobId);
            Assert.Equal("attempt-1", port.DecodedTarget.AttemptId);
            Assert.Equal(1, port.DecodedExpectedFrames);
            //◇ Exactly the hold this port granted was released, once, after the native end.
            Assert.Equal("mega-encoder-scope", admission.AcquiredScope);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.Null(slot.ReadActive());
            Assert.False(slot.InCall);
        }

        //◆ One completed job leaves this owner able to admit the next distinct one on the same instance: its
        //◆  exclusion and slot are released only on the actual terminal, the next job opens its own session
        //◆  instead of reusing or being refused by the first, and neither job is abandoned or re-begun.
        //◇ The port models the native owner's one live session (ROOT-NATIVE-SESSION-AND-RENDERER05), so this
        //◇  case can fail: LiveSessionHeld is observed true while the first job acts and false after its
        //◇  terminal, and a port that retained it would make the second job Busy. That is case strength only —
        //◇  it is no evidence that the real native owner releases anything, which its own tests must establish.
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

            //◇ The first job opens and pauses, so a live session is positively observed before any terminal.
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

            //◇ It then reaches its own terminal, which frees the live session, the hold and the slot.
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

            //◇ A distinct second job then runs to Verified on the very same instance.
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
            //◇ Its own opening and its own session: no reuse of the first and no second opening of either.
            Assert.Equal(2, port.BeginCalls);
            Assert.Equal("attempt-2", port.BegunJob.AttemptId);
            Assert.Equal(1, first.FinalizeCalls);
            Assert.Equal(1, second.FinalizeCalls);
            Assert.Equal(0, first.AbandonCalls);
            Assert.Equal(0, second.AbandonCalls);
            //◇ Its own exclusion tenure: each job acquired once and released exactly its own granted hold.
            Assert.Equal(2, admission.AcquireCalls);
            Assert.Equal(2, admission.ReleaseCalls);
            Assert.Same(secondHold, admission.Releases[1]);
            //◇ Neither verified candidate was removed, published or counted against the other.
            Assert.Equal(0, port.CleanupCalls);
            Assert.Equal(2, port.DecodeCalls);
            Assert.Equal("attempt-2", port.DecodedTarget.AttemptId);
            Assert.Equal("job-2", port.DecodedTarget.JobId);
            Assert.False(port.LiveSessionHeld);
            Assert.Null(slot.ReadActive());
            Assert.False(slot.InCall);
        }

        //◆ Different execution/activation, rooted-relative and drive-relative locators never touch native or foreign
        //◆ files.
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
                //◇ No finite slice can be derived from a non-positive frozen sample cadence.
                Request(binding, job, windows, specification, Cadence(TimeSpan.Zero), terms, "attempt-1", Scratch, cut),
                Request(binding, job, default(ImmutableArray<WindowFact>), specification, capture, terms, "attempt-1",
                    Scratch, cut),
                Request(binding, job, ImmutableArray.Create(Window("w-1", 10000000, 0)), specification, capture, terms,
                    "attempt-1", Scratch, cut),
                //◇ An unestablished loss array belongs in this list of unusable request shapes; the isolated
                //◇ default-versus-empty pair is its own case above.
                Request(binding, job, windows, specification, capture, terms, "attempt-1", Scratch, cut,
                    default(ImmutableArray<MissingExtent>))
            };
            foreach (ProcessVideoRequest request in unbound)
                Assert.Equal(VideoProcessingStatus.Refused,
                    subject.ProcessVideo(request, CancellationToken.None).Status);

            //◇ Only a full path strictly beneath a volume can name this attempt's own scratch file.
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

            //◇ Nothing was observed, admitted, prepared or begun, and the one slot stayed free.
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

            //◇ A UNC scratch volume is equally admissible: this case refuses shape, not a particular drive,
            //◇  so the request reaches the machine observation instead of being refused.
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

        //◆ root-gap-final-15 ("require a present (possibly empty) losses array"): the loss array's own
        //◆  refusal, isolated. Both calls below carry the IDENTICAL otherwise-valid request - the same
        //◆  identified binding, job and attempt, the same absolute scratch locator, the same representable
        //◆  windows, specification, capture terms and live cut - and differ only in the losses array, so
        //◆  neither answer can be another unusable input's consequence.
        //◆ The refusal is proved positively: nothing was observed, decided, acquired, prepared, begun or
        //◆  decoded, and the one slot stayed free. This port also refuses every unscripted member, so a route
        //◆  that submitted an encode here would throw rather than quietly pass.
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
            //◇ Established before the call: the ONLY unusable thing about this request is its loss array, and
            //◇  its windows really are representable, so the refusal below cannot come from the window set.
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

            //◆ The same request whose losses say "none observed" actually runs to a verified candidate on
            //◆  these very collaborators, and the frozen empty array reaches the encoder's own job.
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

        //◆ Expired and withdrawn calls submit no new native work; an independent healthy request can progress.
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
                //◇ An ended budget outranks a withdrawn caller: elapsed time is read first.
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

        //◆ Unavailable readings stay Unknown; known disk below MaxVideoBytes stays Disk; a healthy sample can start.
        [Fact]
        public void ProcessVideo_UnknownCpuOrDiskDefersWithoutInventingLowSpace()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();

            //◇ An unreadable CPU share reaches the decision as it was observed, never as a number.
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
            //◇ Nothing started, so the one slot is free again and no deferral is registered anywhere.
            Assert.Equal(0, admission.AcquireCalls);
            Assert.Equal(0, port.BeginCalls);
            Assert.Null(slot.ReadActive());

            //◇ A reading that was never established supplies no sample at all.
            host.WillSample(Reading(ReadingStatus.Unavailable));
            admission.WillDecide(Defer(VideoPendingReason.Unknown));
            Assert.Equal(VideoPendingReason.Unknown,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Pending);
            Assert.Null(admission.DecidedSample);

            //◇ The second sample opens its interval at this unit's own prior reading, not at nothing.
            Assert.Same(unreadableCpu, host.SampledPrevious);

            //◇ Absent frozen terms stay unknown through the admission contract, never a default.
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Defer(VideoPendingReason.Unknown));
            Assert.Equal(VideoPendingReason.Unknown, subject.ProcessVideo(
                Request(Binding(Execution), Job("job-1"), Windows(), Specification(), Capture(), null, "attempt-1",
                    Scratch, cut), CancellationToken.None).Pending);
            Assert.Null(admission.DecidedTerms);

            //◇ Established low free space stays Disk, and the bound offered is the frozen MaxVideoBytes.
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

        //◆ Pause/continue thresholds are distinct from completion and irrecoverable input; no persistent deferral
        //◆ registry.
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

            //◇ The attempt starts, writes part of its timeline, and is then paused between samples.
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

            //◇ A repeated pause neither begins again, re-acquires, nor collapses into a terminal answer.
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

            //◇ A healthy sample resumes the same attempt through to verification.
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

            //◇ No deferral outlived the attempt: another job enters the free slot immediately.
            var next = new EncoderSessionPort();
            WillRunHealthy(port, admission, host, next, content, Hold());
            Assert.Equal(VideoProcessingStatus.Verified, subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None).Status);
        }

        //◆ Keep actual native-call/HRESULT pairing, with no inferred irreversible input failure from missing startup
        //◆ evidence.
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

            //◇ Missing startup evidence is not evidence about the inputs: nothing is called irrecoverable.
            Assert.Equal(VideoProcessingStatus.Unavailable, failed.Status);
            Assert.Null(failed.IrrecoverableReason);
            Assert.Null(failed.VerifiedOutput);
            Assert.Equal(CleanupOutcome.Removed, failed.Scratch);
            Assert.Equal(Scratch, port.CleanedLocator);
            //◇ The port's own call/HRESULT pair stayed paired on the observation this unit was given.
            Assert.Equal("MFCreateSinkWriterFromURL", startup.NativeCall);
            Assert.Equal(-2147024882, startup.NativeHResult);
            //◇ Its own scratch resolved and its native owner never started, so custody and the hold end.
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

        //◆ Actual bad bytes remain distinct from transient I/O; unfinished cleanup retains the exact native attempt.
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

            //◇ A transient resource failure of the acting call is not a verdict about the bytes.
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

            //◇ Definite bad bytes are irrecoverable, but an unestablished removal keeps the exact attempt.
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

        //◆ A session that reported it cannot resume is ENDED by this unit in the same entered turn that
        //◆  records the obligation, and everything of that attempt goes back: the exclusion hold to the port
        //◆  that granted it, its own scratch removed, the slot and the established phase freed. The answer
        //◆  states that custody and nothing about the JOB, which stays Pending with no candidate and no
        //◆  irrecoverable reason.
        //◆ The established value alone separates the two refusals: an Unavailable slice this same session may
        //◆  still get past stays Pending/IoFailure with every bit of custody retained and no ending at all.
        //◆ The record is what makes a lapsed or late ending resumable, so it is written BEFORE the ending is
        //◆  submitted: a withdrawn caller submits nothing, and the EXACT same operation is asked again on a
        //◆  later turn - no second opening, no new slice, no finalize anywhere.
        //◆ Only an ESTABLISHED scratch absence carries that custody claim: an unconfirmed removal reports
        //◆  Unknown, and a removal still owed keeps this exact attempt with Pending/NativeTail.
        //◇ The late arm is this owner's own one-operation retained-reply rule, modelled by the port and
        //◇  asserted positively - the reservation is observed held, then delivered exactly once - so the case
        //◇  cannot pass while the arrangement quietly reserved nothing. It establishes nothing about Media
        //◇  Foundation timing or about which native step a real tail came from.
        //◇ Each arm after the first runs a DIFFERENT job on the same instance, which is only possible because
        //◇  the arm before it really did end its own attempt's custody: that progression is itself observed.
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

            //◇ The control: a refusal this session did not latch is a transient pending and ends nothing.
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

            //◇ The same session then reports that it cannot resume, and this one turn ends it.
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

            //◇ An unconfirmed removal of a second attempt's own scratch reports that narrower owed thing and
            //◇  claims no ended custody, although this unit's own native work really did end.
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

            //◇ A removal still owed keeps the exact attempt with its own retained native tail, and the
            //◇  resumption removes that one file without re-submitting anything native.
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

            //◇ A caller withdrawn while the latching slice acted: the obligation is recorded, nothing is
            //◇  submitted on a budget this caller no longer has, and the exact attempt stays owed.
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
                //◇ Identity preserved while owed: this attempt's own key and scratch, unchanged.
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

            //◇ A late ending: the body completed while this caller's delivery lapsed, so the owner reserves
            //◇  that one reply and only the SAME operation can take it.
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

            //◇ An escaped ending: the actual fault reaches the caller untouched and establishes nothing, so
            //◇  this exact attempt, its session and its recorded obligation stay exactly as they were, and
            //◇  the resumption submits that same ending again rather than any other operation.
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

            //◇ Custody really ended every time, so a different job runs its own whole course to Verified on
            //◇  this same instance rather than meeting a slot an ended attempt never gave up.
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

        //◆ The same owed ending from the other phase this session can report it in: a finalize that cannot
        //◆  resume. The ending is an Abandon of that same session in the same turn, and the finalize this
        //◆  attempt had already established is never submitted again.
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
            //◇ One finalize, one ending, one slice: the established phase was not replayed and the
            //◇  verification this attempt never earned was never decoded.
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

        //◆ A second execution with the same job ID is Busy; only the original attempt resumes, without another Begin.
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

            //◇ Another execution naming the same job id is refused before any observation or admission.
            int sampled = host.SampleCalls;
            VideoProcessingAnswer foreign = subject.ProcessVideo(
                Processing(cut, Other, "job-1", "attempt-1"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, foreign.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, foreign.Pending);
            Assert.Equal(sampled, host.SampleCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, admission.AcquireCalls);

            //◇ The original attempt resumes on its retained session: no second opening and no new hold.
            //◇ The resuming request deliberately names another scratch locator and other windows: the
            //◇  retained attempt's own inputs must govern, so the decode still names the original file.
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

        //◆ The caller duty a RETAINED terminal reply creates. These three cases share one arrangement and
        //◆  differ only in which operation the owner holds a completed reply for, because that is the whole
        //◆  discriminator: this course resumes by re-issuing EncodeFor, then Finalize, then DecodeBack, and the
        //◆  owner admits only the very operation whose reply it holds. A retained Slice therefore self-delivers,
        //◆  while a retained Finalize or DecodeBack is unreachable from a resumption that starts earlier - the
        //◆  earlier operation is refused Busy, so the reply is never taken and this attempt's session, exclusion
        //◆  and slot are kept with no remaining way to reach the real terminal or verification result.
        //◇ EncodeStatus.Unfinished has two distinct origins in the real owner: a body still acting, which
        //◇  retains nothing and is what ProcessVideo_UnfinishedCallRetainsExactAttemptAndExclusion already
        //◇  covers, and a body that COMPLETED while the delivering caller's own cut lapsed, which reserves this
        //◇  owner for that one operation. Only the second is modelled here, and the reservation is asserted
        //◇  positively so a case cannot pass while the arrangement quietly failed to reserve anything.
        //◇ Controlled protocol proof of the owner's own documented rule, driven by this case's own calls. It
        //◇  establishes nothing about Media Foundation timing, about which native step any real tail came from,
        //◇  or about C11's actual Pending/NativeTail answer, whose step is not established by anyone.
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

            //◆ One healthy opening and one slice that writes the whole timeline, then a Finalize whose body
            //◆  completed Finalized while this caller's delivery lapsed: the owner answers Unfinished and keeps
            //◆  that exact reply.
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

            //◆ The resumption's duty: reach that same Finalize again and take its retained answer, then the
            //◆  verification the course owes. Re-issuing the slice first cannot do it - this owner refuses an
            //◆  unrelated operation while it holds a reply - and no later call can clear the reservation either,
            //◆  so the attempt would keep its session, its hold and the one slot with no route to a terminal.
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
            //◇ Pinned independently of the Busy rule above: the resumption did not re-issue the slice at all.
            Assert.Equal(1, session.EncodeCalls);
            Assert.Equal(1, port.RetainedDeliveries);
            Assert.False(port.RetainedReplyHeld);
            Assert.Equal(VideoProcessingStatus.Verified, resumed.Status);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());

            //◇ Custody really ended, so an independent successor job is admitted and runs healthy on this
            //◇  same owner rather than meeting a slot this attempt never gave up.
            var next = new EncoderSessionPort();
            WillRunHealthy(port, admission, host, next, content, Hold());
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.ProcessVideo(Processing(cut, Execution, "job-2", "attempt-2"),
                    CancellationToken.None).Status);
            //◇ Verified alone cannot tell a fresh encode from a stale Finalized phase carried over: a
            //◇  resumed Decode of the scripted answer would also qualify Verified while this successor's
            //◇  own slice and finalize were never issued. The phase reset is what the whole design rests
            //◇  on, so it gets its own discriminating assertion here rather than only its slot effect.
            Assert.Equal(1, next.EncodeCalls);
            Assert.Equal(1, next.FinalizeCalls);
        }

        //◆ The same duty for the course's last native operation: a DecodeBack whose body completed Decoded
        //◆  while the delivery lapsed. The resumption must re-issue that very decode; re-issuing the slice is
        //◆  refused Busy, and the Finalize between them is never reached either.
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

        //◆ The control that makes the two cases above discriminating rather than vacuous, and the reason the
        //◆  defect has gone unseen: when the retained reply belongs to the SLICE, the resumption's own first
        //◆  operation IS that operation, so the reply self-delivers and the whole course completes. The
        //◆  arrangement, the owner's rule and the resumed call are otherwise identical.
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

            //◇ Nothing of this attempt is owed afterwards, so this unit's own retirement is clean: the
            //◇  retained reply was taken by its own operation and no second release is replayed.
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            Assert.Equal(VideoRetirementStatus.Retired, subject.Retire(cut, CancellationToken.None).Status);
            Assert.Equal(1, admission.ReleaseCalls);
        }

        //◆ Cancellation ends observation, not native ownership; later owned cleanup must still join.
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
                //◇ The caller is withdrawn while the slice acts, scoped to that one call.
                session.WillWithdrawDuringSlice(withdrawn);
                session.WillSlice(Written(EncodeStatus.Started, 0, false));
                VideoProcessingAnswer cancelled = subject.ProcessVideo(Processing(cut), withdrawn.Token);
                Assert.Equal(VideoProcessingStatus.Cancelled, cancelled.Status);
                Assert.Null(cancelled.VerifiedOutput);
                Assert.Null(cancelled.IrrecoverableReason);
                //◇ Withdrawal ended this observation only: the native session and the hold stay owned.
                Assert.NotNull(slot.ReadActive());
                Assert.Equal(0, session.AbandonCalls);
                Assert.Equal(0, admission.ReleaseCalls);
                Assert.Equal(0, port.CleanupCalls);
                Assert.Equal(1, session.EncodeCalls);
            }

            //◇ A fresh live caller resumes the same attempt with no replayed opening.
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

        //◆ Preserve the actual exception and held session; neither caller finally nor an elapsed wait releases it.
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

            //◇ An escaped opening fault keeps the attempt and the hold; it establishes no ended native work.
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

            //◇ An escaped slice fault keeps the retained session: no abandon, no release, no removal.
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
            //◇ The hold this attempt already owns is reused, never acquired twice.
            Assert.Equal(1, admission.AcquireCalls);

            //◇ An escaped finalize fault is the same: the exact attempt stays owed.
            var ending = new InvalidOperationException("the finalize call failed");
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFailFinalize(ending);
            Assert.Same(ending, Assert.Throws<InvalidOperationException>(
                () => subject.ProcessVideo(Processing(cut), CancellationToken.None)));
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, admission.ReleaseCalls);

            //◇ The same attempt then completes, so no fault above left it unable to progress.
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

        //◆ No absence-to-success conversion; any available original session remains the only cleanup/resume target.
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

            //◇ An opening that established no reply is neither a start nor a failure.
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

            //◇ The exact attempt still owns the one slot, so other work cannot take it meanwhile.
            Assert.Equal(VideoProcessingStatus.Busy, subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None).Status);

            //◇ A slice reply that was never established is unknown too, and keeps the session as target.
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(null);
            Assert.Equal(VideoProcessingStatus.Uncertain,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal(0, session.AbandonCalls);

            //◇ A finalize reply that was never established is unknown, never a completed output.
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(null);
            VideoProcessingAnswer unended = subject.ProcessVideo(Processing(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Uncertain, unended.Status);
            Assert.Null(unended.VerifiedOutput);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Equal(0, admission.ReleaseCalls);

            //◇ Once the exact attempt is actually observed finalized, it verifies without a replayed opening.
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

        //◆ Equal total/count cannot hide wrong interior timing; preserve the first exact candidate for a later
        //◆ observation.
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

            //◇ One unit of interior timing difference does not verify, and is not called irrecoverable.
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
            //◇ The exact candidate is preserved for a later observation: nothing removed, nothing released.
            Assert.Equal(0, port.CleanupCalls);
            Assert.Equal(0, admission.ReleaseCalls);
            Assert.NotNull(slot.ReadActive());

            //◇ A comparison that could not be made at all is unestablished, never a verified timing.
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Finalized, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 0, new DecodedSample(0, 4000)));
            Assert.Equal(VideoProcessingStatus.Uncertain,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);
            Assert.Equal(0, port.CleanupCalls);

            //◇ The same preserved candidate verifies once an observation actually establishes its timing.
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

        //◆ Observed oversize output refuses qualification; Worker-owned inputs remain available and no Completed is
        //◆ fabricated.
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

            //◇ The bound is checked against the content length the decode actually returned.
            Assert.Equal(VideoProcessingStatus.Irrecoverable, oversize.Status);
            Assert.Null(oversize.VerifiedOutput);
            Assert.NotNull(oversize.IrrecoverableReason);
            //◇ Its own oversize output is removed; nothing published and no input touched.
            Assert.Equal(CleanupOutcome.Removed, oversize.Scratch);
            Assert.Equal(Scratch, port.CleanedLocator);
            Assert.Equal(1, port.CleanupCalls);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());

            //◇ Exactly the frozen maximum is within the bound and verifies.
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

        //◆ The crash-after-move route works without raw input frames; no new Begin, overwrite or saved-digest
        //◆ assumption.
        [Fact]
        public void VerifyExisting_VerifiesExactPublishedOutputWithoutReencodingOrCopyBack()
        {
            var clock = new ManualClock();
            var port = new EncoderPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, null, null, slot, clock);
            MonotonicCut cut = new MonotonicCut(0L, TimeSpan.FromSeconds(30));
            var content = new ContentBinding(4096, "6e340b9cffb37a989ca544e6bb780a2c78901d3fb33738768511a30617afa01d");
            //◇ One 1-second interval at timescale 4000 is exactly one 4000-unit sample from presentation 0.
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));

            VideoProcessingAnswer answer = subject.VerifyExisting(Verification(cut), CancellationToken.None);

            Assert.Equal(VideoProcessingStatus.Verified, answer.Status);
            Assert.NotNull(answer.VerifiedOutput);
            Assert.Equal(Output, answer.VerifiedOutput.Locator);
            Assert.Same(content, answer.VerifiedOutput.Content);
            Assert.Equal(VideoPendingReason.None, answer.Pending);
            Assert.Null(answer.IrrecoverableReason);
            Assert.Null(answer.Scratch);
            //◇ No encode and no scratch: the published bytes alone were observed, so reclaimed inputs are not needed.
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

            //◇ One unit of interior timing difference must not verify, and nothing is called irrecoverable for it.
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 3999)));
            VideoProcessingAnswer drifted = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Uncertain, drifted.Status);
            Assert.Null(drifted.VerifiedOutput);

            //◇ A sample count the timeline contradicts is a positive contradiction of the frozen representation.
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 2, content, 4000, new DecodedSample(0, 2000),
                new DecodedSample(2000, 2000)));
            VideoProcessingAnswer counted = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Irrecoverable, counted.Status);
            Assert.Null(counted.VerifiedOutput);
            Assert.NotNull(counted.IrrecoverableReason);

            port.WillDecode(Decoded(DecodeBackStatus.Undecodable, 0, content, 4000));
            Assert.Equal(VideoProcessingStatus.Irrecoverable,
                subject.VerifyExisting(Verification(cut), CancellationToken.None).Status);

            //◇ The frozen MaxVideoBytes is checked against the candidate's own observed length, not an estimate.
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

        //◆ Use configured source root, exact execution/job/attempt and output path; no broad scratch-scope bypass.
        //◆ Proof limit: whether a complete binding names the configured source root is checked on the native
        //◆  port itself and proved at that owner; this case establishes only what this unit refuses on its own.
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
                new VideoVerificationRequest(null, job, windows, specification, capture, "attempt-1", Output, cut),
                new VideoVerificationRequest(new ExecutionBinding(null, Execution, "activation-1"), job, windows,
                    specification, capture, "attempt-1", Output, cut),
                new VideoVerificationRequest(new ExecutionBinding(new StorageRoot(""), Execution, "activation-1"), job,
                    windows, specification, capture, "attempt-1", Output, cut),
                new VideoVerificationRequest(new ExecutionBinding(new StorageRoot("C:\\mega-root"), "", "activation-1"),
                    job, windows, specification, capture, "attempt-1", Output, cut),
                new VideoVerificationRequest(new ExecutionBinding(new StorageRoot("C:\\mega-root"), Execution, null),
                    job, windows, specification, capture, "attempt-1", Output, cut),
                new VideoVerificationRequest(binding, null, windows, specification, capture, "attempt-1", Output, cut),
                new VideoVerificationRequest(binding, Job(""), windows, specification, capture, "attempt-1", Output, cut),
                new VideoVerificationRequest(binding, job, windows, specification, capture, "", Output, cut),
                new VideoVerificationRequest(binding, job, windows, null, capture, "attempt-1", Output, cut),
                new VideoVerificationRequest(binding, job, windows, specification, null, "attempt-1", Output, cut),
                new VideoVerificationRequest(binding, job, default(ImmutableArray<WindowFact>), specification, capture,
                    "attempt-1", Output, cut),
                //◇ An authored window whose To precedes its From represents nothing to compare against.
                new VideoVerificationRequest(binding, job, ImmutableArray.Create(Window("w-1", 10000000, 0)),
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
                    new VideoVerificationRequest(binding, job, windows, specification, capture, "attempt-1", path, cut),
                    CancellationToken.None).Status);

            //◇ An ended cut or a withdrawn caller admits no native work either.
            Assert.Equal(VideoProcessingStatus.Expired, subject.VerifyExisting(
                Verification(new MonotonicCut(0L, TimeSpan.Zero)), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(VideoProcessingStatus.Cancelled,
                    subject.VerifyExisting(Verification(cut), withdrawn.Token).Status);
            }

            //◇ Nothing above reached the port, and an authorized request still progresses.
            Assert.Equal(0, port.DecodeCalls);
            Assert.Equal(0, port.BeginCalls);
            Assert.Null(slot.ReadActive());
            var content = new ContentBinding(2048, "11223344556677889900aabbccddeeff11223344556677889900aabbccddeeff");
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            Assert.Equal(VideoProcessingStatus.Verified,
                subject.VerifyExisting(Verification(cut), CancellationToken.None).Status);
            Assert.Equal(1, port.DecodeCalls);
        }

        //◆ Return Pending/Unknown honestly, then a healthy exact-file observation can verify without reencoding.
        //◆ Scope of this unit's verification custody, which is what a scripted port can establish: ONE
        //◆  admitted request submits exactly one decode of one candidate tuple and judges only that answer,
        //◆  keeping the exact attempt while it may still act and never promoting an earlier digest.
        //◆ The PHYSICAL guarantee that one held read binds hashing, parsing and counting to one content,
        //◆  with write and delete denied, is owned by the component that actually holds the file, and is
        //◆  proved at
        //◆  MediaFoundationEncoderUnitTest.DecodeBack_HeldReadDeniesRemovalAndReplacementThenPermitsThemAfterItsAnswer.
        //◇ A test-held lock in this unit could only prove a lock this test took, never the product's own, so
        //◇  the claim is not restated here as a second body.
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

            //◇ An established digest from an earlier observation must not stand in for this one.
            port.WillDecode(Decoded(DecodeBackStatus.Unavailable, 0, null, 0));
            VideoProcessingAnswer unavailable = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Pending, unavailable.Status);
            Assert.Equal(VideoPendingReason.IoFailure, unavailable.Pending);
            Assert.Null(unavailable.VerifiedOutput);
            Assert.Null(unavailable.IrrecoverableReason);

            //◇ A reply that could not be established at all is neither failure nor success.
            port.WillDecode(null);
            VideoProcessingAnswer missing = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Uncertain, missing.Status);
            Assert.Null(missing.VerifiedOutput);

            //◇ A native decode that may still act keeps this exact attempt's custody; another job cannot enter.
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

            //◇ An escaped native fault reaches the caller unchanged and releases nothing.
            var fault = new InvalidOperationException("the native decode failed");
            port.WillFailDecode(fault);
            Assert.Same(fault, Assert.Throws<InvalidOperationException>(
                () => subject.VerifyExisting(Verification(cut), CancellationToken.None)));
            Assert.NotNull(slot.ReadActive());

            //◇ The same exact attempt then verifies the same exact file, with no encode anywhere.
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));
            VideoProcessingAnswer healthy = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Verified, healthy.Status);
            Assert.Same(content, healthy.VerifiedOutput.Content);
            Assert.Null(slot.ReadActive());
            Assert.Equal(0, port.BeginCalls);
            Assert.Equal(6, port.DecodeCalls);
        }

        //◆ A release that escapes from the verified terminal leaves this attempt holding exactly what it held:
        //◆  the same token, never forgotten and never re-acquired. The slot keeps the exact attempt, so the next
        //◆  admitted course resumes it, offers that very token again, and ends custody only once a release
        //◆  actually returns. Forgetting the token first would strand the collaborator's hold behind a later
        //◆  Retired, which is the defect exclusion-custody retro16 reached.
        //◇ The throwing Release is scripted at this port's own boundary, which is all its published contract
        //◇  permits a caller to assume - it promises nothing whatever about a throwing call. It is NOT evidence
        //◇  that the real exclusion mechanism's own read-only close ever throws: retro16 reproduced no such
        //◇  ordinary close failure, and this case claims no adverse-close coverage of that mechanism.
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

            //◇ One healthy course all the way to its verified terminal, where the release then escapes.
            WillRunHealthy(port, admission, host, session, content, hold);
            var fault = new InvalidOperationException("the exclusion port could not establish this release");
            admission.WillFailRelease(fault);

            //◇ The actual fault reaches this caller: an escaped collaborator fault is not an answer.
            InvalidOperationException escaped = Assert.Throws<InvalidOperationException>(
                () => subject.ProcessVideo(Processing(cut), CancellationToken.None));
            Assert.Same(fault, escaped);

            //◇ That release was genuinely asked, with this attempt's own token, and established nothing.
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            //◇ So the attempt and its exclusion both remain this owner's own: the slot still holds the exact
            //◇  attempt and nothing was admitted over it.
            Assert.NotNull(slot.ReadActive());
            Assert.Equal("attempt-1", slot.ReadActive().AttemptId);
            Assert.False(slot.InCall);

            //◇ The next admitted course resumes that very attempt. It must NOT acquire a second exclusion:
            //◇  the first token was never released, so acquiring again would be a second tenure over the first.
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Continue());
            session.WillSlice(Written(EncodeStatus.Started, 1, true));
            session.WillFinalize(Outcome(EncodeStatus.Finalized));
            port.WillDecode(Decoded(DecodeBackStatus.Decoded, 1, content, 4000, new DecodedSample(0, 4000)));

            VideoProcessingAnswer again = subject.ProcessVideo(Processing(cut), CancellationToken.None);

            //◇ Independent progress: the resumed attempt verifies on its own retained session, and this time
            //◇  the release returns - so the SAME token was handed back, twice asked and once established.
            Assert.Equal(VideoProcessingStatus.Verified, again.Status);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Equal(2, admission.ReleaseCalls);
            Assert.Same(hold, admission.Releases[0]);
            Assert.Same(hold, admission.Releases[1]);
            //◇ Only now does custody end, and it ends completely.
            Assert.Null(slot.ReadActive());
            Assert.False(slot.InCall);
        }

        //◆ Retirement obeys the same order: an escaped release ends nothing. No Retired is claimed, the exact
        //◆  hold and the exact attempt both stay this owner's own, and the next retirement offers that very
        //◆  token again - so a forgotten token can never let a later retirement declare success over a
        //◆  collaborator that is in fact still holding.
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

            //◇ An unfinished native tail leaves this attempt holding both its session and its exclusion.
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

            //◇ The native owner actually joins, so this retirement reaches its release - which escapes.
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            var fault = new InvalidOperationException("the exclusion port could not establish this release");
            admission.WillFailRelease(fault);
            InvalidOperationException escaped = Assert.Throws<InvalidOperationException>(
                () => subject.Retire(cut, CancellationToken.None));
            Assert.Same(fault, escaped);

            //◇ Nothing was retired and nothing was freed: no answer was produced at all, and the exact
            //◇  attempt is still held, so no later job can be admitted over it.
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.NotNull(slot.ReadActive());
            Assert.Equal("attempt-1", slot.ReadActive().AttemptId);

            //◇ The next retirement offers that very same token again, and only when the release actually
            //◇  returns does this owner retire and give up the attempt.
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

        //◆ An Acquire that escapes before returning a token leaves this owner's exclusion tenure UNKNOWN: the
        //◆  port's published answers cover only Held, Busy, Expired and Unavailable, so an escape establishes
        //◆  nothing either way, and there is no token to hand back. This owner therefore acquires nothing
        //◆  further, keeps its exact attempt, and owes its retirement for as long as it runs - it never claims
        //◆  Retired and never frees the attempt, since either would assert an end it cannot establish.
        //◆ Termination of this process is the remaining cleanup. That is an actual adverse-failure limit of
        //◆  this owner, deliberately not dressed up as a healthy exit or a recoverable state, and this case
        //◆  asserts the limit rather than a resolution. A separate owner is unaffected, which is what keeps the
        //◆  limit this instance's own rather than the unit's.
        [Fact]
        public void ProcessVideo_EscapedAcquireLeavesAnUnknownTenureThatNeverRetiresOrReacquires()
        {
            var port = new EncoderPort();
            var admission = new AdmissionPort();
            var host = new HostObservationPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, admission, host, slot, new ManualClock());
            MonotonicCut cut = Live();

            //◇ The acquisition escapes before any token is returned.
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            var fault = new InvalidOperationException("the exclusion port could not establish this acquisition");
            admission.WillFailAcquire(fault);

            //◇ The caller's own exception reaches it untouched.
            InvalidOperationException escaped = Assert.Throws<InvalidOperationException>(
                () => subject.ProcessVideo(Processing(cut), CancellationToken.None));
            Assert.Same(fault, escaped);
            Assert.Equal(1, admission.AcquireCalls);
            //◇ No token was returned, so there is nothing to hand back and nothing was handed back.
            Assert.Equal(0, admission.ReleaseCalls);
            //◇ The exact attempt is kept: forgetting it is how a possibly held scope would be lost.
            Assert.NotNull(slot.ReadActive());
            Assert.Equal("attempt-1", slot.ReadActive().AttemptId);
            Assert.False(slot.InCall);
            //◇ Nothing native was submitted on that course at all.
            Assert.Equal(0, port.BeginCalls);

            //◇ A repeated call does NOT acquire again: a second unestablished tenure would only lie over the
            //◇  first. It establishes nothing, keeps the attempt, and takes no reading and no decision on the
            //◇  way - so no scripted answer is consumed and no work is done on an unknown tenure.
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

            //◇ Verification of this SAME attempt must not become the route that ends it. It establishes
            //◇  nothing, submits no decode at all, and leaves the exact same active object in place - the
            //◇  object identity matters, because a replacement would be a different attempt owing retirement.
            EncodeJob entered = slot.ReadActive();
            VideoProcessingAnswer checked0 = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Uncertain, checked0.Status);
            Assert.Equal(VideoPendingReason.None, checked0.Pending);
            Assert.Null(checked0.VerifiedOutput);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Same(entered, slot.ReadActive());
            Assert.False(slot.InCall);

            //◇ A foreign attempt is still refused by the slot it never held, and changes nothing either.
            VideoProcessingAnswer elsewhere = subject.VerifyExisting(
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4"),
                CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, elsewhere.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, elsewhere.Pending);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Same(entered, slot.ReadActive());

            //◇ So no other job can take the slot this unknown still belongs to: the original attempt is not
            //◇  replaced, nothing is acquired for the newcomer, and retirement below still owes the original.
            VideoProcessingAnswer newcomer = subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, newcomer.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, newcomer.Pending);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(0, port.BeginCalls);
            Assert.Same(entered, slot.ReadActive());

            //◇ The joined owner reports stranded tenure and retains the attempt.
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
            //◇ The native owner was actually asked both times: this is not a short circuit before the join.
            Assert.Equal(2, port.RetireCalls);

            //◇ A SEPARATE owner is unaffected: the limit belongs to the instance that lost the answer, not
            //◇  to this unit, so ordinary admission, release and retirement all still work beside it.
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

        //◆ The route with a granted hold and NO session: the opening fails, its scratch is actually removed,
        //◆  and the release of that granted token escapes. Both the token and the exact attempt stay this
        //◆  attempt's own - and verification of the same attempt must not end it either, because ending it
        //◆  under a standing hold is how another job would enter and run on THIS job's token, which its own
        //◆  admission never granted it for its own scope.
        //◇ The release cases that keep a session cannot reach this route at all, which is why it is its own.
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

            //◇ The exclusion is actually granted, the opening then fails with no session at all, that
            //◇  attempt's own scratch is actually removed, and the release of the granted token escapes.
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.StartupFailed), null);
            port.WillRemoveScratch(CleanupOutcome.Removed);
            var fault = new InvalidOperationException("the exclusion port could not establish this release");
            admission.WillFailRelease(fault);

            Assert.Same(fault, Assert.Throws<InvalidOperationException>(
                () => subject.ProcessVideo(Processing(cut), CancellationToken.None)));
            //◇ The token was asked back once and remains this attempt's own; the scratch really was removed;
            //◇  and this route never had a session to keep.
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            Assert.Equal(1, port.CleanupCalls);
            EncodeJob entered = slot.ReadActive();
            Assert.NotNull(entered);
            Assert.Equal("attempt-1", entered.AttemptId);

            //◇ Verification of this same attempt answers Busy while that hold stands: it decodes nothing and
            //◇  leaves the exact same active object in place.
            VideoProcessingAnswer busy = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, busy.Status);
            Assert.Equal(VideoPendingReason.EncoderBusy, busy.Pending);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Same(entered, slot.ReadActive());

            //◇ A foreign attempt is refused too, and still changes nothing.
            VideoProcessingAnswer elsewhere = subject.VerifyExisting(
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4"),
                CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, elsewhere.Status);
            Assert.Equal(0, port.DecodeCalls);
            Assert.Same(entered, slot.ReadActive());

            //◇ So another job can never enter and run under this job's token: it is refused, acquires
            //◇  nothing of its own and begins nothing.
            VideoProcessingAnswer newcomer = subject.ProcessVideo(
                Processing(cut, Other, "job-2", "attempt-2"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Busy, newcomer.Status);
            Assert.Equal(1, admission.AcquireCalls);
            Assert.Equal(1, port.BeginCalls);
            Assert.Same(entered, slot.ReadActive());

            //◇ The attempt's own next course offers that very token again - never a second acquisition - and
            //◇  ends custody only once the release actually returns.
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

        //◆ A terminal that did its own cleanup is classified AFTER it. The native owner joins inside budget
        //◆  and the owned release returns normally, but the caller's own budget ends while that cleanup runs:
        //◆  the release stands as the fact it is and is never offered again, yet the answer is elapsed-first,
        //◆  so this caller is told its budget ended instead of being handed a Retired it no longer covers.
        //◆  Such a delivery frees nothing, and a later retirement on its own budget delivers Retired without
        //◆  releasing a second time.
        //◇ The rendezvous advances this case's own existing manual clock, or cancels its own token, at the
        //◇  moment the release returns. It stalls nothing, counts no ordinals and shims no operating-system
        //◇  call: what it observes is this unit's own order of release and classification.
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

            //◇ An unfinished native tail leaves this attempt holding its session and its exclusion.
            host.WillSample(Found(Machine(Disposition.Observed, 10.0, Disposition.Observed, FreeDisk)));
            admission.WillDecide(Start());
            admission.WillAcquire(hold);
            port.WillBegin(Outcome(EncodeStatus.Started), session);
            session.WillSlice(Written(EncodeStatus.Unfinished, 0, false));
            Assert.Equal(VideoProcessingStatus.Pending,
                subject.ProcessVideo(Processing(cut), CancellationToken.None).Status);

            //◇ The native owner joins within this budget; the owned release then returns normally, and this
            //◇  caller's whole budget elapses while that cleanup is running.
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            admission.WhenReleased(() => clock.Advance(TimeSpan.FromMinutes(5)));
            VideoRetirement late = subject.Retire(cut, CancellationToken.None);

            //◇ The release happened, once, with this attempt's own token - that fact is kept.
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Same(hold, admission.LastReleased);
            //◇ And the answer is classified after it: elapsed first, naming the exact attempt, freeing nothing.
            Assert.Equal(VideoRetirementStatus.Expired, late.Status);
            Assert.Equal("attempt-1", late.AttemptId);
            Assert.Equal(Execution, late.Binding.ExecutionId);
            EncodeJob kept = slot.ReadActive();
            Assert.NotNull(kept);

            //◇ Neither processing entrance may restart or discard that retained terminal delivery, even on a
            //◇  fresh budget: admission closed when this owner's retirement began, so its own attempt is
            //◇  refused too. Nothing is acquired a second time and nothing is decoded on a closed owner.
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

            //◇ A later retirement on its own live budget delivers Retired, and releases NOTHING a second
            //◇  time, because that release already returned and its token is gone.
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            VideoRetirement done = subject.Retire(fresh, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Retired, done.Status);
            Assert.Null(done.AttemptId);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());
            Assert.Equal(2, port.RetireCalls);

            //◇ A withdrawal during that same cleanup is classified the same way, on its own owner.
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

        //◆ The route with NO session at all, after a late successful cleanup: this is the state in which no
        //◆  other guard applies - the acquisition is known, its token has actually been handed back, and there
        //◆  never was a session - so only closed admission stands between a retained terminal delivery and an
        //◆  entrance that would restart or discard it.
        //◆ On a fresh budget, this attempt's own ProcessVideo must not acquire a second physical lock on an
        //◆  owner already closed for good, and its own VerifyExisting must not decode on that owner nor clear
        //◆  the attempt on a settled refusal. Retirement alone ends it, and releases nothing twice.
        //◇ The scripted faults and answers are port-boundary scripting; nothing here is evidence about the
        //◇  real exclusion mechanism or any stock close behaviour.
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

            //◇ The exclusion is granted, the opening fails with no session, and the scratch removal is
            //◇  Remaining - so this attempt keeps its hold and its slot, with no session anywhere.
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

            //◇ Retirement joins the native owner and its own release returns normally, but this caller's
            //◇  budget elapses while that cleanup runs - so the token is genuinely gone and the answer is
            //◇  elapsed-first, naming and keeping the exact attempt.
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

            //◇ Now the state no other guard covers: no unknown acquisition, no hold, no session. A fresh
            //◇  budget must still be refused at both entrances, because admission closed when retirement
            //◇  began. Without that closure this ProcessVideo would acquire a SECOND physical lock on a
            //◇  permanently closed owner, and this VerifyExisting would decode on it and then clear the
            //◇  attempt on its settled refusal - discarding the delivery that is still owed.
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

            //◇ Retirement alone delivers it, once, on its own live budget - and releases nothing a second
            //◇  time, because that release already returned.
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            VideoRetirement done = subject.Retire(fresh, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Retired, done.Status);
            Assert.Null(done.AttemptId);
            Assert.Equal(1, admission.ReleaseCalls);
            Assert.Null(slot.ReadActive());
            Assert.Equal(2, port.RetireCalls);
        }

        //◆ Elapsed caller cut is not retirement; exclusion and slot remain held until actual physical completion.
        [Fact]
        public void Retire_KeepsOwedNativeCustodyUntilThreadCallbacksAndTeardownActuallyJoin()
        {
            var clock = new ManualClock();
            var port = new EncoderPort();
            var slot = new EncodeJobSlot();
            var subject = new EncodingAttempt(port, null, null, slot, clock);
            MonotonicCut live = new MonotonicCut(0L, TimeSpan.FromSeconds(30));

            //◇ Custody is established by a native tail the port actually reported, not by a test-set field.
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

            //◇ An elapsed caller budget is not a join: the exact attempt stays owed.
            MonotonicCut ended = new MonotonicCut(0L, TimeSpan.Zero);
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Expired, null));
            VideoRetirement expired = subject.Retire(ended, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Expired, expired.Status);
            Assert.Equal("attempt-1", expired.AttemptId);
            Assert.NotNull(slot.ReadActive());

            //◇ A withdrawn caller is not a join either.
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Owed, null));
                VideoRetirement cancelled = subject.Retire(live, withdrawn.Token);
                Assert.Equal(VideoRetirementStatus.Cancelled, cancelled.Status);
                Assert.Equal("attempt-1", cancelled.AttemptId);
                Assert.NotNull(slot.ReadActive());
            }

            //◇ The port's own acting attempt is reported when it names one.
            EncodeJob acting = slot.ReadActive();
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Owed, acting));
            Assert.Equal("attempt-1", subject.Retire(live, CancellationToken.None).AttemptId);

            //◇ Only an actually joined native owner retires, and only then does custody end.
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            VideoRetirement retired = subject.Retire(live, CancellationToken.None);
            Assert.Equal(VideoRetirementStatus.Retired, retired.Status);
            Assert.Null(retired.Binding);
            Assert.Null(retired.JobId);
            Assert.Null(retired.AttemptId);
            Assert.Null(slot.ReadActive());
            Assert.Equal(5, port.RetireCalls);
        }

        //◆ Once retirement has begun, every later entrance is refused - the held attempt's own included - and
        //◆  its required cleanup is still not stopped: retirement itself drains what is held, by reading the slot
        //◆  rather than entering it, so no native work is started or resumed on an owner closed for good.
        //◇ No offered promise permits a new or resumed processing call once lifetime retirement has begun:
        //◇  such an entrance could restart or discard a retained terminal delivery, which is why custody
        //◇  stays held until an actual retirement ends it.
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

            //◇ The exact attempt is still held: closing admission joined and discarded nothing.
            EncodeJob held = slot.ReadActive();
            Assert.NotNull(held);
            Assert.Equal("attempt-1", held.AttemptId);

            //◇ Another job is refused while admission is closed, and submits nothing.
            VideoProcessingAnswer foreign = subject.VerifyExisting(
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Refused, foreign.Status);
            Assert.Equal(1, port.DecodeCalls);
            Assert.Same(held, slot.ReadActive());

            //◇ And so is this attempt's OWN entrance: it may not resume native work on an owner whose
            //◇  lifetime retirement has begun. It decodes nothing and leaves the identical active object.
            VideoProcessingAnswer own = subject.VerifyExisting(Verification(cut), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Refused, own.Status);
            Assert.Equal(1, port.DecodeCalls);
            Assert.Same(held, slot.ReadActive());

            //◇ The required owned cleanup is still not stopped - retirement performs it. It needs no
            //◇  entrance, replays no decode, and ends exactly the attempt that was held.
            port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
            Assert.Equal(VideoRetirementStatus.Retired, subject.Retire(cut, CancellationToken.None).Status);
            Assert.Null(slot.ReadActive());
            Assert.Equal(1, port.DecodeCalls);
            Assert.Equal(0, port.BeginCalls);

            //◇ With nothing held, admission stays closed: no later job starts native work either.
            VideoProcessingAnswer later = subject.VerifyExisting(
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4"), CancellationToken.None);
            Assert.Equal(VideoProcessingStatus.Refused, later.Status);
            Assert.Equal(1, port.DecodeCalls);
        }

        //◆ A native owner that joined its own thread retires only its Mechanism: while an admitted call of
        //◆  this owner is still held in a collaborator port it can return and submit or release past that answer,
        //◆  so this owner is not Retired, nothing is released and no later work replays.
        //◇ The hold is placed in the scripted port, and the interleaving is a test-owned rendezvous, not a
        //◇  sleep: the standing the subject reads is the slot's own, so where the call waits does not change it.
        //◇ This case is not evidence about Media Foundation, the host sampler or the exclusion directory.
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

                    //◇ The native owner answers a joined Retired while that admitted call is still acting.
                    port.WillRetire(new EncoderRetirement(EncoderRetirementStatus.Retired, null));
                    VideoRetirement duringCall = subject.Retire(cut, CancellationToken.None);
                    Assert.Equal(VideoRetirementStatus.Owed, duringCall.Status);
                    Assert.Equal("job-1", duringCall.JobId);
                    Assert.Equal("attempt-1", duringCall.AttemptId);
                    Assert.NotNull(slot.ReadActive());
                    Assert.True(slot.InCall);
                }
                //◆ The hold is released and the caller joined on every exit, a failed assertion included,
                //◆  so no case leaves a blocked caller behind; the join's own result is asserted afterwards.
                finally
                {
                    release.Set();
                    returned = caller.Join(TimeSpan.FromSeconds(20));
                }
            }

            //◇ The held port returns and that call completes normally; only then is custody releasable.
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

            //◇ Nothing began or replayed across either retirement: admission stayed closed to later work.
            Assert.Equal(VideoProcessingStatus.Refused, subject.VerifyExisting(
                Verification(cut, Other, "job-2", "attempt-2", "videos/job-2/attempt-2.mp4"),
                CancellationToken.None).Status);
            Assert.Equal(0, port.BeginCalls);
            Assert.Equal(1, port.DecodeCalls);
            Assert.Equal(2, port.RetireCalls);
        }

        private static MonotonicCut Live() { return new MonotonicCut(0L, TimeSpan.FromSeconds(30)); }

        //◆ A budget already spent at its entry: lapsed from exactly Bound onward, with no clock movement.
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

        //◆ losses defaults to empty, the established "none observed" answer every ordinary case here states; the
        //◆ case that exercises an unestablished loss array supplies its own default value explicitly.
        private static ProcessVideoRequest Request(ExecutionBinding binding, VideoJob job,
            ImmutableArray<WindowFact> windows, VideoSpecification specification, CaptureTerms capture,
            AdmissionTerms admission, string attemptId, string scratchLocator, MonotonicCut cut,
            ImmutableArray<MissingExtent>? losses = null)
        {
            return new ProcessVideoRequest(binding, job, windows,
                losses ?? ImmutableArray<MissingExtent>.Empty, specification, capture, admission, attemptId,
                scratchLocator, cut);
        }

        //◆ The frozen capture terms with one explicitly chosen resource-sample cadence.
        private static CaptureTerms Cadence(TimeSpan sampleCadence)
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(250), 960, 600, 55, 196608, TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368, 2097152, sampleCadence, 10000);
        }

        //◆ One machine observation whose CPU share and free-disk count carry exactly the dispositions a case
        //◆  states; memory and own-process fields are present and incidental to admission.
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

        //◆ Arranges exactly one healthy start-to-verification course: a readable machine, a Start decision,
        //◆  the given hold, one opening, one slice that writes the whole timeline, a finalize and a matching
        //◆  decode. Nothing here removes scratch, so a route that publishes or deletes fails its case.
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
            string attemptId, string output)
        {
            var binding = new ExecutionBinding(new StorageRoot("C:\\mega-root"), executionId, "activation-1");
            return new VideoVerificationRequest(binding, Job(jobId), Windows(), Specification(), Capture(), attemptId,
                output, cut);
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

        //◆ One window of exactly one second holding one observed frame at its start: one represented interval.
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
