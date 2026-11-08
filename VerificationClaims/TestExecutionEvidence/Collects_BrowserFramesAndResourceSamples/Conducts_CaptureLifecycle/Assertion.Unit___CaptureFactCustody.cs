//◆ Checks bounded pending promises and original uncertain values.
//◆ Best-known arts: bounded backpressure; deterministic fault injection.
//◇ Minimal sufficiency: Required windows/stills take priority without a batch or producer platform.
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
    //◆ Each case composes the real capture through its own unit factory over five controlled ports, or
    //◆  exercises the real pending-state owner directly, and says which of the two it observes. The cuts and the
    //◆  case threads are real, as is the clock unless a case scripts it; every frame, record and source answer
    //◆  is controlled.
    public sealed class CaptureFactCustodyTest
    {
        private static readonly TimeSpan LineTimeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan GateBound = TimeSpan.FromSeconds(60);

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

        //◆ Peek returns the replacement's own exact fact and cut, independent of any stale mutation.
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

        //◆ Use actual finite limits with healthy admissible work; do not retroactively drop an accepted
        //◆ obligation.
        [Fact]
        public void Pending_PrioritizesRequiredWindowsAndStillsBeforeOptionalSamples()
        {
            var owner = new CaptureLifecycleArrangement("pending-owner");
            owner.Run(() =>
            {
                //◆ This leg observes the pending-state owner itself over a frozen owed bound of two.
                CapturePending pending = owner.Pending();
                ActivationSnapshot activation = owner.Activation(2,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Stills(EvidenceRequirement.Required));
                Assert.True(pending.Begin(activation, owner.Cut()));
                //◆ One capture only: a second begin adopts nothing and keeps the first frozen terms.
                Assert.False(pending.Begin(activation, owner.Cut()));
                Assert.True(pending.MayAdmitSample());
                WindowFact window = OwedWindow(owner, "adm-1");
                MonotonicCut windowCut = owner.Cut();
                Assert.True(pending.OweWindow(window, windowCut));
                Assert.True(pending.MayAdmitSample());
                StillFact still = OwedStill(owner, "adm-2");
                Assert.True(pending.OweStill(still, owner.Cut()));
                //◆ Both slots of the frozen bound are held by required obligations, so the optional sample
                //◆  yields rather than taking custody they already have.
                Assert.False(pending.MayAdmitSample());
                Assert.Equal(2, pending.OwedCount);
                //◆ An accepted obligation is never dropped to make room, and a repeat is not a second
                //◆  custody: the first value and its own original cut stay exactly as they were.
                Assert.False(pending.OweWindow(window, owner.Cut()));
                WindowFact owed;
                MonotonicCut owedCut;
                Assert.True(pending.PeekOwedWindow(0, out owed, out owedCut));
                Assert.Same(window, owed);
                Assert.Equal(windowCut.EntryTimestamp, owedCut.EntryTimestamp);
                Assert.Equal(windowCut.Bound, owedCut.Bound);
                Assert.True(pending.OwesCommand(window.Command));
                //◆ A settled obligation frees its own slot again; nothing else moves.
                Assert.True(pending.SettleOwedStill(still));
                Assert.False(pending.SettleOwedStill(still));
                Assert.True(pending.MayAdmitSample());
                Assert.Equal(1, pending.OwedCount);
                //◆ Accepted membership holds each identity once, whatever a retry repeats.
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
                //◆ This leg observes the same priority through the composed capture's public surface, with a
                //◆  frozen bound of exactly one owed record.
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
                //◆ An unknown append keeps this command's extent standing, so its frames stay borrowable.
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved },
                    capture.Pool.Endings.ToArray());
                //◆ The one owed slot is held by that required window, so the optional sample is declined and
                //◆  nothing at all is submitted for it.
                SampleAdmissionAnswer deferred = capture.Series.Admission.Admit(
                    capture.UnknownSample("tick-1", 6000L), capture.Cut(), CancellationToken.None);
                Assert.Equal(SampleAdmissionStanding.Deferred, deferred.Standing);
                Assert.Null(deferred.Write);
                Assert.Empty(capture.Record.Samples);
                //◆ The required window keeps its custody until it actually lands, and only the slot it then
                //◆  frees admits the sample.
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

        //◆ No replacement sample/time/identity or batch sequence is invented after an unconfirmed append.
        [Fact]
        public void RecordSample_RetainsOneOriginalUncertainValueAndReflushesOnRetry()
        {
            var none = new CaptureLifecycleArrangement("sample-no-coverage");
            none.Run(() =>
            {
                //◆ A run whose settings froze no coverage at all still starts its resource series (REQ-016
                //◆  O75) and starts no frame source, which is this case's own precondition.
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
                //◆ The next admission resubmits that same immutable value under its OWN original cut first,
                //◆  then admits the new one; no identity, time or sequence is replaced.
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
                //◆ The settled value is not resubmitted again, and the zero and unknown readings it carries
                //◆  reached the record exactly as the sampler observed them.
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
                //◆ With room for two owed records, a second unknown append does not replace the first frozen
                //◆  original: the FIRST value stays the one every retry resubmits.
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
                //◆ Unknown coverage is not an empty obligation set: no frame source starts and the capture
                //◆  says so, while the series it owes every run still started.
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

        //◆ Actual owned frame flush/containment is a prerequisite; missing/corrupt/unavailable bytes stay
        //◆ distinct.
        [Fact]
        public void WindowPromise_ComesOnlyAfterFlushedContainedFrameBytes()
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
                //◆ The frame source received this execution's frozen bounds and the pool's OWN sink; capture
                //◆  itself never offers a frame, so it holds no frame bytes at all.
                StartFramesRequest started = Assert.Single(arrangement.Stream.Started);
                Assert.Same(arrangement.Binding, started.Binding);
                Assert.Equal(400000L, started.Bounds.MaxBytes);
                Assert.Equal(1280, started.Bounds.MaxWidth);
                Assert.Equal(720, started.Bounds.MaxHeight);
                Assert.Equal(TimeSpan.FromMilliseconds(250), started.Bounds.Cadence);
                Assert.Equal(70, started.Bounds.JpegQuality);
                Assert.Same(arrangement.Pool, arrangement.Stream.Sink);
                Assert.Equal(0, arrangement.Pool.OfferCalls);

                //◆ Nothing borrowable: the window exists and is truthfully empty, with its whole extent
                //◆  declared missing, and the promise names no frame at all.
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
                //◆ The window's own clamped and observed-boundary facts are the rule's and the caller's, not
                //◆  this owner's invention.
                Assert.True(empty.Clamped);
                Assert.Equal(5000L, empty.Mark.ReceiptTick);
                Assert.Equal(42L, arrangement.Pool.Marks[0]);
                Assert.Equal("policy-digest-1", empty.ProfileDigest);

                //◆ Actually borrowed bytes: exactly the pool's own references are promised, exactly its own
                //◆  declared missing extent survives, and the promise precedes the extent's ending.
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

                //◆ A retention that failed keeps its own distinct reason: the window carries the pool's exact
                //◆  unavailability, never a generic no-frame wording, and still promises nothing.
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

                //◆ One order for all three boundaries: the extent is protected, the window is appended, the
                //◆  accepted membership is promised, and only then is the extent ended. No gap, no closure, no
                //◆  job and no frame offer happened on this path.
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

        //◆ A disclosure of a permanently refused gap still states WHICH source was degraded: its typed origin
        //◆ and source/kind survive unchanged. Only the foreign command is dropped, and the disclosure is what
        //◆ actually lands before retirement closes.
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
                //◆ The one honest permanent refusal this port actually answers for an existing row.
                arrangement.Record.ConflictingGapId = gap.Identity;
                var terminal = arrangement.Terminal(TerminalOutcome.Failed);
                ObservationTime cutoff = arrangement.Sample(8000L);

                CaptureAnswer retired = control.RetireCapture(terminal, cutoff, arrangement.Cut(),
                    CancellationToken.None);

                //◆ The refused attempt is positively witnessed before anything is read off the disclosure.
                Assert.Equal(2, arrangement.Record.GapAttempts.Count);
                Assert.Equal(gap.Identity, arrangement.Record.GapAttempts[0].Identity);
                GapFact disclosure = arrangement.Record.GapAttempts[1];
                Assert.NotEqual(gap.Identity, disclosure.Identity);

                Assert.Equal(EvidenceSourceKind.ResourceSeries, disclosure.Origin);
                Assert.Equal(gap.Source, disclosure.Source);
                Assert.Equal(gap.Kind, disclosure.Kind);
                Assert.Null(disclosure.Command);
                //◆ The disclosure says why it exists instead of repeating the original's own reason.
                Assert.NotEqual(gap.Reason, disclosure.Reason);

                //◆ And the owner progresses on it: the disclosure is the row that actually lands, with its own
                //◆ source still readable from the record, the closure names it, and this retirement completes
                //◆ rather than owing the refused original for ever.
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

        //◆ Crash between closure and job definition; recovery uses the same union rule and identities.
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

                //◆ The stop is a request: it reaches both sources with the cutoff and appends nothing, and the
                //◆  gap its answer carries is not a record event.
                ObservationTime cutoff = arrangement.Sample(8000L);
                arrangement.Series.AnswerStopGap(arrangement.Gap("gap-series-stop", GapKind.Unknown));
                arrangement.Series.AnswerRetireGap(arrangement.Gap("gap-series-final", GapKind.Missing));
                Assert.Equal(CaptureStanding.StopRequested, control.StopCaptureSources(cutoff).Standing);
                Assert.Same(cutoff, Assert.Single(arrangement.Stream.Cutoffs));
                Assert.Same(cutoff, Assert.Single(arrangement.Series.StopCutoffs));
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Empty(arrangement.Record.Closures);

                //◆ A source that has not ended is joined, not assumed: no final loss is read, no closure is
                //◆  appended and the pool's own custody is not even asked to finish.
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
                //◆ The FIRST latched cutoff holds: a later retirement cannot move the boundary the sources
                //◆  were already given.
                Assert.Equal(2, arrangement.Stream.Cutoffs.Count);
                Assert.Same(cutoff, arrangement.Stream.Cutoffs[1]);

                //◆ A refused closure leaves the same frozen membership owed after the sources have joined.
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
                //◆ Three observed losses, each appended once with its own typed kind: a counted comparable
                //◆  envelope is Missing, an incomplete one stays Unknown, and the series' one FINAL frozen gap
                //◆  is the only series gap in the record.
                Assert.Equal(3, arrangement.Record.Gaps.Count);
                Assert.Equal("gap-frames-Provider-Ordinary", arrangement.Record.Gaps[0].Identity);
                Assert.Equal(GapKind.Missing, arrangement.Record.Gaps[0].Kind);
                Assert.Equal("gap-frames-TemporaryStorage-Ordinary", arrangement.Record.Gaps[1].Identity);
                Assert.Equal(GapKind.Unknown, arrangement.Record.Gaps[1].Kind);
                Assert.Equal("gap-series-final", arrangement.Record.Gaps[2].Identity);
                //◆ The closure names this capture's own membership, the stream's immutable final mark and the
                //◆  latched cutoff, and a failed terminal is an ordinary ending.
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
                //◆ Retry uses the same frozen closure without recording another loss.
                CaptureAnswer retired = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9999L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                Assert.Equal(2, arrangement.Record.Closures.Count);
                Assert.Same(closure, arrangement.Record.Closures[1]);
                Assert.Equal(3, arrangement.Record.Gaps.Count);
            });
        }

        //◆ A reached held collaborator must not hold the pool state lock or block Commands progression.
        [Fact]
        public void Pending_UsesOnlyShortStateSectionsWithoutRecordOrNativeIo()
        {
            var arrangement = new CaptureLifecycleArrangement("short-sections");
            arrangement.Run(() =>
            {
                //◇ The pending-state owner receives no port at all, so a record or native call under its
                //◇ monitor is impossible by construction; what this case establishes is that the protocol
                //◇ holds no state section across the record append it actually makes.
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
                //◆ Positively established: the record append is actually inside the port and unreturned.
                Assert.True(entered.Wait(GateBound));
                Assert.Equal(1, arrangement.Journal.Count("record.window"));
                Assert.Equal(0, arrangement.Journal.Count("pool.promise"));
                //◆ Another command's own capture decision progresses meanwhile, within a bounded join.
                Thread progressing = arrangement.Start(delegate ()
                {
                    answers[1] = Boundary(control, arrangement, next, BoundaryPhase.Start, null, false, 2500L);
                });
                Assert.True(arrangement.Joined(progressing));
                Assert.Equal(CaptureStanding.Protected, answers[1].Standing);
                //◆ Only after the append returns is the membership promised and the extent ended.
                release.Set();
                Assert.True(arrangement.Joined(holding));
                Assert.Equal(CaptureStanding.Recorded, answers[0].Standing);
                Assert.Single(arrangement.Pool.Promised);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
                Assert.True(arrangement.Journal.Before("record.window.released", "pool.promise"));
                Assert.True(arrangement.Journal.Before("pool.promise", "pool.end"));
                //◆ This owner performs no frame or file work at all: the sink it hands to the stream is never
                //◆  called here.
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

        //◆ The requested failure extent is what the record must show (REQ-027, PRODUCT:732): capture records it
        //◆ whole and makes every uncovered part visible instead of narrowing it or dropping the window.
        //◇ The pure rule expressly assumes no capture start, and the pool already preserves the request while
        //◇ declaring what it could not borrow, so clipping here would relocate that rule and hide the missing
        //◇ interval.
        [Fact]
        public void WindowPromise_KeepsTheRequestedExtentAndMakesEveryMissingPartVisible()
        {
            var arrangement = new CaptureLifecycleArrangement("requested-extent");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                //◆ One requested extent whose lead-in precedes anything this capture could ever have held.
                WindowDecision requested = arrangement.Window(1000L, 5000L, false);
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(requested);
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);

                //◆ A missing prefix and a later discontinuity: the recorded window keeps the rule's exact
                //◆  coordinates and carries both declared extents, in the pool's own order.
                CommandReference partial = arrangement.Command("adm-1", 1L);
                Boundary(control, arrangement, partial, BoundaryPhase.Start, null, false, 1500L);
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
                //◆ The same coordinate instances the rule answered: nothing was clipped, floored to another
                //◆  event, re-stamped or rebuilt, and the selection was asked for that same whole extent.
                Assert.Same(requested.From, kept.From);
                Assert.Same(requested.To, kept.To);
                Assert.Same(requested, arrangement.Pool.Selections[0]);
                Assert.Equal<MissingExtent>(new MissingExtent[] { prefix, tail }, kept.Missing);
                Assert.Same(middle, Assert.Single(kept.Frames));

                //◆ A wholly unavailable wanted extent is still a window with its full request and a visible
                //◆  whole-extent Missing: never a dropped window and never a bare Degraded standing.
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
                //◆ Its disposition is recorded, not inferred: the promise names no frame, the extent is
                //◆  resolved, and no gap is invented for a shortage the window itself already states.
                Assert.Empty(arrangement.Pool.Promised[1]);
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Selected, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
            });
        }

        //◆ The closure reason states that capture ended its own capture, not how the execution ended, so every
        //◆ actual terminal outcome closes as Ended and the richer cause stays with the terminal fact.
        [Fact]
        public void Retire_ClosesWithEndedWhateverTheTerminalOutcomeEstablishes()
        {
            ClosesAtTerminal(TerminalOutcome.Succeeded);
            ClosesAtTerminal(TerminalOutcome.Failed);
            ClosesAtTerminal(TerminalOutcome.Interrupted);
        }

        //◆ A known operational storage failure of the record port is capture's own degradation: it is contained
        //◆ with a truthful fault, never thrown into the authored line, and the original pending value keeps its
        //◆ exact custody so a healthy follow-up resubmits it unchanged under its own original cut.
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
                //◆ One known storage failure at the received record boundary, before anything is retained.
                MonotonicCut boundaryCut = window.Cut();
                window.Record.ThrowOnceOnWindow();
                CaptureAnswer contained = Boundary(control, window, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L, boundaryCut);
                //◆ Contained with its own truthful fault: nothing is thrown at the line and nothing is green.
                Assert.Equal(CaptureStanding.Degraded, contained.Standing);
                Assert.Equal(RecordFault.IoFailure, contained.Fault);
                Assert.Empty(window.Record.Windows);
                //◆ Custody is intact: the extent was never ended, so those frames stay protected and
                //◆  promisable, nothing was promised, and no gap was invented for the contained failure.
                Assert.Empty(window.Pool.Endings);
                Assert.Empty(window.Pool.Promised);
                Assert.Empty(window.Record.Gaps);
                //◆ The healthy follow-up resubmits the EXACT original window under its ORIGINAL cut, without
                //◆  reselecting frames or rebuilding the value, and only then promises and resolves the extent.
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
                //◆ A contained failure gives no port answer, so none is invented, and the sampler is told the
                //◆  submission is not established rather than written.
                Assert.Equal(SampleAdmissionStanding.Owed, owed.Standing);
                Assert.Null(owed.Write);
                Assert.Empty(sample.Record.Samples);
                //◆ That exact original value and its own original cut are what the next admission resubmits.
                Assert.Equal(SampleAdmissionStanding.Written, sample.Series.Admission.Admit(
                    sample.UnknownSample("tick-2", 2000L), sample.Cut(), CancellationToken.None).Standing);
                Assert.Equal(2, sample.Record.Samples.Count);
                Assert.Same(original, sample.Record.Samples[0]);
                Assert.Equal(originalCut.EntryTimestamp, sample.Record.SampleCuts[0].EntryTimestamp);
                Assert.Equal(originalCut.Bound, sample.Record.SampleCuts[0].Bound);
            });
        }

        //◆ One capture closed at one actual terminal outcome: the closure reason is Ended whichever it was, and
        //◆  no second owner of the terminal's own cause is created here.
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
                //◆ An interrupted terminal is retired and closed, never left permanently owed for a cause
                //◆  nobody established.
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Same(closure, retired.Closure);
                Assert.Equal(CaptureClosureReason.Ended, closure.Reason);
                Assert.Same(cutoff, closure.SourceCutoff);
                //◆ Nothing is invented for the absent cause: no gap, no job, no window and no admitted mark.
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Empty(closure.WindowIds);
                Assert.Equal(0L, closure.AdmissionMark);
            });
        }

        //◆ Owed: NotPerformed+BlockingFailure requests footage; NotPerformed+null trigger is the stored-result
        //◆ presentation and releases protection without invoking bounds, like a healthy EndSucceeded.
        [Fact]
        public void RecordCommandBoundary_QualifiesNotPerformedFootageByTriggerAndReleasesOnNullTrigger()
        {
            var arrangement = new CaptureLifecycleArrangement("qualify-footage");
            arrangement.Run(() =>
            {
                //◆ This policy asks for footage for one class only, and holds a frame-consuming obligation for
                //◆  no other: a second class carrying only lifecycle observations asks for none.
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnStart(arrangement.Protection(1000L, 100000L));
                arrangement.Rules.AnswerOnEnd(arrangement.Window(1000L, 5000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required),
                    CaptureLifecycleArrangement.Diagnostics(TriggerClass.ContinuedFailure)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);

                //◆ A command that was not performed at all still asks for footage when its own trigger class
                //◆  is the one this policy covers.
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

                //◆ A null trigger class is the stored-result presentation: it asks for no footage, so the
                //◆  window rule is never invoked and the extent is simply released.
                CommandReference stored = arrangement.Command("adm-2", 2L);
                Boundary(control, arrangement, stored, BoundaryPhase.Start, null, false, 2500L);
                CaptureAnswer released = Boundary(control, arrangement, stored, BoundaryPhase.NotPerformed,
                    null, false, 6000L);
                Assert.Equal(CaptureStanding.Started, released.Standing);
                Assert.Contains("asks for no footage", released.Reason);
                Assert.Equal(1, arrangement.Rules.OnEndCalls);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(ProtectionStanding.Released, arrangement.Pool.Endings[1]);

                //◆ No class's requirement upgrades another's: a class whose only obligation consumes no frame
                //◆  asks for no footage even on an actual failure.
                CommandReference continued = arrangement.Command("adm-3", 3L);
                Boundary(control, arrangement, continued, BoundaryPhase.Start, null, false, 3500L);
                Assert.Equal(CaptureStanding.Started, Boundary(control, arrangement, continued,
                    BoundaryPhase.EndFailed, TriggerClass.ContinuedFailure, false, 7000L).Standing);
                Assert.Equal(1, arrangement.Rules.OnEndCalls);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(ProtectionStanding.Released, arrangement.Pool.Endings[2]);

                //◆ A healthy ending behaves exactly like that null-trigger presentation.
                CommandReference succeeded = arrangement.Command("adm-4", 4L);
                Boundary(control, arrangement, succeeded, BoundaryPhase.Start, null, false, 4500L);
                Assert.Equal(CaptureStanding.Started, Boundary(control, arrangement, succeeded,
                    BoundaryPhase.EndSucceeded, null, false, 8000L).Standing);
                Assert.Equal(1, arrangement.Rules.OnEndCalls);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(ProtectionStanding.Released, arrangement.Pool.Endings[3]);
                //◆ Nothing on the three released boundaries reached the record or the pool's selection.
                Assert.Equal(1, arrangement.Journal.Count("pool.select"));
                Assert.Equal(0, arrangement.Journal.Count("record.gap"));
            });
        }

        //◆ Nothing membership-bearing is submitted that could not be owned first, and an unknown fact already
        //◆ owned is never evicted to fund a newer one: a saturated owed bound yields a known absence with no
        //◆ record write and no promised frame, while a reused identity keeps its own original value and cut.
        //◇ The two refusals are different facts: a full bound ends the extent ordinarily because nothing is
        //◇ owed for it, while an identity already owed keeps its extent standing because that original
        //◇ append's outcome is still unknown. Answering them alike would either lose the original or claim an
        //◇ unknown custody with no value in it.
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
                //◆ The frozen bound is one record, and one original unknown sample already holds it.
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

                //◆ A failure window is then asked for, with no slot left to own it.
                CommandReference first = saturated.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, saturated, first, BoundaryPhase.Start, null, false, 1500L).Standing);
                CaptureAnswer unowned = Boundary(control, saturated, first, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L);
                //◆ Known absence, not an unknown one: no record write for the value nothing could own, no
                //◆  promised frame, and the extent ended ordinarily because nothing is owed for it.
                Assert.Equal(CaptureStanding.Degraded, unowned.Standing);
                Assert.Contains("was not submitted at all", unowned.Reason);
                Assert.Empty(saturated.Record.Windows);
                Assert.Empty(saturated.Pool.Promised);
                Assert.Empty(saturated.Record.Gaps);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Released },
                    saturated.Pool.Endings.ToArray());
                //◆ The failed-Owe group: an Optional ask acquires exactly one temporary claim before the owed
                //◆ bound is read full, and that claim -- never any other -- is what the refusal releases once.
                //◆ A Required ask claims nothing here at all, so neither count moves for it.
                Assert.Equal(requirement == EvidenceRequirement.Optional ? 1 : 0,
                    saturated.Journal.Count("pool.claim-optional"));
                Assert.Equal(requirement == EvidenceRequirement.Optional ? 1 : 0,
                    saturated.Journal.Count("pool.release-optional"));

                //◆ The owned original was not displaced to fund it: that exact sample instance, under its own
                //◆  original cut, is what the next admission resubmits, and only once it settles does the
                //◆  freed slot admit new work.
                Assert.Equal(SampleAdmissionStanding.Written, saturated.Series.Admission.Admit(
                    saturated.UnknownSample("tick-2", 2000L), saturated.Cut(),
                    CancellationToken.None).Standing);
                Assert.Same(original, saturated.Record.Samples[0]);
                Assert.Same(original, saturated.Record.Samples[1]);
                Assert.Same(original, saturated.Record.Samples[2]);
                Assert.Equal(originalCut.EntryTimestamp, saturated.Record.SampleCuts[2].EntryTimestamp);
                Assert.Equal(4, saturated.Record.Samples.Count);

                //◆ Healthy progress after that existing duty settled: the next required window is owned,
                //◆  submitted once and promised.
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
                //◆ A slot is free here, so the first ending owns its original and its append stays unknown.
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

                //◆ The same ending asked again under a later cut: the newer instance is submitted nowhere, and
                //◆  what the flush resubmits is the ORIGINAL value under the ORIGINAL cut.
                if (requirement == EvidenceRequirement.Optional) reused.Pool.RefuseOptional();
                CaptureAnswer again = Boundary(control, reused, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L, reused.Cut());
                Assert.Equal(CaptureStanding.Owed, again.Standing);
                Assert.Contains("identity is already owed", again.Reason);
                Assert.Equal(2, reused.Record.Windows.Count);
                Assert.Same(reused.Record.Windows[0], reused.Record.Windows[1]);
                Assert.Equal(originalCut.EntryTimestamp, reused.Record.WindowCuts[1].EntryTimestamp);
                Assert.Equal(originalCut.Bound, reused.Record.WindowCuts[1].Bound);
                //◆ Its extent stays standing, because that original append's outcome is still unknown.
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Unresolved },
                    reused.Pool.Endings.ToArray());
                Assert.Empty(reused.Pool.Promised);
                Assert.Empty(reused.Record.Gaps);
                Assert.Equal(0, reused.Journal.Count("pool.release-optional"));

                //◆ Healthy progress: that one original settles, is promised once and resolves its extent.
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

        //◆ A refused still preserves the owed original and releases only its own acquired optional claim.
        //◇ Window cases cover the shared admission guard; still custody has a separate typed release path.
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
                //◆ The same shared bound as the window admission-custody case above: one record, held by
                //◆  one original unknown sample.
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

                //◆ A verification still is then asked for, with no slot left to own it.
                CommandReference first = saturated.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, saturated, first, BoundaryPhase.Start, null, false, 1500L).Standing);
                CaptureAnswer unowned = Boundary(control, saturated, first, BoundaryPhase.EndFailed, null,
                    true, 5000L);
                //◆ The same known-absence shape as the window case above: no record write, no promised
                //◆  frame, and the extent ends ordinarily because nothing is owed for it.
                Assert.Equal(CaptureStanding.Degraded, unowned.Standing);
                Assert.Contains("was not submitted at all", unowned.Reason);
                Assert.Empty(saturated.Record.Stills);
                Assert.Empty(saturated.Pool.Promised);
                Assert.Empty(saturated.Record.Gaps);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Released },
                    saturated.Pool.Endings.ToArray());
                //◆ The failed-Owe group: an Optional ask acquires exactly one temporary claim before the owed
                //◆  bound is read full, and that claim -- never any other -- is what the refusal releases
                //◆  once, through PromiseStill's own overload. A Required ask claims nothing here at all, so
                //◆  neither count moves for it.
                Assert.Equal(requirement == EvidenceRequirement.Optional ? 1 : 0,
                    saturated.Journal.Count("pool.claim-optional"));
                Assert.Equal(requirement == EvidenceRequirement.Optional ? 1 : 0,
                    saturated.Journal.Count("pool.release-optional"));

                //◆ The same undisplaced-original custody as the window case above: that exact sample
                //◆  instance and its own original cut are what the next admission resubmits.
                Assert.Equal(SampleAdmissionStanding.Written, saturated.Series.Admission.Admit(
                    saturated.UnknownSample("tick-2", 2000L), saturated.Cut(),
                    CancellationToken.None).Standing);
                Assert.Same(original, saturated.Record.Samples[0]);
                Assert.Same(original, saturated.Record.Samples[1]);
                Assert.Same(original, saturated.Record.Samples[2]);
                Assert.Equal(originalCut.EntryTimestamp, saturated.Record.SampleCuts[2].EntryTimestamp);
                Assert.Equal(4, saturated.Record.Samples.Count);

                //◆ Healthy progress after that existing duty settled: the next still is owned, submitted once
                //◆  and promised.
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

        //◆ The companion to the refused-claim leg above: here the pool admits every claim, so a reused
        //◆ identity's own newer claim is released because the identity is already owed, never because the
        //◆ pool declined it. The original's own occurrence is the only one still holding until it settles,
        //◆ and its own promise precedes its own final release.
        //◇ Both claims succeed, so this exercises exactly the branch RefuseOptional short-circuits in the leg
        //◇ above: ClaimOptionalFrames returning null (admitted) while OweWindow still refuses the duplicate.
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
                //◆ The original's own first, successful claim. Nothing is owed to release yet.
                Assert.Equal(1, reused.Journal.Count("pool.claim-optional"));
                Assert.Equal(0, reused.Journal.Count("pool.release-optional"));

                //◆ The newer instance's own claim is admitted too -- the pool refuses nothing here -- and is
                //◆ released at once because this window's identity is already owed, before the original ever
                //◆ settles: 2 claims, 1 release, and the original's own occurrence is the one still standing.
                CaptureAnswer again = Boundary(control, reused, command, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, false, 5000L, reused.Cut());
                Assert.Equal(CaptureStanding.Owed, again.Standing);
                Assert.Contains("identity is already owed", again.Reason);
                Assert.Equal(2, reused.Journal.Count("pool.claim-optional"));
                Assert.Equal(1, reused.Journal.Count("pool.release-optional"));
                Assert.Empty(reused.Pool.Promised);

                //◆ Healthy progress: the original settles, is promised once, and only then releases its own
                //◆ occurrence -- the second and last release, with its own promise before it, never a third
                //◆ claim and never a second promise.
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

        //◆ A membership-bearing original that has not settled keeps this capture's closed membership unfrozen:
        //◆ a window whose append is unknown, or whose promise the pool declined, must be able to join the set
        //◆ its closure names, so no later job can name an identity that closure does not contain.
        //◇ Freezing the membership from only the accepted set, while an owed window can still land, would let
        //◇ a closure commit without that identity and then define a job for it on the next attempt; both legs
        //◇ assert the absence of that premature CloseCapture and job.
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
                //◆ The append stays unknown through the boundary, one admitted sample and the first
                //◆  retirement, and only the fourth attempt is the record's established existing row.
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

                //◆ An unrelated healthy sample lands meanwhile and is not confused with that membership.
                Assert.Equal(SampleAdmissionStanding.Written, unknown.Series.Admission.Admit(
                    unknown.UnknownSample("tick-1", 6000L), unknown.Cut(), CancellationToken.None).Standing);
                Assert.Single(unknown.Record.Samples);

                //◆ The first retirement joins and reports the unsettled membership: NO closure is appended and
                //◆  NO job is defined, so nothing can later name an identity outside a committed closure.
                CaptureAnswer first = control.RetireCapture(unknown.Terminal(TerminalOutcome.Failed),
                    unknown.Sample(8000L), unknown.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, first.Standing);
                Assert.Equal(RecordFault.PrerequisiteMissing, first.Fault);
                Assert.Contains("has not settled", first.Reason);
                Assert.Null(first.Closure);
                Assert.Empty(unknown.Record.Closures);
                //◆ The original is still exactly itself, promised to nobody, with its extent still standing.
                Assert.Empty(unknown.Pool.Promised);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved },
                    unknown.Pool.Endings.ToArray());
                Assert.Equal(3, unknown.Record.Windows.Count);

                //◆ The next attempt settles that exact original under its own original cut, and only then is
                //◆  one stable membership frozen, closed, and merged into one canonical job.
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
                //◆ The same law for the other unsettled kind: the append landed but the pool declined the
                //◆  promise. An optional sample tail stays unknown throughout and must NOT freeze out this
                //◆  required membership, because the record admits samples and resource gaps after a closure.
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

                //◆ Once the pool accepts that promise the membership is stable, so the closure IS frozen and
                //◆  committed and one job is defined, while the still unknown sample keeps the answer Owed
                //◆  rather than blocking the closed membership.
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

        //◆ Every source this capture started is asked to stop even after a first known operational failure,
        //◆ and both receive the one latched cutoff: this request path's caller never retries, so a source
        //◆ skipped here would never be asked at all.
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
                //◆ The first source is asked with the latched cutoff and then fails inside its own request.
                arrangement.Stream.ThrowOnceOnRetire();
                CaptureAnswer stopped = control.StopCaptureSources(cutoff);
                //◆ The second source was still asked, with that same cutoff, and the answer is the truthful
                //◆  contained degradation rather than a healthy StopRequested.
                Assert.Same(cutoff, Assert.Single(arrangement.Stream.Cutoffs));
                Assert.Same(cutoff, Assert.Single(arrangement.Series.StopCutoffs));
                Assert.Equal(CaptureStanding.Degraded, stopped.Standing);
                Assert.Equal(RecordFault.IoFailure, stopped.Fault);
                //◆ A request is all this is: nothing was appended and no source was joined.
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Equal(0, arrangement.Pool.FinishCalls);
                Assert.Equal(0, arrangement.Series.RetireCalls);
                //◆ The FIRST latched cutoff still holds after that failure: a later stop naming another
                //◆  coordinate cannot move the boundary the sources were already given.
                Assert.Equal(CaptureStanding.StopRequested,
                    control.StopCaptureSources(arrangement.Sample(9999L)).Standing);
                Assert.Equal(2, arrangement.Stream.Cutoffs.Count);
                Assert.Same(cutoff, arrangement.Stream.Cutoffs[1]);
                Assert.Equal(2, arrangement.Series.StopCutoffs.Count);
                Assert.Same(cutoff, arrangement.Series.StopCutoffs[1]);
            });
        }

        //◆ A promise the pool declines is not a promise that landed: the appended record stays owed with its
        //◆ exact value and its extent, and a healthy retry converges on one window and one job.
        //◇ Frame 5ce promises all or nothing and refuses a membership naming a frame it does not retain or
        //◇ whose own removal is owed. Under lawful reachability from this unit that refusal cannot occur today
        //◇ (a selection lends only retained frames a standing extent covers, and eviction skips those frames
        //◇ while the extent stands), so this case states the fail-closed duty the Frame hardening exists for,
        //◇ driven through the port's own declared answer, and claims no live loss.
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
                //◆ The append landed, but the promise did not: this is owed, never Recorded.
                Assert.Equal(CaptureStanding.Owed, declined.Standing);
                Assert.Contains("declined this window's promise", declined.Reason);
                Assert.Single(arrangement.Record.Windows);
                //◆ The extent is kept standing, not released on that branch, so those frames stay protected.
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved },
                    arrangement.Pool.Endings.ToArray());
                //◆ The healthy retry resubmits the same value, which the record answers as the existing one,
                //◆  and only the accepted promise ends the extent.
                arrangement.Pool.AcceptPromise();
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 6000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Same(arrangement.Record.Windows[0], arrangement.Record.Windows[1]);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
                //◆ One window reaches the membership and one job is defined: the declined attempt fabricated
                //◆  no second window, no duplicate identity and no second job.
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Equal<string>(new string[] { "window-adm-1-BlockingFailure" },
                    Assert.Single(arrangement.Record.Closures).WindowIds);
            });
        }

        //◆ A Busy refusal is the record's Evidence slot held by another Evidence operation, such as an
        //◆ in-flight sample: nothing was written, but while its cut runs the required window stays owed and
        //◆ protected and the next capture operation's flush lands that same original exactly once.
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
                //◆ Owed, never a Degraded "not appended": the extent stands and nothing is promised yet.
                Assert.Equal(CaptureStanding.Owed, busy.Standing);
                Assert.DoesNotContain("not appended", busy.Reason ?? string.Empty);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved },
                    arrangement.Pool.Endings.ToArray());
                Assert.Empty(arrangement.Pool.Promised);
                //◆ A later capture operation's flush resubmits the same original, which lands and is promised.
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 6000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Same(arrangement.Record.Windows[0], arrangement.Record.Windows[1]);
                Assert.Single(arrangement.Pool.Promised);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
                //◆ Exactly once: a further flush resubmits nothing and the closure names the window once.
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

        //◆ A Busy refusal is a known non-write: once its own cut has elapsed unlanded, the next capture operation
        //◆ settles the window as not appended and releases its extent, and retirement records the loss once.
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
                //◆ The window is owed under this boundary's own short cut, which runs until the case moves the clock.
                var cut = new MonotonicCut(arrangement.Clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                Assert.Equal(CaptureStanding.Owed, Boundary(control, arrangement, command,
                    BoundaryPhase.EndFailed, TriggerClass.BlockingFailure, false, 5000L, cut).Standing);
                //◆ A withdrawn flush while that cut still runs is no expiry: nothing is resubmitted or settled.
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
                //◆ The next capture operation's flush settles it: nothing resubmitted or promised, extent Released.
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
                //◆ Retirement is not held by it; the closure lacks the window and names its one Missing gap, which
                //◆  carries the command, the window, its whole extent, the stage and the record's own answer.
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

        //◆ A later Uncertain answer replaces the known non-write: the window is unknown again, so its elapsed
        //◆ cut settles nothing, its extent stays protected and retirement stays Owed for it.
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
                //◆ The first window call is answered Busy; every later one answers Uncertain.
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
                //◆ Retirement freezes no membership while that unknown original can still join it.
                Assert.Equal(CaptureStanding.Owed, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Equal(2, arrangement.Record.Windows.Count);
            });
        }

        //◆ A retry the record refuses before writing, here at its own cut check, is a known non-write like the
        //◆ Busy before it: once the cut has elapsed the window settles as not appended and retirement completes.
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
                //◆ The first window call is answered Busy; every later one answers Expired, written nowhere.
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
                //◆ The next capture operation's flush settles it: nothing resubmitted or promised, extent Released.
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-2", 7000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal(2, arrangement.Record.Windows.Count);
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Unresolved, ProtectionStanding.Released },
                    arrangement.Pool.Endings.ToArray());
                //◆ Retirement is not held by it; the closure lacks the window and its loss is one Missing gap.
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(8000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Empty(Assert.Single(arrangement.Record.Closures).WindowIds);
                AssertWindowLoss(Assert.Single(arrangement.Record.Gaps), arrangement.Record.Windows[0],
                    "the original cut elapsed and every submission was established unwritten");
                Assert.Equal(2, arrangement.Record.Windows.Count);
            });
        }

        //◆ An established negative on the FIRST submission settles the item at once, and its loss is still
        //◆ recorded once: a command window, its verification still and a boundary window each keep one gap.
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

        //◆ The still half of Busy custody: a Busy refusal keeps the verification still owed and its extent
        //◆ protected, and the next capture operation's flush lands that same original exactly once.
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

        //◆ And its known non-write: Busy, then a live retry refused before writing. Once the cut has elapsed
        //◆ the still settles as not appended, its extent is released and retirement records its loss once.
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
                //◆ The first still call is answered Busy; every later one answers Expired, written nowhere.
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

        //◆ A command's own boundary holds its extent while it runs: a flush that lands that boundary's Busy window
        //◆ before its still is selected does not end the extent under it, so the still is recorded with its frame
        //◆ and the extent ends exactly once, after that boundary.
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
                //◆ The window is answered Busy. Inside the still's selection, before it answers, the sampler's next
                //◆  admission runs its flush, which lands that same window.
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
                //◆ The still was taken from the extent that stood throughout, with its own frame, and promised.
                Assert.Same(borrowed.Frames[0], Assert.Single(arrangement.Record.Stills).Frame);
                Assert.Equal(2, arrangement.Pool.Promised.Count);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Unresolved, ProtectionStanding.Selected },
                    arrangement.Pool.Endings.ToArray());
                //◆ Nothing is left owed, so retirement closes both members once with no loss gap.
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

        //◆ A definitive Busy refusal settles the boundary submission immediately and releases its extent.
        //◆ Nothing retries that original, and its loss is recorded once.
        [Fact]
        public void RecordExecutionBoundary_SettlesItsWindowAtOnceAndRecordsItsLossWhenTheRecordAnswersBusy()
        {
            var arrangement = new CaptureLifecycleArrangement("busy-boundary");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                arrangement.Rules.AnswerOnExecutionBoundary(arrangement.Window(1000L, 9000L, false));
                arrangement.Pool.AnswerSelect(Borrowed(arrangement, 1L));
                Assert.Equal(CaptureStanding.Started, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.ExecutionTimeout, EvidenceRequirement.Required)),
                    arrangement.Cut(), arrangement.Cut(), CancellationToken.None).Standing);
                arrangement.Record.BusyOnceOnWindow();
                Assert.Equal(CaptureStanding.Degraded, control.RecordExecutionBoundary(
                    Deadline(arrangement, "life-deadline-1", 9000L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(SampleAdmissionStanding.Written, arrangement.Series.Admission.Admit(
                    arrangement.UnknownSample("tick-1", 9500L), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Single(arrangement.Record.Windows);
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(10000L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Single(arrangement.Record.Windows);
                Assert.Empty(arrangement.Pool.Promised);
                Assert.Equal(1, arrangement.Journal.Count("pool.boundary-end:Released"));
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Empty(closure.WindowIds);
                GapFact gap = Assert.Single(arrangement.Record.Gaps);
                Assert.Equal("gap-window-boundary-life-deadline-1-ExecutionTimeout", gap.Identity);
                AssertWindowLoss(gap, arrangement.Record.Windows[0], "Refused/Busy");
                Assert.Equal<string>(new string[] { gap.Identity }, closure.GapIds);
            });
        }

        //◆ A loss belongs to the item, not to one attempt: a boundary window refused once and then landed by a
        //◆ re-ask of the same cause stands in the closure, and retirement records no loss for it.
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

        //◆ And a loss waits for membership to settle: a re-ask still owed at the first retirement lands on the
        //◆ next one, so no loss was recorded while it could still join the closure.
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

        //◆ A refused ending is not an ending: capture keeps the extent it holds, says so, and claims no
        //◆ release, so the pool is never left holding a protection capture has forgotten.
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
                //◆ A boundary asking for no footage would ordinarily release the extent; the pool declines.
                arrangement.Pool.RefuseEnding();
                CaptureAnswer unended = Boundary(control, arrangement, command, BoundaryPhase.NotPerformed,
                    null, false, 5000L);
                Assert.Equal(CaptureStanding.Degraded, unended.Standing);
                Assert.Contains("declined to end", unended.Reason);
                Assert.Equal(new ProtectionStanding[] { ProtectionStanding.Released },
                    arrangement.Pool.Endings.ToArray());
                //◆ Capture did not discard what it holds: a second Start for that same command is still
                //◆  refused as already holding an extent, which is only true while this owner still has it.
                CaptureAnswer again = Boundary(control, arrangement, command, BoundaryPhase.Start, null, false,
                    1600L);
                Assert.Equal(CaptureStanding.Refused, again.Standing);
                Assert.Contains("already holds a protected extent", again.Reason);
                //◆ Once an ending is actually accepted, the extent is released exactly once more and the
                //◆  boundary answers normally again.
                arrangement.Pool.AcceptEnding();
                Assert.Equal(CaptureStanding.Started, Boundary(control, arrangement, command,
                    BoundaryPhase.NotPerformed, null, false, 5100L).Standing);
                Assert.Equal(new ProtectionStanding[]
                    { ProtectionStanding.Released, ProtectionStanding.Released },
                    arrangement.Pool.Endings.ToArray());
                Assert.Empty(arrangement.Record.Windows);
            });
        }

        //◆ An execution-level boundary belongs to no authored command, so its window carries no command at all
        //◆ and instead references the cause's own already-owned identity. The extent is the shared rule's over
        //◆ exactly the protections this capture holds now, the observed point is the cause's own, and only an
        //◆ actually qualifying cause becomes footage.
        //◇ Both qualifying classes are exercised, and the three rejections establish that the qualifier is an
        //◇ actual reading of the cause's own recorded fields rather than a pass-through of whatever a caller
        //◇ hands over: an own closure, an unknown observation and an ordinary end are each refused.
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
                //◆ One command holds an extent right now: that is the only physical context an execution-level
                //◆  boundary may draw on, and it is not this boundary's own to end.
                CommandReference running = arrangement.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, arrangement, running, BoundaryPhase.Start, null, false, 1500L).Standing);

                //◆ A recorded deadline: one window with NO command, referencing the cause's own identity.
                LifecycleFact deadline = Deadline(arrangement, "life-deadline-1", 9000L);
                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(deadline,
                    arrangement.Cut(), CancellationToken.None).Standing);
                WindowFact timeout = Assert.Single(arrangement.Record.Windows);
                Assert.Null(timeout.Command);
                Assert.Equal("life-deadline-1", timeout.LifecycleFactIdentity);
                Assert.Equal(TriggerClass.ExecutionTimeout, timeout.TriggerClass);
                Assert.Equal(EvidenceSourceKind.FailureVideo, timeout.Obligation.Source);
                //◆ A global scope of its own: deterministic from the cause's own identity and class, and
                //◆  distinct from every command window's scope, so no command can be impersonated by it.
                Assert.Equal("window-boundary-life-deadline-1-ExecutionTimeout", timeout.WindowId);
                Assert.DoesNotContain("adm-1", timeout.WindowId);
                //◆ The extent is the rule's own answer over exactly the protections held now, and the observed
                //◆  point is the cause's own: nothing here is a second time this capture could disagree about.
                Assert.Equal(1, arrangement.Rules.OnExecutionBoundaryCalls);
                Assert.Same(held, Assert.Single(arrangement.Rules.HeldAtBoundary[0]));
                Assert.Same(deadline.Observed, arrangement.Rules.BoundaryObservations[0]);
                Assert.Same(deadline.Observed, timeout.Mark);
                Assert.Same(requested.From, timeout.From);
                Assert.Same(requested.To, timeout.To);
                Assert.Same(requested, arrangement.Pool.Selections[0]);
                Assert.Equal(42L, arrangement.Pool.Marks[0]);
                Assert.Equal("policy-digest-1", timeout.ProfileDigest);
                Assert.Single(arrangement.Pool.Promised[0]);

                //◆ An ACTUALLY observed original boundary loss qualifies under its own class, with its own
                //◆  distinct global scope; no second cause, catalogue entry or gap is minted for either.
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
                //◆ Neither boundary touched the running command's extent: this owner protected nothing of its
                //◆  own and ended nothing of anyone else's.
                Assert.Equal(1, arrangement.Journal.Count("pool.protect"));
                Assert.Equal(0, arrangement.Journal.Count("pool.end"));
                Assert.Equal(0, arrangement.Rules.OnEndCalls);

                //◆ The qualifier is an actual reading, not a pass-through. A capture's own closure scope, an
                //◆  unknown observation and an ordinary end each establish no execution-level boundary, so none
                //◆  of them becomes footage and none reaches the window rule at all.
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
                //◆ A cause with no identity at all is refused before anything else is read: this window can
                //◆  only reference an identity that already exists.
                Assert.Equal(CaptureStanding.Refused,
                    control.RecordExecutionBoundary(null, arrangement.Cut(),
                        CancellationToken.None).Standing);
                Assert.Equal(CaptureStanding.Refused, control.RecordExecutionBoundary(
                    Deadline(arrangement, null, 9900L), arrangement.Cut(),
                    CancellationToken.None).Standing);
            });

            //◆ A class this policy asks no footage for records no window and claims no append: the frozen
            //◆  policy still decides, exactly as it does for a command boundary.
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

        //◆ Two authored commands can each hold their own extent at once. The copy an execution-level boundary
        //◆  reads must forward both as the original retained references, in the exact order they were
        //◆  retained - the one fact a single-row case can never discriminate.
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

                //◆ The first command's own Start retains its own row before the second command exists at all.
                CommandReference first_ = arrangement.Command("adm-1", 1L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, arrangement, first_, BoundaryPhase.Start, null, false, 1500L).Standing);

                //◆ A second, distinct command retains its own row too: a second key is never refused by the
                //◆  first command's own standing extent.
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
                //◆ Hold order is retain order: the first Start's own reference leads, the second's follows.
                Assert.Same(first, held[0]);
                Assert.Same(second, held[1]);
                //◆ Isolated wrong-order control: a swapped read would fail here even though both references
                //◆  are present, so this is an actual order witness and not merely a set-membership check.
                Assert.NotSame(second, held[0]);
                Assert.NotSame(first, held[1]);
            });
        }

        //◆ The stop is only a request, so a stopped-but-unretired capture still admits the original global
        //◆ window the deadline that caused the stop needs; a retired or never-started capture refuses
        //◆ truthfully instead of recording late footage.
        [Fact]
        public void RecordExecutionBoundary_AdmitsAStoppedCaptureAndRefusesARetiredOrUnstartedOne()
        {
            var arrangement = new CaptureLifecycleArrangement("boundary-after-stop");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();
                //◆ Refused before anything started: no capture stands, so no window can.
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

                //◆ The lifecycle owner's own ordering: the nonblocking stop first, then this window, then
                //◆  retirement. The stop asked both sources to stop and appended nothing.
                ObservationTime cutoff = arrangement.Sample(9000L);
                Assert.Equal(CaptureStanding.StopRequested, control.StopCaptureSources(cutoff).Standing);
                Assert.Empty(arrangement.Record.Windows);
                Assert.Equal(0, arrangement.Series.RetireCalls);

                //◆ Stopped is not retired: the sources were only asked, so this capture still admits the
                //◆  original window of the very deadline that caused that stop.
                LifecycleFact deadline = Deadline(arrangement, "life-deadline-1", 9000L);
                Assert.Equal(CaptureStanding.Recorded, control.RecordExecutionBoundary(deadline,
                    arrangement.Cut(), CancellationToken.None).Standing);
                WindowFact window = Assert.Single(arrangement.Record.Windows);
                Assert.Equal("window-boundary-life-deadline-1-ExecutionTimeout", window.WindowId);
                Assert.Equal("life-deadline-1", window.LifecycleFactIdentity);

                //◆ Retirement then closes a membership that names that global window, and the merged union
                //◆  sees it exactly once: no command identity was invented to carry it.
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    arrangement.Terminal(TerminalOutcome.Failed), arrangement.Sample(9999L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                Assert.Equal<string>(
                    new string[] { "window-boundary-life-deadline-1-ExecutionTimeout" }, closure.WindowIds);
                Assert.Same(cutoff, closure.SourceCutoff);

                //◆ After actual retirement the refusal is truthful: a later boundary records no late footage
                //◆  into a closed capture, and the frozen membership is untouched.
                CaptureAnswer late = control.RecordExecutionBoundary(
                    OriginalLoss(arrangement, "life-loss-1", 10500L), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(CaptureStanding.Refused, late.Standing);
                Assert.Contains("not running", late.Reason);
                Assert.Single(arrangement.Record.Windows);
                Assert.Single(arrangement.Record.Closures);
            });
        }

        //◆ A global boundary window is owned before it is submitted and keeps that custody exactly like a
        //◆ command window: an unknown reply leaves the ORIGINAL value and its own original cut as the only
        //◆ thing any retry resubmits, and a closure can never outrun that unsettled reservation.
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
                //◆ The append stays unknown through this boundary, its retry and the first retirement; only
                //◆  the fourth attempt is the record's established existing row.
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

                //◆ The SAME cause asked again under a later cut: the newer instance is submitted nowhere, and
                //◆  what the flush resubmits is the original value under its own original cut. The membership
                //◆  this window will join is therefore immutable across the retry.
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
                //◆ The repeat recomputed nothing: it read no held protection, asked for no extent and selected
                //◆  no frame, so no identity or content of that owned original could be rebuilt behind it.
                Assert.Equal(1, arrangement.Journal.Count("pool.select"));
                Assert.Equal(1, arrangement.Rules.OnExecutionBoundaryCalls);

                //◆ The closure cannot outrun that reservation: retirement joins, reports the unsettled
                //◆  membership and appends NO closure and NO job, so nothing can later name an identity
                //◆  outside a committed closure.
                CaptureAnswer blocked = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9800L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Owed, blocked.Standing);
                Assert.Equal(RecordFault.PrerequisiteMissing, blocked.Fault);
                Assert.Contains("has not settled", blocked.Reason);
                Assert.Null(blocked.Closure);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Equal(3, arrangement.Record.Windows.Count);

                //◆ Healthy progress and cleanup: the next attempt settles that exact original, and only then
                //◆  is one stable membership frozen, closed and merged into one canonical job.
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
                //◆ No gap and no command extent were ever created for a window that belongs to no command.
                Assert.Empty(arrangement.Record.Gaps);
                Assert.Equal(0, arrangement.Journal.Count("pool.protect"));
                Assert.Equal(0, arrangement.Journal.Count("pool.end"));
            });
        }

        //◆ An accepted boundary window is answered from what it already IS. Being owed and being accepted are
        //◆ different facts about the same identity, and the flush at the top of this very call can turn the
        //◆ first into the second: after that, asking only whether the identity is still owed would rebuild the
        //◆ window from today's protections, mark and selection and submit a DIFFERENT payload over evidence
        //◆ that already stands, borrowing frames that are then promised to nobody.
        //◇ Every answer a rebuild would consult is deliberately changed between the two calls, and a distinct
        //◇ cause afterwards records from those NEW answers. That distinct case is what makes the no-rebuild
        //◇ assertions real rather than an artifact of substitutes nobody touched: if the repeat had
        //◇ recomputed, it would have produced the second leg's observable values, not the first's.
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
                //◆ Unknown once, then committed: that second reply lands inside the NEXT call's own flush,
                //◆  which is the exact reservation-to-membership transition this case exists for.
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
                //◆ Still owed, not yet accepted: exactly one append so far, and no promise.
                Assert.Single(settles.Record.Windows);
                Assert.Empty(settles.Pool.Promised);

                //◆ Everything a rebuild would read now answers differently, and a second command holds a
                //◆  second extent, so any recomputation would be observable rather than coincidentally equal.
                settles.Stream.AnswerAdmitted(99L);
                settles.Rules.AnswerOnExecutionBoundary(settles.Window(2000L, 9500L, true));
                settles.Rules.AnswerOnStart(settles.Protection(4000L, 100000L));
                settles.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(settles.Frame(7L, 4500L)), ImmutableArray<MissingExtent>.Empty));
                CommandReference second = settles.Command("adm-2", 2L);
                Assert.Equal(CaptureStanding.Protected,
                    Boundary(control, settles, second, BoundaryPhase.Start, null, false, 4500L).Standing);
                Assert.Single(settles.Record.Windows);

                //◆ The repeat of that same cause. Its own flush settles the original into the accepted
                //◆  membership and frees the owed slot, so the identity is no longer owed; it must still be
                //◆  answered from the accepted window rather than built a second time.
                CaptureAnswer again = control.RecordExecutionBoundary(
                    Deadline(settles, "life-deadline-1", 9000L), settles.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Recorded, again.Standing);
                Assert.Equal(RecordFault.None, again.Fault);
                //◆ One extent asked, one selection at the ORIGINAL mark, one promise of the ORIGINAL frame.
                //◇ Discriminated by these effect and custody counts, not by the Reason's own wording: a
                //◇ rebuild that happened to still answer Recorded must still be caught here.
                Assert.Equal(1, settles.Rules.OnExecutionBoundaryCalls);
                Assert.Equal(1, settles.Journal.Count("pool.select"));
                Assert.Equal(1, settles.Pool.Marks.Count);
                Assert.Equal(42L, settles.Pool.Marks[0]);
                Assert.Single(settles.Pool.Promised);
                Assert.Same(originalFrame, Assert.Single(settles.Pool.Promised[0]));
                //◆ Exactly two appends of the ONE original value: this call's flush retry, and nothing after
                //◆  it. No third, differing submission reached the record under that identity.
                Assert.Equal(2, settles.Record.Windows.Count);
                Assert.Same(settles.Record.Windows[0], settles.Record.Windows[1]);
                Assert.Same(original.From, settles.Record.Windows[1].From);
                Assert.Equal(originalCut.EntryTimestamp, settles.Record.WindowCuts[1].EntryTimestamp);
                Assert.False(settles.Record.Windows[1].Clamped);

                //◆ A DISTINCT cause is not an accepted one and still proceeds healthily, from exactly the new
                //◆  answers above: this is what establishes that those answers were live all along.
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
                Assert.Equal(99L, settles.Pool.Marks[1]);
                Assert.Equal(7L, Assert.Single(fresh.Frames).Sequence);
                Assert.Equal(2, settles.Pool.Promised.Count);

                //◆ The closed membership is the two accepted windows, each named once, and the first is still
                //◆  the ORIGINAL value rather than a rebuilt one.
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
                //◆ The same law for the other arrival order: the append lands immediately, so the identity is
                //◆  accepted and never owed at all. A caller whose own acknowledgement was lost repeats it.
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
                //◆ No second extent, no second borrow, no second append and no second promise: the accepted
                //◆  standing is told apart from a rebuild by these counts, never by the Reason's own wording.
                Assert.Equal(1, recorded.Rules.OnExecutionBoundaryCalls);
                Assert.Equal(1, recorded.Journal.Count("pool.select"));
                Assert.Equal(1, recorded.Journal.Count("record.window"));
                Assert.Single(recorded.Record.Windows);
                Assert.Single(recorded.Pool.Promised);
                Assert.Same(originalFrame, Assert.Single(recorded.Pool.Promised[0]));
                Assert.Same(original.From, recorded.Record.Windows[0].From);
                Assert.Empty(recorded.Record.Gaps);

                //◆ That identity joins the closed membership exactly once.
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(
                    recorded.Terminal(TerminalOutcome.Failed), recorded.Sample(9999L), recorded.Cut(),
                    CancellationToken.None).Standing);
                Assert.Equal<string>(new string[] { "window-boundary-life-deadline-1-ExecutionTimeout" },
                    Assert.Single(recorded.Record.Closures).WindowIds);

                //◆ This idempotence lasts while the capture runs and no longer: a retired capture is NOT
                //◆  reopened to re-answer a cause it already holds, so the truthful refusal still governs.
                CaptureAnswer afterClose = control.RecordExecutionBoundary(
                    Deadline(recorded, "life-deadline-1", 9000L), recorded.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Refused, afterClose.Standing);
                Assert.Contains("not running", afterClose.Reason);
                Assert.Single(recorded.Record.Windows);
                Assert.Single(recorded.Record.Closures);
            });
        }

        //◆ Closing start admission is an effect, so a retirement whose own cut already ended may not have it:
        //◆ it reports that end, closes nothing and fabricates no closure, and this capture is still startable
        //◆ afterwards. The proof is the real start that follows it and the ordinary retirement that closes it.
        [Fact]
        public void RetireCapture_ClosesNoStartAdmission_WhenItsOwnCutAlreadyEnded()
        {
            var arrangement = new CaptureLifecycleArrangement("retire-unused-ended");
            arrangement.Run(() =>
            {
                ICaptureControl control = arrangement.Capture();

                //◆ An ended call closes no admission: this retirement's own cut had already lapsed, so it
                //◆  reports that end, fabricates no closure and leaves this capture startable. Closing
                //◆  admission is an effect, and an operation past its own cut may have none.
                CaptureAnswer tooLate = control.RetireCapture(null, arrangement.Sample(9999L),
                    arrangement.Lapsed(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Expired, tooLate.Standing);
                Assert.Null(tooLate.Closure);
                Assert.Empty(arrangement.Record.Closures);
                Assert.Equal(0, arrangement.Series.RetireCalls);

                //◆ Proof that nothing was closed behind that answer: a real start still starts, and its own
                //◆  ordinary retirement then closes it.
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

        //◆ A host whose execution never activated still composed this capture owner, so its retirement is the
        //◆ whole of that owner's shutdown. Under this call's own live cut there is nothing to join, freeze,
        //◆ close or delete, so it answers Retired with no closure, needs no accepted terminal and reaches
        //◆ neither source nor record; and that same step closes admission, so a start arriving behind the
        //◆ answer publishes nothing. Refusing here instead left the composing host's own exit course owed for
        //◆ ever, because its run control can never report Retired while this capture answers anything else.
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

                //◆ No source can appear behind that answer: this start is refused and touches nothing.
                Assert.Equal(CaptureStanding.Refused, control.StartCapture(arrangement.Activation(64,
                    CaptureLifecycleArrangement.Video(TriggerClass.BlockingFailure,
                        EvidenceRequirement.Required)), arrangement.Cut(), arrangement.Cut(),
                    CancellationToken.None).Standing);
                Assert.Empty(arrangement.Series.Activations);
                Assert.Empty(arrangement.Record.Closures);

                //◆ Repeating it is the same settled answer, still with nothing appended.
                Assert.Equal(CaptureStanding.Retired, control.RetireCapture(null, arrangement.Sample(9999L),
                    arrangement.Cut(), CancellationToken.None).Standing);
                Assert.Empty(arrangement.Record.Closures);
            });
        }

        //◆ Once a retirement actually established everything, a later attempt reports that settled fact instead
        //◆ of redoing it. The record this capture wrote to is closed by its own owner right after this capture
        //◆ retires, so a second CloseCapture would be refused and the capture would answer Owed for ever, which
        //◆ is what kept composing hosts alive: their run control retires the capture, then closes the record,
        //◆ and every later retirement attempt asked for that same closure again.
        //◇ The refusal scripted here is that neighbour's own behaviour, not a weakening: a committed close
        //◇ followed by a refused one is exactly what a closed record answers, and the case proves the second
        //◇ status is never reached. An INCOMPLETE retirement keeps retrying, which the closure/job-crash case
        //◇ above still asserts. An ended call still answers its own end, so the settled report is a live-cut
        //◇ answer and not an override of this operation's own cut.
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
                //◆ The first close commits; the record is closed after it, so any second one is refused.
                arrangement.Record.ScriptClose(FactWriteStatus.Committed, FactWriteStatus.Refused);
                CaptureAnswer retired = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9999L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, retired.Standing);
                CaptureClosure closure = Assert.Single(arrangement.Record.Closures);
                int joinedSources = arrangement.Series.RetireCalls;

                //◆ The settled answer: the same standing and the same frozen closure, with no second close,
                //◆  and no second source join.
                CaptureAnswer again = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9999L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, again.Standing);
                Assert.Equal(RecordFault.None, again.Fault);
                Assert.Same(closure, again.Closure);
                Assert.Single(arrangement.Record.Closures);
                Assert.Equal(joinedSources, arrangement.Series.RetireCalls);

                //◆ A call whose own cut ended reports that end even here: the completion this owner knows is
                //◆  not erased by it and nothing is redone, but an operation past its own cut answers for
                //◆  itself rather than for what some other call established.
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
                //◆ Neither ended call closed the record or joined the sources again.
                Assert.Single(arrangement.Record.Closures);
                Assert.Equal(joinedSources, arrangement.Series.RetireCalls);

                //◆ And the known completion survives them: the next live call is the same frozen Retired.
                CaptureAnswer afterEnds = control.RetireCapture(arrangement.Terminal(TerminalOutcome.Failed),
                    arrangement.Sample(9999L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Retired, afterEnds.Standing);
                Assert.Same(closure, afterEnds.Closure);
                Assert.Single(arrangement.Record.Closures);
            });
        }

        private static CaptureAnswer Boundary(ICaptureControl control, CaptureLifecycleArrangement arrangement,
            CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass, bool verification,
            long observedTick)
        {
            return Boundary(control, arrangement, command, phase, triggerClass, verification, observedTick,
                arrangement.Cut());
        }

        //◆ The same boundary with a cut the case keeps, so it can state that a retry resubmitted the original
        //◆  value under that exact original cut and not under a later one.
        private static CaptureAnswer Boundary(ICaptureControl control, CaptureLifecycleArrangement arrangement,
            CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass, bool verification,
            long observedTick, MonotonicCut cut)
        {
            return control.RecordCommandBoundary(command, phase, triggerClass, verification, LineTimeout,
                arrangement.Sample(observedTick), cut, CancellationToken.None);
        }

        //◆ One borrowed frame with no missing extent: the simple healthy selection the ordering cases need.
        private static WindowFrames Borrowed(CaptureLifecycleArrangement arrangement, long sequence)
        {
            return new WindowFrames(ProtectionStanding.Selected,
                ImmutableArray.Create(arrangement.Frame(sequence, 2000L)),
                ImmutableArray<MissingExtent>.Empty);
        }

        //◆ One window's recorded loss: Missing under its own identity, command, window, whole extent, obligation
        //◆  and boundary observation, naming the record-append stage, the record's answer and no recovery.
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

        //◆ The same for a still, which belongs to no window: its one named frame is its extent and its time.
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

        //◆ A final loss summary of one stage. Complete means every contribution was counted and carries a
        //◆  comparable observed source, which is the only shape that establishes actually missing samples;
        //◆  the incomplete shape has an unestablished source extent and an uncounted report.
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

        //◆ A cause as the lifecycle owner already recorded it. Only its identity, its kind, its own
        //◆  boundary/observation/closure facts and its observed time are what a boundary window reads, so every
        //◆  other field stays honestly unestablished here rather than invented for the case.
        private static LifecycleFact Cause(CaptureLifecycleArrangement arrangement, string identity,
            LifecycleFactKind kind, BoundaryKind boundary, BoundaryObservationKind observation,
            OwnClosureScope scope, long observedTick)
        {
            return new LifecycleFact(identity, kind, boundary, observation, ObservedEffect.Observed,
                TerminalDeliveryStanding.None, null, null, null, arrangement.Sample(observedTick), null,
                scope == OwnClosureScope.None ? null : arrangement.Sample(observedTick - 100L), scope, null,
                null, 1L);
        }

        //◆ The execution's own recorded deadline: the timeout class's cause, with no boundary observation.
        private static LifecycleFact Deadline(CaptureLifecycleArrangement arrangement, string identity,
            long observedTick)
        {
            return Cause(arrangement, identity, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, OwnClosureScope.None, observedTick);
        }

        //◆ An actually observed ORIGINAL boundary loss: a browser process exit this owner did not cause, which
        //◆  is why its own closure scope is None.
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
