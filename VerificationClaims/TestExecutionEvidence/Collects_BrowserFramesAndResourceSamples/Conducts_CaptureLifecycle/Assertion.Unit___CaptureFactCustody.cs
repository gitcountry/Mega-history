//◆ Scope: Checks capture custody, window cutoffs, pending promises, original uncertain values and retirement.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ Scope:
    //◆   Covers:     Exercises either real Capture through its unit factory or the real pending state. The arrangement
    //◆               owns the test threads and cuts.
    //◆   Excludes:   Native frame, storage or source effects. The ports are controlled and the clock is scripted only
    //◆               where named.
    public sealed partial class CaptureFactCustodyTest
    {
        private static readonly TimeSpan GateBound = TimeSpan.FromSeconds(60);

        [Fact]
        public void VerificationStill_UsesABorrowableFrameWithoutRequestingAnImage()
        {
            var owner = new CaptureLifecycleArrangement("verification-borrowed");
            owner.Run(() =>
            {
                ICaptureControl capture = owner.Capture();
                owner.Rules.AnswerOnStart(owner.Protection(1000L, 9000L));
                owner.Pool.AnswerSelect(Borrowed(owner, 1L));
                var activation = owner.Activation(8, CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional));
                Assert.Equal(CaptureStanding.Started,
                    capture.StartCapture(activation, owner.Cut(), owner.Cut(), CancellationToken.None).Standing);
                CommandReference row = owner.Command("row-1", 1L);
                Boundary(capture, owner, row, BoundaryPhase.Start, null, true, 1500L);

                CaptureAnswer answer = Boundary(capture, owner, row, BoundaryPhase.EndSucceeded, null, true, 3000L);

                Assert.Equal(CaptureStanding.Recorded, answer.Standing);
                Assert.Null(answer.StillNeed);
                Assert.Single(owner.Record.Stills);
            });
        }

        //◆ Scope:        A video as-of image outside the still's lead-in cannot replace the requested screenshot.
        [Fact]
        public void VerificationStill_RequestsAnImage_WhenOnlyAVideoAsOfFramePrecedesItsLeadIn()
        {
            var owner = new CaptureLifecycleArrangement("verification-as-of");
            owner.Run(() =>
            {
                ICaptureControl capture = owner.Capture();
                owner.Rules.AnswerOnStart(owner.Protection(1000L, 9000L));
                owner.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(owner.Frame(1L, 500L)), ImmutableArray<MissingExtent>.Empty));
                var activation = owner.Activation(8, CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional));
                Assert.Equal(CaptureStanding.Started,
                    capture.StartCapture(activation, owner.Cut(), owner.Cut(), CancellationToken.None).Standing);
                CommandReference row = owner.Command("row-1", 1L);
                Boundary(capture, owner, row, BoundaryPhase.Start, null, true, 1500L);
                CaptureAnswer answer = Boundary(capture, owner, row, BoundaryPhase.EndSucceeded, null, true, 3000L);
                Assert.NotNull(answer.StillNeed);
                Assert.Same(row, answer.StillNeed.Command);
                Assert.Empty(owner.Record.Stills);
            });
        }

        [Fact]
        public void VerificationStill_ReturnsItsImageAndDisclosesAGapWhenItsOptionalClaimIsRefused()
        {
            var owner = new CaptureLifecycleArrangement("verification-image-refused");
            owner.Run(() =>
            {
                ICaptureControl capture = owner.Capture();
                owner.Rules.AnswerOnStart(owner.Protection(1000L, 9000L));
                owner.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray<FrameReference>.Empty, ImmutableArray<MissingExtent>.Empty));
                var activation = owner.Activation(8, CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional));
                Assert.Equal(CaptureStanding.Started,
                    capture.StartCapture(activation, owner.Cut(), owner.Cut(), CancellationToken.None).Standing);
                CommandReference row = owner.Command("row-1", 1L);
                Boundary(capture, owner, row, BoundaryPhase.Start, null, true, 1500L);
                VerificationStillNeed need = Boundary(capture, owner, row, BoundaryPhase.EndSucceeded, null,
                    true, 3000L).StillNeed;
                Assert.NotNull(need);
                owner.Pool.RetainedImage = owner.Frame(1L, 3100L);
                owner.Pool.RefuseOptional();

                capture.CompleteVerificationStill(need, new VerificationStillImage(new ObservedSession("session", 1),
                    owner.Sample(3100L), ImmutableArray.Create((byte)1)), owner.Cut(), CancellationToken.None);

                Assert.Same(owner.Pool.RetainedImage, owner.Pool.ReleasedImage);
                Assert.Empty(owner.Record.Stills);
                capture.RetireCapture(owner.Terminal(TerminalOutcome.Succeeded), owner.Sample(4000L),
                    owner.Cut(), CancellationToken.None);
                GapFact gap = Assert.Single(owner.Record.Gaps);
                Assert.Same(row, gap.Command);
                Assert.Equal(GapKind.Missing, gap.Kind);
            });
        }

        [Fact]
        public void PendingWindow_RejectsARetryAndNegativeSettlementForAReplacedOriginal()
        {
            var owner = new CaptureLifecycleArrangement("pending-window-original");
            owner.Run(() =>
            {
                CapturePending pending = owner.Pending();
                Assert.True(pending.Begin(owner.Activation(2), owner.Cut()));
                WindowFact original = OwedWindow(owner, "adm-1");
                WindowFact replacement = OwedWindow(owner, "adm-1");
                Assert.True(pending.OweWindow(original, owner.Cut()));
                pending.CountOwedWindowUnwritten(original);
                Assert.True(pending.SettleOwedWindow(original, requireUnwritten: true));
                Assert.True(pending.OweWindow(replacement, owner.Cut()));

                Assert.False(pending.TryCountOwedWindowSubmission(original));
                pending.CountOwedWindowUnwritten(original);
                Assert.False(pending.SettleOwedWindow(replacement, requireUnwritten: true));
                pending.CountOwedWindowUnwritten(replacement);
                Assert.False(pending.SettleOwedWindow(original, requireUnwritten: true));
                Assert.True(pending.SettleOwedWindow(replacement, requireUnwritten: true));
            });
        }

        //◆ BoundInference:
        //◆   From:       A stale mutation after replacing the owed row.
        //◆   Warrants:   Peek still returns the replacement's own fact and cut.
        [Fact]
        public void PendingStill_RejectsARetryAndNegativeSettlementForAReplacedOriginal()
        {
            var owner = new CaptureLifecycleArrangement("pending-still-original");
            owner.Run(() =>
            {
                CapturePending pending = owner.Pending();
                Assert.True(pending.Begin(owner.Activation(2), owner.Cut()));
                StillFact original = OwedStill(owner, "adm-1");
                MonotonicCut originalCut = new MonotonicCut(owner.Clock.GetTimestamp(), TimeSpan.FromSeconds(90));
                Assert.True(pending.OweStill(original, originalCut));
                pending.CountOwedStillUnwritten(original);
                Assert.True(pending.SettleOwedStill(original, requireUnwritten: true));

                StillFact replacement = OwedStill(owner, "adm-1");
                MonotonicCut replacementCut = new MonotonicCut(owner.Clock.GetTimestamp(), TimeSpan.FromSeconds(150));
                Assert.True(pending.OweStill(replacement, replacementCut));
                StillFact peeked;
                MonotonicCut peekedCut;
                Assert.True(pending.PeekOwedStill(0, out peeked, out peekedCut));
                Assert.Same(replacement, peeked);
                Assert.Equal(replacementCut.EntryTimestamp, peekedCut.EntryTimestamp);
                Assert.Equal(replacementCut.Bound, peekedCut.Bound);
                Assert.NotEqual(originalCut.Bound, peekedCut.Bound);

                Assert.False(pending.TryCountOwedStillSubmission(original));
                pending.CountOwedStillUnwritten(original);
                Assert.False(pending.SettleOwedStill(replacement, requireUnwritten: true));
                pending.CountOwedStillUnwritten(replacement);
                Assert.False(pending.SettleOwedStill(original, requireUnwritten: true));
                Assert.True(pending.SettleOwedStill(replacement, requireUnwritten: true));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a filled finite bound and then settle an owed item.
        //◇   Because:    The positive twin distinguishes priority from permanent refusal of sample admission.
        [Fact]
        public void Pending_PrioritizesRequiredWindowsAndStillsBeforeOptionalSamples()
        {
            var owner = new CaptureLifecycleArrangement("pending-owner");
            owner.Run(() =>
            {
                CapturePending pending = owner.Pending();
                ActivationSnapshot activation = owner.Activation(2,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Required));
                Assert.True(pending.Begin(activation, owner.Cut()));
                Assert.False(pending.Begin(activation, owner.Cut()));
                Assert.True(pending.MayAdmitSample());
                WindowFact window = OwedWindow(owner, "adm-1");
                MonotonicCut windowCut = owner.Cut();
                Assert.True(pending.OweWindow(window, windowCut));
                Assert.True(pending.MayAdmitSample());
                StillFact still = OwedStill(owner, "adm-2");
                Assert.True(pending.OweStill(still, owner.Cut()));
                Assert.False(pending.MayAdmitSample());
                Assert.Equal(2, pending.OwedCount);
                Assert.False(pending.OweWindow(window, owner.Cut()));
                WindowFact owed;
                MonotonicCut owedCut;
                Assert.True(pending.PeekOwedWindow(0, out owed, out owedCut));
                Assert.Same(window, owed);
                Assert.Equal(windowCut.EntryTimestamp, owedCut.EntryTimestamp);
                Assert.Equal(windowCut.Bound, owedCut.Bound);
                Assert.True(pending.OwesCommand(window.Command));
                Assert.True(pending.SettleOwedStill(still));
                Assert.False(pending.SettleOwedStill(still));
                Assert.True(pending.MayAdmitSample());
                Assert.Equal(1, pending.OwedCount);
                pending.RetainWindow(window);
                pending.RetainWindow(window);
                Assert.Single(pending.Windows());
                Assert.Equal<string>(new string[] { window.WindowId }, pending.WindowIds());
                Assert.Empty(pending.StillIds());
                Assert.Empty(pending.GapIds());
            });

            var capture = new CaptureLifecycleArrangement("pending-capture");
            capture.Run(() =>
            {
                //◆ Scope:        Checks the one-slot priority through the composed capture surface, alongside the
                //◆               direct state case.
                ICaptureControl control = capture.Capture();
                CommandReference command = capture.Command("adm-9", 1L);
                capture.Rules.AnswerOnStart(capture.Protection(1000L, 100000L));
                capture.Rules.AnswerOnEnd(capture.Window(1000L, 5000L, false));
                capture.Pool.AnswerSelect(Borrowed(capture, 1L));
                capture.Record.ScriptWindow(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Committed);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(capture.Activation(1,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), capture.Cut(), capture.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Protected, Boundary(control, capture, command,
                    BoundaryPhase.Start, null, false, 1500L).Standing);
                CaptureAnswer ending = Boundary(control, capture, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L);
                Assert.Equal(CaptureStanding.Owed, ending.Standing);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved },
                    capture.Pool.Endings.ToArray());
                SampleAdmissionAnswer deferred = capture.Series.Admission.Admit(
                    capture.UnknownSample("tick-1", 6000L), capture.Cut(), CancellationToken.None);
                Assert.Equal(SampleAdmissionStanding.Deferred, deferred.Standing);
                Assert.Null(deferred.Write);
                Assert.Empty(capture.Record.Samples);
                SampleAdmissionAnswer written = capture.Series.Admission.Admit(
                    capture.UnknownSample("tick-2", 7000L), capture.Cut(), CancellationToken.None);
                Assert.Equal(SampleAdmissionStanding.Written, written.Standing);
                Assert.Equal(3, capture.Record.Windows.Count);
                Assert.Same(capture.Record.Windows[0], capture.Record.Windows[2]);
                Assert.Single(capture.Record.Samples);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    capture.Pool.Endings.ToArray());
            });
        }

        [Fact]
        public void RecordSample_RetainsOneOriginalUncertainValueAndReflushesOnRetry()
        {
            var none = new CaptureLifecycleArrangement("sample-no-coverage");
            none.Run(() =>
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Start with an activation whose settings froze no coverage.
                //◇   Because:    REQ-016 O75 still requires a resource series, independently of configured frame
                //◇               coverage.
                ICaptureControl control = none.Capture();
                ActivationSnapshot activation = none.NoCoverageActivation();
                Assert.Equal(CaptureStanding.Started,
                    control.StartCapture(activation, none.Cut(), none.Cut(), CancellationToken.None).Standing);
                Assert.Same(activation, Assert.Single(none.Series.Activations));
                Assert.Equal(0, none.Pool.BeginCalls);
                Assert.Empty(none.Stream.Started);
                none.Record.ScriptSample(FactWriteStatus.Uncertain, FactWriteStatus.Committed,
                    FactWriteStatus.Committed, FactWriteStatus.Committed);
                ResourceSample first = none.UnknownSample("tick-1", 1000L);
                MonotonicCut firstCut = none.Cut();
                SampleAdmissionAnswer owed = none.Series.Admission.Admit(first, firstCut,
                    CancellationToken.None);
                Assert.Equal(SampleAdmissionStanding.Owed, owed.Standing);
                Assert.Equal(FactWriteStatus.Uncertain, owed.Write.Status);
                //◆ BoundInference:
                //◆   From:       The next admission after an unknown sample submission.
                //◆   Warrants:   The exact original value and cut are retried before the new sample.
                ResourceSample second = none.UnknownSample("tick-2", 2000L);
                MonotonicCut secondCut = none.Cut();
                Assert.Equal(SampleAdmissionStanding.Written,
                    none.Series.Admission.Admit(second, secondCut, CancellationToken.None).Standing);
                Assert.Equal(3, none.Record.Samples.Count);
                Assert.Same(first, none.Record.Samples[0]);
                Assert.Same(first, none.Record.Samples[1]);
                Assert.Same(second, none.Record.Samples[2]);
                Assert.Equal(firstCut.EntryTimestamp, none.Record.SampleCuts[1].EntryTimestamp);
                Assert.Equal(firstCut.Bound, none.Record.SampleCuts[1].Bound);
                Assert.Equal(secondCut.EntryTimestamp, none.Record.SampleCuts[2].EntryTimestamp);
                Assert.Equal(SampleAdmissionStanding.Written, none.Series.Admission.Admit(
                    none.UnknownSample("tick-3", 3000L), none.Cut(), CancellationToken.None).Standing);
                Assert.Equal(4, none.Record.Samples.Count);
                Assert.Equal(Disposition.Unavailable, none.Record.Samples[1].MemoryInUseBytes.Disposition);
                Assert.Equal(Disposition.Absent, none.Record.Samples[1].CpuBusyTime.Disposition);
                Assert.Equal(Disposition.Observed, none.Record.Samples[1].CpuPercent.Disposition);
            });

            var kept = new CaptureLifecycleArrangement("sample-first-original");
            kept.Run(() =>
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Leave room for two owed records and keep the first sample unknown.
                //◇   Because:    The second uncertain response can then expose a replacement of the original frozen
                //◇               sample.
                ICaptureControl control = kept.Capture();
                Assert.Equal(CaptureStanding.Started, control.StartCapture(
                    kept.Activation(2, CaptureLifecycleArrangement.Series_(EvidenceRequirement.Required)),
                    kept.Cut(), kept.Cut(), CancellationToken.None).Standing);
                Assert.Equal(0, kept.Pool.BeginCalls);
                kept.Record.ScriptSample(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Uncertain, FactWriteStatus.Committed, FactWriteStatus.Committed);
                ResourceSample original = kept.UnknownSample("tick-1", 1000L);
                ResourceSample later = kept.UnknownSample("tick-2", 2000L);
                ResourceSample healthy = kept.UnknownSample("tick-3", 3000L);
                Assert.Equal(SampleAdmissionStanding.Owed,
                    kept.Series.Admission.Admit(original, kept.Cut(), CancellationToken.None).Standing);
                Assert.Equal(SampleAdmissionStanding.Owed,
                    kept.Series.Admission.Admit(later, kept.Cut(), CancellationToken.None).Standing);
                Assert.Equal(SampleAdmissionStanding.Written,
                    kept.Series.Admission.Admit(healthy, kept.Cut(), CancellationToken.None).Standing);
                Assert.Equal(5, kept.Record.Samples.Count);
                Assert.Same(original, kept.Record.Samples[0]);
                Assert.Same(original, kept.Record.Samples[1]);
                Assert.Same(later, kept.Record.Samples[2]);
                Assert.Same(original, kept.Record.Samples[3]);
                Assert.Same(healthy, kept.Record.Samples[4]);
            });

            var unknown = new CaptureLifecycleArrangement("sample-unknown-coverage");
            unknown.Run(() =>
            {
                //◆ BoundInference:
                //◆   From:       An activation whose coverage could not be resolved.
                //◆   Warrants:   Capture reports degradation and starts the resource series while leaving the frame
                //◆               pool
                //◆               and stream unstarted.
                ICaptureControl control = unknown.Capture();
                CaptureAnswer answer = control.StartCapture(unknown.UnknownCoverageActivation(),
                    unknown.Cut(), unknown.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Degraded, answer.Standing);
                Assert.Contains("froze no capture terms", answer.Reason);
                Assert.Single(unknown.Series.Activations);
                Assert.Equal(0, unknown.Pool.BeginCalls);
                Assert.Empty(unknown.Stream.Started);
            });
        }

        //◆ BoundInference:
        //◆   From:       One refused source per arrangement, with the others answering normally.
        //◆   Warrants:   Each refusal is its own Degraded start naming the source that did not start, and the
        //◆               sources asked before it keep their requests.
        [Fact]
        public void StartCapture_ReportsDegraded_ForEachSourceThatDidNotStart()
        {
            var series = new CaptureLifecycleArrangement("start-no-series");
            series.Run(() =>
            {
                ICaptureControl control = series.Capture();
                series.Series.RefuseStart();
                CaptureAnswer answer = control.StartCapture(series.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), series.Cut(), series.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Degraded, answer.Standing);
                Assert.Equal("the resource series did not start", answer.Reason);
                Assert.Equal(1, series.Pool.BeginCalls);
                Assert.Single(series.Stream.Started);
            });

            var pool = new CaptureLifecycleArrangement("start-no-pool");
            pool.Run(() =>
            {
                ICaptureControl control = pool.Capture();
                pool.Pool.RefuseBegin();
                CaptureAnswer answer = control.StartCapture(pool.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), pool.Cut(), pool.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Degraded, answer.Standing);
                Assert.Equal("the temporary frame pool did not begin for this execution", answer.Reason);
                Assert.Single(pool.Series.Activations);
                Assert.Empty(pool.Stream.Started);
            });

            var stream = new CaptureLifecycleArrangement("start-no-stream");
            stream.Run(() =>
            {
                ICaptureControl control = stream.Capture();
                stream.Stream.RefuseStart();
                CaptureAnswer answer = control.StartCapture(stream.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), stream.Cut(), stream.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Degraded, answer.Standing);
                Assert.Equal("the browser frame source did not start for this execution", answer.Reason);
                Assert.Single(stream.Stream.Started);
                //◆ BoundInference:
                //◆   From:       A command start after that degradation.
                //◆   Warrants:   No frame source runs, so this boundary protects nothing and asks the pool for no
                //◆               extent.
                CaptureAnswer boundary = Boundary(control, stream, stream.Command("adm-1", 1L),
                    BoundaryPhase.Start, null, false, 1500L);
                Assert.Equal(CaptureStanding.Started, boundary.Standing);
                Assert.Contains("protects nothing", boundary.Reason);
                Assert.Empty(stream.Pool.Protections);
            });
        }

        //◆ Scope:
        //◆   Covers:     Checks exact pool selection and missing extents through controlled frame ports.
        //◆   Excludes:   Actual frame flushing, native files or decoder evidence.
        [Fact]
        public void WindowPromise_KeepsThePoolsExactFramesAndMissingExtents()
        {
            var arrangement = new CaptureLifecycleArrangement("window-promise");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Stream.AnswerAdmitted(42L);
                ProtectionSpec protection = arrangement.Protection(1000L, 100000L);
                arrangement.Rules.AnswerOnStart(protection);
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, true));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                //◆ BoundInference:
                //◆   From:       The received stream request.
                //◆   Warrants:   Capture supplies the frozen bounds and the pool's sink without offering a frame
                //◆               itself.
                StartFramesRequest started = Assert.Single(arrangement.Stream.Started);
                Assert.Same(arrangement.Binding, started.Binding);
                Assert.Equal(400000L, started.Bounds.MaxBytes);
                Assert.Equal(1280, started.Bounds.MaxWidth);
                Assert.Equal(720, started.Bounds.MaxHeight);
                Assert.Equal(TimeSpan.FromMilliseconds(250), started.Bounds.Cadence);
                Assert.Equal(70, started.Bounds.JpegQuality);
                Assert.Same(arrangement.Pool, arrangement.Stream.Sink);
                Assert.Equal(0, arrangement.Pool.OfferCalls);

                CommandReference first = arrangement.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, arrangement, first, BoundaryPhase.Start, null, false, 1500L).Standing);
                Assert.Same(protection, Assert.Single(arrangement.Pool.Protections));
                arrangement.Pool.AnswerSelect(null);
                Assert.Equal(CaptureStanding.Recorded, Boundary(control, arrangement, first,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 5000L).Standing);
                WindowFact empty = arrangement.Record.Windows[0];
                Assert.Empty(empty.Frames);
                MissingExtent whole = Assert.Single(empty.Missing);
                Assert.Equal(1000L, whole.From.ReceiptTick);
                Assert.Equal(5000L, whole.To.ReceiptTick);
                Assert.Empty(arrangement.Pool.Promised[0]);
                Assert.True(empty.Clamped);
                Assert.Equal(5000L, empty.Mark.ReceiptTick);
                Assert.Equal(42L, arrangement.Pool.Admissions[0].AdmittedThrough);
                Assert.Equal("policy-digest-1", empty.ProfileDigest);

                CommandReference second = arrangement.Command("adm-2", 2L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, arrangement, second, BoundaryPhase.Start, null, false, 2500L).Standing);
                FrameReference one = arrangement.Frame(1L, 2000L);
                FrameReference two = arrangement.Frame(2L, 3000L);
                var lead = new MissingExtent(arrangement.Derived(1000L), arrangement.Sample(2000L),
                    "no borrowable frame covers this window's lead-in");
                arrangement.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(one, two), ImmutableArray.Create(lead)));
                Assert.Equal(CaptureStanding.Recorded, Boundary(control, arrangement, second,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 6000L).Standing);
                WindowFact borrowed = arrangement.Record.Windows[1];
                Assert.Equal<FrameReference>(new FrameReference[] { one, two }, borrowed.Frames);
                Assert.Same(lead, Assert.Single(borrowed.Missing));
                Assert.Equal<FrameReference>(new FrameReference[] { one, two },
                    arrangement.Pool.Promised[1]);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Give the empty selection a distinct retention-failure reason.
                //◇   Because:    The window must preserve that reason instead of normalizing it to a generic shortage.
                CommandReference third = arrangement.Command("adm-3", 3L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, arrangement, third, BoundaryPhase.Start, null, false, 3500L).Standing);
                var unavailable = new MissingExtent(arrangement.Derived(1000L), arrangement.Derived(5000L),
                    "retention of these frames failed or stays unestablished");
                arrangement.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray<FrameReference>.Empty, ImmutableArray.Create(unavailable)));
                Assert.Equal(CaptureStanding.Recorded, Boundary(control, arrangement, third,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 7000L).Standing);
                Assert.Empty(arrangement.Record.Windows[2].Frames);
                Assert.Same(unavailable, Assert.Single(arrangement.Record.Windows[2].Missing));

                //◆ BoundInference:
                //◆   From:       The exact call journal for all three boundaries.
                //◆   Warrants:   Protection precedes append, the membership promise follows the append, and only then
                //◆               does the extent end.
                Assert.Equal(new string[]
                {
                    "series.start", "pool.begin", "stream.start",
                    "rules.start", "pool.protect",
                    "stream.admitted", "rules.end", "pool.select", "record.window", "pool.promise", "pool.end",
                    "rules.start", "pool.protect",
                    "stream.admitted", "rules.end", "pool.select", "record.window", "pool.promise", "pool.end",
                    "rules.start", "pool.protect",
                    "stream.admitted", "rules.end", "pool.select", "record.window", "pool.promise", "pool.end"
                }, arrangement.Journal.Entries);
            });
        }

        [Fact]
        public void Retire_KeepsClosureOwedUntilTheOriginalFinalGapIsRecorded()
        {
            var arrangement = new CaptureLifecycleArrangement("retire-gap-busy");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Stream.AnswerAdmitted(42L);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                GapFact gap = arrangement.Gap("gap-series-final", GapKind.Missing);
                arrangement.Series.AnswerRetireGap(gap);
                arrangement.Record.RefuseNextGapAsBusy = true;
                var terminal = arrangement.Terminal(TerminalOutcome.Failed);
                ObservationTime cutoff = arrangement.Sample(8000L);

                CaptureAnswer first = control.RetireCapture(terminal, cutoff, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, first.Standing);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Empty(arrangement.Record.Gaps);

                CaptureAnswer retry = control.RetireCapture(terminal, cutoff, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retry.Standing);
                Assert.Same(gap, Assert.Single(arrangement.Record.Gaps));
                Assert.Equal(gap.Identity, Assert.Single(Assert.Single(arrangement.Record.Closures).GapIds));
            });
        }

        [Fact]
        public void Retire_RetriesTheOriginalGapWhenItsAppendWasUncertain()
        {
            var arrangement = new CaptureLifecycleArrangement("retire-gap-uncertain");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Stream.AnswerAdmitted(42L);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                GapFact gap = arrangement.Gap("gap-series-final", GapKind.Missing);
                arrangement.Series.AnswerRetireGap(gap);
                arrangement.Record.LeaveNextGapUncertain = true;
                var terminal = arrangement.Terminal(TerminalOutcome.Failed);
                ObservationTime cutoff = arrangement.Sample(8000L);

                CaptureAnswer first = control.RetireCapture(terminal, cutoff, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, first.Standing);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Empty(arrangement.Record.Gaps);

                arrangement.Series.AnswerRetireGap(arrangement.Gap(gap.Identity, GapKind.Unknown));
                CaptureAnswer retry = control.RetireCapture(terminal, cutoff, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retry.Standing);
                Assert.Same(gap, Assert.Single(arrangement.Record.Gaps));
                Assert.Equal(gap.Identity, Assert.Single(Assert.Single(arrangement.Record.Closures).GapIds));
            });
        }

        [Fact]
        public void Retire_ClosesOnlyAfterThePermanentGapRefusalIsDisclosed()
        {
            var arrangement = new CaptureLifecycleArrangement("retire-gap-disclosure");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Stream.AnswerAdmitted(42L);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                GapFact gap = arrangement.Gap("gap-series-final", GapKind.Missing);
                arrangement.Series.AnswerRetireGap(gap);
                arrangement.Record.ConflictingGapId = gap.Identity;
                arrangement.Record.RefuseNextGapAsBusy = true;
                var terminal = arrangement.Terminal(TerminalOutcome.Failed);
                ObservationTime cutoff = arrangement.Sample(8000L);

                CaptureAnswer first = control.RetireCapture(terminal, cutoff, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, first.Standing);
                Assert.Equal(RecordFault.Busy, first.Fault);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Equal(2, arrangement.Record.GapAttempts.Count);
                GapFact disclosure = arrangement.Record.GapAttempts[1];
                Assert.NotEqual(gap.Identity, disclosure.Identity);
                Assert.Equal(gap.Kind, disclosure.Kind);
                Assert.Same(gap.Obligation, disclosure.Obligation);

                CaptureAnswer retry = control.RetireCapture(terminal, cutoff, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retry.Standing);
                Assert.Equal(3, arrangement.Record.GapAttempts.Count);
                Assert.Same(disclosure, arrangement.Record.GapAttempts[2]);
                Assert.Same(disclosure, Assert.Single(arrangement.Record.Gaps));
                Assert.Equal(disclosure.Identity, Assert.Single(Assert.Single(arrangement.Record.Closures).GapIds));
            });
        }

        //◆ BoundInference:
        //◆   From:       A scripted permanent refusal of a source gap.
        //◆   Warrants:   The accepted disclosure keeps its source and typed origin, drops the foreign command, and
        //◆               reaches closure.
        //◆   LeavesOpen: A real Record conflict or durable write.
        [Fact]
        public void Retire_DisclosesTheRefusedGapsOwnSourceRatherThanDroppingOrRestatingIt()
        {
            var arrangement = new CaptureLifecycleArrangement("retire-gap-disclosure-origin");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Stream.AnswerAdmitted(42L);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                GapFact gap = arrangement.Gap("gap-series-origin", GapKind.Missing);
                Assert.Equal(EvidenceSourceKind.ResourceSeries, gap.Origin);
                arrangement.Series.AnswerRetireGap(gap);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Script a conflict on the original gap identity.
                //◇   Because:    The disclosure path must respond to an observed refusal.
                arrangement.Record.ConflictingGapId = gap.Identity;
                var terminal = arrangement.Terminal(TerminalOutcome.Failed);
                ObservationTime cutoff = arrangement.Sample(8000L);

                CaptureAnswer retired = control.RetireCapture(terminal, cutoff, arrangement.Cut(),
                    CancellationToken.None);

                Assert.Equal(2, arrangement.Record.GapAttempts.Count);
                Assert.Equal(gap.Identity, arrangement.Record.GapAttempts[0].Identity);
                GapFact disclosure = arrangement.Record.GapAttempts[1];
                Assert.NotEqual(gap.Identity, disclosure.Identity);

                Assert.Equal(EvidenceSourceKind.ResourceSeries, disclosure.Origin);
                Assert.Equal(gap.Source, disclosure.Source);
                Assert.Equal(gap.Kind, disclosure.Kind);
                Assert.Null(disclosure.Command);
                Assert.NotEqual(gap.Reason, disclosure.Reason);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                GapFact landed = Assert.Single(arrangement.Record.Gaps);
                Assert.Equal(disclosure.Identity, landed.Identity);
                Assert.Equal(EvidenceSourceKind.ResourceSeries, landed.Origin);
                Assert.Equal(disclosure.Identity, Assert.Single(Assert.Single(arrangement.Record.Closures).GapIds));
            });
        }

        [Fact]
        public void Retire_KeepsClosureOwedWhenTheDisclosureItselfConflicts()
        {
            var arrangement = new CaptureLifecycleArrangement("retire-disclosure-conflict");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Stream.AnswerAdmitted(42L);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                GapFact gap = arrangement.Gap("gap-series-final", GapKind.Missing);
                arrangement.Series.AnswerRetireGap(gap);
                arrangement.Record.ConflictingGapId = gap.Identity;
                arrangement.Record.RefuseNextGapAsBusy = true;
                var terminal = arrangement.Terminal(TerminalOutcome.Failed);
                ObservationTime cutoff = arrangement.Sample(8000L);

                CaptureAnswer first = control.RetireCapture(terminal, cutoff, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, first.Standing);
                Assert.Equal(RecordFault.Busy, first.Fault);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Equal(2, arrangement.Record.GapAttempts.Count);
                GapFact disclosure = arrangement.Record.GapAttempts[1];
                Assert.NotEqual(gap.Identity, disclosure.Identity);
                Assert.Equal(gap.Kind, disclosure.Kind);
                Assert.Same(gap.Obligation, disclosure.Obligation);

                arrangement.Record.ConflictingGapId = disclosure.Identity;
                CaptureAnswer retry = control.RetireCapture(terminal, cutoff, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, retry.Standing);
                Assert.Equal(RecordFault.Invalid, retry.Fault);
                Assert.Equal(3, arrangement.Record.GapAttempts.Count);
                Assert.Same(disclosure, arrangement.Record.GapAttempts[2]);
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Empty(arrangement.Record.Closures);
            });
        }

        //◆ BoundInference:
        //◆   From:       Two accepted windows and a scripted unestablished closure response.
        //◆   Warrants:   After the controlled sources and final losses settle, retirement retries the same closure
        //◆               value.
        //◆   LeavesOpen: Crash recovery, union or job formation.
        [Fact]
        public void Retire_RetriesTheSameClosureAfterSourcesAndLossesSettle()
        {
            var arrangement = new CaptureLifecycleArrangement("retire-closure");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Stream.AnswerAdmitted(42L);
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                CommandReference first = arrangement.Command("adm-1", 1L);
                CommandReference second = arrangement.Command("adm-2", 2L);
                Boundary(control, arrangement, first, BoundaryPhase.Start, null, false, 1500L);
                Boundary(control, arrangement, first, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure,
                    false, 5000L);
                Boundary(control, arrangement, second, BoundaryPhase.Start, null, false, 2500L);
                Boundary(control, arrangement, second, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure,
                    false, 6000L);
                Assert.Equal(2, arrangement.Record.Windows.Count);

                //◆ BoundInference:
                //◆   From:       Stop requests to both sources.
                //◆   Warrants:   The same cutoff reaches both ports without a record append. The provisional series gap
                //◆               is not a record event.
                ObservationTime cutoff = arrangement.Sample(8000L);
                arrangement.Series.AnswerStopGap(arrangement.Gap("gap-series-stop", GapKind.Unknown));
                arrangement.Series.AnswerRetireGap(arrangement.Gap("gap-series-final", GapKind.Missing));
                Assert.Equal(CaptureStanding.StopRequested, control.StopCaptureSources(cutoff).Standing);
                Assert.Same(cutoff, Assert.Single(arrangement.Stream.Cutoffs));
                Assert.Same(cutoff, Assert.Single(arrangement.Series.StopCutoffs));
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Empty(arrangement.Record.Closures);

                //◆ BoundInference:
                //◆   From:       A controlled frame source answering Owed.
                //◆   Warrants:   Capture neither reads final loss nor attempts to finish the pool or append closure.
                //◆   LeavesOpen: An actual native stall.
                arrangement.Stream.AnswerOwedRetirement(FrameOwedStage.Delivery);
                CaptureAnswer owed = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9999L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, owed.Standing);
                Assert.Equal(RecordFault.Busy, owed.Fault);
                Assert.Null(owed.Closure);
                Assert.Equal(0, arrangement.Pool.FinishCalls);
                Assert.Equal(0, arrangement.Series.RetireCalls);
                Assert.False(arrangement.Pool.ReadLossesTooEarly);
                Assert.Empty(arrangement.Record.Closures);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Pass a different cutoff to retirement.
                //◇   Because:    It distinguishes reuse of the first latched cutoff from recomputation.
                Assert.Equal(2, arrangement.Stream.Cutoffs.Count);
                Assert.Same(cutoff, arrangement.Stream.Cutoffs[1]);

                arrangement.Stream.AnswerRetired(ImmutableArray.Create(Loss(FrameLossStage.Provider, true)));
                arrangement.Pool.AnswerLosses(
                    ImmutableArray.Create(Loss(FrameLossStage.TemporaryStorage, false)));
                arrangement.Record.ScriptClose(FactWriteStatus.Unavailable, FactWriteStatus.Committed);
                CaptureAnswer closed = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9999L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, closed.Standing);
                Assert.NotNull(closed.Closure);
                Assert.True(arrangement.Journal.Before("pool.finish", "pool.losses"));
                Assert.True(arrangement.Journal.Before("pool.losses", "record.close"));
                //◆ BoundInference:
                //◆   From:       The three controlled loss answers.
                //◆   Warrants:   A counted comparable envelope becomes Missing, the incomplete one stays Unknown, and
                //◆               only the final series gap is recorded.
                Assert.Equal(3, arrangement.Record.Gaps.Count);
                Assert.Equal("gap-frames-Provider-Ordinary", arrangement.Record.Gaps[0].Identity);
                Assert.Equal(GapKind.Missing, arrangement.Record.Gaps[0].Kind);
                Assert.Equal("gap-frames-TemporaryStorage-Ordinary", arrangement.Record.Gaps[1].Identity);
                Assert.Equal(GapKind.Unknown, arrangement.Record.Gaps[1].Kind);
                Assert.Equal("gap-series-final", arrangement.Record.Gaps[2].Identity);
                //◆ BoundInference:
                //◆   From:       The frozen capture closure.
                //◆   Warrants:   It names accepted membership, final admission mark and first cutoff. The failed
                //◆               terminal closes as Ended.
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Equal("capture-closed-" + arrangement.ExecutionId, closure.Identity);
                Assert.Equal(42L, closure.AdmissionMark);
                Assert.Same(cutoff, closure.SourceCutoff);
                Assert.Equal(CaptureClosureReason.Ended, closure.Reason);
                Assert.Equal<string>(
                    new string[] { "window-adm-1-BlockingFailure", "window-adm-2-BlockingFailure" },
                    closure.WindowIds);
                Assert.Empty(closure.StillIds);
                Assert.Equal<string>(new string[]
                    { "gap-frames-Provider-Ordinary", "gap-frames-TemporaryStorage-Ordinary",
                        "gap-series-final" }, closure.GapIds);
                CaptureAnswer retired = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9999L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Equal(2, arrangement.Record.Closures.Count);
                Assert.Same(closure, arrangement.Record.Closures[1]);
                Assert.Equal(3, arrangement.Record.Gaps.Count);
            });
        }

        //◆ Scope:        Final loss causes keep distinct identities even when receipts are shared or absent.
        [Fact]
        public void FinalLosses_KeepSeparateCausesAndDoNotInventAnObservationOrExtent()
        {
            var arrangement = new CaptureLifecycleArrangement("loss-cause-identity");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                ObservationTime first = Reading(2000L, true);
                ObservationTime last = Reading(4000L, true);
                arrangement.Stream.AnswerRetired(ImmutableArray.Create(
                    new FrameLoss(FrameLossStage.Ingress, FrameLossGroup.Ordinary, FrameLossReason.Full,
                        3L, true, 1L, 0L, 3L, true, first, last, first, last, 0L),
                    new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider,
                        1L, true, 1L, 0L, 0L, false, null, null, last, last, 0L),
                    new FrameLoss(FrameLossStage.Ingress, FrameLossGroup.Cutoff, FrameLossReason.UnorderedCutoff,
                        0L, false, 1L, 1L, 0L, false, null, null, null, null, 0L)));
                Assert.Equal(CaptureStanding.StopRequested,
                    control.StopCaptureSources(arrangement.Sample(5000L)).Standing);
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(5000L),
                    arrangement.Cut(), CancellationToken.None).Standing);

                Assert.Equal(3, arrangement.Record.Gaps.Count);
                GapFact ingress = arrangement.Record.Gaps[0];
                Assert.Equal("gap-frames-Ingress-Ordinary", ingress.Identity);
                Assert.Equal(GapKind.Missing, ingress.Kind);
                Assert.Same(first, ingress.Extent.From);
                Assert.Same(last, ingress.Extent.To);
                Assert.Same(last, ingress.Observed);
                GapFact provider = arrangement.Record.Gaps[1];
                Assert.Equal("gap-frames-Provider-Ordinary", provider.Identity);
                Assert.Equal(GapKind.Unknown, provider.Kind);
                Assert.Same(last, provider.Observed);
                GapFact cutoff = arrangement.Record.Gaps[2];
                Assert.Equal("gap-frames-Ingress-Cutoff", cutoff.Identity);
                Assert.Equal(GapKind.Unknown, cutoff.Kind);
                Assert.Null(cutoff.Observed);
                Assert.Null(cutoff.Extent.From);
                Assert.Null(cutoff.Extent.To);
                Assert.Equal("no source extent or receipt bracket was established for this cause",
                    cutoff.Extent.Reason);
                foreach (GapFact gap in arrangement.Record.Gaps)
                {
                    Assert.Null(gap.Command);
                    Assert.Null(gap.WindowId);
                }
                Assert.Equal<string>(new[] { ingress.Identity, provider.Identity, cutoff.Identity },
                    Assert.Single(arrangement.Record.Closures).GapIds);
            });
        }

        //◆ Scope:
        //◆   Covers:     Checks progress of a second command while the first append is held inside the controlled
        //◆               Record port.
        //◆   Excludes:   Pool-lock or native-stall behavior.
        [Fact]
        public void Pending_UsesOnlyShortStateSectionsWithoutRecordOrNativeIo()
        {
            var arrangement = new CaptureLifecycleArrangement("short-sections");
            arrangement.Run(() =>
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Hold the append inside the Record port.
                //◇   Because:    The case can distinguish a short protocol state decision from a state section kept
                //◇               across the append.
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                CommandReference held = arrangement.Command("adm-1", 1L);
                CommandReference next = arrangement.Command("adm-2", 2L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, arrangement, held, BoundaryPhase.Start, null, false, 1500L).Standing);
                ManualResetEventSlim entered = arrangement.Gate();
                ManualResetEventSlim release = arrangement.Gate();
                arrangement.Record.HoldNextWindow(entered, release);
                CaptureAnswer[] answers = new CaptureAnswer[2];
                Thread holding = arrangement.Start(delegate ()
                {
                    answers[0] = Boundary(control, arrangement, held, BoundaryPhase.EndFailed,
                        TriggerClass.BlockingFailure, false, 5000L);
                });
                //◆ BoundInference:
                //◆   From:       The entered signal before the held append is released.
                //◆   Warrants:   The second command's progress is measured while the first call is still in the port.
                Assert.True(entered.Wait(GateBound));
                Assert.Equal(1, arrangement.Journal.Count("record.window"));
                Assert.Equal(0, arrangement.Journal.Count("pool.promise"));
                Thread progressing = arrangement.Start(delegate ()
                {
                    answers[1] = Boundary(control, arrangement, next, BoundaryPhase.Start, null, false, 2500L);
                });
                Assert.True(arrangement.Joined(progressing));
                Assert.Equal(CaptureStanding.Protected, answers[1].Standing);
                release.Set();
                Assert.True(arrangement.Joined(holding));
                Assert.Equal(CaptureStanding.Recorded, answers[0].Standing);
                Assert.Single(arrangement.Pool.Promised);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
                Assert.True(arrangement.Journal.Before("record.window.released", "pool.promise"));
                Assert.True(arrangement.Journal.Before("pool.promise", "pool.end"));
                Assert.Equal(0, arrangement.Pool.OfferCalls);
            });
        }

        [Fact]
        public void FailureWindow_KeepsItsExtentWhenFirstAppendRefusesWhileRetryIsInFlight()
        {
            CheckWindowRefusalOverlap(EvidenceRequirement.Required);
        }

        [Fact]
        public void OptionalFailureWindow_ReleasesOnlyTheExactGroupAfterTheRetryLands()
        {
            CheckWindowRefusalOverlap(EvidenceRequirement.Optional);
        }

        private static void CheckWindowRefusalOverlap(EvidenceRequirement requirement)
        {
            bool optional = requirement == EvidenceRequirement.Optional;
            var arrangement = new CaptureLifecycleArrangement("window-refusal-overlap");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(arrangement.Frame(1L, 2000L), arrangement.Frame(2L, 3000L)),
                    ImmutableArray<MissingExtent>.Empty));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure, requirement)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);

                var firstEntered = arrangement.Gate();
                var firstRelease = arrangement.Gate();
                var retryEntered = arrangement.Gate();
                var retryRelease = arrangement.Gate();
                arrangement.Record.ScriptWindow(FactWriteStatus.Refused, FactWriteStatus.Committed);
                arrangement.Record.HoldNextWindow(firstEntered, firstRelease);
                CaptureAnswer firstAnswer = null;
                Thread first = arrangement.Start(() => firstAnswer = Boundary(control, arrangement, command,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 5000L));
                Assert.True(firstEntered.Wait(GateBound));
                arrangement.Record.HoldNextWindow(retryEntered, retryRelease);
                SampleAdmissionAnswer retryAnswer = null;
                Thread retry = arrangement.Start(() => retryAnswer = arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 6000L), arrangement.Cut(), CancellationToken.None));
                Assert.True(retryEntered.Wait(GateBound));
                Assert.Equal(2, arrangement.Record.Windows.Count);
                WindowFact original = arrangement.Record.Windows[0];
                Assert.Same(original, arrangement.Record.Windows[1]);
                Assert.Equal(optional ? 1 : 0, arrangement.Journal.Count("pool.claim-optional"));
                if (optional) Assert.Equal(original.Frames, arrangement.Pool.LastOptionalClaim);

                firstRelease.Set();
                Assert.True(arrangement.Joined(first));
                Assert.Equal(CaptureStanding.Owed, firstAnswer.Standing);
                Assert.Equal(0, arrangement.Journal.Count("pool.release-optional"));
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(ProtectionStanding.Unresolved, Assert.Single(arrangement.Pool.Endings));

                retryRelease.Set();
                Assert.True(arrangement.Joined(retry));
                Assert.Equal(SampleAdmissionStanding.Written, retryAnswer.Standing);
                Assert.Single(arrangement.Pool.Promised);
                Assert.Equal(optional ? 1 : 0, arrangement.Journal.Count("pool.release-optional"));
                if (optional)
                {
                    Assert.Equal(original.Frames, arrangement.Pool.LastOptionalRelease);
                    Assert.True(arrangement.Journal.Before("pool.promise", "pool.release-optional"));
                }
                Assert.Equal(new[] { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(original.WindowId, Assert.Single(Assert.Single(arrangement.Record.Closures).WindowIds));
                Assert.Empty(arrangement.Record.Gaps);
            });
        }

        [Fact]
        public void CommandProtection_UsesTheActionStartWhenIngressHasNoActivityYet()
        {
            var arrangement = new CaptureLifecycleArrangement("before-frame-activity");
            arrangement.Run(() =>
            {
                ICaptureControl capture = arrangement.Capture();
                arrangement.Stream.AnswerFirstFrameActivity(null);
                arrangement.Rules.AnswerOnStart(arrangement.Protection(2000L, TimeSpan.FromSeconds(90).Ticks));
                Assert.Equal(CaptureStanding.Started, capture.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);

                CommandReference command = arrangement.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(capture, arrangement, command, BoundaryPhase.Start, null, false, 2000L).Standing);
                Assert.Same(Assert.Single(arrangement.Rules.OperationStarts),
                    Assert.Single(arrangement.Rules.LeadInFloors));
            });
        }

        [Fact]
        public void WindowPromise_StartsAtTheFirstFrameWhenItShortensOnlyUnusedLeadIn()
        {
            var arrangement = new CaptureLifecycleArrangement("early-video");
            arrangement.Run(() =>
            {
                ICaptureControl capture = arrangement.Capture();
                long second = TimeSpan.TicksPerSecond;
                WindowDecision requested = arrangement.Window(2 * second, 8 * second, false);
                arrangement.Rules.AnswerOnStart(arrangement.Protection(2 * second, 92 * second));
                arrangement.Rules.AnswerOnEnd(requested);
                FrameReference first = arrangement.Frame(1L, 2 * second);
                arrangement.Stream.AnswerFirstFrameActivity(first.Represented);
                Assert.Equal(CaptureStanding.Started, capture.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);

                CommandReference command = arrangement.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(capture, arrangement, command, BoundaryPhase.Start, null, false, 4 * second).Standing);
                Assert.Same(first.Represented, Assert.Single(arrangement.Rules.LeadInFloors));
                FrameReference last = arrangement.Frame(2L, 7 * second);
                var tail = new MissingExtent(last.Represented, requested.To, "uncovered end");
                arrangement.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(first, last), ImmutableArray.Create(tail)));

                Assert.Equal(CaptureStanding.Recorded, Boundary(capture, arrangement, command,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 8 * second).Standing);

                WindowFact recorded = Assert.Single(arrangement.Record.Windows);
                Assert.Same(requested.From, recorded.From);
                Assert.Same(requested.To, recorded.To);
                Assert.Same(tail, Assert.Single(recorded.Missing));
                Assert.Equal(new[] { first, last }, recorded.Frames);
            });
        }

        //◆ BoundInference:
        //◆   From:       A partly uncovered request and a wholly unavailable request.
        //◆   Warrants:   An unestablished lead-in floor leaves the full request. Capture preserves the pool's
        //◆               Missing disclosure inside that request.
        //◆   LeavesOpen: Independent extent arithmetic or physical frame loss.
        [Fact]
        public void WindowPromise_KeepsTheRequestedExtentAndMakesEveryMissingPartVisible()
        {
            var arrangement = new CaptureLifecycleArrangement("requested-extent");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                WindowDecision requested = arrangement.Window(1000L, 5000L, false);
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(requested);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Give the selection both a missing prefix and a later discontinuity.
                //◇   Because:    The case distinguishes exact preservation from clipping or combining the pool's
                //◇               declarations.
                CommandReference partial = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, partial, BoundaryPhase.Start, null, false, 1500L);
                Assert.Null(Assert.Single(arrangement.Rules.LeadInFloors));
                FrameReference middle = arrangement.Frame(1L, 3000L);
                var prefix = new MissingExtent(arrangement.Derived(1000L), arrangement.Sample(3000L),
                    "no borrowable frame covers this window's lead-in");
                var tail = new MissingExtent(arrangement.Sample(3000L), arrangement.Derived(5000L),
                    "this window's frame bound ended its coverage");
                arrangement.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(middle), ImmutableArray.Create(prefix, tail)));
                Assert.Equal(CaptureStanding.Recorded, Boundary(control, arrangement, partial,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 5000L).Standing);
                WindowFact kept = arrangement.Record.Windows[0];
                Assert.Same(requested.From, kept.From);
                Assert.Same(requested.To, kept.To);
                Assert.Same(requested, arrangement.Pool.Selections[0]);
                Assert.Equal<MissingExtent>(new MissingExtent[] { prefix, tail }, kept.Missing);
                Assert.Same(middle, Assert.Single(kept.Frames));

                //◆ BoundInference:
                //◆   From:       A wholly unavailable requested extent.
                //◆   Warrants:   Capture records the full window with whole-extent Missing and promises no frame.
                CommandReference absent = arrangement.Command("adm-2", 2L);
                Boundary(control, arrangement, absent, BoundaryPhase.Start, null, false, 2500L);
                arrangement.Pool.AnswerSelect(null);
                Assert.Equal(CaptureStanding.Recorded, Boundary(control, arrangement, absent,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 6000L).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                WindowFact whole = arrangement.Record.Windows[1];
                Assert.Same(requested.From, whole.From);
                Assert.Same(requested.To, whole.To);
                MissingExtent all = Assert.Single(whole.Missing);
                Assert.Same(requested.From, all.From);
                Assert.Same(requested.To, all.To);
                Assert.Empty(whole.Frames);
                Assert.Empty(arrangement.Pool.Promised[1]);
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Selected, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
            });
        }

        //◆ BoundInference:
        //◆   From:       Retirement after each terminal outcome.
        //◆   Warrants:   Ended describes capture's completion across success, failure and interruption.
        [Fact]
        public void Retire_ClosesWithEndedWhateverTheTerminalOutcomeEstablishes()
        {
            ClosesAtTerminal(TerminalOutcome.Succeeded);
            ClosesAtTerminal(TerminalOutcome.Failed);
            ClosesAtTerminal(TerminalOutcome.Interrupted);
        }

        //◆ BoundInference:
        //◆   From:       A known storage exception injected at the Record port.
        //◆   Warrants:   Capture reports degradation and retries the exact original value and cut.
        //◆   LeavesOpen: A real native storage fault.
        [Fact]
        public void RecordCommandBoundary_ContainsAKnownStorageFailureAndKeepsTheOriginalPendingValue()
        {
            var window = new CaptureLifecycleArrangement("contained-window");
            window.Run(() =>
            {
                ICaptureControl control = window.Capture();
                WindowDecision requested = window.Window(1000L, 5000L, false);
                window.Rules.AnswerOnStart(window.Protection(1000L, 100000L));
                window.Rules.AnswerOnEnd(requested);
                window.Pool.AnswerSelect(Borrowed(window, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(window.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), window.Cut(), window.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = window.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, window, command, BoundaryPhase.Start, null, false, 1500L).Standing);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Throw before the controlled port retains the first window call.
                //◇   Because:    The retry must reveal the fact Capture itself kept, without reading it back from the
                //◇               substitute.
                MonotonicCut boundaryCut = window.Cut();
                window.Record.ThrowOnceOnWindow();
                CaptureAnswer contained = Boundary(control, window, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L, boundaryCut);
                Assert.Equal(CaptureStanding.Degraded, contained.Standing);
                Assert.Equal(RecordFault.IoFailure, contained.Fault);
                Assert.Empty(window.Record.Windows);
                Assert.Empty(window.Pool.Endings);
                Assert.Empty(window.Pool.Promised);
                Assert.Empty(window.Record.Gaps);
                int selections = window.Pool.Selections.Count;
                Assert.Equal(SampleAdmissionStanding.Written, window.Series.Admission.Admit(
                    window.UnknownSample("tick-1", 6000L), window.Cut(), CancellationToken.None).Standing);
                WindowFact flushed = Assert.Single(window.Record.Windows);
                Assert.Same(requested.From, flushed.From);
                Assert.Equal(boundaryCut.EntryTimestamp, window.Record.WindowCuts[0].EntryTimestamp);
                Assert.Equal(boundaryCut.Bound, window.Record.WindowCuts[0].Bound);
                Assert.Equal(selections, window.Pool.Selections.Count);
                Assert.Single(window.Pool.Promised);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Selected },
                    window.Pool.Endings.ToArray());
            });

            var sample = new CaptureLifecycleArrangement("contained-sample");
            sample.Run(() =>
            {
                ICaptureControl control = sample.Capture();
                Assert.Equal(CaptureStanding.Started, control.StartCapture(sample.NoCoverageActivation(),
                    sample.Cut(), sample.Cut(), CancellationToken.None).Standing);
                ResourceSample original = sample.UnknownSample("tick-1", 1000L);
                MonotonicCut originalCut = sample.Cut();
                sample.Record.ThrowOnceOnSample();
                SampleAdmissionAnswer owed = sample.Series.Admission.Admit(original, originalCut,
                    CancellationToken.None);
                //◆ BoundInference:
                //◆   From:       Sample admission after the controlled storage exception.
                //◆   Warrants:   Capture reports Owed without fabricating a Record answer.
                Assert.Equal(SampleAdmissionStanding.Owed, owed.Standing);
                Assert.Null(owed.Write);
                Assert.Empty(sample.Record.Samples);
                Assert.Equal(SampleAdmissionStanding.Written, sample.Series.Admission.Admit(
                    sample.UnknownSample("tick-2", 2000L), sample.Cut(), CancellationToken.None).Standing);
                Assert.Equal(2, sample.Record.Samples.Count);
                Assert.Same(original, sample.Record.Samples[0]);
                Assert.Equal(originalCut.EntryTimestamp, sample.Record.SampleCuts[0].EntryTimestamp);
                Assert.Equal(originalCut.Bound, sample.Record.SampleCuts[0].Bound);
            });
        }

        private static void ClosesAtTerminal(TerminalOutcome outcome)
        {
            var arrangement = new CaptureLifecycleArrangement("closure-" + outcome);
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Series_(EvidenceRequirement.Required)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                ObservationTime cutoff = arrangement.Sample(8000L);
                CaptureAnswer retired = control.RetireCapture(arrangement.Terminal(outcome), cutoff,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Same(closure, retired.Closure);
                Assert.Equal(CaptureClosureReason.Ended, closure.Reason);
                Assert.Same(cutoff, closure.SourceCutoff);
                //◆ BoundInference:
                //◆   From:       Retirement with no established cause or frame source.
                //◆   Warrants:   The closure reports zero admitted frames and no window or gap.
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Empty(closure.WindowIds);
                Assert.Equal(0L, closure.AdmissionMark);
            });
        }

        [Fact]
        public void RecordCommandBoundary_KeepsFailureOpenWhileFollowingCommandCanProceed()
        {
            var arrangement = new CaptureLifecycleArrangement("continued-failure-tail");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                CommandReference failed = arrangement.Command("failed", 1L);
                CommandReference following = arrangement.Command("following", 2L);
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 90000000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false),
                    arrangement.Window(1000L, 15005000L, false));
                var afterFailure = arrangement.Frame(1L, 12000000L);
                arrangement.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(afterFailure), ImmutableArray<MissingExtent>.Empty));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(8,
                    TimeSpan.FromMilliseconds(1500), CaptureLifecycleArrangement.Video(
                        TriggerClass.ContinuedFailure, EvidenceRequirement.Required)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Protected, Boundary(control, arrangement, failed,
                    BoundaryPhase.Start, null, false, 1500L).Standing);

                Boundary(control, arrangement, failed, BoundaryPhase.EndFailed,
                    TriggerClass.ContinuedFailure, false, 5000L);

                Assert.Empty(arrangement.Record.Windows);
                Assert.Empty(arrangement.Pool.Selections);
                Assert.Equal(CaptureStanding.Protected, Boundary(control, arrangement, following,
                    BoundaryPhase.Start, null, false, 6000L).Standing);
                Assert.Empty(arrangement.Record.Windows);

                Boundary(control, arrangement, following, BoundaryPhase.EndSucceeded, null, false, 15005000L);

                WindowFact recorded = Assert.Single(arrangement.Record.Windows);
                Assert.Same(failed, recorded.Command);
                Assert.Equal(5000L, recorded.Mark.ReceiptTick);
                Assert.Equal(15005000L, recorded.To.ReceiptTick);
                Assert.Same(afterFailure, Assert.Single(recorded.Frames));
                Assert.Single(arrangement.Pool.Selections);
            });
        }

        [Fact]
        public void RecordCommandBoundary_ReleasesTheTailExtentAfterItsStillSettlesDuringTheEndingClaim()
        {
            var arrangement = new CaptureLifecycleArrangement("tail-still-claim");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                CommandReference failed = arrangement.Command("failed", 1L);
                CommandReference following = arrangement.Command("following", 2L);
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 90000000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false),
                    arrangement.Window(1000L, 15005000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                arrangement.Record.ScriptStill(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Committed);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(8,
                    TimeSpan.FromMilliseconds(1500), CaptureLifecycleArrangement.Video(
                        TriggerClass.ContinuedFailure, EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Required)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Protected, Boundary(control, arrangement, failed,
                    BoundaryPhase.Start, null, false, 1500L).Standing);
                Assert.Equal(CaptureStanding.Owed, Boundary(control, arrangement, failed,
                    BoundaryPhase.EndFailed, TriggerClass.ContinuedFailure, true, 5000L).Standing);
                Assert.Single(arrangement.Record.Stills);
                Assert.Empty(arrangement.Pool.Endings);

                arrangement.Pool.InterleaveBeforeEndAnswer(() =>
                {
                    Assert.Equal(ProtectionStanding.Unresolved, Assert.Single(arrangement.Pool.Endings));
                    Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                        arrangement.UnknownSample("flush", 15006000L), arrangement.Cut(), CancellationToken.None).Standing);
                    Assert.Single(arrangement.Pool.Endings);
                });
                Boundary(control, arrangement, following, BoundaryPhase.EndSucceeded, null, false, 15005000L);

                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(3, arrangement.Record.Stills.Count);
                Assert.All(arrangement.Record.Stills, still => Assert.Same(arrangement.Record.Stills[0], still));
                Assert.Equal(new[] { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
            });
        }

        [Fact]
        public void RetireCapture_RecordsTheFullTailOnceWhenItBecomesDue() { RetireTail("due"); }

        [Fact]
        public void RetireCapture_ReportsTheRequestedTailMissingAfterAForcedStop() { RetireTail("forced"); }

        [Fact]
        public void RetireCapture_ForcedStopBeforeNormalOfferCannotReopenFrameCapture() { RetireTail("force-first"); }

        [Fact]
        public void RetireCapture_StopsAtTheDeadlineAndDisclosesTheMissingTail() { RetireTail("deadline"); }

        [Fact]
        public void RetireCapture_StopsAndDisclosesTheMissingTailWhenTimeCannotBeRead() { RetireTail("unreadable"); }

        private static void RetireTail(string stop)
        {
            var clock = new UndeliveredTimerClock();
            var arrangement = new CaptureLifecycleArrangement("tail-at-end", clock);
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                CommandReference failed = arrangement.Command("failed", 1L);
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 90000000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false),
                    arrangement.Window(1000L, 15005000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                TimeSpan executionBound = stop == "deadline" ? TimeSpan.FromMilliseconds(1) : TimeSpan.FromMinutes(2);
                var execution = new MonotonicCut(clock.GetTimestamp(), executionBound);
                var deadline = new DeadlineCoordinates(0L, arrangement.Domain, executionBound);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(8,
                    TimeSpan.FromMilliseconds(1500), deadline, CaptureLifecycleArrangement.Video(
                        TriggerClass.BlockingFailure, EvidenceRequirement.Required)), execution,
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Protected, Boundary(control, arrangement, failed,
                    BoundaryPhase.Start, null, false, 1500L).Standing);
                Assert.Equal(CaptureStanding.Owed, Boundary(control, arrangement, failed,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 5000L).Standing);
                ObservationTime closing = arrangement.Sample(6000L);
                TerminalSnapshot terminal = arrangement.Terminal(TerminalOutcome.Failed);
                bool forcedFirst = stop == "force-first";
                if (forcedFirst)
                {
                    Assert.Equal(CaptureStanding.StopRequested, control.StopCaptureSources(closing).Standing);
                    Assert.Equal(CaptureStanding.StopRequested,
                        control.StopCaptureSources(arrangement.Sample(7000L), true).Standing);
                    Assert.All(arrangement.Stream.Cutoffs, at => Assert.Same(closing, at));
                }
                else
                {
                    Assert.Equal(CaptureStanding.StopRequested, control.StopCaptureSources(closing, true).Standing);
                    Assert.Same(closing, Assert.Single(arrangement.Series.StopCutoffs));
                    Assert.Equal(CaptureStanding.FinishingFailureTail, control.RetireCapture(terminal, closing,
                        arrangement.Cut(), CancellationToken.None, arrangement.Sample(7000L)).Standing);
                    Assert.Empty(arrangement.Stream.Cutoffs);
                }
                Assert.Empty(arrangement.Record.Windows);

                ObservationTime actual = arrangement.Sample(stop == "due" ? 15005000L : 11000L);
                if (stop == "forced") control.StopCaptureSources(actual);
                if (stop == "deadline") clock.Advance(executionBound);
                CaptureAnswer retired = control.RetireCapture(terminal, closing, arrangement.Cut(),
                    CancellationToken.None, stop == "unreadable" ? null : actual);

                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Same(stop == "unreadable" || forcedFirst ? closing : actual, retired.Closure.SourceCutoff);
                Assert.NotEmpty(arrangement.Stream.Cutoffs);
                Assert.All(arrangement.Stream.Cutoffs, at => Assert.Same(retired.Closure.SourceCutoff, at));
                WindowFact recorded = Assert.Single(arrangement.Record.Windows);
                Assert.Same(failed, recorded.Command);
                Assert.Equal(5000L, recorded.Mark.ReceiptTick);
                Assert.Equal(15005000L, recorded.To.ReceiptTick);
                if (stop == "due") Assert.Empty(recorded.Missing);
                else
                {
                    MissingExtent missing = Assert.Single(recorded.Missing);
                    long shortfallFrom = stop == "deadline" ? 10000L : retired.Closure.SourceCutoff.ReceiptTick;
                    Assert.Equal(shortfallFrom, missing.From.ReceiptTick);
                    Assert.Equal(15005000L, missing.To.ReceiptTick);
                    Assert.Contains(stop == "deadline" ? "execution deadline" : "frame capture stopped", missing.Reason);
                }
            });
        }

        [Fact]
        public void RecordCommandBoundary_ReportsMissingTailWhenThePoolCannotKeepItsProtection()
        {
            var arrangement = new CaptureLifecycleArrangement("refused-failure-tail");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                CommandReference failed = arrangement.Command("failed", 1L);
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 90000000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false),
                    arrangement.Window(1000L, 15005000L, false));
                arrangement.Pool.RefuseFailureTail();
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(8,
                    TimeSpan.FromMilliseconds(1500), CaptureLifecycleArrangement.Video(
                        TriggerClass.ContinuedFailure, EvidenceRequirement.Required)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Protected, Boundary(control, arrangement, failed,
                    BoundaryPhase.Start, null, false, 1500L).Standing);

                Assert.Equal(CaptureStanding.Recorded, Boundary(control, arrangement, failed,
                    BoundaryPhase.EndFailed, TriggerClass.ContinuedFailure, false, 5000L).Standing);

                WindowFact recorded = Assert.Single(arrangement.Record.Windows);
                Assert.Equal(5000L, Assert.Single(arrangement.Pool.Selections).To.ReceiptTick);
                Assert.Equal(15005000L, recorded.To.ReceiptTick);
                MissingExtent missing = Assert.Single(recorded.Missing);
                Assert.Equal(5000L, missing.From.ReceiptTick);
                Assert.Equal(15005000L, missing.To.ReceiptTick);
                Assert.Contains("could not retain", missing.Reason);
                Assert.Equal(ProtectionStanding.Selected, Assert.Single(arrangement.Pool.Endings));
            });
        }

        //◆ BoundInference:
        //◆   From:       NotPerformed with a covered blocking trigger and NotPerformed with no trigger.
        //◆   Warrants:   The covered case asks for footage. The stored-result presentation releases the extent without
        //◆               selecting footage.
        [Fact]
        public void RecordCommandBoundary_QualifiesNotPerformedFootageByTriggerAndReleasesOnNullTrigger()
        {
            var arrangement = new CaptureLifecycleArrangement("qualify-footage");
            arrangement.Run(() =>
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Include a trigger class with diagnostics coverage alone.
                //◇   Because:    A frame-consuming obligation of another class cannot enable footage for it.
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Diagnostics(TriggerClass.ContinuedFailure)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);

                CommandReference blocking = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, blocking, BoundaryPhase.Start, null, false, 1500L);
                Assert.Equal(CaptureStanding.Recorded, Boundary(control, arrangement, blocking,
                    BoundaryPhase.NotPerformed, TriggerClass.BlockingFailure, false, 5000L).Standing);
                Assert.Equal(1, arrangement.Rules.OnEndCalls);
                Assert.Equal(BoundaryPhase.NotPerformed, arrangement.Rules.EndPhases[0]);
                WindowFact window = Assert.Single(arrangement.Record.Windows);
                Assert.Equal(TriggerClass.BlockingFailure, window.TriggerClass);
                Assert.Equal(EvidenceSourceKind.FailureVideo, window.Obligation.Source);
                Assert.Equal(EvidenceRequirement.Required, window.Obligation.Requirement);
                Assert.Equal("window-adm-1-BlockingFailure", window.WindowId);
                Assert.Equal(ProtectionStanding.Selected, arrangement.Pool.Endings[0]);

                CommandReference stored = arrangement.Command("adm-2", 2L);
                Boundary(control, arrangement, stored, BoundaryPhase.Start, null, false, 2500L);
                CaptureAnswer released = Boundary(control, arrangement, stored, BoundaryPhase.NotPerformed,
                    null, false, 6000L);
                Assert.Equal(CaptureStanding.Started, released.Standing);
                Assert.Contains("asks for no footage", released.Reason);
                Assert.Equal(1, arrangement.Rules.OnEndCalls);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(ProtectionStanding.Released, arrangement.Pool.Endings[1]);

                CommandReference continued = arrangement.Command("adm-3", 3L);
                Boundary(control, arrangement, continued, BoundaryPhase.Start, null, false, 3500L);
                Assert.Equal(CaptureStanding.Started, Boundary(control, arrangement, continued,
                    BoundaryPhase.EndFailed, TriggerClass.ContinuedFailure, false, 7000L).Standing);
                Assert.Equal(1, arrangement.Rules.OnEndCalls);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(ProtectionStanding.Released, arrangement.Pool.Endings[2]);

                CommandReference succeeded = arrangement.Command("adm-4", 4L);
                Boundary(control, arrangement, succeeded, BoundaryPhase.Start, null, false, 4500L);
                Assert.Equal(CaptureStanding.Started, Boundary(control, arrangement, succeeded,
                    BoundaryPhase.EndSucceeded, null, false, 8000L).Standing);
                Assert.Equal(1, arrangement.Rules.OnEndCalls);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(ProtectionStanding.Released, arrangement.Pool.Endings[3]);
                Assert.Equal(1, arrangement.Journal.Count("pool.select"));
                Assert.Equal(0, arrangement.Journal.Count("record.gap"));
            });
        }

        //◆ BoundInference:
        //◆   From:       A full owed bound and a reused identity with an original still owed.
        //◆   Warrants:   Full refuses without submitting and may release the extent. Reuse preserves the original fact,
        //◆               cut and protection.
        [Fact]
        public void WindowPromise_SubmitsNothingItCannotOwnAndKeepsTheOwnedOriginal()
        {
            CheckWindowAdmissionCustody(EvidenceRequirement.Required);
        }

        [Fact]
        public void OptionalWindow_DisclosesFullAdmissionButPreservesAnAlreadyOwedOriginal()
        {
            CheckWindowAdmissionCustody(EvidenceRequirement.Optional);
        }

        private static void CheckWindowAdmissionCustody(EvidenceRequirement requirement)
        {
            var saturated = new CaptureLifecycleArrangement("owed-bound-full");
            saturated.Run(() =>
            {
                ICaptureControl control = saturated.Capture();
                saturated.Rules.AnswerOnStart(saturated.Protection(1000L, 100000L));
                saturated.Rules.AnswerOnEnd(saturated.Window(1000L, 5000L, false));
                saturated.Pool.AnswerSelect(Borrowed(saturated, 1L));
                saturated.Record.ScriptSample(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Committed, FactWriteStatus.Committed);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(saturated.Activation(1,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        requirement)), saturated.Cut(), saturated.Cut(),
                    CancellationToken.None).Standing);
                ResourceSample original = saturated.UnknownSample("tick-1", 1000L);
                MonotonicCut originalCut = saturated.Cut();
                Assert.Equal(SampleAdmissionStanding.Owed,
                    saturated.Series.Admission.Admit(original, originalCut, CancellationToken.None).Standing);

                CommandReference first = saturated.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, saturated, first, BoundaryPhase.Start, null, false, 1500L).Standing);
                CaptureAnswer unowned = Boundary(control, saturated, first, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L);
                Assert.Equal(CaptureStanding.Degraded, unowned.Standing);
                Assert.Contains("was not submitted at all", unowned.Reason);
                Assert.Empty(saturated.Record.Windows);
                Assert.Empty(saturated.Pool.Promised);
                Assert.Empty(saturated.Record.Gaps);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Released },
                    saturated.Pool.Endings.ToArray());
                //◆ BoundInference:
                //◆   From:       A saturated owed bound with Optional and Required requests.
                //◆   Warrants:   Only Optional acquires a temporary claim and the failed admission releases that claim
                //◆               once.
                Assert.Equal(requirement == EvidenceRequirement.Optional ? 1 : 0,
                    saturated.Journal.Count("pool.claim-optional"));
                Assert.Equal(requirement == EvidenceRequirement.Optional ? 1 : 0,
                    saturated.Journal.Count("pool.release-optional"));

                Assert.Equal(SampleAdmissionStanding.Written, saturated.Series.Admission.Admit(
                    saturated.UnknownSample("tick-2", 2000L), saturated.Cut(),
                    CancellationToken.None).Standing);
                Assert.Same(original, saturated.Record.Samples[0]);
                Assert.Same(original, saturated.Record.Samples[1]);
                Assert.Same(original, saturated.Record.Samples[2]);
                Assert.Equal(originalCut.EntryTimestamp, saturated.Record.SampleCuts[2].EntryTimestamp);
                Assert.Equal(4, saturated.Record.Samples.Count);

                CommandReference second = saturated.Command("adm-2", 2L);
                Boundary(control, saturated, second, BoundaryPhase.Start, null, false, 2500L);
                Assert.Equal(CaptureStanding.Recorded, Boundary(control, saturated, second,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 6000L).Standing);
                Assert.Single(saturated.Record.Windows);
                Assert.Single(saturated.Pool.Promised);
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    saturated.Terminal(TerminalOutcome.Failed), saturated.Sample(9000L), saturated.Cut(),
                    CancellationToken.None).Standing);
                CaptureClosure closure = Assert.Single(saturated.Record.Closures);
                if (requirement == EvidenceRequirement.Optional)
                {
                    GapFact gap = Assert.Single(saturated.Record.Gaps);
                    Assert.Equal(GapKind.Missing, gap.Kind);
                    Assert.Equal(EvidenceRequirement.Optional, gap.Obligation.Requirement);
                    Assert.StartsWith("capture admission:", gap.Reason);
                    Assert.Contains("owed bound is full", gap.Reason);
                    Assert.Equal(gap.Identity, Assert.Single(closure.GapIds));
                }
                else
                {
                    Assert.Empty(saturated.Record.Gaps);
                    Assert.Empty(closure.GapIds);
                }
            });

            var reused = new CaptureLifecycleArrangement("owed-identity-reused");
            reused.Run(() =>
            {
                ICaptureControl control = reused.Capture();
                WindowDecision requested = reused.Window(1000L, 5000L, false);
                reused.Rules.AnswerOnStart(reused.Protection(1000L, 100000L));
                reused.Rules.AnswerOnEnd(requested);
                reused.Pool.AnswerSelect(Borrowed(reused, 1L));
                reused.Record.ScriptWindow(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Existing);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(reused.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        requirement)), reused.Cut(), reused.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = reused.Command("adm-1", 1L);
                Boundary(control, reused, command, BoundaryPhase.Start, null, false, 1500L);
                MonotonicCut originalCut = reused.Cut();
                Assert.Equal(CaptureStanding.Owed, Boundary(control, reused, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L, originalCut).Standing);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Refuse the newer optional claim in this duplicate leg.
                //◇   Because:    The companion case with both claims admitted isolates the duplicate-identity release
                //◇               path.
                if (requirement == EvidenceRequirement.Optional) reused.Pool.RefuseOptional();
                CaptureAnswer again = Boundary(control, reused, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L, reused.Cut());
                Assert.Equal(CaptureStanding.Owed, again.Standing);
                Assert.Contains("identity is already owed", again.Reason);
                Assert.Equal(2, reused.Record.Windows.Count);
                Assert.Same(reused.Record.Windows[0], reused.Record.Windows[1]);
                Assert.Equal(originalCut.EntryTimestamp, reused.Record.WindowCuts[1].EntryTimestamp);
                Assert.Equal(originalCut.Bound, reused.Record.WindowCuts[1].Bound);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Unresolved },
                    reused.Pool.Endings.ToArray());
                Assert.Empty(reused.Pool.Promised);
                Assert.Empty(reused.Record.Gaps);
                Assert.Equal(0, reused.Journal.Count("pool.release-optional"));

                Assert.Equal(SampleAdmissionStanding.Written, reused.Series.Admission.Admit(
                    reused.UnknownSample("tick-1", 6000L), reused.Cut(), CancellationToken.None).Standing);
                Assert.Equal(3, reused.Record.Windows.Count);
                Assert.Same(reused.Record.Windows[0], reused.Record.Windows[2]);
                Assert.Single(reused.Pool.Promised);
                Assert.Equal(ProtectionStanding.Selected, reused.Pool.Endings[2]);
                Assert.Equal(requirement == EvidenceRequirement.Optional ? 1 : 0,
                    reused.Journal.Count("pool.release-optional"));
            });
        }

        //◆ Scope:        Checks the verification still's typed release path under the shared custody limit.
        [Fact]
        public void StillPromise_SubmitsNothingItCannotOwnAndKeepsTheOwnedOriginal()
        {
            CheckStillAdmissionCustody(EvidenceRequirement.Required);
        }

        [Fact]
        public void OptionalStill_DisclosesFullAdmissionAndReleasesItsOwnAcquiredClaim()
        {
            CheckStillAdmissionCustody(EvidenceRequirement.Optional);
        }

        private static void CheckStillAdmissionCustody(EvidenceRequirement requirement)
        {
            var saturated = new CaptureLifecycleArrangement("still-owed-bound-full");
            saturated.Run(() =>
            {
                ICaptureControl control = saturated.Capture();
                saturated.Rules.AnswerOnStart(saturated.Protection(1000L, 100000L));
                saturated.Pool.AnswerSelect(Borrowed(saturated, 1L));
                saturated.Record.ScriptSample(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Committed, FactWriteStatus.Committed);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(saturated.Activation(1,
                    CaptureLifecycleArrangement.Stills(requirement)), saturated.Cut(), saturated.Cut(),
                    CancellationToken.None).Standing);
                ResourceSample original = saturated.UnknownSample("tick-1", 1000L);
                MonotonicCut originalCut = saturated.Cut();
                Assert.Equal(SampleAdmissionStanding.Owed,
                    saturated.Series.Admission.Admit(original, originalCut, CancellationToken.None).Standing);

                CommandReference first = saturated.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, saturated, first, BoundaryPhase.Start, null, false, 1500L).Standing);
                CaptureAnswer unowned = Boundary(control, saturated, first, BoundaryPhase.EndFailed, null,
                    true, 5000L);
                Assert.Equal(CaptureStanding.Degraded, unowned.Standing);
                Assert.Contains("was not submitted at all", unowned.Reason);
                Assert.Empty(saturated.Record.Stills);
                Assert.Empty(saturated.Pool.Promised);
                Assert.Empty(saturated.Record.Gaps);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Released },
                    saturated.Pool.Endings.ToArray());
                //◆ BoundInference:
                //◆   From:       A saturated owed bound with Optional and Required stills.
                //◆   Warrants:   Only Optional acquires a temporary claim and the still's own release path returns it
                //◆               once.
                Assert.Equal(requirement == EvidenceRequirement.Optional ? 1 : 0,
                    saturated.Journal.Count("pool.claim-optional"));
                Assert.Equal(requirement == EvidenceRequirement.Optional ? 1 : 0,
                    saturated.Journal.Count("pool.release-optional"));

                Assert.Equal(SampleAdmissionStanding.Written, saturated.Series.Admission.Admit(
                    saturated.UnknownSample("tick-2", 2000L), saturated.Cut(),
                    CancellationToken.None).Standing);
                Assert.Same(original, saturated.Record.Samples[0]);
                Assert.Same(original, saturated.Record.Samples[1]);
                Assert.Same(original, saturated.Record.Samples[2]);
                Assert.Equal(originalCut.EntryTimestamp, saturated.Record.SampleCuts[2].EntryTimestamp);
                Assert.Equal(4, saturated.Record.Samples.Count);

                CommandReference second = saturated.Command("adm-2", 2L);
                Boundary(control, saturated, second, BoundaryPhase.Start, null, false, 2500L);
                Assert.Equal(CaptureStanding.Recorded, Boundary(control, saturated, second,
                    BoundaryPhase.EndFailed, null, true, 6000L).Standing);
                Assert.Single(saturated.Record.Stills);
                Assert.Single(saturated.Pool.Promised);
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    saturated.Terminal(TerminalOutcome.Failed), saturated.Sample(9000L), saturated.Cut(),
                    CancellationToken.None).Standing);
                CaptureClosure closure = Assert.Single(saturated.Record.Closures);
                if (requirement == EvidenceRequirement.Optional)
                {
                    GapFact gap = Assert.Single(saturated.Record.Gaps);
                    Assert.Equal(GapKind.Missing, gap.Kind);
                    Assert.Equal(EvidenceRequirement.Optional, gap.Obligation.Requirement);
                    Assert.StartsWith("capture admission:", gap.Reason);
                    Assert.Contains("owed bound is full", gap.Reason);
                    Assert.Equal(gap.Identity, Assert.Single(closure.GapIds));
                }
                else
                {
                    Assert.Empty(saturated.Record.Gaps);
                    Assert.Empty(closure.GapIds);
                }
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Admit both optional claims for the reused window identity.
        //◇   Because:    The newer claim then reaches duplicate refusal after admission. The original stays held until
        //◇               its own promise and release.
        [Fact]
        public void OptionalWindow_SuccessfulReusedIdentityClaimIsReleasedAtOnce_AndTheOriginalSettlesLast()
        {
            var reused = new CaptureLifecycleArrangement("owed-identity-reused-claims");
            reused.Run(() =>
            {
                ICaptureControl control = reused.Capture();
                WindowDecision requested = reused.Window(1000L, 5000L, false);
                reused.Rules.AnswerOnStart(reused.Protection(1000L, 100000L));
                reused.Rules.AnswerOnEnd(requested);
                reused.Pool.AnswerSelect(Borrowed(reused, 1L));
                reused.Record.ScriptWindow(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Existing);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(reused.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Optional)), reused.Cut(), reused.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = reused.Command("adm-1", 1L);
                Boundary(control, reused, command, BoundaryPhase.Start, null, false, 1500L);
                MonotonicCut originalCut = reused.Cut();
                Assert.Equal(CaptureStanding.Owed, Boundary(control, reused, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L, originalCut).Standing);
                Assert.Equal(1, reused.Journal.Count("pool.claim-optional"));
                Assert.Equal(0, reused.Journal.Count("pool.release-optional"));

                CaptureAnswer again = Boundary(control, reused, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L, reused.Cut());
                Assert.Equal(CaptureStanding.Owed, again.Standing);
                Assert.Contains("identity is already owed", again.Reason);
                Assert.Equal(2, reused.Journal.Count("pool.claim-optional"));
                Assert.Equal(1, reused.Journal.Count("pool.release-optional"));
                Assert.Empty(reused.Pool.Promised);

                Assert.Equal(SampleAdmissionStanding.Written, reused.Series.Admission.Admit(
                    reused.UnknownSample("tick-1", 6000L), reused.Cut(), CancellationToken.None).Standing);
                Assert.Single(reused.Pool.Promised);
                Assert.Equal(2, reused.Journal.Count("pool.claim-optional"));
                Assert.Equal(2, reused.Journal.Count("pool.release-optional"));
                string[] entries = reused.Journal.Entries;
                int firstPromise = Array.IndexOf(entries, "pool.promise");
                int lastRelease = Array.LastIndexOf(entries, "pool.release-optional");
                Assert.True(firstPromise >= 0 && firstPromise < lastRelease,
                    "the original's own promise must precede its own final release");
            });
        }

        //◆ BoundInference:
        //◆   From:       A scripted unknown window append or declined pool promise.
        //◆   Warrants:   Retirement leaves closure uncommitted while that member can still join the accepted set.
        //◆   LeavesOpen: A recovery job or durable Record result.
        [Fact]
        public void Retire_WaitsForAnUnsettledMembershipBeforeFreezingItsClosedMembership()
        {
            var unknown = new CaptureLifecycleArrangement("membership-unknown-append");
            unknown.Run(() =>
            {
                ICaptureControl control = unknown.Capture();
                WindowDecision requested = unknown.Window(1000L, 5000L, false);
                unknown.Rules.AnswerOnStart(unknown.Protection(1000L, 100000L));
                unknown.Rules.AnswerOnEnd(requested);
                unknown.Pool.AnswerSelect(Borrowed(unknown, 1L));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Keep the scripted append uncertain through the first retirement.
                //◇   Because:    Only the later Existing answer lets the unchanged original enter the closure.
                unknown.Record.ScriptWindow(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Uncertain, FactWriteStatus.Existing);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(unknown.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), unknown.Cut(), unknown.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = unknown.Command("adm-1", 1L);
                Boundary(control, unknown, command, BoundaryPhase.Start, null, false, 1500L);
                MonotonicCut boundaryCut = unknown.Cut();
                Assert.Equal(CaptureStanding.Owed, Boundary(control, unknown, command,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 5000L,
                    boundaryCut).Standing);

                Assert.Equal(SampleAdmissionStanding.Written, unknown.Series.Admission.Admit(
                    unknown.UnknownSample("tick-1", 6000L), unknown.Cut(), CancellationToken.None).Standing);
                Assert.Single(unknown.Record.Samples);

                //◆ BoundInference:
                //◆   From:       The first retirement response.
                //◆   Warrants:   Capture reports unsettled membership as Owed and makes no closure append.
                CaptureAnswer first = control.RetireCapture(unknown.Terminal(TerminalOutcome.Failed),
                    unknown.Sample(8000L), unknown.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, first.Standing);
                Assert.Equal(RecordFault.PrerequisiteMissing, first.Fault);
                Assert.Contains("has not settled", first.Reason);
                Assert.Null(first.Closure);
                Assert.Empty(unknown.Record.Closures);
                Assert.Empty(unknown.Pool.Promised);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved },
                    unknown.Pool.Endings.ToArray());
                Assert.Equal(3, unknown.Record.Windows.Count);

                //◆ BoundInference:
                //◆   From:       The next retirement after the scripted Existing response.
                //◆   Warrants:   Capture resubmits the same original and cut, then closes membership naming that window
                //◆               once.
                CaptureAnswer retired = control.RetireCapture(unknown.Terminal(TerminalOutcome.Failed),
                    unknown.Sample(8000L), unknown.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Equal(4, unknown.Record.Windows.Count);
                Assert.Same(unknown.Record.Windows[0], unknown.Record.Windows[3]);
                Assert.Same(requested.From, unknown.Record.Windows[3].From);
                Assert.Equal(boundaryCut.EntryTimestamp, unknown.Record.WindowCuts[3].EntryTimestamp);
                Assert.Equal(boundaryCut.Bound, unknown.Record.WindowCuts[3].Bound);
                CaptureClosure closure = Assert.Single(unknown.Record.Closures);
                Assert.Equal<string>(new string[] { "window-adm-1-BlockingFailure" }, closure.WindowIds);
                Assert.Same(closure, retired.Closure);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    unknown.Pool.Endings.ToArray());
            });

            var declined = new CaptureLifecycleArrangement("membership-declined-promise");
            declined.Run(() =>
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Keep an optional sample uncertain while the required window's pool promise is refused.
                //◇   Because:    A later successful promise must allow membership to close while the sample debt
                //◇               remains.
                ICaptureControl control = declined.Capture();
                declined.Rules.AnswerOnStart(declined.Protection(1000L, 100000L));
                declined.Rules.AnswerOnEnd(declined.Window(1000L, 5000L, false));
                declined.Pool.AnswerSelect(Borrowed(declined, 1L));
                declined.Record.ScriptSample(FactWriteStatus.Uncertain);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(declined.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), declined.Cut(), declined.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = declined.Command("adm-1", 1L);
                Boundary(control, declined, command, BoundaryPhase.Start, null, false, 1500L);
                declined.Pool.RefusePromise();
                Assert.Equal(CaptureStanding.Owed, Boundary(control, declined, command,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 5000L).Standing);
                Assert.Equal(SampleAdmissionStanding.Owed, declined.Series.Admission.Admit(
                    declined.UnknownSample("tick-1", 6000L), declined.Cut(),
                    CancellationToken.None).Standing);
                CaptureAnswer first = control.RetireCapture(declined.Terminal(TerminalOutcome.Failed),
                    declined.Sample(8000L), declined.Cut(), CancellationToken.None);
                Assert.Equal(RecordFault.PrerequisiteMissing, first.Fault);
                Assert.Empty(declined.Record.Closures);

                //◆ BoundInference:
                //◆   From:       The later accepted pool promise while the sample remains unknown.
                //◆   Warrants:   Capture records the stable window membership and still reports the separate sample
                //◆               debt as Owed.
                declined.Pool.AcceptPromise();
                CaptureAnswer closed = control.RetireCapture(declined.Terminal(TerminalOutcome.Failed),
                    declined.Sample(8000L), declined.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, closed.Standing);
                Assert.Contains("an append's outcome is still unknown", closed.Reason);
                CaptureClosure closure = Assert.Single(declined.Record.Closures);
                Assert.Same(closure, closed.Closure);
                Assert.Equal<string>(new string[] { "window-adm-1-BlockingFailure" }, closure.WindowIds);
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Script every sample append Uncertain and move the clock past the sample's own one-second cut.
        //◇   Because:    The release must follow the lapse of that original cut, not a later definite answer, and the
        //◇               live-cut pass in the same case is the control for today's Owed answer.
        [Fact]
        public void Retire_ReleasesTheHeldSampleWhenItsOriginalCutLapsedBeforeTheAcceptedClosure()
        {
            var clock = new UndeliveredTimerClock();
            var lapsing = new CaptureLifecycleArrangement("sample-lapse-release", clock);
            lapsing.Run(() =>
            {
                ICaptureControl control = lapsing.Capture();
                GapFact gap = lapsing.Gap("resource-gap-" + lapsing.ExecutionId, GapKind.Unknown);
                lapsing.Series.AnswerRetireGap(gap);
                lapsing.Record.ScriptSample(FactWriteStatus.Uncertain);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(lapsing.Activation(2,
                    CaptureLifecycleArrangement.Series_(EvidenceRequirement.Required)), lapsing.Cut(),
                    lapsing.Cut(), CancellationToken.None).Standing);
                ResourceSample held = lapsing.UnknownSample("tick-1", 1000L);
                var sampleCut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                SampleAdmissionAnswer owed = lapsing.Series.Admission.Admit(held, sampleCut,
                    CancellationToken.None);
                Assert.Equal(SampleAdmissionStanding.Owed, owed.Standing);
                Assert.Equal(FactWriteStatus.Uncertain, owed.Write.Status);
                Assert.Same(held, Assert.Single(lapsing.Record.Samples));

                //◆ BoundInference:
                //◆   From:       The retirement taken while that sample's own cut is still live.
                //◆   Warrants:   Capture resubmits the exact original value, freezes and closes its membership, and
                //◆               reports the still retryable sample debt as Owed.
                TerminalSnapshot terminal = lapsing.Terminal(TerminalOutcome.Failed);
                CaptureAnswer live = control.RetireCapture(terminal, lapsing.Sample(8000L), lapsing.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, live.Standing);
                Assert.Equal(RecordFault.Unestablished, live.Fault);
                Assert.Contains("an append's outcome is still unknown", live.Reason);
                Assert.Equal(2, lapsing.Record.Samples.Count);
                Assert.Same(held, lapsing.Record.Samples[1]);
                Assert.Equal(sampleCut.EntryTimestamp, lapsing.Record.SampleCuts[1].EntryTimestamp);
                Assert.Equal(sampleCut.Bound, lapsing.Record.SampleCuts[1].Bound);
                Assert.Same(gap, Assert.Single(lapsing.Record.Gaps));
                CaptureClosure closure = Assert.Single(lapsing.Record.Closures);
                Assert.Same(closure, live.Closure);
                Assert.True(lapsing.Journal.Before("record.gap", "record.close"));

                //◆ BoundInference:
                //◆   From:       The next retirement after that original cut elapsed.
                //◆   Warrants:   Capture submits the sample no further, releases its uncertain custody under the
                //◆               series' recorded gap and the accepted closure, and retires with that same closure.
                clock.Advance(TimeSpan.FromSeconds(1));
                CaptureAnswer retired = control.RetireCapture(terminal, lapsing.Sample(8000L), lapsing.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Equal(RecordFault.None, retired.Fault);
                Assert.Null(retired.Reason);
                Assert.Same(closure, retired.Closure);
                Assert.Equal(2, lapsing.Record.Samples.Count);
                Assert.Same(gap, Assert.Single(lapsing.Record.Gaps));
                Assert.Equal(2, lapsing.Record.Closures.Count);
                Assert.Same(closure, lapsing.Record.Closures[1]);

                //◆ BoundInference:
                //◆   From:       A further retirement call after the release.
                //◆   Warrants:   The completed retirement answers from its frozen closure and submits nothing more.
                CaptureAnswer again = control.RetireCapture(terminal, lapsing.Sample(9000L), lapsing.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, again.Standing);
                Assert.Same(closure, again.Closure);
                Assert.Equal(2, lapsing.Record.Closures.Count);
                Assert.Equal(2, lapsing.Record.Samples.Count);
                Assert.Equal(2, lapsing.Series.RetireCalls);
            });

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Refuse the series gap permanently and let only its disclosure land.
            //◇   Because:    The durable disclosure of that tick, not the gap row itself, is what the release relies
            //◇               on, and this is the one accepted route where the gap identity never reaches the Record.
            var disclosedClock = new UndeliveredTimerClock();
            var disclosed = new CaptureLifecycleArrangement("sample-lapse-disclosed-gap", disclosedClock);
            disclosed.Run(() =>
            {
                ICaptureControl control = disclosed.Capture();
                GapFact gap = disclosed.Gap("resource-gap-" + disclosed.ExecutionId, GapKind.Unknown);
                disclosed.Series.AnswerRetireGap(gap);
                disclosed.Record.ConflictingGapId = gap.Identity;
                disclosed.Record.ScriptSample(FactWriteStatus.Uncertain);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(disclosed.Activation(2,
                    CaptureLifecycleArrangement.Series_(EvidenceRequirement.Required)), disclosed.Cut(),
                    disclosed.Cut(), CancellationToken.None).Standing);
                Assert.Equal(SampleAdmissionStanding.Owed, disclosed.Series.Admission.Admit(
                    disclosed.UnknownSample("tick-1", 1000L),
                    new MonotonicCut(disclosedClock.GetTimestamp(), TimeSpan.FromSeconds(1)),
                    CancellationToken.None).Standing);
                disclosedClock.Advance(TimeSpan.FromSeconds(1));

                CaptureAnswer retired = control.RetireCapture(disclosed.Terminal(TerminalOutcome.Failed),
                    disclosed.Sample(8000L), disclosed.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Single(disclosed.Record.Samples);
                Assert.Equal(2, disclosed.Record.GapAttempts.Count);
                GapFact disclosure = Assert.Single(disclosed.Record.Gaps);
                Assert.NotEqual(gap.Identity, disclosure.Identity);
                Assert.Equal(disclosure.Identity, Assert.Single(retired.Closure.GapIds));
            });
        }

        //◆ BoundInference:
        //◆   From:       An elapsed original sample cut with the final gap or the closure unestablished.
        //◆   Warrants:   Capture keeps that uncertain custody and its occupied slot, and no later pass may claim the
        //◆               release before both land.
        [Fact]
        public void Retire_KeepsTheLapsedHeldSampleUntilItsGapAndClosureAreEstablished()
        {
            var gapClock = new UndeliveredTimerClock();
            var gapOwed = new CaptureLifecycleArrangement("sample-lapse-gap-owed", gapClock);
            RunLapsedHeldSample(gapOwed, gapClock, 2, (control, terminal) =>
            {
                gapOwed.Series.AnswerRetireGap(gapOwed.Gap("resource-gap-" + gapOwed.ExecutionId, GapKind.Unknown));
                gapOwed.Record.LeaveNextGapUncertain = true;
                CaptureAnswer first = control.RetireCapture(terminal, gapOwed.Sample(8000L), gapOwed.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, first.Standing);
                Assert.Equal(RecordFault.IoFailure, first.Fault);
                Assert.Contains("a final capture gap is not established", first.Reason);
                Assert.Empty(gapOwed.Record.Gaps);
                Assert.Empty(gapOwed.Record.Closures);
                Assert.Single(gapOwed.Record.Samples);

                CaptureAnswer retired = control.RetireCapture(terminal, gapOwed.Sample(8000L), gapOwed.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Single(gapOwed.Record.Gaps);
                Assert.Single(gapOwed.Record.Samples);
            });

            var closeClock = new UndeliveredTimerClock();
            var closeOwed = new CaptureLifecycleArrangement("sample-lapse-close-owed", closeClock);
            RunLapsedHeldSample(closeOwed, closeClock, 2, (control, terminal) =>
            {
                closeOwed.Series.AnswerRetireGap(closeOwed.Gap("resource-gap-" + closeOwed.ExecutionId,
                    GapKind.Unknown));
                closeOwed.Record.ScriptClose(FactWriteStatus.Uncertain, FactWriteStatus.Committed);
                CaptureAnswer first = control.RetireCapture(terminal, closeOwed.Sample(8000L), closeOwed.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, first.Standing);
                Assert.Equal(RecordFault.Unestablished, first.Fault);
                Assert.Contains("this capture's closure is not established", first.Reason);
                CaptureClosure closure = Assert.Single(closeOwed.Record.Closures);
                Assert.Single(closeOwed.Record.Gaps);

                CaptureAnswer retired = control.RetireCapture(terminal, closeOwed.Sample(8000L), closeOwed.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Same(closure, retired.Closure);
                Assert.Equal(2, closeOwed.Record.Closures.Count);
                Assert.Single(closeOwed.Record.Samples);
            });

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Fill a one-record owed bound and offer a second admissible sample after the lapse.
            //◇   Because:    Only an admission attempt distinguishes releasing the slot at the retirement tail from
            //◇               releasing it on elapsed time alone at the next flush.
            var heldClock = new UndeliveredTimerClock();
            var held = new CaptureLifecycleArrangement("sample-lapse-keeps-slot", heldClock);
            RunLapsedHeldSample(held, heldClock, 1, (control, terminal) =>
            {
                held.Series.AnswerRetireGap(held.Gap("resource-gap-" + held.ExecutionId, GapKind.Unknown));
                SampleAdmissionAnswer deferred = held.Series.Admission.Admit(held.UnknownSample("tick-2", 2000L),
                    held.Cut(), CancellationToken.None);
                Assert.Equal(SampleAdmissionStanding.Deferred, deferred.Standing);
                Assert.Null(deferred.Write);
                Assert.Single(held.Record.Samples);

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(terminal, held.Sample(8000L),
                    held.Cut(), CancellationToken.None).Standing);
                Assert.Single(held.Record.Samples);
            });

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Let the joined series report no final gap at all.
            //◇   Because:    Nothing else establishes that the release needs that series' own recorded disclosure of
            //◇               the tick rather than the mere arrival of the closure after the lapse.
            var undisclosedClock = new UndeliveredTimerClock();
            var undisclosed = new CaptureLifecycleArrangement("sample-lapse-no-series-gap", undisclosedClock);
            RunLapsedHeldSample(undisclosed, undisclosedClock, 2, (control, terminal) =>
            {
                CaptureAnswer answer = control.RetireCapture(terminal, undisclosed.Sample(8000L),
                    undisclosed.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, answer.Standing);
                Assert.Contains("an append's outcome is still unknown", answer.Reason);
                Assert.Empty(undisclosed.Record.Gaps);
                Assert.Empty(Assert.Single(undisclosed.Record.Closures).GapIds);
                Assert.Single(undisclosed.Record.Samples);
            });
        }

        //◆ Scope:        Starts a series-only capture, holds one uncertain sample and elapses that sample's own cut
        //◆               before handing the case its retirement stimulus. The case states the series' own final gap.
        private static void RunLapsedHeldSample(CaptureLifecycleArrangement arrangement, UndeliveredTimerClock clock,
            int owedBound, Action<ICaptureControl, TerminalSnapshot> body)
        {
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Record.ScriptSample(FactWriteStatus.Uncertain);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(owedBound,
                    CaptureLifecycleArrangement.Series_(EvidenceRequirement.Required)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(SampleAdmissionStanding.Owed, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 1000L),
                    new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1)),
                    CancellationToken.None).Standing);
                clock.Advance(TimeSpan.FromSeconds(1));
                body(control, arrangement.Terminal(TerminalOutcome.Failed));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Mark one course and never unmark it, and keep the unmarked control on its own course.
        //◇   Because:    A real course's Evidence-end mark stands while that course is open, and after it closes the
        //◇               course accepts no write, so one arrangement cannot truthfully witness both outcomes.
        [Fact]
        public void RetireCapture_ReportsUnestablishedEvidenceAndWritesNothingFurther_WhenTheCourseCannotEndAnAppend()
        {
            var owed = new CaptureLifecycleArrangement("evidence-end-owed-window");
            owed.Run(() =>
            {
                ICaptureControl control = owed.Capture();
                owed.Rules.AnswerOnStart(owed.Protection(1000L, 100000L));
                owed.Rules.AnswerOnEnd(owed.Window(1000L, 5000L, false));
                owed.Pool.AnswerSelect(Borrowed(owed, 1L));
                owed.Record.ScriptWindow(FactWriteStatus.Uncertain);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(owed.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), owed.Cut(), owed.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = owed.Command("adm-1", 1L);
                Boundary(control, owed, command, BoundaryPhase.Start, null, false, 1500L);
                Assert.Equal(CaptureStanding.Owed, Boundary(control, owed, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L).Standing);
                WindowFact original = Assert.Single(owed.Record.Windows);
                TerminalSnapshot terminal = owed.Terminal(TerminalOutcome.Failed);

                //◆ BoundInference:
                //◆   From:       The exact witness of a course whose Evidence append end is already unestablished.
                //◆   Warrants:   Capture joined its sources, reported the agreed exceptional answer, and submitted,
                //◆               released and reclaimed nothing. The uncertain window stays owed and protected.
                owed.Record.MarkEvidenceEndUnestablished();
                CaptureAnswer blocked = control.RetireCapture(terminal, owed.Sample(8000L), owed.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Degraded, blocked.Standing);
                Assert.Equal(RecordFault.Unestablished, blocked.Fault);
                Assert.Null(blocked.Closure);
                Assert.Contains("can no longer establish the end of an Evidence append", blocked.Reason);
                Assert.Same(original, Assert.Single(owed.Record.Windows));
                Assert.Empty(owed.Record.Gaps);
                Assert.Empty(owed.Record.Closures);
                Assert.Empty(owed.Record.Samples);
                Assert.Empty(owed.Pool.Promised);
                Assert.Equal(0, owed.Journal.Count("pool.release-optional"));
                Assert.Equal(0, owed.Journal.Count("pool.losses"));
                Assert.False(owed.Pool.ReadLossesTooEarly);
                Assert.Equal(new[] { ProtectionStanding.Unresolved }, owed.Pool.Endings.ToArray());
                Assert.Equal(2, owed.Journal.Count("record.evidenceEnd"));
                Assert.Equal(1, owed.Pool.FinishCalls);
                Assert.Equal(1, owed.Series.RetireCalls);
                Assert.Equal(2, owed.Stream.Cutoffs.Count);

                //◆ BoundInference:
                //◆   From:       A fresh sample and a fresh command boundary after that answer.
                //◆   Warrants:   Fresh admission is closed, so Capture refuses each one before any Record submission.
                Assert.Equal(SampleAdmissionStanding.Refused, owed.Series.Admission.Admit(
                    owed.UnknownSample("tick-1", 8500L), owed.Cut(), CancellationToken.None).Standing);
                Assert.Empty(owed.Record.Samples);
                CaptureAnswer refused = Boundary(control, owed, owed.Command("adm-2", 2L),
                    BoundaryPhase.Start, null, false, 8600L);
                Assert.Equal(CaptureStanding.Refused, refused.Standing);
                Assert.Contains("not running", refused.Reason);

                //◆ BoundInference:
                //◆   From:       A repeat of that retirement on the same marked course.
                //◆   Warrants:   The answer repeats with no closure and no further submission of any kind.
                CaptureAnswer again = control.RetireCapture(terminal, owed.Sample(8700L), owed.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Degraded, again.Standing);
                Assert.Equal(RecordFault.Unestablished, again.Fault);
                Assert.Null(again.Closure);
                Assert.Same(original, Assert.Single(owed.Record.Windows));
                Assert.Empty(owed.Record.Closures);
            });

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Let the owed window's own retry inside this retirement carry the mark.
            //◇   Because:    Only a withheld first observation with a marked second one shows which read the answer
            //◇               rests on, and an uncertain Evidence append is what leaves that append end unestablished.
            var marking = new CaptureLifecycleArrangement("evidence-end-marked-at-retry");
            marking.Run(() =>
            {
                ICaptureControl control = marking.Capture();
                marking.Rules.AnswerOnStart(marking.Protection(1000L, 100000L));
                marking.Rules.AnswerOnEnd(marking.Window(1000L, 5000L, false));
                marking.Pool.AnswerSelect(Borrowed(marking, 1L));
                marking.Record.ScriptWindow(FactWriteStatus.Uncertain);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(marking.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), marking.Cut(), marking.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = marking.Command("adm-1", 1L);
                Boundary(control, marking, command, BoundaryPhase.Start, null, false, 1500L);
                Assert.Equal(CaptureStanding.Owed, Boundary(control, marking, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L).Standing);
                WindowFact original = Assert.Single(marking.Record.Windows);

                marking.Record.MarkEvidenceEndOnNextWindowAnswer();
                CaptureAnswer blocked = control.RetireCapture(marking.Terminal(TerminalOutcome.Failed),
                    marking.Sample(8000L), marking.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Degraded, blocked.Standing);
                Assert.Equal(RecordFault.Unestablished, blocked.Fault);
                Assert.Null(blocked.Closure);

                //◆ BoundInference:
                //◆   From:       Exactly one further append of the same original window in this retirement.
                //◆   Warrants:   The withheld first observation let the owed retry run, and the observation after the
                //◆               joins is the one this answer rests on. Nothing after it was submitted.
                Assert.Equal(2, marking.Record.Windows.Count);
                Assert.Same(original, marking.Record.Windows[1]);
                Assert.Empty(marking.Record.Gaps);
                Assert.Empty(marking.Record.Closures);
                Assert.Empty(marking.Pool.Promised);
                Assert.Equal(2, marking.Journal.Count("record.evidenceEnd"));
            });

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Leave one protected failure tail held and pass no frame decision.
            //◇   Because:    The early active-tail rule needs a future tail observation, so a null one reaches the
            //◇               branch with a tail that no owner is acting on.
            var tail = new CaptureLifecycleArrangement("evidence-end-inert-tail");
            tail.Run(() =>
            {
                ICaptureControl control = tail.Capture();
                CommandReference command = tail.Command("adm-1", 1L);
                HoldOneFailureTail(control, tail, command);
                TerminalSnapshot terminal = tail.Terminal(TerminalOutcome.Failed);

                //◆ BoundInference:
                //◆   From:       The exact witness with one inert held tail.
                //◆   Warrants:   The tail is neither materialized nor ended, and Capture reports the exceptional
                //◆               answer instead of staying owed for the rest of this process.
                tail.Record.MarkEvidenceEndUnestablished();
                CaptureAnswer blocked = control.RetireCapture(terminal, tail.Sample(8000L), tail.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Degraded, blocked.Standing);
                Assert.Equal(RecordFault.Unestablished, blocked.Fault);
                Assert.Null(blocked.Closure);
                Assert.Empty(tail.Record.Windows);
                Assert.Empty(tail.Record.Gaps);
                Assert.Empty(tail.Record.Closures);
                Assert.Empty(tail.Pool.Promised);
                Assert.Empty(tail.Pool.Endings);
                Assert.Equal(0, tail.Journal.Count("pool.select"));
                Assert.Equal(0, tail.Journal.Count("pool.release-optional"));
                Assert.Equal(0, tail.Journal.Count("pool.losses"));
                Assert.Equal(2, tail.Journal.Count("record.evidenceEnd"));
            });

            //◆ BoundInference:
            //◆   From:       The same held-tail shape on a course that withholds the witness.
            //◆   Warrants:   Both observations answer withheld, so this retirement materializes that tail and reaches
            //◆               its own established closure. This unmarked course is the control for the branch above.
            var healthy = new CaptureLifecycleArrangement("evidence-end-healthy-tail");
            healthy.Run(() =>
            {
                ICaptureControl control = healthy.Capture();
                CommandReference command = healthy.Command("adm-1", 1L);
                HoldOneFailureTail(control, healthy, command);

                CaptureAnswer retired = control.RetireCapture(healthy.Terminal(TerminalOutcome.Failed),
                    healthy.Sample(8000L), healthy.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Equal(RecordFault.None, retired.Fault);
                WindowFact materialized = Assert.Single(healthy.Record.Windows);
                Assert.Same(command, materialized.Command);
                Assert.Equal(materialized.WindowId, Assert.Single(retired.Closure.WindowIds));
                Assert.Same(retired.Closure, Assert.Single(healthy.Record.Closures));
                Assert.Equal(2, healthy.Journal.Count("record.evidenceEnd"));
            });
        }

        //◆ Scope:        Starts a frame-covered capture and leaves exactly one protected failure tail held, with no
        //◆               window appended yet.
        private static void HoldOneFailureTail(ICaptureControl control, CaptureLifecycleArrangement arrangement,
            CommandReference command)
        {
            arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 90000000L));
            arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false),
                arrangement.Window(1000L, 15005000L, false));
            arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
            Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(8,
                TimeSpan.FromMilliseconds(1500), CaptureLifecycleArrangement.Video(
                    TriggerClass.BlockingFailure, EvidenceRequirement.Required)), arrangement.Cut(),
                arrangement.Cut(), CancellationToken.None).Standing);
            Assert.Equal(CaptureStanding.Protected, Boundary(control, arrangement, command, BoundaryPhase.Start,
                null, false, 1500L).Standing);
            CaptureAnswer ending = Boundary(control, arrangement, command, BoundaryPhase.EndFailed,
                TriggerClass.BlockingFailure, false, 5000L);
            Assert.Equal(CaptureStanding.Owed, ending.Standing);
            Assert.Contains("failure tail is still open", ending.Reason);
            Assert.Equal(1, arrangement.Journal.Count("pool.hold-tail"));
            Assert.Empty(arrangement.Record.Windows);
        }

        //◆ BoundInference:
        //◆   From:       An acting boundary submission or an ended retirement cut on a marked course.
        //◆   Warrants:   Capture closes no admission and reports no exceptional release at that call.
        [Fact]
        public void RetireCapture_ClosesNoAdmission_WhenABoundaryClaimActsOrItsOwnCutEndedUnderTheWitness()
        {
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Hold delivery of an uncertain execution-boundary answer and mark the course while that
            //◇               caller waits.
            //◇   Because:    An original runner loss reaches this caller on its own route, so no resource-series
            //◇               callback is held and a joined series stays truthful. The held answer was decided before
            //◇               the mark, so the marked course accepts no write.
            var acting = new CaptureLifecycleArrangement("evidence-end-acting-claim");
            acting.Run(() =>
            {
                ICaptureControl control = acting.Capture();
                acting.Stream.AnswerAdmitted(42L);
                acting.Rules.AnswerOnExecutionBoundary(acting.Window(1000L, 9000L, false));
                acting.Pool.AnswerSelect(Borrowed(acting, 1L));
                acting.Record.ScriptWindow(FactWriteStatus.Uncertain);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(acting.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.InterruptionOrBoundaryLoss,
                        EvidenceRequirement.Required)), acting.Cut(), acting.Cut(),
                    CancellationToken.None).Standing);

                var entered = acting.Gate();
                var release = acting.Gate();
                acting.Record.HoldNextWindow(entered, release);
                CaptureAnswer loss = null;
                Thread claim = acting.Start(() => loss = control.RecordExecutionBoundary(
                    Cause(acting, "life-loss-1", LifecycleFactKind.BoundaryObservation, BoundaryKind.Runner,
                        BoundaryObservationKind.Disconnected, OwnClosureScope.None, 9000L), acting.Cut(),
                    CancellationToken.None));
                Assert.True(entered.Wait(GateBound));
                WindowFact boundary = Assert.Single(acting.Record.Windows);
                Assert.Null(boundary.Command);
                acting.Record.MarkEvidenceEndUnestablished();
                TerminalSnapshot terminal = acting.Terminal(TerminalOutcome.Failed);

                CaptureAnswer held = control.RetireCapture(terminal, acting.Sample(9500L), acting.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, held.Standing);
                Assert.Equal(RecordFault.Busy, held.Fault);
                Assert.Contains("boundary submission or command ending claim", held.Reason);
                Assert.Null(held.Closure);
                Assert.Empty(acting.Record.Closures);
                Assert.Same(boundary, Assert.Single(acting.Record.Windows));

                release.Set();
                Assert.True(acting.Joined(claim));
                Assert.Equal(CaptureStanding.Owed, loss.Standing);
                Assert.Same(boundary, Assert.Single(acting.Record.Windows));

                //◆ BoundInference:
                //◆   From:       A command start reaches the joined pool's own refusal.
                //◆   Warrants:   Capture still admits the call. The retired pool creates no new protection.
                acting.Rules.AnswerOnStart(acting.Protection(1000L, 100000L));
                acting.Pool.RefuseProtect();
                CaptureAnswer afterOwed = Boundary(control, acting, acting.Command("adm-1", 1L),
                    BoundaryPhase.Start, null, false, 9600L);
                Assert.Equal(CaptureStanding.Degraded, afterOwed.Standing);
                Assert.Equal("the frame pool refused this command's protected extent", afterOwed.Reason);
                Assert.Equal(1, acting.Journal.Count("pool.protect"));
                Assert.Same(boundary, Assert.Single(acting.Record.Windows));

                //◆ BoundInference:
                //◆   From:       The next retirement once no claim acts.
                //◆   Warrants:   The same marked course then yields the exceptional answer, so that acting claim
                //◆               alone held the refusal.
                CaptureAnswer blocked = control.RetireCapture(terminal, acting.Sample(9700L), acting.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Degraded, blocked.Standing);
                Assert.Equal(RecordFault.Unestablished, blocked.Fault);
                Assert.Null(blocked.Closure);
                Assert.Empty(acting.Record.Closures);
                Assert.Same(boundary, Assert.Single(acting.Record.Windows));
            });

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Lapse the shared clock at the counted reading after the retirement call's own entry.
            //◇   Because:    The recheck after the joins is the only remaining cut reading, so this places the lapse
            //◇               there without a sleep or a second clock.
            var expiring = new CaptureLifecycleArrangement("evidence-end-expired-cut", new CountingClock(6));
            expiring.Run(() =>
            {
                ICaptureControl control = expiring.Capture();
                expiring.Rules.AnswerOnStart(expiring.Protection(1000L, 100000L));
                expiring.Record.MarkEvidenceEndUnestablished();
                Assert.Equal(CaptureStanding.Started, control.StartCapture(expiring.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), expiring.Cut(), expiring.Cut(),
                    CancellationToken.None).Standing);

                CaptureAnswer expired = control.RetireCapture(expiring.Terminal(TerminalOutcome.Failed),
                    expiring.Sample(8000L), expiring.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Expired, expired.Standing);
                Assert.Null(expired.Closure);
                Assert.Single(expiring.Series.StopCutoffs);
                Assert.Equal(1, expiring.Series.RetireCalls);
                Assert.Equal(2, expiring.Journal.Count("record.evidenceEnd"));
                Assert.Empty(expiring.Record.Closures);
                Assert.Empty(expiring.Record.Windows);

                //◆ BoundInference:
                //◆   From:       A command start reaches the joined pool's own refusal after the expired answer.
                //◆   Warrants:   Capture still admits the call. The retired pool creates no new protection.
                expiring.Pool.RefuseProtect();
                CaptureAnswer afterExpiry = Boundary(control, expiring, expiring.Command("adm-1", 1L),
                    BoundaryPhase.Start, null, false, 8100L);
                Assert.Equal(CaptureStanding.Degraded, afterExpiry.Standing);
                Assert.Equal("the frame pool refused this command's protected extent", afterExpiry.Reason);
                Assert.Equal(1, expiring.Journal.Count("pool.protect"));
                Assert.Empty(expiring.Record.Windows);
            });
        }

        //◆ BoundInference:
        //◆   From:       A known fault from the first controlled stop request.
        //◆   Warrants:   Capture still asks the other started source to stop with the same cutoff. It neither joins
        //◆               the sources nor appends a gap or closure at that step.
        [Fact]
        public void StopCaptureSources_AsksEverySourceEvenAfterAFirstKnownFailure()
        {
            var arrangement = new CaptureLifecycleArrangement("stop-both-sources");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                ObservationTime cutoff = arrangement.Sample(8000L);
                arrangement.Stream.ThrowOnceOnRetire();
                CaptureAnswer stopped = control.StopCaptureSources(cutoff);
                Assert.Same(cutoff, Assert.Single(arrangement.Stream.Cutoffs));
                Assert.Same(cutoff, Assert.Single(arrangement.Series.StopCutoffs));
                Assert.Equal(CaptureStanding.Degraded, stopped.Standing);
                Assert.Equal(RecordFault.IoFailure, stopped.Fault);
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Equal(0, arrangement.Pool.FinishCalls);
                Assert.Equal(0, arrangement.Series.RetireCalls);
                Assert.Equal(CaptureStanding.StopRequested,
                    control.StopCaptureSources(arrangement.Sample(9999L)).Standing);
                Assert.Equal(2, arrangement.Stream.Cutoffs.Count);
                Assert.Same(cutoff, arrangement.Stream.Cutoffs[1]);
                Assert.Equal(2, arrangement.Series.StopCutoffs.Count);
                Assert.Same(cutoff, arrangement.Series.StopCutoffs[1]);
            });
        }

        //◆ BoundInference:
        //◆   From:       A scripted declined pool promise after a window append.
        //◆   Warrants:   The exact original and extent stay owed until a healthy retry admits one window to membership.
        //◆   LeavesOpen: A real pool loss or proof that the refusal occurs through the normal protected selection path.
        [Fact]
        public void WindowPromise_StaysOwedAndProtectedWhenThePoolDeclinesThePromise()
        {
            var arrangement = new CaptureLifecycleArrangement("declined-promise");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                arrangement.Record.ScriptWindow(FactWriteStatus.Committed, FactWriteStatus.Existing);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);
                arrangement.Pool.RefusePromise();
                CaptureAnswer declined = Boundary(control, arrangement, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L);
                Assert.Equal(CaptureStanding.Owed, declined.Standing);
                Assert.Contains("declined this window's promise", declined.Reason);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved },
                    arrangement.Pool.Endings.ToArray());
                arrangement.Pool.AcceptPromise();
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 6000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Same(arrangement.Record.Windows[0], arrangement.Record.Windows[1]);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
                //◆ BoundInference:
                //◆   From:       Retirement after the pool accepts the original promise.
                //◆   Warrants:   One closure names the accepted window identity exactly once.
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal<string>(new string[] { "window-adm-1-BlockingFailure" },
                    Assert.Single(arrangement.Record.Closures).WindowIds);
            });
        }

        //◆ BoundInference:
        //◆   From:       A scripted Busy window refusal followed by acceptance while its original cut runs.
        //◆   Warrants:   Capture retains the original and protection, then retries and promises it once.
        //◆   LeavesOpen: Observed contention on a real Evidence slot.
        [Fact]
        public void WindowPromise_StaysOwedAndProtectedWhenTheRecordAnswersBusy()
        {
            var arrangement = new CaptureLifecycleArrangement("busy-window");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);
                arrangement.Record.BusyOnceOnWindow();
                CaptureAnswer busy = Boundary(control, arrangement, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L);
                Assert.Equal(CaptureStanding.Owed, busy.Standing);
                Assert.DoesNotContain("not appended", busy.Reason ?? string.Empty);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved },
                    arrangement.Pool.Endings.ToArray());
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 6000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Same(arrangement.Record.Windows[0], arrangement.Record.Windows[1]);
                Assert.Single(arrangement.Pool.Promised);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-2", 7000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal<string>(new string[] { "window-adm-1-BlockingFailure" },
                    Assert.Single(arrangement.Record.Closures).WindowIds);
            });
        }

        //◆ BoundInference:
        //◆   From:       A scripted Busy refusal and later elapsed original cut.
        //◆   Warrants:   The known non-write settles without resubmission, and retirement records its loss once.
        [Fact]
        public void WindowPromise_SettlesAsNotAppendedWhenItsCutElapsesAfterABusyAnswer()
        {
            CheckWindowLapseAfterBusy(EvidenceRequirement.Required);
        }

        [Fact]
        public void OptionalFailureWindow_ReleasesItsExactGroupAfterAnEstablishedUnwrittenLapse()
        {
            CheckWindowLapseAfterBusy(EvidenceRequirement.Optional);
        }

        private static void CheckWindowLapseAfterBusy(EvidenceRequirement requirement)
        {
            bool optional = requirement == EvidenceRequirement.Optional;
            var clock = new UndeliveredTimerClock();
            var arrangement = new CaptureLifecycleArrangement("busy-elapsed", clock);
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        requirement)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);
                arrangement.Record.BusyOnceOnWindow();
                var cut = new MonotonicCut(arrangement.Clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                Assert.Equal(CaptureStanding.Owed, Boundary(control, arrangement, command,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 5000L, cut).Standing);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Withdraw a flush while the original cut is live.
                //◇   Because:    Cancellation alone must neither resubmit nor settle the known non-write.
                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    Assert.Equal(SampleAdmissionStanding.Refused, arrangement.Series.Admission.Admit(
                        arrangement.UnknownSample("tick-1", 5500L), arrangement.Cut(), withdrawn.Token).Standing);
                }
                WindowFact original = Assert.Single(arrangement.Record.Windows);
                Assert.Equal(optional ? 1 : 0, arrangement.Journal.Count("pool.claim-optional"));
                Assert.Equal(0, arrangement.Journal.Count("pool.release-optional"));
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved },
                    arrangement.Pool.Endings.ToArray());
                clock.Advance(TimeSpan.FromSeconds(1));
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-2", 7000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(optional ? 1 : 0, arrangement.Journal.Count("pool.release-optional"));
                if (optional) Assert.Equal(original.Frames, arrangement.Pool.LastOptionalRelease);
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Released },
                    arrangement.Pool.Endings.ToArray());
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Empty(closure.WindowIds);
                GapFact gap = Assert.Single(arrangement.Record.Gaps);
                Assert.Equal("gap-window-adm-1-BlockingFailure", gap.Identity);
                Assert.Same(command, gap.Command);
                AssertWindowLoss(gap, Assert.Single(arrangement.Record.Windows),
                    "the original cut elapsed and every submission was established unwritten");
                Assert.Equal<string>(new string[] { gap.Identity }, closure.GapIds);
            });
        }

        //◆ BoundInference:
        //◆   From:       A scripted Uncertain reply after Busy.
        //◆   Warrants:   A later unknown submission prevents elapsed-cut settlement and keeps the original extent owed.
        [Fact]
        public void WindowPromise_StaysOwedPastItsCutWhenARetryAfterBusyAnswersUncertain()
        {
            var clock = new UndeliveredTimerClock();
            var arrangement = new CaptureLifecycleArrangement("busy-uncertain", clock);
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);
                arrangement.Record.BusyOnceOnWindow();
                arrangement.Record.ScriptWindow(FactWriteStatus.Uncertain);
                var cut = new MonotonicCut(arrangement.Clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                Assert.Equal(CaptureStanding.Owed, Boundary(control, arrangement, command,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 5000L, cut).Standing);
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 6000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                clock.Advance(TimeSpan.FromSeconds(1));
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-2", 7000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved },
                    arrangement.Pool.Endings.ToArray());
                Assert.Equal(CaptureStanding.Owed, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Equal(2, arrangement.Record.Windows.Count);
            });
        }

        //◆ BoundInference:
        //◆   From:       A live retry positively refused before writing, after Busy.
        //◆   Warrants:   Both submissions are known non-writes. Once the original cut lapses, retirement can settle and
        //◆               report the loss.
        [Fact]
        public void WindowPromise_SettlesAsNotAppendedWhenARetryAfterBusyIsRefusedBeforeWriting()
        {
            var clock = new UndeliveredTimerClock();
            var arrangement = new CaptureLifecycleArrangement("busy-expired", clock);
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);
                arrangement.Record.BusyOnceOnWindow();
                arrangement.Record.ScriptWindow(FactWriteStatus.Expired);
                var cut = new MonotonicCut(arrangement.Clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                Assert.Equal(CaptureStanding.Owed, Boundary(control, arrangement, command,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 5000L, cut).Standing);
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 6000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                clock.Advance(TimeSpan.FromSeconds(1));
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-2", 7000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Released },
                    arrangement.Pool.Endings.ToArray());
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Empty(Assert.Single(arrangement.Record.Closures).WindowIds);
                AssertWindowLoss(Assert.Single(arrangement.Record.Gaps), arrangement.Record.Windows[0],
                    "the original cut elapsed and every submission was established unwritten");
                Assert.Equal(2, arrangement.Record.Windows.Count);
            });
        }

        //◆ BoundInference:
        //◆   From:       Established negative first replies for a command window, still and global window.
        //◆   Warrants:   Each attempted member settles without joining closure and retains one loss gap.
        [Fact]
        public void RecordCommandBoundary_RecordsALossGapForEachFirstAppendTheRecordRefuses()
        {
            var arrangement = new CaptureLifecycleArrangement("refused-first");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure, EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Required)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);
                arrangement.Record.ScriptWindow(FactWriteStatus.Refused);
                arrangement.Record.ScriptStill(FactWriteStatus.Refused);
                Assert.Equal(CaptureStanding.Degraded, Boundary(control, arrangement, command,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, true, 5000L).Standing);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Released },
                    arrangement.Pool.Endings.ToArray());
                Assert.Equal(CaptureStanding.Degraded, control.RecordExecutionBoundary(
                    Deadline(arrangement, "life-deadline-1", 9000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(10000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Empty(closure.WindowIds);
                Assert.Empty(closure.StillIds);
                Assert.Equal(3, arrangement.Record.Gaps.Count);
                AssertWindowLoss(arrangement.Record.Gaps[0], arrangement.Record.Windows[0], "Refused/IoFailure");
                AssertStillLoss(arrangement.Record.Gaps[1], Assert.Single(arrangement.Record.Stills),
                    "Refused/IoFailure");
                AssertWindowLoss(arrangement.Record.Gaps[2], arrangement.Record.Windows[1], "Refused/IoFailure");
                Assert.Null(arrangement.Record.Gaps[2].Command);
                Assert.Equal<string>(new string[] { arrangement.Record.Gaps[0].Identity,
                    arrangement.Record.Gaps[1].Identity, arrangement.Record.Gaps[2].Identity }, closure.GapIds);
            });
        }

        //◆ BoundInference:
        //◆   From:       A withdrawn first submission of a command window, a verification still and an
        //◆               execution-boundary window, each followed by a retirement under a fresh token.
        //◆   Warrants:   Withdrawal of one ask establishes that nothing was appended, not that the member's own
        //◆               original cut ended, so the exact frozen payload and cut stay owed and the later retry
        //◆               commits them. No loss gap and no released extent follows the withdrawal.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Retire with CancellationToken.None after the withdrawn ask.
        //◇   Because:    Retirement's flush is the real second holder of the original, and its own fresh token is
        //◇               what distinguishes a withdrawn ask from an elapsed original cut.
        [Fact]
        public void FirstSubmission_KeepsTheFrozenOriginalOwed_WhenTheAskIsWithdrawn()
        {
            var window = new CaptureLifecycleArrangement("withdrawn-window");
            window.Run(() =>
            {
                ICaptureControl control = window.Capture();
                window.Rules.AnswerOnStart(window.Protection(1000L, 100000L));
                window.Rules.AnswerOnEnd(window.Window(1000L, 5000L, false));
                window.Pool.AnswerSelect(Borrowed(window, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(window.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), window.Cut(), window.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = window.Command("adm-1", 1L);
                Boundary(control, window, command, BoundaryPhase.Start, null, false, 1500L);
                window.Record.ScriptWindow(FactWriteStatus.Cancelled, FactWriteStatus.Committed);

                CaptureAnswer ending = Boundary(control, window, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L);

                Assert.Equal(CaptureStanding.Owed, ending.Standing);
                Assert.Equal(RecordFault.Unestablished, ending.Fault);
                Assert.Contains("withdrawn", ending.Reason);
                WindowFact original = Assert.Single(window.Record.Windows);
                Assert.Equal(ProtectionStanding.Unresolved, Assert.Single(window.Pool.Endings));
                Assert.Empty(window.Pool.Promised);

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    window.Terminal(TerminalOutcome.Failed), window.Sample(8000L),
                    window.Cut(), CancellationToken.None).Standing);

                Assert.Equal(2, window.Record.Windows.Count);
                Assert.Same(original, window.Record.Windows[1]);
                Assert.Equal(window.Record.WindowCuts[0].EntryTimestamp,
                    window.Record.WindowCuts[1].EntryTimestamp);
                Assert.Equal(window.Record.WindowCuts[0].Bound, window.Record.WindowCuts[1].Bound);
                Assert.Equal(original.WindowId,
                    Assert.Single(Assert.Single(window.Record.Closures).WindowIds));
                Assert.Empty(window.Record.Gaps);
                Assert.Single(window.Pool.Promised);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    window.Pool.Endings.ToArray());
            });

            var still = new CaptureLifecycleArrangement("withdrawn-still");
            still.Run(() =>
            {
                ICaptureControl control = still.Capture();
                still.Rules.AnswerOnStart(still.Protection(1000L, 100000L));
                still.Pool.AnswerSelect(Borrowed(still, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(still.Activation(64,
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Required)), still.Cut(),
                    still.Cut(), CancellationToken.None).Standing);
                CommandReference command = still.Command("adm-1", 1L);
                Boundary(control, still, command, BoundaryPhase.Start, null, false, 1500L);
                still.Record.ScriptStill(FactWriteStatus.Cancelled, FactWriteStatus.Committed);

                CaptureAnswer ending = Boundary(control, still, command, BoundaryPhase.EndSucceeded,
                    null, true, 5000L);

                Assert.Equal(CaptureStanding.Owed, ending.Standing);
                Assert.Equal(RecordFault.Unestablished, ending.Fault);
                Assert.Contains("withdrawn", ending.Reason);
                StillFact original = Assert.Single(still.Record.Stills);
                Assert.Equal(ProtectionStanding.Unresolved, Assert.Single(still.Pool.Endings));

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    still.Terminal(TerminalOutcome.Succeeded), still.Sample(8000L),
                    still.Cut(), CancellationToken.None).Standing);

                Assert.Equal(2, still.Record.Stills.Count);
                Assert.Same(original, still.Record.Stills[1]);
                Assert.Equal(still.Record.StillCuts[0].EntryTimestamp,
                    still.Record.StillCuts[1].EntryTimestamp);
                Assert.Equal(original.StillId,
                    Assert.Single(Assert.Single(still.Record.Closures).StillIds));
                Assert.Empty(still.Record.Gaps);
            });

            var boundary = new CaptureLifecycleArrangement("withdrawn-boundary");
            boundary.Run(() =>
            {
                ICaptureControl control = boundary.Capture();
                boundary.Rules.AnswerOnExecutionBoundary(boundary.Window(1000L, 9000L, false));
                boundary.Pool.AnswerSelect(Borrowed(boundary, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(boundary.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout,
                        EvidenceRequirement.Required)), boundary.Cut(), boundary.Cut(),
                    CancellationToken.None).Standing);
                boundary.Record.ScriptWindow(FactWriteStatus.Cancelled, FactWriteStatus.Committed);

                CaptureAnswer withdrawn = control.RecordExecutionBoundary(
                    Deadline(boundary, "life-withdrawn-1", 9000L), boundary.Cut(), CancellationToken.None);

                Assert.Equal(CaptureStanding.Owed, withdrawn.Standing);
                Assert.Equal(RecordFault.Unestablished, withdrawn.Fault);
                Assert.Contains("withdrawn", withdrawn.Reason);
                WindowFact original = Assert.Single(boundary.Record.Windows);
                //◆ BoundInference:
                //◆   From:       No boundary-protection ending in the journal.
                //◆   Warrants:   The boundary's own protected extent is still held for the owed retry.
                Assert.Equal(0, boundary.Journal.Count("pool.boundary-end:Released"));
                Assert.Equal(0, boundary.Journal.Count("pool.boundary-end:Selected"));

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    boundary.Terminal(TerminalOutcome.Failed), boundary.Sample(10000L),
                    boundary.Cut(), CancellationToken.None).Standing);

                Assert.Equal(2, boundary.Record.Windows.Count);
                Assert.Same(original, boundary.Record.Windows[1]);
                Assert.Equal(original.WindowId,
                    Assert.Single(Assert.Single(boundary.Record.Closures).WindowIds));
                Assert.Empty(boundary.Record.Gaps);
                Assert.Equal(1, boundary.Journal.Count("pool.boundary-end:Selected"));
            });
        }

        [Fact]
        public void OptionalStill_ReserveRefusalWritesNoStillAndReleasesTheCommandExtent()
        {
            var arrangement = new CaptureLifecycleArrangement("still-reserve-refusal");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                arrangement.Pool.RefuseOptional();
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);
                CaptureAnswer answer = Boundary(control, arrangement, command, BoundaryPhase.EndSucceeded,
                    null, true, 5000L);
                Assert.Equal(CaptureStanding.Degraded, answer.Standing);
                Assert.Contains("required reserve", answer.Reason);
                Assert.Empty(arrangement.Record.Stills);
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(1, arrangement.Journal.Count("pool.claim-optional"));
                Assert.Equal(0, arrangement.Journal.Count("pool.release-optional"));
                Assert.Equal(ProtectionStanding.Released, Assert.Single(arrangement.Pool.Endings));
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Succeeded), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Empty(Assert.Single(arrangement.Record.Closures).StillIds);
            });
        }

        [Fact]
        public void RequiredStill_RecordsEvenWhenOptionalReserveRefuses()
        {
            var arrangement = new CaptureLifecycleArrangement("required-still-reserve");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                arrangement.Pool.RefuseOptional();
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Required)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);

                Assert.Equal(CaptureStanding.Recorded, Boundary(control, arrangement, command,
                    BoundaryPhase.EndSucceeded, null, true, 5000L).Standing);
                Assert.Single(arrangement.Record.Stills);
                Assert.Equal(0, arrangement.Journal.Count("pool.claim-optional"));
            });
        }

        [Fact]
        public void OptionalStill_KeepsItsClaimWhenFirstAppendRefusesWhileRetryIsInFlight()
        {
            var arrangement = new CaptureLifecycleArrangement("still-refusal-overlap");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);

                var firstEntered = arrangement.Gate();
                var firstRelease = arrangement.Gate();
                var retryEntered = arrangement.Gate();
                var retryRelease = arrangement.Gate();
                arrangement.Record.ScriptStill(FactWriteStatus.Refused, FactWriteStatus.Committed);
                arrangement.Record.HoldNextStill(firstEntered, firstRelease);
                CaptureAnswer firstAnswer = null;
                Thread first = arrangement.Start(() => firstAnswer = Boundary(control, arrangement, command,
                    BoundaryPhase.EndSucceeded, null, true, 5000L));
                Assert.True(firstEntered.Wait(GateBound));
                arrangement.Record.HoldNextStill(retryEntered, retryRelease);
                SampleAdmissionAnswer retryAnswer = null;
                Thread retry = arrangement.Start(() => retryAnswer = arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 6000L), arrangement.Cut(), CancellationToken.None));
                Assert.True(retryEntered.Wait(GateBound));
                Assert.Equal(2, arrangement.Record.Stills.Count);
                Assert.Same(arrangement.Record.Stills[0], arrangement.Record.Stills[1]);

                firstRelease.Set();
                Assert.True(arrangement.Joined(first));
                Assert.Equal(CaptureStanding.Owed, firstAnswer.Standing);
                Assert.Contains("another submission", firstAnswer.Reason);
                Assert.Equal(1, arrangement.Journal.Count("pool.claim-optional"));
                Assert.Equal(0, arrangement.Journal.Count("pool.release-optional"));
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(ProtectionStanding.Unresolved, Assert.Single(arrangement.Pool.Endings));

                retryRelease.Set();
                Assert.True(arrangement.Joined(retry));
                Assert.Equal(SampleAdmissionStanding.Written, retryAnswer.Standing);
                Assert.Single(arrangement.Pool.Promised);
                Assert.Equal(1, arrangement.Journal.Count("pool.release-optional"));
                Assert.True(arrangement.Journal.Before("pool.promise", "pool.release-optional"));
                Assert.Equal(new[] { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Succeeded), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal("still-adm-1", Assert.Single(Assert.Single(arrangement.Record.Closures).StillIds));
                Assert.Empty(arrangement.Record.Gaps);
            });
        }

        //◆ BoundInference:
        //◆   From:       A scripted Busy still refusal followed by a healthy flush.
        //◆   Warrants:   The exact original is retained and promised once before its extent ends.
        [Fact]
        public void StillPromise_StaysOwedAndProtectedWhenTheRecordAnswersBusy()
        {
            var arrangement = new CaptureLifecycleArrangement("busy-still");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);
                arrangement.Record.BusyOnceOnStill();
                Assert.Equal(CaptureStanding.Owed, Boundary(control, arrangement, command,
                    BoundaryPhase.EndSucceeded, null, true, 5000L).Standing);
                Assert.Single(arrangement.Record.Stills);
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(1, arrangement.Journal.Count("pool.claim-optional"));
                Assert.Equal(0, arrangement.Journal.Count("pool.release-optional"));
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved },
                    arrangement.Pool.Endings.ToArray());
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 6000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Stills.Count);
                Assert.Same(arrangement.Record.Stills[0], arrangement.Record.Stills[1]);
                Assert.Single(arrangement.Pool.Promised);
                Assert.Equal(1, arrangement.Journal.Count("pool.release-optional"));
                Assert.True(arrangement.Journal.Before("pool.promise", "pool.release-optional"));
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-2", 7000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Stills.Count);
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal<string>(new string[] { "still-adm-1" },
                    Assert.Single(arrangement.Record.Closures).StillIds);
                Assert.Empty(arrangement.Record.Gaps);
            });
        }

        //◆ BoundInference:
        //◆   From:       Busy followed by a retry refused before writing for a verification still.
        //◆   Warrants:   The elapsed cut permits known non-write settlement, extent release and one loss gap.
        [Fact]
        public void StillPromise_SettlesAndRecordsItsLossWhenItsCutElapsesAfterABusyAnswer()
        {
            var clock = new UndeliveredTimerClock();
            var arrangement = new CaptureLifecycleArrangement("busy-still-elapsed", clock);
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);
                arrangement.Record.BusyOnceOnStill();
                arrangement.Record.ScriptStill(FactWriteStatus.Expired);
                var cut = new MonotonicCut(arrangement.Clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                Assert.Equal(CaptureStanding.Owed, Boundary(control, arrangement, command,
                    BoundaryPhase.EndSucceeded, null, true, 5000L, cut).Standing);
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 6000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Stills.Count);
                Assert.Equal(0, arrangement.Journal.Count("pool.release-optional"));
                clock.Advance(TimeSpan.FromSeconds(1));
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-2", 7000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Stills.Count);
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(1, arrangement.Journal.Count("pool.release-optional"));
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Released },
                    arrangement.Pool.Endings.ToArray());
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Empty(closure.StillIds);
                GapFact gap = Assert.Single(arrangement.Record.Gaps);
                Assert.Equal("gap-still-adm-1", gap.Identity);
                AssertStillLoss(gap, arrangement.Record.Stills[0],
                    "the original cut elapsed and every submission was established unwritten");
                Assert.Equal<string>(new string[] { gap.Identity }, closure.GapIds);
            });
        }

        //◆ BoundInference:
        //◆   From:       A reentrant flush during the boundary's controlled still selection.
        //◆   Warrants:   Landing the Busy window does not end the extent under the same boundary. The still records and
        //◆               one ending follows.
        //◆   LeavesOpen: A native scheduling or pool-lock guarantee.
        [Fact]
        public void StillPromise_IsRecordedAndItsExtentEndsOnceWhenAFlushLandsTheBusyWindowFirst()
        {
            var clock = new UndeliveredTimerClock();
            var arrangement = new CaptureLifecycleArrangement("busy-window-landed-before-still", clock);
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                WindowFrames borrowed = Borrowed(arrangement, 1L);
                arrangement.Pool.AnswerSelect(borrowed);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure, EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Required)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Run the sample admission inside still selection before the substitute answers.
                //◇   Because:    The flush can land the original window while the current boundary still needs its
                //◇               extent.
                arrangement.Record.BusyOnceOnWindow();
                SampleAdmissionAnswer sampled = null;
                arrangement.Pool.InterleaveAtSelect(arrangement.Pool.Selections.Count + 2, () =>
                    sampled = arrangement.Series.Admission.Admit(arrangement.UnknownSample("tick-1", 5500L),
                        arrangement.Cut(), CancellationToken.None));
                Boundary(control, arrangement, command, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, true,
                    5000L);
                Assert.Equal(SampleAdmissionStanding.Written, sampled.Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Same(arrangement.Record.Windows[0], arrangement.Record.Windows[1]);
                Assert.Same(borrowed.Frames[0], Assert.Single(arrangement.Record.Stills).Frame);
                Assert.Equal(2, arrangement.Pool.Promised.Count);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Equal<string>(new string[] { "window-adm-1-BlockingFailure" }, closure.WindowIds);
                Assert.Equal<string>(new string[] { "still-adm-1" }, closure.StillIds);
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Single(arrangement.Record.Stills);
                Assert.Equal(2, arrangement.Pool.Endings.Count);
            });
        }

        [Fact]
        public void RecordExecutionBoundary_WhileOriginalWriteActs_DoesNotRetryOrReplaceIt()
        {
            var arrangement = new CaptureLifecycleArrangement("boundary-acting");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);
                LifecycleFact cause = Deadline(arrangement, "life-deadline-1", 9000L);
                ManualResetEventSlim entered = arrangement.Gate();
                ManualResetEventSlim release = arrangement.Gate();
                arrangement.Record.HoldNextWindow(entered, release);
                CaptureAnswer original = null;
                Thread holding = arrangement.Start(() => original = control.RecordExecutionBoundary(cause,
                    arrangement.Cut(), CancellationToken.None));
                try
                {
                    Assert.True(entered.Wait(GateBound));
                    Assert.Equal(CaptureStanding.Owed, control.RecordExecutionBoundary(cause, arrangement.Cut(),
                        CancellationToken.None).Standing);
                    CaptureAnswer retiring = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                        arrangement.Sample(10000L), arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(CaptureStanding.Owed, retiring.Standing);
                    Assert.Empty(arrangement.Record.Closures);
                    Assert.Equal(1, arrangement.Journal.Count("record.window"));
                    Assert.Equal(0, arrangement.Journal.Count("pool.promise"));
                    Assert.Equal(0, arrangement.Journal.Count("pool.boundary-end:Selected") + arrangement.Journal.Count("pool.boundary-end:Released"));
                }
                finally { release.Set(); }
                Assert.True(arrangement.Joined(holding));
                Assert.Equal(CaptureStanding.Recorded, original.Standing);
                Assert.Single(arrangement.Record.Windows);
                Assert.Single(arrangement.Pool.Promised);
                Assert.Equal(1, arrangement.Journal.Count("pool.boundary-end:Selected"));
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(10000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
            });
        }

        [Fact]
        public void RecordExecutionBoundary_WhenSelectionThrows_ReleasesProtectionAndCanRetry()
        {
            var arrangement = new CaptureLifecycleArrangement("boundary-select-fault");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);
                arrangement.Pool.InterleaveAtSelect(1, () => { throw new System.IO.IOException("selection fault"); });
                LifecycleFact cause = Deadline(arrangement, "life-deadline-1", 9000L);
                CaptureAnswer failed = control.RecordExecutionBoundary(cause, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordFault.IoFailure, failed.Fault);
                Assert.Empty(arrangement.Record.Windows);
                Assert.Equal(1, arrangement.Journal.Count("pool.boundary-end:Released"));
                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(cause, arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(1, arrangement.Journal.Count("pool.boundary-end:Selected"));
            });
        }

        [Fact]
        public void OptionalExecutionBoundary_ReserveRefusalDisclosesItsGapWithoutSubmittingAWindow()
        {
            var arrangement = new CaptureLifecycleArrangement("boundary-reserve-refusal");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                arrangement.Pool.RefuseOptional();
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Optional)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);

                CaptureAnswer answer = control.RecordExecutionBoundary(
                    Deadline(arrangement, "life-deadline-1", 9000L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Degraded, answer.Standing);
                Assert.Contains("required reserve", answer.Reason);
                Assert.Empty(arrangement.Record.Windows);
                Assert.Equal(1, arrangement.Journal.Count("pool.boundary-end:Released"));
                Assert.Equal(0, arrangement.Journal.Count("pool.release-optional"));

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(10000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Empty(arrangement.Record.Windows);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Empty(closure.WindowIds);
                GapFact gap = Assert.Single(arrangement.Record.Gaps);
                Assert.Equal(GapKind.Missing, gap.Kind);
                Assert.Null(gap.Command);
                Assert.Equal(EvidenceRequirement.Optional, gap.Obligation.Requirement);
                Assert.Equal(TriggerClass.ExecutionTimeout, gap.Obligation.TriggerClass);
                Assert.StartsWith("capture admission:", gap.Reason);
                Assert.Equal(gap.Identity, Assert.Single(closure.GapIds));
            });
        }

        [Fact]
        public void OptionalSuccessStill_YieldsAdmission_WhenARunnerLossWindowIsRegistered()
        {
            var arrangement = new CaptureLifecycleArrangement("runner-loss-before-still");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.InterruptionOrBoundaryLoss,
                        EvidenceRequirement.Optional),
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);

                CommandReference command = arrangement.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected, Boundary(control, arrangement, command,
                    BoundaryPhase.Start, null, false, 1500L).Standing);

                CaptureAnswer still = null;
                arrangement.Rules.InterleaveBeforeExecutionBoundaryAnswer(() =>
                {
                    arrangement.Pool.AnswerSelect(Borrowed(arrangement, 2L));
                    still = Boundary(control, arrangement, command, BoundaryPhase.EndSucceeded,
                        null, true, 5000L);
                    arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                });
                LifecycleFact loss = Cause(arrangement, "life-runner-loss", LifecycleFactKind.BoundaryObservation,
                    BoundaryKind.Runner, BoundaryObservationKind.Disconnected, OwnClosureScope.None, 9000L);
                CaptureAnswer window = control.RecordExecutionBoundary(loss, arrangement.Cut(), CancellationToken.None);

                Assert.Equal(CaptureStanding.Recorded, window.Standing);
                Assert.Equal(1L, Assert.Single(Assert.Single(arrangement.Record.Windows).Frames).Sequence);
                Assert.Equal(CaptureStanding.Degraded, still.Standing);
                Assert.Empty(arrangement.Record.Stills);
                Assert.Equal(1, arrangement.Journal.Count("pool.claim-optional"));
                Assert.Equal(ProtectionStanding.Released, Assert.Single(arrangement.Pool.Endings));

                CommandReference next = arrangement.Command("adm-2", 2L);
                Assert.Equal(CaptureStanding.Protected, Boundary(control, arrangement, next,
                    BoundaryPhase.Start, null, false, 10000L).Standing);
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 2L));
                Assert.Equal(CaptureStanding.Recorded, Boundary(control, arrangement, next,
                    BoundaryPhase.EndSucceeded, null, true, 12000L).Standing);
                Assert.Equal(next, Assert.Single(arrangement.Record.Stills).Command);

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(13000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                GapFact gap = Assert.Single(arrangement.Record.Gaps);
                Assert.Equal(GapKind.Missing, gap.Kind);
                Assert.Equal(command, gap.Command);
                Assert.Equal(EvidenceRequirement.Optional, gap.Obligation.Requirement);
                Assert.StartsWith("capture admission:", gap.Reason);
                Assert.Equal(gap.Identity, Assert.Single(Assert.Single(arrangement.Record.Closures).GapIds));
            });
        }

        [Fact]
        public void RequiredSuccessStill_IsRetained_WhenARunnerLossWindowIsRegistered()
        {
            var arrangement = new CaptureLifecycleArrangement("runner-loss-before-required-still");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.InterruptionOrBoundaryLoss,
                        EvidenceRequirement.Optional),
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Required)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);

                CommandReference command = arrangement.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected, Boundary(control, arrangement, command,
                    BoundaryPhase.Start, null, false, 1500L).Standing);
                arrangement.Rules.InterleaveBeforeExecutionBoundaryAnswer(() =>
                {
                    arrangement.Pool.AnswerSelect(Borrowed(arrangement, 2L));
                    Assert.Equal(CaptureStanding.Recorded, Boundary(control, arrangement, command,
                        BoundaryPhase.EndSucceeded, null, true, 5000L).Standing);
                    arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                });

                LifecycleFact loss = Cause(arrangement, "life-runner-loss", LifecycleFactKind.BoundaryObservation,
                    BoundaryKind.Runner, BoundaryObservationKind.Disconnected, OwnClosureScope.None, 9000L);
                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(
                    loss, arrangement.Cut(), CancellationToken.None).Standing);
                WindowFact window = Assert.Single(arrangement.Record.Windows);
                Assert.Equal(1L, Assert.Single(window.Frames).Sequence);
                StillFact still = Assert.Single(arrangement.Record.Stills);
                Assert.Equal(command, still.Command);
                Assert.Equal(EvidenceRequirement.Required, still.Obligation.Requirement);
                Assert.Equal(2L, still.Frame.Sequence);
                Assert.Equal(1, arrangement.Journal.Count("pool.claim-optional"));

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(10000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Equal(window.WindowId, Assert.Single(closure.WindowIds));
                Assert.Equal(still.StillId, Assert.Single(closure.StillIds));
                Assert.Empty(closure.GapIds);
            });
        }

        [Fact]
        public void RecordExecutionBoundary_RetiresWithTheOriginalWindowAfterOneBusyAnswer()
        {
            var arrangement = new CaptureLifecycleArrangement("busy-boundary");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.InterruptionOrBoundaryLoss, EvidenceRequirement.Required)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);
                LifecycleFact loss = Cause(arrangement, "life-chrome-loss", LifecycleFactKind.BoundaryObservation,
                    BoundaryKind.Chrome, BoundaryObservationKind.Disconnected, OwnClosureScope.None, 9000L);
                arrangement.Record.BusyOnceOnWindow();

                CaptureAnswer busy = control.RecordExecutionBoundary(loss, arrangement.Cut(), CancellationToken.None);

                Assert.Equal(CaptureStanding.Owed, busy.Standing);
                Assert.Equal(RecordFault.Busy, busy.Fault);
                WindowFact original = Assert.Single(arrangement.Record.Windows);
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Equal(0, arrangement.Journal.Count("pool.boundary-end:Released"));
                Assert.Equal(0, arrangement.Journal.Count("pool.boundary-end:Selected"));

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(10000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Same(original, arrangement.Record.Windows[1]);
                Assert.Single(arrangement.Pool.Promised);
                Assert.Equal(1, arrangement.Journal.Count("pool.boundary-end:Selected"));
                Assert.Equal(original.WindowId, Assert.Single(Assert.Single(arrangement.Record.Closures).WindowIds));
                Assert.Empty(arrangement.Record.Gaps);
            });
        }

        [Fact]
        public void RecordExecutionBoundary_DisclosesOneGapWhenItsBusyWindowCutExpires()
        {
            var clock = new UndeliveredTimerClock();
            var arrangement = new CaptureLifecycleArrangement("busy-boundary-lapsed", clock);
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);
                arrangement.Record.BusyOnceOnWindow();
                var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                Assert.Equal(CaptureStanding.Owed, control.RecordExecutionBoundary(
                    Deadline(arrangement, "life-deadline-1", 9000L), cut, CancellationToken.None).Standing);
                Assert.Equal(0, arrangement.Journal.Count("pool.boundary-end:Released"));

                clock.Advance(TimeSpan.FromSeconds(1));

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(10000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                WindowFact original = Assert.Single(arrangement.Record.Windows);
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(1, arrangement.Journal.Count("pool.boundary-end:Released"));
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Empty(closure.WindowIds);
                GapFact gap = Assert.Single(arrangement.Record.Gaps);
                AssertWindowLoss(gap, original, "the original cut elapsed and every submission was established unwritten");
                Assert.Equal(gap.Identity, Assert.Single(closure.GapIds));
            });
        }

        //◆ BoundInference:
        //◆   From:       A refused global window that later lands for the same cause.
        //◆   Warrants:   The accepted member joins closure and no loss is recorded for the earlier attempt.
        [Fact]
        public void RecordExecutionBoundary_RecordsNoLossWhenAReaskOfItsRefusedWindowLands()
        {
            var arrangement = new CaptureLifecycleArrangement("reask-lands");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);
                arrangement.Record.ScriptWindow(FactWriteStatus.Refused, FactWriteStatus.Committed);
                LifecycleFact cause = Deadline(arrangement, "life-deadline-1", 9000L);
                Assert.Equal(CaptureStanding.Degraded, control.RecordExecutionBoundary(cause, arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(cause, arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(10000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal<string>(new string[] { "window-boundary-life-deadline-1-ExecutionTimeout" },
                    Assert.Single(arrangement.Record.Closures).WindowIds);
                Assert.Empty(arrangement.Record.Gaps);
            });
        }

        //◆ BoundInference:
        //◆   From:       A repeated global window still owed at first retirement and later accepted.
        //◆   Warrants:   Loss recording waits while that exact member can still join closure.
        [Fact]
        public void RecordExecutionBoundary_RecordsNoLossWhenAReaskOwedAtRetirementLandsOnItsRetry()
        {
            var arrangement = new CaptureLifecycleArrangement("reask-owed");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);
                arrangement.Record.ScriptWindow(FactWriteStatus.Refused, FactWriteStatus.Uncertain,
                    FactWriteStatus.Uncertain, FactWriteStatus.Committed);
                LifecycleFact cause = Deadline(arrangement, "life-deadline-1", 9000L);
                Assert.Equal(CaptureStanding.Degraded, control.RecordExecutionBoundary(cause, arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Owed, control.RecordExecutionBoundary(cause, arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Owed, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(10000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(3, arrangement.Record.Windows.Count);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(10000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(4, arrangement.Record.Windows.Count);
                Assert.Equal<string>(new string[] { "window-boundary-life-deadline-1-ExecutionTimeout" },
                    Assert.Single(arrangement.Record.Closures).WindowIds);
                Assert.Empty(arrangement.Record.Gaps);
            });
        }

        //◆ BoundInference:
        //◆   From:       A refused pool ending followed by another Start and a healthy ending.
        //◆   Warrants:   Capture keeps the retained extent, refuses the duplicate Start and releases only after
        //◆               accepted ending.
        [Fact]
        public void RecordCommandBoundary_ReportsARefusedExtentEndingAndKeepsTheProtectionItHolds()
        {
            var arrangement = new CaptureLifecycleArrangement("refused-ending");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L).Standing);
                arrangement.Pool.RefuseEnding();
                CaptureAnswer unended = Boundary(control, arrangement, command, BoundaryPhase.NotPerformed,
                    null, false, 5000L);
                Assert.Equal(CaptureStanding.Degraded, unended.Standing);
                Assert.Contains("declined to end", unended.Reason);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Released },
                    arrangement.Pool.Endings.ToArray());
                CaptureAnswer again = Boundary(control, arrangement, command, BoundaryPhase.Start, null, false,
                    1600L);
                Assert.Equal(CaptureStanding.Refused, again.Standing);
                Assert.Contains("already holds a protected extent", again.Reason);
                arrangement.Pool.AcceptEnding();
                Assert.Equal(CaptureStanding.Started, Boundary(control, arrangement, command,
                    BoundaryPhase.NotPerformed, null, false, 5100L).Standing);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Released, ProtectionStanding.Released },
                    arrangement.Pool.Endings.ToArray());
                Assert.Empty(arrangement.Record.Windows);
            });
        }

        //◆ BoundInference:
        //◆   From:       Recorded deadline and original boundary-loss cases, with nonqualifying controls.
        //◆   Warrants:   A global window has no command, uses the cause identity and observation, and receives the
        //◆               rule's own extent.
        //◆   LeavesOpen: Independent extent arithmetic or physical custody of all forwarded rows.
        [Fact]
        public void RecordExecutionBoundary_RecordsOriginalDeadlineAndLossWindowsWithNoCommandOfTheirOwn()
        {
            var arrangement = new CaptureLifecycleArrangement("boundary-original");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Stream.AnswerAdmitted(42L);
                ProtectionSpec held = arrangement.Protection(1000L, 100000L);
                WindowDecision requested = arrangement.Window(1000L, 9000L, false);
                arrangement.Rules.AnswerOnStart(held);
                arrangement.Rules.AnswerOnExecutionBoundary(requested);
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout,
                        EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Video(TriggerClass.InterruptionOrBoundaryLoss,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Start one command before the global boundary.
                //◇   Because:    The case can see whether the global operation forwards that retained context without
                //◇               ending it.
                CommandReference running = arrangement.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, arrangement, running, BoundaryPhase.Start, null, false, 1500L).Standing);

                LifecycleFact deadline = Deadline(arrangement, "life-deadline-1", 9000L);
                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(deadline,
                    arrangement.Cut(), CancellationToken.None).Standing);
                WindowFact timeout = Assert.Single(arrangement.Record.Windows);
                Assert.Null(timeout.Command);
                Assert.Equal("life-deadline-1", timeout.LifecycleFactIdentity);
                Assert.Equal(TriggerClass.ExecutionTimeout, timeout.TriggerClass);
                Assert.Equal(EvidenceSourceKind.FailureVideo, timeout.Obligation.Source);
                Assert.Equal("window-boundary-life-deadline-1-ExecutionTimeout", timeout.WindowId);
                Assert.DoesNotContain("adm-1", timeout.WindowId);
                Assert.Equal(1, arrangement.Rules.OnExecutionBoundaryCalls);
                Assert.Same(held, Assert.Single(arrangement.Rules.HeldAtBoundary[0]));
                Assert.Same(deadline.Observed, arrangement.Rules.BoundaryObservations[0]);
                Assert.Same(deadline.Observed, timeout.Mark);
                Assert.Same(requested.From, timeout.From);
                Assert.Same(requested.To, timeout.To);
                Assert.Same(requested, arrangement.Pool.Selections[0]);
                Assert.Equal(42L, arrangement.Pool.Admissions[0].AdmittedThrough);
                Assert.Equal("policy-digest-1", timeout.ProfileDigest);
                Assert.Single(arrangement.Pool.Promised[0]);

                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(
                    OriginalLoss(arrangement, "life-loss-1", 9500L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                WindowFact loss = arrangement.Record.Windows[1];
                Assert.Null(loss.Command);
                Assert.Equal("life-loss-1", loss.LifecycleFactIdentity);
                Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, loss.TriggerClass);
                Assert.Equal("window-boundary-life-loss-1-InterruptionOrBoundaryLoss", loss.WindowId);
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Equal(1, arrangement.Journal.Count("pool.protect"));
                Assert.Equal(0, arrangement.Journal.Count("pool.end"));
                Assert.Equal(0, arrangement.Rules.OnEndCalls);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Provide own closure, unknown observation and ordinary end as controls.
                //◇   Because:    They distinguish cause qualification from a pass-through into the bounds rule.
                LifecycleFact ownClosure = Cause(arrangement, "life-own-1",
                    LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                    BoundaryObservationKind.ProcessExitObserved, OwnClosureScope.Session, 9600L);
                CaptureAnswer refused = control.RecordExecutionBoundary(ownClosure, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Refused, refused.Standing);
                Assert.Contains("no qualifying execution boundary", refused.Reason);
                Assert.Equal(CaptureStanding.Refused, control.RecordExecutionBoundary(
                    Cause(arrangement, "life-unknown-1", LifecycleFactKind.BoundaryObservation,
                        BoundaryKind.Runner, BoundaryObservationKind.Unknown, OwnClosureScope.None, 9700L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Refused, control.RecordExecutionBoundary(
                    Cause(arrangement, "life-end-1", LifecycleFactKind.NormalEnd, BoundaryKind.None,
                        BoundaryObservationKind.None, OwnClosureScope.None, 9800L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Equal(2, arrangement.Rules.OnExecutionBoundaryCalls);
                Assert.Equal(CaptureStanding.Refused,
                    control.RecordExecutionBoundary(null, arrangement.Cut(),
                        CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Refused, control.RecordExecutionBoundary(
                    Deadline(arrangement, null, 9900L), arrangement.Cut(),
                    CancellationToken.None).Standing);
            });

            //◆ BoundInference:
            //◆   From:       A qualifying cause outside configured footage coverage.
            //◆   Warrants:   Capture appends no window and claims no append.
            var unasked = new CaptureLifecycleArrangement("boundary-unasked");
            unasked.Run(() =>
            {
                ICaptureControl control = unasked.Capture();
                unasked.Rules.AnswerOnExecutionBoundary(unasked.Window(1000L, 9000L, false));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(unasked.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), unasked.Cut(), unasked.Cut(),
                    CancellationToken.None).Standing);
                CaptureAnswer none = control.RecordExecutionBoundary(
                    Deadline(unasked, "life-deadline-2", 9000L), unasked.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Started, none.Standing);
                Assert.Contains("asks for no footage", none.Reason);
                Assert.Empty(unasked.Record.Windows);
                Assert.Equal(0, unasked.Rules.OnExecutionBoundaryCalls);
            });
        }

        //◆ BoundInference:
        //◆   From:       Three boundaries of one capture under unestablished, known-empty and known-present frame
        //◆               activity.
        //◆   Warrants:   Capture reads the activity per boundary and floors the optional leading context only on the
        //◆               known-present answer. The other two keep the full request, and each recorded window ends at
        //◆               its own boundary observation.
        //◆   LeavesOpen: The rule's own extent arithmetic, owned by its unit.
        //◆ Precondition:
        //◆   Requires:   Script each boundary answer with that call's own observation as To, which is what the real
        //◆               rule returns.
        //◆   By:         This case.
        [Fact]
        public void RecordExecutionBoundary_FloorsLeadingContextOnlyAtKnownFrameActivity()
        {
            var arrangement = new CaptureLifecycleArrangement("boundary-floor");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Drive the three producer answers in one capture, unestablished first.
                //◇   Because:    The floor is read per boundary, so one arrangement distinguishes a per-call read
                //◇               from a value latched at start.
                LifecycleFact unestablished = Deadline(arrangement, "life-floor-unknown", 9000L);
                arrangement.Rules.AnswerOnExecutionBoundary(Requested(arrangement, unestablished));
                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(unestablished,
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Null(Assert.Single(arrangement.Rules.BoundaryLeadInFloors));

                LifecycleFact empty = Deadline(arrangement, "life-floor-empty", 9100L);
                arrangement.Rules.AnswerOnExecutionBoundary(Requested(arrangement, empty));
                arrangement.Stream.AnswerFirstFrameActivity(null);
                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(empty, arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Null(arrangement.Rules.BoundaryLeadInFloors[1]);

                LifecycleFact known = Deadline(arrangement, "life-floor-known", 9200L);
                arrangement.Rules.AnswerOnExecutionBoundary(Requested(arrangement, known));
                FrameReference first = arrangement.Frame(1L, 2000L);
                arrangement.Stream.AnswerFirstFrameActivity(first.Represented);
                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(known, arrangement.Cut(),
                    CancellationToken.None).Standing);

                Assert.Same(first.Represented, arrangement.Rules.BoundaryLeadInFloors[2]);
                Assert.Equal(3, arrangement.Rules.BoundaryLeadInFloors.Count);
                Assert.Equal(3, arrangement.Record.Windows.Count);
                //◆ BoundInference:
                //◆   From:       Each recorded end against its own cause observation.
                //◆   Warrants:   Capture promises the end the rule answered for that boundary, and the three ends are
                //◆               the three distinct observations rather than one latched value.
                Assert.Same(unestablished.Observed, arrangement.Record.Windows[0].To);
                Assert.Same(empty.Observed, arrangement.Record.Windows[1].To);
                Assert.Same(known.Observed, arrangement.Record.Windows[2].To);
                Assert.Equal(new long[] { 9000L, 9100L, 9200L }, new long[]
                    { arrangement.Record.Windows[0].To.ReceiptTick, arrangement.Record.Windows[1].To.ReceiptTick,
                      arrangement.Record.Windows[2].To.ReceiptTick });
            });
        }

        //◆ Scope:        The conforming boundary answer: this cause's own observation as To, as the real rule gives.
        private static WindowDecision Requested(CaptureLifecycleArrangement arrangement, LifecycleFact cause)
        {
            return new WindowDecision(WindowDecisionKind.Window, arrangement.Derived(2000L), cause.Observed, false);
        }

        //◆ BoundInference:
        //◆   From:       A withdrawn first ask of a command window, a verification still and an execution-boundary
        //◆               window, whose shared original cut then elapses before any retry could land.
        //◆   Warrants:   Each of the three is then settled as the known-unwritten loss it is: one Missing gap per
        //◆               member naming the elapsed original cut, no further submission of any of them, every
        //◆               protection and boundary hold released, and a real closure that names the three gaps and no
        //◆               member.
        //◆   LeavesOpen: Whether a Record course could still have accepted them under some later cut, which no live
        //◆               cut of this capture can establish.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Drive all three first-submission paths through one capture and one retirement.
        //◇   Because:    They share the queue, the accounting and the settlement rule, so one arrangement
        //◇               discriminates each path's own accounting without three copies of the same fixture.
        [Fact]
        public void FirstSubmission_SettlesItsKnownUnwrittenLoss_WhenTheWithdrawnOriginalCutLapses()
        {
            var clock = new UndeliveredTimerClock();
            var arrangement = new CaptureLifecycleArrangement("withdrawn-lapsed", clock);
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure, EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Required)), arrangement.Cut(),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);
                arrangement.Record.ScriptWindow(FactWriteStatus.Cancelled);
                arrangement.Record.ScriptStill(FactWriteStatus.Cancelled);

                var original = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                Assert.Equal(CaptureStanding.Owed, Boundary(control, arrangement, command,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, true, 5000L, original).Standing);
                LifecycleFact cause = Deadline(arrangement, "life-withdrawn-lapse", 9000L);
                arrangement.Rules.AnswerOnExecutionBoundary(Requested(arrangement, cause));
                Assert.Equal(CaptureStanding.Owed,
                    control.RecordExecutionBoundary(cause, original, CancellationToken.None).Standing);
                WindowFact commandWindow = arrangement.Record.Windows[0];
                WindowFact boundaryWindow = arrangement.Record.Windows[arrangement.Record.Windows.Count - 1];
                StillFact still = arrangement.Record.Stills[0];
                Assert.Null(commandWindow.LifecycleFactIdentity);
                Assert.Equal("life-withdrawn-lapse", boundaryWindow.LifecycleFactIdentity);
                int submitted = arrangement.Record.Windows.Count;
                int stills = arrangement.Record.Stills.Count;

                clock.Advance(TimeSpan.FromSeconds(1));
                CaptureAnswer closed = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(10000L), arrangement.Cut(), CancellationToken.None);

                Assert.Equal(CaptureStanding.Retired, closed.Standing);
                //◆ BoundInference:
                //◆   From:       The submission counts across the elapsed retirement.
                //◆   Warrants:   No member was asked again once its own cut had ended.
                Assert.Equal(submitted, arrangement.Record.Windows.Count);
                Assert.Equal(stills, arrangement.Record.Stills.Count);
                //◆ BoundInference:
                //◆   From:       The appended loss order.
                //◆   Warrants:   The owed queues settled in their own order, windows before stills, so each member
                //◆               has exactly one loss of its own.
                Assert.Equal(3, arrangement.Record.Gaps.Count);
                AssertWindowLoss(arrangement.Record.Gaps[0], commandWindow, "the original cut elapsed");
                AssertWindowLoss(arrangement.Record.Gaps[1], boundaryWindow, "the original cut elapsed");
                AssertStillLoss(arrangement.Record.Gaps[2], still, "the original cut elapsed");
                Assert.Null(arrangement.Record.Gaps[1].Command);
                Assert.Equal(1, arrangement.Journal.Count("pool.boundary-end:Released"));
                Assert.Equal(ProtectionStanding.Released, arrangement.Pool.Endings[arrangement.Pool.Endings.Count - 1]);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Empty(closure.WindowIds);
                Assert.Empty(closure.StillIds);
                Assert.Equal<string>(new string[] { arrangement.Record.Gaps[0].Identity,
                    arrangement.Record.Gaps[1].Identity, arrangement.Record.Gaps[2].Identity }, closure.GapIds);
            });
        }

        [Fact]
        public void RecordExecutionBoundary_ExcludesAnExtentWhoseProtectionAnswerIsStillPending()
        {
            var arrangement = new CaptureLifecycleArrangement("provisional-extent");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                ProtectionSpec provisional = arrangement.Protection(1000L, 100000L);
                arrangement.Rules.AnswerOnStart(provisional);
                WindowDecision leadIn = arrangement.Window(1500L, 9000L, false);
                arrangement.Rules.AnswerOnExecutionBoundary(leadIn);
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);

                CaptureAnswer recorded = null;
                arrangement.Pool.InterleaveBeforeProtectAnswer(() =>
                {
                    recorded = control.RecordExecutionBoundary(Deadline(arrangement, "life-provisional", 9000L),
                        arrangement.Cut(), CancellationToken.None);
                    arrangement.Pool.RefuseProtect();
                });
                CommandReference command = arrangement.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Degraded,
                    Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L).Standing);

                Assert.Equal(CaptureStanding.Recorded, recorded.Standing);
                Assert.Same(provisional, Assert.Single(arrangement.Pool.Protections));
                Assert.Same(leadIn.From, Assert.Single(arrangement.Record.Windows).From);
                Assert.Empty(Assert.Single(arrangement.Rules.HeldAtBoundary));
            });
        }

        //◆ BoundInference:
        //◆   From:       Two completed command starts with distinct extent instances.
        //◆   Warrants:   The global rule receives both original retained references in order.
        //◆   LeavesOpen: Whether an in-flight pool decision has physically accepted a retained row.
        [Fact]
        public void HeldProtections_ForwardsTwoSimultaneouslyRetainedExtentsAsTheirOriginalReferencesInHoldOrder()
        {
            var arrangement = new CaptureLifecycleArrangement("held-protections-two");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Stream.AnswerAdmitted(42L);
                ProtectionSpec first = arrangement.Protection(1000L, 100000L);
                ProtectionSpec second = arrangement.Protection(2000L, 200000L);
                WindowDecision requested = arrangement.Window(1000L, 9000L, false);
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                arrangement.Rules.AnswerOnStart(first);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout,
                        EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Video(TriggerClass.InterruptionOrBoundaryLoss,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);

                CommandReference first_ = arrangement.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, arrangement, first_, BoundaryPhase.Start, null, false, 1500L).Standing);

                arrangement.Rules.AnswerOnStart(second);
                CommandReference second_ = arrangement.Command("adm-2", 2L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, arrangement, second_, BoundaryPhase.Start, null, false, 1600L).Standing);

                arrangement.Rules.AnswerOnExecutionBoundary(requested);
                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(
                    Deadline(arrangement, "life-deadline-two", 9000L), arrangement.Cut(),
                    CancellationToken.None).Standing);

                ImmutableArray<ProtectionSpec> held = arrangement.Rules.HeldAtBoundary[0];
                Assert.Equal(2, held.Length);
                Assert.Same(first, held[0]);
                Assert.Same(second, held[1]);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Assert the retained order as well as both references.
                //◇   Because:    A swapped sequence must fail even though it contains the same members.
                Assert.NotSame(second, held[0]);
            });
        }

        //◆ BoundInference:
        //◆   From:       An unstarted capture, a stopped capture and a retired capture.
        //◆   Warrants:   Only the stopped but unretired capture can still accept the qualifying global window.
        [Fact]
        public void RecordExecutionBoundary_AdmitsAStoppedCaptureAndRefusesARetiredOrUnstartedOne()
        {
            var arrangement = new CaptureLifecycleArrangement("boundary-after-stop");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                CaptureAnswer unstarted = control.RecordExecutionBoundary(
                    Deadline(arrangement, "life-deadline-1", 9000L), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Refused, unstarted.Standing);
                Assert.Contains("not running", unstarted.Reason);
                Assert.Empty(arrangement.Record.Windows);

                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);

                ObservationTime cutoff = arrangement.Sample(9000L);
                Assert.Equal(CaptureStanding.StopRequested, control.StopCaptureSources(cutoff).Standing);
                Assert.Empty(arrangement.Record.Windows);
                Assert.Equal(0, arrangement.Series.RetireCalls);

                LifecycleFact deadline = Deadline(arrangement, "life-deadline-1", 9000L);
                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(deadline,
                    arrangement.Cut(), CancellationToken.None).Standing);
                WindowFact window = Assert.Single(arrangement.Record.Windows);
                Assert.Equal("window-boundary-life-deadline-1-ExecutionTimeout", window.WindowId);
                Assert.Equal("life-deadline-1", window.LifecycleFactIdentity);

                //◆ BoundInference:
                //◆   From:       Retirement after the execution-boundary window.
                //◆   Warrants:   The closure names that global window once, retaining its own cutoff.
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(9999L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Equal<string>(
                    new string[] { "window-boundary-life-deadline-1-ExecutionTimeout" }, closure.WindowIds);
                Assert.Same(cutoff, closure.SourceCutoff);

                CaptureAnswer late = control.RecordExecutionBoundary(
                    OriginalLoss(arrangement, "life-loss-1", 10500L), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Refused, late.Standing);
                Assert.Contains("not running", late.Reason);
                Assert.Single(arrangement.Record.Windows);
                Assert.Single(arrangement.Record.Closures);
            });
        }

        //◆ BoundInference:
        //◆   From:       An unknown reply for the global window.
        //◆   Warrants:   The original value and cut stay owed, and closure waits until its reservation settles.
        [Fact]
        public void RecordExecutionBoundary_KeepsItsOwnedOriginalAndHoldsTheClosedMembershipUntilItSettles()
        {
            var arrangement = new CaptureLifecycleArrangement("boundary-owned-original");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                WindowDecision requested = arrangement.Window(1000L, 9000L, false);
                arrangement.Rules.AnswerOnExecutionBoundary(requested);
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                arrangement.Record.ScriptWindow(FactWriteStatus.Uncertain, FactWriteStatus.Uncertain,
                    FactWriteStatus.Uncertain, FactWriteStatus.Existing);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.InterruptionOrBoundaryLoss,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                MonotonicCut originalCut = arrangement.Cut();
                CaptureAnswer owed = control.RecordExecutionBoundary(
                    OriginalLoss(arrangement, "life-loss-1", 9000L), originalCut, CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, owed.Standing);
                Assert.Equal(RecordFault.Unestablished, owed.Fault);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Repeat the same cause under a later cut.
                //◇   Because:    A regenerated value or cut would differ from the original asserted by the retry.
                CaptureAnswer again = control.RecordExecutionBoundary(
                    OriginalLoss(arrangement, "life-loss-1", 9400L), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, again.Standing);
                Assert.Contains("identity is already owed", again.Reason);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Same(arrangement.Record.Windows[0], arrangement.Record.Windows[1]);
                Assert.Equal(originalCut.EntryTimestamp, arrangement.Record.WindowCuts[1].EntryTimestamp);
                Assert.Equal(originalCut.Bound, arrangement.Record.WindowCuts[1].Bound);
                Assert.Same(requested.From, arrangement.Record.Windows[1].From);
                Assert.Equal(9000L, arrangement.Record.Windows[1].Mark.ReceiptTick);
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(1, arrangement.Journal.Count("pool.select"));
                Assert.Equal(1, arrangement.Rules.OnExecutionBoundaryCalls);

                //◆ BoundInference:
                //◆   From:       Retirement while the global window reservation is unsettled.
                //◆   Warrants:   Capture reports membership Owed and sends no closure append.
                CaptureAnswer blocked = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9800L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, blocked.Standing);
                Assert.Equal(RecordFault.PrerequisiteMissing, blocked.Fault);
                Assert.Contains("has not settled", blocked.Reason);
                Assert.Null(blocked.Closure);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Equal(3, arrangement.Record.Windows.Count);

                //◆ BoundInference:
                //◆   From:       The later settled window append and pool promise.
                //◆   Warrants:   Capture resubmits the original and closes once with its global window identity.
                CaptureAnswer retired = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9800L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Equal(4, arrangement.Record.Windows.Count);
                Assert.Same(arrangement.Record.Windows[0], arrangement.Record.Windows[3]);
                Assert.Single(arrangement.Pool.Promised);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Equal<string>(
                    new string[] { "window-boundary-life-loss-1-InterruptionOrBoundaryLoss" },
                    closure.WindowIds);
                Assert.Same(closure, retired.Closure);
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Equal(0, arrangement.Journal.Count("pool.protect"));
                Assert.Equal(0, arrangement.Journal.Count("pool.end"));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Change every input a rebuild could consult, then send a distinct healthy cause.
        //◇   Because:    The positive twin shows the changed mark, extent and frame are live. A same-cause rebuild
        //◇               after the flush would then be visible.
        [Fact]
        public void RecordExecutionBoundary_AnswersAnAcceptedCauseWithoutRebuildingOrResubmittingIt()
        {
            var settles = new CaptureLifecycleArrangement("boundary-settled-in-flush");
            settles.Run(() =>
            {
                ICaptureControl control = settles.Capture();
                settles.Stream.AnswerAdmitted(42L);
                WindowDecision original = settles.Window(1000L, 9000L, false);
                FrameReference originalFrame = settles.Frame(1L, 2000L);
                settles.Rules.AnswerOnStart(settles.Protection(1000L, 100000L));
                settles.Rules.AnswerOnExecutionBoundary(original);
                settles.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(originalFrame), ImmutableArray<MissingExtent>.Empty));
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Script Uncertain followed by Committed.
                //◇   Because:    The repeat's own flush moves the original from owed to accepted before the remaining
                //◇               admission decision.
                settles.Record.ScriptWindow(FactWriteStatus.Uncertain, FactWriteStatus.Committed);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(settles.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout,
                        EvidenceRequirement.Required)), settles.Cut(), settles.Cut(),
                    CancellationToken.None).Standing);
                CommandReference running = settles.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, settles, running, BoundaryPhase.Start, null, false, 1500L).Standing);

                LifecycleFact cause = Deadline(settles, "life-deadline-1", 9000L);
                MonotonicCut originalCut = settles.Cut();
                Assert.Equal(CaptureStanding.Owed,
                    control.RecordExecutionBoundary(cause, originalCut, CancellationToken.None).Standing);
                Assert.Single(settles.Record.Windows);
                Assert.Empty(settles.Pool.Promised);

                settles.Stream.AnswerAdmitted(99L);
                settles.Rules.AnswerOnExecutionBoundary(settles.Window(2000L, 9500L, true));
                settles.Rules.AnswerOnStart(settles.Protection(4000L, 100000L));
                settles.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(settles.Frame(7L, 4500L)), ImmutableArray<MissingExtent>.Empty));
                CommandReference second = settles.Command("adm-2", 2L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, settles, second, BoundaryPhase.Start, null, false, 4500L).Standing);
                Assert.Single(settles.Record.Windows);

                CaptureAnswer again = control.RecordExecutionBoundary(
                    Deadline(settles, "life-deadline-1", 9000L), settles.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Recorded, again.Standing);
                Assert.Equal(RecordFault.None, again.Fault);
                //◆ BoundInference:
                //◆   From:       Extent, selection and promise call counts after the repeat.
                //◆   Warrants:   The original mark and frame were retained without another borrow, independent of the
                //◆               result wording.
                Assert.Equal(1, settles.Rules.OnExecutionBoundaryCalls);
                Assert.Equal(1, settles.Journal.Count("pool.select"));
                Assert.Equal(1, settles.Pool.Admissions.Count);
                Assert.Equal(42L, settles.Pool.Admissions[0].AdmittedThrough);
                Assert.Single(settles.Pool.Promised);
                Assert.Same(originalFrame, Assert.Single(settles.Pool.Promised[0]));
                Assert.Equal(2, settles.Record.Windows.Count);
                Assert.Same(settles.Record.Windows[0], settles.Record.Windows[1]);
                Assert.Same(original.From, settles.Record.Windows[1].From);
                Assert.Equal(originalCut.EntryTimestamp, settles.Record.WindowCuts[1].EntryTimestamp);
                Assert.False(settles.Record.Windows[1].Clamped);

                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(
                    Deadline(settles, "life-deadline-2", 9600L), settles.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, settles.Rules.OnExecutionBoundaryCalls);
                Assert.Equal(2, settles.Journal.Count("pool.select"));
                Assert.Equal(3, settles.Record.Windows.Count);
                WindowFact fresh = settles.Record.Windows[2];
                Assert.Equal("window-boundary-life-deadline-2-ExecutionTimeout", fresh.WindowId);
                Assert.Equal(2000L, fresh.From.ReceiptTick);
                Assert.True(fresh.Clamped);
                Assert.Equal(99L, settles.Pool.Admissions[1].AdmittedThrough);
                Assert.Equal(7L, Assert.Single(fresh.Frames).Sequence);
                Assert.Equal(2, settles.Pool.Promised.Count);

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    settles.Terminal(TerminalOutcome.Failed), settles.Sample(9999L), settles.Cut(),
                    CancellationToken.None).Standing);
                CaptureClosure closure = Assert.Single(settles.Record.Closures);
                Assert.Equal<string>(new string[]
                    { "window-boundary-life-deadline-1-ExecutionTimeout",
                        "window-boundary-life-deadline-2-ExecutionTimeout" }, closure.WindowIds);
                Assert.Same(original.From, settles.Record.Windows[0].From);
            });

            var recorded = new CaptureLifecycleArrangement("boundary-recorded-then-retry");
            recorded.Run(() =>
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Include an immediately accepted original as the other arrival order.
                //◇   Because:    An accepted identity must avoid rebuilding even when it was never owed.
                ICaptureControl control = recorded.Capture();
                recorded.Stream.AnswerAdmitted(42L);
                WindowDecision original = recorded.Window(1000L, 9000L, false);
                FrameReference originalFrame = recorded.Frame(1L, 2000L);
                recorded.Rules.AnswerOnExecutionBoundary(original);
                recorded.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(originalFrame), ImmutableArray<MissingExtent>.Empty));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(recorded.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout,
                        EvidenceRequirement.Required)), recorded.Cut(), recorded.Cut(),
                    CancellationToken.None).Standing);
                CaptureAnswer first = control.RecordExecutionBoundary(
                    Deadline(recorded, "life-deadline-1", 9000L), recorded.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Recorded, first.Standing);
                Assert.Null(first.Reason);
                Assert.Single(recorded.Record.Windows);

                recorded.Stream.AnswerAdmitted(99L);
                recorded.Rules.AnswerOnExecutionBoundary(recorded.Window(2000L, 9500L, true));
                recorded.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(recorded.Frame(7L, 4500L)), ImmutableArray<MissingExtent>.Empty));
                CaptureAnswer again = control.RecordExecutionBoundary(
                    Deadline(recorded, "life-deadline-1", 9000L), recorded.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Recorded, again.Standing);
                Assert.Equal(1, recorded.Rules.OnExecutionBoundaryCalls);
                Assert.Equal(1, recorded.Journal.Count("pool.select"));
                Assert.Equal(1, recorded.Journal.Count("record.window"));
                Assert.Single(recorded.Record.Windows);
                Assert.Single(recorded.Pool.Promised);
                Assert.Same(originalFrame, Assert.Single(recorded.Pool.Promised[0]));
                Assert.Same(original.From, recorded.Record.Windows[0].From);
                Assert.Empty(recorded.Record.Gaps);

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    recorded.Terminal(TerminalOutcome.Failed), recorded.Sample(9999L), recorded.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal<string>(new string[] { "window-boundary-life-deadline-1-ExecutionTimeout" },
                    Assert.Single(recorded.Record.Closures).WindowIds);

                //◆ BoundInference:
                //◆   From:       The same cause asked again after a successful retirement.
                //◆   Warrants:   Capture refuses rather than reopening to answer an accepted identity.
                CaptureAnswer afterClose = control.RecordExecutionBoundary(
                    Deadline(recorded, "life-deadline-1", 9000L), recorded.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Refused, afterClose.Standing);
                Assert.Contains("not running", afterClose.Reason);
                Assert.Single(recorded.Record.Windows);
                Assert.Single(recorded.Record.Closures);
            });
        }

        //◆ BoundInference:
        //◆   From:       A retirement whose cut already ended before first start.
        //◆   Warrants:   It reports expiry without closing admission. The successful Start and ordinary retirement
        //◆               prove admission remained available.
        [Fact]
        public void RetireCapture_ClosesNoStartAdmission_WhenItsOwnCutAlreadyEnded()
        {
            var arrangement = new CaptureLifecycleArrangement("retire-unused-ended");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();

                CaptureAnswer tooLate = control.RetireCapture(null, arrangement.Sample(9999L),
                    arrangement.Lapsed(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Expired, tooLate.Standing);
                Assert.Null(tooLate.Closure);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Equal(0, arrangement.Series.RetireCalls);

                arrangement.Stream.AnswerAdmitted(42L);
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                arrangement.Stream.AnswerRetired(ImmutableArray<FrameLoss>.Empty);
                arrangement.Pool.AnswerLosses(ImmutableArray<FrameLoss>.Empty);
                arrangement.Series.AnswerRetireGap(arrangement.Gap("gap-series-final", GapKind.Missing));
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(9999L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Single(arrangement.Record.Closures);
            });
        }

        //◆ BoundInference:
        //◆   From:       A never-started capture retired under a live cut.
        //◆   Warrants:   It needs no terminal, joins no source, appends no closure and seals future start admission.
        //◆   LeavesOpen: A retirement of an already-started owner.
        [Fact]
        public void StartCapture_RefusesAnExpiredExecutionEvenWithAFreshCallerCut()
        {
            var arrangement = new CaptureLifecycleArrangement("late-capture-start");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                CaptureAnswer answer = control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Lapsed(), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Expired, answer.Standing);
                Assert.Empty(arrangement.Series.Activations);
                Assert.Empty(arrangement.Record.Closures);
            });
        }

        [Fact]
        public void StopCaptureSources_BeforeStartClosesAdmissionWithoutStartingSources()
        {
            var arrangement = new CaptureLifecycleArrangement("stop-before-start");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                ObservationTime cutoff = arrangement.Sample(9999L);
                control.StopCaptureSources(cutoff);

                Assert.Equal(CaptureStanding.Refused, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Empty(arrangement.Series.Activations);
                CaptureAnswer retired = control.RetireCapture(null, cutoff, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Null(retired.Closure);
                Assert.Empty(arrangement.Record.Closures);
            });
        }

        [Fact]
        public void RetireCapture_RetiresAnUnusedCaptureWithNoFactAndRefusesEveryLaterStart()
        {
            var arrangement = new CaptureLifecycleArrangement("retire-unused-live");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                CaptureAnswer unused = control.RetireCapture(null, arrangement.Sample(9999L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, unused.Standing);
                Assert.Null(unused.Closure);
                Assert.Equal(RecordFault.None, unused.Fault);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Equal(0, arrangement.Series.RetireCalls);
                Assert.Equal(0, arrangement.Pool.FinishCalls);

                Assert.Equal(CaptureStanding.Refused, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Empty(arrangement.Series.Activations);
                Assert.Empty(arrangement.Record.Closures);

                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(null, arrangement.Sample(9999L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Empty(arrangement.Record.Closures);
            });
        }

        //◆ BoundInference:
        //◆   From:       A live retry after a completed retirement.
        //◆   Warrants:   Capture returns the same closure without submitting it again or rejoining the resource series.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Script refusal if the second close reaches the controlled record.
        //◇   Because:    The real record can already be closed after the capture's first successful retirement.
        [Fact]
        public void RetireCapture_ReportsTheEstablishedRetirementWithoutReclosingARecordThatIsNowClosed()
        {
            var arrangement = new CaptureLifecycleArrangement("retire-settled");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Stream.AnswerAdmitted(42L);
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                CommandReference first = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, first, BoundaryPhase.Start, null, false, 1500L);
                Boundary(control, arrangement, first, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure,
                    false, 5000L);
                Assert.Single(arrangement.Record.Windows);

                arrangement.Stream.AnswerRetired(ImmutableArray<FrameLoss>.Empty);
                arrangement.Pool.AnswerLosses(ImmutableArray<FrameLoss>.Empty);
                arrangement.Series.AnswerRetireGap(arrangement.Gap("gap-series-final", GapKind.Missing));
                arrangement.Record.ScriptClose(FactWriteStatus.Committed, FactWriteStatus.Refused);
                CaptureAnswer retired = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9999L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                int joinedSources = arrangement.Series.RetireCalls;

                CaptureAnswer again = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9999L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, again.Standing);
                Assert.Equal(RecordFault.None, again.Fault);
                Assert.Same(closure, again.Closure);
                Assert.Single(arrangement.Record.Closures);
                Assert.Equal(joinedSources, arrangement.Series.RetireCalls);

                //◆ BoundInference:
                //◆   From:       Lapsed and withdrawn retries of a completed retirement.
                //◆   Warrants:   Each reports its own end without changing the established closure, which the next live
                //◆               retry returns.
                CaptureAnswer lapsed = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9999L), arrangement.Lapsed(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Expired, lapsed.Standing);
                Assert.Null(lapsed.Closure);
                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    CaptureAnswer cancelled = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                        arrangement.Sample(9999L), arrangement.Cut(), withdrawn.Token);
                    Assert.Equal(CaptureStanding.Cancelled, cancelled.Standing);
                    Assert.Null(cancelled.Closure);
                }
                Assert.Single(arrangement.Record.Closures);
                Assert.Equal(joinedSources, arrangement.Series.RetireCalls);

                CaptureAnswer afterEnds = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9999L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, afterEnds.Standing);
                Assert.Same(closure, afterEnds.Closure);
                Assert.Single(arrangement.Record.Closures);
            });
        }

        [Fact]
        public void WindowPromise_RetriesTheExactOriginalWhenTheFirstAppendIsUnanswered()
        {
            CheckUnansweredPromise(window: true, firstAppend: true);
        }

        [Fact]
        public void StillPromise_RetriesTheExactOriginalWhenTheFirstAppendIsUnanswered()
        {
            CheckUnansweredPromise(window: false, firstAppend: true);
        }

        [Fact]
        public void WindowPromise_StaysOwedAfterItsOriginalCutWhenTheRetryIsUnanswered()
        {
            CheckUnansweredPromise(window: true, firstAppend: false);
        }

        [Fact]
        public void StillPromise_StaysOwedAfterItsOriginalCutWhenTheRetryIsUnanswered()
        {
            CheckUnansweredPromise(window: false, firstAppend: false);
        }

        private static void CheckUnansweredPromise(bool window, bool firstAppend)
        {
            var clock = new UndeliveredTimerClock();
            var arrangement = new CaptureLifecycleArrangement("unanswered-promise", clock);
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                if (window) arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                var policy = window
                    ? CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure, EvidenceRequirement.Optional)
                    : CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64, policy),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);
                CommandReference command = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, command, BoundaryPhase.Start, null, false, 1500L);

                var replies = firstAppend
                    ? new FactWriteStatus?[] { null, FactWriteStatus.Uncertain, FactWriteStatus.Existing }
                    : new FactWriteStatus?[] { FactWriteStatus.Refused, null };
                if (window)
                {
                    arrangement.Record.ScriptWindow(replies);
                    if (!firstAppend) arrangement.Record.BusyOnceOnWindow();
                }
                else
                {
                    arrangement.Record.ScriptStill(replies);
                    if (!firstAppend) arrangement.Record.BusyOnceOnStill();
                }

                var originalCut = new MonotonicCut(arrangement.Clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                Assert.Equal(CaptureStanding.Owed, Boundary(control, arrangement, command,
                    window ? BoundaryPhase.EndFailed : BoundaryPhase.EndSucceeded,
                    window ? TriggerClass.BlockingFailure : (TriggerClass?)null, !window, 5000L,
                    originalCut).Standing);
                var cuts = window ? arrangement.Record.WindowCuts : arrangement.Record.StillCuts;
                Assert.Single(cuts);
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 6000L), arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(2, cuts.Count);
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Equal(0, arrangement.Journal.Count("pool.release-optional"));

                if (!firstAppend) clock.Advance(originalCut.Bound);
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-2", 7000L), arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal(firstAppend ? 3 : 2, cuts.Count);
                for (int index = 0; index < cuts.Count; index++)
                {
                    Assert.Equal(originalCut.EntryTimestamp, cuts[index].EntryTimestamp);
                    Assert.Equal(originalCut.Bound, cuts[index].Bound);
                    if (window) Assert.Same(arrangement.Record.Windows[0], arrangement.Record.Windows[index]);
                    else Assert.Same(arrangement.Record.Stills[0], arrangement.Record.Stills[index]);
                }

                CaptureAnswer retired = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(8000L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(firstAppend ? CaptureStanding.Retired : CaptureStanding.Owed, retired.Standing);
                if (firstAppend)
                {
                    Assert.Single(arrangement.Pool.Promised);
                    Assert.Equal(1, arrangement.Journal.Count("pool.release-optional"));
                    CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                    if (window) Assert.Equal("window-adm-1-BlockingFailure", Assert.Single(closure.WindowIds));
                    else Assert.Equal("still-adm-1", Assert.Single(closure.StillIds));
                }
                else
                {
                    Assert.Empty(arrangement.Pool.Promised);
                    Assert.Empty(arrangement.Record.Closures);
                    Assert.Equal(0, arrangement.Journal.Count("pool.release-optional"));
                }
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Equal(firstAppend ? 3 : 2, cuts.Count);
            });
        }

        private static CaptureAnswer Boundary(ICaptureControl control, CaptureLifecycleArrangement arrangement,
            CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass, bool verification,
            long observedTick)
        {
            return Boundary(control, arrangement, command, phase, triggerClass, verification, observedTick,
                arrangement.Cut());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let the case keep the boundary's original cut.
        //◇   Because:    It can distinguish an exact retry from resubmission under a fresh budget.
        private static CaptureAnswer Boundary(ICaptureControl control, CaptureLifecycleArrangement arrangement,
            CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass, bool verification,
            long observedTick, MonotonicCut cut)
        {
            return control.RecordCommandBoundary(command, phase, triggerClass, verification,
                arrangement.Sample(observedTick), cut, CancellationToken.None);
        }

        private static WindowFrames Borrowed(CaptureLifecycleArrangement arrangement, long sequence)
        {
            return new WindowFrames(ProtectionStanding.Selected,
                ImmutableArray.Create(arrangement.Frame(sequence, 2000L)),
                ImmutableArray<MissingExtent>.Empty);
        }

        private static void AssertWindowLoss(GapFact gap, WindowFact lost, string answer)
        {
            Assert.Equal("gap-" + lost.WindowId, gap.Identity);
            Assert.Equal(nameof(EvidenceSourceKind.FailureVideo), gap.Source);
            Assert.Equal(GapKind.Missing, gap.Kind);
            Assert.Same(lost.Command, gap.Command);
            Assert.Equal(lost.WindowId, gap.WindowId);
            Assert.Same(lost.From, gap.Extent.From);
            Assert.Same(lost.To, gap.Extent.To);
            Assert.Same(lost.Obligation, gap.Obligation);
            Assert.Same(lost.Mark, gap.Observed);
            Assert.StartsWith("record append: ", gap.Reason);
            Assert.Contains("(" + answer, gap.Reason);
            Assert.EndsWith("; not recovered", gap.Reason);
        }

        private static void AssertStillLoss(GapFact gap, StillFact lost, string answer)
        {
            Assert.Equal("gap-" + lost.StillId, gap.Identity);
            Assert.Equal(nameof(EvidenceSourceKind.VerificationStills), gap.Source);
            Assert.Equal(GapKind.Missing, gap.Kind);
            Assert.Same(lost.Command, gap.Command);
            Assert.Null(gap.WindowId);
            Assert.Same(lost.Frame.Source, gap.Extent.From);
            Assert.Same(lost.Frame.Source, gap.Extent.To);
            Assert.Same(lost.Obligation, gap.Obligation);
            Assert.Same(lost.Frame.Source, gap.Observed);
            Assert.StartsWith("record append: ", gap.Reason);
            Assert.Contains("(" + answer, gap.Reason);
            Assert.EndsWith("; not recovered", gap.Reason);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the complete loss both a counted contribution and comparable source time.
        //◇   Because:    The incomplete twin exercises the distinction between Missing and Unknown.
        private static FrameLoss Loss(FrameLossStage stage, bool complete)
        {
            ObservationTime first = Reading(100000L, complete);
            ObservationTime last = Reading(200000L, complete);
            return new FrameLoss(stage, FrameLossGroup.Ordinary, FrameLossReason.Full, complete ? 3L : 0L,
                complete, 1L, complete ? 0L : 1L, complete ? 3L : 0L, complete, complete ? first : null,
                complete ? last : null, Reading(100000L, false), Reading(200000L, false), 0L);
        }

        private static ObservationTime Reading(long tick, bool known)
        {
            return new ObservationTime("clock-domain-mi31", known, known ? tick : 0L, tick,
                Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point,
                TimeSpan.FromMilliseconds(1));
        }

        //◆ Scope:        Builds an already-recorded cause using only the fields read by execution-boundary
        //◆               qualification.
        private static LifecycleFact Cause(CaptureLifecycleArrangement arrangement, string identity,
            LifecycleFactKind kind, BoundaryKind boundary, BoundaryObservationKind observation,
            OwnClosureScope scope, long observedTick)
        {
            return new LifecycleFact(identity, kind, boundary, observation, ObservedEffect.Observed,
                TerminalDeliveryStanding.None, null, null, null, arrangement.Sample(observedTick), null,
                scope == OwnClosureScope.None ? null : arrangement.Sample(observedTick - 100L), scope, null,
                null, 1L);
        }

        private static LifecycleFact Deadline(CaptureLifecycleArrangement arrangement, string identity,
            long observedTick)
        {
            return Cause(arrangement, identity, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, OwnClosureScope.None, observedTick);
        }

        //◆ Scope:        Builds an original browser loss with closure scope None for the qualifying-cause control.
        private static LifecycleFact OriginalLoss(CaptureLifecycleArrangement arrangement, string identity,
            long observedTick)
        {
            return Cause(arrangement, identity, LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                BoundaryObservationKind.ProcessExitObserved, OwnClosureScope.None, observedTick);
        }

        private static WindowFact OwedWindow(CaptureLifecycleArrangement arrangement, string admissionId)
        {
            return new WindowFact("window-" + admissionId + "-BlockingFailure",
                arrangement.Command(admissionId, 1L), TriggerClass.BlockingFailure,
                CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure, EvidenceRequirement.Required),
                "policy-digest-1", arrangement.Derived(1000L), arrangement.Derived(5000L), false,
                arrangement.Sample(5000L), ImmutableArray.Create(arrangement.Frame(1L, 2000L)),
                ImmutableArray<MissingExtent>.Empty);
        }

        private static StillFact OwedStill(CaptureLifecycleArrangement arrangement, string admissionId)
        {
            return new StillFact("still-" + admissionId, arrangement.Command(admissionId, 2L),
                CaptureLifecycleArrangement.Stills(EvidenceRequirement.Required),
                arrangement.Frame(2L, 3000L));
        }
    }
}
